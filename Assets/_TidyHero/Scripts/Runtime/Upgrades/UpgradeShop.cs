using System.Collections.Generic;
using System.Globalization;
using TidyHero.Audio;
using TidyHero.Player;
using TidyHero.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TidyHero.Upgrades
{
    /// <summary>
    /// The upgrade shop (U) and the credit counter on the HUD. Built in code with the comic kit.
    /// One card per <see cref="UpgradeCatalog.ShopCards"/> entry (name, tagline, color, icon, level lines, buy button),
    /// four per page; more powers add pages with arrow buttons and page dots (keyboard/gamepad focus flips pages).
    /// The sold powers come first, then the locked teaser cards (demo: Lightning Delivery + the planned powers): muted art,
    /// padlock, a "FULL GAME" ribbon (full build: "COMING SOON"), no key, no price; pressing one only shakes it and pops a note.
    /// Titles, numbers and buttons use Bangers; the sentences use <see cref="ComicTheme.Readable"/>.
    /// </summary>
    public class UpgradeShop : MonoBehaviour
    {
        FirstPersonController player;

        public bool IsOpen { get; private set; }

        RectTransform root, window, panel;
        // HUD credits counter ("hero credits" widget: coin + ribbon + floating "+N")
        RectTransform badge, coin, sparkle, countRt, gainRt;
        TextMeshProUGUI badgeText, gainText;
        CanvasGroup gainGroup;
        ComicShape hintChip;
        TextMeshProUGUI hintText;
        string shownHint;
        int targetCredits = -1, shownCredits = -1, gainTotal;
        double countFrom;
        float changeAt = -10f, gainAt = -10f;
        bool animating;
        readonly char[] countBuf = new char[16], gainBuf = new char[16];
        // Window
        TextMeshProUGUI walletText;
        readonly List<Card> cards = new();
        RectTransform pageContent;
        ComicShape[] pageDots;
        ComicButton prevPage, nextPage;
        int page, pageCount = 1;
        float pageWidth;
        GameObject lastSelected;
        AudioSource sfx;
        AudioClip buyClip;

        sealed class Card
        {
            public UpgradeDef Def;
            public RectTransform Root;
            public ComicShape[] Segments;
            public TextMeshProUGUI LevelLabel;
            public ComicShape[] NextBars;
            public ComicShape[] Marks;
            public GameObject[] Checks;
            public TextMeshProUGUI[] Numbers;
            public TextMeshProUGUI[] Rows;
            public TextMeshProUGUI[] NextTags;
            public GameObject LockBadge;
            public ComicButton Buy;
            public ComicShape PricePill;
            public TextMeshProUGUI PriceText;
            public GameObject MaxCheck, LockIcon;
            /// <summary>Locked teaser card (<see cref="UpgradeCatalog.IsTeaserCard"/>): shown, never bought.</summary>
            public bool Teaser;
            /// <summary>Teaser: the "available in the full game" note that pops in when it is pressed (alpha 0 otherwise).</summary>
            public CanvasGroup Note;
            public Coroutine Nudging;
            public Vector2 Home;
            /// <summary>Teaser: the "classified signal" look (scrambled texts, glitch hits, icon shader).</summary>
            public TeaserGlitch Glitch;
        }

        // Layout on the 1920×1080 reference: a full-screen dotted page, one row of four tall cards. Cards are laid out
        // at CardW × CardH and the whole strip is drawn at CardScale; header, cards and page controls form one centered
        // block (78 px margin top and bottom), and the header lines up with the outer card edges.
        const float CardW = 417f, CardH = 810f, CardGap = 36f, CardScale = 0.9f, CardsY = -26.5f, DotsY = -440f;
        const float HeaderY = -128f;
        const float GroupW = (4f * CardW + 3f * CardGap) * CardScale, GroupLeft = (1920f - GroupW) * 0.5f, GroupRight = GroupLeft + GroupW;
        public const int CardsPerPage = 4;
        const float Pad = 30f;
        const float RowFont = 25f, RowY = 412f, RowPitch = 86f, RowH = 76f;
        static readonly Color PageColor = new(1f, 0.961f, 0.89f);
        static readonly Color PageDots = new(0.93f, 0.85f, 0.72f);
        static readonly Color SegmentEmpty = new(0.93f, 0.91f, 0.87f);
        static readonly Color MarkEmpty = new(0.93f, 0.91f, 0.87f);
        static readonly Color MarkEmptyLine = new(0.55f, 0.53f, 0.52f);
        /// <summary>Levels not reachable yet: dark grey on white (contrast ~5:1).</summary>
        static readonly Color RowLocked = new(0.42f, 0.4f, 0.41f);
        static readonly Color ButtonYellow = new(1f, 0.757f, 0.196f);
        static readonly Color HeadingYellow = new(0.95f, 0.75f, 0.27f);
        static readonly Color ButtonMaxed = new(0.93f, 0.91f, 0.87f);
        static readonly Color NeedPill = new(1f, 0.89f, 0.89f);
        static readonly Color NeedInk = new(0.72f, 0.1f, 0.15f);
        readonly List<Material> titleMats = new();

        public void Init(FirstPersonController player)
        {
            this.player = player;
            UiKit.EnsureEventSystem();
            sfx = gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(sfx, TidyHero.Audio.GameAudio.Bus.Sfx);
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            sfx.ignoreListenerPause = true;
            buyClip = ProceduralAudio.RoomComplete();
            Build();
            window.gameObject.SetActive(false);
            HeroProgress.Changed += OnChanged;
        }

        void OnDestroy()
        {
            HeroProgress.Changed -= OnChanged;
            foreach (Material m in titleMats) if (m) Destroy(m);
        }

        void OnChanged() { if (IsOpen) Refresh(); }

        void Update()
        {
            if (!player || player.Controls == null) return;
            bool playing = player.MovementEnabled;
            bool hud = playing && player.HasControl;
            if (badge.gameObject.activeSelf != (playing && !IsOpen)) badge.gameObject.SetActive(playing && !IsOpen);
            if (badge.gameObject.activeSelf) UpdateBadge(); // changes made while hidden (shop open) play when it comes back
            if (hintChip.gameObject.activeSelf != hud) hintChip.gameObject.SetActive(hud);
            if (hud) UpdateHint();

            if (player.Controls.Upgrades.WasPressedThisFrame() && !player.Controls.Feedback.WasPressedThisFrame() && ((playing && player.HasControl) || IsOpen)) { if (IsOpen) Close(); else Open(); }
            if (IsOpen && player.Controls.MenuBack.WasPressedThisFrame()) Close(); // Esc, pad B / START
            if (IsOpen) UpdatePages();
        }

        // Credit counter animation (unscaled time): the coin spins, the number counts to the new value and a
        // "+N" / "-N" pops out left of the coin and floats up. Texts change only when the shown integer changes,
        // written into reused char buffers (no strings while counting).
        const float CountTime = 0.4f, FlipTime = 0.45f, GainTime = 1.15f, GainMerge = 0.9f;
        static readonly Vector2 GainPos = new(-8f, 4f);

        void UpdateBadge()
        {
            float now = Time.unscaledTime;
            int credits = HeroProgress.Credits;
            if (targetCredits < 0)
            {
                targetCredits = shownCredits = credits;
                SetCount(credits);
            }
            else if (credits != targetCredits)
            {
                int delta = credits - targetCredits;
                // Several changes the same way in a short time add up into one "+N".
                bool merge = now - gainAt < GainMerge && (gainTotal > 0) == (delta > 0);
                gainTotal = merge ? gainTotal + delta : delta;
                gainAt = now;
                int n = Format(gainTotal, gainBuf, true);
                gainText.SetText(gainBuf, 0, n);
                gainText.color = gainTotal > 0 ? GainColor : SpendColor;
                countFrom = shownCredits;
                targetCredits = credits;
                changeAt = now;
                animating = true;
            }
            if (!animating) return;

            // Count toward the target (ease-out), text only when the integer changes.
            float kc = Mathf.Clamp01((now - changeAt) / CountTime);
            float ease = 1f - (1f - kc) * (1f - kc) * (1f - kc);
            int v = kc >= 1f ? targetCredits : (int)System.Math.Round(countFrom + (targetCredits - countFrom) * ease);
            if (v != shownCredits) { shownCredits = v; SetCount(v); }
            countRt.localScale = Vector3.one * (1f + 0.14f * Mathf.Sin(Mathf.Min(kc * 1.6f, 1f) * Mathf.PI));

            // Coin: one full spin around its vertical axis with a little hop; the sparkle twinkles.
            float kf = Mathf.Clamp01((now - changeAt) / FlipTime);
            coin.localScale = new Vector3(Mathf.Cos(kf * Mathf.PI * 2f), 1f, 1f);
            coin.anchoredPosition = CoinPos + new Vector2(0f, Mathf.Sin(kf * Mathf.PI) * 7f);
            sparkle.localScale = Vector3.one * Mathf.Max(0.001f, 1f + 0.8f * Mathf.Sin(kf * Mathf.PI));
            sparkle.localRotation = Quaternion.Euler(0f, 0f, kf * 90f);

            // "+N": pops in with an overshoot, then floats up and fades.
            float g = now - gainAt;
            float pop = Mathf.Clamp01(g / 0.18f);
            gainRt.localScale = Vector3.one * Mathf.LerpUnclamped(0.4f, 1f, UiAnim.EaseOutBack(pop));
            gainRt.anchoredPosition = GainPos + new Vector2(0f, Mathf.Min(g, GainTime) * 26f);
            gainGroup.alpha = g < GainTime ? Mathf.Clamp01((GainTime - g) / 0.35f) : 0f;

            if (kc >= 1f && kf >= 1f && g >= GainTime)
            {
                animating = false;
                coin.localScale = Vector3.one;
                coin.anchoredPosition = CoinPos;
                countRt.localScale = Vector3.one;
                sparkle.localScale = Vector3.one;
                sparkle.localRotation = Quaternion.identity;
                gainGroup.alpha = 0f;
            }
        }

        void SetCount(int value)
        {
            int n = Format(value, countBuf, false);
            badgeText.SetText(countBuf, 0, n);
        }

        /// <summary>Writes "12,345" (optionally "+12,345" / "-12,345") into <paramref name="buf"/>; returns the length.</summary>
        static int Format(int value, char[] buf, bool sign)
        {
            long v = value;
            bool neg = v < 0;
            if (neg) v = -v;
            int i = buf.Length, digits = 0;
            do
            {
                if (digits > 0 && digits % 3 == 0) buf[--i] = ',';
                buf[--i] = (char)('0' + (int)(v % 10));
                v /= 10;
                digits++;
            } while (v > 0);
            if (neg) buf[--i] = '-';
            else if (sign) buf[--i] = '+';
            int n = buf.Length - i;
            System.Array.Copy(buf, i, buf, 0, n);
            return n;
        }

        void UpdateHint()
        {
            bool any = false;
            foreach (UpgradeDef d in UpgradeCatalog.All) if (HeroProgress.CanBuy(d.Id)) { any = true; break; }
            // Both texts built once per key-hint version (keyboard / gamepad, rebinding), not every frame.
            if (hintVersion != TidyHero.Player.GameInput.Version)
            {
                hintVersion = TidyHero.Player.GameInput.Version;
                hintReady = $"{ComicKit.Key("U")} UPGRADES  <color={ComicTheme.RedHex}>NEW POWER READY!</color>";
                hintPlain = $"{ComicKit.Key("U")} UPGRADES";
            }
            string text = any ? hintReady : hintPlain;
            if (ReferenceEquals(text, shownHint)) return;
            shownHint = text;
            ComicKit.SetChip(hintChip, hintText, text);
            if (any) StartCoroutine(UiAnim.PopIn(hintChip.transform, null, 0.25f, 0.7f));
        }

        // ---------------- Open / close / buy / pages ----------------

        public void Open()
        {
            if (IsOpen) return;
            if (UpgradeSystem.Instance) UpgradeSystem.Instance.NoteTidied(); // a resumed shift counts for card unlocks
            IsOpen = true;
            if (player) player.ExternalUiOpen = true;
            window.gameObject.SetActive(true);
            Refresh();
            ShowPage(page, instant: true);
            StartCoroutine(UiAnim.PopIn(panel, null, 0.22f, 0.94f));
            RefreshCardKeys();
            // Mouse: nothing focused (no stray highlight). Gamepad: the page's first card, so A buys and B closes at once.
            int first = page * CardsPerPage;
            ComicKit.Focus(TidyHero.Player.GameInput.UsingGamepad && first < cards.Count ? cards[first].Buy : null);
        }

        int hintVersion = -1, cardKeysVersion = -1;
        string hintReady, hintPlain;
        readonly List<(TextMeshProUGUI text, string action, string fallback)> cardKeys = new();

        /// <summary>The cards' "KEY F" stickers follow the device in use and the player's bindings.</summary>
        void RefreshCardKeys()
        {
            if (cardKeysVersion == TidyHero.Player.GameInput.Version) return;
            cardKeysVersion = TidyHero.Player.GameInput.Version;
            var controls = TidyHero.Player.PlayerControls.Active;
            foreach (var k in cardKeys)
                if (k.text) k.text.text = $"KEY <b>{TidyHero.Player.GameInput.Sticker(controls?.Find(k.action), k.fallback)}</b>";
        }

        static string KeyAction(UpgradeId id) => id switch
        {
            UpgradeId.VineLasso => "VineLasso",
            UpgradeId.Lightning => "Lightning",
            UpgradeId.Vision => "SuperVision",
            _ => null,
        };

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            window.gameObject.SetActive(false);
            ComicKit.Focus(null);
            if (player && !RunSession.FinishScreenOpen) player.ExternalUiOpen = false;
        }

        // Teaser cards: what the ribbon, the button and the note say (built once per card).
        static string TeaserRibbon => UpgradeCatalog.IsDemo ? "FULL GAME" : "COMING SOON";
        static string TeaserButton => UpgradeCatalog.IsDemo ? "IN THE FULL GAME" : "COMING SOON";
        static string TeaserNote => UpgradeCatalog.IsDemo ? "Available in the full game!" : "Coming in a future update!";
        /// <summary>Test hook: presses of a teaser card (never spends anything).</summary>
        public static int TeaserPresses;
        /// <summary>Test hook (screenshots): seconds the teaser note stays up after a press (0 = the normal 1.7 s).</summary>
        public static float TeaserNoteHoldForTest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { TeaserPresses = 0; TeaserNoteHoldForTest = 0f; }

        void Buy(Card card)
        {
            if (card.Teaser)
            {
                TeaserPresses++;
                if (card.Nudging != null) StopCoroutine(card.Nudging);
                card.Nudging = StartCoroutine(Nudge(card));
                return;
            }
            if (HeroProgress.IsLocked(card.Def) || !HeroProgress.Buy(card.Def.Id)) { UiSound.Click(); return; }
            sfx.volume = GameAudio.Effects;
            sfx.PlayOneShot(buyClip, 0.8f);
            Refresh();
            StartCoroutine(UiAnim.PopIn(card.Root, null, 0.3f, 0.82f));
            Debug.Log($"[TidyHero] Upgrade bought: {card.Def.Name} level {HeroProgress.Level(card.Def.Id)} (credits left {HeroProgress.Credits})");
        }

        /// <summary>A teaser card was pressed: a short sideways shake (never a rotation: the header clips with a RectMask2D) and the note pops in.</summary>
        System.Collections.IEnumerator Nudge(Card card)
        {
            RectTransform t = card.Root;
            RectTransform note = (RectTransform)card.Note.transform;
            const float shake = 0.36f, pop = 0.18f, fade = 0.3f;
            float hold = TeaserNoteHoldForTest > 0f ? TeaserNoteHoldForTest : 1.7f;
            float start = Time.unscaledTime;
            while (true)
            {
                if (!t || !card.Note) yield break; // the window was rebuilt (RebuildWindow)
                float k = Time.unscaledTime - start;
                float s = k < shake ? Mathf.Sin(k * 50f) * 11f * (1f - k / shake) : 0f;
                t.anchoredPosition = card.Home + new Vector2(s, 0f);
                note.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, UiAnim.EaseOutBack(Mathf.Clamp01(k / pop)));
                card.Note.alpha = k < pop + hold ? Mathf.Clamp01(k / 0.08f) : Mathf.Clamp01(1f - (k - pop - hold) / fade);
                if (k >= pop + hold + fade) break;
                yield return null;
            }
            t.anchoredPosition = card.Home;
            card.Note.alpha = 0f;
            note.localScale = Vector3.one;
            card.Nudging = null;
        }

        void ShowPage(int index, bool instant = false)
        {
            page = Mathf.Clamp(index, 0, pageCount - 1);
            if (instant && pageContent) pageContent.anchoredPosition = new Vector2(-page * pageWidth, 0f);
            if (pageDots != null)
            {
                // The active page is a wider ink pill, the others small open dots.
                const float dot = 22f, pill = 46f, gap = 16f;
                float x = -(pill + (pageDots.Length - 1) * dot + (pageDots.Length - 1) * gap) * 0.5f;
                for (int i = 0; i < pageDots.Length; i++)
                {
                    bool on = i == page;
                    float w = on ? pill : dot;
                    pageDots[i].rectTransform.sizeDelta = new Vector2(w, dot);
                    pageDots[i].rectTransform.anchoredPosition = new Vector2(x + w * 0.5f, DotsY);
                    pageDots[i].Fill = on ? ComicTheme.Ink : ComicTheme.White;
                    x += w + gap;
                }
            }
            for (int i = 0; i < cards.Count; i++)
                if (cards[i].Glitch) cards[i].Glitch.OnPage = i / CardsPerPage == page;
            if (prevPage) prevPage.interactable = page > 0;
            if (nextPage) nextPage.interactable = page < pageCount - 1;
            if (prevPage) prevPage.Refresh();
            if (nextPage) nextPage.Refresh();
        }

        /// <summary>Slides to the current page; keyboard/gamepad focus on a card of another page flips to it.</summary>
        void UpdatePages()
        {
            GameObject sel = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;

            // Nothing focused yet (the shop opens for the mouse): the first arrow key lands on this page's first card.
            if (IsOpen) RefreshCardKeys();
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (!sel && (kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame
                                        || kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
                         || TidyHero.Player.GameInput.NavPressedThisFrame()))
            {
                int first = page * CardsPerPage;
                if (first < cards.Count) ComicKit.Focus(cards[first].Buy);
                sel = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            }
            if (pageCount <= 1) return;

            if (sel != lastSelected)
            {
                lastSelected = sel;
                for (int i = 0; i < cards.Count; i++)
                    if (sel && cards[i].Buy.gameObject == sel && i / CardsPerPage != page) { ShowPage(i / CardsPerPage); break; }
            }
            float target = -page * pageWidth;
            Vector2 p = pageContent.anchoredPosition;
            if (Mathf.Abs(p.x - target) < 0.5f) { if (p.x != target) pageContent.anchoredPosition = new Vector2(target, 0f); return; }
            p.x = Mathf.Lerp(p.x, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            pageContent.anchoredPosition = p;
        }

        void Refresh()
        {
            int credits = HeroProgress.Credits;
            walletText.text = credits.ToString("N0", CultureInfo.InvariantCulture);
            foreach (Card c in cards)
            {
                UpgradeDef def = c.Def;
                int level = HeroProgress.Level(def.Id);
                int max = def.MaxLevel;
                bool teaser = c.Teaser;
                bool maxed = !teaser && level >= max;
                bool locked = teaser || HeroProgress.IsLocked(def);
                // Teaser card: the planned levels in grey, padlock, no level count, no price.
                c.LevelLabel.text = teaser ? "" : $"LV {level}/{max}";
                c.LockBadge.SetActive(locked);

                for (int i = 0; i < max; i++)
                {
                    bool owned = i < level;
                    bool next = i == level && !locked;
                    c.Segments[i].Fill = owned ? def.Color : SegmentEmpty;
                    c.NextBars[i].gameObject.SetActive(next);
                    c.NextTags[i].gameObject.SetActive(next);
                    c.Checks[i].SetActive(owned);
                    c.Numbers[i].gameObject.SetActive(!owned);
                    c.Marks[i].Fill = owned ? def.Color : next ? ComicTheme.White : MarkEmpty;
                    c.Marks[i].Ink = owned || next ? ComicTheme.Ink : MarkEmptyLine;
                    c.Numbers[i].color = next ? ComicTheme.Ink : RowLocked;
                    c.Rows[i].color = owned || next ? ComicTheme.Ink : RowLocked;
                    // The NEXT tag takes the row's right end.
                    RectTransform rr = c.Rows[i].rectTransform;
                    float w = CardW - 2f * Pad - 68f - (next ? 84f : 12f);
                    if (!Mathf.Approximately(rr.sizeDelta.x, w)) rr.sizeDelta = new Vector2(w, rr.sizeDelta.y);
                }

                int cost = maxed ? 0 : def.Cost(level + 1);
                bool afford = !maxed && !locked && credits >= cost;
                ComicButton b = c.Buy;
                TextMeshProUGUI label = b.Label;
                RectTransform lr = label.rectTransform;
                c.PricePill.gameObject.SetActive(!maxed && !locked);
                c.MaxCheck.SetActive(maxed);
                c.LockIcon.SetActive(locked && !maxed);

                if (maxed)
                {
                    label.text = "MAXED OUT";
                    label.alignment = TextAlignmentOptions.Center;
                    PlaceLabel(lr, 60f, CardW - 2f * Pad - 120f);
                    b.BaseFill = ButtonMaxed;
                    b.LabelColor = ComicTheme.InkSoft;
                }
                else if (teaser)
                {
                    label.text = TeaserButton;
                    label.alignment = TextAlignmentOptions.Left;
                    PlaceLabel(lr, 58f, CardW - 2f * Pad - 76f);
                    b.BaseFill = ButtonMaxed;
                    b.LabelColor = ComicTheme.InkSoft;
                }
                else if (locked)
                {
                    label.text = $"UNLOCKS AT {def.UnlockAtTidiedPercent.ToString("0", CultureInfo.InvariantCulture)}% TIDIED";
                    label.alignment = TextAlignmentOptions.Left;
                    PlaceLabel(lr, 58f, CardW - 2f * Pad - 76f);
                    b.BaseFill = ButtonMaxed;
                    b.LabelColor = ComicTheme.InkSoft;
                }
                else
                {
                    label.text = afford ? "UPGRADE" : "NEED COINS";
                    label.alignment = TextAlignmentOptions.Left;
                    PlaceLabel(lr, 22f, CardW - 2f * Pad - 184f);
                    b.BaseFill = afford ? ButtonYellow : ComicTheme.White;
                    b.LabelColor = afford ? ComicTheme.Ink : ComicTheme.InkSoft;
                    c.PricePill.Fill = afford ? ComicTheme.White : NeedPill;
                    c.PricePill.Ink = afford ? ComicTheme.Ink : NeedInk;
                    c.PriceText.color = afford ? ComicTheme.Ink : NeedInk;
                    c.PriceText.text = cost.ToString("N0", CultureInfo.InvariantCulture);
                }
                // Stays selectable in every state, so keyboard focus can walk all cards; Buy() refuses what it can't sell.
                b.Refresh();
            }
        }

        // ---------------- Construction ----------------

        void Build()
        {
            root = UiKit.Canvas("Upgrades Canvas", transform, 45);

            BuildCreditsWidget(root);

            // "U" hint chip, above the album's (bottom-left).
            (hintChip, hintText) = ComicKit.HudChip("Hint", root, new Vector2(0f, 0f),
                                                    new Vector2(Hud.Margin, Hud.Margin + Mathf.Round(ComicKit.HudChipHeight) + Hud.Gap), new Vector2(0f, 0f));

            BuildWindow(UpgradeCatalog.ShopCards);
        }

        /// <summary>Tests / dev: rebuilds the window for another list of powers (e.g. to preview more than one page).</summary>
        void RebuildWindow(IReadOnlyList<UpgradeDef> defs)
        {
            bool open = IsOpen;
            foreach (Card c in cards) if (c.Nudging != null) StopCoroutine(c.Nudging);
            if (window) Destroy(window.gameObject);
            cards.Clear();
            cardKeys.Clear();
            cardKeysVersion = -1;
            page = 0;
            lastSelected = null;
            BuildWindow(defs);
            window.gameObject.SetActive(open);
            if (open) { Refresh(); ShowPage(0, instant: true); }
        }

        void BuildWindow(IReadOnlyList<UpgradeDef> defs)
        {
            // The page: opaque cream paper with a fine dot grid, over the whole screen (any aspect).
            window = ComicKit.Stretch("Upgrades", root);
            var paper = window.gameObject.AddComponent<Image>();
            paper.color = PageColor;
            paper.raycastTarget = true;
            ComicShape grid = ComicKit.StretchShape("Dots", window, Color.white, 0f, ComicShapeKind.Dots, 0f, Vector2.zero);
            grid.SetHalftone(PageDots, 24f, 0.09f, 0.09f, Vector2.right);

            // Everything else sits on a centered 1920×1080 sheet.
            panel = ComicKit.Rect("Sheet", window, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));

            // Own lettering: the shared title material's heavy outline and shadow fuse Bangers' tight letters at this size.
            TextMeshProUGUI head = ComicKit.Title("Heading", panel, new Vector2(0f, 1f), new Vector2(GroupLeft, HeaderY), new Vector2(420f, 110f), 84f, HeadingYellow,
                                                  TextAlignmentOptions.Left);
            head.fontSharedMaterial = HeadingMaterial();
            head.characterSpacing = 9f;
            head.wordSpacing = 8f;
            head.rectTransform.pivot = new Vector2(0f, 0.5f);
            head.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
            head.text = "POWER UP!";
            float headW = Mathf.Ceil(head.GetPreferredValues("POWER UP!", 1000f, 110f).x) + 12f;
            head.rectTransform.sizeDelta = new Vector2(headW, 110f);

            ComicShape tag = ComicKit.Shape("Tag", panel, new Vector2(0f, 1f), new Vector2(GroupLeft + headW + 24f + 131f, HeaderY - 8f), new Vector2(262f, 50f), ComicTheme.Ink,
                                            ComicShapeKind.RoundRect, 0f, Vector2.zero);
            tag.Corner = 7f;
            tag.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 3f);
            TextMeshProUGUI tagText = ComicKit.ReadableText("Text", tag.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(250f, 46f), 24f,
                                                            TextAlignmentOptions.Center, ComicTheme.White);
            tagText.fontStyle = FontStyles.Bold;
            tagText.characterSpacing = 6f;
            tagText.textWrappingMode = TextWrappingModes.NoWrap;
            tagText.text = "HERO UPGRADES";

            // Wallet pill + close button, top right.
            // The amount has its own column right of the coin, so no value can reach it (7 digits fit at full size).
            const float closeW = 72f, walletW = 298f, walletH = 70f, coinD = 46f, coinLeft = 14f, coinGap = 14f, amountRight = 22f;
            ComicShape wallet = ComicKit.Shape("Wallet", panel, new Vector2(0f, 1f), new Vector2(GroupRight - closeW - 18f - walletW * 0.5f, HeaderY), new Vector2(walletW, walletH),
                                               ComicTheme.White, ComicShapeKind.RoundRect, ComicTheme.Line, new Vector2(6f, -6f));
            wallet.Corner = 30f;
            BuildCoin(wallet.rectTransform, new Vector2(0f, 0.5f), new Vector2(coinLeft + coinD * 0.5f, 0f), coinD, 2.5f, Vector2.zero);
            walletText = ComicKit.ReadableText("Amount", wallet.rectTransform, new Vector2(1f, 0.5f), new Vector2(-amountRight, 0f),
                                               new Vector2(walletW - coinLeft - coinD - coinGap - amountRight, 56f), 35f,
                                               TextAlignmentOptions.Right, ComicTheme.Ink, new Vector2(1f, 0.5f));
            walletText.fontStyle = FontStyles.Bold;
            walletText.textWrappingMode = TextWrappingModes.NoWrap;
            walletText.enableAutoSizing = true;
            walletText.fontSizeMin = 20f;
            walletText.fontSizeMax = 35f;

            ComicButton close = ComicKit.IconButton("Close", panel, new Vector2(0f, 1f), new Vector2(GroupRight - closeW * 0.5f, HeaderY), new Vector2(closeW, walletH), ComicKit.Cross(0.2f, 0.9f), Close,
                                                    UpgradeCatalog.Get(UpgradeId.Strength).Color);
            close.Face.Line = ComicTheme.Line;
            close.Face.Dots = Color.clear;
            close.RestDrop = new Vector2(6f, -6f);
            close.Face.Corner = 14f;
            close.Face.transform.Find("Icon").GetComponent<ComicShape>().Fill = ComicTheme.White;
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            close.Refresh();

            // Cards: pages of four, sliding inside a clipped strip; a short last page is centered.
            int n = defs.Count;
            pageCount = Mathf.Max(1, (n + CardsPerPage - 1) / CardsPerPage);
            pageWidth = CardsPerPage * (CardW + CardGap);
            RectTransform strip = ComicKit.Rect("Cards", panel, new Vector2(0.5f, 0.5f), new Vector2(0f, CardsY), new Vector2(pageWidth + 20f, CardH + 40f));
            strip.localScale = Vector3.one * CardScale;
            strip.gameObject.AddComponent<RectMask2D>();
            pageContent = ComicKit.Rect("Pages", strip, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(pageWidth, CardH));
            var buys = new Selectable[n];
            for (int i = 0; i < n; i++)
            {
                int pg = i / CardsPerPage, slot = i % CardsPerPage;
                int onPage = Mathf.Min(CardsPerPage, n - pg * CardsPerPage);
                float x = pg * pageWidth + (slot - (onPage - 1) * 0.5f) * (CardW + CardGap);
                Card card = BuildCard(defs[i], pageContent, new Vector2(x, 0f), new Vector2(CardW, CardH));
                card.Home = new Vector2(x, 0f);
                cards.Add(card);
                buys[i] = card.Buy;
            }
            ComicKit.LinkHorizontal(buys);

            prevPage = nextPage = null;
            pageDots = null;
            if (pageCount > 1)
            {
                pageDots = new ComicShape[pageCount];
                for (int i = 0; i < pageCount; i++)
                {
                    pageDots[i] = ComicKit.Shape($"PageDot{i}", panel, new Vector2(0.5f, 0.5f), new Vector2(0f, DotsY), new Vector2(22f, 22f), ComicTheme.White,
                                                 ComicShapeKind.RoundRect, 3.5f, Vector2.zero);
                    pageDots[i].Corner = 7f;
                }
                float arrowX = 40f + pageCount * 26f;
                prevPage = ComicKit.IconButton("PrevPage", panel, new Vector2(0.5f, 0.5f), new Vector2(-arrowX, DotsY), new Vector2(54f, 42f), ComicKit.ArrowLeft,
                                               () => ShowPage(page - 1), ComicTheme.White, new Vector2(0.15f, 0f));
                nextPage = ComicKit.IconButton("NextPage", panel, new Vector2(0.5f, 0.5f), new Vector2(arrowX, DotsY), new Vector2(54f, 42f), ComicKit.ArrowRight,
                                               () => ShowPage(page + 1), ComicTheme.White, new Vector2(-0.15f, 0f));
                prevPage.Face.Dots = nextPage.Face.Dots = Color.clear;
            }
        }

        /// <summary>Puts the button label <paramref name="left"/> from the face's left edge, <paramref name="width"/> wide.</summary>
        static void PlaceLabel(RectTransform label, float left, float width)
        {
            label.sizeDelta = new Vector2(width, label.sizeDelta.y);
            label.anchoredPosition = new Vector2(left + width * 0.5f - (CardW - 2f * Pad) * 0.5f, 1f);
        }

        /// <summary>A two-stroke check mark drawn with rounded bars.</summary>
        static GameObject BuildCheck(Transform parent, Vector2 pos, float size, Color color)
        {
            RectTransform r = ComicKit.Rect("Check", parent, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            float w = Mathf.Max(3f, size * 0.17f);
            ComicShape shortBar = ComicKit.Shape("Short", r, new Vector2(0.5f, 0.5f), new Vector2(-size * 0.2f, -size * 0.08f), new Vector2(size * 0.46f, w), color,
                                                 ComicShapeKind.RoundRect, 0f, Vector2.zero);
            shortBar.Corner = w * 0.5f;
            shortBar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            ComicShape longBar = ComicKit.Shape("Long", r, new Vector2(0.5f, 0.5f), new Vector2(size * 0.12f, size * 0.02f), new Vector2(size * 0.72f, w), color,
                                                ComicShapeKind.RoundRect, 0f, Vector2.zero);
            longBar.Corner = w * 0.5f;
            longBar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 50f);
            return r.gameObject;
        }

        /// <summary>A small padlock (body + shackle).</summary>
        static GameObject BuildLock(Transform parent, Vector2 anchor, Vector2 pos, float size)
        {
            RectTransform r = ComicKit.Rect("Lock", parent, anchor, pos, new Vector2(size, size));
            ComicShape shackle = ComicKit.Shape("Shackle", r, new Vector2(0.5f, 0.5f), new Vector2(0f, size * 0.17f), new Vector2(size * 0.58f, size * 0.66f), Color.clear,
                                                ComicShapeKind.RoundRect, size * 0.11f, Vector2.zero);
            shackle.Corner = size * 0.28f;
            ComicShape body = ComicKit.Shape("Body", r, new Vector2(0.5f, 0.5f), new Vector2(0f, -size * 0.17f), new Vector2(size * 0.86f, size * 0.62f), ComicTheme.Yellow,
                                             ComicShapeKind.RoundRect, size * 0.08f, Vector2.zero);
            body.Corner = size * 0.13f;
            ComicKit.Shape("Hole", body.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.16f, size * 0.16f), ComicTheme.Ink,
                           ComicShapeKind.Ellipse, 0f, Vector2.zero);
            return r.gameObject;
        }

        /// <summary>The "POWER UP!" lettering: thin ink outline and a short block shadow, so every letter stays separate.</summary>
        Material HeadingMaterial()
        {
            var m = new Material(ComicTheme.Display.material) { name = "Shop Heading" };
            m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.06f);
            m.SetColor(ShaderUtilities.ID_OutlineColor, ComicTheme.Ink);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.14f);
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, ComicTheme.Ink);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.42f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.42f);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.2f);
            m.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            titleMats.Add(m);
            return m;
        }

        /// <summary>Card title lettering: the card color with a soft offset shadow (no heavy outline).</summary>
        Material TitleMaterialFor(Color face, Color shadow)
        {
            var m = new Material(ComicTheme.Display.material) { name = "Shop Card Title" };
            m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.14f);
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, shadow);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.7f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.7f);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.2f);
            m.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            titleMats.Add(m);
            return m;
        }

        Card BuildCard(UpgradeDef def, RectTransform parent, Vector2 pos, Vector2 size)
        {
            var card = new Card { Def = def, Teaser = UpgradeCatalog.IsTeaserCard(def) };
            Vector2 topLeft = new(0f, 1f), mid = new(0.5f, 0.5f), leftMid = new(0f, 0.5f), rightMid = new(1f, 0.5f);
            int levels = def.MaxLevel;
            // A teaser card wears a muted copy of its color (mostly grey, a hint of the hue left).
            Color tint = card.Teaser ? Muted(def.Color) : def.Color;

            ComicShape body = ComicKit.Shape(def.Id.ToString(), parent, mid, pos, size, ComicTheme.White, ComicShapeKind.RoundRect, ComicTheme.Line, new Vector2(10f, -10f));
            body.Corner = 26f;
            card.Root = body.rectTransform;
            RectTransform r = body.rectTransform;

            // Colored header: the top of a rounded shape, cut straight along an ink line.
            const float headerH = 200f;
            RectTransform clip = ComicKit.Rect("HeaderClip", r, new Vector2(0.5f, 1f), new Vector2(0f, -ComicTheme.Line), new Vector2(size.x - 2f * ComicTheme.Line, headerH),
                                               new Vector2(0.5f, 1f));
            clip.gameObject.AddComponent<RectMask2D>();
            ComicShape header = ComicKit.Shape("Header", clip, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x - 2f * ComicTheme.Line, headerH + 40f), tint,
                                               ComicShapeKind.RoundRect, 0f, Vector2.zero, new Vector2(0.5f, 1f));
            header.Corner = 21f;
            header.SetHalftone(ComicKit.Shade(tint, 0.84f), 13f, 0.02f, 0.4f, new Vector2(1f, -0.35f));
            ComicKit.Shape("HeaderLine", r, new Vector2(0.5f, 1f), new Vector2(0f, -ComicTheme.Line - headerH), new Vector2(size.x - 2f * ComicTheme.Line, 4.5f), ComicTheme.Ink,
                           ComicShapeKind.RoundRect, 0f, Vector2.zero).Corner = 0f;

            // White circle with the icon.
            ComicShape circle = ComicKit.Shape("IconCircle", r, new Vector2(0.5f, 1f), new Vector2(0f, -ComicTheme.Line - headerH * 0.5f), new Vector2(166f, 166f), ComicTheme.White,
                                               ComicShapeKind.Ellipse, ComicTheme.Line, new Vector2(6f, -6f));
            RectTransform icon = ComicKit.Rect("Icon", circle.transform, mid, Vector2.zero, new Vector2(120f, 120f));
            icon.localScale = Vector3.one * 1.08f;
            (def.Icon ?? UpgradeIcons.Generic)(icon, tint);
            if (card.Teaser) UpgradeIcons.Mute(icon);

            // Locked: a padlock badge on the circle's rim.
            ComicShape lockBadge = ComicKit.Shape("LockBadge", circle.transform, mid, new Vector2(60f, -56f), new Vector2(58f, 58f), ComicTheme.White, ComicShapeKind.Ellipse,
                                                  ComicTheme.LineSmall, ComicTheme.DropSmall);
            BuildLock(lockBadge.transform, mid, Vector2.zero, 36f);
            card.LockBadge = lockBadge.gameObject;

            // Teaser: a red "FULL GAME" ribbon in the header's top-left corner (the key sticker's place on the right stays empty).
            if (card.Teaser) BuildTeaserRibbon(r);

            // Activated powers: the key on a small sticker in the header's corner (not on teasers: no key does anything).
            if (!card.Teaser && !string.IsNullOrEmpty(def.Key))
            {
                ComicShape key = ComicKit.Shape("Key", r, new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector2(92f, 40f), ComicTheme.White, ComicShapeKind.RoundRect,
                                                ComicTheme.LineSmall, ComicTheme.DropSmall, new Vector2(1f, 1f));
                key.Corner = 9f;
                TextMeshProUGUI kt = ComicKit.ReadableText("Text", key.transform, mid, new Vector2(0f, 0f), new Vector2(86f, 36f), 24.5f, TextAlignmentOptions.Center, ComicTheme.Ink);
                kt.textWrappingMode = TextWrappingModes.NoWrap;
                kt.text = $"KEY <b>{def.Key}</b>";
                if (KeyAction(def.Id) != null) cardKeys.Add((kt, KeyAction(def.Id), def.Key));
            }

            // Title in the card color (bright colors go a step deeper to read on white).
            bool bright = def.Color.grayscale > 0.66f;
            Color titleFace = bright ? Color.Lerp(def.Color, new Color(0.9f, 0.56f, 0.02f), 0.6f) : ComicKit.Shade(def.Color, 0.94f);
            Color titleShadow = bright ? new Color(0.68f, 0.42f, 0.03f) : Color.Lerp(def.Color, ComicTheme.White, 0.62f);
            if (card.Teaser)
            {
                // Muted, but dark enough to read on white (the name is the teaser).
                titleFace = Color.Lerp(Muted(titleFace), ComicTheme.InkSoft, 0.35f);
                titleShadow = Color.Lerp(titleFace, ComicTheme.White, 0.68f);
            }
            TextMeshProUGUI name = ComicKit.Text("Name", r, topLeft, new Vector2(Pad, -254f), new Vector2(size.x - 2f * Pad, 64f), 54f, TextAlignmentOptions.Left, titleFace,
                                                 pivot: leftMid);
            name.fontSharedMaterial = TitleMaterialFor(titleFace, titleShadow);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.enableAutoSizing = true;
            name.fontSizeMin = 34f;
            name.fontSizeMax = 54f;
            name.text = def.Name;

            TextMeshProUGUI tagline = ComicKit.ReadableText("Tagline", r, topLeft, new Vector2(Pad, -301f), new Vector2(size.x - 2f * Pad, 34f), 25f, TextAlignmentOptions.Left,
                                                            ComicTheme.InkSoft, leftMid);
            tagline.textWrappingMode = TextWrappingModes.NoWrap;
            tagline.enableAutoSizing = true;
            tagline.fontSizeMin = 22f; // the strip draws at CardScale
            tagline.fontSizeMax = 25f;
            tagline.text = def.Tagline;

            // Segmented level bar + "LV 2/3".
            const float barW = 250f, segGap = 8f, segH = 21f;
            float segW = (barW - (levels - 1) * segGap) / levels;
            card.Segments = new ComicShape[levels];
            for (int i = 0; i < levels; i++)
            {
                ComicShape seg = ComicKit.Shape($"Segment{i}", r, topLeft, new Vector2(Pad + i * (segW + segGap), -349f), new Vector2(segW, segH), SegmentEmpty,
                                                ComicShapeKind.RoundRect, 3.5f, Vector2.zero, leftMid);
                seg.Corner = 7f;
                card.Segments[i] = seg;
            }
            card.LevelLabel = ComicKit.ReadableText("Level", r, new Vector2(1f, 1f), new Vector2(-Pad, -349f), new Vector2(92f, 32f), 25f, TextAlignmentOptions.Right,
                                                    ComicTheme.Ink, rightMid);
            card.LevelLabel.fontStyle = FontStyles.Bold;
            card.LevelLabel.textWrappingMode = TextWrappingModes.NoWrap;

            // One row per level: check (owned), dashed "NEXT" row, or a grey numbered circle (locked).
            card.NextBars = new ComicShape[levels];
            card.Marks = new ComicShape[levels];
            card.Checks = new GameObject[levels];
            card.Numbers = new TextMeshProUGUI[levels];
            card.Rows = new TextMeshProUGUI[levels];
            card.NextTags = new TextMeshProUGUI[levels];
            for (int i = 0; i < levels; i++)
            {
                float y = -RowY - i * RowPitch;
                ComicShape bar = ComicKit.Shape($"Next{i}", r, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(size.x - 2f * Pad + 4f, RowH),
                                                Color.Lerp(def.Color, ComicTheme.White, 0.82f), ComicShapeKind.RoundRect, 0f, Vector2.zero);
                bar.Corner = 13f;
                RectTransform dashRt = ComicKit.Stretch("Dashes", bar.transform);
                var dashes = dashRt.gameObject.AddComponent<ComicDashedBorder>();
                dashes.raycastTarget = false;
                dashes.color = ComicTheme.Ink;
                dashes.Corner = 13f;
                card.NextBars[i] = bar;

                ComicShape mark = ComicKit.Shape($"Mark{i}", r, topLeft, new Vector2(Pad + 30f, y), new Vector2(42f, 42f), MarkEmpty, ComicShapeKind.Ellipse, 3.5f, Vector2.zero);
                card.Marks[i] = mark;
                card.Checks[i] = BuildCheck(mark.transform, new Vector2(0f, 0f), 26f, ComicTheme.White);
                TextMeshProUGUI number = ComicKit.ReadableText("Number", mark.transform, mid, new Vector2(0f, 0f), new Vector2(36f, 36f), 23f, TextAlignmentOptions.Center);
                number.fontStyle = FontStyles.Bold;
                number.text = (i + 1).ToString(CultureInfo.InvariantCulture);
                card.Numbers[i] = number;

                TextMeshProUGUI row = ComicKit.ReadableText($"Row{i}", r, topLeft, new Vector2(Pad + 62f, y), new Vector2(size.x - 2f * Pad - 80f, RowH - 4f), RowFont,
                                                            TextAlignmentOptions.Left, pivot: leftMid);
                row.lineSpacing = -10f;
                row.textWrappingMode = TextWrappingModes.Normal;
                row.text = def.LevelText[i];
                card.Rows[i] = row;

                TextMeshProUGUI tag = ComicKit.ReadableText($"NextTag{i}", r, new Vector2(1f, 1f), new Vector2(-Pad - 8f, y), new Vector2(76f, 30f), 24.5f,
                                                            TextAlignmentOptions.Right, ComicTheme.Ink, rightMid);
                tag.fontStyle = FontStyles.Bold;
                tag.characterSpacing = 1f;
                tag.textWrappingMode = TextWrappingModes.NoWrap;
                tag.text = "NEXT";
                card.NextTags[i] = tag;
            }

            // Bottom button: UPGRADE + coin price / NEED COINS / MAXED OUT / locked.
            const float buttonH = 80f;
            ComicButton buy = ComicKit.Button("Buy", r, new Vector2(0.5f, 0f), new Vector2(0f, 30f + buttonH * 0.5f), new Vector2(size.x - 2f * Pad, buttonH), "UPGRADE",
                                              () => Buy(card), ButtonYellow, 40f, sparks: false);
            buy.Face.Corner = 16f;
            buy.Face.Dots = Color.clear;
            buy.RestDrop = new Vector2(6f, -6f);
            buy.Label.rectTransform.sizeDelta = new Vector2(size.x - 2f * Pad - 40f, buttonH - 8f);
            buy.Label.alignment = TextAlignmentOptions.Left;
            buy.Label.enableAutoSizing = true;
            buy.Label.fontSizeMin = 26f;
            buy.Label.fontSizeMax = 40f;
            card.Buy = buy;

            ComicShape pill = ComicKit.Shape("Price", buy.Face.transform, rightMid, new Vector2(-14f, 0f), new Vector2(140f, 48f), ComicTheme.White, ComicShapeKind.RoundRect,
                                             ComicTheme.LineSmall, Vector2.zero, rightMid);
            pill.Corner = 20f;
            BuildCoin(pill.rectTransform, leftMid, new Vector2(24f, 0f), 30f, 2f, Vector2.zero);
            TextMeshProUGUI price = ComicKit.ReadableText("Amount", pill.transform, rightMid, new Vector2(-13f, 0f), new Vector2(88f, 40f), 25f, TextAlignmentOptions.Right,
                                                          ComicTheme.Ink, rightMid);
            price.fontStyle = FontStyles.Bold;
            price.textWrappingMode = TextWrappingModes.NoWrap;
            price.enableAutoSizing = true;
            price.fontSizeMin = 20f;
            price.fontSizeMax = 25f;
            card.PricePill = pill;
            card.PriceText = price;
            card.MaxCheck = BuildCheck(buy.Face.transform, new Vector2(-92f, 0f), 30f, ComicTheme.InkSoft);
            card.LockIcon = BuildLock(buy.Face.transform, leftMid, new Vector2(32f, 0f), 36f);

            // Teaser: the note that pops in over the gap above the button when it is pressed (hidden by alpha, never SetActive).
            if (card.Teaser)
            {
                ComicShape note = ComicKit.Shape("Note", r, new Vector2(0.5f, 0f), new Vector2(0f, 30f + buttonH + 42f), new Vector2(size.x - 2f * Pad - 10f, 52f),
                                                 ComicTheme.Yellow, ComicShapeKind.RoundRect, ComicTheme.LineSmall, ComicTheme.DropSmall);
                note.Corner = 12f;
                TextMeshProUGUI nt = ComicKit.ReadableText("Text", note.transform, mid, new Vector2(0f, 1f), new Vector2(size.x - 2f * Pad - 30f, 44f), 24f,
                                                           TextAlignmentOptions.Center, ComicTheme.Ink);
                nt.fontStyle = FontStyles.Bold;
                nt.textWrappingMode = TextWrappingModes.NoWrap;
                nt.enableAutoSizing = true;
                nt.fontSizeMin = 22f;
                nt.fontSizeMax = 24f;
                nt.text = TeaserNote;
                card.Note = note.gameObject.AddComponent<CanvasGroup>();
                card.Note.alpha = 0f;
                card.Note.blocksRaycasts = false;
                card.Note.interactable = false;

                // Locked power = a "classified" signal: scrambled name / tagline / level lines, glitch hits, glitched icon.
                card.Glitch = TeaserGlitch.Attach(r.gameObject, 7919 * ((int)def.Id + 3) + 101);
                card.Glitch.SetName(name, def.Name);
                card.Glitch.SetTagline(tagline, def.Tagline);
                for (int i = 0; i < levels; i++) card.Glitch.AddRow(card.Rows[i], def.LevelText[i]);
                card.Glitch.SetIcon(icon);
            }
            return card;
        }

        /// <summary>Locked teaser color: most of the hue taken out and lighter, like the muted icon art.</summary>
        static Color Muted(Color c)
        {
            float g = c.grayscale;
            Color m = Color.Lerp(c, new Color(g, g, g), 0.72f);
            return Color.Lerp(m, new Color(0.86f, 0.85f, 0.88f), 0.3f);
        }

        /// <summary>The red "FULL GAME" / "COMING SOON" ribbon (swallowtail, white Bangers) on a teaser card's top-left corner.</summary>
        void BuildTeaserRibbon(RectTransform card)
        {
            // Straddles the card's top edge, so it never reaches the icon circle (which is narrow up there).
            const float h = 42f;
            TextMeshProUGUI text = ComicKit.Text("Text", card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, h), 28f, TextAlignmentOptions.Center, ComicTheme.White);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.characterSpacing = 2f;
            float w = Mathf.Ceil(text.GetPreferredValues(TeaserRibbon, 600f, h).x) + 46f;
            ComicShape ribbon = ComicKit.Shape("TeaserRibbon", card, new Vector2(0f, 1f), new Vector2(-4f, 14f), new Vector2(w, h), ComicTheme.Red,
                                               ComicShapeKind.Polygon, ComicTheme.LineSmall, ComicTheme.DropSmall, new Vector2(0f, 1f));
            ribbon.SetPolygon(TeaserRibbonShape);
            ribbon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -3f);
            RectTransform tr = text.rectTransform;
            tr.SetParent(ribbon.transform, false);
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
            tr.sizeDelta = new Vector2(w - 30f, h);
            tr.anchoredPosition = new Vector2(-6f, 1f);
            text.text = TeaserRibbon;
        }

        // Flag with a notched (swallowtail) right end, in the shape's -1..1 box.
        static readonly Vector2[] TeaserRibbonShape = { new(-1f, 1f), new(1f, 1f), new(0.8f, 0f), new(1f, -1f), new(-1f, -1f) };

        // ---------------- HUD "hero credits" widget ----------------

        static readonly Color GainColor = ComicTheme.Green;
        static readonly Color SpendColor = ComicTheme.Red;
        static readonly Color CoinFace = new(1f, 0.8f, 0.16f);
        static readonly Color CoinRim = new(0.88f, 0.57f, 0.08f);
        static readonly Color CoinRimDots = new(0.72f, 0.42f, 0.04f);
        static readonly Color CoinFaceDots = new(0.95f, 0.64f, 0.1f);
        static readonly Color CoinLight = new(1f, 0.95f, 0.66f);
        static readonly Color CoinEmboss = new(0.55f, 0.3f, 0.04f);
        static readonly Color RibbonFill = new(0.494f, 0.247f, 0.62f); // Team purple (HeroInfo Team #7E3F9E)
        static readonly Vector2 CoinPos = new(29f, 0f);
        const float CoinSize = 58f;
        static readonly Vector2[] Chevron2 =
        {
            new(-0.8f, -0.5f), new(0f, 0.3f), new(0.8f, -0.5f),
            new(0.8f, -0.05f), new(0f, 0.75f), new(-0.8f, -0.05f),
        };
        static readonly Vector2[] RibbonShape = { new(-1f, 1f), new(1f, 1f), new(0.86f, 0f), new(1f, -1f), new(-1f, -1f) };

        /// <summary>
        /// The hero-credits coin: chunky gold disc (inked rim, halftone shade, highlight crescent and the Team emblem
        /// embossed on it). Shared by the HUD counter and the shop's wallet; <paramref name="size"/> 58 = the HUD size.
        /// </summary>
        static RectTransform BuildCoin(RectTransform parent, Vector2 anchor, Vector2 pos, float size, float line, Vector2 drop)
        {
            float k = size / CoinSize;
            Vector2 mid = new(0.5f, 0.5f);
            RectTransform c = ComicKit.Rect("Coin", parent, anchor, pos, new Vector2(size, size));
            ComicShape rim = ComicKit.Shape("Rim", c, mid, Vector2.zero, new Vector2(size, size), CoinRim, ComicShapeKind.Ellipse, line, drop);
            rim.SetHalftone(CoinRimDots, 5f * k, 0.04f, 0.46f, new Vector2(1f, -1f));
            ComicShape face = ComicKit.Shape("Face", c, mid, Vector2.zero, new Vector2(42f, 42f) * k, CoinFace, ComicShapeKind.Ellipse, 2f * k, Vector2.zero);
            face.SetHalftone(CoinFaceDots, 5f * k, 0f, 0.42f, new Vector2(1f, -1f));
            // Highlight crescent: a light disc, mostly covered by a face-colored one shifted toward the bottom-right.
            ComicKit.Shape("Shine", c, mid, new Vector2(-3f, 3f) * k, new Vector2(31f, 31f) * k, CoinLight, ComicShapeKind.Ellipse, 0f, Vector2.zero);
            ComicKit.Shape("ShineCut", c, mid, new Vector2(1f, -1f) * k, new Vector2(32f, 32f) * k, CoinFace, ComicShapeKind.Ellipse, 0f, Vector2.zero);
            // Embossed Team emblem: hexagon with an upward chevron, lit from the top-left.
            ComicKit.Shape("HexLight", c, mid, new Vector2(-1f, 1f) * k, new Vector2(24f, 24f) * k, CoinLight, ComicShapeKind.Polygon, 0f, Vector2.zero)
                    .SetPolygon(Hexagon);
            ComicShape hex = ComicKit.Shape("Hex", c, mid, Vector2.zero, new Vector2(24f, 24f) * k, CoinRim, ComicShapeKind.Polygon, 0f, new Vector2(1.5f, -1.5f) * k);
            hex.SetPolygon(Hexagon);
            hex.ShadowColor = CoinEmboss;
            ComicShape chevron = ComicKit.Shape("Chevron", c, mid, new Vector2(0f, 1f) * k, new Vector2(15f, 13f) * k, CoinLight, ComicShapeKind.Polygon, 0f,
                                                new Vector2(1f, -1f) * k);
            chevron.SetPolygon(Chevron2, new Vector2(0f, 0.5f));
            chevron.ShadowColor = CoinEmboss;
            return c;
        }

        /// <summary>
        /// Top-right under the FLOOR card: the coin over a tilted purple ribbon with the amount in comic lettering and a
        /// little "CREDITS" tag. All <see cref="ComicShape"/> vectors, sized for the HUD.
        /// </summary>
        void BuildCreditsWidget(RectTransform root)
        {
            const float w = 230f, h = CoinSize, ribbonW = 196f, ribbonH = 40f;
            float top = Hud.CardTop + Hud.CardHeight + Hud.Gap + 4f; // under the floor card and its shadow
            badge = ComicKit.Rect("Credits", root, new Vector2(1f, 1f), new Vector2(-Hud.Margin, -top), new Vector2(w, h), new Vector2(1f, 1f));
            Vector2 mid = new(0.5f, 0.5f);

            // Ribbon with the amount.
            ComicShape ribbon = ComicKit.Shape("Ribbon", badge, new Vector2(1f, 0.5f), new Vector2(0f, -1f), new Vector2(ribbonW, ribbonH), RibbonFill,
                                               ComicShapeKind.Polygon, Hud.Line, Hud.Drop, new Vector2(1f, 0.5f));
            ribbon.SetPolygon(RibbonShape, new Vector2(-0.3f, 0f));
            ribbon.SetHalftone(ComicKit.Shade(RibbonFill, 0.78f), 8f, 0.03f, 0.42f, new Vector2(1f, -1f));
            ribbon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -2f);
            badgeText = ComicKit.Title("Count", ribbon.transform, new Vector2(1f, 0.5f), new Vector2(-24f, 1f), new Vector2(ribbonW - 54f, ribbonH), 32f,
                                       ComicTheme.Yellow, TextAlignmentOptions.Right);
            badgeText.rectTransform.pivot = new Vector2(1f, 0.5f);
            badgeText.enableAutoSizing = true;
            badgeText.fontSizeMin = 22f;
            badgeText.fontSizeMax = 32f;
            countRt = badgeText.rectTransform;

            // "CREDITS" tag on the ribbon's top edge.
            TextMeshProUGUI tagText = ComicKit.Text("Label", badge, mid, Vector2.zero, new Vector2(120f, 20f), 17f, TextAlignmentOptions.Center);
            tagText.textWrappingMode = TextWrappingModes.NoWrap;
            float tagW = Mathf.Ceil(tagText.GetPreferredValues("CREDITS", 300f, 0f).x) + 16f;
            ComicShape tag = ComicKit.Shape("Tag", ribbon.transform, new Vector2(0f, 1f), new Vector2(34f, 1f), new Vector2(tagW, 20f), ComicTheme.Yellow,
                                            ComicShapeKind.RoundRect, 2f, new Vector2(2f, -2f), new Vector2(0f, 0.5f));
            tag.Corner = 3f;
            tag.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f);
            RectTransform tr = tagText.rectTransform;
            tr.SetParent(tag.transform, false);
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            tr.anchoredPosition = new Vector2(0f, 1f);
            tagText.text = "CREDITS";

            // The coin (drawn over the ribbon's left end). Spins around its vertical axis on a change.
            coin = BuildCoin(badge, new Vector2(0f, 0.5f), CoinPos, CoinSize, Hud.Line, Hud.DropThin);

            // A little twinkle at the coin's top-right (does not spin with it).
            ComicShape star = ComicKit.Shape("Sparkle", badge, new Vector2(0f, 0.5f), CoinPos + new Vector2(19f, 19f), new Vector2(17f, 17f), ComicTheme.White,
                                             ComicShapeKind.Burst, 1.5f, Vector2.zero);
            star.SetBurst(4, 0.3f, 1, 0f);
            sparkle = star.rectTransform;

            // Floating "+N" / "-N", left of the coin.
            gainText = ComicKit.Title("Gain", badge, new Vector2(0f, 0.5f), GainPos, new Vector2(170f, 40f), 30f, GainColor, TextAlignmentOptions.Right);
            gainRt = gainText.rectTransform;
            gainRt.pivot = new Vector2(1f, 0.5f);
            gainGroup = gainText.gameObject.AddComponent<CanvasGroup>();
            gainGroup.alpha = 0f;
        }

        static readonly Vector2[] Hexagon = MakeHexagon();

        static Vector2[] MakeHexagon()
        {
            var p = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / 3f;
                p[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            return p;
        }
    }
}
