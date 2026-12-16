using System.Collections.Generic;
using TidyHero.World;
using UnityEngine;

namespace TidyHero.Environment
{
    // ------------------------------------------------------------------------------------------------
    // SKY 88 REPLAY (owner round 33: "show the battle as video, and every other event that shows a painted card"). The painted
    // card used to stand in whenever the news cam had nothing live to film: a break that airs after the event (a battle's
    // result, a late break, F9), the subject gone or fading, or no chopper rig keeping our tower out of the picture (creatures
    // near their pass, birds, the hero at the window). Now the news cam also RECORDS: while an event that will make the news is
    // under way (its break is pending, or the battle's result is still to come) it films the event's best stretch off screen
    // into a clip of small frames (RecW x RecH, mipmapped RenderTextures from one shared pool), whether the TV is seen or not,
    // and stops once that stretch is in (creature: its closest pass +4 s; battle: the last ~12 s up to 5 s after the KA-BLAMM;
    // explosion: the first 4 s of the blast + the last 6 s up to 3 s after Tide's douse; sky base: its closest pass; weather:
    // 6 s once it set in; birds / chopper / flyby / waving hero: their first 12-14 s). A break shows LIVE when it can, else the
    // REPLAY of its event (looped, "REPLAY" bug, the recorded time stamp), the painted card only when nothing was recorded.
    // Every recorded frame comes from the same chopper rig with the same tower test as the live picture.
    // One camera: while a break is live it serves the break (and records that event through the same renders); otherwise it
    // films the most important event still recording. Cost: one render per 1/8 s only while something is recording (the
    // live budget logic, 4 Hz floor), one Blit per frame kept; no allocations once the pool is grown.
    // ------------------------------------------------------------------------------------------------
    public partial class HallTv
    {
        public const int RecW = 384, RecH = 216;
        /// <summary>Most replay frames alive at once (all clips together): 112 x 384 x 216 x 4 B x 4/3 (mips) = ~49.5 MB.</summary>
        public static int RecPoolMax = 112;
        /// <summary>A clip needs this many frames (1.5 s) before a break plays it.</summary>
        public const int MinReplayFrames = 12;
        const int KindCount = 9; // WorldEventDirector.EventKind

        sealed class Clip
        {
            public int[] head = System.Array.Empty<int>(), ring = System.Array.Empty<int>();
            public int headCount, ringStart, ringCount;
            public bool wanted, open, frozen, armed, headClosed, hasFinale, heroWon;
            public float startedAt = -999f, openedAt = -1f, markAt = -1f, frozenAt = -1f;
            public int stamp = -1; // hh*60+mm of the first frame
            public int Count => headCount + ringCount;
            public int At(int i) => i < headCount ? head[i] : ring[(ringStart + i - headCount) % ring.Length];
        }

        readonly Clip[] clips = MakeClips();
        readonly List<RenderTexture> recPool = new(112);
        readonly List<int> recOwner = new(112);
        readonly List<float> recTime = new(112);
        int recKind = -1;        // the clip the camera records into now (-1 = none)
        float nextBegin, recPushMs;
        // playback
        int playKind = -1, playPos;
        float playClock;

        // ---- test / perf hooks
        /// <summary>Renders made for the recorder alone (no live break seen), frames written, frames stolen between clips.</summary>
        public int RecRenders { get; private set; }
        public int RecFrames { get; private set; }
        public int RecSteals { get; private set; }
        /// <summary>Average ms per frame of the recorder's own work (clip rules, Blit), over all frames.</summary>
        public float RecCpuMs { get; private set; }
        /// <summary>GPU memory of the replay pool (MB, mips included).</summary>
        public float RecPoolMB => recPool.Count * RecW * RecH * 4f * (4f / 3f) / (1024f * 1024f);
        public int RecPoolCount => recPool.Count;
        /// <summary>The kind the camera is recording now (-1 none), and a clip's state (frames, frozen, has the battle finale).</summary>
        public int RecKindNow => recKind;
        public int ClipFrames(WorldEventDirector.EventKind k) => clips[(int)k].Count;
        public bool ClipFrozen(WorldEventDirector.EventKind k) => clips[(int)k].frozen;
        public bool ClipHasFinale(WorldEventDirector.EventKind k) => clips[(int)k].hasFinale;
        public float ClipSeconds(WorldEventDirector.EventKind k)
        {
            Clip c = clips[(int)k];
            return c.Count < 2 ? 0f : recTime[c.At(c.Count - 1)] - recTime[c.At(0)];
        }
        /// <summary>What the break shows: "live", "replay" or "card" ("" between breaks).</summary>
        public string PictureMode => !newsActive && Forced != Program.News ? "" : pic == Pic.Live ? "live" : pic == Pic.Replay ? "replay" : "card";
        public int ReplayPos => playPos;
        /// <summary>Test: the texture of a clip's frame i (null if out of range).</summary>
        public RenderTexture ClipFrame(WorldEventDirector.EventKind k, int i)
        {
            Clip c = clips[(int)k];
            return i >= 0 && i < c.Count ? recPool[c.At(i)] : null;
        }

        static Clip[] MakeClips()
        {
            var a = new Clip[KindCount];
            for (int i = 0; i < KindCount; i++)
            {
                var k = (WorldEventDirector.EventKind)i;
                int head = k == WorldEventDirector.EventKind.Explosion ? 32 : 0;
                int ring = k switch
                {
                    WorldEventDirector.EventKind.Battle => 96,           // ~12 s: the last beats, KA-BLAMM, the loser off to the sun
                    WorldEventDirector.EventKind.Explosion => 48,        // + 32 head: the blast, then Tide's water
                    WorldEventDirector.EventKind.Creature => 72,         // ~9 s round the closest pass
                    WorldEventDirector.EventKind.Weather => 48,
                    _ => 64,
                };
                a[i] = new Clip { head = new int[head], ring = new int[ring] };
            }
            return a;
        }

        // ---------------- clip rules ----------------

        /// <summary>A news-worthy event began (its break is pending): film it from now on (a fresh clip).</summary>
        void StartClip(WorldEventDirector.EventKind k)
        {
            Clip c = clips[(int)k];
            if (playKind == (int)k) return; // on air right now: keep it (a rare overlap)
            ReleaseClip(c);
            c.wanted = true; c.open = c.frozen = c.armed = c.headClosed = c.hasFinale = c.heroWon = false;
            c.startedAt = Time.time; c.openedAt = c.markAt = c.frozenAt = -1f; c.stamp = -1;
        }

        void ReleaseClip(Clip c)
        {
            for (int i = 0; i < c.Count; i++) recOwner[c.At(i)] = -1;
            c.headCount = c.ringStart = c.ringCount = 0;
        }

        void Freeze(Clip c)
        {
            if (c.frozen) return;
            c.frozen = true;
            c.open = false;
            c.frozenAt = Time.time;
        }

        bool Recording(int k)
        {
            Clip c = clips[k];
            return c.wanted && c.open && !c.frozen && playKind != k;
        }

        bool ReplayReady(int k) => k >= 0 && clips[k].Count >= MinReplayFrames;

        /// <summary>Per frame: open / close each clip's window, and pick what the camera films when no break is live on it.</summary>
        void UpdateRecorder()
        {
            if (!director) return;
            float t0 = Time.realtimeSinceStartup;
            float now = Time.time;
            for (int k = 0; k < KindCount; k++)
            {
                Clip c = clips[k];
                if (!c.wanted || c.frozen) continue;
                var kind = (WorldEventDirector.EventKind)k;
                if (!EventAlive(kind)) { Freeze(c); continue; }
                float since = now - c.startedAt;
                switch (kind)
                {
                    case WorldEventDirector.EventKind.Creature:
                        // CreatureToPass keeps the last flight's value until the new route runs: arm on a positive one first
                        if (!director.CreatureRoot) break;
                        if (director.CreatureToPass > 50f) c.armed = true;
                        if (c.armed && c.markAt < 0f && director.CreatureToPass <= 0f) c.markAt = now;
                        c.open = c.armed && (director.CreatureToPass < 420f || c.markAt >= 0f);
                        if (c.markAt >= 0f && now - c.markAt >= 4f) Freeze(c);
                        break;
                    case WorldEventDirector.EventKind.Battle:
                        c.open = since >= 13f; // the fight lasts 27-33 s before the finale: the ring holds its last 12 s
                        if (c.markAt < 0f && director.BattleLoser) { c.markAt = now; c.hasFinale = true; c.heroWon = director.BattleHeroWon; }
                        if (c.markAt >= 0f && now - c.markAt >= 4f) Freeze(c); // KA-BLAMM, the knock, the winner's beat
                        break;
                    case WorldEventDirector.EventKind.Explosion:
                        c.open = director.IncidentRoot;
                        if (c.markAt < 0f && director.IncidentDoused) c.markAt = now;
                        if ((c.markAt >= 0f && now - c.markAt >= 3f) || since > 60f) Freeze(c);
                        break;
                    case WorldEventDirector.EventKind.SkyBase:
                        c.open = true;
                        if (c.markAt < 0f && since >= 8f && director.SkyBaseDistance > director.SkyBaseClosest + 25f) c.markAt = now;
                        if (c.markAt >= 0f && now - c.markAt >= 3f) Freeze(c);
                        break;
                    case WorldEventDirector.EventKind.Weather:
                        if (c.openedAt < 0f && director.NewsReady(kind, since, 0f)) c.openedAt = now;
                        c.open = c.openedAt >= 0f;
                        if (c.openedAt >= 0f && now - c.openedAt >= 6f) Freeze(c);
                        break;
                    default: // birds, chopper, hero flyby, waving hero: their first seconds (the break airs at 6 s)
                        c.open = true;
                        if (since >= (kind is WorldEventDirector.EventKind.Heroes or WorldEventDirector.EventKind.HeroWave ? 14f : 12f)) Freeze(c);
                        break;
                }
            }
            if (!debugFollow)
            {
                if (camOnAir && camOn) recKind = Recording((int)camKind) ? (int)camKind : -1; // the live break owns the camera
                else
                {
                    int best = -1;
                    for (int k = 0; k < KindCount; k++)
                    {
                        if (!Recording(k)) continue;
                        if (best < 0 || IsBig((WorldEventDirector.EventKind)k) && !IsBig((WorldEventDirector.EventKind)best)
                            || IsBig((WorldEventDirector.EventKind)k) == IsBig((WorldEventDirector.EventKind)best) && clips[k].startedAt < clips[best].startedAt) best = k;
                    }
                    recKind = best;
                    if (best < 0) camOn = false;
                    else if ((!camOn || (int)camKind != best) && now >= nextBegin)
                    {
                        nextBegin = now + 0.25f;
                        BeginRig((WorldEventDirector.EventKind)best);
                    }
                }
            }
            // the rules now + the frame copied last frame (renders count in CamCpuMs)
            RecCpuMs = Mathf.Lerp(RecCpuMs, (Time.realtimeSinceStartup - t0) * 1000f + recPushMs, 0.02f);
            recPushMs = 0f;
        }

        // ---------------- frames ----------------

        /// <summary>Copies the news cam's fresh render into the recording clip (called right after a render).</summary>
        void PushFrame(int k)
        {
            float t0 = Time.realtimeSinceStartup;
            Clip c = clips[k];
            int idx = -1;
            if (!c.headClosed && c.headCount < c.head.Length)
            {
                idx = Acquire(k);
                if (idx >= 0) c.head[c.headCount++] = idx;
                else c.headClosed = true;
            }
            if (idx < 0)
            {
                int len = c.ring.Length;
                if (len == 0) return;
                if (c.ringCount < len && (idx = Acquire(k)) >= 0)
                {
                    c.ring[(c.ringStart + c.ringCount) % len] = idx;
                    c.ringCount++;
                }
                else if (c.ringCount > 0)
                {
                    // full (or the pool is): the oldest frame becomes the newest
                    idx = c.ring[c.ringStart];
                    c.ringStart = (c.ringStart + 1) % len;
                    c.ring[(c.ringStart + c.ringCount - 1) % len] = idx;
                }
                else return;
            }
            Graphics.Blit(camRt, recPool[idx]);
            recTime[idx] = Time.time;
            if (c.stamp < 0) { System.DateTime n = System.DateTime.Now; c.stamp = n.Hour * 60 + n.Minute; }
            RecFrames++;
            recPushMs += (Time.realtimeSinceStartup - t0) * 1000f;
        }

        /// <summary>A free pool frame for clip k: a released one, a new one (up to RecPoolMax), else the oldest frame of another
        /// clip that is not on air (finished clips first).</summary>
        int Acquire(int k)
        {
            for (int i = 0; i < recOwner.Count; i++)
                if (recOwner[i] < 0) { recOwner[i] = k; return i; }
            if (recPool.Count < RecPoolMax)
            {
                var rt = new RenderTexture(RecW, RecH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = "SKY 88 Replay " + recPool.Count, useMipMap = true, autoGenerateMips = true,
                    filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
                };
                rt.Create();
                recPool.Add(rt);
                recOwner.Add(k);
                recTime.Add(0f);
                return recPool.Count - 1;
            }
            int victim = -1;
            for (int j = 0; j < KindCount; j++)
            {
                if (j == k || j == playKind || clips[j].Count == 0) continue;
                if (victim < 0) { victim = j; continue; }
                Clip a = clips[j], b = clips[victim];
                // finished clips go first, the oldest of them; then the one recorded longest ago
                float sa = a.frozen ? a.frozenAt : 1e6f + a.startedAt, sb = b.frozen ? b.frozenAt : 1e6f + b.startedAt;
                if (sa < sb) victim = j;
            }
            if (victim < 0) return -1;
            Clip v = clips[victim];
            int idx;
            if (v.ringCount > 0) { idx = v.ring[v.ringStart]; v.ringStart = (v.ringStart + 1) % v.ring.Length; v.ringCount--; }
            else { v.headCount--; idx = v.head[v.headCount]; }
            recOwner[idx] = k;
            RecSteals++;
            return idx;
        }

        // ---------------- playback ----------------

        void BeginReplay(int k)
        {
            playKind = k;
            playPos = 0;
            playClock = 0f;
            Clip c = clips[k];
            newsArt.texture = c.Count > 0 ? recPool[c.At(0)] : null;
            stampMinute = -1;
        }

        /// <summary>Plays the clip at its recorded pace (gaps where no view was possible become cuts), holds the last frame a
        /// moment, then loops.</summary>
        void TickReplay(float dt)
        {
            Clip c = clips[playKind];
            int n = c.Count;
            if (n == 0) return;
            if (playPos >= n) playPos = 0;
            playClock += dt;
            float step = playPos >= n - 1 ? 0.9f : FrameStep(c, playPos);
            if (playClock < step) return;
            playClock = Mathf.Min(playClock - step, 0.1f);
            playPos = playPos >= n - 1 ? 0 : playPos + 1;
            newsArt.texture = recPool[c.At(playPos)];
        }

        float FrameStep(Clip c, int i)
        {
            if (i == c.headCount - 1 && c.ringCount > 0) return 0.125f; // the cut from the explosion's first seconds to its end
            float d = recTime[c.At(i + 1)] - recTime[c.At(i)];
            return Mathf.Clamp(d, 0.08f, 0.3f);
        }

        void DestroyReplay()
        {
            foreach (RenderTexture rt in recPool)
                if (rt) { rt.Release(); Destroy(rt); }
            recPool.Clear();
            recOwner.Clear();
            recTime.Clear();
        }
    }
}
