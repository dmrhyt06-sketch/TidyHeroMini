using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TidyMini.EditorTools
{
    /// <summary>
    /// Renders a few views of the scene to PNG without opening a window (batch mode, GPU on):
    /// -executeMethod TidyMini.EditorTools.PreviewShots.Cli -shots &lt;folder&gt;
    /// </summary>
    public static class PreviewShots
    {
        public static void Cli()
        {
            string dir = null;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-shots") dir = args[i + 1];
            if (dir == null) { EditorApplication.Exit(1); return; }
            Directory.CreateDirectory(dir);

            EditorSceneManager.OpenScene(MiniSceneBuilder.ScenePath);
            var player = GameObject.Find("Player");
            if (player != null) player.SetActive(false);

            var go = new GameObject("Preview Camera");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.74f, 0.90f);

            Shot(cam, dir, "a_start", new Vector3(0, 1.65f, -6.5f), new Vector3(0, 0.3f, 1f));
            Shot(cam, dir, "b_west_stands", new Vector3(-5f, 1.65f, 0f), new Vector3(-11.5f, 1.2f, 0f));
            Shot(cam, dir, "c_ember_close", new Vector3(-9f, 1.65f, -4f), new Vector3(-11.5f, 1.3f, -4f));
            Shot(cam, dir, "d_tv", new Vector3(0, 1.65f, -3f), new Vector3(0, 2.4f, -9f));
            Shot(cam, dir, "e_east", new Vector3(5f, 1.65f, 0f), new Vector3(11.5f, 1.2f, 0f));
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
