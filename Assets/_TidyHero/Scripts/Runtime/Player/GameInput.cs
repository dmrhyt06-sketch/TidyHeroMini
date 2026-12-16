using System;
using System.Collections.Generic;
using TidyHero.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Layouts;

namespace TidyHero.Player
{
    public enum InputScheme { KeyboardMouse, Gamepad }

    /// <summary>One row of Settings > CONTROLS > CUSTOMIZE: an action and the default paths of its rebindable bindings.</summary>
    public sealed class RebindRow
    {
        public readonly string Label, Action, Kb, Kb2, Pad;
        public readonly bool FullVersionOnly;

        public RebindRow(string label, string action, string kb, string kb2, string pad, bool fullOnly = false)
        {
            Label = label; Action = action; Kb = kb; Kb2 = kb2; Pad = pad; FullVersionOnly = fullOnly;
        }
    }

    /// <summary>
    /// Input device bookkeeping shared by gameplay and UI (the bindings themselves live in <see cref="PlayerControls"/>):
    /// <list type="bullet">
    /// <item>which device was used last (<see cref="Scheme"/>: keyboard + mouse or gamepad, switched on real input only:
    /// a gamepad button / stick past half, a key, a mouse button / wheel or ~25 px of mouse travel; no flicker),</item>
    /// <item>key hint labels for that device (<see cref="Key(string)"/> behind <c>ComicKit.Key</c>, <see cref="Label"/>,
    /// <see cref="Sticker"/>) following the player's rebinding; <see cref="Version"/> bumps on every change so cached
    /// texts know to rebuild,</item>
    /// <item>binding overrides (PlayerPrefs <see cref="BindingsKey"/>, JSON) and the right stick speed (<see cref="StickSpeedKey"/>).</item>
    /// </list>
    /// Polled once per frame by a hidden "Game Input" object (no allocations).
    /// </summary>
    public static class GameInput
    {
        public const string BindingsKey = "th.ctl.bindings", StickSpeedKey = "th.ctl.padSpeed";
        public const float StickSpeedMin = 0.4f, StickSpeedMax = 2f;

        public static InputScheme Scheme { get; private set; }
        public static bool UsingGamepad => Scheme == InputScheme.Gamepad;
        /// <summary>Bumps when the scheme, the bindings or the glyph atlas change: cached key texts rebuild.</summary>
        public static int Version { get; private set; } = 1;
        public static event Action Changed;

        static float stickSpeed = 1f;
        /// <summary>Right stick look speed multiplier (Settings > CONTROLS > STICK SPEED).</summary>
        public static float StickSpeed
        {
            get => stickSpeed;
            set => stickSpeed = Mathf.Clamp(value, StickSpeedMin, StickSpeedMax);
        }

        /// <summary>Test hooks.</summary>
        public static int SchemeSwitches { get; private set; }
        public static int Polls { get; private set; }

        static float mouseTravel;
        static readonly Dictionary<string, string> legacyCache = new();
        static readonly Dictionary<InputAction, string> labelCache = new();
        static readonly Dictionary<InputAction, string> stickerCache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Scheme = InputScheme.KeyboardMouse;
            Version++;
            Changed = null;
            SchemeSwitches = 0;
            Polls = 0;
            mouseTravel = 0f;
            ClearCaches();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            stickSpeed = Mathf.Clamp(PlayerPrefs.GetFloat(StickSpeedKey, 1f), StickSpeedMin, StickSpeedMax);
            PadGlyphs.BeginBuild();
            var go = new GameObject("Game Input") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<GameInputPoller>();
        }

        public static void SaveStickSpeed() => PlayerPrefs.SetFloat(StickSpeedKey, stickSpeed);

        /// <summary>Composite name: "Button" counts only while "Blocker" is up (pad D-pad = floor status unless LT is held).</summary>
        public const string ButtonUnless = "TidyButtonUnless";
        static bool compositesRegistered;

        public static void EnsureComposites()
        {
            if (compositesRegistered) return;
            InputSystem.RegisterBindingComposite<ButtonUnlessComposite>(ButtonUnless);
            compositesRegistered = true;
        }

        static void ClearCaches()
        {
            legacyCache.Clear();
            labelCache.Clear();
            stickerCache.Clear();
            cardCache.Clear();
        }

        /// <summary>Bindings or glyphs changed: cached texts rebuild.</summary>
        public static void MarkChanged()
        {
            Version++;
            ClearCaches();
            Changed?.Invoke();
        }

        /// <summary>Test hook / settings: force a scheme (it still switches on the next real input of the other kind).</summary>
        public static void SetScheme(InputScheme scheme)
        {
            if (scheme == Scheme) return;
            Scheme = scheme;
            SchemeSwitches++;
            MarkChanged();
        }

        // ------------------------------------------------------------ polling

        internal static void Poll()
        {
            Polls++;
            // A script reload in Play resets the statics without BeforeSceneLoad: start painting again (no-op while it runs / is done).
            if (!PadGlyphs.Ready) PadGlyphs.BeginBuild();
            if (PadGlyphs.FinishIfReady() && UsingGamepad) MarkChanged();
            if (Scheme == InputScheme.KeyboardMouse) { if (AnyPadInput()) SetScheme(InputScheme.Gamepad); }
            else if (AnyKeyboardMouseInput()) SetScheme(InputScheme.KeyboardMouse);
        }

        static bool AnyPadInput()
        {
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                Gamepad g = pads[i];
                if (!g.enabled) continue;
                if (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame ||
                    g.buttonNorth.wasPressedThisFrame || g.leftShoulder.wasPressedThisFrame || g.rightShoulder.wasPressedThisFrame ||
                    g.leftTrigger.wasPressedThisFrame || g.rightTrigger.wasPressedThisFrame || g.startButton.wasPressedThisFrame ||
                    g.selectButton.wasPressedThisFrame || g.leftStickButton.wasPressedThisFrame || g.rightStickButton.wasPressedThisFrame ||
                    g.dpad.up.wasPressedThisFrame || g.dpad.down.wasPressedThisFrame || g.dpad.left.wasPressedThisFrame ||
                    g.dpad.right.wasPressedThisFrame)
                    return true;
                if (g.leftStick.ReadValue().sqrMagnitude > 0.25f || g.rightStick.ReadValue().sqrMagnitude > 0.25f) return true;
            }
            return false;
        }

        static bool AnyKeyboardMouseInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
            Mouse m = Mouse.current;
            if (m == null) return false;
            if (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame || m.middleButton.wasPressedThisFrame) return true;
            if (Mathf.Abs(m.scroll.ReadValue().y) > 0.01f) return true;
            // A resting hand nudges the mouse: only a real move (~25 px within a quarter second) counts.
            mouseTravel = mouseTravel * Mathf.Exp(-Time.unscaledDeltaTime * 8f) + m.delta.ReadValue().magnitude;
            if (mouseTravel > 25f) { mouseTravel = 0f; return true; }
            return false;
        }

        /// <summary>Keyboard arrows / Enter / Tab or gamepad D-pad / left stick / A this frame (menus: give focus back).</summary>
        public static bool NavPressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame ||
                               kb.rightArrowKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame))
                return true;
            Gamepad g = Gamepad.current;
            return g != null && (g.dpad.up.wasPressedThisFrame || g.dpad.down.wasPressedThisFrame || g.dpad.left.wasPressedThisFrame ||
                                 g.dpad.right.wasPressedThisFrame || g.buttonSouth.wasPressedThisFrame ||
                                 g.leftStick.up.wasPressedThisFrame || g.leftStick.down.wasPressedThisFrame ||
                                 g.leftStick.left.wasPressedThisFrame || g.leftStick.right.wasPressedThisFrame);
        }

        /// <summary>-1 / +1 when a gamepad page key was pressed (LB / RB, D-pad left / right, left stick left / right), else 0.</summary>
        public static int PadPageThisFrame(bool shoulders, bool dpad, bool stick)
        {
            Gamepad g = Gamepad.current;
            if (g == null) return 0;
            if (shoulders && g.leftShoulder.wasPressedThisFrame) return -1;
            if (shoulders && g.rightShoulder.wasPressedThisFrame) return 1;
            if (dpad && g.dpad.left.wasPressedThisFrame || stick && g.leftStick.left.wasPressedThisFrame) return -1;
            if (dpad && g.dpad.right.wasPressedThisFrame || stick && g.leftStick.right.wasPressedThisFrame) return 1;
            return 0;
        }

        /// <summary>-1 / +1 when LT / RT was pressed this frame, else 0.</summary>
        public static int PadTriggerThisFrame()
        {
            Gamepad g = Gamepad.current;
            if (g == null) return 0;
            if (g.leftTrigger.wasPressedThisFrame) return -1;
            if (g.rightTrigger.wasPressedThisFrame) return 1;
            return 0;
        }

        // ------------------------------------------------------------ labels

        /// <summary>The rows of the CUSTOMIZE page (default paths identify the bindings; overrides never change those).</summary>
        public static readonly RebindRow[] Rows =
        {
            new("GRAB · PUT AWAY", "Grab", "<Mouse>/leftButton", "<Keyboard>/e", "<Gamepad>/rightTrigger"),
            new("DROP", "DropItem", "<Keyboard>/g", null, "<Gamepad>/buttonEast"),
            new("ROTATE ITEM (HOLD)", "Rotate", "<Mouse>/rightButton", null, "<Gamepad>/leftTrigger"),
            new("NEXT ITEM", "SwitchItem", "<Keyboard>/r", null, "<Gamepad>/rightShoulder"),
            new("SPRINT", "Sprint", "<Keyboard>/leftShift", null, "<Gamepad>/leftStickPress"),
            new("CROUCH", "Crouch", "<Keyboard>/leftCtrl", "<Keyboard>/c", "<Gamepad>/rightStickPress"),
            new("VINE LASSO", "VineLasso", "<Keyboard>/f", null, "<Gamepad>/buttonWest"),
            new("LIGHTNING DELIVERY", "Lightning", "<Keyboard>/q", null, "<Gamepad>/leftShoulder", fullOnly: true),
            new("SUPER VISION", "SuperVision", "<Keyboard>/x", null, "<Gamepad>/buttonNorth"),
            new("CALL FRECKLES (HOLD: STAY)", "DogCall", "<Keyboard>/t", null, "<Gamepad>/buttonSouth"),
            new("FRECKLES' ORB", "DogBall", "<Keyboard>/b", null, "<Gamepad>/dpad/left"),
            new("UPGRADES", "Upgrades", "<Keyboard>/u", null, "<Gamepad>/select"),
            new("COLLECTION", "Album", "<Keyboard>/tab", null, "<Gamepad>/dpad/right"),
            // Player help: the pad side is a fixed chord / context binding (see PlayerControls), shown but not rebindable.
            new("FLOOR STATUS (HOLD)", "FloorStatus", "<Keyboard>/m", null, null),
            new("STRAY SCAN", "FindStrays", "<Keyboard>/h", null, null),
            new("SKIP TIPS", "SkipTips", "<Keyboard>/k", null, null),
        };

        /// <summary>Pad labels of actions whose pad binding is a composite (chord / context), by action name.</summary>
        static readonly (string action, string[] glyphs)[] PadFixed =
        {
            ("HoldDistance", new[] { "LT", "DUD" }), ("HoldCloser", new[] { "LT", "DUP" }), ("HoldFurther", new[] { "LT", "DDOWN" }),
            ("FloorStatus", new[] { "DUP" }), ("FindStrays", new[] { "DDOWN" }), ("SkipTips", new[] { "LB", "RB" }),
            ("Feedback", new[] { "LT", "VIEW" }),
        };

        /// <summary>The fixed pad label of a composite-bound action ("[LT]+[D-pad]"), or null.</summary>
        public static string PadFixedText(string action)
        {
            for (int i = 0; i < PadFixed.Length; i++)
            {
                if (PadFixed[i].action != action) continue;
                string[] g = PadFixed[i].glyphs;
                return g.Length == 1 ? PadText(g[0]) : PadText(g[0]) + "+" + PadText(g[1]);
            }
            return null;
        }

        // Old literal key names used by the HUD texts (ComicKit.Key("LMB") ...) -> the action + the default binding they name.
        static readonly (string key, string action, string path)[] Legacy =
        {
            ("LMB", "Grab", "<Mouse>/leftButton"), ("E", "Grab", "<Keyboard>/e"), ("RMB", "Rotate", "<Mouse>/rightButton"),
            ("WHEEL", "HoldDistance", "<Mouse>/scroll/y"), ("ESC", "Pause", "<Keyboard>/escape"), ("TAB", "Album", "<Keyboard>/tab"),
            ("U", "Upgrades", "<Keyboard>/u"), ("R", "SwitchItem", "<Keyboard>/r"), ("G", "DropItem", "<Keyboard>/g"),
            ("F", "VineLasso", "<Keyboard>/f"), ("Q", "Lightning", "<Keyboard>/q"), ("X", "SuperVision", "<Keyboard>/x"),
            ("T", "DogCall", "<Keyboard>/t"), ("B", "DogBall", "<Keyboard>/b"), ("SHIFT", "Sprint", "<Keyboard>/leftShift"),
            ("CTRL", "Crouch", "<Keyboard>/leftCtrl"), ("C", "Crouch", "<Keyboard>/c"),
            ("M", "FloorStatus", "<Keyboard>/m"), ("H", "FindStrays", "<Keyboard>/h"), ("K", "SkipTips", "<Keyboard>/k"),
            ("V", "Feedback", "<Keyboard>/v"),
        };

        static string Bracket(string name) => $"<color={ComicTheme.RedHex}>[{name}]</color>";

        /// <summary>
        /// <c>ComicKit.Key(name)</c>: a key named by its default keyboard / mouse label ("LMB", "G", "TAB" ...) as shown for
        /// the device in use and the player's bindings. Unknown names and unchanged keyboard bindings give exactly the old
        /// red "[NAME]"; with a gamepad it is that action's pad glyph.
        /// </summary>
        public static string Key(string key)
        {
            if (key == null) return Bracket(key);
            if (legacyCache.TryGetValue(key, out string cached)) return cached;
            string result = Bracket(key);
            PlayerControls c = PlayerControls.Active;
            for (int i = 0; i < Legacy.Length; i++)
            {
                if (Legacy[i].key != key) continue;
                string fixedPad = UsingGamepad ? PadFixedText(Legacy[i].action) : null;
                if (fixedPad != null) { result = fixedPad; break; }
                InputAction a = c?.Map.FindAction(Legacy[i].action);
                if (a == null) { if (UsingGamepad) result = PadText(DefaultPad(Legacy[i].action)); break; }
                if (UsingGamepad) { string p = PadPath(a); if (p != null) result = PadText(PadName(p)); break; }
                int b = FindBinding(a, Legacy[i].path);
                if (b >= 0 && !string.IsNullOrEmpty(a.bindings[b].overridePath)) result = Bracket(KeyName(a.bindings[b].effectivePath));
                break;
            }
            legacyCache[key] = result;
            return result;
        }

        /// <summary>The hint for an action on the device in use ("[F]" / the X glyph): its first binding of that kind.</summary>
        public static string Label(InputAction action)
        {
            if (action == null) return "";
            if (labelCache.TryGetValue(action, out string cached)) return cached;
            string result;
            if (UsingGamepad) { string p = PadPath(action); result = p != null ? PadText(PadName(p)) : PadFixedText(action.name) ?? Bracket("—"); }
            else { string p = KeyboardPath(action); result = Bracket(p != null ? KeyName(p) : "—"); }
            labelCache[action] = result;
            return result;
        }

        /// <summary>A key sticker's content (power bar, shop card): the bare key name, or the pad glyph.</summary>
        public static string Sticker(InputAction action, string fallback)
        {
            if (action == null) return fallback;
            if (stickerCache.TryGetValue(action, out string cached)) return cached;
            string result;
            if (UsingGamepad) { string p = PadPath(action); result = p != null ? PadText(PadName(p)) : PadFixedText(action.name) ?? fallback; }
            else { string p = KeyboardPath(action); result = p != null ? KeyName(p) : fallback; }
            stickerCache[action] = result;
            return result;
        }

        // Pause CONTROLS card: its key column text -> the actions it names ("" = text only) + suffix.
        static readonly (string card, string[] actions, string suffix)[] CardRows =
        {
            ("W A S D", new[] { "Move" }, ""), ("SHIFT", new[] { "Sprint" }, ""), ("CTRL / C", new[] { "Crouch" }, ""),
            ("LMB / E", new[] { "Grab" }, ""), ("RMB (HOLD)", new[] { "Rotate" }, " (HOLD)"), ("WHEEL", new[] { "HoldDistance" }, ""),
            ("R / G", new[] { "SwitchItem", "DropItem" }, ""), ("TAB", new[] { "Album" }, ""), ("U", new[] { "Upgrades" }, ""),
            ("ESC", new[] { "Pause" }, ""), ("M (HOLD) / H", new[] { "FloorStatus", "FindStrays" }, ""),
            ("F / Q", new[] { "VineLasso", "Lightning" }, ""), ("F", new[] { "VineLasso" }, ""), ("Q", new[] { "Lightning" }, ""),
            ("X", new[] { "SuperVision" }, ""),
        };
        static readonly System.Collections.Generic.Dictionary<string, string> cardCache = new();

        /// <summary>
        /// A key column entry of the pause CONTROLS card ("R / G", "RMB (HOLD)") for the device in use and the player's
        /// bindings: unchanged keyboard bindings give exactly the old text; a pad gives glyphs. Cached per <see cref="Version"/>.
        /// </summary>
        public static string CardKey(string card)
        {
            if (card == null) return "";
            if (cardCache.TryGetValue(card, out string cached)) return cached;
            string result = card;
            PlayerControls c = PlayerControls.Active;
            for (int i = 0; i < CardRows.Length && c != null; i++)
            {
                if (CardRows[i].card != card) continue;
                string[] acts = CardRows[i].actions;
                if (UsingGamepad)
                {
                    var sb = new System.Text.StringBuilder();
                    for (int k = 0; k < acts.Length; k++)
                    {
                        if (k > 0) sb.Append(" / ");
                        string g;
                        if (acts[k] == "Move") g = PadText("LS");
                        else if (acts[k] == "Pause") g = PadText("START");
                        else
                        {
                            g = PadFixedText(acts[k]);
                            if (g == null) { InputAction a = c.Map.FindAction(acts[k]); string p = a != null ? PadPath(a) : null; g = PadText(p != null ? PadName(p) : DefaultPad(acts[k])); }
                        }
                        sb.Append(g);
                        if (acts[k] == "FloorStatus") sb.Append(" (HOLD)");
                    }
                    result = sb.Append(CardRows[i].suffix).ToString();
                    break;
                }
                // Keyboard: only rebuilt when one of its actions has an override (else the exact old text).
                bool changed = false;
                for (int k = 0; k < acts.Length; k++)
                {
                    InputAction a = c.Map.FindAction(acts[k]);
                    if (a == null) continue;
                    foreach (var b in a.bindings) if (!string.IsNullOrEmpty(b.overridePath)) changed = true;
                }
                if (!changed) break;
                var kb = new System.Text.StringBuilder();
                for (int k = 0; k < acts.Length; k++)
                {
                    InputAction a = c.Map.FindAction(acts[k]);
                    if (a == null) continue;
                    if (kb.Length > 0) kb.Append(" / ");
                    int added = 0;
                    var bs = a.bindings;
                    for (int j = 0; j < bs.Count; j++)
                    {
                        if (bs[j].isComposite || bs[j].isPartOfComposite) continue;
                        string p = bs[j].effectivePath;
                        if (string.IsNullOrEmpty(p) || !(p.StartsWith("<Keyboard>", StringComparison.Ordinal) || p.StartsWith("<Mouse>", StringComparison.Ordinal))) continue;
                        if (acts[k] == "Crouch" && p == "<Keyboard>/rightCtrl") continue; // shown as one CTRL
                        if (added++ > 0) kb.Append(" / ");
                        kb.Append(KeyName(p));
                    }
                    if (acts[k] == "FloorStatus") kb.Append(" (HOLD)");
                }
                result = kb.Append(CardRows[i].suffix).ToString();
                break;
            }
            cardCache[card] = result;
            return result;
        }

        /// <summary>Pad glyph tag (or "[RT]" text until the atlas is painted).</summary>
        public static string PadText(string glyph) => PadGlyphs.Ready ? PadGlyphs.Tag(glyph) : Bracket(glyph);

        static string DefaultPad(string action)
        {
            foreach (RebindRow r in Rows) if (r.Action == action) return PadName(r.Pad);
            return action == "Pause" ? "START" : "?";
        }

        public static int FindBinding(InputAction a, string defaultPath)
        {
            if (a == null || defaultPath == null) return -1;
            var bs = a.bindings;
            for (int i = 0; i < bs.Count; i++) if (bs[i].path == defaultPath) return i;
            return -1;
        }

        public static string PadPath(InputAction a)
        {
            var bs = a.bindings;
            for (int i = 0; i < bs.Count; i++)
            {
                if (bs[i].isComposite || bs[i].isPartOfComposite) continue;
                string p = bs[i].effectivePath;
                if (!string.IsNullOrEmpty(p) && p.StartsWith("<Gamepad>", StringComparison.Ordinal)) return p;
            }
            return null;
        }

        public static string KeyboardPath(InputAction a)
        {
            var bs = a.bindings;
            for (int i = 0; i < bs.Count; i++)
            {
                if (bs[i].isComposite || bs[i].isPartOfComposite) continue;
                string p = bs[i].effectivePath;
                if (!string.IsNullOrEmpty(p) && (p.StartsWith("<Keyboard>", StringComparison.Ordinal) || p.StartsWith("<Mouse>", StringComparison.Ordinal))) return p;
            }
            return null;
        }

        /// <summary>"&lt;Gamepad&gt;/rightTrigger" -> "RT" (the glyph names of <see cref="PadGlyphs"/>).</summary>
        public static string PadName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "?";
            int slash = path.IndexOf('/');
            string c = slash >= 0 ? path.Substring(slash + 1) : path;
            switch (c)
            {
                case "buttonSouth": case "a": case "cross": return "A";
                case "buttonEast": case "b": case "circle": return "B";
                case "buttonWest": case "x": case "square": return "X";
                case "buttonNorth": case "y": case "triangle": return "Y";
                case "leftShoulder": return "LB";
                case "rightShoulder": return "RB";
                case "leftTrigger": return "LT";
                case "rightTrigger": return "RT";
                case "leftStick": return "LS";
                case "rightStick": return "RS";
                case "leftStickPress": return "L3";
                case "rightStickPress": return "R3";
                case "start": return "START";
                case "select": return "VIEW";
                case "dpad/up": return "DUP";
                case "dpad/down": return "DDOWN";
                case "dpad/left": return "DLEFT";
                case "dpad/right": return "DRIGHT";
                case "dpad": return "DPAD";
                default: return c.ToUpperInvariant();
            }
        }

        /// <summary>"&lt;Mouse&gt;/leftButton" -> "LMB", "&lt;Keyboard&gt;/leftShift" -> "SHIFT", "&lt;Keyboard&gt;/e" -> "E" (key printed on the current layout).</summary>
        public static string KeyName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "?";
            int slash = path.IndexOf('/');
            string c = slash >= 0 ? path.Substring(slash + 1) : path;
            if (path.StartsWith("<Mouse>", StringComparison.Ordinal))
            {
                switch (c)
                {
                    case "leftButton": return "LMB";
                    case "rightButton": return "RMB";
                    case "middleButton": return "MMB";
                    case "backButton": return "MB4";
                    case "forwardButton": return "MB5";
                    case "scroll": case "scroll/y": case "scroll/up": case "scroll/down": return "WHEEL";
                }
                return c.ToUpperInvariant();
            }
            switch (c)
            {
                case "leftShift": case "rightShift": case "shift": return "SHIFT";
                case "leftCtrl": case "rightCtrl": case "ctrl": return "CTRL";
                case "leftAlt": case "rightAlt": case "alt": return "ALT";
                case "escape": return "ESC";
                case "tab": return "TAB";
                case "space": return "SPACE";
                case "enter": case "numpadEnter": return "ENTER";
                case "backspace": return "BKSP";
                case "capsLock": return "CAPS";
                case "upArrow": return "UP";
                case "downArrow": return "DOWN";
                case "leftArrow": return "LEFT";
                case "rightArrow": return "RIGHT";
                case "backquote": return "`";
            }
            // Letters follow the player's keyboard layout (physical position bound, printed key shown).
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                InputControl ctl = InputControlPath.TryFindControl(kb, "<Keyboard>/" + c);
                if (ctl is KeyControl k && !string.IsNullOrEmpty(k.displayName) && k.displayName.Length <= 3) return k.displayName.ToUpperInvariant();
            }
            return c.Length <= 2 ? c.ToUpperInvariant() : c.Substring(0, 1).ToUpperInvariant() + c.Substring(1);
        }

        // ------------------------------------------------------------ binding overrides

        // Saved as lines "action \t default path \t override path": the map is built in code, so binding ids are new on every
        // launch and Unity's JSON overrides (matched by id) would not find their bindings again.
        public static void LoadOverrides(InputActionMap map)
        {
            string text = PlayerPrefs.GetString(BindingsKey, "");
            if (string.IsNullOrEmpty(text) || text[0] == '{') return;
            try
            {
                foreach (string line in text.Split('\n'))
                {
                    string[] f = line.Split('\t');
                    if (f.Length != 3) continue;
                    InputAction a = map.FindAction(f[0]);
                    int b = FindBinding(a, f[1]);
                    if (b >= 0 && !string.IsNullOrEmpty(f[2])) a.ApplyBindingOverride(b, f[2]);
                }
            }
            catch (Exception e) { Debug.LogWarning($"[TidyHero] Input: saved bindings could not be read ({e.Message}); using the defaults"); }
        }

        public static void SaveOverrides(InputActionMap map)
        {
            var sb = new System.Text.StringBuilder();
            foreach (InputAction a in map.actions)
            {
                var bs = a.bindings;
                for (int i = 0; i < bs.Count; i++)
                    if (!string.IsNullOrEmpty(bs[i].overridePath) && bs[i].overridePath != bs[i].path)
                        sb.Append(a.name).Append('\t').Append(bs[i].path).Append('\t').Append(bs[i].overridePath).Append('\n');
            }
            if (sb.Length == 0) PlayerPrefs.DeleteKey(BindingsKey);
            else PlayerPrefs.SetString(BindingsKey, sb.ToString());
            PlayerPrefs.Save();
            MarkChanged();
        }

        public static void ResetOverrides(InputActionMap map)
        {
            map.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(BindingsKey);
            PlayerPrefs.Save();
            MarkChanged();
        }
    }

    /// <summary>A button that reads 0 while another one (the blocker) is held.</summary>
    [UnityEngine.Scripting.Preserve]
    public class ButtonUnlessComposite : InputBindingComposite<float>
    {
        [InputControl(layout = "Button")] public int button;
        [InputControl(layout = "Button")] public int blocker;

        public override float ReadValue(ref InputBindingCompositeContext context)
            => context.ReadValueAsButton(blocker) ? 0f : context.ReadValue<float>(button);

        public override float EvaluateMagnitude(ref InputBindingCompositeContext context) => ReadValue(ref context);
    }

    /// <summary>Runs <see cref="GameInput"/>'s per-frame device check before the gameplay scripts.</summary>
    [DefaultExecutionOrder(-900)]
    sealed class GameInputPoller : MonoBehaviour
    {
        void Update() => GameInput.Poll();
    }
}
