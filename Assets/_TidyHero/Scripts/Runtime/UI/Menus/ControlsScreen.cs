using System.Collections.Generic;
using TidyHero.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// Settings > CONTROLS > CUSTOMIZE BUTTONS: one row per <see cref="GameInput.Rows"/> action with a KEYBOARD / MOUSE
    /// cell, an ALT KEY cell (only where the action has a second default key) and a GAMEPAD cell. Pressing a cell listens
    /// for the next key / button (Esc or Start cancels); a key already used by another row is swapped with it. Overrides
    /// are saved at once (PlayerPrefs <see cref="GameInput.BindingsKey"/>) and every hint in the game follows them.
    /// Walking (WASD / left stick), looking, Esc / Start and the D-pad's up / down (help, hold distance) stay fixed.
    /// Built once as an overlay over the settings panel; no per-frame work except while a rebinding runs.
    /// </summary>
    public class ControlsScreen : MonoBehaviour
    {
        const int PerPage = 8;
        const float RowTop = 236f, RowStep = 62f, KbX = 105f, AltX = 320f, PadX = 495f;

        sealed class Cell
        {
            public RebindRow Row;
            public int Column;          // 0 keyboard, 1 alt key, 2 gamepad
            public ComicButton Button;  // null = fixed (shown, not rebindable)
            public TextMeshProUGUI Fixed;
        }

        RectTransform root, panel;
        readonly List<RectTransform> pages = new();
        readonly List<List<Cell>> pageCells = new();
        readonly List<Cell> cells = new();
        ComicButton resetButton, pageButton, backButton;
        TextMeshProUGUI status;
        int page;

        InputActionRebindingExtensions.RebindingOperation op;
        Cell listening;
        bool guard;
        int guardClearedFrame = -10;
        bool mapWasEnabled;

        public bool IsOpen => root && root.gameObject.activeSelf;
        public bool Listening => op != null;
        public Selectable FocusTarget => backButton;

        public void Build(Transform parent)
        {
            root = ComicKit.Stretch("Customize Controls", parent);
            ComicShape p = ComicKit.Panel("Panel", root, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1180f, 820f));
            panel = p.rectTransform;
            ComicKit.Tab(panel, "CUSTOMIZE BUTTONS", ComicTheme.Red, fontSize: 30f);

            Header("ACTION", -540f, TextAlignmentOptions.Left);
            Header("KEYBOARD / MOUSE", KbX, TextAlignmentOptions.Center);
            Header("ALT KEY", AltX, TextAlignmentOptions.Center);
            Header("GAMEPAD", PadX, TextAlignmentOptions.Center);

            var rows = new List<RebindRow>();
            foreach (RebindRow r in GameInput.Rows)
            {
                if (r.FullVersionOnly && !Upgrades.UpgradeCatalog.IsAvailable(Upgrades.UpgradeId.Lightning)) continue;
                rows.Add(r);
            }
            int pageCount = (rows.Count + PerPage - 1) / PerPage;
            for (int pi = 0; pi < pageCount; pi++)
            {
                RectTransform pg = ComicKit.Stretch($"Page{pi}", panel);
                pages.Add(pg);
                var list = new List<Cell>();
                pageCells.Add(list);
                for (int i = 0; i < PerPage && pi * PerPage + i < rows.Count; i++) BuildRow(pg, list, rows[pi * PerPage + i], i);
            }

            status = ComicKit.ReadableText("Status", panel, new Vector2(0.5f, 0.5f), new Vector2(0f, -262f), new Vector2(1040f, 56f), 24f,
                                           TextAlignmentOptions.Center, ComicTheme.InkSoft);
            resetButton = ComicKit.Button("Reset", panel, new Vector2(0.5f, 0f), new Vector2(-300f, 70f), new Vector2(420f, 78f), "RESET TO DEFAULTS", ResetAll,
                                          ComicTheme.White, 34f);
            pageButton = ComicKit.Button("Page", panel, new Vector2(0.5f, 0f), new Vector2(70f, 70f), new Vector2(240f, 78f), "MORE", NextPage,
                                         ComicTheme.White, 34f, sparks: false);
            backButton = ComicKit.Button("Back", panel, new Vector2(0.5f, 0f), new Vector2(345f, 70f), new Vector2(250f, 78f), "BACK", Close,
                                         ComicTheme.Yellow, 40f);
            pageButton.gameObject.SetActive(pages.Count > 1);
            root.gameObject.SetActive(false);
        }

        void Header(string text, float x, TextAlignmentOptions align)
        {
            ComicKit.Text("Header", panel, new Vector2(0.5f, 0.5f), new Vector2(x, 300f), new Vector2(align == TextAlignmentOptions.Left ? 400f : 220f, 40f), 26f,
                          align, ComicTheme.GreyDark, pivot: new Vector2(align == TextAlignmentOptions.Left ? 0f : 0.5f, 0.5f)).text = text;
        }

        void BuildRow(RectTransform pg, List<Cell> list, RebindRow row, int i)
        {
            float y = RowTop - i * RowStep;
            ComicKit.Text("Label", pg, new Vector2(0.5f, 0.5f), new Vector2(-540f, y), new Vector2(520f, 52f), 30f, TextAlignmentOptions.Left,
                          pivot: new Vector2(0f, 0.5f)).text = row.Label;
            AddCell(pg, list, row, 0, KbX, 200f, y, row.Kb != null);
            AddCell(pg, list, row, 1, AltX, 200f, y, row.Kb2 != null);
            AddCell(pg, list, row, 2, PadX, 150f, y, row.Pad != null);
        }

        void AddCell(RectTransform pg, List<Cell> list, RebindRow row, int column, float x, float w, float y, bool rebindable)
        {
            var c = new Cell { Row = row, Column = column };
            if (rebindable)
            {
                c.Button = ComicKit.Button($"Bind{column}", pg, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, 52f), "?", () => Listen(c),
                                           ComicTheme.White, 28f, sparks: false, small: true);
                list.Add(c);
            }
            else
            {
                c.Fixed = ComicKit.Text("Fixed", pg, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, 52f), 28f, TextAlignmentOptions.Center,
                                        ComicTheme.GreyDark);
            }
            cells.Add(c);
        }

        // ---------------------------------------------------------------- open / close / navigation

        public void Open()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            status.text = "Pick a button to change it.";
            RefreshCells();
            ShowPage(0, true);
        }

        public void Close()
        {
            if (op != null) Cancel();
            root.gameObject.SetActive(false);
            if (onClosed != null) onClosed();
        }

        System.Action onClosed;
        public void SetOnClosed(System.Action a) => onClosed = a;

        /// <summary>B / Esc: cancels a listening cell first, else closes. While a key was just taken, the press is swallowed.</summary>
        public void Back()
        {
            if (op != null || guard || Time.frameCount <= guardClearedFrame + 1) return;
            Close();
        }

        void NextPage() => ShowPage((page + 1) % pages.Count, true);

        void ShowPage(int p, bool focus)
        {
            page = Mathf.Clamp(p, 0, pages.Count - 1);
            for (int i = 0; i < pages.Count; i++) pages[i].gameObject.SetActive(i == page);
            if (pageButton.Label) pageButton.Label.text = pages.Count > 1 ? $"PAGE {page + 1}/{pages.Count}" : "";
            LinkGrid();
            if (focus)
            {
                List<Cell> list = pageCells[page];
                ComicKit.Focus(list.Count > 0 ? list[0].Button : backButton);
            }
        }

        /// <summary>Explicit grid: up / down within a column (skipping fixed cells), left / right along a row, footer below.</summary>
        void LinkGrid()
        {
            List<Cell> list = pageCells[page];
            var footer = new List<Selectable> { resetButton };
            if (pages.Count > 1) footer.Add(pageButton);
            footer.Add(backButton);
            ComicKit.LinkHorizontal(footer);
            Selectable lastRow = null;
            foreach (Cell c in list)
            {
                Navigation n = new Navigation { mode = Navigation.Mode.Explicit };
                n.selectOnUp = Neighbour(list, c, -1);
                n.selectOnDown = Neighbour(list, c, +1) ?? backButton;
                n.selectOnLeft = Side(list, c, -1);
                n.selectOnRight = Side(list, c, +1);
                c.Button.navigation = n;
                lastRow = c.Button;
            }
            foreach (Selectable f in footer)
            {
                Navigation n = f.navigation;
                n.selectOnUp = lastRow;
                f.navigation = n;
            }
        }

        static Selectable Neighbour(List<Cell> list, Cell c, int dir)
        {
            int i = list.IndexOf(c);
            for (int k = i + dir; k >= 0 && k < list.Count; k += dir)
                if (list[k].Column == c.Column && list[k].Row != c.Row) return list[k].Button;
            // No cell in this column above / below: the nearest row's first cell.
            for (int k = i + dir; k >= 0 && k < list.Count; k += dir)
                if (list[k].Row != c.Row) return list[k].Button;
            return null;
        }

        static Selectable Side(List<Cell> list, Cell c, int dir)
        {
            int i = list.IndexOf(c);
            int k = i + dir;
            return k >= 0 && k < list.Count && list[k].Row == c.Row ? list[k].Button : null;
        }

        // ---------------------------------------------------------------- labels

        static int BindingIndex(InputAction a, Cell c)
        {
            string path = c.Column == 0 ? c.Row.Kb : c.Column == 1 ? c.Row.Kb2 : c.Row.Pad;
            return GameInput.FindBinding(a, path);
        }

        void RefreshCells()
        {
            PlayerControls controls = PlayerControls.Active;
            foreach (Cell c in cells)
            {
                string text;
                if (c.Button == null)
                {
                    text = c.Column == 2 ? (GameInput.PadFixedText(c.Row.Action) ?? "—") : "—";
                    if (c.Fixed.text != text) c.Fixed.text = text;
                    continue;
                }
                InputAction a = controls?.Map.FindAction(c.Row.Action);
                int b = a != null ? BindingIndex(a, c) : -1;
                string path = b >= 0 ? a.bindings[b].effectivePath : null;
                text = string.IsNullOrEmpty(path) ? "—" : c.Column == 2 ? GameInput.PadText(GameInput.PadName(path)) : GameInput.KeyName(path);
                if (c.Button.Label && c.Button.Label.text != text) c.Button.Label.text = text;
            }
        }

        // ---------------------------------------------------------------- rebinding

        void Listen(Cell c)
        {
            if (op != null || guard || Time.frameCount <= guardClearedFrame + 1) return;
            PlayerControls controls = PlayerControls.Active;
            InputAction a = controls?.Map.FindAction(c.Row.Action);
            int b = a != null ? BindingIndex(a, c) : -1;
            if (b < 0) { status.text = "This one can't be changed right now."; return; }

            listening = c;
            mapWasEnabled = controls.Map.enabled;
            controls.Rebinding = true;
            controls.Map.Disable();
            if (EventSystem.current) EventSystem.current.sendNavigationEvents = false;
            if (c.Button.Label) c.Button.Label.text = "...";
            bool pad = c.Column == 2;
            status.text = pad ? $"Press a gamepad button for {c.Row.Label}.  START cancels."
                              : $"Press a key or mouse button for {c.Row.Label}.  ESC cancels.";

            string before = a.bindings[b].effectivePath;
            op = a.PerformInteractiveRebinding(b)
                  .WithExpectedControlType("Button")
                  .OnMatchWaitForAnother(0.1f)
                  .OnComplete(o => Finish(a, b, before, false))
                  .OnCancel(o => Finish(a, b, before, true));
            if (pad)
            {
                op.WithControlsHavingToMatchPath("<Gamepad>")
                  .WithCancelingThrough("<Gamepad>/start")
                  .WithControlsExcluding("<Gamepad>/leftStick").WithControlsExcluding("<Gamepad>/leftStick/*")
                  .WithControlsExcluding("<Gamepad>/rightStick").WithControlsExcluding("<Gamepad>/rightStick/*")
                  .WithControlsExcluding("<Gamepad>/dpad/up").WithControlsExcluding("<Gamepad>/dpad/down")
                  .WithControlsExcluding("<Gamepad>/dpad/x").WithControlsExcluding("<Gamepad>/dpad/y")
                  .WithControlsExcluding("<Gamepad>/start");
            }
            else
            {
                op.WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>")
                  .WithCancelingThrough("<Keyboard>/escape")
                  .WithControlsExcluding("<Keyboard>/escape").WithControlsExcluding("<Keyboard>/anyKey")
                  .WithControlsExcluding("<Keyboard>/w").WithControlsExcluding("<Keyboard>/a")
                  .WithControlsExcluding("<Keyboard>/s").WithControlsExcluding("<Keyboard>/d")
                  .WithControlsExcluding("<Keyboard>/upArrow").WithControlsExcluding("<Keyboard>/downArrow")
                  .WithControlsExcluding("<Keyboard>/leftArrow").WithControlsExcluding("<Keyboard>/rightArrow")
                  .WithControlsExcluding("<Keyboard>/printScreen")
                  .WithControlsExcluding("<Mouse>/position").WithControlsExcluding("<Mouse>/delta")
                  .WithControlsExcluding("<Mouse>/scroll").WithControlsExcluding("<Mouse>/scroll/*")
                  .WithControlsExcluding("<Mouse>/press").WithControlsExcluding("<Pointer>/press");
            }
            op.Start();
        }

        void Finish(InputAction a, int b, string before, bool canceled)
        {
            InputActionRebindingExtensions.RebindingOperation done = op;
            op = null;
            Cell c = listening;
            listening = null;
            string message = canceled ? "Nothing changed." : null;
            if (!canceled)
            {
                string now = a.bindings[b].effectivePath;
                if (now == before) message = "Nothing changed.";
                else
                {
                    // Already used by another row: swap (the other action gets this one's old key).
                    string swappedWith = SwapConflict(a, b, now, before);
                    message = swappedWith != null
                        ? $"{c.Row.Label}: {Name(now, c.Column == 2)}.  Swapped with {swappedWith}."
                        : $"{c.Row.Label}: {Name(now, c.Column == 2)}.";
                }
            }
            done?.Dispose();

            PlayerControls controls = PlayerControls.Active;
            if (controls != null)
            {
                if (!canceled) GameInput.SaveOverrides(controls.Map);
                controls.Rebinding = false;
                if (mapWasEnabled) controls.Map.Enable();
            }
            status.text = message;
            RefreshCells();
            guard = true; // the pressed key / button must be let go before the menu reacts again
            if (c != null && c.Button) ComicKit.Focus(c.Button);
        }

        static string Name(string path, bool pad) => pad ? GameInput.PadText(GameInput.PadName(path)) : GameInput.KeyName(path);

        /// <summary>Finds another rebindable binding on <paramref name="path"/> and gives it <paramref name="oldPath"/>; returns its row label.</summary>
        static string SwapConflict(InputAction action, int index, string path, string oldPath)
        {
            PlayerControls controls = PlayerControls.Active;
            if (controls == null) return null;
            foreach (RebindRow r in GameInput.Rows)
            {
                if (r.FullVersionOnly && !Upgrades.UpgradeCatalog.IsAvailable(Upgrades.UpgradeId.Lightning)) continue; // not shown in this build
                InputAction other = controls.Map.FindAction(r.Action);
                if (other == null) continue;
                for (int col = 0; col < 3; col++)
                {
                    string def = col == 0 ? r.Kb : col == 1 ? r.Kb2 : r.Pad;
                    int j = GameInput.FindBinding(other, def);
                    if (j < 0 || (other == action && j == index)) continue;
                    if (other.bindings[j].effectivePath != path) continue;
                    if (oldPath == other.bindings[j].path) other.RemoveBindingOverride(j);
                    else other.ApplyBindingOverride(j, oldPath);
                    return r.Label;
                }
            }
            return null;
        }

        void ResetAll()
        {
            if (op != null) return;
            PlayerControls controls = PlayerControls.Active;
            if (controls != null) GameInput.ResetOverrides(controls.Map);
            status.text = "All buttons are back to the defaults.";
            RefreshCells();
        }

        void Cancel()
        {
            op?.Cancel();
        }

        void Update()
        {
            if (!guard) return;
            Mouse m = Mouse.current;
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            bool held = (m != null && (m.leftButton.isPressed || m.rightButton.isPressed || m.middleButton.isPressed))
                        || (k != null && k.anyKey.isPressed)
                        || (g != null && (g.buttonSouth.isPressed || g.buttonEast.isPressed || g.startButton.isPressed || g.rightTrigger.isPressed
                                          || g.leftTrigger.isPressed));
            if (held) return;
            guard = false;
            guardClearedFrame = Time.frameCount;
            if (EventSystem.current) EventSystem.current.sendNavigationEvents = true;
        }

        void OnDisable()
        {
            if (op != null) Cancel();
            if (guard)
            {
                guard = false;
                if (EventSystem.current) EventSystem.current.sendNavigationEvents = true;
            }
        }

        // ---------------------------------------------------------------- test hooks

        public string CellText(string action, int column)
        {
            foreach (Cell c in cells)
                if (c.Row.Action == action && c.Column == column) return c.Button ? c.Button.Label.text : c.Fixed.text;
            return null;
        }

        public ComicButton CellButton(string action, int column)
        {
            foreach (Cell c in cells) if (c.Row.Action == action && c.Column == column) return c.Button;
            return null;
        }

        public string StatusText => status ? status.text : null;
        public int PageCount => pages.Count;
    }
}
