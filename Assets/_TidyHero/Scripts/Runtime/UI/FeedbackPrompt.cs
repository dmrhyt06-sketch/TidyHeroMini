using System.Collections;
using TidyHero.Platform;
using TidyHero.Player;
using TidyHero.Tidy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// Demo only (<see cref="TidyHero.Upgrades.UpgradeCatalog.IsDemo"/>): after <see cref="PromptAfterSeconds"/> (20 min) of
    /// real play time a comic card slides in once and asks for a quick review / feedback. Play time is counted PER INSTALL
    /// (PlayerPrefs <c>th.demo.playSeconds</c>, all slots together: it asks the person, not the save) while a shift runs
    /// with the player in control (not paused, no menu / title / shop / album / finish screen, time running). The card
    /// waits for a calm moment (nothing placed for 2 s, no banner or TEAM-UP! stage), stays 15 s of play and never takes
    /// the cursor by itself: <see cref="OpenKey"/> opens it as a small menu (cursor free via
    /// <see cref="FirstPersonController.ExternalUiOpen"/>) with LEAVE A REVIEW (Steam's review page of the demo) / WISHLIST /
    /// (FEEDBACK, only if a link is configured) / LATER; Esc = LATER.
    /// Shown once per install (<c>th.demo.feedbackPrompt</c> = 1 as soon as it slides in). The pause menu keeps a
    /// permanent REVIEW (+ WISHLIST in the demo) button. Created by <see cref="RunSession"/>; no scene rebuild.
    /// </summary>
    public class FeedbackPrompt : MonoBehaviour
    {
        public const float PromptAfterSeconds = 20f * 60f;
        const string KeySeconds = "th.demo.playSeconds", KeyShown = "th.demo.feedbackPrompt";
        const float CalmSeconds = 2f, ShowSeconds = 15f, StoreEvery = 30f;
        // Bottom-left, above Freckles' energy bar and chips and under the HERO TIP card (left middle); opened it moves to the middle.
        const float CardH = 230f, CardOpenH = 350f, CardX = 36f, CardY = 218f, ButtonGap = 14f;
        /// <summary>Heading colour: deep plum on the cream panel (~11:1; owner: the yellow lettering was unreadable).</summary>
        static readonly Color HeadInk = new(0.29f, 0.12f, 0.36f);
        /// <summary>The key that opens the card while it shows (free; H / K / M belong to the player help). With a gamepad the
        /// hint points to the pause menu's REVIEW instead.</summary>
        public const string OpenKey = "V";

        public enum Phase { Waiting, Showing, Open, Done }

        public static FeedbackPrompt Instance { get; private set; }
        public Phase State { get; private set; }
        /// <summary>Counted play time (seconds, per install).</summary>
        public float PlaySeconds => playSeconds;
        /// <summary>Test hooks: how it ended ("review", "feedback", "wishlist", "later", "esc", "timeout"), slides in this session.</summary>
        public string LastAnswer { get; private set; }
        public int Shows { get; private set; }
        /// <summary>The card is on screen (sliding in, waiting or open).</summary>
        public bool CardVisible => card && card.gameObject.activeSelf;

        RunSession run;
        TidyProgressTracker tracker;
        FirstPersonController player;
        HudController hud;
        RectTransform canvasRect, card;
        ComicShape cardShape;
        CanvasGroup group;
        TextMeshProUGUI hint;
        ComicButton reviewButton, wishlistButton, feedbackButton, laterButton;
        // Wide enough for its button row (4 buttons when a feedback link is configured); hidden left of the screen.
        float cardW = 640f, cardHiddenX = -700f;
        float playSeconds, storedSeconds, lastPlacedAt = -100f, shownFor;
        bool testMode;
        Coroutine slide;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        public void Init(RunSession session, TidyProgressTracker progress, FirstPersonController fpc)
        {
            run = session;
            tracker = progress;
            player = fpc;
        }

        void Awake()
        {
            Instance = this;
            playSeconds = storedSeconds = PlayerPrefs.GetFloat(KeySeconds, 0f);
            State = PlayerPrefs.GetInt(KeyShown, 0) != 0 ? Phase.Done : Phase.Waiting;
            Build();
        }

        void Start()
        {
            hud = FindAnyObjectByType<HudController>();
            if (tracker) tracker.ItemPlaced += OnItemPlaced;
        }

        void OnDestroy()
        {
            if (tracker) tracker.ItemPlaced -= OnItemPlaced;
            StorePlayTime(true);
            if (Instance == this) Instance = null;
        }

        void OnApplicationQuit() => StorePlayTime(true);

        void OnItemPlaced(RoomZone room, TidySpot spot, TidyItem item) => lastPlacedAt = Time.unscaledTime;

        bool InPlay => run && run.Started && player && player.HasControl && player.MovementEnabled && Time.timeScale > 0.01f
                       && !RunSession.FinishScreenOpen && (!GameMenus.Instance || GameMenus.Instance.Current == GameMenus.Menu.None);

        void Update()
        {
            switch (State)
            {
                case Phase.Waiting:
                    if (!InPlay) return;
                    playSeconds += Mathf.Min(Time.unscaledDeltaTime, 0.25f);
                    if (playSeconds - storedSeconds >= StoreEvery) StorePlayTime(false);
                    if (playSeconds >= PromptAfterSeconds && Calm()) Show();
                    break;
                case Phase.Showing:
                {
                    // Out of play (pause, shop, album, finish screen): hidden and its clock stops; back with the game.
                    bool inPlay = InPlay;
                    float a = inPlay ? 1f : 0f;
                    if (group.alpha != a) group.alpha = a;
                    if (!inPlay) return;
                    shownFor += Time.unscaledDeltaTime;
                    if (hintVersion != TidyHero.Player.GameInput.Version) SetHint(); // device switched: [V] <-> LT + VIEW glyphs
                    if (player.Controls != null && player.Controls.Feedback.WasPressedThisFrame()) Open();
                    else if (shownFor >= ShowSeconds) Close("timeout");
                    break;
                }
                case Phase.Open:
                    if (player && player.Controls != null && player.Controls.MenuBack.WasPressedThisFrame()) Close("esc"); // Esc, pad B / START
                    break;
            }
        }

        bool Calm() => Time.unscaledTime - lastPlacedAt >= CalmSeconds && !(hud && hud.BannerShowing)
                       && Time.frameCount - TidyHero.Upgrades.HeroCombo.TeamUpFrame > 30;

        void StorePlayTime(bool flush)
        {
            if (testMode) return;
            if (playSeconds != storedSeconds)
            {
                PlayerPrefs.SetFloat(KeySeconds, playSeconds);
                storedSeconds = playSeconds;
            }
            if (flush) PlayerPrefs.Save();
        }

        // ---------------- Flow ----------------

        void Show()
        {
            State = Phase.Showing;
            Shows++;
            shownFor = 0f;
            LastAnswer = null;
            if (!testMode)
            {
                PlayerPrefs.SetInt(KeyShown, 1); // once per install, even if it is ignored
                StorePlayTime(true);
            }
            SetOpenLayout(false);
            SetHint();
            group.alpha = 1f;
            card.gameObject.SetActive(true);
            Slide(new Vector2(cardHiddenX, CardY), new Vector2(CardX, CardY), 0.45f, true);
            Debug.Log($"[TidyHero] Feedback prompt shown after {playSeconds / 60f:0.0} min of play");
        }

        int hintVersion = -1;

        /// <summary>The answer key for the device in use: [V], or the pad's LT + VIEW glyphs (the Feedback action).</summary>
        void SetHint()
        {
            hintVersion = TidyHero.Player.GameInput.Version;
            hint.text = $"{ComicKit.Key(OpenKey)} ANSWER";
        }

        /// <summary>[V] while the card shows: it becomes a small menu (cursor free, buttons, Esc = LATER).</summary>
        public void Open()
        {
            if (State != Phase.Showing) return;
            State = Phase.Open;
            SetOpenLayout(true);
            group.alpha = 1f;
            // A small menu now: to the middle of the screen.
            Rect area = canvasRect.rect;
            Slide(card.anchoredPosition, new Vector2(Mathf.Round((area.width - cardW) * 0.5f), Mathf.Round((area.height - CardOpenH) * 0.5f)), 0.25f, true);
            if (player) player.ExternalUiOpen = true;
            ComicKit.Focus(reviewButton);
        }

        void Close(string answer)
        {
            if (State != Phase.Showing && State != Phase.Open) return;
            bool wasOpen = State == Phase.Open;
            State = Phase.Done;
            LastAnswer = answer;
            if (wasOpen)
            {
                ComicKit.Focus(null);
                // Give the mouse back only if nothing else owns it now.
                if (player && !RunSession.FinishScreenOpen && (!GameMenus.Instance || GameMenus.Instance.Current == GameMenus.Menu.None))
                    player.ExternalUiOpen = false;
            }
            Slide(card.anchoredPosition, new Vector2(cardHiddenX, card.anchoredPosition.y), 0.3f, false);
            Debug.Log($"[TidyHero] Feedback prompt closed: {answer}");
        }

        void OnReview()
        {
            if (State != Phase.Open) return;
            StoreLinks.OpenReview();
            Close("review");
        }

        void OnFeedback()
        {
            if (State != Phase.Open) return;
            StoreLinks.OpenFeedback(); // the button only exists with a configured link
            Close("feedback");
        }

        void OnWishlist()
        {
            if (State != Phase.Open) return;
            StoreLinks.OpenStorePage();
            Close("wishlist");
        }

        void OnLater() => Close("later");

        void Slide(Vector2 from, Vector2 to, float seconds, bool show)
        {
            if (slide != null) StopCoroutine(slide);
            slide = StartCoroutine(SlideRoutine(from, to, seconds, show));
        }

        IEnumerator SlideRoutine(Vector2 from, Vector2 to, float seconds, bool show)
        {
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / seconds);
                float e = show ? EaseOutBack(t) : t * t;
                card.anchoredPosition = Vector2.LerpUnclamped(from, to, e);
                yield return null;
            }
            if (!show) card.gameObject.SetActive(false);
            slide = null;
        }

        static float EaseOutBack(float t)
        {
            const float c = 1.4f;
            float u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }

        void SetOpenLayout(bool open)
        {
            card.sizeDelta = new Vector2(cardW, open ? CardOpenH : CardH);
            hint.gameObject.SetActive(!open);
            reviewButton.gameObject.SetActive(open);
            wishlistButton.gameObject.SetActive(open);
            if (feedbackButton) feedbackButton.gameObject.SetActive(open);
            laterButton.gameObject.SetActive(open);
        }

        // ---------------- Test hooks ----------------

        /// <summary>Tests: keep everything in memory from now on (no PlayerPrefs reads / writes), fresh state.</summary>
        public void BeginTest()
        {
            testMode = true;
            playSeconds = storedSeconds = 0f;
            State = Phase.Waiting;
            Shows = 0;
            LastAnswer = null;
            card.gameObject.SetActive(false);
        }

        /// <summary>Tests: add play time as if played (the calm check still applies).</summary>
        public void DebugAddPlaySeconds(float seconds) => playSeconds += Mathf.Max(0f, seconds);

        /// <summary>Tests: slide the card in now (any state, no time / calm check).</summary>
        public void ForceShow()
        {
            if (State == Phase.Open) return;
            State = Phase.Waiting;
            Show();
        }

        /// <summary>Tests: press a card button ("review", "feedback", "wishlist", "later") as a click would.</summary>
        public void DebugAnswer(string answer)
        {
            if (State == Phase.Showing) Open();
            if (answer == "review") OnReview();
            else if (answer == "feedback") OnFeedback();
            else if (answer == "wishlist") OnWishlist();
            else OnLater();
        }

        // ---------------- Construction ----------------

        void Build()
        {
            // Buttons: LEAVE A REVIEW (main route), WISHLIST, FEEDBACK only if a link is configured, LATER.
            bool feedback = StoreLinks.FeedbackAvailable;
            float[] widths = feedback ? new[] { 250f, 170f, 180f, 130f } : new[] { 270f, 180f, 140f };
            float row = ButtonGap * (widths.Length - 1);
            foreach (float w in widths) row += w;
            cardW = Mathf.Max(640f, row + 60f);
            cardHiddenX = -cardW - 100f;

            canvasRect = UiKit.Canvas("Feedback Canvas", transform, 30);
            cardShape = ComicKit.Panel("Feedback Card", canvasRect, Vector2.zero, new Vector2(cardHiddenX, CardY), new Vector2(cardW, CardH),
                                       pivot: Vector2.zero);
            card = cardShape.rectTransform;
            group = card.gameObject.AddComponent<CanvasGroup>();
            ComicKit.Tab(card, "QUICK FAVOUR?", ComicTheme.Red, fontSize: 26f);

            // Plain dark lettering (no TitleMaterial outline / extrusion), a little letter spacing so Bangers isn't cramped.
            TextMeshProUGUI head = ComicKit.Text("Title", card, new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(cardW - 40f, 70f), 60f,
                                                 TextAlignmentOptions.Center, HeadInk);
            head.textWrappingMode = TextWrappingModes.NoWrap;
            head.characterSpacing = 4f;
            head.text = "ENJOYING THE SHIFT?";
            ComicKit.ReadableText("Text", card, new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(cardW - 60f, 70f), 25f,
                                  TextAlignmentOptions.Center).text =
                "A quick review on Steam helps\nour small team a lot!"; // balanced break: no lone word on the second line

            hint = ComicKit.Text("Hint", card, new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(cardW - 40f, 44f), 32f, TextAlignmentOptions.Center);
            hint.textWrappingMode = TextWrappingModes.NoWrap;
            hint.text = $"{ComicKit.Key(OpenKey)} ANSWER";

            var buttons = new System.Collections.Generic.List<Selectable>(4);
            float x = -row * 0.5f;
            ComicButton Add(string name, string label, System.Action click, Color fill)
            {
                float w = widths[buttons.Count];
                ComicButton b = ComicKit.Button(name, card, new Vector2(0.5f, 0f), new Vector2(x + w * 0.5f, 58f), new Vector2(w, 70f), label,
                                                click, fill, 30f, small: true);
                x += w + ButtonGap;
                buttons.Add(b);
                return b;
            }
            reviewButton = Add("Review", "LEAVE A REVIEW", OnReview, ComicTheme.Yellow);
            wishlistButton = Add("Wishlist", "WISHLIST", OnWishlist, ComicTheme.White);
            if (feedback) feedbackButton = Add("Feedback", "FEEDBACK", OnFeedback, ComicTheme.White);
            laterButton = Add("Later", "LATER", OnLater, ComicTheme.White);
            ComicKit.LinkHorizontal(buttons.ToArray());
            SetOpenLayout(false);
            card.gameObject.SetActive(false);
        }
    }
}
