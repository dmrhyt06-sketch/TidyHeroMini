using System.Collections.Generic;
using TidyHero.Tidy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// FLOOR STATUS (hold M, <see cref="Player.PlayerControls.FloorStatus"/>): one column per room with racks, one row per
    /// family, one cell per hero = items still missing on that hero's rack (hero colour + number), a tick on a full rack;
    /// the gallery's suit capsules as one more row. An overlay: the player keeps walking, nothing is paused. Built on its
    /// first opening, refreshed on opening and after placements while open (texts through TMP SetText: no garbage).
    /// </summary>
    public partial class PlayerHelp
    {
        const float StatusColW = 520f, StatusColGap = 24f, StatusRowH = 40f, StatusLabelW = 186f, StatusCellW = 52f, StatusCellH = 32f, StatusCellStep = 60f;

        sealed class StatusRow
        {
            public readonly List<DisplayFixture>[] Fixtures = new List<DisplayFixture>[5]; // by HeroEmblems.Order index
            public readonly List<PlacementSlot>[] Slots = new List<PlacementSlot>[5];
            public readonly ComicShape[] Cells = new ComicShape[5];
            public readonly ComicShape[] Ticks = new ComicShape[5];
            public readonly TextMeshProUGUI[] Counts = new TextMeshProUGUI[5];
            public readonly int[] Shown = { -2, -2, -2, -2, -2 };
            public string Family;
            public readonly List<string> Names = new();
        }

        sealed class StatusColumn
        {
            public RoomZone Room;
            public readonly List<StatusRow> Rows = new();
            public TextMeshProUGUI Count;
            public ComicShape Done;
        }

        RectTransform statusCanvas, statusPanel;
        readonly List<StatusColumn> statusColumns = new();
        TextMeshProUGUI statusSummary, statusFinder;
        bool statusBuilt, statusOpen, statusDirty, statusForced;
        int statusFinderKey = -1;

        static readonly Vector2[] TickShape =
        {
            new(-0.95f, 0.08f), new(-0.62f, 0.4f), new(-0.28f, 0.02f), new(0.62f, 0.9f), new(0.95f, 0.58f), new(-0.28f, -0.72f),
        };

        void UpdateStatus(bool gameplay)
        {
            bool want = statusForced || gameplay && Controls != null && Controls.FloorStatus.IsPressed();
            if (want != statusOpen)
            {
                statusOpen = want;
                if (want)
                {
                    if (!statusBuilt) BuildStatus();
                    statusCanvas.gameObject.SetActive(true);
                    RefreshStatus();
                    StartCoroutine(UiAnim.PopIn(statusPanel, null, 0.16f, 0.9f));
                    StatusOpens++;
                }
                else if (statusBuilt) statusCanvas.gameObject.SetActive(false);
            }
            if (!statusOpen) return;
            if (statusDirty) RefreshStatus();
            UpdateStatusFinderLine();
        }

        void OnStatusChanged(RoomZone room, TidySpot spot, TidyItem item) => statusDirty = true;

        void BuildStatus()
        {
            statusBuilt = true;
            tracker.ItemPlaced += OnStatusChanged;

            // Data: the rooms that have something to tidy, rows by family in rack order.
            foreach (RoomZone room in tracker.Rooms)
            {
                if (!room || room.Total == 0) continue;
                var col = new StatusColumn { Room = room };
                var byFamily = new Dictionary<string, StatusRow>();
                foreach (DisplayFixture f in room.Fixtures)
                {
                    if (!f) continue;
                    string fam = f.Family ?? "";
                    if (!byFamily.TryGetValue(fam, out StatusRow row))
                    {
                        byFamily[fam] = row = new StatusRow { Family = fam };
                        col.Rows.Add(row);
                    }
                    int h = HeroIndex(f.Owner);
                    (row.Fixtures[h] ??= new List<DisplayFixture>()).Add(f);
                    if (!string.IsNullOrEmpty(f.DisplayName) && !row.Names.Contains(f.DisplayName)) row.Names.Add(f.DisplayName);
                }
                StatusRow suits = null;
                foreach (PlacementSlot s in room.Slots)
                {
                    if (!s || !s.AcceptedItem) continue;
                    if (suits == null) { suits = new StatusRow { Family = "suits" }; suits.Names.Add("Hero Suits"); col.Rows.Add(suits); }
                    int h = HeroIndex(s.AcceptedItem.owner);
                    (suits.Slots[h] ??= new List<PlacementSlot>()).Add(s);
                }
                if (col.Rows.Count > 0) statusColumns.Add(col);
            }

            // UI
            statusCanvas = UiKit.Canvas("Floor Status Canvas", transform, 13);
            statusCanvas.GetComponent<GraphicRaycaster>().enabled = false;
            int maxRows = 1;
            foreach (StatusColumn c in statusColumns) maxRows = Mathf.Max(maxRows, c.Rows.Count);
            float colH = 104f + maxRows * StatusRowH + 14f;
            int n = Mathf.Max(1, statusColumns.Count);
            float width = n * StatusColW + (n - 1) * StatusColGap + 60f;
            float height = 96f + colH + 96f;
            ComicShape panel = ComicKit.Panel("Floor Status", statusCanvas, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(width, height));
            statusPanel = panel.rectTransform;
            ComicKit.Tab(statusPanel, "FLOOR STATUS", ComicTheme.Blue, fontSize: 30f);
            statusSummary = ComicKit.Text("Summary", statusPanel, new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(width - 80f, 50f), 38f, TextAlignmentOptions.Center);
            statusSummary.textWrappingMode = TextWrappingModes.NoWrap;

            float x0 = -(n * StatusColW + (n - 1) * StatusColGap) * 0.5f;
            for (int ci = 0; ci < statusColumns.Count; ci++)
            {
                StatusColumn col = statusColumns[ci];
                ComicShape box = ComicKit.Shape(col.Room.RoomId, statusPanel, new Vector2(0.5f, 1f), new Vector2(x0 + ci * (StatusColW + StatusColGap), -96f),
                                                new Vector2(StatusColW, colH), ComicTheme.White, ComicShapeKind.RoundRect, ComicTheme.LineSmall, ComicTheme.DropSmall,
                                                new Vector2(0f, 1f));
                box.Corner = 8f;
                RectTransform b = box.rectTransform;
                TextMeshProUGUI title = ComicKit.Text("Room", b, new Vector2(0f, 1f), new Vector2(16f, -10f), new Vector2(StatusColW - 200f, 40f), 32f,
                                                      TextAlignmentOptions.Left, pivot: new Vector2(0f, 1f));
                title.textWrappingMode = TextWrappingModes.NoWrap;
                title.enableAutoSizing = true;
                title.fontSizeMin = 22f;
                title.fontSizeMax = 32f;
                title.text = col.Room.DisplayName.ToUpperInvariant();
                col.Count = ComicKit.Text("Count", b, new Vector2(1f, 1f), new Vector2(-54f, -12f), new Vector2(170f, 36f), 27f,
                                          TextAlignmentOptions.Right, ComicTheme.GreyDark, pivot: new Vector2(1f, 1f));
                col.Done = ComicKit.Shape("Done", b, new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(34f, 32f), ComicTheme.Green,
                                          ComicShapeKind.Polygon, 3f, ComicTheme.DropSmall, new Vector2(1f, 1f));
                col.Done.SetPolygon(TickShape, new Vector2(-0.28f, -0.3f));

                // Hero emblems over the cell columns (Ember, Tide, Grove, Spark, Team: rack order).
                for (int h = 0; h < 5; h++)
                {
                    var img = new GameObject("Emblem", typeof(RectTransform)).AddComponent<RawImage>();
                    img.raycastTarget = false;
                    img.rectTransform.SetParent(b, false);
                    img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
                    img.rectTransform.sizeDelta = new Vector2(38f, 38f);
                    img.rectTransform.anchoredPosition = new Vector2(CellX(h), -74f);
                    img.texture = HeroEmblems.Get(HeroEmblems.Order[h]);
                }

                for (int ri = 0; ri < col.Rows.Count; ri++)
                {
                    StatusRow row = col.Rows[ri];
                    float y = -112f - ri * StatusRowH - StatusRowH * 0.5f;
                    TextMeshProUGUI label = ComicKit.Text("Family", b, new Vector2(0f, 1f), new Vector2(16f, y), new Vector2(StatusLabelW, StatusRowH), 23f,
                                                          TextAlignmentOptions.Left, pivot: new Vector2(0f, 0.5f));
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    label.enableAutoSizing = true;
                    label.fontSizeMin = 15f;
                    label.fontSizeMax = 23f;
                    label.text = string.Join(" / ", row.Names).ToUpperInvariant();
                    for (int h = 0; h < 5; h++)
                    {
                        ComicShape cell = ComicKit.Shape("Cell", b, new Vector2(0f, 1f), new Vector2(CellX(h), y), new Vector2(StatusCellW, StatusCellH),
                                                         HeroInfo.Color(HeroEmblems.Order[h]), ComicShapeKind.RoundRect, 2.5f, Hud.DropThin);
                        cell.Corner = 6f;
                        row.Cells[h] = cell;
                        // White numbers only where they reach 4.5:1 on the hero colour (Team), ink everywhere else (Spark's yellow!).
                        bool whiteNumber = Contrast(ComicTheme.White, HeroInfo.Color(HeroEmblems.Order[h])) >= 4.5f;
                        TextMeshProUGUI count = ComicKit.Text("N", cell.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(StatusCellW, StatusCellH), 25f,
                                                              TextAlignmentOptions.Center, whiteNumber ? ComicTheme.White : ComicTheme.Ink);
                        if (whiteNumber) count.fontSharedMaterial = ComicTheme.StickerMaterial;
                        count.textWrappingMode = TextWrappingModes.NoWrap;
                        row.Counts[h] = count;
                        ComicShape tick = ComicKit.Shape("Tick", cell.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 24f), ComicTheme.White,
                                                         ComicShapeKind.Polygon, 2.5f, Vector2.zero);
                        tick.SetPolygon(TickShape, new Vector2(-0.28f, -0.3f));
                        row.Ticks[h] = tick;
                    }
                }
            }

            ComicKit.ReadableText("Legend", statusPanel, new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(width - 80f, 32f), 22f,
                                  TextAlignmentOptions.Center, ComicTheme.InkSoft).text =
                "Numbers = items still missing on that hero's rack. A tick = the rack is complete.";
            statusFinder = ComicKit.Text("Finder", statusPanel, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(width - 80f, 34f), 26f, TextAlignmentOptions.Center);
            statusFinder.textWrappingMode = TextWrappingModes.NoWrap;
            statusCanvas.gameObject.SetActive(false);
        }

        static float CellX(int h) => 16f + StatusLabelW + 12f + StatusCellW * 0.5f + h * StatusCellStep;

        static int HeroIndex(HeroId hero)
        {
            for (int i = 0; i < HeroEmblems.Order.Length; i++) if (HeroEmblems.Order[i] == hero) return i;
            return 4;
        }

        void RefreshStatus()
        {
            statusDirty = false;
            int total = tracker.TotalSlots, filled = tracker.FilledSlots;
            statusSummary.SetText("TIDIED {0} / {1}   ·   {2} TO GO", (float)filled, (float)total, (float)Mathf.Max(0, total - filled));
            foreach (StatusColumn col in statusColumns)
            {
                col.Count.SetText("{0} / {1}", (float)col.Room.FilledCount, (float)col.Room.Total);
                bool roomDone = col.Room.IsComplete;
                if (col.Done.gameObject.activeSelf != roomDone) col.Done.gameObject.SetActive(roomDone);
                foreach (StatusRow row in col.Rows)
                    for (int h = 0; h < 5; h++)
                    {
                        int slots = 0, missing = 0;
                        if (row.Fixtures[h] != null)
                            foreach (DisplayFixture f in row.Fixtures[h]) { slots += f.SlotCount; missing += f.SlotCount - f.FilledCount; }
                        if (row.Slots[h] != null)
                            foreach (PlacementSlot s in row.Slots[h]) { slots++; if (!s.IsFilled) missing++; }
                        int show = slots == 0 ? -1 : missing; // -1 = no rack for this hero, 0 = complete
                        if (show == row.Shown[h]) continue;
                        row.Shown[h] = show;
                        ComicShape cell = row.Cells[h];
                        cell.gameObject.SetActive(show >= 0);
                        if (show < 0) continue;
                        bool done = show == 0;
                        cell.Fill = done ? new Color(0.78f, 0.93f, 0.78f) : HeroInfo.Color(HeroEmblems.Order[h]);
                        row.Ticks[h].gameObject.SetActive(done);
                        row.Counts[h].gameObject.SetActive(!done);
                        if (!done) row.Counts[h].SetText("{0}", (float)missing);
                    }
            }
            statusFinderKey = -1;
        }

        void UpdateStatusFinderLine()
        {
            int key = FinderState() * 100000 + (TidyHero.Player.GameInput.Version % 100000); // device / binding change rebuilds the key glyph
            if (key == statusFinderKey) return;
            statusFinderKey = key;
            statusFinder.text = FinderState() switch
            {
                0 => $"{ComicKit.Key("H")} STRAY SCAN: READY",
                1 => $"{ComicKit.Key("H")} STRAY SCAN: RECHARGING",
                3 => "FLOOR TIDIED!",
                _ => $"{ComicKit.Key("H")} STRAY SCAN UNLOCKS AT {Mathf.RoundToInt(FinderShare * 100f)} % TIDIED (A ROOM OR THE FLOOR)",
            };
        }

        // ---------------- Test hooks ----------------

        public static int StatusOpens { get; private set; }
        public bool StatusOpen => statusOpen;

        /// <summary>Tests / screenshots: keeps FLOOR STATUS open without holding the key.</summary>
        public void DebugShowStatus(bool on) => statusForced = on;
    }
}
