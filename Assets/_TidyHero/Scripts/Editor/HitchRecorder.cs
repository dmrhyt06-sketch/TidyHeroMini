using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Editor-only hitch catalogue (round 35, PERF). Turns the Profiler on (game only, no Editor profiling) and, from
    /// <see cref="EditorApplication.update"/>, reads every new profiler frame: frame time + the PlayerLoop / EditorLoop split
    /// for all frames, and for each frame over <see cref="SpikeMs"/> the main-thread tree (items >= 2 ms, 8 levels, GC alloc).
    /// PlayerLoop work also happens in a build; EditorLoop work (Inspector / Console repaints, asset DB) does not.
    /// Usage (eval): <c>TidyHero.EditorTools.HitchRecorder.Begin(@"C:\temp\perf")</c>, set <c>Phase</c> to label the
    /// stretch you are testing, then <c>End()</c> writes <c>frames.csv</c>, <c>spikes.txt</c>, <c>summary.txt</c>.
    /// </summary>
    public static class HitchRecorder
    {
        public static float SpikeMs = 33.4f;
        public static string Phase = "";
        public static bool Running { get; private set; }

        static string outDir;
        static int next;
        static readonly StringBuilder csv = new();
        static readonly StringBuilder spikes = new();
        static readonly List<float> frameMs = new(), playerMs = new();
        static readonly Dictionary<string, List<float>> byPhase = new();
        static readonly Dictionary<string, float[]> markerMax = new(); // name -> max ms, count of spikes it led
        static readonly List<int> kids = new();
        static int lostFrames;

        public static void Begin(string dir)
        {
            if (Running) End();
            outDir = dir;
            Directory.CreateDirectory(dir);
            csv.Clear(); spikes.Clear(); frameMs.Clear(); playerMs.Clear(); byPhase.Clear(); markerMax.Clear();
            lostFrames = 0;
            csv.AppendLine("frame,phase,frame_ms,player_ms,editor_ms,gc_kb");
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.profileEditor = false;
            UnityEngine.Profiling.Profiler.enabled = true;
            ProfilerDriver.enabled = true;
            next = -1;
            Running = true;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        public static string End()
        {
            if (!Running) return "not running";
            Poll();
            EditorApplication.update -= Poll;
            ProfilerDriver.enabled = false;
            Running = false;
            return Write();
        }

        /// <summary>Writes the files so far (keeps recording).</summary>
        public static string Flush() => Running ? Write() : "not running";

        static void Poll()
        {
            if (!ProfilerDriver.enabled) return;
            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex - 1;
            if (last < 0) return;
            if (next < 0) next = first;
            if (next < first) { lostFrames += first - next; next = first; }
            for (; next <= last; next++) Read(next);
        }

        static void Read(int f)
        {
            float frame, player = 0f, editor = 0f, gc = 0f;
            using (RawFrameDataView raw = ProfilerDriver.GetRawFrameDataView(f, 0))
            {
                if (raw == null || !raw.valid) return;
                frame = raw.frameTimeMs;
                int n = raw.sampleCount, i = 1;
                while (i < n)
                {
                    string name = raw.GetSampleName(i);
                    if (name == "PlayerLoop") player += raw.GetSampleTimeMs(i);
                    else if (name == "EditorLoop") editor += raw.GetSampleTimeMs(i);
                    i += 1 + raw.GetSampleChildrenCountRecursive(i);
                }
            }
            frameMs.Add(frame);
            playerMs.Add(player);
            if (!byPhase.TryGetValue(Phase, out List<float> pl)) byPhase[Phase] = pl = new List<float>();
            pl.Add(frame);
            if (frame >= SpikeMs) gc = Spike(f, frame, player, editor);
            csv.Append(f).Append(',').Append(Phase).Append(',').Append(frame.ToString("F2", Inv)).Append(',')
               .Append(player.ToString("F2", Inv)).Append(',').Append(editor.ToString("F2", Inv)).Append(',')
               .Append(gc.ToString("F0", Inv)).Append('\n');
        }

        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        static float Spike(int f, float frame, float player, float editor)
        {
            using HierarchyFrameDataView v = ProfilerDriver.GetHierarchyFrameDataView(f, 0,
                HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false);
            if (v == null || !v.valid) return 0f;
            int root = v.GetRootItemID();
            float gc = v.GetItemColumnDataAsFloat(root, HierarchyFrameDataView.columnGcMemory) / 1024f;
            spikes.Append($"f{f} [{Phase}] {frame:F1} ms (PlayerLoop {player:F1}, EditorLoop {editor:F1}, gc {gc:F0} KB)\n");
            Walk(v, root, 1);
            // Leader: follow the biggest child while it holds >= 60 % of its parent (the item that "is" the spike).
            string leader = null;
            float leaderMs = 0f, cur = frame;
            int id = root;
            for (int d = 0; d < 14; d++)
            {
                kids.Clear();
                v.GetItemChildren(id, kids);
                int best = -1; float bt = 0f;
                foreach (int k in kids)
                {
                    float t = v.GetItemColumnDataAsFloat(k, HierarchyFrameDataView.columnTotalTime);
                    if (t > bt) { bt = t; best = k; }
                }
                if (best < 0 || bt < cur * 0.6f) break;
                id = best; cur = bt;
                string n = v.GetItemName(best);
                if (n != "PlayerLoop" && n != "EditorLoop") { leader = n; leaderMs = bt; }
            }
            if (leader != null)
            {
                if (!markerMax.TryGetValue(leader, out float[] a)) markerMax[leader] = a = new float[3];
                a[0] = Mathf.Max(a[0], leaderMs); a[1]++; a[2] += leaderMs;
            }
            return gc;
        }

        // Prints items >= 2 ms, 9 levels deep.
        static void Walk(HierarchyFrameDataView v, int id, int depth)
        {
            var mine = new List<int>();
            v.GetItemChildren(id, mine);
            foreach (int k in mine)
            {
                float t = v.GetItemColumnDataAsFloat(k, HierarchyFrameDataView.columnTotalTime);
                if (t < 2f) continue;
                string name = v.GetItemName(k);
                float gc = v.GetItemColumnDataAsFloat(k, HierarchyFrameDataView.columnGcMemory) / 1024f;
                spikes.Append(' ', depth * 2).Append(name).Append(' ').Append(t.ToString("F1", Inv)).Append(" ms");
                if (gc >= 64f) spikes.Append(" gc ").Append(gc.ToString("F0", Inv)).Append(" KB");
                spikes.Append('\n');
                if (depth < 9) Walk(v, k, depth + 1);
            }
        }

        static string Stats(List<float> l)
        {
            if (l.Count == 0) return "no frames";
            var s = new List<float>(l);
            s.Sort();
            double sum = 0; int o33 = 0, o50 = 0, o100 = 0, o500 = 0;
            foreach (float x in s) { sum += x; if (x > 33.4f) o33++; if (x > 50f) o50++; if (x > 100f) o100++; if (x > 500f) o500++; }
            int n1 = Mathf.Max(1, s.Count / 100);
            double low = 0; for (int i = s.Count - n1; i < s.Count; i++) low += s[i];
            low /= n1;
            return $"{s.Count} frames, {sum / 1000.0:F0} s, avg {sum / s.Count:F1} ms ({1000.0 * s.Count / sum:F0} fps), p50 {s[s.Count / 2]:F1}, " +
                   $"p99 {s[(int)(s.Count * 0.99f)]:F1}, 1% low {1000.0 / low:F0} fps ({low:F1} ms), max {s[s.Count - 1]:F0}, >33 {o33}, >50 {o50}, >100 {o100}, >500 {o500}";
        }

        static string Write()
        {
            var sb = new StringBuilder();
            sb.AppendLine("ALL (frame time): " + Stats(frameMs));
            sb.AppendLine("PlayerLoop only:  " + Stats(playerMs));
            if (lostFrames > 0) sb.AppendLine($"frames lost from the profiler history: {lostFrames}");
            foreach (var kv in byPhase) sb.AppendLine($"phase '{kv.Key}': {Stats(kv.Value)}");
            sb.AppendLine("spike leaders (item holding >= 60 % of its parent down from the frame; max / count / sum):");
            var l = new List<KeyValuePair<string, float[]>>(markerMax);
            l.Sort((x, y) => y.Value[2].CompareTo(x.Value[2]));
            foreach (var kv in l) sb.AppendLine($"  {kv.Value[0],7:F0} ms  x{kv.Value[1],-4:F0} sum {kv.Value[2]:F0}  {kv.Key}");
            File.WriteAllText(Path.Combine(outDir, "summary.txt"), sb.ToString());
            File.WriteAllText(Path.Combine(outDir, "frames.csv"), csv.ToString());
            File.WriteAllText(Path.Combine(outDir, "spikes.txt"), spikes.ToString());
            return sb.ToString();
        }
    }
}
