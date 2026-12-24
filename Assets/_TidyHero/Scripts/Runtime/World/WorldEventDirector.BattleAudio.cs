using System.Collections;
using TidyHero.Audio;
using UnityEngine;
using Random = UnityEngine.Random;

namespace TidyHero.World
{
    /// <summary>
    /// The sky battle's sound (round 32, owner: "the fight's sounds are weak"). 53 clips from <see cref="CityAudio.BattleSamples"/>
    /// (charge-up + two shots + two hits per fighter timbre, block, whiff, melee, beam-clash tension, overload, finale, launch,
    /// twinkle, chase rush), rendered on a worker from Awake and turned into clips a few per frame after Start.
    /// They play on the battle's OWN pool of voices (like the explosion's boom: never skipped or delayed by the lane), each with
    /// the speed-of-sound delay (capped 0.6 s so a beat still reads as that flash's), log rolloff from 170 m, a low-pass closing
    /// with distance, pitch / volume jitter, no clip twice in a row; a voice that follows a fighter gets its own doppler.
    /// Mix: big blasts dip the other battle voices, an explosion's boom dips all of them (blastDuck), another event in the
    /// foreground lane dips them a bit; battle sounds book the lane so other events wait instead of talking over the fight.
    /// Nothing allocates once the pool exists (made at startup, not during the battle).
    /// </summary>
    public partial class WorldEventDirector
    {
        System.Threading.Tasks.Task<float[][]> battleAudioPrep;
        readonly AudioClip[] battleClips = new AudioClip[CityAudio.BattleClipCount];

        sealed class BattleVoice
        {
            public AudioSource src;
            public AudioLowPassFilter lp;
            public Transform follow;
            public float baseVol, basePitch, endTime, started, audibleAt, loopFade = 1f, loopTarget = 1f, lastDist;
            public int owner, kind;
            public bool big, loop, stopping;
        }

        const int BattleVoiceCount = 10;
        const float BusHeadroom = 0.75f;
        readonly BattleVoice[] battleVoices = new BattleVoice[BattleVoiceCount];
        int lastShotClip = -1, lastHitClip = -1, lastMeleeClip = -1, lastBlockClip = -1;
        float battleBigUntil = -1f, battleBigDuck = 1f;

        // ---------------- test hooks ----------------
        /// <summary>Sounds started per kind: 0 charge, 1 shot, 2 hit, 3 block, 4 whiff, 5 melee, 6 clash tension, 7 overload,
        /// 8 finale, 9 launch, 10 twinkle, 11 chase rush.</summary>
        public readonly int[] BattleSoundCounts = new int[12];
        public static readonly string[] BattleSoundNames = { "charge", "shot", "hit", "block", "whiff", "melee", "clash", "overload", "finale", "launch", "twinkle", "rush" };
        /// <summary>CPU of the battle voices' per-frame mixing (ms, last frame / worst).</summary>
        public float BattleAudioCpuMs { get; private set; }
        public float BattleAudioCpuMaxMs { get; private set; }
        /// <summary>The last battle sound's speed-of-sound delay (s), distance (m) and low-pass cutoff (Hz).</summary>
        public float BattleSoundDelay { get; private set; }
        public float BattleSoundDistance { get; private set; }
        public float BattleSoundCutoff { get; private set; }
        public bool BattleAudioReady => battleVoices[0] != null && battleClips[CityAudio.BattleClipCount - 1];
        public AudioClip BattleClipForTest(int i) => BattleClip(i);
        /// <summary>Test hook: while true, the listener's output (both channels, last ~43 ms every frame) is scanned for its peak
        /// (<see cref="BattleListenerPeak"/>, > 1 = clipping), the number of frames over 0.99 and the loudest 43 ms RMS.</summary>
        public bool BattleListenerProbe { get; set; }
        public float BattleListenerPeak { get; set; }
        public float BattleListenerRmsMax { get; set; }
        public int BattleListenerClipFrames { get; set; }
        /// <summary>Bit per sound kind (<see cref="BattleSoundCounts"/> order) audible in a frame the probe saw over 0.99.</summary>
        public int BattleListenerClipMask { get; set; }
        /// <summary>The battle bus gain (1 = untouched): pulled down while the audible voices' summed level passes the headroom.</summary>
        public float BattleBusGain => battleBus;
        float battleBus = 1f;
        readonly float[] probeBuf = new float[2048];

        void ProbeListener()
        {
            float peak = 0f;
            double sq = 0;
            for (int ch = 0; ch < 2; ch++)
            {
                AudioListener.GetOutputData(probeBuf, ch);
                for (int i = 0; i < probeBuf.Length; i++)
                {
                    float a = Mathf.Abs(probeBuf[i]);
                    if (a > peak) peak = a;
                    sq += probeBuf[i] * probeBuf[i];
                }
            }
            BattleListenerPeak = Mathf.Max(BattleListenerPeak, peak);
            BattleListenerRmsMax = Mathf.Max(BattleListenerRmsMax, Mathf.Sqrt((float)(sq / (2 * probeBuf.Length))));
            if (peak > 0.99f)
            {
                BattleListenerClipFrames++;
                for (int i = 0; i < BattleVoiceCount; i++)
                {
                    BattleVoice v = battleVoices[i];
                    if (v != null && v.src.isPlaying && Time.time >= v.audibleAt && Time.time < v.endTime) BattleListenerClipMask |= 1 << v.kind;
                }
            }
        }

        void PrepareBattleAudio() => battleAudioPrep = System.Threading.Tasks.Task.Run(() =>
        {
            var all = new float[CityAudio.BattleClipCount][];
            for (int i = 0; i < all.Length; i++) all[i] = CityAudio.BattleSamples(i);
            return all;
        });

        /// <summary>Main thread, from Start: the voice pool, then the clips (a few per frame), then mixes the voices every frame.</summary>
        IEnumerator BattleAudioRoutine()
        {
            for (int i = 0; i < BattleVoiceCount; i++)
            {
                var go = new GameObject("Battle Voice " + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                TidyHero.Audio.GameAudio.Route(s, TidyHero.Audio.GameAudio.Bus.Ambience);
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.maxDistance = 5000f;
                s.dopplerLevel = 0f; // own doppler for followed voices
                s.priority = 12 + i;
                battleVoices[i] = new BattleVoice { src = s, lp = go.AddComponent<AudioLowPassFilter>() };
            }
            while (battleAudioPrep != null && !battleAudioPrep.IsCompleted) yield return null;
            for (int i = 0; i < CityAudio.BattleClipCount; i++)
            {
                BattleClip(i);
                if ((i & 3) == 3) yield return null;
            }
            var watch = new System.Diagnostics.Stopwatch();
            while (true)
            {
                watch.Restart();
                MixBattleVoices();
                watch.Stop();
                BattleAudioCpuMs = (float)watch.Elapsed.TotalMilliseconds;
                if (Time.frameCount > 10) BattleAudioCpuMaxMs = Mathf.Max(BattleAudioCpuMaxMs, BattleAudioCpuMs);
                if (BattleListenerProbe) ProbeListener();
                yield return null;
            }
        }

        AudioClip BattleClip(int i)
        {
            if (battleClips[i]) return battleClips[i];
            float[] s = null;
            try { if (battleAudioPrep != null && battleAudioPrep.IsCompleted) s = battleAudioPrep.Result[i]; }
            catch (System.Exception e) { Debug.LogWarning($"[TidyHero] Battle audio: prep failed ({e.Message}); rendering it now"); }
            s ??= CityAudio.BattleSamples(i);
            return battleClips[i] = CityAudio.FromSamples(CityAudio.BattleClipName(i), s);
        }

        /// <summary>The beam timbre of a fighter: 0 Ember, 1 Tide, 2 Grove, 3 Spark, 4 Team, 5 Cinderveil, 6 Brightbolt, 7 Dreadcrown.</summary>
        static int BattleTimbre(HeroFigure f)
        {
            if (!f) return 4;
            if (f.Tripo == TripoKind.Hero) return 6;
            if (f.Tripo == TripoKind.Villain) return 7;
            return f.Look switch { HeroLook.Ember => 0, HeroLook.Tide => 1, HeroLook.Grove => 2, HeroLook.Spark => 3, HeroLook.Villain => 5, _ => 4 };
        }

        /// <summary>One of two renders, never the same as last time when it can help it (round-robin).</summary>
        static int Alternate(int baseIndex, ref int last)
        {
            int pick = baseIndex + (last == baseIndex ? 1 : last == baseIndex + 1 ? 0 : Random.Range(0, 2));
            last = pick;
            return pick;
        }

        /// <summary>
        /// Starts a battle clip at <paramref name="pos"/> on a free battle voice. <paramref name="preroll"/> = seconds of the clip that
        /// lead up to the moment (it starts that much earlier), <paramref name="cutAfter"/> > 0 cuts it at that point after the
        /// moment (charge / tension: the release takes over). Returns the voice index or -1.
        /// </summary>
        int PlayBattle(EventContext ctx, int kind, int clipIndex, Vector3 pos, float vol, float pitchJitter = 0.05f, float preroll = 0f,
                       float cutAfter = -1f, bool big = false, Transform follow = null, bool loop = false, float pitch = 1f)
        {
            if (battleVoices[0] == null) return -1;
            AudioClip clip = BattleClip(clipIndex);
            int vi = -1;
            float oldest = float.MaxValue;
            for (int i = 0; i < BattleVoiceCount; i++)
            {
                BattleVoice bv = battleVoices[i];
                if (!bv.src.isPlaying && Time.time > bv.endTime) { vi = i; break; }
                if (!bv.big && !bv.loop && bv.started < oldest) { oldest = bv.started; vi = i; } // steal the oldest small one
            }
            if (vi < 0) return -1;
            BattleVoice v = battleVoices[vi];
            float dist = Vector3.Distance(pos, ListenerPos);
            float delay = Mathf.Max(0f, Mathf.Min(dist / 343f, 0.6f) - preroll);
            v.src.Stop();
            v.src.transform.position = pos;
            v.src.clip = clip;
            v.src.loop = loop;
            v.src.minDistance = 170f;
            v.basePitch = pitch * Random.Range(1f - pitchJitter, 1f + pitchJitter);
            v.src.pitch = v.basePitch;
            v.baseVol = vol * Random.Range(0.86f, 1f);
            v.owner = ctx?.id ?? 0;
            v.big = big;
            v.loop = loop;
            v.stopping = false;
            v.loopFade = loop ? 0f : 1f;
            v.loopTarget = 1f;
            v.follow = follow;
            v.lastDist = dist;
            v.started = Time.time;
            v.audibleAt = Time.time + delay;
            v.kind = kind;
            v.lp.cutoffFrequency = Mathf.Lerp(9500f, 2800f, Mathf.InverseLerp(150f, 650f, dist));
            v.src.volume = BattleVoiceVolume(v);
            double at = AudioSettings.dspTime + delay;
            v.src.PlayScheduled(at);
            float length = clip.length / Mathf.Max(0.1f, v.basePitch);
            if (cutAfter > 0f)
            {
                v.src.SetScheduledEndTime(at + preroll + cutAfter);
                length = preroll + cutAfter;
            }
            v.endTime = loop ? float.MaxValue : Time.time + delay + length + 0.05f;
            if (big)
            {
                battleBigUntil = Time.time + delay + 0.7f;
                GameMusic.Duck(1.6f);
            }
            // book the foreground lane so other events wait for the fight (our own expired slots pruned in place: no garbage)
            float now = Time.time;
            for (int i = lane.Count - 1; i >= 0; i--)
                if (lane[i].owner == v.owner && lane[i].end < now) lane.RemoveAt(i);
            if (!loop) lane.Add(new LaneSlot { start = now + delay, end = now + delay + Mathf.Min(length, 1.2f), owner = v.owner });
            BattleSoundCounts[kind]++;
            BattleSoundDelay = delay;
            BattleSoundDistance = dist;
            BattleSoundCutoff = v.lp.cutoffFrequency;
            return vi;
        }

        float BattleVoiceVolume(BattleVoice v)
        {
            float duck = battleBus;
            if (!v.big) duck *= battleBigDuck;
            if (blastOwner != v.owner) duck *= blastDuck;
            int laneOwner = LaneOwnerNow();
            if (laneOwner >= 0 && laneOwner != v.owner) duck *= 0.6f;
            return Mathf.Min(1f, v.baseVol * Vol * duck * v.loopFade);
        }

        void MixBattleVoices()
        {
            float dt = Time.deltaTime;
            float bigTo = Time.time < battleBigUntil ? 0.5f : 1f;
            // bus limiter: the summed level of the audible voices (volume x log-rolloff gain) kept under the headroom,
            // fast down, slow back up (a finale + its hit + a tail used to sum past full scale)
            float sum = 0f;
            Vector3 lp = ListenerPos;
            for (int i = 0; i < BattleVoiceCount; i++)
            {
                BattleVoice v = battleVoices[i];
                if (v == null || !v.src.isPlaying || Time.time < v.audibleAt || Time.time > v.endTime) continue;
                float age = Time.time - v.audibleAt, decay = v.loop ? 1f : Mathf.Exp(-age * 2.5f);
                sum += v.baseVol * v.loopFade * decay * Mathf.Min(1f, v.src.minDistance / Mathf.Max(1f, Vector3.Distance(v.src.transform.position, lp)));
            }
            sum *= Vol;
            float busTo = sum > BusHeadroom ? BusHeadroom / sum : 1f;
            battleBus = busTo < battleBus ? busTo : Mathf.MoveTowards(battleBus, busTo, dt * 1.2f);
            battleBigDuck = Mathf.MoveTowards(battleBigDuck, bigTo, dt * (bigTo < battleBigDuck ? 8f : 1.5f));
            Vector3 lis = ListenerPos;
            for (int i = 0; i < BattleVoiceCount; i++)
            {
                BattleVoice v = battleVoices[i];
                if (v == null || (!v.src.isPlaying && Time.time > v.endTime && !v.loop)) continue;
                if (v.loop)
                {
                    // never left running: its fighter gone or the chase coroutine stopped from outside
                    if (!v.follow || !v.follow.gameObject.activeInHierarchy || Time.time - v.started > 40f) v.stopping = true;
                    float target = v.stopping ? 0f : v.loopTarget;
                    v.loopFade = Mathf.MoveTowards(v.loopFade, target, dt * 2.5f);
                    if (v.stopping && v.loopFade <= 0f)
                    {
                        v.src.Stop();
                        v.loop = v.src.loop = false;
                        v.follow = null;
                        v.endTime = 0f;
                        continue;
                    }
                }
                if (v.follow)
                {
                    Vector3 p = v.follow.position;
                    v.src.transform.position = p;
                    float dist = Vector3.Distance(p, lis);
                    if (dt > 1e-4f)
                    {
                        float vr = Mathf.Clamp((dist - v.lastDist) / dt, -250f, 250f); // + = moving away
                        // loops (the chase wind) glide in a narrow band: their doppler swung up to x1.45 and screeched
                        float want = v.basePitch * (v.loop ? Mathf.Clamp(343f / (343f + vr * 0.35f), 0.9f, 1.12f)
                                                           : Mathf.Clamp(343f / (343f + vr * 0.7f), 0.7f, 1.45f));
                        v.src.pitch = Mathf.Lerp(v.src.pitch, want, 1f - Mathf.Exp(-10f * dt));
                    }
                    v.lastDist = dist;
                    v.lp.cutoffFrequency = Mathf.Lerp(9500f, 2800f, Mathf.InverseLerp(150f, 650f, dist));
                }
                else if (!v.src.isPlaying && Time.time > v.endTime) continue;
                v.src.volume = BattleVoiceVolume(v);
            }
        }

        void SetBattleLoop(int voice, float level)
        {
            if (voice >= 0 && battleVoices[voice] != null && battleVoices[voice].loop) battleVoices[voice].loopTarget = Mathf.Clamp01(level);
        }

        void StopBattleLoop(int voice)
        {
            if (voice >= 0 && battleVoices[voice] != null && battleVoices[voice].loop) battleVoices[voice].stopping = true;
        }

        /// <summary>Course build: one of the team's own Foley takes far out over the city (heard from ~45 m at full level, log
        /// rolloff to 700 m), pitched down a little: fighters are bigger than an item in the hands.</summary>
        static void OwnFar(string folder, Vector3 at, float volume, float pitch) =>
            OwnFoley.PlayAt(OwnFoley.Pick(folder), at, volume * 0.55f, 0.06f, 45f, pitch, 700f);

        // =====================================================================
        // Hooks called from WorldEventDirector.Battle.cs (one line each there)
        // =====================================================================

        /// <summary>Charge-up whine in the shooter's palm, cut when the shot fires (<paramref name="seconds"/>).</summary>
        void BattleSndCharge(EventContext ctx, HeroFigure from, float seconds, bool finale)
        {
            if (!from) return;
            PlayBattle(ctx, 0, CityAudio.BattleChargeBase + BattleTimbre(from), from.Palm(true), finale ? 0.55f : 0.38f, 0.04f,
                cutAfter: seconds, pitch: finale ? 0.85f : 1f);
        }

        /// <summary>The beam leaving the palm (the shooter's timbre); the finale's is lower and fuller.</summary>
        void BattleSndShot(EventContext ctx, HeroFigure from, Vector3 at, bool finale)
        {
            int c = BattleTimbre(from);
            PlayBattle(ctx, 1, Alternate(CityAudio.BattleShotBase + c * 2, ref lastShotClip), at, finale ? 0.66f : 0.62f, finale ? 0.02f : 0.06f,
                pitch: finale ? 0.84f : 1f);
        }

        /// <summary>A beam landing (the shooter's element in its tail); the finale adds the KA-BLAMM blast.</summary>
        void BattleSndHit(EventContext ctx, HeroFigure shooter, Vector3 at, bool finale)
        {
            int c = BattleTimbre(shooter);
            // the finale's blast carries its own crack + punch: a hit on top of it summed past full scale (measured)
            if (finale) PlayBattle(ctx, 8, CityAudio.BattleFinale, at, 0.78f, 0.02f, big: true);
            else PlayBattle(ctx, 2, Alternate(CityAudio.BattleHitBase + c * 2, ref lastHitClip), at, 0.62f, 0.06f);
            if (finale) { OwnFar(OwnFoley.ItemCrack, at, 1f, 0.9f); OwnFar(OwnFoley.ItemHit, at, 1f, 0.75f); }
            else OwnFar(OwnFoley.ItemHit, at, 0.8f, 0.9f);
        }

        void BattleSndBlock(EventContext ctx, Vector3 at)
        {
            PlayBattle(ctx, 3, Alternate(CityAudio.BattleBlockBase, ref lastBlockClip), at, 0.6f, 0.05f);
            OwnFar(OwnFoley.RackClang, at, 0.85f, 0.9f); // a parry rings like crossed blades
        }

        void BattleSndWhiff(EventContext ctx, Vector3 at)
        {
            PlayBattle(ctx, 4, CityAudio.BattleWhiffBase + Random.Range(0, 2), at, 0.45f, 0.07f);
            OwnFar(OwnFoley.ItemSwish, at, 0.9f, 0.85f);
        }

        /// <summary>WHAM! / KA-RUNCH!: the whoosh in starts <see cref="CityAudio.BattleMeleePreroll"/> s before the contact.</summary>
        void BattleSndMelee(EventContext ctx, Vector3 at)
        {
            int pick = CityAudio.BattleMeleeBase + Random.Range(0, 3);
            if (pick == lastMeleeClip) pick = CityAudio.BattleMeleeBase + (pick - CityAudio.BattleMeleeBase + 1) % 3;
            lastMeleeClip = pick;
            PlayBattle(ctx, 5, pick, at, 0.75f, 0.05f, preroll: CityAudio.BattleMeleePreroll, big: true);
            OwnFar(OwnFoley.RackClang, at, 1f, 0.85f);  // the sword clash recording on the WHAM!
            OwnFar(OwnFoley.ItemHit, at, 0.8f, 0.8f);
        }

        /// <summary>Both fire into each other: both shots, then the grinding tension until the release (<paramref name="seconds"/>).</summary>
        void BattleSndBeamClash(EventContext ctx, HeroFigure hero, HeroFigure villain, Vector3 meet, float seconds)
        {
            BattleSndShot(ctx, hero, hero ? hero.Palm(true) : meet, false);
            BattleSndShot(ctx, villain, villain ? villain.Palm(true) : meet, false);
            PlayBattle(ctx, 6, CityAudio.BattleClashTension, meet, 0.55f, 0.03f, cutAfter: seconds);
        }

        /// <summary>The clash released: OVERLOAD blast at the meeting point + the winner's hit on the loser.</summary>
        void BattleSndOverload(EventContext ctx, HeroFigure winner, Vector3 meet, Vector3 hit)
        {
            PlayBattle(ctx, 7, CityAudio.BattleOverload, meet, 0.72f, 0.03f, big: true);
            PlayBattle(ctx, 2, Alternate(CityAudio.BattleHitBase + BattleTimbre(winner) * 2, ref lastHitClip), hit, 0.3f, 0.06f);
            OwnFar(OwnFoley.ItemCrack, hit, 0.8f, 0.9f);
        }

        /// <summary>Knocked toward the sun: a launch whoosh that rides with the loser (own doppler as it flies off).</summary>
        void BattleSndLaunch(EventContext ctx, HeroFigure loser)
        {
            if (loser) PlayBattle(ctx, 9, CityAudio.BattleLaunch, loser.transform.position, 0.55f, 0.03f, follow: loser.transform, big: true);
            if (loser) OwnFar(OwnFoley.ItemSwish, loser.transform.position, 1f, 0.7f);
        }

        /// <summary>The twinkle's "ting!" (placed 30 m out toward it, like before: the real point is 0.6-1.8 km away).</summary>
        void BattleSndTwinkle(EventContext ctx, Vector3 at)
        {
            Vector3 toward = (at - ListenerPos).normalized;
            int v = PlayBattle(ctx, 10, CityAudio.BattleTwinkle, ListenerPos + toward * 30f, 0.5f, 0.02f);
            if (v >= 0) battleVoices[v].src.minDistance = 30f;
        }

        /// <summary>Air rushing round the runner for a chase (loop); <see cref="SetBattleLoop"/> = speed share, then stop.</summary>
        int BattleSndRushStart(EventContext ctx, HeroFigure runner) =>
            runner ? PlayBattle(ctx, 11, CityAudio.BattleChaseRush, runner.transform.position, 0.3f, 0.02f, follow: runner.transform, loop: true) : -1;  // round 36d: was 0.6, grating
    }
}
