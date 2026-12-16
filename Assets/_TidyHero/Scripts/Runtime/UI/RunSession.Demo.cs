using TidyHero.Platform;
using TidyHero.Upgrades;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// Demo end screen (only when <see cref="UpgradeCatalog.IsDemo"/>): "THANK YOU FOR PLAYING THE DEMO" with a big
    /// WISHLIST NOW button (focused), what the full game adds (the closed rooms, the locked powers by their catalog names),
    /// REVIEW (+ FEEDBACK if configured), SHIFT REPORT (the normal finish panel), KEEP PLAYING and TITLE. It is a second panel on the finish screen's
    /// backdrop (canvas 40), shown by <see cref="ShowEndOfRun"/> after the floor-clean celebration. A finished floor
    /// restored from a save never shows it by itself (no AllCompleted); the pause menu's WISHLIST button stays.
    /// </summary>
    public partial class RunSession
    {
        RectTransform demoPanel;
        ComicButton wishlistNow, demoReview;
        /// <summary>"IN THE FULL GAME" on the white card: a deep red (~8:1; the theme red was ~4.5:1).</summary>
        static readonly Color DeepRed = new(0.6f, 0.06f, 0.08f);

        /// <summary>The demo's thank-you panel is on screen.</summary>
        public bool DemoEndShowing => demoPanel && demoPanel.gameObject.activeInHierarchy && FinishScreenOpen;
        /// <summary>Test hook: times the thank-you panel was shown this session.</summary>
        public int DemoEndShows { get; private set; }

        /// <summary>THE end-of-run trigger (whole floor tidied, after the celebration): the demo's thank-you screen, else the shift report.</summary>
        public void ShowEndOfRun()
        {
            if (UpgradeCatalog.IsDemo && demoPanel) ShowDemoEnd();
            else ShowFinishScreen();
        }

        /// <summary>The demo's thank-you / wishlist panel (also a test hook: works at any time).</summary>
        public void ShowDemoEnd()
        {
            if (!demoPanel) return;
            panel.gameObject.SetActive(false);
            demoPanel.gameObject.SetActive(true);
            screen.gameObject.SetActive(true);
            FinishScreenOpen = true;
            if (player) player.ExternalUiOpen = true;
            DemoEndShows++;
            StartCoroutine(UiAnim.PopIn(demoPanel, null, 0.3f, 0.6f));
            ComicKit.Focus(wishlistNow);
        }

        void ShowReportFromDemo()
        {
            demoPanel.gameObject.SetActive(false);
            ShowFinishScreen();
        }

        void ToTitleFromDemo()
        {
            if (GameMenus.Instance) GameMenus.Instance.QuitToTitle();
        }

        /// <summary>"Lightning Delivery, Bubble Lift, ..." = this build's locked shop cards, by their catalog names.</summary>
        static string LockedPowerNames()
        {
            var sb = new System.Text.StringBuilder();
            System.Globalization.TextInfo ti = System.Globalization.CultureInfo.InvariantCulture.TextInfo;
            UpgradeDef[] cards = UpgradeCatalog.ShopCards;
            for (int i = 0; i < cards.Length; i++)
            {
                if (!UpgradeCatalog.IsTeaserCard(cards[i])) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append("<b>").Append(ti.ToTitleCase(cards[i].Name.ToLowerInvariant())).Append("</b>");
            }
            return sb.ToString();
        }

        void BuildDemoEnd()
        {
            ComicShape p = ComicKit.Panel("Demo End", screen, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1100f, 740f));
            demoPanel = p.rectTransform;

            RectTransform head = ComicKit.Rect("Headline", demoPanel, new Vector2(0.5f, 1f), new Vector2(0f, 14f), new Vector2(640f, 210f));
            head.localRotation = Quaternion.Euler(0f, 0f, -2.5f);
            ComicShape burst = ComicKit.StretchShape("Burst", head, ComicTheme.Yellow, 0f, ComicShapeKind.Burst, ComicTheme.Line, new Vector2(9f, -9f));
            burst.SetBurst(24, 0.78f, 17, 0.12f);
            burst.SetHalftone(ComicTheme.YellowDot, 13f, 0.03f, 0.42f, new Vector2(1f, -1f));
            // Dark ink lettering on the yellow burst (~14:1), no white-on-yellow TitleMaterial (owner: light lettering on light didn't read).
            TextMeshProUGUI thanks = ComicKit.Text("Title", head, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(560f, 120f), 100f,
                                                   TextAlignmentOptions.Center, ComicTheme.Ink);
            thanks.textWrappingMode = TextWrappingModes.NoWrap;
            thanks.characterSpacing = 4f;
            thanks.text = "THANK YOU!";
            ComicKit.Tab(demoPanel, "DEMO COMPLETE", ComicTheme.Red, fontSize: 28f);

            ComicKit.Text("Sub", demoPanel, new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(960f, 56f), 46f, TextAlignmentOptions.Center).text =
                "FOR PLAYING THE DEMO";

            // What the full game adds: only what exists already (closed rooms, locked powers).
            ComicShape card = ComicKit.Shape("Full Game", demoPanel, new Vector2(0.5f, 1f), new Vector2(0f, -178f), new Vector2(940f, 250f), ComicTheme.White,
                                             ComicShapeKind.RoundRect, ComicTheme.LineSmall, ComicTheme.DropSmall, new Vector2(0.5f, 1f));
            card.Corner = 8f;
            ComicKit.Text("Head", card.transform, new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(880f, 46f), 36f, TextAlignmentOptions.Center,
                          DeepRed).text = "IN THE FULL GAME";
            ComicKit.ReadableText("Rooms", card.transform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(860f, 70f), 25f,
                                  TextAlignmentOptions.Left).text =
                "•  <b>More of the tower:</b> the Command Center and the Lounge, closed in the demo.";
            ComicKit.ReadableText("Powers", card.transform, new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(860f, 70f), 25f,
                                  TextAlignmentOptions.Left).text =
                "•  <b>The locked hero powers:</b> " + LockedPowerNames() + ".";

            wishlistNow = ComicKit.Button("Wishlist", demoPanel, new Vector2(0.5f, 0f), new Vector2(0f, 196f), new Vector2(560f, 104f), "WISHLIST NOW",
                                          () => StoreLinks.OpenStorePage(), ComicTheme.Yellow, 60f);
            // REVIEW (Steam's review page of the demo), FEEDBACK only if a link is configured, SHIFT REPORT, KEEP PLAYING, TITLE:
            // one evenly spaced row within ~1000 px.
            bool feedback = StoreLinks.FeedbackAvailable;
            int count = feedback ? 5 : 4;
            float w = feedback ? 192f : 230f, gap = feedback ? 12f : 20f, font = feedback ? 30f : 34f;
            float x = -(count * w + (count - 1) * gap) * 0.5f + w * 0.5f;
            var row = new System.Collections.Generic.List<Selectable>(count);
            ComicButton Add(string name, string label, System.Action click)
            {
                ComicButton b = ComicKit.Button(name, demoPanel, new Vector2(0.5f, 0f), new Vector2(x, 70f), new Vector2(w, 72f), label, click,
                                                ComicTheme.White, font);
                x += w + gap;
                row.Add(b);
                return b;
            }
            demoReview = Add("Review", "REVIEW", () => StoreLinks.OpenReview());
            if (feedback) Add("Feedback", "FEEDBACK", () => StoreLinks.OpenFeedback());
            Add("Report", "SHIFT REPORT", ShowReportFromDemo);
            Add("Keep", "KEEP PLAYING", KeepWalking);
            Add("Title", "TITLE", ToTitleFromDemo);
            ComicKit.LinkHorizontal(row.ToArray());
            foreach (Selectable s in row)
            {
                Navigation n = s.navigation;
                n.selectOnUp = wishlistNow;
                s.navigation = n;
            }
            wishlistNow.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = demoReview };
            demoPanel.gameObject.SetActive(false);
        }
    }
}
