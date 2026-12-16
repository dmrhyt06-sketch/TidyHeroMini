using System.Threading.Tasks;
using TidyHero.Intro;
using UnityEngine;

namespace TidyHero.Audio
{
    /// <summary>
    /// Plays <see cref="CozyMusic"/> during a shift. Created by GameMenus (one per scene load, so a reload can't
    /// leave a second player). The loop is rendered once per session on a worker thread and streamed from memory.
    /// Starts when the elevator doors open (or at once on a loaded shift); runs on unscaled time, quieter while paused.
    /// </summary>
    public class GameMusic : MonoBehaviour
    {
        const float BaseVolume = 0.42f, PausedLevel = 0.45f, DuckedLevel = 0.5f, FadeInSeconds = 5f;

        // The rendered PCM survives scene reloads and (Domain Reload off) Play sessions: it never changes.
        static Task<short[]> rendering;
        static short[] pcm;
        static GameMusic instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            if (rendering != null && rendering.IsFaulted) rendering = null;
        }

        /// <summary>Starts the worker render if it hasn't run yet.</summary>
        public static void Prepare()
        {
            if (pcm != null || rendering != null) return;
            // Its own below-normal thread, so the render never competes with the game's frame.
            var result = new TaskCompletionSource<short[]>();
            var thread = new System.Threading.Thread(() =>
            {
                try { result.SetResult(CozyMusic.Render()); }
                catch (System.Exception e) { result.SetException(e); }
            })
            { IsBackground = true, Name = "TidyHero Music", Priority = System.Threading.ThreadPriority.BelowNormal };
            rendering = result.Task;
            thread.Start();
        }

        /// <summary>Dips the music for a moment under a fanfare.</summary>
        public static void Duck(float seconds)
        {
            if (instance) instance.duckUntil = Mathf.Max(instance.duckUntil, Time.unscaledTime + seconds);
        }

        ElevatorIntroSequence intro;
        AudioSource source;
        AudioClip clip;
        short[] data;
        int readFrame;
        bool wanted;
        float fade, mix = 1f, duckUntil = -1f;

        public bool IsPlaying => source && source.isPlaying;
        public float CurrentVolume => source ? source.volume : 0f;

        public void Init(ElevatorIntroSequence elevator)
        {
            instance = this;
            intro = elevator;
            source = gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(source, TidyHero.Audio.GameAudio.Bus.Music);
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.priority = 16;
            source.volume = 0f;
            source.ignoreListenerPause = true;
            Prepare();
            if (intro) intro.DoorsOpening += Begin;
            else Begin();
        }

        void Begin() => wanted = true;

        void Update()
        {
            if (wanted && !clip && TryGetPcm())
            {
                data = pcm;
                clip = AudioClip.Create("TidyHero_Cozy", data.Length / 2, 2, CozyMusic.SampleRate, true, Read, Seek);
                source.clip = clip;
                source.Play();
            }
            if (!clip) return;

            float dt = Time.unscaledDeltaTime;
            fade = Mathf.MoveTowards(fade, 1f, dt / FadeInSeconds);
            float target = Time.timeScale <= 0f ? PausedLevel : 1f;
            if (Time.unscaledTime < duckUntil) target = Mathf.Min(target, DuckedLevel);
            mix = Mathf.MoveTowards(mix, target, dt / (target < mix ? 0.25f : 1.2f));
            source.volume = BaseVolume * fade * fade * (3f - 2f * fade) * mix * GameAudio.Music;
        }

        static bool TryGetPcm()
        {
            if (pcm != null) return true;
            if (rendering == null || !rendering.IsCompleted) return false;
            if (rendering.IsFaulted)
            {
                Debug.LogWarning($"[TidyHero] Music could not be generated: {rendering.Exception?.GetBaseException().Message}");
                rendering = null;
                return false;
            }
            pcm = rendering.Result;
            rendering = null;
            return true;
        }

        // Audio thread: copies from the shared PCM, no allocation.
        void Read(float[] output)
        {
            short[] d = data;
            if (d == null) { System.Array.Clear(output, 0, output.Length); return; }
            int frames = d.Length / 2, f = readFrame;
            for (int i = 0; i + 1 < output.Length; i += 2)
            {
                output[i] = d[f * 2] / 32768f;
                output[i + 1] = d[f * 2 + 1] / 32768f;
                if (++f >= frames) f = 0;
            }
            readFrame = f;
        }

        void Seek(int position) => readFrame = data != null && data.Length > 0 ? position % (data.Length / 2) : 0;

        void OnDestroy()
        {
            if (intro) intro.DoorsOpening -= Begin;
            if (instance == this) instance = null;
            if (source) source.Stop();
            data = null;
            if (clip) Destroy(clip);
        }
    }
}
