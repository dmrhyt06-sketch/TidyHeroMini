using System.Collections.Generic;
using TidyHero.Audio;
using TidyHero.Player;
using UnityEngine;

namespace TidyHero.UI
{
    /// <summary>
    /// Player settings, stored in PlayerPrefs (keys below) and applied at startup by <see cref="GameMenus"/>.
    /// </summary>
    public static class GameSettings
    {
        public const string KeyMaster = "th.audio.master";
        public const string KeyMusic = "th.audio.music";
        public const string KeyEffects = "th.audio.effects";
        public const string KeyQuality = "th.gfx.quality";        // index into QualitySettings.names, -1 = project default
        public const string KeyDisplayMode = "th.gfx.displayMode"; // 0 fullscreen (borderless), 1 windowed
        public const string KeyResWidth = "th.gfx.resWidth";       // 0 = desktop resolution
        public const string KeyResHeight = "th.gfx.resHeight";
        public const string KeyVSync = "th.gfx.vsync";
        public const string KeyShadows = "th.gfx.shadows";          // old on/off switch, only read to migrate
        public const string KeyShadowQuality = "th.gfx.shadowQuality"; // 0 low (sun only), 1 medium, 2 high
        public const string KeyComicLook = "th.gfx.comicLook";
        public const string KeyFov = "th.gfx.fov";
        public const string KeySensitivity = "th.ctl.sensitivity"; // multiplier of the controller's default
        public const string KeyInvertY = "th.ctl.invertY";
        // Comfort (values live in TidyHero.Player.Comfort): stepper indices, see Comfort.*Names
        public const string KeyShake = "th.comfort.shake";         // 0 on, 1 reduced, 2 off
        public const string KeyFlashes = "th.comfort.flashes";     // 0 normal, 1 reduced
        public const string KeyMotion = "th.comfort.motion";       // view bob & hand sway: 0 on, 1 reduced, 2 off
        public const string KeyCrosshair = "th.comfort.crosshair"; // 0 small, 1 normal, 2 large, 3 hidden
        public const string KeyColorAid = "th.comfort.colorAid";   // COLOUR-BLIND AID: 0 off (default), 1 on
        public const string KeyTutorialHints = "th.ui.tutorialHints"; // guided start + stuck tips (UI/Help/PlayerHelp), default on
        public const string KeyVibration = "th.ctl.vibration";     // gamepad VIBRATION (Player/Haptics): 0 off, 1 low, 2 normal (default)

        /// <summary>Guided start and the stuck helper's tips (Settings > Controls > TUTORIAL HINTS).</summary>
        public static bool TutorialHints = true;

        public const float FovMin = 60f, FovMax = 100f, FovDefault = 70f;
        public const float SensMin = 0.25f, SensMax = 3f;

        public static float Master = 1f, Music = 1f, Effects = 1f;
        public static int Quality = -1, DisplayMode, ResWidth, ResHeight;
        public static bool VSync = true, ComicLookOn = true, InvertY;
        public static int ShadowQuality = TidyHero.Environment.LampShadows.High;
        public static float Fov = FovDefault, Sensitivity = 1f;

        static int projectQuality = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            projectQuality = -1;
#if UNITY_EDITOR
            editorSaved = false;
            editorVSync.Clear();
#endif
        }

        /// <summary>Quality level the project starts with (the "default" of the Quality option).</summary>
        public static int DefaultQuality => projectQuality >= 0 ? projectQuality : QualitySettings.GetQualityLevel();

        public static void Load()
        {
            if (projectQuality < 0) projectQuality = QualitySettings.GetQualityLevel();
            Master = PlayerPrefs.GetFloat(KeyMaster, 1f);
            Music = PlayerPrefs.GetFloat(KeyMusic, 1f);
            Effects = PlayerPrefs.GetFloat(KeyEffects, 1f);
            Quality = PlayerPrefs.GetInt(KeyQuality, -1);
            DisplayMode = PlayerPrefs.GetInt(KeyDisplayMode, 0);
            ResWidth = PlayerPrefs.GetInt(KeyResWidth, 0);
            ResHeight = PlayerPrefs.GetInt(KeyResHeight, 0);
            VSync = PlayerPrefs.GetInt(KeyVSync, 1) != 0;
            int oldShadows = PlayerPrefs.GetInt(KeyShadows, 1);
            ShadowQuality = Mathf.Clamp(PlayerPrefs.GetInt(KeyShadowQuality, oldShadows != 0 ? 2 : 0), 0, 2);
            ComicLookOn = PlayerPrefs.GetInt(KeyComicLook, 1) != 0;
            Fov = Mathf.Clamp(PlayerPrefs.GetFloat(KeyFov, FovDefault), FovMin, FovMax);
            Sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeySensitivity, 1f), SensMin, SensMax);
            InvertY = PlayerPrefs.GetInt(KeyInvertY, 0) != 0;
            TutorialHints = PlayerPrefs.GetInt(KeyTutorialHints, 1) != 0;
            Comfort.Set(PlayerPrefs.GetInt(KeyShake, 0), PlayerPrefs.GetInt(KeyFlashes, 0), PlayerPrefs.GetInt(KeyMotion, 0),
                        PlayerPrefs.GetInt(KeyCrosshair, Comfort.CrosshairDefault));
            Comfort.SetColorAid(PlayerPrefs.GetInt(KeyColorAid, 0) != 0);
            Haptics.SetLevel(PlayerPrefs.GetInt(KeyVibration, Haptics.LevelDefault));
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(KeyMaster, Master);
            PlayerPrefs.SetFloat(KeyMusic, Music);
            PlayerPrefs.SetFloat(KeyEffects, Effects);
            PlayerPrefs.SetInt(KeyQuality, Quality);
            PlayerPrefs.SetInt(KeyDisplayMode, DisplayMode);
            PlayerPrefs.SetInt(KeyResWidth, ResWidth);
            PlayerPrefs.SetInt(KeyResHeight, ResHeight);
            PlayerPrefs.SetInt(KeyVSync, VSync ? 1 : 0);
            PlayerPrefs.SetInt(KeyShadowQuality, ShadowQuality);
            PlayerPrefs.SetInt(KeyComicLook, ComicLookOn ? 1 : 0);
            PlayerPrefs.SetFloat(KeyFov, Fov);
            PlayerPrefs.SetFloat(KeySensitivity, Sensitivity);
            PlayerPrefs.SetInt(KeyInvertY, InvertY ? 1 : 0);
            PlayerPrefs.SetInt(KeyTutorialHints, TutorialHints ? 1 : 0);
            PlayerPrefs.SetInt(KeyShake, Comfort.Shake);
            PlayerPrefs.SetInt(KeyFlashes, Comfort.Flashes);
            PlayerPrefs.SetInt(KeyMotion, Comfort.Motion);
            PlayerPrefs.SetInt(KeyCrosshair, Comfort.Crosshair);
            PlayerPrefs.SetInt(KeyColorAid, Comfort.ColorAid ? 1 : 0);
            PlayerPrefs.SetInt(KeyVibration, Haptics.Level);
            PlayerPrefs.Save();
        }

        public static void ResetToDefaults(FirstPersonController player)
        {
            Master = Music = Effects = 1f;
            Quality = -1;
            DisplayMode = 0;
            ResWidth = ResHeight = 0;
            VSync = ComicLookOn = true;
            ShadowQuality = TidyHero.Environment.LampShadows.High;
            Fov = FovDefault;
            Sensitivity = 1f;
            InvertY = false;
            TutorialHints = true;
            Comfort.Set(0, 0, 0, Comfort.CrosshairDefault);
            Comfort.SetColorAid(false);
            Haptics.SetLevel(Haptics.LevelDefault);
            Save();
            ApplyAll(player);
        }

        public static void ApplyAll(FirstPersonController player)
        {
            ApplyAudio();
            ApplyGraphics(player);
            ApplyControls(player);
        }

        public static void ApplyAudio() => GameAudio.Set(Master, Music, Effects);

        public static void ApplyGraphics(FirstPersonController player)
        {
            int q = Quality >= 0 && Quality < QualitySettings.names.Length ? Quality : DefaultQuality;
            if (QualitySettings.GetQualityLevel() != q)
            {
                RememberEditorState();
                QualitySettings.SetQualityLevel(q, true);
            }
            int vs = VSync ? 1 : 0;
            if (QualitySettings.vSyncCount != vs)
            {
                RememberEditorState();
                QualitySettings.vSyncCount = vs;
            }
            ApplyDisplay();
            if (ComicLook.Instance) ComicLook.Instance.SetOn(ComicLookOn);
            ApplyShadows(ShadowQuality);
            ApplyFov(player);
        }

        public static void ApplyFov(FirstPersonController player)
        {
            Camera cam = player && player.CameraTransform ? player.CameraTransform.GetComponent<Camera>() : Camera.main;
            if (cam) cam.fieldOfView = Fov;
        }

        public static void ApplyControls(FirstPersonController player)
        {
            if (!player) return;
            player.LookSensitivity = player.DefaultLookSensitivity * Sensitivity;
            player.InvertY = InvertY;
        }

        /// <summary>Window mode and resolution (players only: the Editor's Game view ignores them).</summary>
        public static void ApplyDisplay()
        {
            if (Application.isEditor) return;
            FullScreenMode mode = DisplayMode == 0 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            int w = ResWidth > 0 ? ResWidth : Display.main.systemWidth;
            int h = ResHeight > 0 ? ResHeight : Display.main.systemHeight;
            if (Screen.fullScreenMode != mode || Screen.width != w || Screen.height != h)
                Screen.SetResolution(w, h, mode);
        }

        /// <summary>Distinct screen sizes the display offers, smallest first.</summary>
        public static List<Vector2Int> Resolutions()
        {
            var list = new List<Vector2Int>();
            foreach (Resolution r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (v.x >= 800 && !list.Contains(v)) list.Add(v);
            }
            var current = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            if (list.Count == 0 || !list.Contains(current)) list.Add(current);
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }

        public static string QualityName(int index)
        {
            string n = index >= 0 && index < QualitySettings.names.Length ? QualitySettings.names[index] : "?";
            return n switch { "Mobile" => "LOW", "PC" => "HIGH", _ => n.ToUpperInvariant() };
        }

        // ---------------- Shadows (LampShadows: in memory only, the URP asset on disk is never touched) ----------------

        public static readonly string[] ShadowNames = { "LOW", "MEDIUM", "HIGH" };

        static void ApplyShadows(int level) => TidyHero.Environment.LampShadows.ApplyQuality(level);

        // ---------------- Editor: quality changes in Play mode would leak into ProjectSettings ----------------

#if UNITY_EDITOR
        static bool editorSaved;
        static int editorQuality;
        static readonly Dictionary<int, int> editorVSync = new();
#endif

        static void RememberEditorState()
        {
#if UNITY_EDITOR
            int level = QualitySettings.GetQualityLevel();
            if (!editorVSync.ContainsKey(level)) editorVSync[level] = QualitySettings.vSyncCount;
            if (editorSaved) return;
            editorSaved = true;
            editorQuality = level;
            Application.quitting += RestoreEditorState;
#endif
        }

#if UNITY_EDITOR
        static void RestoreEditorState()
        {
            Application.quitting -= RestoreEditorState;
            if (!editorSaved) return;
            foreach (var pair in editorVSync)
            {
                QualitySettings.SetQualityLevel(pair.Key, false);
                QualitySettings.vSyncCount = pair.Value;
            }
            QualitySettings.SetQualityLevel(editorQuality, true);
            editorVSync.Clear();
            editorSaved = false;
        }
#endif
    }
}
