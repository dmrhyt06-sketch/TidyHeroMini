using TidyHero.Audio;
using TidyHero.Player;
using TidyHero.Tidy;
using TidyHero.Upgrades;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TidyHero.UI
{
    /// <summary>
    /// Player help (round 34, research: "where does it go?" and "what is left?" are the genre's top complaints):
    /// <list type="bullet">
    /// <item>the guided start (PlayerHelp.Guide.cs): a fresh slot's first placements, step by step, on the "HERO TIP" card;</item>
    /// <item>the stuck helper (same file): the room of an item held for long, early in the game;</item>
    /// <item>FLOOR STATUS (PlayerHelp.Status.cs, hold M): missing items per room / family / hero;</item>
    /// <item>STRAY SCAN (PlayerHelp.Finder.cs, H): from 90 % tidied, pings the items still lying around.</item>
    /// </list>
    /// Creates itself in every scene that has a HUD (no scene rebuild, no wiring). The tips follow the
    /// "Tutorial hints" setting (<see cref="GameSettings.TutorialHints"/>); the guide's progress is saved per slot
    /// (<see cref="HeroProgress.TutorialStage"/>). Nothing here ever writes on the holding prompt (owner rule).
    /// </summary>
    public partial class PlayerHelp : MonoBehaviour
    {
        public static PlayerHelp Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            ResetTestStatics();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // Domain reload is off: a static event keeps its handlers between Play sessions, so never add twice.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure();

        static void Ensure()
        {
            if (Instance || !Application.isPlaying) return;
            HudController hud = FindAnyObjectByType<HudController>();
            if (!hud) return;
            new GameObject("Player Help").AddComponent<PlayerHelp>();
        }

        HudController hud;
        FirstPersonController player;
        PlayerInteractor interactor;
        TidyProgressTracker tracker;
        Camera cam;
        RectTransform canvas;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (interactor) interactor.Dropped -= OnDropped;
            if (tracker && statusBuilt) tracker.ItemPlaced -= OnStatusChanged;
        }

        void Start()
        {
            hud = FindAnyObjectByType<HudController>();
            player = FindAnyObjectByType<FirstPersonController>();
            interactor = FindAnyObjectByType<PlayerInteractor>();
            tracker = FindAnyObjectByType<TidyProgressTracker>();
            cam = player && player.CameraTransform ? player.CameraTransform.GetComponent<Camera>() : Camera.main;
            if (interactor) interactor.Dropped += OnDropped;

            voice = gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(voice, TidyHero.Audio.GameAudio.Bus.Sfx);
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            voice.ignoreListenerPause = true;
            tipClip = ProceduralAudio.UiClick();
            pingClip = ProceduralAudio.RowChime();
            deniedClip = ProceduralAudio.PowerNotReady();

            canvas = UiKit.Canvas("Help Canvas", transform, 12);
            canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = false; // never takes clicks
            BuildCard();
            BuildFinder();
            // FLOOR STATUS builds on its first opening (all fixtures have registered by then).
        }

        /// <summary>Gameplay with the player in control: no ride, title, menu, shop, album or finish screen.</summary>
        bool InGameplay
        {
            get
            {
                if (HeroPowers.Instance) return HeroPowers.Instance.InGameplay;
                return player && player.MovementEnabled && player.HasControl && interactor && interactor.InteractionEnabled && !RunSession.FinishScreenOpen;
            }
        }

        PlayerControls Controls => player ? player.Controls : null;

        Vector3 Eye => cam ? cam.transform.position : player ? player.transform.position + Vector3.up * 1.65f : Vector3.zero;

        void Update()
        {
            if (!player || !interactor || !tracker) return;
            bool gameplay = InGameplay;
            float dt = Time.deltaTime;
            UpdateCardVisibility(gameplay);
            UpdateGuide(gameplay, dt);
            UpdateStuck(gameplay, dt);
            UpdateStatus(gameplay);
            UpdateFinder(gameplay);
        }

        AudioSource voice;
        AudioClip tipClip, pingClip, deniedClip;

        void PlaySound(AudioClip clip, float volume)
        {
            if (!clip || !voice) return;
            voice.PlayOneShot(clip, volume * GameAudio.Effects);
        }

        void OnDropped(TidyItem item, TidySpot spot)
        {
            if (spot) OnPlayerPlaced(item, spot);
        }

        // ---------------- The "HERO TIP" card (left side, readable sentences) ----------------

        enum CardOwner { None, Guide, Stuck }

        const float CardWidth = 480f, CardPad = 22f, CardBodyFont = 24f, CardFootFont = 22f;

        ComicShape card;
        CanvasGroup cardGroup;
        TextMeshProUGUI cardBody, cardFoot;
        CardOwner cardOwner;
        float cardHideAt = -1f; // Time.time; < 0 = stays until hidden
        bool cardVisible = true;
        Coroutine cardPop;

        void BuildCard()
        {
            // Left, a bit above the middle: clear of the room card (top-left), Freckles' chip and the key chips
            // (bottom-left), the captions (bottom centre), the holding prompt and the hands (lower right).
            card = ComicKit.Panel("Hero Tip", canvas, new Vector2(0f, 0.5f), new Vector2(Hud.Margin, 70f), new Vector2(CardWidth, 160f), pivot: new Vector2(0f, 0.5f));
            card.Line = Hud.Line;
            card.Drop = Hud.Drop;
            card.Corner = 7f;
            cardGroup = card.gameObject.AddComponent<CanvasGroup>();
            cardGroup.blocksRaycasts = false;
            cardGroup.interactable = false;
            ComicKit.Tab(card.rectTransform, "HERO TIP", HeroInfo.Color(HeroId.Team), x: 16f, fontSize: Hud.TabFont + 2f, height: Hud.TabHeight + 2f);
            cardBody = ComicKit.ReadableText("Body", card.rectTransform, new Vector2(0f, 1f), new Vector2(CardPad, -30f),
                                             new Vector2(CardWidth - 2f * CardPad, 100f), CardBodyFont, TextAlignmentOptions.TopLeft, ComicTheme.Ink, new Vector2(0f, 1f));
            cardBody.lineSpacing = -4f;
            cardFoot = ComicKit.ReadableText("Foot", card.rectTransform, new Vector2(0f, 0f), new Vector2(CardPad, 14f),
                                             new Vector2(CardWidth - 2f * CardPad, 30f), CardFootFont, TextAlignmentOptions.BottomLeft, ComicTheme.InkSoft, new Vector2(0f, 0f));
            card.gameObject.SetActive(false);
        }

        /// <summary>Shows the card (texts are built by the caller only when a step changes). <paramref name="seconds"/> &lt;= 0 = until hidden.</summary>
        void ShowCard(CardOwner owner, string body, string foot, float seconds)
        {
            cardOwner = owner;
            cardBodySrc = body;
            cardFootSrc = foot;
            LayoutCardTexts();
            cardHideAt = seconds > 0f ? Time.time + seconds : -1f;
            bool wasOn = card.gameObject.activeSelf;
            card.gameObject.SetActive(true);
            if (cardPop != null) StopCoroutine(cardPop);
            cardPop = StartCoroutine(UiAnim.PopIn(card.transform, null, wasOn ? 0.14f : 0.22f, wasOn ? 0.92f : 0.7f));
            PlaySound(tipClip, 0.45f); // the kit's soft "tok" pair: a new tip is there
            CardShows++;
        }

        // Card texts are kept with key tokens (K("LMB") = "§LMB§") and rendered through ComicKit.Key, again whenever
        // GameInput.Version changes (keyboard <-> gamepad, rebinding), so a card never shows the other device's keys.
        string cardBodySrc, cardFootSrc;
        int cardKeyVersion;

        /// <summary>A key token in a card text: rendered as <c>ComicKit.Key(name)</c> for the device in use.</summary>
        static string K(string key) => "§" + key + "§";

        static string RenderKeys(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('§') < 0) return s ?? "";
            var sb = new System.Text.StringBuilder(s.Length + 64);
            int i = 0;
            while (true)
            {
                int a = s.IndexOf('§', i);
                int b = a < 0 ? -1 : s.IndexOf('§', a + 1);
                if (b < 0) { sb.Append(s, i, s.Length - i); break; }
                sb.Append(s, i, a - i).Append(ComicKit.Key(s.Substring(a + 1, b - a - 1)));
                i = b + 1;
            }
            return sb.ToString();
        }

        void LayoutCardTexts()
        {
            cardKeyVersion = TidyHero.Player.GameInput.Version;
            string body = RenderKeys(cardBodySrc);
            cardBody.text = body;
            cardFoot.text = RenderKeys(cardFootSrc);
            bool hasFoot = !string.IsNullOrEmpty(cardFootSrc);
            float bodyH = Mathf.Ceil(cardBody.GetPreferredValues(body, CardWidth - 2f * CardPad, 0f).y);
            cardBody.rectTransform.sizeDelta = new Vector2(CardWidth - 2f * CardPad, bodyH + 4f);
            cardFoot.gameObject.SetActive(hasFoot);
            card.rectTransform.sizeDelta = new Vector2(CardWidth, 34f + bodyH + (hasFoot ? 44f : 0f) + 18f);
        }

        void HideCard()
        {
            if (!card.gameObject.activeSelf) { cardOwner = CardOwner.None; return; }
            if (cardPop != null) StopCoroutine(cardPop);
            cardPop = null;
            card.transform.localScale = Vector3.one;
            card.gameObject.SetActive(false);
            cardOwner = CardOwner.None;
        }

        void UpdateCardVisibility(bool gameplay)
        {
            // Hidden (not closed) while a menu, the shop, the album or the status view is up.
            bool visible = gameplay && !statusOpen;
            if (visible != cardVisible)
            {
                cardVisible = visible;
                cardGroup.alpha = visible ? 1f : 0f;
            }
            if (card.gameObject.activeSelf && cardHideAt > 0f && Time.time >= cardHideAt && gameplay) HideCard();
            if (card.gameObject.activeSelf && cardKeyVersion != TidyHero.Player.GameInput.Version) LayoutCardTexts();
        }

        /// <summary>Hero name in a darker shade of its colour (Spark's yellow on cream would not read).</summary>
        static string HeroWord(HeroId hero)
        {
            // Darkened until it reads >= 4.5:1 on the card's cream (Spark's yellow needs the most).
            Color c = HeroInfo.Color(hero);
            Color word = c;
            for (float dark = 0.78f; dark > 0.2f; dark -= 0.04f)
            {
                word = ComicKit.Shade(c, dark);
                if (Contrast(word, ComicTheme.Paper) >= 4.5f) break;
            }
            return $"<color={ComicTheme.Hex(word)}><b>{HeroInfo.DisplayName(hero)}</b></color>";
        }

        /// <summary>WCAG contrast ratio of two sRGB colours (1..21).</summary>
        static float Contrast(Color a, Color b)
        {
            static float L(Color c) { Color l = c.linear; return 0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b; }
            float la = L(a), lb = L(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        // ---------------- Test hooks ----------------

        /// <summary>Times a tip card was shown this session (tests).</summary>
        public static int CardShows { get; private set; }
        /// <summary>The card's text right now, "" when hidden (tests).</summary>
        public string CardText => card && card.gameObject.activeSelf ? cardBody.text : "";

        static void ResetTestStatics()
        {
            CardShows = 0;
            PingMs = PingFrameMsMax = PingFrameMsAvg = 0f;
            Pings = LastPingMarkers = LastPingArrows = LastPingRemaining = 0;
            StuckTips = RackPulses = StatusOpens = 0;
        }
    }
}
