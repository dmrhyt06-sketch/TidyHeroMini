using System;
using System.Collections.Generic;
using TidyHero.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// Settings (Audio / Graphics / Controls) built with the comic kit. Every change applies at once and is
    /// written to PlayerPrefs; <see cref="GameSettings"/> holds the values and keys. Opened by <see cref="GameMenus"/>.
    /// </summary>
    public class SettingsScreen : MonoBehaviour
    {
        static readonly string[] TabNames = { "AUDIO", "GRAPHICS", "CONTROLS", "COMFORT" };

        FirstPersonController player;
        Action onBack;
        RectTransform root, panel;
        readonly RectTransform[] pages = new RectTransform[4];
        readonly List<Selectable>[] pageControls = { new(), new(), new(), new() };
        ComicButton[] tabs;
        ComicButton resetButton, backButton;
        int tab;

        // Widgets
        ComicSlider master, music, effects, fov, sens;
        TextMeshProUGUI masterVal, musicVal, effectsVal, fovVal, sensVal;
        ComicStepper quality, displayMode, resolution;
        ComicToggle vsync, comic, invert;
        ComicStepper shadows;
        TextMeshProUGUI vsyncVal, comicVal, invertVal;
        List<Vector2Int> resolutions = new();

        public bool IsOpen => root && root.gameObject.activeSelf;
        public int CurrentTab => tab;

        public void Build(Transform canvas, FirstPersonController controller, Action back)
        {
            player = controller;
            onBack = back;
            root = ComicKit.Backdrop("Settings", canvas);
            ComicShape p = ComicKit.Panel("Panel", root, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1180f, 820f));
            panel = p.rectTransform;
            ComicKit.Tab(panel, "SETTINGS", ComicTheme.Red, fontSize: 30f);

            tabs = new ComicButton[TabNames.Length];
            for (int i = 0; i < TabNames.Length; i++)
            {
                int index = i;
                // four tabs: 250 wide, 270 apart (three were 270 / 300)
                tabs[i] = ComicKit.Button($"Tab{i}", panel, new Vector2(0.5f, 1f), new Vector2(-405f + i * 270f, -78f), new Vector2(250f, 70f), TabNames[i],
                                          () => SetTab(index, true), ComicTheme.White, 36f, sparks: false, small: true);
            }

            for (int i = 0; i < pages.Length; i++) pages[i] = ComicKit.Stretch($"Page{i}", panel);
            BuildAudio(pages[0], pageControls[0]);
            BuildGraphics(pages[1], pageControls[1]);
            BuildControls(pages[2], pageControls[2]);
            BuildComfort(pages[3], pageControls[3]);

            resetButton = ComicKit.Button("Reset", panel, new Vector2(0.5f, 0f), new Vector2(-230f, 70f), new Vector2(420f, 78f), "RESET TO DEFAULTS", ResetDefaults,
                                          ComicTheme.White, 36f);
            backButton = ComicKit.Button("Back", panel, new Vector2(0.5f, 0f), new Vector2(250f, 70f), new Vector2(300f, 78f), "BACK", () => onBack?.Invoke(),
                                         ComicTheme.Yellow, 42f);
            root.gameObject.SetActive(false);
        }

        public void Open()
        {
            root.gameObject.SetActive(true);
            RefreshValues();
            SetTab(tab, false);
            StartCoroutine(UiAnim.PopIn(panel, null, 0.22f, 0.9f));
            ComicKit.Focus(pageControls[tab].Count > 0 ? pageControls[tab][0] : backButton);
        }

        public void Close()
        {
            if (controlsScreen && controlsScreen.IsOpen) controlsScreen.Close();
            GameSettings.Save();
            root.gameObject.SetActive(false);
        }

        public void SetTab(int t, bool focus)
        {
            tab = Mathf.Clamp(t, 0, pages.Length - 1);
            for (int i = 0; i < pages.Length; i++) pages[i].gameObject.SetActive(i == tab);
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].Active = i == tab;
                tabs[i].BaseFill = i == tab ? ComicTheme.Yellow : ComicTheme.White;
                tabs[i].Refresh();
            }
            // Keyboard: tabs ↔ rows ↔ footer.
            List<Selectable> rows = pageControls[tab];
            var chain = new List<Selectable>(rows) { backButton };
            ComicKit.LinkVertical(chain, tabs[tab]);
            ComicKit.LinkHorizontal(tabs, rows.Count > 0 ? rows[0] : backButton);
            ComicKit.LinkHorizontal(new Selectable[] { resetButton, backButton });
            Navigation nb = backButton.navigation;
            nb.selectOnUp = rows.Count > 0 ? rows[^1] : tabs[tab];
            backButton.navigation = nb;
            Navigation nr = resetButton.navigation;
            nr.selectOnUp = nb.selectOnUp;
            resetButton.navigation = nr;
            if (focus) ComicKit.Focus(tabs[tab]);
        }

        void ResetDefaults()
        {
            GameSettings.ResetToDefaults(player);
            GameInput.StickSpeed = 1f; GameInput.SaveStickSpeed(); // button bindings: CUSTOMIZE > RESET TO DEFAULTS
            RefreshValues();
        }

        // ---------------- rows ----------------

        const float RowTop = 222f, RowStep = 78f, ControlX = 30f, ControlW = 410f;

        static float RowY(int i) => RowTop - i * RowStep;

        static void RowLabel(RectTransform page, int i, string text)
        {
            ComicKit.Text("Label", page, new Vector2(0.5f, 0.5f), new Vector2(-490f, RowY(i)), new Vector2(520f, 60f), 40f,
                          TextAlignmentOptions.Left, pivot: new Vector2(0f, 0.5f)).text = text;
        }

        ComicSlider SliderRow(RectTransform page, List<Selectable> list, int i, string label, float min, float max, float value, bool whole,
                              out TextMeshProUGUI valueText, Action<float> changed)
        {
            RowLabel(page, i, label);
            TextMeshProUGUI vt = ComicKit.Text("Value", page, new Vector2(0.5f, 0.5f), new Vector2(ControlX + ControlW + 52f, RowY(i)), new Vector2(120f, 56f), 38f,
                                               TextAlignmentOptions.Left, pivot: new Vector2(0f, 0.5f));
            ComicSlider s = ComicKit.Slider(label, page, new Vector2(0.5f, 0.5f), new Vector2(ControlX + ControlW * 0.5f, RowY(i)), ControlW, min, max, value,
                                            v => changed(v));
            s.wholeNumbers = whole;
            list.Add(s);
            valueText = vt;
            return s;
        }

        ComicToggle ToggleRow(RectTransform page, List<Selectable> list, int i, string label, out TextMeshProUGUI state, Action<bool> changed)
        {
            RowLabel(page, i, label);
            TextMeshProUGUI st = ComicKit.Text("State", page, new Vector2(0.5f, 0.5f), new Vector2(ControlX + 76f, RowY(i)), new Vector2(160f, 56f), 38f,
                                               TextAlignmentOptions.Left, pivot: new Vector2(0f, 0.5f));
            ComicToggle t = ComicKit.Toggle(label, page, new Vector2(0.5f, 0.5f), new Vector2(ControlX + 27f, RowY(i)), false, v =>
            {
                st.text = v ? "ON" : "OFF";
                changed(v);
            });
            list.Add(t);
            state = st;
            return t;
        }

        ComicStepper StepperRow(RectTransform page, List<Selectable> list, int i, string label, Action<int> changed)
        {
            RowLabel(page, i, label);
            ComicStepper s = ComicKit.Stepper(label, page, new Vector2(0.5f, 0.5f), new Vector2(ControlX + ControlW * 0.5f, RowY(i)), ControlW,
                                              Array.Empty<string>(), 0, changed);
            list.Add(s);
            return s;
        }

        void BuildAudio(RectTransform page, List<Selectable> list)
        {
            master = SliderRow(page, list, 0, "MASTER VOLUME", 0f, 1f, 1f, false, out masterVal, v =>
            {
                GameSettings.Master = v; masterVal.text = Percent(v); GameSettings.ApplyAudio();
            });
            music = SliderRow(page, list, 1, "MUSIC", 0f, 1f, 1f, false, out musicVal, v =>
            {
                GameSettings.Music = v; musicVal.text = Percent(v); GameSettings.ApplyAudio();
            });
            effects = SliderRow(page, list, 2, "SOUND EFFECTS", 0f, 1f, 1f, false, out effectsVal, v =>
            {
                GameSettings.Effects = v; effectsVal.text = Percent(v); GameSettings.ApplyAudio();
            });
            ComicKit.Text("Note", page, new Vector2(0.5f, 0.5f), new Vector2(0f, RowY(4)), new Vector2(980f, 60f), 30f, TextAlignmentOptions.Center,
                          ComicTheme.GreyDark).text = "SOUND EFFECTS ALSO COVER THE CITY OUTSIDE AND THE MENUS.";
        }

        void BuildGraphics(RectTransform page, List<Selectable> list)
        {
            quality = StepperRow(page, list, 0, "QUALITY", i => { GameSettings.Quality = i; GameSettings.ApplyGraphics(player); });
            displayMode = StepperRow(page, list, 1, "DISPLAY MODE", i => { GameSettings.DisplayMode = i; GameSettings.ApplyDisplay(); });
            resolution = StepperRow(page, list, 2, "RESOLUTION", i =>
            {
                if (i < 0 || i >= resolutions.Count) return;
                GameSettings.ResWidth = resolutions[i].x;
                GameSettings.ResHeight = resolutions[i].y;
                GameSettings.ApplyDisplay();
            });
            vsync = ToggleRow(page, list, 3, "VSYNC", out vsyncVal, v => { GameSettings.VSync = v; GameSettings.ApplyGraphics(player); });
            shadows = StepperRow(page, list, 4, "SHADOWS", i => { GameSettings.ShadowQuality = i; GameSettings.ApplyGraphics(player); });
            comic = ToggleRow(page, list, 5, "COMIC LOOK", out comicVal, v => { GameSettings.ComicLookOn = v; GameSettings.ApplyGraphics(player); });
            fov = SliderRow(page, list, 6, "FIELD OF VIEW", GameSettings.FovMin, GameSettings.FovMax, GameSettings.FovDefault, true, out fovVal, v =>
            {
                GameSettings.Fov = v; fovVal.text = $"{v:0}°"; GameSettings.ApplyFov(player);
            });
        }

        void BuildControls(RectTransform page, List<Selectable> list)
        {
            sens = SliderRow(page, list, 0, "MOUSE SENSITIVITY", GameSettings.SensMin, GameSettings.SensMax, 1f, false, out sensVal, v =>
            {
                v = Mathf.Round(v * 20f) / 20f;
                GameSettings.Sensitivity = v; sensVal.text = Times(v); GameSettings.ApplyControls(player);
            });
            invert = ToggleRow(page, list, 1, "INVERT LOOK Y", out invertVal, v => { GameSettings.InvertY = v; GameSettings.ApplyControls(player); });
            // Player help (ONBOARD): the guided start + stuck tips. Saved at once (Close also saves).
            tutorialHints = ToggleRow(page, list, 2, "TUTORIAL HINTS", out tutorialHintsVal, v => { GameSettings.TutorialHints = v; GameSettings.Save(); });
            // Gamepad (GAMEPAD agent): right stick look speed + the rebinding page.
            stickSpeed = SliderRow(page, list, 3, "STICK SPEED", GameInput.StickSpeedMin, GameInput.StickSpeedMax, 1f, false, out stickSpeedVal, v =>
            {
                v = Mathf.Round(v * 20f) / 20f;
                GameInput.StickSpeed = v; stickSpeedVal.text = Times(v); GameInput.SaveStickSpeed();
            });
            RowLabel(page, 4, "BUTTONS");
            customize = ComicKit.Button("Customize", page, new Vector2(0.5f, 0.5f), new Vector2(ControlX + ControlW * 0.5f, RowY(4)), new Vector2(ControlW, 62f),
                                        "CUSTOMIZE", OpenCustomize, ComicTheme.White, 34f, sparks: false, small: true);
            list.Add(customize);
            controlsScreen = gameObject.AddComponent<ControlsScreen>();
            controlsScreen.Build(root);
            controlsScreen.SetOnClosed(() => { if (IsOpen) ComicKit.Focus(customize); });
            // Gamepad vibration (HAPTICS agent): OFF / LOW / NORMAL; a change stops the motors at once.
            vibration = StepperRow(page, list, 5, "VIBRATION", i => { Haptics.SetLevel(i); GameSettings.Save(); });
        }

        ComicStepper vibration;
        public ComicStepper VibrationStepper => vibration;

        ComicSlider stickSpeed;
        TextMeshProUGUI stickSpeedVal;
        ComicButton customize;
        ControlsScreen controlsScreen;

        void OpenCustomize() => controlsScreen.Open();

        /// <summary>Esc / B in Settings: closes the CUSTOMIZE page first (or is swallowed while it listens). False = close Settings.</summary>
        public bool HandleBack()
        {
            if (controlsScreen && controlsScreen.IsOpen) { controlsScreen.Back(); return true; }
            return false;
        }

        /// <summary>The control that should hold the focus (pad / keyboard) when nothing is selected.</summary>
        public Selectable FocusTarget => controlsScreen && controlsScreen.IsOpen ? controlsScreen.FocusTarget : backButton;

        public ControlsScreen Customize => controlsScreen;

        ComicToggle tutorialHints;
        TextMeshProUGUI tutorialHintsVal;
        public ComicToggle TutorialHintsToggle => tutorialHints;

        // Comfort (COMFORT agent): values in Comfort, keys in GameSettings; each change applies on the next frame.
        ComicStepper shake, flashes, motion, crosshair;

        void BuildComfort(RectTransform page, List<Selectable> list)
        {
            shake = StepperRow(page, list, 0, "CAMERA SHAKE", i => SetComfort(i, Comfort.Flashes, Comfort.Motion, Comfort.Crosshair));
            flashes = StepperRow(page, list, 1, "FLASHES", i => SetComfort(Comfort.Shake, i, Comfort.Motion, Comfort.Crosshair));
            motion = StepperRow(page, list, 2, "VIEW BOB & HAND SWAY", i => SetComfort(Comfort.Shake, Comfort.Flashes, i, Comfort.Crosshair));
            crosshair = StepperRow(page, list, 3, "CROSSHAIR", i => SetComfort(Comfort.Shake, Comfort.Flashes, Comfort.Motion, i));
            colorAid = ToggleRow(page, list, 4, "COLOUR-BLIND AID", out colorAidVal, v => { Comfort.SetColorAid(v); GameSettings.Save(); });
            ComicKit.ReadableText("Note", page, new Vector2(0.5f, 0.5f), new Vector2(0f, RowY(5) - 30f), new Vector2(1040f, 110f), 24f,
                                  TextAlignmentOptions.Center, ComicTheme.InkSoft).text =
                "Colour-blind aid: each hero's gear gets its own pattern (Ember stripes, Tide waves, Grove dots, Spark zigzags, Team hexagons).";
        }

        ComicToggle colorAid;
        TextMeshProUGUI colorAidVal;
        public ComicToggle ColorAidToggle => colorAid;

        static void SetComfort(int shakeI, int flashI, int motionI, int crossI)
        {
            Comfort.Set(shakeI, flashI, motionI, crossI);
            GameSettings.Save();
        }

        public ComicStepper ShakeStepper => shake;
        public ComicStepper FlashStepper => flashes;
        public ComicStepper MotionStepper => motion;
        public ComicStepper CrosshairStepper => crosshair;

        static string Percent(float v) => $"{Mathf.RoundToInt(v * 100f)}%";
        static string Times(float v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "x";

        /// <summary>Puts the stored values into the widgets (without firing their change events).</summary>
        public void RefreshValues()
        {
            master.SetValueWithoutNotify(GameSettings.Master); masterVal.text = Percent(GameSettings.Master);
            music.SetValueWithoutNotify(GameSettings.Music); musicVal.text = Percent(GameSettings.Music);
            effects.SetValueWithoutNotify(GameSettings.Effects); effectsVal.text = Percent(GameSettings.Effects);

            var qNames = new string[QualitySettings.names.Length];
            for (int i = 0; i < qNames.Length; i++) qNames[i] = GameSettings.QualityName(i);
            quality.SetOptions(qNames, QualitySettings.GetQualityLevel());
            displayMode.SetOptions(new[] { "FULLSCREEN", "WINDOWED" }, GameSettings.DisplayMode);
            resolutions = GameSettings.Resolutions();
            var rNames = new string[resolutions.Count];
            for (int i = 0; i < rNames.Length; i++) rNames[i] = $"{resolutions[i].x} × {resolutions[i].y}";
            var want = new Vector2Int(GameSettings.ResWidth > 0 ? GameSettings.ResWidth : Screen.currentResolution.width,
                                      GameSettings.ResHeight > 0 ? GameSettings.ResHeight : Screen.currentResolution.height);
            int ri = resolutions.IndexOf(want);
            resolution.SetOptions(rNames, ri >= 0 ? ri : resolutions.Count - 1);

            SetToggle(vsync, vsyncVal, GameSettings.VSync);
            shadows.SetOptions(GameSettings.ShadowNames, GameSettings.ShadowQuality);
            SetToggle(comic, comicVal, GameSettings.ComicLookOn);
            fov.SetValueWithoutNotify(GameSettings.Fov); fovVal.text = $"{GameSettings.Fov:0}°";

            sens.SetValueWithoutNotify(GameSettings.Sensitivity); sensVal.text = Times(GameSettings.Sensitivity);
            SetToggle(invert, invertVal, GameSettings.InvertY);
            SetToggle(tutorialHints, tutorialHintsVal, GameSettings.TutorialHints);
            stickSpeed.SetValueWithoutNotify(GameInput.StickSpeed); stickSpeedVal.text = Times(GameInput.StickSpeed);
            vibration.SetOptions(Haptics.LevelNames, Haptics.Level);

            shake.SetOptions(Comfort.ShakeNames, Comfort.Shake);
            flashes.SetOptions(Comfort.FlashNames, Comfort.Flashes);
            motion.SetOptions(Comfort.MotionNames, Comfort.Motion);
            crosshair.SetOptions(Comfort.CrosshairNames, Comfort.Crosshair);
            SetToggle(colorAid, colorAidVal, Comfort.ColorAid);
        }

        static void SetToggle(Toggle t, TextMeshProUGUI state, bool on)
        {
            t.SetIsOnWithoutNotify(on);
            if (t.graphic) t.graphic.canvasRenderer.SetAlpha(on ? 1f : 0f);
            state.text = on ? "ON" : "OFF";
        }

        // ---------------- test hooks ----------------

        public ComicSlider MasterSlider => master;
        public ComicSlider SensitivitySlider => sens;
        public ComicSlider FovSlider => fov;
        public ComicToggle ComicToggle => comic;
        public ComicToggle InvertToggle => invert;
        public ComicStepper QualityStepper => quality;
        public ComicStepper ShadowStepper => shadows;
        public ComicButton BackButton => backButton;
    }
}
