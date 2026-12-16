using System;
using System.Collections.Generic;
using System.Globalization;
using TidyHero.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// The SAVES screen: three slot cards (shift progress, collection, play time, last played) with
    /// LOAD / NEW GAME / DELETE, a comic confirm dialog for deleting and overwriting, and BACK.
    /// Opened by <see cref="GameMenus"/> from the title screen. Texts are rebuilt only when it opens.
    /// </summary>
    public class SlotScreen : MonoBehaviour
    {
        class Card
        {
            public int slot;
            public ComicShape panel;
            public TextMeshProUGUI status, collection, playTime, lastPlayed, room, empty;
            public ComicBar bar;
            public RectTransform details;
            public ComicButton primary, newShift, newGame, delete;
            public bool occupied, finished;
            public SlotMeta meta;
        }

        readonly Card[] cards = new Card[SaveSlots.SlotCount];
        RectTransform root, panel;
        ComicButton backButton;
        Action onBack;
        Action<int> onLoad, onNewGame, onNewShift;

        // Confirm dialog
        RectTransform confirmRoot, confirmPanel;
        TextMeshProUGUI confirmText;
        ComicButton yesButton, noButton;
        Action confirmYes;
        Selectable confirmReturn;

        public bool IsOpen => root && root.gameObject.activeSelf;
        public bool ConfirmOpen => confirmRoot && confirmRoot.gameObject.activeSelf;
        public ComicButton BackButton => backButton;
        public RectTransform Root => root;

        public void Build(Transform canvas, Action back, Action<int> load, Action<int> newGame, Action<int> newShift)
        {
            onBack = back;
            onLoad = load;
            onNewGame = newGame;
            onNewShift = newShift;
            root = ComicKit.Backdrop("Saves", canvas);
            ComicShape p = ComicKit.Panel("Panel", root, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1560f, 880f));
            panel = p.rectTransform;
            ComicKit.Tab(panel, "SAVES", ComicTheme.Red, fontSize: 30f);
            TextMeshProUGUI head = ComicKit.Title("Heading", panel, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(900f, 100f), 78f, ComicTheme.Yellow);
            head.text = "PICK YOUR SHIFT";
            head.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.5f);

            for (int i = 0; i < cards.Length; i++) cards[i] = BuildCard(i + 1, new Vector2((i - 1) * 490f, -10f));

            backButton = ComicKit.Button("Back", panel, new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(300f, 78f), "BACK", () => onBack?.Invoke(),
                                         ComicTheme.Yellow, 42f);
            BuildConfirm();
            root.gameObject.SetActive(false);
        }

        Card BuildCard(int slot, Vector2 pos)
        {
            var c = new Card { slot = slot };
            c.panel = ComicKit.Panel($"Slot{slot}", panel, new Vector2(0.5f, 0.5f), pos, new Vector2(450f, 560f), ComicTheme.White);
            RectTransform t = c.panel.rectTransform;

            // Number badge: a little burst on the top-left corner.
            ComicShape badge = ComicKit.Shape("Badge", t, new Vector2(0f, 1f), new Vector2(22f, -18f), new Vector2(110f, 110f), ComicTheme.Red,
                                              ComicShapeKind.Burst, ComicTheme.LineSmall, ComicTheme.DropSmall);
            badge.SetBurst(12, 0.7f, 20 + slot, 0.12f);
            ComicKit.Title("Number", badge.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(100f, 90f), 66f, ComicTheme.White).text =
                slot.ToString(CultureInfo.InvariantCulture);
            TextMeshProUGUI name = ComicKit.Title("Name", t, new Vector2(0f, 1f), new Vector2(140f, -60f), new Vector2(290f, 70f), 58f, ComicTheme.Blue,
                                                  TextAlignmentOptions.Left);
            name.rectTransform.pivot = new Vector2(0f, 0.5f);
            name.rectTransform.anchoredPosition = new Vector2(140f, -60f);
            name.text = $"SLOT {slot}";

            c.details = ComicKit.Stretch("Details", t);
            c.status = Line(c.details, -128f, 36f, ComicTheme.Ink);
            c.bar = ComicKit.Bar("Progress", c.details, new Vector2(0.5f, 1f), new Vector2(0f, -178f), new Vector2(390f, 30f), ComicTheme.Yellow, new Vector2(0.5f, 0.5f));
            c.room = Line(c.details, -222f, 26f, ComicTheme.GreyDark);
            c.collection = Line(c.details, -266f, 32f, ComicTheme.Ink);
            c.playTime = Line(c.details, -306f, 28f, ComicTheme.GreyDark);
            c.lastPlayed = Line(c.details, -342f, 28f, ComicTheme.GreyDark);

            c.empty = ComicKit.Text("Empty", t, new Vector2(0.5f, 1f), new Vector2(0f, -240f), new Vector2(390f, 160f), 40f, TextAlignmentOptions.Center,
                                    ComicTheme.GreyDark);
            c.empty.text = "EMPTY SLOT\n<size=28>A brand-new hero helper starts here.</size>";

            int s = slot;
            c.primary = ComicKit.Button("Primary", t, new Vector2(0.5f, 0f), new Vector2(0f, 152f), new Vector2(370f, 84f), "LOAD", () => Primary(s),
                                        ComicTheme.Yellow, 46f);
            // Only on a finished floor, sharing the row with LOAD (see SetPrimaryLayout).
            c.newShift = ComicKit.Button("NewShift", t, new Vector2(0.5f, 0f), new Vector2(94f, 152f), new Vector2(176f, 84f), "NEW SHIFT", () => AskNewShift(s),
                                         ComicTheme.White, 36f, sparks: false);
            c.newGame =ComicKit.Button("New", t, new Vector2(0.5f, 0f), new Vector2(-94f, 58f), new Vector2(176f, 62f), "NEW GAME", () => AskNewGame(s),
                                        ComicTheme.White, 30f, sparks: false, small: true);
            c.delete = ComicKit.Button("Delete", t, new Vector2(0.5f, 0f), new Vector2(94f, 58f), new Vector2(176f, 62f), "DELETE", () => AskDelete(s),
                                       ComicTheme.Red, 30f, sparks: false, small: true);
            return c;
        }

        static TextMeshProUGUI Line(RectTransform parent, float y, float size, Color color) =>
            ComicKit.Text("Line", parent, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(400f, 44f), size, TextAlignmentOptions.Center, color);

        void BuildConfirm()
        {
            confirmRoot = ComicKit.Backdrop("Confirm", root, 0.5f);
            ComicShape p = ComicKit.Panel("Dialog", confirmRoot, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(900f, 400f));
            confirmPanel = p.rectTransform;
            confirmPanel.localRotation = Quaternion.Euler(0f, 0f, 1f);
            ComicKit.Tab(confirmPanel, "ARE YOU SURE?", ComicTheme.Red, fontSize: 28f);
            confirmText = ComicKit.Text("Text", confirmPanel, new Vector2(0.5f, 0.5f), new Vector2(0f, 50f), new Vector2(800f, 170f), 46f, TextAlignmentOptions.Center);
            yesButton = ComicKit.Button("Yes", confirmPanel, new Vector2(0.5f, 0f), new Vector2(-150f, 76f), new Vector2(240f, 84f), "YES", ConfirmYes,
                                        ComicTheme.Red, 48f);
            noButton = ComicKit.Button("No", confirmPanel, new Vector2(0.5f, 0f), new Vector2(150f, 76f), new Vector2(240f, 84f), "NO", CloseConfirm,
                                       ComicTheme.Yellow, 48f);
            ComicKit.LinkHorizontal(new Selectable[] { yesButton, noButton });
            confirmRoot.gameObject.SetActive(false);
        }

        // ---------------- Open / refresh ----------------

        public void Open()
        {
            root.gameObject.SetActive(true);
            confirmRoot.gameObject.SetActive(false);
            Refresh();
            StartCoroutine(UiAnim.PopIn(panel, null, 0.22f, 0.9f));
            ComicKit.Focus(FirstFocus());
        }

        public void Close()
        {
            confirmRoot.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        Selectable FirstFocus()
        {
            int recent = SaveSlots.MostRecentSlot();
            Card c = recent > 0 ? cards[recent - 1] : cards[0];
            return c.primary;
        }

        public void Refresh()
        {
            foreach (Card c in cards) Fill(c);
            Link();
        }

        void Fill(Card c)
        {
            c.meta = SaveSlots.ReadMeta(c.slot);
            c.occupied = c.meta != null;
            c.details.gameObject.SetActive(c.occupied);
            c.empty.gameObject.SetActive(!c.occupied);
            c.newGame.gameObject.SetActive(c.occupied);
            c.delete.gameObject.SetActive(c.occupied);
            c.primary.Label.text = c.occupied ? "LOAD" : "NEW GAME";
            c.panel.Fill = c.occupied ? ComicTheme.White : ComicTheme.Paper;
            c.finished = c.occupied && c.meta.floorFinished && c.meta.total > 0;
            c.newShift.gameObject.SetActive(c.finished);
            SetPrimaryLayout(c);
            if (!c.occupied) return;

            SlotMeta m = c.meta;
            bool shift = m.shiftInProgress && m.total > 0;
            int pct = shift ? Mathf.Clamp(Mathf.FloorToInt(100f * m.placed / m.total), 0, 99) : 0;
            c.status.text = c.finished ? $"FLOOR TIDIED  <color={ComicTheme.RedHex}>100 %</color>"
                          : shift ? $"SHIFT IN PROGRESS  <color={ComicTheme.RedHex}>{pct} %</color>" : "NO SHIFT IN PROGRESS";
            c.bar.gameObject.SetActive(shift || c.finished);
            if (c.finished) c.bar.Set(1f);
            else if (shift) c.bar.Set(m.placed / (float)m.total);
            c.room.text = shift && !string.IsNullOrEmpty(m.roomName) ? $"LAST SEEN IN: {m.roomName.ToUpperInvariant()}"
                        : $"SHIFTS COMPLETED: {m.shiftsCompleted}";
            int total = m.collectionTotal > 0 ? m.collectionTotal : SaveSlots.Catalog ? SaveSlots.Catalog.Count : 0;
            c.collection.text = total > 0 ? $"COLLECTION  {m.collection} / {total}" : $"COLLECTION  {m.collection}";
            c.playTime.text = "PLAY TIME  " + PlayTime(m.playSeconds);
            DateTime last = m.LastPlayed;
            c.lastPlayed.text = last == DateTime.MinValue ? "" :
                "LAST PLAYED  " + last.ToLocalTime().ToString("d MMM, HH:mm", CultureInfo.InvariantCulture).ToUpperInvariant();
        }

        /// <summary>LOAD fills the row, or shares it with NEW SHIFT on a finished floor.</summary>
        static void SetPrimaryLayout(Card c)
        {
            var r = (RectTransform)c.primary.transform;
            r.anchoredPosition = new Vector2(c.finished ? -94f : 0f, 152f);
            r.sizeDelta = new Vector2(c.finished ? 176f : 370f, 84f);
            c.primary.Label.rectTransform.sizeDelta = r.sizeDelta - new Vector2(24f, 8f);
            // On the narrow button the corner sparks would cover the LAST PLAYED line.
            foreach (RectTransform spark in c.primary.Sparks) spark.gameObject.SetActive(!c.finished);
        }

        static string PlayTime(double seconds)
        {
            int min = (int)(seconds / 60.0);
            if (min < 1) return "UNDER 1 MIN";
            if (min < 60) return $"{min} MIN";
            return $"{min / 60} H {min % 60:00} MIN";
        }

        /// <summary>Keyboard/gamepad: primaries across, the small buttons under them, BACK at the bottom.</summary>
        void Link()
        {
            var primaries = new List<Selectable>();
            var smalls = new List<Selectable>();
            foreach (Card c in cards)
            {
                primaries.Add(c.primary);
                if (c.finished) primaries.Add(c.newShift);
                if (c.occupied) { smalls.Add(c.newGame); smalls.Add(c.delete); }
            }
            ComicKit.LinkHorizontal(primaries);
            ComicKit.LinkHorizontal(smalls, backButton);
            foreach (Card c in cards)
            {
                Navigation n = c.primary.navigation;
                n.selectOnDown = c.occupied ? c.newGame : backButton;
                n.selectOnUp = null;
                c.primary.navigation = n;
                if (!c.occupied) continue;
                Navigation nn = c.newGame.navigation;
                nn.selectOnUp = c.primary;
                c.newGame.navigation = nn;
                Navigation nd = c.delete.navigation;
                nd.selectOnUp = c.finished ? c.newShift : c.primary;
                c.delete.navigation = nd;
                if (!c.finished) continue;
                Navigation ns = c.newShift.navigation;
                ns.selectOnDown = c.delete;
                ns.selectOnUp = null;
                c.newShift.navigation = ns;
            }
            Navigation back = backButton.navigation;
            back.mode = Navigation.Mode.Explicit;
            back.selectOnUp = cards[1].occupied ? cards[1].newGame : cards[1].primary;
            back.selectOnDown = back.selectOnLeft = back.selectOnRight = null;
            backButton.navigation = back;
        }

        // ---------------- Actions ----------------

        void Primary(int slot)
        {
            if (ConfirmOpen) return;
            Card c = cards[slot - 1];
            if (c.occupied) onLoad?.Invoke(slot);
            else onNewGame?.Invoke(slot);
        }

        void AskNewGame(int slot)
        {
            if (ConfirmOpen) return;
            ShowConfirm($"Start a new game in slot {slot}?\n<size=34>Its save will be overwritten. This can't be undone.</size>",
                        () => onNewGame?.Invoke(slot), cards[slot - 1].newGame);
        }

        void AskNewShift(int slot)
        {
            if (ConfirmOpen) return;
            ShowConfirm(GameMenus.NewShiftQuestion, () => onNewShift?.Invoke(slot), cards[slot - 1].newShift);
        }

        void AskDelete(int slot)
        {
            if (ConfirmOpen) return;
            ShowConfirm("Delete this save?\n<size=34>This can't be undone.</size>", () =>
            {
                SaveSlots.Delete(slot);
                if (SaveSystem.Instance) SaveSystem.Instance.ActiveSlotChanged();
                Debug.Log($"[TidyHero] Save: slot {slot} deleted");
                Refresh();
                confirmReturn = cards[slot - 1].primary;
            }, cards[slot - 1].delete);
        }

        void ShowConfirm(string message, Action yes, Selectable returnTo)
        {
            confirmText.text = message;
            confirmYes = yes;
            confirmReturn = returnTo;
            confirmRoot.gameObject.SetActive(true);
            StartCoroutine(UiAnim.PopIn(confirmPanel, null, 0.2f, 0.7f));
            ComicKit.Focus(noButton); // the safe answer first
        }

        void ConfirmYes()
        {
            Action a = confirmYes;
            confirmYes = null;
            a?.Invoke();
            CloseConfirm();
        }

        public void CloseConfirm()
        {
            if (!ConfirmOpen) return;
            confirmRoot.gameObject.SetActive(false);
            Selectable back = confirmReturn && confirmReturn.gameObject.activeInHierarchy ? confirmReturn : FirstFocus();
            ComicKit.Focus(back);
        }

        // ---------------- Test hooks ----------------

        public void DebugAskDelete(int slot) => AskDelete(slot);
        public void DebugAskNewGame(int slot) => AskNewGame(slot);
        public void DebugAskNewShift(int slot) => AskNewShift(slot);
        public void DebugConfirm() => ConfirmYes();
    }
}
