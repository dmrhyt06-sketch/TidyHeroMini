#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TidyHero.Player;
using UnityEngine;
using UnityEngine.Profiling;

namespace TidyHero.Tidy
{
    /// <summary>
    /// Editor-only long-run soak test (eval scripts, no gameplay change). For <c>minutes</c> of real play it keeps the game
    /// busy like a player: an item into the hands every few seconds (<see cref="PlayerInteractor.AddToPile"/>), the player
    /// teleported in front of its rack looking at the slot, put away by the click path (<see cref="PlayerInteractor.Release"/>),
    /// sometimes dropped on the floor and placed afterwards; a world event every ~70 s (all kinds in turn), a Freckles extra every
    /// ~45 s (he works on his own), and every ~60 s one heap item deliberately "lost" (below the floor, into a closed room, onto a
    /// high ledge, into a closed room) to exercise <see cref="LostItemRescue"/>. Once per minute it samples frame time (avg, p95, max),
    /// GC / Mono / Unity memory, object counts, errors and warnings, rescues, saves and placements into <c>samples.csv</c>, plus
    /// <c>summary.txt</c> and <c>errors.txt</c>. Run under TIDYHERO_SAVE_ROOT (placing writes the slot).
    /// Usage (Play, gameplay running): <c>TidyHero.Tidy.LongRunTest.Begin(@"C:\temp\soak", 22)</c>; poll <c>Status</c>.
    /// Every 4th beat is a stack place (5 more items of that rack carried, one click). Development players: start with
    /// <c>-tidyhero-soak &lt;minutes&gt; &lt;outDir&gt;</c> (and TIDYHERO_SAVE_ROOT set): NEW GAME in slot 1, the soak, then quit
    /// (<see cref="Bootstrap"/>; never in release players). <c>frames.txt</c> = whole-run frame stats (avg, 1 % low, &gt;50 ms).
    /// </summary>
    public class LongRunTest : MonoBehaviour
    {
        public static bool Running { get; private set; }
        public static string Status { get; private set; } = "idle";
        /// <summary>Player soak (command line): quit when done.</summary>
        static bool quitWhenDone;
        readonly List<float> allFrames = new(200000);
        float sampleMs, sampleMaxMs;
        int stackBeats, stackPlaced;

        string outDir;
        float minutes;
        PlayerInteractor interactor;
        FirstPersonController player;
        Transform cam;
        readonly System.Random rng = new(34);

        int placedReal, placedFallback, drops, events, dogActs, lostPlanted, errors, exceptions, warnings;
        readonly Dictionary<string, int> errorKinds = new();
        readonly StringBuilder csv = new();
        readonly float[] frames = new float[20000];
        int frameCount;
        float startReal;
        readonly List<string> plantLog = new();

        public static void Begin(string outDir, float minutes = 22f)
        {
            if (Running) { Debug.LogWarning("[TidyHero] LongRunTest already running"); return; }
            var go = new GameObject("Long Run Test");
            var t = go.AddComponent<LongRunTest>();
            t.outDir = outDir;
            t.minutes = minutes;
            Running = true;
            Status = "starting";
            t.StartCoroutine(t.Run());
        }

        public static void Stop()
        {
            var t = FindAnyObjectByType<LongRunTest>();
            if (t) { t.StopAllCoroutines(); t.Finish("stopped"); }
        }

        void OnEnable() => Application.logMessageReceivedThreaded += OnLog;
        void OnDisable() => Application.logMessageReceivedThreaded -= OnLog;

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            lock (errorKinds)
            {
                if (type == LogType.Warning) warnings++;
                else if (type == LogType.Exception) exceptions++;
                else errors++;
                string key = type + ": " + (msg.Length > 160 ? msg.Substring(0, 160) : msg);
                errorKinds[key] = errorKinds.TryGetValue(key, out int n) ? n + 1 : 1;
            }
        }

        void Update()
        {
            if (!Running) return;
            float ms = Time.unscaledDeltaTime * 1000f;
            if (frameCount < frames.Length) frames[frameCount++] = ms;
            if (allFrames.Count < allFrames.Capacity) allFrames.Add(ms);
        }

        // ---------------- Development player: -tidyhero-soak <minutes> <outDir> ----------------

        public const string SoakArg = "-tidyhero-soak";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Application.isEditor || !Debug.isDebugBuild || quitWhenDone) return;
            string[] args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, SoakArg);
            if (i < 0) return;
            float min = 10f;
            string dir = Path.Combine(Application.persistentDataPath, "soak");
            if (i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float m)) min = m;
            if (i + 2 < args.Length && !args[i + 2].StartsWith("-")) dir = args[i + 2];
            quitWhenDone = true;
            Application.runInBackground = true;
            var go = new GameObject("Long Run Test Boot");
            DontDestroyOnLoad(go);
            go.AddComponent<LongRunTest>().StartCoroutine(BootRoutine(go, dir, min));
        }

        static IEnumerator BootRoutine(GameObject boot, string dir, float min)
        {
            Debug.Log($"[TidyHero] LongRunTest: player soak {min} min -> {dir} (save root override: {TidyHero.Save.SaveStorage.IsOverridden})");
            if (!TidyHero.Save.SaveStorage.IsOverridden) { Debug.LogWarning("[TidyHero] LongRunTest: TIDYHERO_SAVE_ROOT not set, soak refused"); Application.Quit(); yield break; }
            yield return new WaitForSecondsRealtime(4f);
            while (!TidyHero.UI.GameMenus.Instance) yield return null;
            TidyHero.UI.GameMenus.Instance.NewGame(1);
            var powers = FindAnyObjectByType<TidyHero.Upgrades.HeroPowers>();
            float t0 = Time.realtimeSinceStartup;
            while ((!powers || !powers.InGameplay) && Time.realtimeSinceStartup - t0 < 90f)
            {
                if (!powers) powers = FindAnyObjectByType<TidyHero.Upgrades.HeroPowers>();
                yield return null;
            }
            yield return new WaitForSecondsRealtime(3f);
            Begin(dir, min);
            Destroy(boot);
        }

        IEnumerator Run()
        {
            Directory.CreateDirectory(outDir);
            interactor = FindAnyObjectByType<PlayerInteractor>();
            player = FindAnyObjectByType<FirstPersonController>();
            if (!interactor || !player) { Finish("no player"); yield break; }
            cam = player.CameraTransform;
            startReal = Time.realtimeSinceStartup;
            csv.AppendLine("minute,frames,avg_ms,p95_ms,max_ms,over33,gc_mb,mono_used_mb,unity_alloc_mb,gfx_mb,gameobjects,materials,textures,meshes,errors,exceptions,warnings,rescued,placed,dog_delivered,saves,heap_awake,lost_cpu_ms,lost_cpu_max");
            Sample(0);
            float nextEvent = 20f, nextDog = 35f, nextLost = 30f, nextSample = 60f;
            int minute = 0, evIndex = 0, lostIndex = 0, dogIndex = 0;
            var director = FindAnyObjectByType<TidyHero.World.WorldEventDirector>();

            while (Time.realtimeSinceStartup - startReal < minutes * 60f)
            {
                float t = Time.realtimeSinceStartup - startReal;
                Status = $"{t / 60f:F1}/{minutes} min, placed {placedReal}+{placedFallback}, rescued {Rescued()}, errors {errors}+{exceptions}";
                if (t >= nextSample)
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    Sample(++minute);
                    sampleMs = (float)sw.Elapsed.TotalMilliseconds;
                    sampleMaxMs = Mathf.Max(sampleMaxMs, sampleMs);
                    nextSample += 60f;
                    WriteFiles(false);
                }
                if (t >= nextEvent && director)
                {
                    nextEvent += 70f;
                    var kind = (TidyHero.World.WorldEventDirector.EventKind)(evIndex++ % 9);
                    director.Trigger(kind);
                    events++;
                    Debug.Log($"[TidyHero] LongRunTest: event {kind}");
                }
                if (t >= nextDog)
                {
                    nextDog += 45f;
                    DogAct(dogIndex++);
                }
                if (t >= nextLost)
                {
                    nextLost += 60f;
                    PlantLost(lostIndex++);
                }
                yield return PlaceOne();
                yield return new WaitForSeconds(1.2f + (float)rng.NextDouble() * 1.5f);
            }
            Sample(++minute);
            Finish("done");
        }

        static int Rescued() => LostItemRescue.Instance ? LostItemRescue.Instance.Rescued : -1;

        IEnumerator PlaceOne()
        {
            MessGenerator mg = MessGenerator.Instance;
            if (!mg) yield break;
            IReadOnlyList<TidyItem> list = mg.PileItems;
            TidyItem item = null;
            DisplayFixture f = null;
            for (int tries = 0; tries < 40 && !item; tries++)
            {
                TidyItem c = list[rng.Next(list.Count)];
                if (!c || !c.CanBeGrabbed || !c.Definition || c.Body.isKinematic) continue;
                f = FixtureFor(c);
                if (f && f.FirstFreeSlotFor(c.Definition) >= 0) item = c;
            }
            if (!item) yield break; // suit pieces / full racks: skip this beat
            interactor.DropAll();
            interactor.AddToPile(item);
            // Every 4th beat: a stack place (up to 5 more items for the same rack carried, one click places them all).
            var extras = new List<TidyItem>();
            if (++stackBeats % 4 == 0)
                for (int tries = 0; tries < 400 && extras.Count < 5; tries++)
                {
                    TidyItem c = list[rng.Next(list.Count)];
                    if (!c || c == item || c.IsHeld || !c.CanBeGrabbed || !c.Definition || c.Body.isKinematic || !f.Accepts(c.Definition)) continue;
                    if (interactor.AddToPile(c, true)) extras.Add(c);
                }
            yield return null;
            int slot = f.NearestFreeSlotFor(item.Definition, f.SlotCenter(0));
            if (slot < 0) { interactor.DropAll(); yield break; }
            Vector3 c0 = f.CenterFor(slot, item.LocalBounds);
            Vector3 front = -f.transform.forward;
            Vector3 foot = new(c0.x + front.x * 1.6f, 0f, c0.z + front.z * 1.6f);
            bool drop = rng.NextDouble() < 0.12;
            player.Teleport(foot, 0f, 0f);
            yield return null;
            Vector3 dir = c0 - cam.position;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            player.Teleport(foot, yaw, pitch);
            for (int i = 0; i < 4; i++) yield return null;
            if (!drop && interactor.Held == item && interactor.PendingSpot)
            {
                interactor.Release();
                if (extras.Count > 0)
                {
                    for (int i = 0; i < 40 && interactor.StackPending > 0; i++) yield return null; // the cascade, 0.08 s per item
                    foreach (TidyItem e in extras) if (e && e.IsPlaced) stackPlaced++;
                    interactor.DropAll(); // whatever did not fit
                }
                if (item.IsPlaced) { placedReal++; yield break; }
            }
            // Dropped on the floor (or no target from here): it lands, then goes onto the rack like Freckles / Lightning do.
            interactor.DropAll();
            drops++;
            yield return new WaitForSeconds(0.6f);
            if (item && item.CanBeGrabbed && f.TryPlace(item)) placedFallback++;
        }

        static DisplayFixture FixtureFor(TidyItem item)
        {
            foreach (DisplayFixture f in DisplayFixture.All)
                if (f && f.Accepts(item.Definition)) return f;
            return null;
        }

        void DogAct(int i)
        {
            var dog = TidyHero.Upgrades.Dog.FrecklesDog.Instance;
            if (!dog) return;
            bool ok;
            switch (i % 4)
            {
                case 0: ok = dog.ForceZoomies(); break;
                case 1: ok = dog.ForceGift(); break;
                case 2: ok = dog.FireLaser(); break;
                default: ok = dog.ForceCheer(true); break;
            }
            dogActs++;
            Debug.Log($"[TidyHero] LongRunTest: Freckles act {i % 4} -> {ok}");
        }

        /// <summary>Deliberately loses one resting heap item (a different way each time).</summary>
        void PlantLost(int i)
        {
            MessGenerator mg = MessGenerator.Instance;
            if (!mg) return;
            IReadOnlyList<TidyItem> list = mg.PileItems;
            TidyItem it = null;
            for (int tries = 0; tries < 40 && !it; tries++)
            {
                TidyItem c = list[rng.Next(list.Count)];
                if (c && c.CanBeGrabbed && !c.Body.isKinematic) it = c;
            }
            if (!it) return;
            Vector3 p;
            string kind;
            switch (i % 5)
            {
                case 0: p = new Vector3(2f, -6f, 10f); kind = "below floor"; break;
                case 1: p = new Vector3(30f, 0.6f, 30f); kind = "outside the open rooms"; break;
                case 2: p = new Vector3(0f, 12f, 12f); kind = "above the dome"; break;
                case 3: p = HighLedge(); kind = "high ledge"; break;
                default: p = ClosedRoom(); kind = "closed room"; break;
            }
            it.Body.linearVelocity = Vector3.zero;
            it.Body.angularVelocity = Vector3.zero;
            it.transform.position = p;
            it.Body.position = p;
            lostPlanted++;
            plantLog.Add($"{Time.realtimeSinceStartup - startReal:F0}s {it.name} -> {kind} {p}");
            Debug.Log($"[TidyHero] LongRunTest: planted lost item {it.name} ({kind})");
        }

        /// <summary>The middle of a closed room (briefing).</summary>
        static Vector3 ClosedRoom()
        {
            var tracker = FindAnyObjectByType<TidyProgressTracker>();
            if (tracker)
                foreach (RoomZone r in tracker.Rooms)
                    if (r && r.RoomId == "briefing") return new Vector3(r.Bounds.center.x, 0.6f, r.Bounds.center.z);
            return new Vector3(22f, 0.6f, 25f);
        }

        /// <summary>On top of the hall's HQ screen frame / a tall decor top: found by a ray down from 4.6 m over the hall's side walls.</summary>
        static Vector3 HighLedge()
        {
            int mask = ~((1 << ItemPhysics.ItemLayer) | (1 << ItemPhysics.PlayerLayer));
            for (float x = -9.6f; x <= 9.6f; x += 0.4f)
                if (Physics.Raycast(new Vector3(x, 6.4f, 22.8f), Vector3.down, out RaycastHit h, 6.4f, mask, QueryTriggerInteraction.Ignore) && h.point.y > 2.6f)
                    return h.point + Vector3.up * 0.25f;
            return new Vector3(0f, 3.2f, 22.6f);
        }

        void Sample(int minute)
        {
            float avg = 0f, max = 0f, p95 = 0f;
            int over = 0, n = frameCount;
            if (n > 0)
            {
                var copy = new float[n];
                System.Array.Copy(frames, copy, n);
                System.Array.Sort(copy);
                for (int i = 0; i < n; i++) { avg += copy[i]; if (copy[i] > 33.4f) over++; }
                avg /= n;
                max = copy[n - 1];
                p95 = copy[Mathf.Min(n - 1, (int)(n * 0.95f))];
            }
            frameCount = 0;
            var lost = LostItemRescue.Instance;
            var tracker = FindAnyObjectByType<TidyProgressTracker>();
            var save = TidyHero.Save.SaveSystem.Instance;
            var dog = TidyHero.Upgrades.Dog.FrecklesDog.Instance;
            int awake = 0;
            if (MessGenerator.Instance)
                foreach (TidyItem it in MessGenerator.Instance.PileItems)
                    if (it && it.Body && !it.Body.isKinematic && !it.Body.IsSleeping()) awake++;
            csv.AppendLine(string.Join(",",
                minute, n, avg.ToString("F2", System.Globalization.CultureInfo.InvariantCulture), p95.ToString("F2", System.Globalization.CultureInfo.InvariantCulture), max.ToString("F1", System.Globalization.CultureInfo.InvariantCulture), over,
                (System.GC.GetTotalMemory(false) / 1048576f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture),
                (Profiler.GetMonoUsedSizeLong() / 1048576f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture),
                (Profiler.GetTotalAllocatedMemoryLong() / 1048576f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture),
                (Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture),
                Resources.FindObjectsOfTypeAll<GameObject>().Length,
                Resources.FindObjectsOfTypeAll<Material>().Length,
                Resources.FindObjectsOfTypeAll<Texture>().Length,
                Resources.FindObjectsOfTypeAll<Mesh>().Length,
                errors, exceptions, warnings,
                lost ? lost.Rescued : -1,
                tracker ? tracker.FilledSlots : -1,
                dog ? dog.Delivered : -1,
                save ? save.SaveCount : -1,
                awake,
                lost ? lost.CpuMs.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) : "",
                lost ? lost.CpuMaxMs.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) : ""));
        }

        void WriteFiles(bool final)
        {
            try
            {
                File.WriteAllText(Path.Combine(outDir, "samples.csv"), csv.ToString());
                var sb = new StringBuilder();
                lock (errorKinds) foreach (var kv in errorKinds) sb.AppendLine($"{kv.Value} x {kv.Key}");
                File.WriteAllText(Path.Combine(outDir, "errors.txt"), sb.ToString());
                var lost = LostItemRescue.Instance;
                var s = new StringBuilder();
                s.AppendLine($"status: {Status}{(final ? " (final)" : "")}");
                s.AppendLine($"minutes: {(Time.realtimeSinceStartup - startReal) / 60f:F1}");
                s.AppendLine($"placed by click: {placedReal}, dropped then placed: {placedFallback}, drops: {drops}, stack beats {stackBeats / 4} placed {stackPlaced} extra");
                s.AppendLine($"this test's own per-minute sample: last {sampleMs:F1} ms, max {sampleMaxMs:F1} ms (counted in the next minute's frames)");
                s.AppendLine("whole run: " + FrameStats(allFrames));
                s.AppendLine($"events: {events}, Freckles acts: {dogActs}, lost items planted: {lostPlanted}");
                if (lost)
                {
                    s.AppendLine($"rescued: {lost.Rescued} (notFinite {lost.RescuedFor(LostItemRescue.Reason.NotFinite)}, below {lost.RescuedFor(LostItemRescue.Reason.BelowFloor)}, above {lost.RescuedFor(LostItemRescue.Reason.AboveRooms)}, outside {lost.RescuedFor(LostItemRescue.Reason.OutsideTower)}, unreachable {lost.RescuedFor(LostItemRescue.Reason.Unreachable)})");
                    s.AppendLine($"reach tests {lost.ReachTests}, failures {lost.ReachFailures}, sweeps {lost.Sweeps}, floor cells {lost.FloorCells}, cpu avg {lost.CpuMs:F3} ms max {lost.CpuMaxMs:F2} ms");
                }
                s.AppendLine($"errors {errors}, exceptions {exceptions}, warnings {warnings}");
                foreach (string l in plantLog) s.AppendLine("  planted " + l);
                File.WriteAllText(Path.Combine(outDir, "summary.txt"), s.ToString());
            }
            catch (System.Exception e) { Debug.LogWarning("[TidyHero] LongRunTest: write failed " + e.Message); }
        }

        /// <summary>avg / fps, p50, p99, 1 % low (mean of the worst 1 %), max, frames over 33 / 50 / 100 / 500 ms.</summary>
        public static string FrameStats(List<float> l)
        {
            if (l.Count == 0) return "no frames";
            var s = new List<float>(l);
            s.Sort();
            double sum = 0; int o33 = 0, o50 = 0, o100 = 0, o500 = 0;
            foreach (float x in s) { sum += x; if (x > 33.4f) o33++; if (x > 50f) o50++; if (x > 100f) o100++; if (x > 500f) o500++; }
            int n1 = Mathf.Max(1, s.Count / 100);
            double low = 0; for (int i = s.Count - n1; i < s.Count; i++) low += s[i];
            low /= n1;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0} frames, {1:F0} s, avg {2:F1} ms ({3:F0} fps), p50 {4:F1}, p99 {5:F1}, 1% low {6:F0} fps ({7:F1} ms), max {8:F0}, >33 {9}, >50 {10}, >100 {11}, >500 {12}",
                s.Count, sum / 1000.0, sum / s.Count, 1000.0 * s.Count / sum, s[s.Count / 2], s[(int)(s.Count * 0.99f)], 1000.0 / low, low, s[s.Count - 1], o33, o50, o100, o500);
        }

        void Finish(string why)
        {
            Status = why + ": " + Status;
            WriteFiles(true);
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine(FrameStats(allFrames));
                sb.AppendLine($"editor {Application.isEditor}, version {Application.unityVersion}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, {Screen.width}x{Screen.height}, vsync {QualitySettings.vSyncCount}, targetFrameRate {Application.targetFrameRate}");
                File.WriteAllText(Path.Combine(outDir, "frames.txt"), sb.ToString());
                var raw = new StringBuilder(allFrames.Count * 7);
                foreach (float f in allFrames) raw.Append(f.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
                File.WriteAllText(Path.Combine(outDir, "frame_ms.txt"), raw.ToString());
            }
            catch (System.Exception e) { Debug.LogWarning("[TidyHero] LongRunTest: frames write failed " + e.Message); }
            Running = false;
            Debug.Log($"[TidyHero] LongRunTest {why}: {FrameStats(allFrames)}");
            Destroy(gameObject);
            if (quitWhenDone) Application.Quit();
        }
    }
}
#endif
