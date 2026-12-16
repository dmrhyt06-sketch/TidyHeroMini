using System.IO;
using System.Text;
using TidyHero.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Menu TidyHero / PSO Warm-up: record and collect the pipeline-state collections <see cref="PsoWarmup"/> warms up in
    /// builds. Workflow (also in CLAUDE.md):
    /// 1. Build the player (any build; Development lets it also send the trace to a connected Editor).
    /// 2. Run it with <c>-tidyhero-pso-trace</c> and play through everything once per graphics API / quality level
    ///    (title, ride, every room, powers, Freckles, every F9 world event, menus, album, shop). Quit normally: the trace
    ///    is merged into <c>%USERPROFILE%/AppData/LocalLow/&lt;company&gt;/&lt;product&gt;/pso/</c>.
    /// 3. "Import Player Traces" copies those files into <c>Assets/_TidyHero/Resources/PSO/</c>; rebuild the player.
    /// An Editor trace ("Trace Next Play Session") only tests the pipeline: a player never uses an Editor collection.
    /// </summary>
    public static class PsoCollectionTools
    {
        const string Folder = "Assets/_TidyHero/Resources/PSO";
        const string Menu = "TidyHero/PSO Warm-up/";

        [MenuItem(Menu + "Trace Next Play Session (Editor test)")]
        static void ToggleEditorTrace()
        {
            PsoWarmup.TraceInEditor = !PsoWarmup.TraceInEditor;
            Debug.Log($"[TidyHero] PSO: Editor trace {(PsoWarmup.TraceInEditor ? "ON for the next Play session (saved on Play exit)" : "off")}");
        }

        [MenuItem(Menu + "Trace Next Play Session (Editor test)", true)]
        static bool ToggleEditorTraceCheck()
        {
            UnityEditor.Menu.SetChecked(Menu + "Trace Next Play Session (Editor test)", PsoWarmup.TraceInEditor);
            return true;
        }

        /// <summary>The player's trace folder (persistentDataPath of a build: LocalLow/company/product/pso).</summary>
        public static string PlayerTraceFolder =>
            Path.Combine(Path.GetDirectoryName(Application.persistentDataPath) ?? "", PlayerSettings.productName, PsoWarmup.TraceFolder);

        [MenuItem(Menu + "Import Player Traces")]
        public static void ImportPlayerTraces() => Import(PlayerTraceFolder, false);

        [MenuItem(Menu + "Import Editor Trace (test only)")]
        static void ImportEditorTrace() => Import(Path.Combine(Application.persistentDataPath, PsoWarmup.TraceFolder), true);

        /// <summary>Copies *.graphicsstate files from a folder into Resources/PSO (player traces only unless editorToo).</summary>
        public static int Import(string from, bool editorToo)
        {
            if (!Directory.Exists(from)) { Debug.LogWarning($"[TidyHero] PSO: no trace folder at {from}"); return 0; }
            Directory.CreateDirectory(Folder);
            int n = 0;
            foreach (string file in Directory.GetFiles(from, "*.graphicsstate"))
            {
                bool editor = Path.GetFileNameWithoutExtension(file).EndsWith("_Editor");
                if (editor != editorToo) continue;
                string target = Path.Combine(Folder, Path.GetFileName(file));
                File.Copy(file, target, true);
                n++;
                Debug.Log($"[TidyHero] PSO: imported {file} -> {target}");
            }
            AssetDatabase.Refresh();
            LogCollections();
            return n;
        }

        [MenuItem(Menu + "Log Collections")]
        public static string LogCollections()
        {
            var sb = new StringBuilder("[TidyHero] PSO collections in Resources/PSO:\n");
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:GraphicsStateCollection", new[] { "Assets/_TidyHero/Resources" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var c = AssetDatabase.LoadAssetAtPath<GraphicsStateCollection>(p);
                if (!c) continue;
                count++;
                sb.AppendLine($"  {p}: {c.graphicsDeviceType}, {c.runtimePlatform}, quality '{c.qualityLevelName}', {c.variantCount} variants, {c.totalGraphicsStateCount} states");
            }
            if (count == 0) sb.AppendLine("  (none: builds skip the warm-up)");
            Debug.Log(sb.ToString());
            return sb.ToString();
        }
    }
}
