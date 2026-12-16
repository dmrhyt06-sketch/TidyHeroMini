using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// Factory for the comic UI kit (our own style: flat saturated fills with halftone dots, thick ink
    /// outlines, hard offset shadows, starburst accents, speech bubbles). All widgets are built in code
    /// from <see cref="ComicShape"/> vector graphics and TextMeshPro (Bangers), sized in 1920×1080 units.
    ///
    ///   ComicKit.Panel(...)  → cream halftone panel (+ ComicKit.Tab for the little corner label)
    ///   ComicKit.Button(...) → lifting button with starburst sparks on hover/focus
    ///   ComicKit.Toggle / Slider / Stepper / Bar / Bubble / Text
    /// Colors and line weights come from <see cref="ComicTheme"/>.
    /// </summary>
    public static class ComicKit
    {
        // ------------------------------------------------------------ layout

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent, float inset = 0f)
        {
            RectTransform rt = Rect(name, parent, Vector2.zero, Vector2.zero, Vector2.zero);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        /// <summary>Darker, slightly richer version of a fill, for its halftone dots.</summary>
        public static Color Shade(Color c, float dark = 0.86f)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return Color.HSVToRGB(h, Mathf.Clamp01(s + (s > 0.05f ? 0.12f : 0f)), v * dark);
        }

        // ------------------------------------------------------------ shapes & panels

        public static ComicShape Shape(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color fill,
                                       ComicShapeKind kind = ComicShapeKind.RoundRect, float line = ComicTheme.Line, Vector2? drop = null, Vector2? pivot = null)
        {
            RectTransform rt = Rect(name, parent, anchor, pos, size, pivot);
            var s = rt.gameObject.AddComponent<ComicShape>();
            s.raycastTarget = false;
            s.Kind = kind;
            s.Fill = fill;
            s.Line = line;
            s.Drop = drop ?? ComicTheme.Drop;
            return s;
        }

        public static ComicShape StretchShape(string name, Transform parent, Color fill, float inset = 0f,
                                              ComicShapeKind kind = ComicShapeKind.RoundRect, float line = ComicTheme.Line, Vector2? drop = null)
        {
            RectTransform rt = Stretch(name, parent, inset);
            var s = rt.gameObject.AddComponent<ComicShape>();
            s.raycastTarget = false;
            s.Kind = kind;
            s.Fill = fill;
            s.Line = line;
            s.Drop = drop ?? ComicTheme.Drop;
            return s;
        }

        /// <summary>Paper panel: cream fill, halftone fading in toward the bottom-right, ink outline, hard shadow.</summary>
        public static ComicShape Panel(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color? fill = null, Vector2? pivot = null)
        {
            Color f = fill ?? ComicTheme.Paper;
            ComicShape p = Shape(name, parent, anchor, pos, size, f, pivot: pivot);
            p.SetHalftone(fill.HasValue ? Shade(f) : ComicTheme.PaperDot, 15f, 0.02f, 0.36f, new Vector2(1f, -0.8f));
            return p;
        }

        /// <summary>Full-screen dim with big halftone dots growing toward the corners, behind menus. Blocks clicks.</summary>
        public static RectTransform Backdrop(string name, Transform parent, float dim = 0.55f)
        {
            RectTransform rt = Stretch(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(ComicTheme.Dim.r, ComicTheme.Dim.g, ComicTheme.Dim.b, dim);
            img.raycastTarget = true;
            for (int i = 0; i < 2; i++)
            {
                ComicShape dots = StretchShape(i == 0 ? "DotsTL" : "DotsBR", rt, Color.white, 0f, ComicShapeKind.Dots, 0f, Vector2.zero);
                dots.SetHalftone(new Color(0f, 0f, 0f, 0.32f), 26f, 0f, 0.36f, i == 0 ? new Vector2(-1f, 0.6f) : new Vector2(1f, -0.6f));
            }
            return rt;
        }

        /// <summary>Little label stuck across a panel's top-left corner (the kit's "tab").</summary>
        public static ComicShape Tab(Transform panel, string text, Color fill, Color? textColor = null, float x = 26f, float fontSize = 26f, float height = 40f)
        {
            Color tc = textColor ?? ComicTheme.White;
            bool small = height < 36f; // HUD tabs: thinner line and shadow
            TextMeshProUGUI probe = Text("Label", panel, Vector2.zero, Vector2.zero, new Vector2(400f, height), fontSize, TextAlignmentOptions.Center, tc);
            float w = Mathf.Ceil(probe.GetPreferredValues(text, 600f, 0f).x) + Mathf.Round(height * 0.85f);
            ComicShape tab = Shape("Tab", panel, new Vector2(0f, 1f), new Vector2(x, small ? 1f : 2f), new Vector2(w, height), fill,
                                   line: small ? Hud.LineThin : ComicTheme.LineSmall, drop: small ? Hud.DropThin : ComicTheme.DropSmall, pivot: new Vector2(0f, 0.5f));
            tab.Corner = small ? 4f : 5f;
            probe.transform.SetParent(tab.transform, false);
            RectTransform lr = probe.rectTransform;
            lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
            lr.offsetMin = lr.offsetMax = Vector2.zero;
            lr.anchoredPosition = new Vector2(0f, 1f);
            probe.text = text;
            if (tc.grayscale > 0.6f) probe.fontSharedMaterial = ComicTheme.StickerMaterial;
            return tab;
        }

        // ------------------------------------------------------------ text

        public static TextMeshProUGUI Text(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize,
                                           TextAlignmentOptions align, Color? color = null, bool body = false, Vector2? pivot = null)
        {
            RectTransform rt = Rect(name, parent, anchor, pos, size, pivot);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = body ? ComicTheme.Body : ComicTheme.Display;
            if (body) t.fontStyle = FontStyles.Bold;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color ?? ComicTheme.Ink;
            t.raycastTarget = false;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.margin = Vector4.zero;
            return t;
        }

        /// <summary>
        /// Sentences meant to be read (shop level lines, taglines, footers): <see cref="ComicTheme.Readable"/>
        /// (Inter SemiBold) instead of the condensed comic caps. Keep it ≥ 22 px and dark on light.
        /// </summary>
        public static TextMeshProUGUI ReadableText(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize,
                                                   TextAlignmentOptions align, Color? color = null, Vector2? pivot = null)
        {
            TextMeshProUGUI t = Text(name, parent, anchor, pos, size, fontSize, align, color, false, pivot);
            t.font = ComicTheme.Readable;
            t.fontStyle = FontStyles.Normal;
            return t;
        }

        /// <summary>Big comic lettering: colored face, ink outline, offset block shadow.</summary>
        public static TextMeshProUGUI Title(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize, Color face,
                                            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            TextMeshProUGUI t = Text(name, parent, anchor, pos, size, fontSize, align, face);
            t.fontSharedMaterial = ComicTheme.TitleMaterial;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        // ------------------------------------------------------------ controls

        public static ComicButton Button(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, Action onClick,
                                         Color? fill = null, float fontSize = 40f, bool sparks = true, bool small = false)
        {
            Color f = fill ?? ComicTheme.Yellow;
            RectTransform root = Rect(name, parent, anchor, pos, size);
            var zone = root.gameObject.AddComponent<RaycastZone>();

            var sparkList = new List<RectTransform>();
            if (sparks)
            {
                float s = Mathf.Min(74f, size.y * 0.9f);
                for (int side = 0; side < 2; side++)
                {
                    // Behind the face, poking out of its top corners.
                    ComicShape sp = Shape(side == 0 ? "SparkL" : "SparkR", root, new Vector2(side, 1f), new Vector2(side == 0 ? s * 0.1f : -s * 0.1f, s * 0.2f),
                                          new Vector2(s, s), side == 0 ? ComicTheme.Red : ComicTheme.Blue, ComicShapeKind.Burst, ComicTheme.LineSmall, ComicTheme.DropSmall);
                    sp.SetBurst(9, 0.48f, 11 + side * 7, 0.2f);
                    sp.rectTransform.localScale = Vector3.zero;
                    sparkList.Add(sp.rectTransform);
                }
            }

            ComicShape face = StretchShape("Face", root, f, 0f, ComicShapeKind.RoundRect,
                                           small ? ComicTheme.LineSmall : ComicTheme.Line, small ? ComicTheme.DropSmall : ComicTheme.Drop);
            face.Corner = small ? 7f : ComicTheme.Corner;
            face.SetHalftone(Shade(f, 0.9f), small ? 8f : 10f, 0.02f, 0.34f, new Vector2(1f, -1f));

            TextMeshProUGUI text = null;
            if (!string.IsNullOrEmpty(label))
            {
                text = Text("Label", face.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), size - new Vector2(24f, 8f), fontSize, TextAlignmentOptions.Center);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.text = label;
            }

            var b = root.gameObject.AddComponent<ComicButton>();
            b.Face = face;
            b.Label = text;
            b.Sparks = sparkList.ToArray();
            b.BaseFill = f;
            b.RestDrop = face.Drop;
            b.transition = Selectable.Transition.None;
            b.targetGraphic = zone;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            b.Refresh();
            return b;
        }

        public static ComicButton IconButton(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2[] icon, Action onClick,
                                             Color? fill = null, Vector2 iconCenter = default)
        {
            ComicButton b = Button(name, parent, anchor, pos, size, null, onClick, fill ?? ComicTheme.Yellow, 30f, false, true);
            ComicShape glyph = Shape("Icon", b.Face.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size * 0.46f, ComicTheme.Ink,
                                     ComicShapeKind.Polygon, 0f, Vector2.zero);
            glyph.SetPolygon(icon, iconCenter);
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            return b;
        }

        public static ComicToggle Toggle(string name, Transform parent, Vector2 anchor, Vector2 pos, bool value, Action<bool> onChanged)
        {
            RectTransform root = Rect(name, parent, anchor, pos, new Vector2(50f, 50f));
            ComicShape box = StretchShape("Box", root, ComicTheme.White, 0f, ComicShapeKind.RoundRect, ComicTheme.LineSmall, ComicTheme.DropSmall);
            box.Corner = 6f;
            box.raycastTarget = true;
            ComicShape check = Shape("Check", box.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f), ComicTheme.Red,
                                     ComicShapeKind.Burst, 2.5f, Vector2.zero);
            check.SetBurst(10, 0.52f, 3, 0.1f);

            var t = root.gameObject.AddComponent<ComicToggle>();
            t.targetGraphic = box;
            t.graphic = check;
            t.transition = Selectable.Transition.ColorTint;
            t.colors = Tints(ComicTheme.White, ComicTheme.YellowLight, ComicTheme.Yellow);
            t.toggleTransition = UnityEngine.UI.Toggle.ToggleTransition.Fade;
            t.SetIsOnWithoutNotify(value);
            if (onChanged != null) t.onValueChanged.AddListener(v => onChanged(v));
            return t;
        }

        public static ComicSlider Slider(string name, Transform parent, Vector2 anchor, Vector2 pos, float width, float min, float max, float value,
                                         Action<float> onChanged)
        {
            const float h = 56f, track = 26f, knob = 56f;
            RectTransform root = Rect(name, parent, anchor, pos, new Vector2(width, h));
            root.gameObject.AddComponent<RaycastZone>();

            ComicShape groove = Shape("Track", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, track), ComicTheme.White,
                                      ComicShapeKind.RoundRect, ComicTheme.LineSmall, ComicTheme.DropSmall);
            groove.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            groove.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            groove.rectTransform.sizeDelta = new Vector2(0f, track);
            groove.Corner = track * 0.5f;
            groove.SetHalftone(ComicTheme.Grey, 9f, 0.2f, 0.2f, Vector2.right);

            RectTransform fillArea = Stretch("Fill Area", groove.transform, ComicTheme.LineSmall);
            ComicShape fill = StretchShape("Fill", fillArea, ComicTheme.Blue, 0f, ComicShapeKind.RoundRect, 0f, Vector2.zero);
            fill.Corner = track * 0.5f - ComicTheme.LineSmall;
            fill.SetHalftone(ComicTheme.BlueDot, 8f, 0.05f, 0.36f, Vector2.right);

            RectTransform handleArea = Rect("Handle Area", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, knob));
            handleArea.anchorMin = new Vector2(0f, 0.5f);
            handleArea.anchorMax = new Vector2(1f, 0.5f);
            handleArea.sizeDelta = new Vector2(-14f, knob);
            ComicShape handle = Shape("Handle", handleArea, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(knob, 0f), ComicTheme.White,
                                      ComicShapeKind.Burst, ComicTheme.LineSmall, ComicTheme.DropSmall);
            handle.SetBurst(11, 0.62f, 5, 0.08f);

            var s = root.gameObject.AddComponent<ComicSlider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.transition = Selectable.Transition.ColorTint;
            s.colors = Tints(ComicTheme.Yellow, ComicTheme.Red, Color.Lerp(ComicTheme.Red, ComicTheme.Ink, 0.2f));
            s.minValue = min;
            s.maxValue = max;
            s.SetValueWithoutNotify(value);
            if (onChanged != null) s.onValueChanged.AddListener(v => onChanged(v));
            return s;
        }

        public static ComicStepper Stepper(string name, Transform parent, Vector2 anchor, Vector2 pos, float width, string[] options, int index, Action<int> onChanged)
        {
            const float h = 56f;
            RectTransform root = Rect(name, parent, anchor, pos, new Vector2(width, h));
            ComicShape box = StretchShape("Value", root, ComicTheme.White, 0f, ComicShapeKind.RoundRect, ComicTheme.LineSmall, ComicTheme.DropSmall);
            box.rectTransform.offsetMin = new Vector2(h + 12f, 0f);
            box.rectTransform.offsetMax = new Vector2(-(h + 12f), 0f);
            box.Corner = 7f;
            box.raycastTarget = true;
            TextMeshProUGUI value = Text("Text", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(width - 2f * h - 40f, h), 30f,
                                         TextAlignmentOptions.Center);
            value.textWrappingMode = TextWrappingModes.NoWrap;
            value.overflowMode = TextOverflowModes.Ellipsis;

            var st = root.gameObject.AddComponent<ComicStepper>();
            ComicButton prev = IconButton("Prev", root, new Vector2(0f, 0.5f), new Vector2(h * 0.5f, 0f), new Vector2(h, h), ArrowLeft, () => st.Step(-1),
                                          iconCenter: new Vector2(0.15f, 0f));
            ComicButton next = IconButton("Next", root, new Vector2(1f, 0.5f), new Vector2(-h * 0.5f, 0f), new Vector2(h, h), ArrowRight, () => st.Step(1),
                                          iconCenter: new Vector2(-0.15f, 0f));
            st.Prev = prev;
            st.Next = next;
            st.ValueText = value;
            st.targetGraphic = box;
            st.transition = Selectable.Transition.ColorTint;
            st.colors = Tints(ComicTheme.White, ComicTheme.YellowLight, ComicTheme.Yellow);
            st.SetOptions(options, index);
            if (onChanged != null) st.Changed += onChanged;
            return st;
        }

        public static ComicBar Bar(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color fill, Vector2? pivot = null,
                                   float line = ComicTheme.Line, Vector2? drop = null)
        {
            RectTransform root = Rect(name, parent, anchor, pos, size, pivot);
            float k = size.y < 28f ? size.y / 34f : 1f; // small (HUD) bars: halftone and corners follow the height
            ComicShape frame = StretchShape("Frame", root, ComicTheme.White, 0f, ComicShapeKind.RoundRect, line, drop ?? ComicTheme.DropSmall);
            frame.Corner = Mathf.Max(line + 1f, 8f * k);
            // No RectMask2D here: it clips in canvas space with an axis-aligned rect taken from two corners, so on a
            // tilted card (training room card, pop-in wobble, tilted slot cards) it cut the fill down to a thin band.
            // The fill fits the inner rect by construction and ComicBar.Set keeps the dotted cap inside it.
            RectTransform inner = Stretch("Inner", frame.transform, line);

            ComicShape f = StretchShape("Fill", inner, fill, 0f, ComicShapeKind.RoundRect, 0f, Vector2.zero);
            f.Corner = 3f * k;
            f.SetHalftone(Shade(fill, 0.8f), Mathf.Max(5f, 7f * k), 0.04f, 0.42f, Vector2.right);
            RectTransform fr = f.rectTransform;
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = new Vector2(0f, 1f);
            fr.offsetMin = fr.offsetMax = Vector2.zero;

            float innerH = Mathf.Max(4f, size.y - 2f * line);
            ComicShape cap = Shape("Cap", inner, new Vector2(0f, 0.5f), new Vector2(3f * k, 0f), new Vector2(40f * k, innerH), fill,
                                   ComicShapeKind.Dots, 0f, Vector2.zero, new Vector2(0f, 0.5f));
            cap.SetHalftone(fill, Mathf.Max(5f, 7f * k), 0.05f, 0.44f, Vector2.left);

            var bar = root.gameObject.AddComponent<ComicBar>();
            bar.Frame = frame;
            bar.FillShape = f;
            bar.FillRect = fr;
            bar.Cap = cap;
            bar.CapWidth = 40f * k;
            bar.CapGap = 3f * k;
            bar.Set(0f);
            return bar;
        }

        /// <summary>Speech bubble; <paramref name="scale"/> sizes text, padding, tail, outline and shadow (1 = menu size).</summary>
        public static ComicBubble Bubble(string name, Transform parent, Vector2 anchor, Vector2 topCenter, float maxTextWidth = 820f, float scale = 1f)
        {
            RectTransform root = Rect(name, parent, anchor, topCenter, new Vector2(300f, 100f));
            ComicShape shape = StretchShape("Shape", root, ComicTheme.White, 0f, ComicShapeKind.Ellipse, ComicTheme.Line * scale,
                                            scale < 1f ? Vector2.Lerp(Hud.DropThin, ComicTheme.Drop, (scale - Hud.Scale) / (1f - Hud.Scale)) : ComicTheme.Drop);
            shape.Bump = 22f * scale;
            TextMeshProUGUI text = Text("Text", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(maxTextWidth, 60f), 30f * scale, TextAlignmentOptions.Center);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            group.alpha = 0f;
            var bubble = root.gameObject.AddComponent<ComicBubble>();
            bubble.Shape = shape;
            bubble.Text = text;
            bubble.Group = group;
            bubble.MaxTextWidth = maxTextWidth;
            bubble.TopCenter = topCenter;
            bubble.Scale = scale;
            bubble.CaptionBottom = Mathf.Round(bubble.CaptionBottom * scale);
            root.gameObject.SetActive(false);
            return bubble;
        }

        /// <summary>Rounded "key chip" line (e.g. "[TAB] COLLECTION") on a white sticker, bottom-anchored.</summary>
        public static (ComicShape chip, TextMeshProUGUI text) Chip(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 pivot, float height = 48f)
        {
            ComicShape chip = Shape(name, parent, anchor, pos, new Vector2(260f, height), ComicTheme.White, ComicShapeKind.RoundRect,
                                    ComicTheme.LineSmall, ComicTheme.DropSmall, pivot);
            chip.Corner = 8f;
            TextMeshProUGUI t = Text("Text", chip.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(240f, height), 26f, TextAlignmentOptions.Center);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return (chip, t);
        }

        /// <summary>Height of a gameplay-HUD key chip (<see cref="HudChip"/>).</summary>
        public const float HudChipHeight = 48f * Hud.ChipScale;

        /// <summary>A key chip sized for the gameplay HUD (<see cref="Hud.ChipScale"/> of a menu chip, thinner line and shadow).</summary>
        public static (ComicShape chip, TextMeshProUGUI text) HudChip(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 pivot)
        {
            (ComicShape chip, TextMeshProUGUI t) = Chip(name, parent, anchor, pos, pivot, Mathf.Round(HudChipHeight));
            chip.Line = 3f;
            chip.Drop = Hud.DropThin;
            chip.Corner = 6f;
            t.fontSize = Mathf.Max(20f, Mathf.Round(26f * Hud.ChipScale)); // never below 20 px at 1080p
            return (chip, t);
        }

        /// <summary>Sets a chip's text and fits its width (call only when the text changes).</summary>
        public static void SetChip(ComicShape chip, TextMeshProUGUI t, string text)
        {
            t.text = text;
            float w = Mathf.Ceil(t.GetPreferredValues(text, 2000f, 0f).x);
            float pad = Mathf.Round(chip.rectTransform.sizeDelta.y * 0.83f); // 40 on a 48-high chip
            t.rectTransform.sizeDelta = new Vector2(w + 4f, t.rectTransform.sizeDelta.y);
            chip.rectTransform.sizeDelta = new Vector2(w + pad, chip.rectTransform.sizeDelta.y);
        }

        /// <summary>
        /// Key name in the accent color, e.g. Key("LMB") → "[LMB]" in red, named by its default keyboard / mouse label.
        /// Follows the player's rebinding and, while a gamepad is in use, gives that action's pad glyph instead
        /// (<see cref="TidyHero.Player.GameInput.Key"/>). Cached texts compare <c>GameInput.Version</c> to rebuild.
        /// </summary>
        public static string Key(string key) => TidyHero.Player.GameInput.Key(key);

        // ------------------------------------------------------------ navigation & focus

        public static ColorBlock Tints(Color normal, Color highlight, Color pressed) => new()
        {
            normalColor = normal,
            highlightedColor = highlight,
            selectedColor = highlight,
            pressedColor = pressed,
            disabledColor = ComicTheme.Grey,
            colorMultiplier = 1f,
            fadeDuration = 0.06f,
        };

        public static void HoverSelect(Selectable s)
        {
            EventSystem es = EventSystem.current;
            if (!es || !s || !s.IsInteractable() || es.currentSelectedGameObject == s.gameObject) return;
            // The hover tick comes from the widget's OnSelect (UiSound.Selected); a locked (gameplay) cursor stays silent.
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            if (locked) UiSound.Mute(true);
            try { es.SetSelectedGameObject(s.gameObject); }
            finally { if (locked) UiSound.Mute(false); }
        }

        /// <summary>Programmatic focus (menu opening, auto-focus): silent, and hovers stay silent for <see cref="UiSound.FocusQuiet"/>.</summary>
        public static void Focus(Selectable s)
        {
            EventSystem es = EventSystem.current;
            if (!es) return;
            UiSound.Quiet();
            es.SetSelectedGameObject(null);
            if (s && s.IsInteractable()) es.SetSelectedGameObject(s.gameObject);
        }

        /// <summary>Explicit up/down chain (left/right stay with the controls themselves: sliders, steppers).</summary>
        public static void LinkVertical(IList<Selectable> items, Selectable above = null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                Navigation n = items[i].navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnUp = i > 0 ? items[i - 1] : above;
                n.selectOnDown = i < items.Count - 1 ? items[i + 1] : null;
                items[i].navigation = n;
            }
        }

        public static void LinkHorizontal(IList<Selectable> items, Selectable below = null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                Navigation n = items[i].navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnLeft = i > 0 ? items[i - 1] : null;
                n.selectOnRight = i < items.Count - 1 ? items[i + 1] : null;
                n.selectOnDown = below;
                items[i].navigation = n;
            }
        }

        // ------------------------------------------------------------ icons (-1..1 space)

        public static readonly Vector2[] ArrowRight = { new(-0.55f, -0.85f), new(0.8f, 0f), new(-0.55f, 0.85f) };
        public static readonly Vector2[] ArrowLeft = { new(0.55f, 0.85f), new(-0.8f, 0f), new(0.55f, -0.85f) };

        public static Vector2[] Cross(float w = 0.24f, float l = 0.95f)
        {
            Vector2[] plus =
            {
                new(l, -w), new(l, w), new(w, w), new(w, l), new(-w, l), new(-w, w),
                new(-l, w), new(-l, -w), new(-w, -w), new(-w, -l), new(w, -l), new(w, -w),
            };
            var r = new Vector2[plus.Length];
            float c = Mathf.Cos(Mathf.PI / 4f), s = Mathf.Sin(Mathf.PI / 4f);
            for (int i = 0; i < plus.Length; i++) r[i] = new Vector2(plus[i].x * c - plus[i].y * s, plus[i].x * s + plus[i].y * c);
            return r;
        }

        public static readonly Vector2[] Crown =
        {
            new(-0.9f, -0.78f), new(0.9f, -0.78f), new(1f, 0.72f), new(0.48f, 0.2f),
            new(0f, 0.92f), new(-0.48f, 0.2f), new(-1f, 0.72f),
        };
        public static readonly Vector2 CrownCenter = new(0f, -0.62f);
    }
}
