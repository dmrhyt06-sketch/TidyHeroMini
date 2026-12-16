using TidyHero.Tidy;
using TidyHero.UI;
using TidyHero.Upgrades;
using TidyHero.Upgrades.Dog;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.Environment
{
    // ------------------------------------------------------------------------------------------------
    // Program 1: the HQ dashboard. Left: the big TIDIED ring (eased numbers). Right: three panels that take turns every
    // PanelSeconds (rooms / heroes / team). Bottom right: LAST PLACED card that slides in, with the combo tier echo.
    // Header: team emblem + HQ STATUS, shift clock, credits. Zero progress = attract mode ("AWAITING HERO...", spinning arc).
    // Game state is sampled every 0.5 s (ints only, texts change only when a value does; TMP SetText, no garbage).
    // ------------------------------------------------------------------------------------------------
    public partial class HallTv
    {
        const float PanelSeconds = 12f, SlideSeconds = 0.7f, SampleSeconds = 0.5f;
        static readonly Color Violet = new(0.16f, 0.1f, 0.32f), VioletDeep = new(0.07f, 0.05f, 0.16f);
        static readonly Color Gold = new(1f, 0.78f, 0.2f), GoldDim = new(0.62f, 0.46f, 0.14f);
        static readonly Color Cyan = new(0.35f, 0.88f, 0.95f), BarTrack = new(0.24f, 0.18f, 0.42f);
        static readonly string[] RoomIds = { "armory", "training", "lab" };
        static readonly string[] RoomNames = { "ARMORY", "TRAINING", "LAB" };
        static readonly Color[] RoomColors = { new(0.56f, 0.66f, 0.84f), new(1f, 0.56f, 0.14f), new(0.36f, 0.86f, 0.8f) };
        static readonly string[] TierWords = { "CHAIN!", "NEAT!", "DASHING!", "HEROIC!", "STELLAR!", "LEGENDARY!" };
        static readonly int[] TierAt = { 2, 3, 5, 10, 15, 25 };

        // header
        TextMeshProUGUI clockText, creditsText;
        // ring
        Image ringFill, ringSpin;
        TextMeshProUGUI tidiedNum, tidiedTotal, tidiedPct, tidiedLabel, attractText;
        // panels
        RectTransform[] panels;
        CanvasGroup[] panelGroups;
        TextMeshProUGUI panelTab;
        ComicShape panelTabShape;
        static readonly string[] PanelTitles = { "ROOMS", "HEROES", "TEAM" };
        readonly ComicBar[] roomBars = new ComicBar[3];
        readonly TextMeshProUGUI[] roomCounts = new TextMeshProUGUI[3];
        readonly RoomZone[] rooms = new RoomZone[3];
        readonly ComicBar[] heroBars = new ComicBar[5];
        readonly TextMeshProUGUI[] heroCounts = new TextMeshProUGUI[5];
        TextMeshProUGUI dogNum, dogState, collectNum, comboBest, rowsNum;
        // last placed + combo
        RectTransform lastCard;
        TextMeshProUGUI lastName, lastHero, lastLabel;
        RawImage lastEmblem;
        RectTransform comboBadge;
        TextMeshProUGUI comboWord, comboNum;

        int panel, nextPanel = -1;
        float panelClock, slideT = -1f, sampleClock = 99f, attractT, lastSlideT = -1f, comboShown;
        // sampled state (ints) and what is on screen
        int filled = -1, total = -1, credits = -1, clockSec = -1, dogDelivered = -1, collected = -1, bestCombo = -1, rows = -1, combo = -1;
        string dogStateName;
        readonly int[] roomFilled = { -1, -1, -1 }, roomTotal = { -1, -1, -1 };
        readonly int[] heroFilled = new int[5], heroTotal = new int[5], heroShown = { -1, -1, -1, -1, -1 };
        float shownTidied, shownPct;
        int shownTidiedInt = -1, shownPctInt = -1;
        bool attract = true, attractShown, attractApplied; // applied on the first tick (everything is built visible)
        TidyItemDefinition pendingPlaced;
        Sprite ringSprite, ringThin;
        Texture2D bgTex;

        void BuildDashboard(RectTransform parent)
        {
            Vector2 tl = new(0f, 1f);
            bgTex = GradientTex(Violet, VioletDeep);
            var bg = ComicKit.Stretch("Bg", parent).gameObject.AddComponent<RawImage>();
            bg.texture = bgTex;
            bg.raycastTarget = false;
            ComicShape dots = ComicKit.StretchShape("Dots", parent, Color.white, 0f, ComicShapeKind.Dots, 0f, Vector2.zero);
            dots.SetHalftone(new Color(0.42f, 0.3f, 0.75f, 0.35f), 22f, 0.02f, 0.3f, new Vector2(1f, -0.7f));
            // frame: gold line inside the edge (thick: thin lines shimmer at 25 m)
            Frame(parent, 14f, 7f, Gold);

            // ---- header
            ComicShape head = ComicKit.Shape("Header", parent, tl, new Vector2(40f, -26f), new Vector2(1200f, 78f), new Color(0.24f, 0.15f, 0.48f),
                                             ComicShapeKind.RoundRect, 5f, new Vector2(5f, -5f), tl);
            Sub(head.rectTransform); // the clock changes every second
            head.Corner = 12f;
            var emblem = ComicKit.Rect("Emblem", head.transform, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(72f, 72f), new Vector2(0f, 0.5f))
                                 .gameObject.AddComponent<RawImage>();
            emblem.texture = HeroEmblems.Get(HeroId.Team);
            emblem.raycastTarget = false;
            TitleT("Title", head.transform, new Vector2(0f, 0.5f), new Vector2(100f, 2f), new Vector2(440f, 70f), 46f, Cream, TextAlignmentOptions.Left)
                    .rectTransform.pivot = new Vector2(0f, 0.5f);
            head.transform.Find("Title").GetComponent<TextMeshProUGUI>().text = "HQ STATUS";
            TextMeshProUGUI sl = TextT("ShiftLabel", head.transform, new Vector2(1f, 0.5f), new Vector2(-520f, 2f), new Vector2(120f, 60f), 30f,
                                               TextAlignmentOptions.Right, Lavender, pivot: new Vector2(1f, 0.5f));
            sl.text = "SHIFT";
            clockText = TitleT("Clock", head.transform, new Vector2(1f, 0.5f), new Vector2(-380f, 2f), new Vector2(180f, 70f), 46f, Cream,
                                       TextAlignmentOptions.Left);
            clockText.rectTransform.pivot = new Vector2(0f, 0.5f);
            clockText.rectTransform.anchoredPosition = new Vector2(-505f, 2f);
            ComicShape coin = ComicKit.Shape("Coin", head.transform, new Vector2(1f, 0.5f), new Vector2(-250f, 0f), new Vector2(54f, 54f), Gold,
                                             ComicShapeKind.Ellipse, 5f, new Vector2(3f, -3f));
            TextMeshProUGUI star = TextT("Star", coin.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(54f, 54f), 40f,
                                                 TextAlignmentOptions.Center, new Color(0.55f, 0.32f, 0.05f));
            star.text = "$";
            creditsText = TitleT("Credits", head.transform, new Vector2(1f, 0.5f), new Vector2(-212f, 2f), new Vector2(200f, 70f), 46f, Cream,
                                         TextAlignmentOptions.Left);
            creditsText.rectTransform.pivot = new Vector2(0f, 0.5f);

            // ---- the big ring
            ringSprite = RingSprite(0.78f, 1f);
            ringThin = RingSprite(0.9f, 0.97f);
            RectTransform ring = ComicKit.Rect("Ring", parent, tl, new Vector2(290f, -370f), new Vector2(430f, 430f));
            Sub(ring);
            ComicShape disc = ComicKit.Shape("Disc", ring, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(430f, 430f), new Color(0.11f, 0.07f, 0.24f),
                                             ComicShapeKind.Ellipse, 8f, new Vector2(6f, -6f));
            disc.SetHalftone(new Color(0.25f, 0.17f, 0.5f), 16f, 0.02f, 0.32f, new Vector2(1f, -1f));
            Image back = NewImage("Back", ring, ringSprite, new Color(0.3f, 0.22f, 0.52f), 384f);
            ringFill = NewImage("Fill", ring, ringSprite, Gold, 384f);
            ringFill.type = Image.Type.Filled;
            ringFill.fillMethod = Image.FillMethod.Radial360;
            ringFill.fillOrigin = (int)Image.Origin360.Top;
            ringFill.fillClockwise = true;
            ringFill.fillAmount = 0f;
            NewImage("Inner", ring, ringThin, new Color(1f, 0.9f, 0.55f, 0.55f), 300f);
            ringSpin = NewImage("Spin", ring, ringSprite, Cyan, 384f);
            ringSpin.type = Image.Type.Filled;
            ringSpin.fillMethod = Image.FillMethod.Radial360;
            ringSpin.fillAmount = 0.18f;
            tidiedLabel = TextT("Label", ring, new Vector2(0.5f, 0.5f), new Vector2(0f, 92f), new Vector2(300f, 50f), 38f, TextAlignmentOptions.Center,
                                        Lavender);
            tidiedLabel.text = "TIDIED";
            tidiedNum = TitleT("Num", ring, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(300f, 120f), 104f, Cream);
            tidiedTotal = TextT("Total", ring, new Vector2(0.5f, 0.5f), new Vector2(0f, -62f), new Vector2(300f, 50f), 38f, TextAlignmentOptions.Center,
                                        Lavender);
            tidiedPct = TitleT("Pct", ring, new Vector2(0.5f, 0.5f), new Vector2(0f, -112f), new Vector2(220f, 56f), 46f, Cream);
            attractText = TitleT("Attract", ring, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(300f, 150f), 50f, Cream);
            attractText.textWrappingMode = TextWrappingModes.Normal;
            attractText.lineSpacing = -6f;
            attractText.text = "AWAITING\nHERO...";

            // ---- rotating panels
            RectTransform box = ComicKit.Rect("Panels", parent, tl, new Vector2(560f, -132f), new Vector2(680f, 350f), tl);
            Sub(box);
            ComicShape boxBg = ComicKit.StretchShape("Bg", box, new Color(0.13f, 0.08f, 0.28f), 0f, ComicShapeKind.RoundRect, 6f, new Vector2(6f, -6f));
            boxBg.Ink = Gold;
            boxBg.Corner = 14f;
            panelTabShape = ComicKit.Shape("Tab", box, tl, new Vector2(22f, 4f), new Vector2(230f, 56f), Gold, ComicShapeKind.RoundRect, 5f, new Vector2(4f, -4f),
                                           new Vector2(0f, 0.5f));
            panelTabShape.Corner = 8f;
            panelTab = TextT("Text", panelTabShape.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(220f, 56f), 38f,
                                     TextAlignmentOptions.Center, ComicTheme.Ink);
            panelTab.text = PanelTitles[0];
            // panels cross-fade with a small drift (no mask: clipping costs every frame on a world-space canvas)
            var clip = ComicKit.Rect("Clip", box, new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(640f, 300f));
            panels = new RectTransform[3];
            panelGroups = new CanvasGroup[3];
            for (int i = 0; i < 3; i++)
            {
                panels[i] = ComicKit.Rect(PanelTitles[i], clip, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 300f));
                panelGroups[i] = panels[i].gameObject.AddComponent<CanvasGroup>();
                panelGroups[i].alpha = i == 0 ? 1f : 0f;
            }
            for (int i = 0; i < 3; i++)
            {
                float y = 92f - i * 92f;
                TextMeshProUGUI n = TitleT("Name", panels[0], new Vector2(0f, 0.5f), new Vector2(0f, y + 24f), new Vector2(420f, 50f), 40f, Cream,
                                                   TextAlignmentOptions.Left);
                n.rectTransform.pivot = new Vector2(0f, 0.5f);
                n.text = RoomNames[i];
                roomBars[i] = ComicKit.Bar("Bar", panels[0], new Vector2(0f, 0.5f), new Vector2(0f, y - 18f), new Vector2(450f, 34f), RoomColors[i],
                                           new Vector2(0f, 0.5f), 4f, new Vector2(3f, -3f));
                roomCounts[i] = TitleT("Count", panels[0], new Vector2(1f, 0.5f), new Vector2(0f, y - 4f), new Vector2(170f, 60f), 44f, Cream,
                                               TextAlignmentOptions.Right);
                roomCounts[i].rectTransform.pivot = new Vector2(1f, 0.5f);
                roomBars[i].Frame.Fill = BarTrack; // empty reads as empty (a white track read as "full" from afar)
            }
            for (int i = 0; i < 5; i++)
            {
                HeroId hero = HeroEmblems.Order[i];
                float y = 116f - i * 58f;
                var em = ComicKit.Rect("Emblem", panels[1], new Vector2(0f, 0.5f), new Vector2(0f, y), new Vector2(54f, 54f), new Vector2(0f, 0.5f))
                                 .gameObject.AddComponent<RawImage>();
                em.texture = HeroEmblems.Get(hero);
                em.raycastTarget = false;
                heroBars[i] = ComicKit.Bar("Bar", panels[1], new Vector2(0f, 0.5f), new Vector2(66f, y), new Vector2(390f, 34f), HeroInfo.Color(hero),
                                           new Vector2(0f, 0.5f), 4f, new Vector2(3f, -3f));
                heroCounts[i] = TitleT("Count", panels[1], new Vector2(1f, 0.5f), new Vector2(0f, y + 2f), new Vector2(170f, 56f), 42f, Cream,
                                               TextAlignmentOptions.Right);
                heroCounts[i].rectTransform.pivot = new Vector2(1f, 0.5f);
                heroBars[i].Frame.Fill = BarTrack;
            }
            dogNum = Tile(panels[2], new Vector2(-160f, 64f), "FRECKLES", new Color(0.17f, 0.66f, 0.63f), out dogState);
            dogState.text = "ON HIS WAY";
            collectNum = Tile(panels[2], new Vector2(160f, 64f), "COLLECTED", new Color(0.78f, 0.16f, 0.2f), out TextMeshProUGUI s1); s1.text = "";
            comboBest = Tile(panels[2], new Vector2(-160f, -80f), "BEST COMBO", new Color(0.82f, 0.42f, 0.08f), out TextMeshProUGUI s2); s2.text = "";
            rowsNum = Tile(panels[2], new Vector2(160f, -80f), "FULL ROWS", new Color(0.36f, 0.28f, 0.78f), out TextMeshProUGUI s3); s3.text = "";

            // ---- last placed card + combo echo
            lastCard = ComicKit.Rect("LastPlaced", parent, tl, new Vector2(900f, -564f), new Vector2(680f, 118f));
            Sub(lastCard);
            ComicShape card = ComicKit.StretchShape("Card", lastCard, new Color(0.98f, 0.95f, 0.88f), 0f, ComicShapeKind.RoundRect, 6f, new Vector2(6f, -6f));
            card.Corner = 14f;
            card.SetHalftone(new Color(0.93f, 0.84f, 0.68f), 14f, 0.02f, 0.3f, new Vector2(1f, -0.8f));
            ComicShape lt = ComicKit.Shape("Tab", lastCard, tl, new Vector2(20f, 2f), new Vector2(230f, 44f), new Color(0.82f, 0.12f, 0.12f),
                                           ComicShapeKind.RoundRect, 4f, new Vector2(3f, -3f), new Vector2(0f, 0.5f));
            lt.Corner = 6f;
            lastLabel = TextT("Text", lt.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(220f, 44f), 28f, TextAlignmentOptions.Center, Color.white);
            lastLabel.text = "LAST PLACED";
            lastEmblem = ComicKit.Rect("Emblem", lastCard, new Vector2(0f, 0.5f), new Vector2(18f, -4f), new Vector2(84f, 84f), new Vector2(0f, 0.5f))
                                 .gameObject.AddComponent<RawImage>();
            lastEmblem.raycastTarget = false;
            lastEmblem.texture = HeroEmblems.Get(HeroId.Team);
            lastName = TextT("Name", lastCard, new Vector2(0f, 0.5f), new Vector2(116f, 8f), new Vector2(540f, 60f), 50f, TextAlignmentOptions.Left, ComicTheme.Ink,
                                     pivot: new Vector2(0f, 0.5f));
            lastName.textWrappingMode = TextWrappingModes.NoWrap;
            lastName.enableAutoSizing = true; lastName.fontSizeMin = 30f; lastName.fontSizeMax = 46f;
            lastHero = TextT("Hero", lastCard, new Vector2(0f, 0.5f), new Vector2(116f, -36f), new Vector2(540f, 40f), 28f, TextAlignmentOptions.Left,
                                     ComicTheme.InkSoft, pivot: new Vector2(0f, 0.5f));
            lastName.text = "NOTHING YET";
            lastHero.text = "GRAB AN ITEM FROM THE HEAP!";

            comboBadge = ComicKit.Rect("Combo", parent, tl, new Vector2(1186f, -478f), new Vector2(166f, 132f));
            Sub(comboBadge);
            ComicShape burst = ComicKit.StretchShape("Burst", comboBadge, ComicTheme.Yellow, 0f, ComicShapeKind.Burst, 6f, new Vector2(5f, -5f));
            burst.SetBurst(12, 0.74f, 7, 0.12f);
            comboNum = ComicKit.Title("Num", comboBadge, new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(150f, 64f), 56f, Color.white);
            comboWord = TextT("Word", comboBadge, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(160f, 36f), 26f, TextAlignmentOptions.Center, ComicTheme.Ink);
            comboBadge.localScale = Vector3.zero;
        }

        TextMeshProUGUI Tile(RectTransform parent, Vector2 pos, string title, Color color, out TextMeshProUGUI sub)
        {
            ComicShape t = ComicKit.Shape(title, parent, new Vector2(0.5f, 0.5f), pos, new Vector2(300f, 128f), color, ComicShapeKind.RoundRect, 5f, new Vector2(4f, -4f));
            t.Corner = 12f;
            t.SetHalftone(ComicKit.Shade(color, 0.8f), 12f, 0.02f, 0.3f, new Vector2(1f, -1f));
            TextMeshProUGUI head = TextT("Title", t.transform, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(280f, 40f), 30f, TextAlignmentOptions.Center, Color.white);
            head.text = title;
            TextMeshProUGUI num = TitleT("Num", t.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(280f, 70f), 60f, Color.white);
            sub = TextT("Sub", t.transform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(280f, 30f), 24f, TextAlignmentOptions.Center, Color.white);
            sub.text = "";
            return num;
        }

        /// <summary>A plain line frame (four bars): a ComicShape with a clear fill would show its whole ink plate.</summary>
        static void Frame(RectTransform parent, float inset, float width, Color color)
        {
            Vector2[] amin = { new(0f, 0f), new(0f, 1f), new(0f, 0f), new(1f, 0f) };
            Vector2[] amax = { new(1f, 0f), new(1f, 1f), new(0f, 1f), new(1f, 1f) };
            Vector2[] piv = { new(0.5f, 0f), new(0.5f, 1f), new(0f, 0.5f), new(1f, 0.5f) };
            Vector2[] pos = { new(0f, inset), new(0f, -inset), new(inset, 0f), new(-inset, 0f) };
            for (int i = 0; i < 4; i++)
            {
                RectTransform r = ComicKit.Rect("Frame" + i, parent, Vector2.zero, Vector2.zero, Vector2.zero, piv[i]);
                r.anchorMin = amin[i];
                r.anchorMax = amax[i];
                r.sizeDelta = i < 2 ? new Vector2(-2f * inset, width) : new Vector2(width, -2f * inset);
                r.anchoredPosition = pos[i];
                var img = r.gameObject.AddComponent<Image>();
                img.color = color;
                img.raycastTarget = false;
            }
        }
        static Image NewImage(string name, RectTransform parent, Sprite sprite, Color color, float size)
        {
            var img = ComicKit.Rect(name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size)).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        // ---------------- game hooks ----------------

        void HookGame()
        {
            if (tracker)
            {
                tracker.ItemPlaced += OnItemPlaced;
                foreach (RoomZone r in tracker.Rooms)
                    for (int i = 0; i < 3; i++) if (r && r.RoomId == RoomIds[i]) rooms[i] = r;
            }
        }

        void UnhookGame()
        {
            if (tracker) tracker.ItemPlaced -= OnItemPlaced;
        }

        void OnItemPlaced(RoomZone room, TidySpot spot, TidyItem item)
        {
            if (item && item.Definition) pendingPlaced = item.Definition;
            sampleClock = 99f; // refresh the numbers at the next tick
        }

        // ---------------- per tick ----------------

        void TickDashboard(float dt)
        {
            sampleClock += dt;
            if (sampleClock >= SampleSeconds) { sampleClock = 0f; Sample(); }

            // eased big numbers
            float target = Mathf.Max(0, filled);
            shownTidied = Mathf.Abs(target - shownTidied) < 0.5f ? target : Mathf.Lerp(shownTidied, target, 1f - Mathf.Exp(-dt * 4f));
            int ti = Mathf.RoundToInt(shownTidied);
            if (ti != shownTidiedInt) { shownTidiedInt = ti; tidiedNum.SetText("{0}", ti); }
            float pctT = total > 0 ? filled * 100f / total : 0f;
            shownPct = Mathf.Lerp(shownPct, pctT, 1f - Mathf.Exp(-dt * 4f));
            int pi = Mathf.FloorToInt(shownPct * 10f + 0.001f); // tenths: early on "0.4%" says more than "0%"
            if (pi != shownPctInt) { shownPctInt = pi; if (pi < 100) tidiedPct.SetText("{0:1}%", pi * 0.1f); else tidiedPct.SetText("{0}%", pi / 10); }
            ringFill.fillAmount = total > 0 ? shownTidied / total : 0f;
            for (int i = 0; i < 5; i++)
            {
                float v = heroTotal[i] > 0 ? (float)heroFilled[i] / heroTotal[i] : 0f;
                float cur = heroBars[i].Value < 0f ? 0f : heroBars[i].Value;
                heroBars[i].Set(Mathf.MoveTowards(cur, v, dt * 0.5f));
            }
            for (int i = 0; i < 3; i++)
            {
                float v = roomTotal[i] > 0 ? (float)roomFilled[i] / roomTotal[i] : 0f;
                float cur = roomBars[i].Value < 0f ? 0f : roomBars[i].Value;
                roomBars[i].Set(Mathf.MoveTowards(cur, v, dt * 0.5f));
            }

            // attract mode (nothing placed yet / title screen)
            attract = filled <= 0;
            if (!attractApplied || attract != attractShown)
            {
                attractApplied = true;
                attractShown = attract;
                attractText.gameObject.SetActive(attract);
                ringSpin.gameObject.SetActive(attract);
                tidiedNum.gameObject.SetActive(!attract);
                tidiedTotal.gameObject.SetActive(!attract);
                tidiedPct.gameObject.SetActive(!attract);
                tidiedLabel.gameObject.SetActive(!attract);
            }
            if (attract)
            {
                attractT += dt;
                ringSpin.rectTransform.localEulerAngles = new Vector3(0f, 0f, -attractT * 140f);
                attractText.alpha = 0.65f + 0.35f * Mathf.Cos(attractT * 3f);
            }

            // panels take turns
            panelClock += dt;
            if (slideT < 0f && panelClock >= PanelSeconds) { panelClock = 0f; nextPanel = (panel + 1) % panels.Length; slideT = 0f; }
            if (slideT >= 0f)
            {
                slideT += dt / SlideSeconds;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(slideT));
                panels[panel].anchoredPosition = new Vector2(-40f * k, 0f);
                panels[nextPanel].anchoredPosition = new Vector2(40f * (1f - k), 0f);
                panelGroups[panel].alpha = Mathf.Clamp01(1f - k * 2f);
                panelGroups[nextPanel].alpha = Mathf.Clamp01(k * 2f - 1f);
                if (slideT >= 0.5f && panelTab.text != PanelTitles[nextPanel]) panelTab.text = PanelTitles[nextPanel];
                if (slideT >= 1f) { panels[panel].anchoredPosition = Vector2.zero; panel = nextPanel; slideT = -1f; }
            }

            // last placed: pops in place (squash and stretch)
            if (pendingPlaced)
            {
                TidyItemDefinition d = pendingPlaced;
                pendingPlaced = null;
                placedThisSession = true;
                lastName.text = d.displayName.ToUpperInvariant();
                lastHero.text = $"<color={ComicTheme.Hex(HeroInfo.Color(d.owner))}>{d.OwnerName.ToUpperInvariant()}</color>  ·  {d.category.ToUpperInvariant()}";
                lastEmblem.texture = HeroEmblems.Get(d.owner);
                lastSlideT = 0f;
            }
            if (lastSlideT >= 0f)
            {
                lastSlideT += dt / 0.45f;
                float k = Mathf.Clamp01(lastSlideT);
                float s = 1f + 0.12f * Mathf.Sin(k * Mathf.PI) * (1f - k * 0.5f);
                lastCard.localScale = new Vector3(s, k < 0.3f ? Mathf.Lerp(0.5f, 1.1f, k / 0.3f) : Mathf.Lerp(1.1f, 1f, (k - 0.3f) / 0.7f), 1f);
                if (lastSlideT >= 1f) { lastSlideT = -1f; lastCard.localScale = Vector3.one; }
            }

            // combo echo
            float want = combo >= 2 ? 1f : 0f;
            if (!Mathf.Approximately(comboShown, want))
            {
                comboShown = Mathf.MoveTowards(comboShown, want, dt * 5f);
                float s = comboShown < 1f ? comboShown * (1.15f - 0.15f * comboShown) : 1f;
                comboBadge.localScale = new Vector3(s, s, 1f);
            }
        }

        /// <summary>Reads the game state; only ints, only changed texts are rewritten.</summary>
        void Sample()
        {
            if (tracker)
            {
                int f = tracker.FilledSlots, t = tracker.TotalSlots;
                if (f != filled || t != total)
                {
                    filled = f; total = t;
                    tidiedTotal.SetText("/ {0}", t);
                    if (!placedThisSession) LastPlacedIdle(); // a resumed or finished floor: something sensible, not "NOTHING YET"
                }
                for (int i = 0; i < 3; i++)
                {
                    RoomZone r = rooms[i];
                    int rf = r ? r.FilledCount : 0, rtot = r ? r.Total : 0;
                    if (rf != roomFilled[i] || rtot != roomTotal[i])
                    {
                        roomFilled[i] = rf; roomTotal[i] = rtot;
                        roomCounts[i].SetText("{0}/{1}", (float)rf, (float)rtot);
                    }
                }
                for (int h = 0; h < 5; h++) { heroFilled[h] = 0; heroTotal[h] = 0; }
                foreach (RoomZone r in tracker.Rooms)
                {
                    if (!r) continue;
                    var fx = r.Fixtures;
                    for (int i = 0; i < fx.Count; i++)
                    {
                        DisplayFixture d = fx[i];
                        if (!d) continue;
                        int h = HeroIndex(d.Owner);
                        heroFilled[h] += d.FilledCount;
                        heroTotal[h] += d.SlotCount;
                    }
                }
                for (int h = 0; h < 5; h++)
                    if (heroFilled[h] != heroShown[h]) { heroShown[h] = heroFilled[h]; heroCounts[h].SetText("{0}/{1}", (float)heroFilled[h], (float)heroTotal[h]); }
            }
            int c = HeroProgress.Credits;
            if (c != credits) { credits = c; creditsText.SetText("{0}", c); }
            int sec = session && session.Started ? Mathf.FloorToInt(session.Elapsed) : 0;
            if (sec != clockSec) { clockSec = sec; SetClock(sec); }

            FrecklesDog dog = FrecklesDog.Instance;
            int del = dog ? dog.Delivered : 0;
            if (del != dogDelivered) { dogDelivered = del; dogNum.SetText("{0}", del); }
            string st = dog && (Time.frameCount & 3) == 0 ? dog.StateName : dogStateName; // enum name: a small string, so not every sample
            if (!ReferenceEquals(st, dogStateName) && st != dogStateName)
            {
                dogStateName = st;
                dogState.text = st == null ? "ON HIS WAY" : DogWord(st);
            }
            int col = CollectionStore.Count;
            if (col != collected) { collected = col; collectNum.SetText("{0}", col); }
            HeroCombo hc = UpgradeSystem.Instance ? UpgradeSystem.Instance.Combo : null;
            int best = hc ? hc.BestCombo : 0, rw = hc ? hc.Rows : 0, cb = hc ? hc.Combo : 0;
            if (best != bestCombo) { bestCombo = best; comboBest.SetText("x{0}", best); }
            if (rw != rows) { rows = rw; rowsNum.SetText("{0}", rw); }
            if (cb != combo)
            {
                combo = cb;
                if (cb >= 2)
                {
                    comboNum.SetText("x{0}", cb);
                    int tier = 0;
                    for (int i = 0; i < TierAt.Length; i++) if (cb >= TierAt[i]) tier = i;
                    comboWord.text = TierWords[tier];
                }
            }
        }

        readonly char[] clockBuf = new char[8];

        /// <summary>mm:ss (hh:mm:ss past an hour) without garbage (TMP's SetText formats can't zero-pad).</summary>
        void SetClock(int sec)
        {
            int h = sec / 3600, m = sec / 60 % 60, s = sec % 60, n = 0;
            if (h > 0) { if (h >= 10) clockBuf[n++] = (char)('0' + h / 10 % 10); clockBuf[n++] = (char)('0' + h % 10); clockBuf[n++] = ':'; }
            clockBuf[n++] = (char)('0' + m / 10); clockBuf[n++] = (char)('0' + m % 10); clockBuf[n++] = ':';
            clockBuf[n++] = (char)('0' + s / 10); clockBuf[n++] = (char)('0' + s % 10);
            clockText.SetCharArray(clockBuf, 0, n);
        }

        bool placedThisSession;

        /// <summary>LAST PLACED before anything was placed in this session.</summary>
        void LastPlacedIdle()
        {
            lastEmblem.texture = HeroEmblems.Get(HeroId.Team);
            if (total > 0 && filled >= total) { lastName.text = "FLOOR TIDIED!"; lastHero.text = "EVERY ITEM IS HOME"; }
            else if (filled > 0) { lastName.text = "WELCOME BACK!"; lastHero.SetText("{0} ITEMS ALREADY HOME", filled); }
            else { lastName.text = "NOTHING YET"; lastHero.text = "GRAB AN ITEM FROM THE HEAP!"; }
        }

        static int HeroIndex(HeroId h)
        {
            for (int i = 0; i < 5; i++) if (HeroEmblems.Order[i] == h) return i;
            return 4;
        }

        /// <summary>Freckles' state machine name as a short TV word (cached strings, no garbage).</summary>
        static string DogWord(string state) => state switch
        {
            "ToItem" or "Grabbing" or "ToRack" or "Placing" => "ON THE JOB",
            "Resting" or "Nap" => "NAPPING",
            "Break" => "ON A BREAK",
            "ToPlayer" or "Sitting" => "AT YOUR SIDE",
            "Petted" => "GETTING PETS",
            "ChaseBall" or "BringBall" or "DropBall" => "PLAYING FETCH",
            "Cheer" or "Zoomies" => "CELEBRATING",
            "GiftFetch" or "GiftBring" or "GiftWait" => "BRINGING A GIFT",
            _ => "ON PATROL",
        };
    }
}
