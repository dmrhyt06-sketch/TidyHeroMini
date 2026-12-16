using System.Collections;
using TidyHero.Player;
using TidyHero.Tidy;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// One run = one shift: the clock starts when the elevator hands over control and stops when
    /// the whole floor is tidy. Then the "FLOOR CLEAN!" screen shows the run and the collection.
    /// </summary>
    public partial class RunSession : MonoBehaviour
    {
        [SerializeField] TidyProgressTracker tracker;
        [SerializeField] FirstPersonController player;
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] CollectionAlbum album;
        [SerializeField] ItemCatalog catalog;

        public static bool FinishScreenOpen { get; private set; }
        public float Elapsed => started ? (finished ? finishTime : Time.time) - startTime : 0f;

        bool started, finished;
        float startTime, finishTime, resumeOffset;

        public bool Started => started;
        public bool Finished => finished;

        /// <summary>Loading a save: the clock continues from <paramref name="elapsed"/> seconds when control is handed over.</summary>
        public void ResumeFrom(float elapsed)
        {
            resumeOffset = Mathf.Max(0f, elapsed);
            if (started && !finished) startTime = Time.time - resumeOffset;
        }

        /// <summary>Loading a finished floor: the clock shows the final time and never runs; nothing is celebrated or counted.</summary>
        public void ResumeFinished(float elapsed)
        {
            resumeOffset = Mathf.Max(0f, elapsed);
            started = finished = true;
            finishTime = Time.time;
            startTime = finishTime - resumeOffset;
        }

        /// <summary>A finished floor could not be fully restored (the game changed): back to an open shift.</summary>
        public void ReopenShift(float elapsed)
        {
            started = finished = false;
            resumeOffset = Mathf.Max(0f, elapsed);
        }
        RectTransform screen, panel;
        TMPro.TextMeshProUGUI[] statValues;
        RectTransform bestBadge;
        ComicButton firstButton;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => FinishScreenOpen = false;

        void Awake()
        {
            UiKit.EnsureEventSystem();
            Build();
            screen.gameObject.SetActive(false);
            // Demo: the 20-minute feedback card (RunSession.Demo.cs / FeedbackPrompt.cs).
            if (TidyHero.Upgrades.UpgradeCatalog.IsDemo) gameObject.AddComponent<FeedbackPrompt>().Init(this, tracker, player);
        }

        void OnEnable() { if (tracker) tracker.AllCompleted += OnAllCompleted; }
        void OnDisable() { if (tracker) tracker.AllCompleted -= OnAllCompleted; FinishScreenOpen = false; }

        bool finishCalmLastFrame;

        void Update()
        {
            if (!started && !finished && interactor && interactor.InteractionEnabled && player && player.MovementEnabled)
            {
                started = true;
                startTime = Time.time - resumeOffset;
            }
            // Esc / pad B closes the finish screen (= KEEP EXPLORING / KEEP PLAYING). Only when it was already up and calm last
            // frame: the same press may just have closed the album or the NEW SHIFT confirm over it.
            bool calm = FinishScreenOpen && screen.gameObject.activeSelf
                        && !(GameMenus.Instance && (GameMenus.Instance.NewShiftConfirmOpen || GameMenus.Instance.Current != GameMenus.Menu.None));
            if (calm && finishCalmLastFrame && player && player.Controls != null && player.Controls.MenuBack.WasPressedThisFrame()) KeepWalking();
            finishCalmLastFrame = calm;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f10Key.wasPressedThisFrame) DebugTidyEverything();
#endif
        }

        void OnAllCompleted()
        {
            if (finished) return;
            if (!started) { started = true; startTime = Time.time; }
            finished = true;
            finishTime = Time.time;
            CollectionStore.CompleteRun(Elapsed);
            StartCoroutine(ShowLater(3.2f));
        }

        IEnumerator ShowLater(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (interactor) interactor.DropAll();
            ShowEndOfRun(); // demo: thank-you / wishlist panel; full game: the shift report
        }

        /// <summary>Fills in and pops up the shift report (also usable from tests).</summary>
        public void ShowFinishScreen()
        {
            int total = catalog ? catalog.Count : 0;
            float best = CollectionStore.BestRunSeconds;
            statValues[0].text = Clock(Elapsed);
            statValues[1].text = best > 0f ? Clock(best) : "—";
            statValues[2].text = tracker ? tracker.FilledSlots.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : "0";
            statValues[3].text = $"<color={ComicTheme.RedHex}>+{CollectionStore.NewThisRun}</color>";
            statValues[4].text = $"{CollectionStore.CountIn(catalog)} <size=28>/ {total}</size>";
            statValues[5].text = CollectionStore.RunsCompleted.ToString();
            bestBadge.gameObject.SetActive(finished && best > 0f && Elapsed <= best + 0.5f);
            if (demoPanel) demoPanel.gameObject.SetActive(false);
            panel.gameObject.SetActive(true);
            screen.gameObject.SetActive(true);
            FinishScreenOpen = true;
            if (player) player.ExternalUiOpen = true;
            StartCoroutine(UiAnim.PopIn(panel, null, 0.3f, 0.6f));
            ComicKit.Focus(firstButton);
        }

        static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return $"{s / 60:00}:{s % 60:00}";
        }

        void NewShift()
        {
            // The tidy floor is kept in the save: starting over is an explicit, confirmed choice.
            if (GameMenus.Instance) { GameMenus.Instance.AskNewShift(firstButton); return; }
            FinishScreenOpen = false;
            Time.timeScale = 1f;
            GameMenus.SkipTitleOnce = true; // straight back into the elevator, no title screen
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void KeepWalking()
        {
            screen.gameObject.SetActive(false);
            FinishScreenOpen = false;
            if (player) player.ExternalUiOpen = false;
        }

        void OpenAlbum()
        {
            if (!album) return;
            // The album draws on its own canvas: hide this screen meanwhile and bring it back when the album closes.
            screen.gameObject.SetActive(false);
            album.Closed -= OnAlbumClosed;
            album.Closed += OnAlbumClosed;
            album.Open();
        }

        void OnAlbumClosed()
        {
            album.Closed -= OnAlbumClosed;
            if (!FinishScreenOpen) return;
            screen.gameObject.SetActive(true);
            ComicKit.Focus(firstButton);
        }

        /// <summary>Developer shortcut (F10): puts every loose item into its slot / fixture, to test the end of a run.</summary>
        public void DebugTidyEverything()
        {
            if (interactor) interactor.DropAll(); // carried items too, or they'd stay "held" and be skipped
            if (TidyHero.Upgrades.Dog.FrecklesDog.Instance) TidyHero.Upgrades.Dog.FrecklesDog.Instance.ReleaseAll();
            TidyItem[] items = FindObjectsByType<TidyItem>();
            foreach (PlacementSlot slot in PlacementSlot.All.ToArrayCopy())
            {
                if (slot.IsFilled) continue;
                foreach (TidyItem item in items)
                    if (!item.IsPlaced && !item.IsHeld && item.Definition == slot.AcceptedItem) { slot.Place(item, ignoreDrawer: true); break; }
            }
            // Fixtures: loose items grouped by (family, owner), then poured into every free slot.
            var loose = new System.Collections.Generic.Dictionary<(string, HeroId), System.Collections.Generic.List<TidyItem>>();
            foreach (TidyItem item in items)
            {
                if (item.IsPlaced || item.IsHeld || !item.Definition || string.IsNullOrEmpty(item.Definition.family)) continue;
                var key = (item.Definition.family, item.Definition.owner);
                if (!loose.TryGetValue(key, out var list)) loose[key] = list = new System.Collections.Generic.List<TidyItem>();
                list.Add(item);
            }
            int placed = 0;
            foreach (DisplayFixture fixture in DisplayFixture.All.ToArrayCopy())
            {
                if (!loose.TryGetValue((fixture.Family, fixture.Owner), out var list)) continue;
                // Each item into a free slot of its own variant group (same size in the same row).
                for (int k = list.Count - 1; k >= 0; k--)
                {
                    TidyItem item = list[k];
                    if (!fixture.PlaceAt(item, fixture.FirstFreeSlotFor(item.Definition))) continue;
                    list.RemoveAt(k);
                    placed++;
                }
            }
            Debug.Log($"[TidyHero] F10: {placed} items put on fixtures");
        }

        void Build()
        {
            RectTransform canvas = UiKit.Canvas("Run Canvas", transform, 40);
            screen = ComicKit.Backdrop("Finish", canvas);

            ComicShape p = ComicKit.Panel("Panel", screen, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1040f, 700f));
            panel = p.rectTransform;
                        // Headline burst straddling the top edge.
            RectTransform head = ComicKit.Rect("Headline", panel, new Vector2(0.5f, 1f), new Vector2(0f, 10f), new Vector2(640f, 220f));
            head.localRotation = Quaternion.Euler(0f, 0f, -2.5f);
            ComicShape burst = ComicKit.StretchShape("Burst", head, ComicTheme.Yellow, 0f, ComicShapeKind.Burst, ComicTheme.Line, new Vector2(9f, -9f));
            burst.SetBurst(24, 0.78f, 42, 0.12f);
            burst.SetHalftone(ComicTheme.YellowDot, 13f, 0.03f, 0.42f, new Vector2(1f, -1f));
            ComicKit.Title("Title", head, new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(560f, 120f), 96f, ComicTheme.White).text = "FLOOR CLEAN!";
            ComicKit.Tab(panel, "SHIFT REPORT", ComicTheme.Red, fontSize: 28f); // after the burst, so it sits on top

            ComicKit.Text("Sub", panel, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(900f, 44f), 32f, TextAlignmentOptions.Center).text =
                "The heroes will be thrilled when they get home.";

            // Stats card.
            ComicShape card = ComicKit.Shape("Stats", panel, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(780f, 330f), ComicTheme.White,
                                             ComicShapeKind.RoundRect, ComicTheme.LineSmall, ComicTheme.DropSmall, new Vector2(0.5f, 1f));
            card.Corner = 8f;
            string[] labels = { "SHIFT TIME", "BEST TIME", "ITEMS TIDIED", "NEW IN COLLECTION", "COLLECTION", "SHIFTS COMPLETED" };
            statValues = new TMPro.TextMeshProUGUI[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                float y = -32f - i * 53f;
                if (i > 0)
                {
                    ComicShape rule = ComicKit.Shape("Rule", card.transform, new Vector2(0.5f, 1f), new Vector2(0f, y + 26.5f), new Vector2(720f, 2f),
                                                     ComicTheme.Grey, ComicShapeKind.RoundRect, 0f, Vector2.zero);
                    rule.Corner = 0f;
                }
                ComicKit.Text("Label", card.transform, new Vector2(0f, 1f), new Vector2(34f, y), new Vector2(420f, 50f), 32f,
                              TextAlignmentOptions.Left, ComicTheme.GreyDark, pivot: new Vector2(0f, 0.5f)).text = labels[i];
                statValues[i] = ComicKit.Text("Value", card.transform, new Vector2(1f, 1f), new Vector2(-34f, y), new Vector2(300f, 50f), 38f,
                                              TextAlignmentOptions.Right, pivot: new Vector2(1f, 0.5f));
            }

            // "NEW BEST!" crown sticker next to the shift time.
            bestBadge = ComicKit.Rect("Best", card.transform, new Vector2(1f, 1f), new Vector2(-250f, -32f), new Vector2(200f, 60f));
            bestBadge.localRotation = Quaternion.Euler(0f, 0f, 6f);
            ComicShape crown = ComicKit.Shape("Crown", bestBadge, new Vector2(0f, 0.5f), new Vector2(26f, 4f), new Vector2(54f, 44f), ComicTheme.Yellow,
                                              ComicShapeKind.Polygon, ComicTheme.LineSmall, ComicTheme.DropSmall);
            crown.SetPolygon(ComicKit.Crown, ComicKit.CrownCenter);
            ComicShape tag = ComicKit.Shape("Tag", bestBadge, new Vector2(0f, 0.5f), new Vector2(118f, 0f), new Vector2(140f, 42f), ComicTheme.Red,
                                            ComicShapeKind.RoundRect, ComicTheme.LineSmall, ComicTheme.DropSmall);
            tag.Corner = 5f;
            TMPro.TextMeshProUGUI tagText = ComicKit.Text("Text", tag.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(130f, 40f), 28f,
                                                          TextAlignmentOptions.Center, ComicTheme.White);
            tagText.fontSharedMaterial = ComicTheme.StickerMaterial;
            tagText.text = "NEW BEST!";

            // Buttons.
            ComicButton shift = ComicKit.Button("NewShift", panel, new Vector2(0.5f, 0f), new Vector2(-320f, 76f), new Vector2(290f, 80f), "NEW SHIFT", NewShift,
                                                ComicTheme.Yellow, 40f);
            ComicButton albumB = ComicKit.Button("Album", panel, new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(290f, 80f), "COLLECTION", OpenAlbum,
                                                 ComicTheme.White, 40f);
            ComicButton walk = ComicKit.Button("Walk", panel, new Vector2(0.5f, 0f), new Vector2(320f, 76f), new Vector2(290f, 80f), "KEEP EXPLORING", KeepWalking,
                                               ComicTheme.White, 40f);
            ComicKit.LinkHorizontal(new Selectable[] { shift, albumB, walk });
            firstButton = shift;
            if (TidyHero.Upgrades.UpgradeCatalog.IsDemo) BuildDemoEnd();
        }
    }

    static class ListCopyExtensions
    {
        public static T[] ToArrayCopy<T>(this System.Collections.Generic.IReadOnlyList<T> list)
        {
            var a = new T[list.Count];
            for (int i = 0; i < a.Length; i++) a[i] = list[i];
            return a;
        }
    }
}
