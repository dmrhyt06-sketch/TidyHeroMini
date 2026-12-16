using System;
using System.Collections;
using TidyHero.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>Small unscaled-time tweens for the comic UI (menus keep animating while the game is paused).</summary>
    public static class UiAnim
    {
        public static float EaseOutBack(float x, float s = 2.1f)
        {
            float p = x - 1f;
            return 1f + (s + 1f) * p * p * p + s * p * p;
        }

        /// <summary>Scale up from <paramref name="from"/> with a little overshoot, fading in.</summary>
        public static IEnumerator PopIn(Transform t, CanvasGroup g, float duration = 0.22f, float from = 0.6f)
        {
            for (float e = 0f; e < duration; e += Time.unscaledDeltaTime)
            {
                float k = e / duration;
                t.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1f, EaseOutBack(k));
                if (g) g.alpha = Mathf.Clamp01(k * 4f);
                yield return null;
            }
            t.localScale = Vector3.one;
            if (g) g.alpha = 1f;
        }

        /// <summary>Quick shrink and fade.</summary>
        public static IEnumerator PopOut(Transform t, CanvasGroup g, float duration = 0.14f)
        {
            float a = g ? g.alpha : 1f;
            for (float e = 0f; e < duration; e += Time.unscaledDeltaTime)
            {
                float k = e / duration;
                t.localScale = Vector3.one * Mathf.Lerp(1f, 0.88f, k);
                if (g) g.alpha = a * (1f - k);
                yield return null;
            }
            if (g) g.alpha = 0f;
        }

        /// <summary>Mirror of <see cref="EaseOutBack"/>: pulls back a little first, then accelerates away.</summary>
        public static float EaseInBack(float x, float s = 2.1f) => (s + 1f) * x * x * x - s * x * x;

        /// <summary>
        /// The pop-in played backwards: a small swell (overshoot), then a fast shrink to nothing while fading
        /// in the last part. Starts from the current scale, so it can interrupt a pop-in cleanly.
        /// </summary>
        public static IEnumerator PopOutBack(Transform t, CanvasGroup g, float duration = 0.22f)
        {
            float from = t.localScale.x;
            float a = g ? g.alpha : 1f;
            for (float e = 0f; e < duration; e += Time.unscaledDeltaTime)
            {
                float k = e / duration;
                t.localScale = Vector3.one * Mathf.Max(0f, from * (1f - EaseInBack(k)));
                if (g) g.alpha = a * (1f - Mathf.Clamp01((k - 0.45f) / 0.55f));
                yield return null;
            }
            t.localScale = Vector3.zero;
            if (g) g.alpha = 0f;
        }

        public static IEnumerator Wait(float seconds)
        {
            for (float e = 0f; e < seconds; e += Time.unscaledDeltaTime) yield return null;
        }
    }

    /// <summary>
    /// The UI sound family (one place for every comic widget), routed through the "Effects" volume, 2D, unscaled
    /// time (menus run at timeScale 0). Hover and keyboard/gamepad focus moves both arrive through the widgets'
    /// <c>OnSelect</c> (a pointer hover selects, <see cref="ComicKit.HoverSelect"/>), so one hover = one tick.
    /// Silent: programmatic focus (<see cref="ComicKit.Focus"/> opens a quiet window), disabled widgets, the widget
    /// already selected, a press selecting it, a locked cursor, and anything within <see cref="HoverGap"/> of the last tick.
    /// </summary>
    public static class UiSound
    {
        public const float HoverVolume = 0.35f, SliderVolume = 0.25f, ClickVolume = 0.7f;
        /// <summary>Minimum time between two ticks (sweeping across a list never machine-guns).</summary>
        public const float HoverGap = 0.045f, SliderGap = 0.06f;
        /// <summary>After a programmatic focus (a menu opening, auto-focus) hovers stay silent this long.</summary>
        public const float FocusQuiet = 0.15f;

        static AudioSource source;
        static AudioClip click;
        static readonly AudioClip[] ticks = new AudioClip[4];
        static float lastHover, lastSlider, quietUntil;
        static int lastVariant, lastClickFrame, muted;
        static uint rng = 2463534242u;

        // Test hooks (counters since the scene's Play started).
        public static int Hovers, SliderTicks, Clicks, SkippedQuiet, SkippedRate, SkippedMuted, SkippedDisabled, SkippedPress;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lastHover = lastSlider = quietUntil = -10f;
            lastVariant = -1;
            lastClickFrame = -1;
            muted = 0;
            Hovers = SliderTicks = Clicks = SkippedQuiet = SkippedRate = SkippedMuted = SkippedDisabled = SkippedPress = 0;
        }

        static AudioSource Source
        {
            get
            {
                if (source) return source;
                var go = new GameObject("UI Sound") { hideFlags = HideFlags.HideInHierarchy };
                UnityEngine.Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                TidyHero.Audio.GameAudio.Route(source, TidyHero.Audio.GameAudio.Bus.Sfx);
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
                source.priority = 64;
                return source;
            }
        }

        /// <summary>Makes the source and the clips once (tiny clips: ~3k / 9k samples, &lt; 1 ms). Called by <see cref="UiKit.EnsureEventSystem"/>.</summary>
        public static void Prepare()
        {
            _ = Source;
            if (!click) click = ProceduralAudio.UiClick();
            for (int i = 0; i < ticks.Length; i++)
                if (!ticks[i]) ticks[i] = ProceduralAudio.UiTick(i);
        }

        /// <summary>Hovers stay silent for <paramref name="seconds"/> (programmatic focus, menus opening).</summary>
        public static void Quiet(float seconds = FocusQuiet) => quietUntil = Mathf.Max(quietUntil, Time.unscaledTime + seconds);

        /// <summary>While > 0 every select is silent (<see cref="ComicKit.HoverSelect"/> with a locked cursor).</summary>
        public static void Mute(bool on) => muted = Mathf.Max(0, muted + (on ? 1 : -1));

        public static void Click()
        {
            if (Time.frameCount == lastClickFrame) return; // e.g. a stepper arrow: button click + the step in one frame
            lastClickFrame = Time.frameCount;
            Prepare();
            Source.PlayOneShot(click, ClickVolume * GameAudio.Effects);
            Clicks++;
        }

        /// <summary>A comic widget was selected (pointer hover or keyboard/gamepad move). Plays the hover tick when it should.</summary>
        public static void Selected(Selectable s, BaseEventData e)
        {
            if (e is PointerEventData) { SkippedPress++; return; }        // a press selected it: the click sound covers it
            if (!s || !s.IsInteractable()) { SkippedDisabled++; return; }
            if (muted > 0) { SkippedMuted++; return; }
            if (Time.unscaledTime < quietUntil) { SkippedQuiet++; return; }
            Hover();
        }

        /// <summary>The soft hover tick (rate limited, one of 4 pitches, never the same one twice in a row).</summary>
        public static void Hover()
        {
            float now = Time.unscaledTime;
            if (now - lastHover < HoverGap) { SkippedRate++; return; }
            lastHover = now;
            Play(NextVariant(), HoverVolume);
            Hovers++;
        }

        /// <summary>Slider moved by the user: the tick's pitch follows the value (low = left).</summary>
        public static void SliderTick(float normalized)
        {
            float now = Time.unscaledTime;
            if (now - lastSlider < SliderGap) { SkippedRate++; return; }
            lastSlider = now;
            Play(Mathf.Clamp(Mathf.RoundToInt(normalized * (ticks.Length - 1)), 0, ticks.Length - 1), SliderVolume);
            SliderTicks++;
        }

        static void Play(int variant, float volume)
        {
            Prepare();
            Source.PlayOneShot(ticks[variant], volume * GameAudio.Effects);
        }

        static int NextVariant()
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            int v = lastVariant < 0 ? (int)(rng % 4u) : (lastVariant + 1 + (int)(rng % 3u)) % 4;
            lastVariant = v;
            return v;
        }
    }

    /// <summary>Invisible graphic that only catches pointer raycasts (no mesh, no overdraw).</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class RaycastZone : Graphic
    {
        protected override void OnPopulateMesh(VertexHelper vh) => vh.Clear();
    }

    /// <summary>
    /// Comic button: a <see cref="ComicShape"/> face that lifts and lightens on hover/focus (two red
    /// starbursts pop out at its ends), sinks onto its shadow when pressed. Hover also selects, so mouse and
    /// keyboard focus are always the same single button.
    /// </summary>
    public class ComicButton : Button
    {
        public ComicShape Face;
        public TextMeshProUGUI Label;
        public RectTransform[] Sparks = Array.Empty<RectTransform>();
        public Color BaseFill = ComicTheme.Yellow;
        public Vector2 RestDrop = ComicTheme.Drop;
        /// <summary>Label color in the normal, hover and pressed states.</summary>
        public Color LabelColor = ComicTheme.Ink;
        /// <summary>Toggle-like "selected tab" look (stays lifted and white-hot).</summary>
        public bool Active;

        bool sparksOn;
        Coroutine sparkCo;

        public override void OnPointerEnter(PointerEventData e)
        {
            base.OnPointerEnter(e);
            ComicKit.HoverSelect(this);
        }

        public override void OnSelect(BaseEventData e)
        {
            base.OnSelect(e);
            UiSound.Selected(this, e);
        }

        public override void OnPointerClick(PointerEventData e)
        {
            if (IsInteractable() && e.button == PointerEventData.InputButton.Left) UiSound.Click();
            base.OnPointerClick(e);
        }

        public override void OnSubmit(BaseEventData e)
        {
            if (IsInteractable()) UiSound.Click();
            base.OnSubmit(e);
        }

        public void Refresh() => DoStateTransition(currentSelectionState, true);

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (!Face) { base.DoStateTransition(state, instant); return; }
            Color fill = BaseFill;
            Vector2 shift = Vector2.zero, drop = RestDrop;
            Color text = LabelColor;
            bool sparks = false;
            Vector2 lift = RestDrop.magnitude > 5f ? new Vector2(-2f, 3f) : new Vector2(-1f, 2f);
            switch (state)
            {
                case SelectionState.Highlighted:
                case SelectionState.Selected:
                    fill = Color.Lerp(fill, Color.white, 0.32f);
                    shift = lift;
                    drop = RestDrop - lift;
                    sparks = Sparks.Length > 0;
                    break;
                case SelectionState.Pressed:
                    fill = Color.Lerp(fill, ComicTheme.Ink, 0.08f);
                    shift = RestDrop * 0.7f;
                    drop = RestDrop * 0.3f;
                    sparks = Sparks.Length > 0;
                    break;
                case SelectionState.Disabled:
                    fill = ComicTheme.Grey;
                    text = ComicTheme.GreyDark;
                    break;
            }
            if (Active && state == SelectionState.Normal) { shift = lift; drop = RestDrop - lift; }
            Face.Fill = fill;
            Face.Drop = drop;
            Face.rectTransform.anchoredPosition = shift;
            if (Label) Label.color = text;
            SetSparks(sparks, instant);
        }

        void SetSparks(bool on, bool instant)
        {
            if (on == sparksOn && !instant) return;
            sparksOn = on;
            if (sparkCo != null) { StopCoroutine(sparkCo); sparkCo = null; }
            if (!on || instant || !isActiveAndEnabled)
            {
                foreach (RectTransform s in Sparks) if (s) s.localScale = on ? Vector3.one : Vector3.zero;
                return;
            }
            sparkCo = StartCoroutine(PopSparks());
        }

        IEnumerator PopSparks()
        {
            const float d = 0.2f;
            for (float e = 0f; e < d; e += Time.unscaledDeltaTime)
            {
                float k = UiAnim.EaseOutBack(e / d, 2.6f);
                for (int i = 0; i < Sparks.Length; i++)
                {
                    Sparks[i].localScale = Vector3.one * Mathf.Max(0f, k);
                    Sparks[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? 25f : -25f) * (1f - e / d));
                }
                yield return null;
            }
            foreach (RectTransform s in Sparks) { s.localScale = Vector3.one; s.localRotation = Quaternion.identity; }
            sparkCo = null;
        }
    }

    /// <summary>Outlined checkbox; a red starburst marks "on". Hover selects.</summary>
    public class ComicToggle : Toggle
    {
        public override void OnPointerEnter(PointerEventData e)
        {
            base.OnPointerEnter(e);
            ComicKit.HoverSelect(this);
        }

        public override void OnSelect(BaseEventData e)
        {
            base.OnSelect(e);
            UiSound.Selected(this, e);
        }

        public override void OnPointerClick(PointerEventData e)
        {
            if (IsInteractable() && e.button == PointerEventData.InputButton.Left) UiSound.Click();
            base.OnPointerClick(e);
        }

        public override void OnSubmit(BaseEventData e)
        {
            if (IsInteractable()) UiSound.Click();
            base.OnSubmit(e);
        }
    }

    /// <summary>Outlined track with a halftone groove, colored fill and a starburst handle. Hover selects.</summary>
    public class ComicSlider : Slider
    {
        public override void OnPointerEnter(PointerEventData e)
        {
            base.OnPointerEnter(e);
            ComicKit.HoverSelect(this);
        }

        // Only the user's own moves tick (code that sets the value stays silent), and only when the value crosses
        // into another tenth of the range (one keyboard step = one tick; a drag ticks like a notched dial).
        int notch = -1;

        void Ticked(float before)
        {
            if (value == before) return;
            int n = Mathf.Clamp(Mathf.FloorToInt(normalizedValue * 10f + 0.001f), 0, 10);
            if (n == notch) return;
            notch = n;
            UiSound.SliderTick(normalizedValue);
        }

        public override void OnMove(AxisEventData e)
        {
            float v = value;
            base.OnMove(e);
            notch = -1; // every keyboard step ticks
            Ticked(v);
        }

        public override void OnPointerDown(PointerEventData e)
        {
            float v = value;
            notch = Mathf.Clamp(Mathf.FloorToInt(normalizedValue * 10f + 0.001f), 0, 10);
            base.OnPointerDown(e);
            Ticked(v);
        }

        public override void OnDrag(PointerEventData e)
        {
            float v = value;
            base.OnDrag(e);
            Ticked(v);
        }

        public override void OnSelect(BaseEventData e)
        {
            base.OnSelect(e);
            UiSound.Selected(this, e);
        }
    }

    /// <summary>
    /// "◀ VALUE ▶" option picker. Left/Right (keyboard) or the arrow buttons step through the options;
    /// Up/Down navigate as usual.
    /// </summary>
    public class ComicStepper : Selectable
    {
        public TextMeshProUGUI ValueText;
        public ComicButton Prev, Next;
        public string[] Options = Array.Empty<string>();
        public event Action<int> Changed;

        public int Index { get; private set; }

        public void SetOptions(string[] options, int index)
        {
            Options = options ?? Array.Empty<string>();
            SetIndex(index, false);
        }

        public void SetIndex(int index, bool notify)
        {
            Index = Options.Length == 0 ? 0 : Mathf.Clamp(index, 0, Options.Length - 1);
            if (ValueText) ValueText.text = Options.Length == 0 ? "—" : Options[Index];
            if (Prev) Prev.interactable = Index > 0;
            if (Next) Next.interactable = Index < Options.Length - 1;
            if (notify) Changed?.Invoke(Index);
        }

        public void Step(int dir)
        {
            int next = Mathf.Clamp(Index + dir, 0, Mathf.Max(0, Options.Length - 1));
            if (next == Index) return;
            UiSound.Click();
            SetIndex(next, true);
        }

        public override void OnMove(AxisEventData e)
        {
            if (e.moveDir == MoveDirection.Left) { Step(-1); e.Use(); return; }
            if (e.moveDir == MoveDirection.Right) { Step(1); e.Use(); return; }
            base.OnMove(e);
        }

        public override void OnPointerEnter(PointerEventData e)
        {
            base.OnPointerEnter(e);
            ComicKit.HoverSelect(this);
        }

        public override void OnSelect(BaseEventData e)
        {
            base.OnSelect(e);
            UiSound.Selected(this, e);
        }
    }

    /// <summary>
    /// Progress bar: thick ink frame, colored fill with halftone, and a dotted "speed" cap trailing the
    /// fill's end. <see cref="Set"/> only touches the layout when the value really changes.
    /// </summary>
    public class ComicBar : MonoBehaviour
    {
        public ComicShape Frame, FillShape, Cap;
        public RectTransform FillRect;
        /// <summary>Full width of the dotted cap and its gap after the fill's end (set by <see cref="ComicKit.Bar"/>).</summary>
        public float CapWidth = 40f, CapGap = 3f;
        float value = -1f;

        public float Value => value;

        public void Set(float v)
        {
            v = Mathf.Clamp01(v);
            if (Mathf.Abs(v - value) < 0.0005f) return;
            value = v;
            FillRect.anchorMax = new Vector2(v, 1f);
            FillRect.gameObject.SetActive(v > 0.001f);
            RectTransform cap = Cap.rectTransform;
            cap.anchorMin = cap.anchorMax = new Vector2(v, 0.5f);
            // The bar has no mask (masks break on tilted cards): shrink the cap so it ends at the inner edge.
            float room = (1f - v) * ((RectTransform)FillRect.parent).rect.width - CapGap;
            float w = Mathf.Min(CapWidth, room);
            cap.sizeDelta = new Vector2(Mathf.Max(0f, w), cap.sizeDelta.y);
            Cap.gameObject.SetActive(v > 0.001f && w >= 6f);
        }

        public void SetColor(Color fill, Color dots)
        {
            FillShape.Fill = fill;
            FillShape.Dots = dots;
            Cap.Dots = fill;
        }
    }

    /// <summary>
    /// Comic speech bubble that sizes itself around its text: oval with a tail (speech), cloud with
    /// thought circles (thought), a yellow narration box (caption) or a spiky burst (shout).
    /// </summary>
    public class ComicBubble : MonoBehaviour
    {
        public enum Style { Speech, Thought, Caption, Shout }

        public ComicShape Shape;
        public TextMeshProUGUI Text;
        public CanvasGroup Group;
        public float MaxTextWidth = 820f;
        /// <summary>Where the bubble's top edge hangs (anchored position of its top center).</summary>
        public Vector2 TopCenter;
        /// <summary>Captions: distance of their bottom edge from the bottom of the screen.</summary>
        public float CaptionBottom = 150f;
        /// <summary>Size of text, padding and tail (the HUD's messages use <see cref="Hud.MessageScale"/>).</summary>
        public float Scale = 1f;

        Coroutine co;
        public bool Visible { get; private set; }

        public void Show(string message, Style style, float seconds)
        {
            gameObject.SetActive(true);
            Layout(message, style);
            if (co != null) StopCoroutine(co);
            co = StartCoroutine(Run(seconds));
        }

        public void Hide()
        {
            if (!Visible) return;
            if (co != null) StopCoroutine(co);
            co = StartCoroutine(Out());
        }

        public void Layout(string message, Style style)
        {
            Text.text = message;
            float k = Scale;
            Text.fontSize = (style == Style.Caption ? 32f : 30f) * k;
            Vector2 t = Text.GetPreferredValues(message, MaxTextWidth, 0f);
            t.x = Mathf.Min(Mathf.Ceil(t.x) + 2f, MaxTextWidth);
            t.y = Mathf.Ceil(t.y);
            float line = Shape.Line;
            Vector2 size;
            Shape.ClearTail();
            Shape.Dots = new Color(0, 0, 0, 0);
            switch (style)
            {
                case Style.Thought:
                {
                    float a = t.x * 0.5f * 1.12f + 30f * k;
                    float b = t.y * 0.5f / Mathf.Sqrt(Mathf.Max(0.15f, 1f - Sq(t.x * 0.5f / a))) + 18f * k;
                    size = new Vector2(a, b) * 2f + Vector2.one * (Shape.Bump + line * 2f);
                    Shape.Kind = ComicShapeKind.Cloud;
                    Shape.Fill = ComicTheme.White;
                    Shape.Corner = ComicTheme.Corner * k;
                    Shape.SetTail(new Vector2(0.24f, 0f), new Vector2(-46f, -52f) * k, 34f * k, true);
                    break;
                }
                case Style.Caption:
                    size = t + new Vector2(64f, 34f) * k + Vector2.one * line * 2f;
                    Shape.Kind = ComicShapeKind.RoundRect;
                    Shape.Fill = ComicTheme.Yellow;
                    Shape.Corner = 5f * k;
                    Shape.SetHalftone(ComicTheme.YellowDot, 11f * k, 0.04f, 0.34f, new Vector2(1f, -0.4f));
                    break;
                case Style.Shout:
                {
                    float a = (t.x * 0.5f + 40f * k) / 0.74f, b = (t.y * 0.5f + 26f * k) / 0.74f;
                    size = new Vector2(a, b) * 2f;
                    Shape.Kind = ComicShapeKind.Burst;
                    Shape.Fill = ComicTheme.Yellow;
                    Shape.SetBurst(20, 0.8f, UnityEngine.Random.Range(1, 9999), 0.12f);
                    Shape.SetHalftone(ComicTheme.YellowDot, 12f * k, 0.04f, 0.36f, new Vector2(1f, -1f));
                    break;
                }
                default:
                {
                    float a = t.x * 0.5f * 1.1f + 26f * k;
                    float b = t.y * 0.5f / Mathf.Sqrt(Mathf.Max(0.15f, 1f - Sq(t.x * 0.5f / a))) + 14f * k;
                    size = new Vector2(a, b) * 2f + Vector2.one * line * 2f;
                    Shape.Kind = ComicShapeKind.Ellipse;
                    Shape.Fill = ComicTheme.White;
                    Shape.SetTail(new Vector2(0.27f, 0f), new Vector2(-34f, -38f) * k, 52f * k);
                    break;
                }
            }
            size = new Vector2(Mathf.Ceil(size.x), Mathf.Ceil(size.y));
            var rt = (RectTransform)transform;
            rt.sizeDelta = size;
            if (style == Style.Caption)
            {
                // Narration sits in the lower third, like a subtitle (keeps the top of the view free).
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, CaptionBottom + size.y * 0.5f);
            }
            else
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.anchoredPosition = TopCenter - new Vector2(0f, size.y * 0.5f);
            }
            Text.rectTransform.sizeDelta = t + new Vector2(4f, 4f);
        }

        static float Sq(float x) => x * x;

        IEnumerator Run(float seconds)
        {
            Visible = true;
            gameObject.SetActive(true);
            yield return UiAnim.PopIn(transform, Group, 0.2f, 0.7f);
            yield return UiAnim.Wait(seconds);
            yield return UiAnim.PopOut(transform, Group, 0.16f);
            Visible = false;
            gameObject.SetActive(false);
            co = null;
        }

        IEnumerator Out()
        {
            yield return UiAnim.PopOut(transform, Group, 0.12f);
            Visible = false;
            gameObject.SetActive(false);
            co = null;
        }
    }
}
