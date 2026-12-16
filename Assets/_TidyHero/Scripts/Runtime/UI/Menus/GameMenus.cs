using System.Collections;
using TidyHero.Intro;
using TidyHero.Player;
using TidyHero.Save;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// Title screen (CONTINUE or NEW GAME / SAVES / SETTINGS / QUIT), the save slot screen, pause menu and
    /// settings. Creates the <see cref="SaveSystem"/>. Behind the title: the Great Hall (<see cref="TitleScene"/>). The title holds the elevator intro
    /// (<see cref="ElevatorIntroSequence.HoldAtStart"/>) until a shift starts; loading a slot with an unfinished
    /// shift reloads the scene and skips the ride (<see cref="SaveSlots.PendingShift"/>). Esc during play opens the pause menu
    /// (time stops; menus animate in unscaled time). While any menu is up the player is blocked through
    /// <see cref="FirstPersonController.ExternalUiOpen"/> (never through the cursor lock state).
    /// Runs before the player (execution order) so the Esc that closes a menu isn't seen twice.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public partial class GameMenus : MonoBehaviour
    {
        [SerializeField] FirstPersonController player;
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] ElevatorIntroSequence intro;
        [SerializeField] HudController hud;
        [SerializeField] Font comicFont;

        public enum Menu { None, Title, Pause, Settings, Saves }

        /// <summary>Set before reloading the scene to go straight into the elevator (New Shift).</summary>
        public static bool SkipTitleOnce;
        public static GameMenus Instance { get; private set; }

        /// <summary>The confirm text for leaving a finished floor (finish screen, pause menu, slot card).</summary>
        public const string NewShiftQuestion = "Start a new shift?\n<size=34>Your tidy floor will be messy again.</size>";

        public Menu Current { get; private set; }
        public SettingsScreen Settings => settings;
        public SlotScreen Slots => slots;
        public SaveSystem Saves => saves;

        RectTransform canvas, titleRoot, titleLogo, pauseRoot, pausePanel;
        Material logoMaterial;
        CanvasGroup titleGroup;
        ComicButton continueButton, savesButton, resumeButton, titleSettingsButton, pauseSettingsButton, pauseNewShift;
        ComicButton[] pauseColumn;
        SettingsScreen settings;
        SlotScreen slots;
        SaveSystem saves;
        TitleScene titleScene;
        Menu settingsReturn;
        int openedFrame = -1;
        bool starting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SkipTitleOnce = false;
            Instance = null;
        }

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            ComicTheme.SetDisplaySource(comicFont);
            UiKit.EnsureEventSystem();
            GameSettings.Load();
            Build();
            saves = gameObject.AddComponent<SaveSystem>();
            saves.Init(player, interactor, intro, hud);
            gameObject.AddComponent<TidyHero.Audio.GameMusic>().Init(intro);

            bool title = !SkipTitleOnce;
            SkipTitleOnce = false;
            if (title) ShowTitle();
        }

        void Start() => GameSettings.ApplyAll(player);

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (logoMaterial) Destroy(logoMaterial);
            Time.timeScale = 1f;
        }

        void Update()
        {
            if (titleRoot && titleRoot.gameObject.activeSelf) LayoutTitleLogo();
            if (!player || player.Controls == null) return;
            // Back / close: Esc, gamepad B or START (PlayerControls.MenuBack).
            bool esc = player.Controls.MenuBack.WasPressedThisFrame() && Time.frameCount != openedFrame;
            if (NewShiftConfirmOpen)
            {
                if (esc) CloseNewShiftConfirm();
                else KeepConfirmFocus();
                return;
            }
            switch (Current)
            {
                case Menu.Settings:
                    if (esc && !settings.HandleBack()) CloseSettings(); // the CUSTOMIZE page closes first
                    break;
                case Menu.Saves:
                    if (esc && !starting)
                    {
                        if (slots.ConfirmOpen) slots.CloseConfirm();
                        else CloseSaves();
                    }
                    break;
                case Menu.Pause:
                    if (esc) Resume();
                    else RefreshControlKeys();
                    break;
                case Menu.None:
                    if (player.Paused) OpenPause();
                    break;
            }
            KeepFocus();
        }

        Selectable pendingFocus;
        int pendingFocusFrame;

        /// <summary>Focus a control on the next frame (the EventSystem drops selections made during scene load).</summary>
        void FocusSoon(Selectable s)
        {
            pendingFocus = s;
            pendingFocusFrame = Time.frameCount;
            ComicKit.Focus(s);
        }

        /// <summary>Keyboard users always have something focused: arrows/Enter re-focus the screen's first control.</summary>
        void KeepFocus()
        {
            if (pendingFocus && Time.frameCount > pendingFocusFrame)
            {
                ComicKit.Focus(pendingFocus);
                pendingFocus = null;
            }
            if (Current == Menu.None || starting) return;
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (!es || (es.currentSelectedGameObject && es.currentSelectedGameObject.activeInHierarchy)) return;
            // Keyboard arrows / Enter / Tab or gamepad D-pad / stick / A.
            if (Player.GameInput.NavPressedThisFrame())
                ComicKit.Focus(Current switch
                {
                    Menu.Title => continueButton,
                    Menu.Pause => resumeButton,
                    Menu.Saves => slots.BackButton,
                    _ => settings.FocusTarget,
                });
        }

        // ---------------- Title ----------------

        void ShowTitle()
        {
            if (intro) intro.HoldAtStart = true;
            titleScene = TitleScene.Create(player);
            Current = Menu.Title;
            titleRoot.gameObject.SetActive(true);
            if (player) player.ExternalUiOpen = true;
            openedFrame = Time.frameCount;
            RefreshTitle();
            StartCoroutine(UiAnim.PopIn(titleLogo, null, 0.4f, 0.4f));
            FocusSoon(continueButton);
        }

        /// <summary>CONTINUE when any save exists, else NEW GAME.</summary>
        void RefreshTitle()
        {
            continueButton.Label.text = SaveSlots.AnyExists() ? "CONTINUE" : "NEW GAME";
        }

        /// <summary>
        /// Starts the elevator ride with the active slot (no slot: the first free one is used at the first save).
        /// Tests call this; players go through <see cref="Continue"/> / the slot screen.
        /// </summary>
        public void Play()
        {
            if ((Current != Menu.Title && Current != Menu.Saves) || starting) return;
            // Never start a fresh heap over a finished floor by accident: that takes the explicit NEW SHIFT.
            int active = SaveSlots.ActiveSlot;
            if (active > 0 && SaveSlots.ReadMeta(active) is { floorFinished: true }) { LoadSlot(active); return; }
            StartCoroutine(PlayRoutine());
        }

        /// <summary>Title CONTINUE: the most recently played slot (its shift if one is open); NEW GAME when there is none.</summary>
        public void Continue()
        {
            if (Current != Menu.Title || starting) return;
            int slot = SaveSlots.MostRecentSlot();
            if (slot > 0) LoadSlot(slot);
            else NewGame(SaveSlots.FirstEmptySlot() > 0 ? SaveSlots.FirstEmptySlot() : 1);
        }

        /// <summary>Loads a slot: resumes its shift or finished floor (scene reload, no ride), or starts a new shift with the ride.</summary>
        public void LoadSlot(int slot)
        {
            if ((Current != Menu.Title && Current != Menu.Saves) || starting) return;
            SlotMeta meta = SaveSlots.ReadMeta(slot);
            if (meta == null) { NewGame(slot); return; }
            bool hasFloor = meta.shiftInProgress || meta.floorFinished;
            ShiftState shift = hasFloor ? SaveSlots.ReadShift(slot) : null;
            if (hasFloor && shift == null) Debug.LogWarning($"[TidyHero] Save: the shift in slot {slot} could not be read; starting a new shift");
            if (slot != SaveSlots.ActiveSlot)
            {
                SaveSlots.SetActive(slot);
                saves.ActiveSlotChanged();
            }
            saves.TouchActive();
            Debug.Log($"[TidyHero] Save: loading slot {slot} ({(shift != null ? $"{(shift.finished ? "finished floor" : "resuming a shift")}, {shift.PlacedCount} items placed" : "new shift")})");
            if (shift != null) StartCoroutine(ResumeRoutine(shift));
            else StartCoroutine(PlayRoutine());
        }

        /// <summary>A fresh profile in that slot (wiping what was there), then the elevator ride.</summary>
        public void NewGame(int slot)
        {
            if ((Current != Menu.Title && Current != Menu.Saves) || starting || slot < 1) return;
            SaveSlots.CreateNew(slot);
            SaveSlots.SetActive(slot);
            saves.ActiveSlotChanged();
            StartCoroutine(PlayRoutine());
        }

        /// <summary>Slot card NEW SHIFT (already confirmed): forgets that slot's finished floor, keeps its profile, starts the ride.</summary>
        public void NewShiftInSlot(int slot)
        {
            if (Current != Menu.Saves || starting || slot < 1) return;
            if (slot != SaveSlots.ActiveSlot)
            {
                SaveSlots.SetActive(slot);
                saves.ActiveSlotChanged();
            }
            saves.DiscardFloor();
            Debug.Log($"[TidyHero] Save: new shift in slot {slot} (collection, credits and upgrades kept)");
            StartCoroutine(PlayRoutine());
        }

        // ---------------- New shift from a finished floor (finish screen, pause menu) ----------------

        RectTransform newShiftRoot, newShiftPanel;
        ComicButton newShiftNo;
        Selectable newShiftReturn;

        public bool NewShiftConfirmOpen => newShiftRoot && newShiftRoot.gameObject.activeSelf;

        /// <summary>Asks before leaving the tidy floor; the safe answer has the focus.</summary>
        public void AskNewShift(Selectable returnTo = null)
        {
            if (NewShiftConfirmOpen || starting) return;
            newShiftReturn = returnTo;
            openedFrame = Time.frameCount;
            newShiftRoot.gameObject.SetActive(true);
            newShiftRoot.SetAsLastSibling();
            StartCoroutine(UiAnim.PopIn(newShiftPanel, null, 0.2f, 0.7f));
            ComicKit.Focus(newShiftNo);
        }

        public void CloseNewShiftConfirm()
        {
            if (!NewShiftConfirmOpen) return;
            newShiftRoot.gameObject.SetActive(false);
            openedFrame = Time.frameCount;
            if (newShiftReturn && newShiftReturn.gameObject.activeInHierarchy) ComicKit.Focus(newShiftReturn);
        }

        /// <summary>YES: the profile is saved, the floor forgotten, and the scene reloads into the elevator.</summary>
        public void ConfirmNewShift()
        {
            if (!NewShiftConfirmOpen) return;
            newShiftRoot.gameObject.SetActive(false);
            starting = true;
            if (saves) saves.DiscardFloor();
            Debug.Log("[TidyHero] Save: new shift started (collection, credits and upgrades kept)");
            Time.timeScale = 1f;
            SkipTitleOnce = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void KeepConfirmFocus()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (!es || (es.currentSelectedGameObject && es.currentSelectedGameObject.activeInHierarchy)) return;
            if (Player.GameInput.NavPressedThisFrame()) ComicKit.Focus(newShiftNo);
        }

        void BuildNewShiftConfirm()
        {
            newShiftRoot = ComicKit.Backdrop("NewShiftConfirm", canvas, 0.5f);
            ComicShape p = ComicKit.Panel("Dialog", newShiftRoot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 400f));
            newShiftPanel = p.rectTransform;
            newShiftPanel.localRotation = Quaternion.Euler(0f, 0f, 1f);
            ComicKit.Tab(newShiftPanel, "ARE YOU SURE?", ComicTheme.Red, fontSize: 28f);
            ComicKit.Text("Text", newShiftPanel, new Vector2(0.5f, 0.5f), new Vector2(0f, 50f), new Vector2(800f, 170f), 46f, TextAlignmentOptions.Center).text = NewShiftQuestion;
            ComicButton yes = ComicKit.Button("Yes", newShiftPanel, new Vector2(0.5f, 0f), new Vector2(-150f, 76f), new Vector2(240f, 84f), "YES", ConfirmNewShift,
                                              ComicTheme.Red, 48f);
            newShiftNo = ComicKit.Button("No", newShiftPanel, new Vector2(0.5f, 0f), new Vector2(150f, 76f), new Vector2(240f, 84f), "NO", CloseNewShiftConfirm,
                                         ComicTheme.Yellow, 48f);
            ComicKit.LinkHorizontal(new Selectable[] { yes, newShiftNo });
            newShiftRoot.gameObject.SetActive(false);
        }

        /// <summary>The visible menu (title or slot screen) pops away, the screen dips to black and the elevator ride starts.</summary>
        IEnumerator PlayRoutine()
        {
            starting = true;
            ComicKit.Focus(null);
            yield return HideMenuForStart();
            CloseTitleScene();
            Current = Menu.None;
            if (player) player.ExternalUiOpen = false;
            if (intro) intro.ReleaseHold();
            else if (hud) hud.FadeTo(0f, 0.6f);
            starting = false;
        }

        /// <summary>Resuming a shift: pop the menu away, fade to black, reload the scene with the shift pending.</summary>
        IEnumerator ResumeRoutine(ShiftState shift)
        {
            starting = true;
            ComicKit.Focus(null);
            yield return HideMenuForStart();
            yield return new WaitForSecondsRealtime(0.4f);
            SaveSlots.PendingShift = shift;
            SkipTitleOnce = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Back to the player's camera (the screen is black): the title's camera and dog are gone.</summary>
        void CloseTitleScene()
        {
            if (titleScene) titleScene.Close();
            titleScene = null;
        }

        IEnumerator HideMenuForStart()
        {
            if (hud) hud.FadeTo(1f, 0.35f); // black under the wipe, so nothing flashes when the title scene goes
            if (titleScene) titleScene.WipeOut();
            if (Current == Menu.Saves)
            {
                RectTransform r = slots.Root;
                yield return UiAnim.PopOut(r, null, 0.3f);
                slots.Close();
                r.localScale = Vector3.one;
            }
            else
            {
                titleGroup.interactable = false;
                yield return UiAnim.PopOut(titleRoot, titleGroup, 0.3f);
                titleRoot.gameObject.SetActive(false);
                titleRoot.localScale = Vector3.one;
                titleGroup.alpha = 1f;
                titleGroup.interactable = true;
            }
            while (titleScene && !titleScene.Covered) yield return null;
        }

        // ---------------- Saves ----------------

        public void OpenSaves()
        {
            if (Current != Menu.Title || starting) return;
            titleRoot.gameObject.SetActive(false);
            Current = Menu.Saves;
            openedFrame = Time.frameCount;
            slots.Open();
        }

        public void CloseSaves()
        {
            if (Current != Menu.Saves || starting) return;
            slots.Close();
            Current = Menu.Title;
            openedFrame = Time.frameCount;
            titleRoot.gameObject.SetActive(true);
            RefreshTitle();
            ComicKit.Focus(savesButton);
        }

        /// <summary>Pause menu SAVE GAME.</summary>
        public void SaveGame()
        {
            if (saves) saves.SaveManual();
        }

        // ---------------- Pause ----------------

        public void OpenPause()
        {
            if (Current != Menu.None) return;
            Current = Menu.Pause;
            openedFrame = Time.frameCount;
            if (player) player.ExternalUiOpen = true;
            Time.timeScale = 0f;
            LayoutPause(saves && saves.FloorFinished);
            RefreshControlKeys();
            pauseRoot.gameObject.SetActive(true);
            StartCoroutine(UiAnim.PopIn(pausePanel, null, 0.22f, 0.85f));
            ComicKit.Focus(resumeButton);
            if (saves) saves.Save("pause");
        }

        readonly System.Collections.Generic.List<(TextMeshProUGUI text, string key)> controlKeys = new();
        int controlKeysVersion = -1;

        /// <summary>The CONTROLS card shows the device in use (pad glyphs) and the player's bindings.</summary>
        void RefreshControlKeys()
        {
            if (controlKeysVersion == Player.GameInput.Version) return;
            controlKeysVersion = Player.GameInput.Version;
            foreach (var k in controlKeys) if (k.text) k.text.text = Player.GameInput.CardKey(k.key);
        }

        /// <summary>On a finished floor the column makes room for NEW SHIFT, right under RESUME.</summary>
        void LayoutPause(bool finishedFloor)
        {
            pauseNewShift.gameObject.SetActive(finishedFloor);
            var links = new System.Collections.Generic.List<Selectable>(pauseColumn);
            if (finishedFloor) links.Insert(1, pauseNewShift);
            // The column is centered in the 700 px panel.
            float first = finishedFloor ? 92f : 104f, other = finishedFloor ? 72f : 88f, gap = finishedFloor ? 18f : 20f;
            float y = -(700f - (first + (links.Count - 1) * (other + gap))) * 0.5f;
            for (int i = 0; i < links.Count; i++)
            {
                float h = i == 0 ? first : other;
                var r = (RectTransform)links[i].transform;
                r.anchoredPosition = new Vector2(0f, y - h * 0.5f);
                r.sizeDelta = new Vector2(440f, h);
                y -= h + gap;
            }
            ComicKit.LinkVertical(links);
            LinkPauseLinks(links[links.Count - 1]); // the WISHLIST / FEEDBACK row under the panel (GameMenus.Demo.cs)
        }

        public void Resume()
        {
            if (Current != Menu.Pause) return;
            pauseRoot.gameObject.SetActive(false);
            Current = Menu.None;
            Time.timeScale = 1f;
            ComicKit.Focus(null);
            if (player)
            {
                player.Resume();
                player.ExternalUiOpen = false;
            }
        }

        public void QuitToTitle()
        {
            if (saves) saves.SaveBlocking("quit to title");
            Time.timeScale = 1f;
            SkipTitleOnce = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void QuitGame()
        {
            if (saves && Current != Menu.Title && Current != Menu.Saves) saves.SaveBlocking("quit game");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------- Settings ----------------

        public void OpenSettings()
        {
            if (Current != Menu.Title && Current != Menu.Pause) return;
            settingsReturn = Current;
            (Current == Menu.Title ? titleRoot : pauseRoot).gameObject.SetActive(false);
            Current = Menu.Settings;
            openedFrame = Time.frameCount;
            settings.Open();
        }

        public void CloseSettings()
        {
            if (Current != Menu.Settings) return;
            settings.Close();
            Current = settingsReturn;
            openedFrame = Time.frameCount;
            if (Current == Menu.Title)
            {
                titleRoot.gameObject.SetActive(true);
                ComicKit.Focus(titleSettingsButton);
            }
            else
            {
                pauseRoot.gameObject.SetActive(true);
                ComicKit.Focus(pauseSettingsButton);
            }
        }

        // ---------------- Construction ----------------

        void Build()
        {
            canvas = UiKit.Canvas("Menu Canvas", transform, 60);
            BuildTitle();
            BuildPause();
            settings = gameObject.AddComponent<SettingsScreen>();
            settings.Build(canvas, player, CloseSettings);
            slots = gameObject.AddComponent<SlotScreen>();
            slots.Build(canvas, CloseSaves, LoadSlot, NewGame, NewShiftInSlot);
            BuildNewShiftConfirm();
        }

        /// <summary>Middle of the title's column, from the left edge (reference pixels).</summary>
        const float TitleColumnX = 500f;
        const float TitleLogoScale = 0.68f;
        /// <summary>Title logo: its bottom line (reference px above the screen middle), the gap kept to the screen top, its tallest height.</summary>
        const float TitleLogoBottom = 84f, TitleLogoTopMargin = 30f, TitleLogoMaxH = 430f;
        RectTransform titleLogoArt;
        float titleLogoAspect = 1.82f, titleLogoCanvasH = -1f;

        /// <summary>Sizes the title logo to the canvas height (reference units; 935 on 21:9, 1080 on 16:9). Cheap, runs only when it changes.</summary>
        void LayoutTitleLogo()
        {
            if (!titleLogoArt || !canvas) return;
            float ch = canvas.rect.height;
            if (Mathf.Abs(ch - titleLogoCanvasH) < 0.5f) return;
            titleLogoCanvasH = ch;
            float h = Mathf.Clamp(ch * 0.5f - TitleLogoTopMargin - TitleLogoBottom, 280f, TitleLogoMaxH);
            float hl = h / TitleLogoScale; // in the logo spot's local units
            titleLogoArt.sizeDelta = new Vector2(hl * titleLogoAspect, hl);
            titleLogoArt.anchoredPosition = new Vector2(0f, (TitleLogoBottom - 160f) / TitleLogoScale + hl * 0.5f);
        }

        /// <summary>The sticker under the logo: a different line every time the title screen comes up.</summary>
        static readonly string[] Taglines =
        {
            "EVEN HEROES HAVE TO TIDY UP", "THE REAL VILLAIN IS THE MESS", "THE CITY IS SAFE. THE FLOOR IS NOT.", "CAPES ON, SLEEVES UP!",
            "WHO LEFT A HAMMER ON THE SOFA?", "THE DOG DOES MORE THAN THE TEAM", "2,500 ITEMS. ZERO EXCUSES.", "THEY SAVE THE WORLD. YOU SWEEP IT.",
            "NO MASK NEEDED. MAYBE GLOVES.", "DUST BUNNIES FEAR YOU",
        };

        static string NextTagline()
        {
            int last = PlayerPrefs.GetInt("th.ui.tagline", -1);
            int next = last < 0 ? Random.Range(0, Taglines.Length) : (last + Random.Range(1, Taglines.Length)) % Taglines.Length; // never the same twice in a row
            PlayerPrefs.SetInt("th.ui.tagline", next);
            return Taglines[next];
        }

        void BuildTitle()
        {
            // The hall is the picture (TitleScene): logo and buttons stand in a column on the left, on an ink shade that
            // fades out toward the middle.
            titleRoot = ComicKit.Stretch("Title", canvas);
            titleGroup = titleRoot.gameObject.AddComponent<CanvasGroup>();
            var shade = ComicKit.Stretch("Shade", titleRoot).gameObject.AddComponent<TitleShade>();
            shade.raycastTarget = true; // full rect: blocks clicks like the other backdrops
            ComicShape shadeDots = ComicKit.StretchShape("ShadeDots", titleRoot, Color.white, 0f, ComicShapeKind.Dots, 0f, Vector2.zero);
            shadeDots.rectTransform.anchorMax = new Vector2(0.52f, 1f);
            shadeDots.SetHalftone(new Color(0.10f, 0.05f, 0.18f, 0.34f), 26f, 0f, 0.5f, new Vector2(-1f, 0.12f));

            // Logo + a tagline sticker under it. The logo stands on a fixed bottom line above the sticker and is as tall as the
            // screen allows (LayoutTitleLogo: ~426 px at 16:9, less on ultrawide so its top never leaves the screen); its
            // subtitle ribbon and the sticker keep ~30 px of air between them.
            RectTransform logoSpot = ComicKit.Rect("LogoSpot", titleRoot, new Vector2(0f, 0.5f), new Vector2(TitleColumnX, 160f), new Vector2(1160f, 740f));
            logoSpot.localScale = Vector3.one * TitleLogoScale;
            titleLogo = ComicKit.Rect("Logo", logoSpot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1160f, 740f));
            // The game's logo: the owner's TIDY HERO art with its subtitle ribbon "Tidy Up the Superhero Base" (round 35 art,
            // 1804 x 1241 incl. a 28 px clear margin for the ink outline), with the comic treatment of the models
            // (Resources/Shaders/ComicLogo.shader). The aspect comes from the texture.
            titleLogoArt = ComicKit.Rect("LogoArt", titleLogo, new Vector2(0.5f, 0.5f), new Vector2(0f, 176f), new Vector2(1000f, 550f));
            var logoArt = titleLogoArt.gameObject.AddComponent<RawImage>();
            logoArt.texture = Resources.Load<Texture2D>("UI/TidyHeroLogo");
            titleLogoAspect = logoArt.texture ? logoArt.texture.width / (float)logoArt.texture.height : 1.82f;
            titleLogoCanvasH = -1f;
            LayoutTitleLogo();
            logoArt.raycastTarget = false;
            Shader logoShader = Resources.Load<Shader>("Shaders/ComicLogo");
            if (logoShader) logoArt.material = logoMaterial = new Material(logoShader) { name = "ComicLogo", hideFlags = HideFlags.HideAndDontSave };

            ComicShape tag = ComicKit.Shape("Tagline", titleLogo, new Vector2(0.5f, 0.5f), new Vector2(0f, -185f), new Vector2(560f, 62f), ComicTheme.White,
                                            ComicShapeKind.RoundRect, ComicTheme.LineSmall, ComicTheme.DropSmall);
            tag.Corner = 6f;
            tag.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 2f);
            ComicKit.Text("Text", tag.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(540f, 56f), 42f, TextAlignmentOptions.Center).text =
                NextTagline();

            continueButton = ComicKit.Button("Continue", titleRoot, new Vector2(0f, 0.5f), new Vector2(TitleColumnX, -80f), new Vector2(440f, 92f), "CONTINUE", Continue,
                                             ComicTheme.Yellow, 60f);
            savesButton = ComicKit.Button("Saves", titleRoot, new Vector2(0f, 0.5f), new Vector2(TitleColumnX, -186f), new Vector2(360f, 74f), "SAVES", OpenSaves,
                                          ComicTheme.White, 44f);
            titleSettingsButton = ComicKit.Button("Settings", titleRoot, new Vector2(0f, 0.5f), new Vector2(TitleColumnX, -274f), new Vector2(360f, 74f), "SETTINGS",
                                                  OpenSettings, ComicTheme.White, 44f);
            ComicButton quit = ComicKit.Button("Quit", titleRoot, new Vector2(0f, 0.5f), new Vector2(TitleColumnX, -362f), new Vector2(360f, 74f), "QUIT", QuitGame,
                                               ComicTheme.White, 44f);
            BuildTitleLinks(new Selectable[] { continueButton, savesButton, titleSettingsButton, quit }); // links the column (+ demo WISHLIST NOW)

            ComicKit.Text("Version", titleRoot, new Vector2(1f, 0f), new Vector2(-36f, 30f), new Vector2(400f, 40f), 26f, TextAlignmentOptions.Right,
                          ComicTheme.White, pivot: new Vector2(1f, 0f)).text = $"DEMO  v{Application.version}";
            titleRoot.gameObject.SetActive(false);
        }

        void BuildPause()
        {
            pauseRoot = ComicKit.Backdrop("Pause", canvas);
            pausePanel = ComicKit.Rect("Group", pauseRoot, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1240f, 700f));

            ComicShape menu = ComicKit.Panel("Menu", pausePanel, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(620f, 700f), pivot: new Vector2(0f, 0.5f));
            ComicKit.Tab(menu.rectTransform, "PAUSED", ComicTheme.Red, fontSize: 30f);

            resumeButton = ComicKit.Button("Resume", menu.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(440f, 88f), "RESUME", Resume,
                                           ComicTheme.Yellow, 52f);
            ComicButton save = ComicKit.Button("Save", menu.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(440f, 76f), "SAVE GAME",
                                               SaveGame, ComicTheme.White, 42f);
            pauseSettingsButton = ComicKit.Button("Settings", menu.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -420f), new Vector2(440f, 76f), "SETTINGS",
                                                  OpenSettings, ComicTheme.White, 42f);
            ComicButton toTitle = ComicKit.Button("Title", menu.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -510f), new Vector2(440f, 76f), "QUIT TO TITLE",
                                                  QuitToTitle, ComicTheme.White, 42f);
            ComicButton quit = ComicKit.Button("Quit", menu.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -600f), new Vector2(440f, 76f), "QUIT GAME",
                                               QuitGame, ComicTheme.White, 42f);
            pauseColumn = new ComicButton[] { resumeButton, save, pauseSettingsButton, toTitle, quit };
            pauseNewShift = ComicKit.Button("NewShift", menu.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -292f), new Vector2(440f, 66f), "NEW SHIFT",
                                            () => AskNewShift(pauseNewShift), ComicTheme.White, 42f);
            BuildPauseLinks();
            LayoutPause(false);

            // Controls reference card.
            ComicShape card = ComicKit.Panel("Controls", pausePanel, new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(580f, 700f), ComicTheme.White,
                                             new Vector2(1f, 0.5f));
            ComicKit.Tab(card.rectTransform, "CONTROLS", ComicTheme.Blue, fontSize: 30f);
            (string key, string action)[] rows =
            {
                ("W A S D", "WALK"), ("SHIFT", "SPRINT"), ("CTRL / C", "CROUCH"), ("LMB / E", "GRAB · PUT AWAY"),
                ("RMB (HOLD)", "ROTATE ITEM"), ("WHEEL", "HOLD DISTANCE"), ("R / G", "NEXT ITEM · DROP"), ("TAB", "COLLECTION"),
                ("U", "UPGRADES"), ("ESC", "MENU"), ("M (HOLD) / H", "FLOOR STATUS · STRAY SCAN"),
                // Hero powers (once bought in the shop).
                ("F / Q", "VINE LASSO · LIGHTNING"), ("X", "SUPER VISION"),
            };
            // Demo: Lightning Delivery is full-version only (UpgradeDef.FullVersionOnly): the row names only what this build sells.
            bool vine = TidyHero.Upgrades.UpgradeCatalog.IsAvailable(TidyHero.Upgrades.UpgradeId.VineLasso);
            bool zap = TidyHero.Upgrades.UpgradeCatalog.IsAvailable(TidyHero.Upgrades.UpgradeId.Lightning);
            if (!(vine && zap))
            {
                int fq = System.Array.FindIndex(rows, r => r.key == "F / Q");
                if (vine) rows[fq] = ("F", "VINE LASSO");
                else if (zap) rows[fq] = ("Q", "LIGHTNING");
                else rows = System.Array.FindAll(rows, r => r.key != "F / Q");
            }
            for (int i = 0; i < rows.Length; i++)
            {
                float y = -350f + ((rows.Length - 1) * 0.5f - i) * 48f;
                TextMeshProUGUI keyText = ComicKit.Text("Key", card.rectTransform, new Vector2(0f, 1f), new Vector2(250f, y), new Vector2(230f, 46f), 29f,
                                                        TextAlignmentOptions.Right, ComicTheme.Red, pivot: new Vector2(1f, 0.5f));
                keyText.text = rows[i].key;
                controlKeys.Add((keyText, rows[i].key)); // gamepad glyphs / rebound keys: RefreshControlKeys
                ComicKit.Text("Action", card.rectTransform, new Vector2(0f, 1f), new Vector2(280f, y), new Vector2(290f, 46f), 29f, TextAlignmentOptions.Left,
                              pivot: new Vector2(0f, 0.5f)).text = rows[i].action;
            }
            pauseRoot.gameObject.SetActive(false);
        }
    }
}
