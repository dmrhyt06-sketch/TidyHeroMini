using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// Pop-art "PERFECT! / NICE!" burst in the world, right above an item that was just put away.
    /// Bursts are vector shapes (triangle meshes, no textures): stacked spiky stars and puffy clouds
    /// with ink outlines and halftone dots, regenerated with new random spikes for every pop.
    /// Five styles, each with its own lettering; it faces the camera and draws on top of shelves.
    /// </summary>
    public class ComicPopFx : MonoBehaviour
    {
        static readonly string[] Words = { "PERFECT!", "NICE!", "GREAT!", "SUPER!", "AWESOME!", "WOW!", "NEAT!", "COOL!", "BRAVO!", "YES!" };

        static readonly Color Ink = new(0.09f, 0.08f, 0.2f);
        static readonly Color Black = new(0.05f, 0.04f, 0.07f);
        static readonly Color Clear = new(0, 0, 0, 0);

        /// <summary>One shape: a spiky star or a puffy cloud, with optional per-spike colors, halftone dots and an ink rim.</summary>
        class Layer
        {
            public bool cloud, jagged;
            public int count;                 // spikes, or cloud bumps
            public float inner, min, max;     // star: valley radius, spike length range; cloud: base radius in 'inner', bump size in 'max'
            public float sharp = 2f;
            public Color[] fill;
            public Color dot = Clear;
            public Color ink = Ink;
            public float inkPx = 6f;
        }

        static Layer Star(int spikes, float inner, float min, float max, float sharp, Color[] fill, Color ink, float inkPx, Color dot = default, bool jagged = false) =>
            new() { count = spikes, inner = inner, min = min, max = max, sharp = sharp, fill = fill, ink = ink, inkPx = inkPx, dot = dot, jagged = jagged };

        static Layer Cloud(int bumps, float radius, float bump, Color fill, Color ink, float inkPx, Color dot = default) =>
            new() { cloud = true, count = bumps, inner = radius, max = bump, fill = new[] { fill }, ink = ink, inkPx = inkPx, dot = dot };

        class Style
        {
            public string name;
            public Layer[] layers;            // back to front
            public Vector2 stretch = new(1.18f, 0.9f);
            public Color face = Color.white, faceDot = Clear, outline = Ink, underlay;
            public float outlineW = 0.42f, underlayOffset = 0.85f;
        }

        static Style[] Styles()
        {
            Color c(float r, float g, float b) => new(r, g, b);
            return new[]
            {
                // Classic: red/yellow/teal spikes behind a cream cloud with blue halftone.
                new Style
                {
                    name = "classic",
                    layers = new[]
                    {
                        Star(13, 0.44f, 0.84f, 1f, 2.2f, new[] { c(0.93f, 0.17f, 0.4f), c(1f, 0.9f, 0.18f), c(0.93f, 0.17f, 0.4f), c(0.16f, 0.62f, 0.76f) }, Ink, 5f),
                        Cloud(11, 0.5f, 0.09f, c(0.98f, 0.95f, 0.86f), Ink, 8f, c(0.2f, 0.42f, 0.74f)),
                    },
                    face = Color.white, outline = Ink, underlay = c(0.16f, 0.62f, 0.76f),
                },
                // BANG: blue dotted outer burst, cyan cloud with white dots, yellow star with a fat red rim, magenta letters.
                new Style
                {
                    name = "bang",
                    layers = new[]
                    {
                        Star(17, 0.62f, 0.86f, 1f, 1.3f, new[] { c(0.2f, 0.42f, 0.86f) }, Black, 6f, c(0.45f, 0.7f, 1f)),
                        Cloud(10, 0.5f, 0.1f, c(0.3f, 0.84f, 0.95f), Black, 7f, Color.white),
                        Star(12, 0.34f, 0.62f, 0.78f, 1.5f, new[] { c(1f, 0.88f, 0.12f) }, c(0.9f, 0.12f, 0.16f), 10f, c(1f, 1f, 0.9f)),
                    },
                    face = c(0.96f, 0.22f, 0.66f), outline = Black, underlay = Black, underlayOffset = 1f,
                },
                // POP: red/blue ray burst, white cloud with blue dots, orange/white spikes, purple puff, yellow polka letters.
                new Style
                {
                    name = "pop",
                    layers = new[]
                    {
                        Star(22, 0.5f, 0.86f, 1f, 3.2f, new[] { c(0.92f, 0.16f, 0.2f), c(0.16f, 0.36f, 0.88f) }, Black, 4f),
                        Cloud(11, 0.48f, 0.09f, Color.white, Black, 7f, c(0.5f, 0.68f, 1f)),
                        Star(16, 0.3f, 0.6f, 0.74f, 2.6f, new[] { c(1f, 0.55f, 0.08f), Color.white }, Black, 4f),
                        Cloud(8, 0.24f, 0.05f, c(0.52f, 0.2f, 0.78f), Black, 5f, c(0.68f, 0.42f, 0.92f)),
                    },
                    face = Color.white, faceDot = c(1f, 0.5f, 0.1f), outline = Black, underlay = Black, underlayOffset = 1f,
                },
                // ZAP: jagged purple lightning burst around a jagged yellow one, lime letters on a hot-pink shadow.
                new Style
                {
                    name = "zap",
                    layers = new[]
                    {
                        Star(11, 0.55f, 0.8f, 1f, 1f, new[] { c(0.3f, 0.1f, 0.5f) }, c(0.98f, 0.45f, 0.1f), 6f, c(0.45f, 0.22f, 0.66f), jagged: true),
                        Star(8, 0.3f, 0.55f, 0.88f, 1f, new[] { c(1f, 0.93f, 0.2f) }, c(0.98f, 0.45f, 0.1f), 8f, c(0.75f, 1f, 0.3f), jagged: true),
                    },
                    face = c(0.62f, 1f, 0.26f), outline = c(0.22f, 0.05f, 0.38f), underlay = c(1f, 0.25f, 0.6f), outlineW = 0.45f,
                },
                // Sunset: big pink puff with orange dots, mint spikes, white cloud with pink dots, turquoise letters.
                new Style
                {
                    name = "sunset",
                    layers = new[]
                    {
                        Cloud(9, 0.74f, 0.14f, c(1f, 0.42f, 0.6f), Ink, 7f, c(1f, 0.62f, 0.3f)),
                        Star(12, 0.42f, 0.7f, 0.84f, 2f, new[] { c(0.45f, 0.95f, 0.76f), c(0.3f, 0.82f, 0.9f) }, Ink, 5f),
                        Cloud(10, 0.45f, 0.08f, Color.white, Ink, 8f, c(1f, 0.62f, 0.76f)),
                    },
                    face = c(0.16f, 0.86f, 0.88f), outline = Ink, underlay = c(1f, 0.84f, 0.2f),
                },

                // ---- Hero-power styles (only used on request, never picked at random) ----

                // VINE (Grove): leafy green puff over lime spikes, cream letters on a deep green shadow.
                new Style
                {
                    name = "vine",
                    layers = new[]
                    {
                        Star(14, 0.5f, 0.8f, 1f, 2f, new[] { c(0.27f, 0.68f, 0.33f), c(0.6f, 0.8f, 0.25f) }, Ink, 5f),
                        Cloud(9, 0.5f, 0.11f, c(0.85f, 0.95f, 0.62f), Ink, 7f, c(0.45f, 0.75f, 0.35f)),
                    },
                    face = c(1f, 0.97f, 0.86f), outline = Ink, underlay = c(0.13f, 0.42f, 0.2f),
                },
                // BOLT (Spark): jagged yellow lightning burst on a navy one, white letters, yellow block shadow.
                new Style
                {
                    name = "bolt",
                    layers = new[]
                    {
                        Star(10, 0.55f, 0.82f, 1f, 1f, new[] { c(0.17f, 0.22f, 0.45f) }, Black, 6f, c(0.3f, 0.38f, 0.66f), jagged: true),
                        Star(8, 0.32f, 0.58f, 0.86f, 1f, new[] { c(0.94f, 0.78f, 0.24f) }, Ink, 7f, c(1f, 0.93f, 0.6f), jagged: true),
                    },
                    face = Color.white, outline = Ink, underlay = c(0.94f, 0.55f, 0.16f), outlineW = 0.45f,
                },
                // DOG (Freckles): teal burst around a cream cloud, white letters.
                new Style
                {
                    name = "dog",
                    layers = new[]
                    {
                        Star(11, 0.58f, 0.82f, 1f, 1.7f, new[] { c(0.169f, 0.659f, 0.627f), c(0.36f, 0.78f, 0.72f) }, Ink, 6f, c(0.72f, 0.93f, 0.88f)),
                        Cloud(9, 0.5f, 0.1f, c(0.98f, 0.94f, 0.82f), Ink, 7f, c(0.98f, 0.72f, 0.74f)),
                    },
                    face = Color.white, outline = Ink, underlay = c(0.11f, 0.5f, 0.49f),
                },
                // VISION (Super Vision X-ray): card-blue burst with pale sky dots around a pale sky cloud, white letters on navy.
                new Style
                {
                    name = "vision",
                    layers = new[]
                    {
                        Star(14, 0.56f, 0.82f, 1f, 1.4f, new[] { c(0.227f, 0.557f, 0.902f), c(0.4f, 0.68f, 0.95f) }, Ink, 6f, c(0.8f, 0.91f, 1f)),
                        Cloud(9, 0.5f, 0.1f, c(0.8f, 0.91f, 1f), Ink, 7f, c(0.55f, 0.75f, 0.98f)),
                    },
                    face = Color.white, outline = Ink, underlay = c(0.16f, 0.24f, 0.5f),
                },
            };
        }

        /// <summary>Styles a random pop picks from (the hero-power ones after these are only used on request).</summary>
        const int RandomStyles = 5;
        public const int StyleVine = 5, StyleBolt = 6, StyleDog = 7, StyleVision = 8;

        const int Pool = 5;
        const float CanvasPixels = 512f;
        const float Radius = CanvasPixels * 0.5f;

        Style[] styles;
        readonly List<Material> wordMats = new();
        readonly List<(Canvas canvas, BurstGraphic bg, TextMeshProUGUI word, CanvasGroup group)> pool = new();
        readonly List<Coroutine> running = new();
        readonly List<Vector3> anchors = new();
        /// <summary>Freckles' paw badge per pooled pop (shown only on his placements).</summary>
        readonly List<RectTransform> badges = new();
        Camera cam;
        int next, lastWord = -1, lastStyle = -1;
        Material bgMat;

        public int StyleCount => styles?.Length ?? 0;

        public void Init(RectTransform unusedScreenRoot, Font comicFont, Shader onTop = null, Shader wordOverlay = null)
        {
            this.comicFont = comicFont;
            onTopShader = onTop ? onTop : Shader.Find("TidyHero/UIOnTop");
            wordOverlayShader = wordOverlay ? wordOverlay : Shader.Find("TextMeshPro/Distance Field Overlay");

            // Always on top: world UI normally hides behind shelves; we want the burst readable.
            bgMat = new Material(onTopShader ? onTopShader : Shader.Find("UI/Default"));

            TMP_FontAsset font = ComicFont();
            for (int i = 0; i < Pool; i++) { pool.Add(MakeInstance(font)); running.Add(null); anchors.Add(Vector3.zero); badges.Add(MakeDogBadge(pool[i].Item1.transform)); }

            styles = Styles();
            foreach (Style s in styles) wordMats.Add(WordMaterial(font, s));
        }

        Font comicFont;
        Shader onTopShader, wordOverlayShader;

        /// <summary>
        /// Bangers (SIL OFL, shipped in Assets/_TidyHero/Fonts) as a dynamic TMP font; falls back to a bold
        /// OS font (Impact) and finally TMP's default.
        /// </summary>
        TMP_FontAsset ComicFont()
        {
            if (comicFont)
            {
                TMP_FontAsset bangers = TMP_FontAsset.CreateFontAsset(comicFont, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
                if (bangers) return bangers;
            }
            foreach (string family in new[] { "Impact", "Arial Black", "Arial" })
            {
                try
                {
                    TMP_FontAsset f = TMP_FontAsset.CreateFontAsset(family, "Regular", 90);
                    if (f) return f;
                }
                catch { /* not installed */ }
            }
            return TMP_Settings.defaultFontAsset;
        }

        Material WordMaterial(TMP_FontAsset font, Style s)
        {
            var m = new Material(font ? font.material : TMP_Settings.defaultFontAsset.material);
            // TMP's overlay variant draws over the scene (ZTest Always), like the burst behind it.
            if (wordOverlayShader) m.shader = wordOverlayShader;
            m.SetColor(ShaderUtilities.ID_FaceColor, s.face);
            if (s.faceDot.a > 0f)
            {
                // Polka-dot letters: the face texture is tinted by the face color (white keeps it as painted).
                m.SetTexture(ShaderUtilities.ID_FaceTex, PolkaTexture(new Color(1f, 0.9f, 0.16f), s.faceDot));
                m.SetTextureScale(ShaderUtilities.ID_FaceTex, new Vector2(2.2f, 2.2f));
            }
            m.SetColor(ShaderUtilities.ID_OutlineColor, s.outline);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, s.outlineW);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.25f);
            // Offset "3D block" shadow, like printed comic lettering.
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, s.underlay);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, s.underlayOffset);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -s.underlayOffset);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.6f);
            m.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            return m;
        }

        /// <summary>Pops above a world position (the visual center of the item that was just placed).</summary>
        /// <summary>Style indices for callers that want a specific look (hero powers).</summary>
        public const int StyleClassic = 0, StyleBang = 1, StylePop = 2, StyleZap = 3, StyleSunset = 4;

        public void Pop(Vector3 world, Camera viewCamera, int forceStyle = -1, string word = null, float lift = 0.2f, bool dogBadge = false)
        {
            if (!viewCamera || pool.Count == 0) return;
            cam = viewCamera;
            int slot = next; next = (next + 1) % pool.Count;
            if (running[slot] != null) StopCoroutine(running[slot]);
            var inst = pool[slot];

            int b = forceStyle;
            if (b < 0 || b >= styles.Length)
            {
                int n = Mathf.Min(RandomStyles, styles.Length);
                do b = Random.Range(0, n); while (b == lastStyle && n > 1);
            }
            lastStyle = b;
            // Fresh random spikes every time, so no two bursts look stamped.
            BuildBurst(inst.bg, styles[b], new System.Random(Random.Range(0, int.MaxValue)));
            if (string.IsNullOrEmpty(word))
            {
                int w;
                do w = Random.Range(0, Words.Length); while (w == lastWord);
                lastWord = w;
                word = Words[w];
            }
            inst.word.text = word;
            inst.word.fontSharedMaterial = wordMats[b];
            badges[slot].gameObject.SetActive(dogBadge);
            badges[slot].localScale = Vector3.zero;
            if (dogBadge) DogBadgePops++;

            // Just above the item and a little toward the player, so it clears the shelf board.
            Vector3 toCam = (cam.transform.position - world).normalized;
            anchors[slot] = world + Vector3.up * lift + toCam * 0.25f;
            running[slot] = StartCoroutine(Animate(slot, Random.Range(-10f, 10f)));
        }

        IEnumerator Animate(int slot, float tilt)
        {
            var (canvas, bg, word, group) = pool[slot];
            canvas.gameObject.SetActive(true);
            group.alpha = 1f;
            const float popIn = 0.22f, hold = 0.65f, popOut = 0.3f;
            float total = popIn + hold + popOut;
            float spin = Random.value < 0.5f ? -18f : 18f;
            for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
            {
                float s;
                if (t < popIn)
                {
                    float k = t / popIn;
                    s = Mathf.LerpUnclamped(0.15f, 1f, EaseOutBack(k));
                    bg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, spin * (1f - k));
                }
                else if (t < popIn + hold)
                {
                    bg.rectTransform.localRotation = Quaternion.identity;
                    word.rectTransform.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin((t - popIn) * 28f) * (1f - (t - popIn) / hold));
                    s = 1f;
                }
                else { float k = (t - popIn - hold) / popOut; s = 1f + 0.12f * k; group.alpha = 1f - k; }
                Place(slot, s, tilt, t);
                RectTransform badge = badges[slot];
                if (badge.gameObject.activeSelf)
                {
                    // Lands just after the burst, a small stamp in its lower right corner.
                    float k = Mathf.Clamp01((t - BadgeDelay) / BadgePopIn);
                    badge.localScale = Vector3.one * (k <= 0f ? 0f : Mathf.LerpUnclamped(0.2f, 1f, EaseOutBack(k)));
                }
                yield return null;
            }
            canvas.gameObject.SetActive(false);
            running[slot] = null;
        }

        /// <summary>Billboard toward the camera, rising slightly, sized to stay readable at any distance.</summary>
        void Place(int slot, float scale, float tilt, float t)
        {
            if (!cam) return;
            Transform tr = pool[slot].canvas.transform;
            Vector3 pos = anchors[slot] + Vector3.up * (0.08f * Mathf.Min(t, 1f));
            float dist = Vector3.Distance(cam.transform.position, pos);
            float worldSize = Mathf.Clamp(dist * 0.26f, 0.32f, 1.1f);
            tr.position = pos;
            tr.rotation = Quaternion.LookRotation(pos - cam.transform.position, cam.transform.up) * Quaternion.Euler(0f, 0f, tilt);
            tr.localScale = Vector3.one * (worldSize / CanvasPixels * scale);
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 2.2f, c3 = c1 + 1f;
            float p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }

        /// <summary>Pops that carried Freckles' badge (test hook).</summary>
        public static int DogBadgePops { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetDogBadgeCount() => DogBadgePops = 0;

        const float BadgeDelay = 0.12f, BadgePopIn = 0.2f;
        static readonly Color BadgeTeal = new(0.169f, 0.659f, 0.627f); // = his cape (CapeOuter #2BA8A0)
        static readonly Color BadgeCream = new(1f, 0.965f, 0.885f);     // = his cape lining / ComicTheme.Paper

        /// <summary>
        /// Freckles' mark on a placement pop: a small teal disc (his cape) with a cream paw print, ink rim and a short hard
        /// shadow, in the burst's lower right corner (~22 % of the burst), so a pop from his delivery reads as his without
        /// adding a second word. Drawn with the burst's on-top material; hidden on every other pop.
        /// </summary>
        RectTransform MakeDogBadge(Transform parent)
        {
            var go = new GameObject("Freckles Badge", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(112f, 112f);
            rt.anchoredPosition = new Vector2(Radius * 0.6f, -Radius * 0.56f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -12f);

            ComicShape disc = BadgeShape(rt, Vector2.zero, new Vector2(112f, 112f), BadgeTeal);
            disc.Line = 6f;
            disc.Ink = ComicTheme.Ink;
            disc.Drop = new Vector2(5f, -5f);
            disc.ShadowColor = ComicTheme.Ink;
            // Paw: one main pad and four toes.
            BadgeShape(rt, new Vector2(0f, -14f), new Vector2(44f, 36f), BadgeCream);
            BadgeShape(rt, new Vector2(-28f, 12f), new Vector2(17f, 22f), BadgeCream);
            BadgeShape(rt, new Vector2(-10f, 25f), new Vector2(17f, 22f), BadgeCream);
            BadgeShape(rt, new Vector2(10f, 25f), new Vector2(17f, 22f), BadgeCream);
            BadgeShape(rt, new Vector2(28f, 12f), new Vector2(17f, 22f), BadgeCream);
            go.SetActive(false);
            return rt;
        }

        ComicShape BadgeShape(RectTransform parent, Vector2 pos, Vector2 size, Color fill)
        {
            var go = new GameObject("Shape", typeof(RectTransform), typeof(CanvasRenderer));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var sh = go.AddComponent<ComicShape>();
            sh.Kind = ComicShapeKind.Ellipse;
            sh.Fill = fill;
            sh.Line = 0f;
            sh.Drop = Vector2.zero;
            sh.raycastTarget = false;
            sh.material = bgMat;
            return sh;
        }

        (Canvas, BurstGraphic, TextMeshProUGUI, CanvasGroup) MakeInstance(TMP_FontAsset font)
        {
            var go = new GameObject("ComicPop (world)", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 500;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(CanvasPixels, CanvasPixels);
            var group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var bgGo = new GameObject("Burst", typeof(RectTransform), typeof(CanvasRenderer));
            var brt = (RectTransform)bgGo.transform;
            brt.SetParent(rt, false);
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = brt.offsetMax = Vector2.zero;
            var bg = bgGo.AddComponent<BurstGraphic>();
            bg.raycastTarget = false;
            bg.material = bgMat;
            // The biggest style is ~8k verts / 18k indices: sized once, so pops never regrow (2 MB garbage per pop before).
            bg.Verts.Capacity = 9000;
            bg.Indices.Capacity = 20000;

            var textGo = new GameObject("Word", typeof(RectTransform));
            var trt = (RectTransform)textGo.transform;
            trt.SetParent(rt, false);
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(400f, 160f);
            trt.anchoredPosition = new Vector2(0f, -4f);
            var word = textGo.AddComponent<TextMeshProUGUI>();
            if (font) word.font = font;
            word.fontSize = 104;
            word.enableAutoSizing = true;
            word.fontSizeMin = 56;
            word.fontSizeMax = 108;
            word.fontStyle = FontStyles.Normal; // Bangers is already a slanted comic face
            word.alignment = TextAlignmentOptions.Center;
            word.characterSpacing = 2f;
            word.raycastTarget = false;
            word.textWrappingMode = TextWrappingModes.NoWrap;

            go.SetActive(false);
            return (canvas, bg, word, group);
        }

        // ---------------- Vector burst ----------------

        const float DotCell = 21f;   // halftone grid spacing (canvas units)
        const int DotSegments = 10;

        void BuildBurst(BurstGraphic g, Style s, System.Random rng)
        {
            g.Clear();
            // A bit of random squash and stretch, never a perfect circle.
            var stretch = new Vector2(s.stretch.x * Mathf.Lerp(0.94f, 1.06f, (float)rng.NextDouble()),
                                      s.stretch.y * Mathf.Lerp(0.94f, 1.06f, (float)rng.NextDouble()));
            foreach (Layer layer in s.layers) BuildLayer(g, layer, rng, stretch);
            g.Rebuild();
        }

        static void BuildLayer(BurstGraphic g, Layer L, System.Random rng, Vector2 stretch)
        {
            var pts = new List<Vector2>();
            var part = new List<int>(); // spike / bump index per point (for per-spike colors)
            float phase = (float)rng.NextDouble() * Mathf.PI * 2f;

            if (L.cloud)
            {
                int bumps = L.count + rng.Next(2);
                const int per = 14;
                for (int b = 0; b < bumps; b++)
                {
                    float size = L.max * Mathf.Lerp(0.75f, 1.25f, (float)rng.NextDouble());
                    for (int k = 0; k < per; k++)
                    {
                        float t = k / (float)per;
                        float a = phase + (b + t) / bumps * Mathf.PI * 2f;
                        float r = L.inner + size * Mathf.Sqrt(Mathf.Sin(Mathf.PI * t));
                        pts.Add(Polar(a, r, stretch));
                        part.Add(b);
                    }
                }
            }
            else
            {
                int n = Mathf.Max(3, L.count + (L.jagged ? rng.Next(2) : rng.Next(3) - 1));
                var len = new float[n];
                var valley = new float[n];
                var skew = new float[n];
                for (int i = 0; i < n; i++)
                {
                    len[i] = Mathf.Lerp(L.min, L.max, (float)rng.NextDouble());
                    valley[i] = L.jagged ? L.inner * Mathf.Lerp(0.8f, 1.3f, (float)rng.NextDouble()) : L.inner * Mathf.Lerp(0.95f, 1.05f, (float)rng.NextDouble());
                    skew[i] = L.jagged ? Mathf.Lerp(0.45f, 2.1f, (float)rng.NextDouble()) : Mathf.Lerp(0.85f, 1.15f, (float)rng.NextDouble());
                }
                // Each spike: valley -> tip -> valley, sampled so the tip lands exactly on a vertex.
                int per = L.sharp > 1.2f ? 8 : 2;
                for (int i = 0; i < n; i++)
                {
                    for (int k = 0; k < per; k++)
                    {
                        float wp = k / (float)per;                     // 0..1 across the spike, 0.5 = tip
                        float w = Mathf.Pow(wp, 1f / skew[i]);         // angular position (skewed for jagged bolts)
                        float tri = 1f - Mathf.Abs(wp - 0.5f) * 2f;
                        float v = wp < 0.5f ? valley[i] : valley[(i + 1) % n];
                        float r = Mathf.Lerp(v, len[i], Mathf.Pow(tri, L.sharp));
                        pts.Add(Polar(phase + (i + w) / n * Mathf.PI * 2f, r, stretch));
                        part.Add(i);
                    }
                }
            }

            // Ink rim first (the outline polygon pushed outward), then the fill on top.
            if (L.inkPx > 0f) Fan(g, Offset(pts, L.inkPx), null, new[] { L.ink });
            Fan(g, pts, part, L.fill);
            if (L.dot.a > 0f) Halftone(g, pts, L.dot);
        }

        static Vector2 Polar(float a, float r, Vector2 stretch) =>
            new(Mathf.Cos(a) * r * Radius * stretch.x, Mathf.Sin(a) * r * Radius * stretch.y);

        /// <summary>Triangle fan from the center (all shapes are star-shaped around it).</summary>
        static void Fan(BurstGraphic g, List<Vector2> pts, List<int> part, Color[] colors)
        {
            int n = pts.Count;
            for (int i = 0; i < n; i++)
            {
                Color c = colors[part == null ? 0 : part[i] % colors.Length];
                int b = g.Verts.Count;
                g.Verts.Add(V(Vector2.zero, c));
                g.Verts.Add(V(pts[i], c));
                g.Verts.Add(V(pts[(i + 1) % n], c));
                g.Indices.Add(b); g.Indices.Add(b + 1); g.Indices.Add(b + 2);
            }
        }

        /// <summary>Pushes a counter-clockwise outline outward by <paramref name="width"/> (mitred, clamped at sharp tips).</summary>
        static List<Vector2> Offset(List<Vector2> p, float width)
        {
            int n = p.Count;
            var o = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = p[(i - 1 + n) % n], cur = p[i], nxt = p[(i + 1) % n];
                Vector2 e1 = (cur - prev).normalized, e2 = (nxt - cur).normalized;
                Vector2 n1 = new(e1.y, -e1.x), n2 = new(e2.y, -e2.x);
                Vector2 m = n1 + n2;
                m = m.sqrMagnitude < 1e-6f ? n1 : m.normalized;
                float cos = Vector2.Dot(m, n1);
                o.Add(cur + m * (width / Mathf.Max(cos, 0.4f)));
            }
            return o;
        }

        // Halftone scratch (main thread only): unwrapped polar angle of every outline point.
        static float[] polyAngle = new float[256];

        /// <summary>
        /// Halftone dots on a 45Â° grid, kept fully inside the shape, bigger toward its edge.
        /// Perf (one pop per placement): the outlines are star-shaped around the center with strictly increasing
        /// polar angle, so the edge under a dot's angle decides inside/outside and only the edges inside the wedge
        /// the dot's clearance circle covers can be closer than that clearance. Same dots as the old brute-force
        /// test (Inside + EdgeDistance over every edge: 5-15 ms per pop), at a fraction of the cost.
        /// </summary>
        static void Halftone(BurstGraphic g, List<Vector2> poly, Color dot)
        {
            float maxR = 0f;
            foreach (Vector2 p in poly) maxR = Mathf.Max(maxR, p.magnitude);
            int n = poly.Count;
            bool polar = PolarAngles(poly);
            int range = Mathf.CeilToInt(maxR / DotCell * 1.5f) + 1;
            const float s = 0.70710678f;
            for (int u = -range; u <= range; u++)
            for (int v = -range; v <= range; v++)
            {
                var c = new Vector2((u - v) * s * DotCell, (u + v) * s * DotCell);
                float d = c.magnitude;
                if (d > maxR) continue;
                float r = DotCell * Mathf.Lerp(0.12f, 0.34f, d / maxR);
                if (polar ? !PolarClear(poly, n, c, d, r + 2f) : !Inside(poly, c) || EdgeDistance(poly, c) < r + 2f) continue;
                int b = g.Verts.Count;
                g.Verts.Add(V(c, dot));
                for (int k = 0; k < DotSegments; k++)
                {
                    float a = k / (float)DotSegments * Mathf.PI * 2f;
                    g.Verts.Add(V(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, dot));
                }
                for (int k = 0; k < DotSegments; k++)
                {
                    g.Indices.Add(b);
                    g.Indices.Add(b + 1 + k);
                    g.Indices.Add(b + 1 + (k + 1) % DotSegments);
                }
            }
        }

        /// <summary>Fills <see cref="polyAngle"/>; false if the outline isn't strictly angle-monotonic around the center (then brute force).</summary>
        static bool PolarAngles(List<Vector2> poly)
        {
            int n = poly.Count;
            if (n < 3) return false;
            if (polyAngle.Length < n + 1) polyAngle = new float[Mathf.NextPowerOfTwo(n + 1)];
            float prev = Mathf.Atan2(poly[0].y, poly[0].x);
            polyAngle[0] = prev;
            float acc = prev;
            for (int i = 1; i <= n; i++)
            {
                Vector2 p = poly[i % n];
                if (p.sqrMagnitude < 1e-8f) return false;
                float a = Mathf.Atan2(p.y, p.x);
                float step = a - prev;
                while (step <= 0f) step += Mathf.PI * 2f;
                if (step >= Mathf.PI) return false;
                acc += step;
                polyAngle[i] = acc; // polyAngle[n] = start + one full turn
                prev = a;
            }
            return Mathf.Abs(polyAngle[n] - polyAngle[0] - Mathf.PI * 2f) < 1e-3f;
        }

        /// <summary>Edge index whose angular span holds angle <paramref name="a"/> (any turn).</summary>
        static int EdgeAt(int n, float a)
        {
            float a0 = polyAngle[0], turn = Mathf.PI * 2f;
            a = a0 + Mathf.Repeat(a - a0, turn);
            int lo = 0, hi = n - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (polyAngle[mid] <= a) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        static float SegmentDistanceSq(List<Vector2> poly, int n, int j, Vector2 p)
        {
            // Same as EdgeDistance's per-edge term (edge from poly[j] to poly[j+1]).
            Vector2 a = poly[j], ab = poly[(j + 1) % n] - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return (a + ab * t - p).sqrMagnitude;
        }

        /// <summary>Inside the star-shaped outline and at least <paramref name="clear"/> from its edge.</summary>
        static bool PolarClear(List<Vector2> poly, int n, Vector2 c, float d, float clear)
        {
            float best = float.MaxValue;
            if (d <= clear || d < 1e-4f)
            {
                if (!Inside(poly, c)) return false;
                for (int j = 0; j < n; j++) best = Mathf.Min(best, SegmentDistanceSq(poly, n, j, c));
                return Mathf.Sqrt(best) >= clear;
            }
            float ac = Mathf.Atan2(c.y, c.x);
            // Inside: c lies on the center's side of the edge under its angle.
            int e = EdgeAt(n, ac);
            Vector2 ea = poly[e], eb = poly[(e + 1) % n];
            Vector2 ed = eb - ea;
            float side = ed.x * (c.y - ea.y) - ed.y * (c.x - ea.x);
            float sideCenter = ed.x * (-ea.y) - ed.y * (-ea.x);
            if (side * sideCenter <= 0f) return false;
            // Only edges whose angular span meets the wedge of the clearance circle can come closer than 'clear'.
            float half = Mathf.Asin(Mathf.Min(1f, clear / d)) + 1e-4f;
            float lo = ac - half, width = 2f * half;
            int j0 = EdgeAt(n, lo);
            float a0 = polyAngle[0], turn = Mathf.PI * 2f;
            float loU = a0 + Mathf.Repeat(lo - a0, turn); // lo on the same turn as polyAngle
            for (int k = 0; k < n; k++)
            {
                int j = j0 + k;
                float start = j < n ? polyAngle[j] : polyAngle[j - n] + turn;
                if (k > 0 && start - loU > width) break;
                best = Mathf.Min(best, SegmentDistanceSq(poly, n, j % n, c));
            }
            return Mathf.Sqrt(best) >= clear;
        }

        static bool Inside(List<Vector2> poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        static float EdgeDistance(List<Vector2> poly, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[j], ab = poly[i] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                best = Mathf.Min(best, (a + ab * t - p).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }

        static UIVertex V(Vector2 pos, Color color)
        {
            UIVertex v = UIVertex.simpleVert;
            v.position = pos;
            v.color = color;
            return v;
        }

        /// <summary>Tileable polka-dot swatch for lettering faces (staggered dots).</summary>
        static Texture2D PolkaTexture(Color baseColor, Color dot)
        {
            const int n = 64;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                float d1 = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f));
                float cu = u - Mathf.Round(u), cv = v - Mathf.Round(v);
                float d2 = Mathf.Sqrt(cu * cu + cv * cv);
                float cover = Mathf.Clamp01((0.17f - Mathf.Min(d1, d2)) * n * 0.7f + 0.5f);
                px[y * n + x] = Color.Lerp(baseColor, dot, cover);
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "ComicPolka", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }
    }
}
