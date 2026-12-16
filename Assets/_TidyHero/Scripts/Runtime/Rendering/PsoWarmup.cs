using System;
using System.IO;
using TidyHero.Intro;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TidyHero.Rendering
{
    /// <summary>
    /// Pipeline-state (PSO) warm-up for builds. On D3D12 / Vulkan a build creates each shader variant's pipeline state the
    /// first time it is drawn (the Editor hides this with async shader compilation): the first X-ray, explosion or room
    /// view hitched. A <see cref="GraphicsStateCollection"/> recorded from real play (see <c>Editor/PsoCollectionTools.cs</c>,
    /// workflow in CLAUDE.md "PSO warm-up") lives in <c>Resources/PSO/</c>; this component warms it up progressively
    /// during the elevator ride (cab interior only = cheap frames), a few states per frame within a time budget, and
    /// finishes in the background at a smaller budget if the ride ends first. Once per launch.
    /// Tracing: start the player with <see cref="TraceArg"/> (or set <see cref="TraceInEditor"/>): every state drawn is
    /// recorded and saved on quit to <c>persistentDataPath/pso/</c> (merged with earlier traces of the same API +
    /// quality level); development builds also send it to a connected Editor.
    /// Created by itself after the first scene load (no scene object, no rebuild).
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class PsoWarmup : MonoBehaviour
    {
        public const string ResourceFolder = "PSO";
        public const string TraceArg = "-tidyhero-pso-trace";
        public const string TraceFolder = "pso";

        /// <summary>Editor only: record a trace in this Play session (menu TidyHero / PSO Warm-up).</summary>
        public static bool TraceInEditor;
        /// <summary>Main-thread budget per frame for warm-up calls during the ride / afterwards (ms).</summary>
        public static float RideBudgetMs = 6f, PlayBudgetMs = 1.25f;
        /// <summary>Editor: warm up too (tests the budgets; the Editor compiles shaders asynchronously anyway).</summary>
        public static bool WarmInEditor = true;

        public static PsoWarmup Instance { get; private set; }
        static bool doneThisLaunch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            doneThisLaunch = false;
            RideBudgetMs = 6f;
            PlayBudgetMs = 1.25f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance) return;
            var go = new GameObject("PSO Warm-up");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PsoWarmup>();
        }

        // ---------------- Hooks (tests / report) ----------------
        public string CollectionName { get; private set; } = "";
        public int Total { get; private set; }
        public int Done => collection ? collection.completedWarmupCount : 0;
        public bool Running => state == State.Running;
        public bool Finished => state == State.Finished;
        public string Status { get; private set; } = "waiting";
        public int Frames { get; private set; }
        public int RideFrames { get; private set; }
        public double CallMsMax { get; private set; }
        public double CallMsSum { get; private set; }
        public double CompleteMsMax { get; private set; }
        public float StartedAt { get; private set; } = -1f;
        public float FinishedAt { get; private set; } = -1f;
        public int Batch => batch;
        public bool Tracing => trace && trace.isTracing;
        public int TraceVariants => trace ? trace.variantCount : 0;

        enum State { Waiting, Running, Finished }
        State state;
        GraphicsStateCollection collection;
        GraphicsStateCollection trace;
        JobHandle handle;
        bool pending;
        int batch = 4;
        float msPerState = 1f;
        ElevatorIntroSequence intro;
        bool introSearched;
        readonly System.Diagnostics.Stopwatch watch = new();

        void Awake()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            StartTraceIfAsked();
            if (doneThisLaunch) { state = State.Finished; Status = "done earlier this launch"; return; }
            if (Application.isEditor && !WarmInEditor) { Finish("off in the Editor"); return; }
            collection = PickCollection();
            if (!collection) { Finish("no collection for " + SystemInfo.graphicsDeviceType + " / " + QualityName()); return; }
            Total = collection.totalGraphicsStateCount;
            CollectionName = collection.name;
            Status = "waiting for the ride";
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (pending) { handle.Complete(); pending = false; }
            if (Instance == this) Instance = null;
        }

        void OnSceneLoaded(Scene s, LoadSceneMode m) { intro = null; introSearched = false; }

        static string QualityName()
        {
            string[] names = QualitySettings.names;
            int q = QualitySettings.GetQualityLevel();
            return q >= 0 && q < names.Length ? names[q] : "";
        }

        /// <summary>The collection for this graphics API (and platform outside the Editor), preferring the quality level's own.</summary>
        static GraphicsStateCollection PickCollection()
        {
            GraphicsStateCollection[] all = Resources.LoadAll<GraphicsStateCollection>(ResourceFolder);
            GraphicsStateCollection best = null;
            int bestScore = -1;
            string quality = QualityName();
            foreach (GraphicsStateCollection c in all)
            {
                if (!c || c.graphicsDeviceType != SystemInfo.graphicsDeviceType) continue;
                bool samePlatform = c.runtimePlatform == Application.platform;
                // Only warm states traced on this platform: a player trace in the Editor (or the reverse) logs one
                // "RuntimePlatform mismatch" warning per state and warms nothing useful.
                if (!samePlatform) continue;
                int score = (c.qualityLevelName == quality ? 4 : 0) + (samePlatform ? 2 : 0) + (c.totalGraphicsStateCount > 0 ? 1 : 0);
                if (score > bestScore) { bestScore = score; best = c; }
            }
            foreach (GraphicsStateCollection c in all)
                if (c && c != best) Resources.UnloadAsset(c);
            return best;
        }

        void Update()
        {
            if (state == State.Finished) return;
            if (!introSearched) { intro = FindAnyObjectByType<ElevatorIntroSequence>(); introSearched = true; }
            bool holding = intro && intro.IsHolding; // title screen: the ride waits for PLAY
            bool ride = intro && intro.IsRunning && !holding;
            if (state == State.Waiting)
            {
                if (holding) return;
                state = State.Running;
                StartedAt = Time.realtimeSinceStartup;
                Status = ride ? "warming (ride)" : "warming";
                Debug.Log($"[TidyHero] PSO warm-up: {CollectionName}, {collection.variantCount} variants / {Total} states ({(ride ? "during the elevator ride" : "no ride: background budget")})");
            }

            Frames++;
            if (ride) RideFrames++;
            if (pending)
            {
                if (!handle.IsCompleted) return; // never wait on the main thread
                watch.Restart();
                handle.Complete();
                double c = watch.Elapsed.TotalMilliseconds;
                if (c > CompleteMsMax) CompleteMsMax = c;
                pending = false;
            }
            if (collection.isWarmedUp || collection.completedWarmupCount >= Total)
            {
                Finish($"done: {Done}/{Total} states in {Time.realtimeSinceStartup - StartedAt:F1} s, {Frames} frames ({RideFrames} in the ride), call max {CallMsMax:F2} ms");
                return;
            }

            float budget = ride ? RideBudgetMs : PlayBudgetMs;
            batch = Mathf.Clamp(Mathf.FloorToInt(budget / Mathf.Max(0.02f, msPerState)), 1, 64);
            int before = collection.completedWarmupCount;
            watch.Restart();
            handle = collection.WarmUpProgressively(batch, default);
            JobHandle.ScheduleBatchedJobs();
            double ms = watch.Elapsed.TotalMilliseconds;
            pending = true;
            CallMsSum += ms;
            if (ms > CallMsMax) CallMsMax = ms;
            // Main-thread cost per state, smoothed (the call itself does part of the work).
            int states = Mathf.Max(1, Mathf.Max(collection.completedWarmupCount - before, batch));
            float per = (float)ms / states;
            msPerState = ms > budget ? Mathf.Max(msPerState, per) : Mathf.Lerp(msPerState, per, 0.25f); // down fast, up slowly
        }

        void Finish(string why)
        {
            if (pending) { handle.Complete(); pending = false; }
            state = State.Finished;
            Status = why;
            doneThisLaunch = true;
            FinishedAt = Time.realtimeSinceStartup;
            if (collection) Debug.Log($"[TidyHero] PSO warm-up {why}");
            else Debug.Log($"[TidyHero] PSO warm-up skipped: {why}");
        }

        // ---------------- Tracing ----------------

        void StartTraceIfAsked()
        {
            bool ask = Application.isEditor ? TraceInEditor : Array.IndexOf(System.Environment.GetCommandLineArgs(), TraceArg) >= 0;
            if (!ask || trace) return;
            trace = new GraphicsStateCollection { name = "TidyHero PSO trace" };
            bool ok = trace.BeginTrace();
            Debug.Log($"[TidyHero] PSO trace {(ok ? "started" : "could not start")} ({SystemInfo.graphicsDeviceType}, {QualityName()})");
        }

        /// <summary>File name a trace of this API + quality level is saved under.</summary>
        public static string TraceFileName() =>
            $"TidyHero_{SystemInfo.graphicsDeviceType}_{QualityName()}_{(Application.isEditor ? "Editor" : Application.platform.ToString())}.graphicsstate";

        /// <summary>Stops the trace and writes it (merged with an earlier trace file); returns the path or null.</summary>
        public string SaveTrace()
        {
            if (!trace) return null;
            if (trace.isTracing) trace.EndTrace();
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, TraceFolder);
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, TraceFileName());
                int fresh = trace.variantCount;
                if (File.Exists(file))
                {
                    var old = new GraphicsStateCollection(file);
                    if (old.graphicsDeviceType == trace.graphicsDeviceType) trace.Append(old);
                    Destroy(old);
                }
                bool saved = trace.SaveToFile(file);
                if (Debug.isDebugBuild && !Application.isEditor) trace.SendToEditor(TraceFileName());
                Debug.Log($"[TidyHero] PSO trace {(saved ? "saved" : "NOT saved")}: {file} ({fresh} variants this session, {trace.variantCount} variants / {trace.totalGraphicsStateCount} states in the file)");
                return saved ? file : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[TidyHero] PSO trace could not be saved: {e.Message}");
                return null;
            }
        }

        void OnApplicationQuit()
        {
            if (trace) SaveTrace();
        }
    }
}
