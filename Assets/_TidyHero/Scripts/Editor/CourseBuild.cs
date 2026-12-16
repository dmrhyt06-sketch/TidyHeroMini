using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Course build helpers for batch mode:
    /// -executeMethod TidyHero.EditorTools.CourseBuild.Windows      (release player into Builds/Windows)
    /// -executeMethod TidyHero.EditorTools.CourseBuild.WindowsDev   (development player into Builds/WindowsDev)
    /// -executeMethod TidyHero.EditorTools.CourseBuild.Shots -shots &lt;folder&gt;  (offscreen views of Main.unity)
    /// </summary>
    public static class CourseBuild
    {
        [MenuItem("TidyHero/Course/Build Windows Player")]
        public static void Windows() => Player("Builds/Windows/TidyHeroMini.exe", BuildOptions.None);

        public static void WindowsDev() => Player("Builds/WindowsDev/TidyHeroMini.exe", BuildOptions.Development);

        static void Player(string path, BuildOptions options)
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = options,
            });
            Debug.Log($"[Course] Player build {path}: {report.summary.result}, {report.summary.totalErrors} errors, " +
                      $"{report.summary.totalSize / (1024 * 1024)} MB");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        public static void Shots()
        {
            string dir = null;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-shots") dir = args[i + 1];
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/_TidyHero/Scenes/Main.unity");

            var cam = new GameObject("Course Shot Camera").AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 2000f;
            foreach (var c in Object.FindObjectsByType<Camera>())
                if (c != cam) c.enabled = false;

            Shot(cam, dir, "hall_heap", new Vector3(0f, 1.65f, 3f), new Vector3(0f, 0.5f, 12f));
            Shot(cam, dir, "armory_island", new Vector3(-14f, 1.65f, 9.5f), new Vector3(-26f, 1f, 6.3f));
            Shot(cam, dir, "armory_door_from_hall", new Vector3(-4f, 1.65f, 7.5f), new Vector3(-12f, 1.4f, 7.5f));
            Shot(cam, dir, "hall_west_closed", new Vector3(-4f, 1.65f, 19.5f), new Vector3(-11f, 1.4f, 19.5f));
            Shot(cam, dir, "hall_east_closed", new Vector3(4f, 1.65f, 7.5f), new Vector3(11f, 1.4f, 7.5f));
            EditorApplication.Exit(0);
        }

        static void Shot(Camera cam, string dir, string name, Vector3 from, Vector3 at)
        {
            cam.transform.position = from;
            cam.transform.LookAt(at);
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
