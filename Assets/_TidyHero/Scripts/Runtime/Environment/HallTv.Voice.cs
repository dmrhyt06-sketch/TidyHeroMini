using System.Threading.Tasks;
using TidyHero.Audio;
using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;

namespace TidyHero.Environment
{
    // ------------------------------------------------------------------------------------------------
    // SKY 88 NEWS sound (round 35, owner: "I never noticed any news; add a sound I understand comes from the TV, and a female
    // voice telling the event in a made-up language"). Every break starts with the station jingle from the screen (a 3D source
    // heard across the hall and faintly, muffled, from the next rooms). A player outside the hall also gets a rare caption.
    // The procedural anchor voice was removed (owner, Dec 2026: "it feels like AI, just the sound effect is enough").
    // The jingle is rendered once on a worker thread; the main thread only creates the clip.
    // ------------------------------------------------------------------------------------------------
    public partial class HallTv
    {
        /// <summary>Source volumes (x GameAudio.Effects).</summary>
        public static float JingleVolume = 0.6f;
        /// <summary>Full level within this distance of the screen (the whole hall front), down to ~0.4 at the hall's far corners
        /// (~25 m), ~0.25 in the armory / lab (23-35 m), silent past <see cref="SpeakerMaxDistance"/>.</summary>
        public const float SpeakerFullDistance = 12f, SpeakerMaxDistance = 70f;
        /// <summary>Low-pass on the TV sound while the player is in another room (heard through the doorway).</summary>
        public const float MuffledCutoff = 1600f;
        /// <summary>The "BREAKING NEWS on the Hall TV!" caption for a player outside the hall: at most once per this many s.</summary>
        public const float CaptionCooldown = 300f;
        /// <summary>The battle result "UPDATE:" plays only the jingle's tail, from here (s).</summary>
        const float UpdateJingleFrom = 1.68f;

        // ---- test hooks
        public int JinglePlays { get; private set; }
        public int NewsCaptions { get; private set; }
        public bool PlayerInHall => PlayerRoomIs("hall") || PlayerRoomIs("reception");
        public AudioSource JingleSource => jingleSource;
        public float SpeakerCutoff => speakerLp ? speakerLp.cutoffFrequency : 22000f;
        /// <summary>Rolloff gain of the TV speaker at <paramref name="distance"/> m (1 = full).</summary>
        public static float SpeakerGainAt(float distance) => SpeakerCurve().Evaluate(Mathf.Clamp01(distance / SpeakerMaxDistance));

        // The jingle never changes: rendered once per launch (survives Play sessions: Domain Reload is off).
        static Task<float[]> jingleTask;
        static float[] jinglePcm;
        static AnimationCurve speakerCurve;

        AudioSource jingleSource;
        AudioLowPassFilter speakerLp;
        AudioClip jingleClip;
        float lastCaption = -9999f;
        bool soundPaused;
        HudController hud;

        static AnimationCurve SpeakerCurve()
        {
            if (speakerCurve != null) return speakerCurve;
            float m = SpeakerMaxDistance;
            speakerCurve = new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(SpeakerFullDistance / m, 1f), new Keyframe(20f / m, 0.62f), new Keyframe(26f / m, 0.42f),
                new Keyframe(35f / m, 0.25f), new Keyframe(50f / m, 0.1f), new Keyframe(1f, 0f));
            for (int i = 2; i < speakerCurve.length - 1; i++) speakerCurve.SmoothTangents(i, 0f); // keys 0-1 stay flat (no overshoot past 1)
            return speakerCurve;
        }

        void PrepareNewsSound()
        {
            if (jinglePcm == null && (jingleTask == null || jingleTask.IsFaulted)) jingleTask = Task.Run(() => NewsAudio.JingleSamples());
            hud = FindAnyObjectByType<HudController>();
            var go = new GameObject("TV Speaker");
            go.transform.SetParent(transform, false);
            go.transform.position = screen.bounds.center;
            jingleSource = Speaker(go);
            speakerLp = go.AddComponent<AudioLowPassFilter>();
            speakerLp.cutoffFrequency = 22000f;
            speakerLp.lowpassResonanceQ = 1f;
        }

        static AudioSource Speaker(GameObject go)
        {
            AudioSource s = go.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(s, TidyHero.Audio.GameAudio.Bus.Sfx);
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Custom;
            s.maxDistance = SpeakerMaxDistance;
            s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, SpeakerCurve());
            s.dopplerLevel = 0f;
            s.spread = 40f; // a 6.4 m screen: not a point when you stand under it
            s.priority = 40;
            return s;
        }

        /// <summary>A break starts (ShowNews): the jingle from the screen, and a caption if the player is somewhere else. Only
        /// during a shift (title screen: silent).</summary>
        void StartNewsSound(NewsTopic topic, bool update)
        {
            if (!jingleSource || session && !session.Started) return;
            if (!jingleClip && !TryMakeJingle()) return; // still rendering (first seconds of a launch)
            jingleSource.Stop();
            jingleSource.time = update ? UpdateJingleFrom : 0f;
            jingleSource.volume = JingleVolume * GameAudio.Effects;
            jingleSource.Play();
            JinglePlays++;
            GameMusic.Duck(jingleClip.length - jingleSource.time + 0.5f);
            UpdateSpeakerRoom(true);
            MaybeCaption();
        }

        bool TryMakeJingle()
        {
            if (jinglePcm == null && jingleTask != null && jingleTask.IsCompleted)
            {
                if (jingleTask.IsFaulted) Debug.LogWarning($"[TidyHero] Hall TV: jingle failed: {jingleTask.Exception?.GetBaseException().Message}");
                else jinglePcm = jingleTask.Result;
                jingleTask = null;
            }
            if (jinglePcm == null) return false;
            jingleClip = AudioClip.Create("Sky88Jingle", jinglePcm.Length, 1, NewsAudio.Rate, false);
            jingleClip.SetData(jinglePcm, 0);
            jingleSource.clip = jingleClip;
            return true;
        }

        /// <summary>Per frame (HallTv.Update): follow Effects volume, pause with the game, muffle while the player is in another
        /// room. Nothing allocates here.</summary>
        void UpdateNewsSound()
        {
            if (!jingleSource) return;
            if (!jingleClip && jinglePcm == null && jingleTask != null && jingleTask.IsCompleted) TryMakeJingle(); // ready before the first break
            bool paused = Time.timeScale <= 0.01f;
            if (paused != soundPaused)
            {
                soundPaused = paused;
                if (paused) jingleSource.Pause();
                else jingleSource.UnPause();
            }
            if (paused) return;
            if (!jingleSource.isPlaying) return;
            jingleSource.volume = JingleVolume * GameAudio.Effects;
            UpdateSpeakerRoom(false);
        }

        float roomCheckAt;
        bool PlayerRoomIs(string id)
        {
            if (!playerT || !tracker) return false;
            RoomZone r = tracker.RoomAt(playerT.position);
            return r && r.RoomId == id;
        }

        /// <summary>Heard through a doorway from another room = muffled (Unity has no occlusion). Checked 4x a second.</summary>
        void UpdateSpeakerRoom(bool now)
        {
            if (!speakerLp) return;
            if (now || Time.unscaledTime >= roomCheckAt)
            {
                roomCheckAt = Time.unscaledTime + 0.25f;
                muffled = !PlayerInHall;
            }
            float target = muffled ? MuffledCutoff : 22000f;
            float c = speakerLp.cutoffFrequency;
            // glide in log space (~0.3 s), so walking through the arch opens the sound up smoothly
            float k = now ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.3f);
            float next = Mathf.Exp(Mathf.Lerp(Mathf.Log(c), Mathf.Log(target), k));
            if (Mathf.Abs(next - c) > 1f) speakerLp.cutoffFrequency = next;
        }
        bool muffled;

        /// <summary>Is the player in the hall (or the reception under the arch) with the screen in view?</summary>
        bool ScreenSeenByPlayer() => screen && screen.isVisible && PlayerDistance < 32f && PlayerInHall;

        void MaybeCaption()
        {
            if (!hud || PlayerInHall || Time.time - lastCaption < CaptionCooldown || hud.MessageVisible) return;
            lastCaption = Time.time;
            NewsCaptions++;
            hud.Toast("BREAKING NEWS on the Hall TV!", 3.5f, HudController.MessageStyle.Caption);
        }

        void DestroyNewsSound()
        {
            if (jingleClip) Destroy(jingleClip);
        }
    }
}
