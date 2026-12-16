using System;
using System.Threading;
using UnityEngine;

namespace TidyHero.Audio
{
    /// <summary>
    /// Plays <see cref="TitleTheme"/> on the title screen. Created by <see cref="TidyHero.UI.TitleScene"/> as its own root object
    /// (so it can finish its fade after the title scene is gone); a scene reload destroys it. The parts are rendered once per launch
    /// on a worker (intro first, ~0.1 s), uploaded to plain clips a chunk per frame, and played with <c>PlayScheduled</c> on the DSP
    /// clock: the intro loops behind the purple page and builds (second layer fades in, low-pass opens); <see cref="ScheduleDrop"/>
    /// puts the drop (hit + main loop) on the next half-bar of the intro at least <c>lead</c> seconds ahead and the fill right before
    /// it. <see cref="Clock"/> is a smoothed DSP time for visuals that must meet the music (the page wipe).
    /// </summary>
    public class TitleMusic : MonoBehaviour
    {
        const float BaseVolume = 0.42f, FadeOutSeconds = 0.6f, BuildStart = 0.3f, BuildSeconds = 3.4f;
        const double StartDelay = 0.05;
        const int ChunkFrames = 16384;
        const double UploadBudgetSeconds = 0.0015;

        // Rendered once per launch (Domain Reload off: also once per Editor session); never changes.
        static readonly float[][] pcm = new float[TitleTheme.PartCount][];
        static Thread worker;
        static volatile bool failed;
        static readonly double[] renderMs = new double[TitleTheme.PartCount];
        static float[] chunk;

        public static TitleMusic Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            if (failed) { failed = false; worker = null; }
        }

        /// <summary>Starts rendering as early as possible (before the first scene loads), so the intro is ready when the title shows.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Prepare()
        {
            if (worker != null) return;
            worker = new Thread(() =>
            {
                try
                {
                    for (int p = 0; p < TitleTheme.PartCount; p++)
                    {
                        if (Volatile.Read(ref pcm[p]) != null) continue;
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        float[] data = TitleTheme.Render((TitleTheme.Part)p);
                        renderMs[p] = sw.Elapsed.TotalMilliseconds;
                        Volatile.Write(ref pcm[p], data);
                    }
                }
                catch (Exception e)
                {
                    failed = true;
                    Debug.LogWarning($"[TidyHero] Title music could not be generated: {e.GetBaseException().Message}");
                }
            })
            { IsBackground = true, Name = "TidyHero Title Music", Priority = System.Threading.ThreadPriority.Normal };
            worker.Start();
        }

        public static TitleMusic Create()
        {
            Prepare();
            var go = new GameObject("Title Music");
            var m = go.AddComponent<TitleMusic>();
            m.Init();
            Instance = m;
            return m;
        }

        readonly AudioSource[] src = new AudioSource[TitleTheme.PartCount];
        readonly AudioClip[] clips = new AudioClip[TitleTheme.PartCount];
        readonly int[] uploaded = new int[TitleTheme.PartCount];
        readonly bool[] complete = new bool[TitleTheme.PartCount];
        AudioLowPassFilter introFilter;
        double introStart = -1.0, drop = -1.0;
        float fadeOut = 1f, createdAt;
        bool fadingOut;

        // Smoothed DSP clock.
        int clockFrame = -1;
        double clockOffset, lastDsp = -1.0, clockValue;
        bool clockInit;

        /// <summary>The fill, hit and main loop are uploaded: a synced drop can be scheduled.</summary>
        public bool CanDrop => complete[(int)TitleTheme.Part.Fill] && complete[(int)TitleTheme.Part.Hit] && complete[(int)TitleTheme.Part.Main] && !fadingOut;
        public bool IntroPlaying => introStart > 0.0;
        public bool DropScheduled => drop > 0.0;
        public bool FadingOut => fadingOut;
        /// <summary>DSP time of the drop (-1 until scheduled).</summary>
        public double DropDsp => drop;
        public double IntroStartDsp => introStart;
        /// <summary>DSP time when the drop was scheduled (tests).</summary>
        public double ScheduledAtDsp { get; private set; } = -1.0;
        /// <summary>Real seconds from creation until the intro was scheduled to sound (tests).</summary>
        public float IntroStartDelay { get; private set; } = -1f;
        /// <summary>Tests: frame of the intro start / of this component's first Update and real seconds from creation to that Update;
        /// main-thread ms of the synchronous intro upload at creation.</summary>
        public int IntroStartFrame { get; private set; } = -1;
        public int FirstUpdateFrame { get; private set; } = -1;
        public float FirstUpdateDelay { get; private set; } = -1f;
        public float InitUploadMs { get; private set; }
        /// <summary>Longest main-thread upload step and the sum of all of them, in ms (tests).</summary>
        public float MaxUploadMs { get; private set; }
        public float TotalUploadMs { get; private set; }
        public static double RenderMs(int part) => renderMs[part];
        /// <summary>A rendered part (interleaved stereo; null until ready). Tests only.</summary>
        public static float[] Pcm(int part) => Volatile.Read(ref pcm[part]);

        /// <summary>Seconds per beat / half bar of the theme.</summary>
        public static double Beat => TitleTheme.Beat;

        void Init()
        {
            createdAt = Time.realtimeSinceStartup;
            for (int p = 0; p < src.Length; p++)
            {
                var child = new GameObject(((TitleTheme.Part)p).ToString());
                child.transform.SetParent(transform, false);
                AudioSource s = child.AddComponent<AudioSource>();
                TidyHero.Audio.GameAudio.Route(s, TidyHero.Audio.GameAudio.Bus.Music);
                s.playOnAwake = false;
                s.loop = TitleTheme.Loops((TitleTheme.Part)p);
                s.spatialBlend = 0f;
                s.priority = 8;
                s.volume = 0f;
                s.ignoreListenerPause = true;
                src[p] = s;
                if (p == (int)TitleTheme.Part.IntroBase)
                {
                    introFilter = child.AddComponent<AudioLowPassFilter>();
                    introFilter.cutoffFrequency = 900f;
                    introFilter.lowpassResonanceQ = 1.2f;
                }
            }
            // Usually the intro is rendered by now (worker started before the scene loaded): upload it at once (~2-4 ms) and start
            // it, so it already plays through the scene's first heavy frames instead of after them.
            if (Volatile.Read(ref pcm[(int)TitleTheme.Part.IntroBase]) != null && Volatile.Read(ref pcm[(int)TitleTheme.Part.IntroBuild]) != null)
            {
                double t0 = Time.realtimeSinceStartupAsDouble;
                UploadPart((int)TitleTheme.Part.IntroBase, double.MaxValue);
                UploadPart((int)TitleTheme.Part.IntroBuild, double.MaxValue);
                InitUploadMs = (float)((Time.realtimeSinceStartupAsDouble - t0) * 1000.0);
                StartIntroIfReady();
            }
        }

        void StartIntroIfReady()
        {
            if (IntroPlaying || fadingOut || !complete[(int)TitleTheme.Part.IntroBase] || !complete[(int)TitleTheme.Part.IntroBuild]) return;
            introStart = AudioSettings.dspTime + StartDelay;
            src[(int)TitleTheme.Part.IntroBase].PlayScheduled(introStart);
            src[(int)TitleTheme.Part.IntroBuild].PlayScheduled(introStart);
            IntroStartDelay = Time.realtimeSinceStartup - createdAt + (float)StartDelay;
            IntroStartFrame = Time.frameCount;
        }

        /// <summary>DSP time as seen by this frame, smoothed (the DSP clock moves in buffer-sized steps).</summary>
        public double Clock
        {
            get
            {
                if (Time.frameCount != clockFrame) UpdateClock();
                return clockValue;
            }
        }

        void UpdateClock()
        {
            clockFrame = Time.frameCount;
            double dsp = AudioSettings.dspTime, rt = Time.realtimeSinceStartupAsDouble;
            if (!clockInit || Math.Abs(dsp - rt - clockOffset) > 0.25)
            {
                clockInit = true;
                clockOffset = dsp - rt;
                lastDsp = dsp;
            }
            else if (dsp != lastDsp)
            {
                lastDsp = dsp;
                // A frame sees the DSP clock late, never early: the largest offset seen is the best estimate; drift slowly down.
                double sample = dsp - rt;
                clockOffset = sample > clockOffset ? sample : clockOffset + (sample - clockOffset) * 0.02;
            }
            clockValue = rt + clockOffset;
        }

        void Update()
        {
            if (FirstUpdateFrame < 0)
            {
                FirstUpdateFrame = Time.frameCount;
                FirstUpdateDelay = Time.realtimeSinceStartup - createdAt;
            }
            Upload();
            StartIntroIfReady();

            if (fadingOut)
            {
                // dt capped: a hitch frame can't turn the fade into a cut (the fade then just takes a little longer).
                fadeOut = Mathf.MoveTowards(fadeOut, 0f, Mathf.Min(Time.unscaledDeltaTime, 0.05f) / FadeOutSeconds);
                if (fadeOut <= 0f)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            float music = GameAudio.Music * fadeOut * fadeOut * BaseVolume;
            if (IntroPlaying)
            {
                float since = (float)(Clock - introStart);
                float build = Mathf.SmoothStep(0f, 1f, (since - BuildStart) / BuildSeconds);
                src[(int)TitleTheme.Part.IntroBase].volume = music * (0.8f + 0.2f * build);
                src[(int)TitleTheme.Part.IntroBuild].volume = music * build;
                introFilter.cutoffFrequency = 900f * Mathf.Pow(18f, build); // 900 Hz -> 16 kHz: the page "opens" in sound first
            }
            src[(int)TitleTheme.Part.Fill].volume = music;
            src[(int)TitleTheme.Part.Hit].volume = music;
            src[(int)TitleTheme.Part.Main].volume = music;
        }

        /// <summary>Moves finished parts into clips, a few chunks per frame within a small time budget (no hitch).</summary>
        void Upload()
        {
            double t0 = Time.realtimeSinceStartupAsDouble, deadline = t0 + UploadBudgetSeconds;
            bool any = false;
            for (int p = 0; p < TitleTheme.PartCount; p++)
            {
                if (complete[p]) continue;
                if (Volatile.Read(ref pcm[p]) == null) break; // parts arrive in order
                any = true;
                if (!UploadPart(p, deadline)) break;
            }
            if (any)
            {
                float ms = (float)((Time.realtimeSinceStartupAsDouble - t0) * 1000.0);
                MaxUploadMs = Mathf.Max(MaxUploadMs, ms);
                TotalUploadMs += ms;
            }
        }

        /// <summary>Copies chunks of a rendered part into its clip until done (true) or past the deadline (realtime seconds).</summary>
        bool UploadPart(int p, double deadline)
        {
            float[] data = Volatile.Read(ref pcm[p]);
            if (data == null) return false;
            int frames = data.Length / 2;
            if (!clips[p])
            {
                clips[p] = AudioClip.Create("TidyHero_Title_" + (TitleTheme.Part)p, frames, 2, TitleTheme.SampleRate, false);
                src[p].clip = clips[p];
            }
            while (uploaded[p] < frames)
            {
                int n = Math.Min(ChunkFrames, frames - uploaded[p]);
                float[] buf = n == ChunkFrames ? (chunk ??= new float[ChunkFrames * 2]) : new float[n * 2];
                Array.Copy(data, uploaded[p] * 2, buf, 0, n * 2);
                clips[p].SetData(buf, uploaded[p]);
                uploaded[p] += n;
                if (Time.realtimeSinceStartupAsDouble > deadline) break;
            }
            complete[p] = uploaded[p] >= frames;
            return complete[p];
        }

        /// <summary>
        /// Schedules the drop on the intro's next half-bar at least <paramref name="lead"/> seconds from now: fill right before it,
        /// hit + main loop on it, the intro stops there. Returns its DSP time (also when called twice).
        /// </summary>
        public double ScheduleDrop(double lead)
        {
            if (DropScheduled || !CanDrop) return drop;
            double now = AudioSettings.dspTime, earliest = now + lead, d = earliest;
            if (IntroPlaying)
            {
                double half = TitleTheme.Bar * 0.5;
                d = introStart + Math.Max(0.0, Math.Ceiling((earliest - introStart) / half - 1e-6)) * half;
            }
            src[(int)TitleTheme.Part.Main].PlayScheduled(d);
            src[(int)TitleTheme.Part.Hit].PlayScheduled(d);
            AudioSource fill = src[(int)TitleTheme.Part.Fill];
            double fillStart = d - TitleTheme.FillSeconds;
            if (fillStart < now + 0.03)
            {
                // Less time than the fill is long: start into it (only when someone asks with a short lead).
                double skip = now + 0.03 - fillStart;
                fill.timeSamples = Mathf.Clamp((int)(skip * TitleTheme.SampleRate), 0, clips[(int)TitleTheme.Part.Fill].samples - 1);
                fillStart = now + 0.03;
            }
            fill.PlayScheduled(fillStart);
            if (IntroPlaying)
            {
                src[(int)TitleTheme.Part.IntroBase].SetScheduledEndTime(d);
                src[(int)TitleTheme.Part.IntroBuild].SetScheduledEndTime(d);
            }
            drop = d;
            ScheduledAtDsp = now;
            return d;
        }

        /// <summary>The shift starts (or a slot loads): fade out under the black wipe, then go.</summary>
        public void FadeOut()
        {
            fadingOut = true;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            for (int p = 0; p < src.Length; p++)
            {
                if (src[p]) src[p].Stop();
                if (clips[p]) Destroy(clips[p]);
            }
        }
    }
}
