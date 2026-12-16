using TidyHero.Tidy;
using TidyHero.UI;
using TidyHero.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.Environment
{
    /// <summary>
    /// The Great Hall's big wall screen (`HallScreen`, 6.4 x 3.3 m over the reception arch) as a live TV: a world-space UI
    /// canvas (1280 x 660 units, 5 mm each) laid 1 cm in front of the screen quad and drawn by whatever camera looks at it
    /// (the player's, the title camera). UI shaders are unlit, so it reads as a glowing screen; colors stay <= 1 (under the
    /// 1.35 bloom threshold) and it is drawn after the Comic Ink pass, so no ink lines cross it. Two programs: the HQ dashboard
    /// (HallTv.Dashboard.cs, the default) and SKY 88 NEWS breaking-news breaks for the outside world events
    /// (HallTv.News.cs). Animation steps run <see cref="TickHz"/> times a second and only while the screen is visible; texts
    /// change only when the game state does, so the canvas rebuilds rarely. (A RenderTexture + extra URP camera was tried
    /// first: ~2.4 ms per render on the main thread, culling the whole scene - far over budget.)
    /// Created at runtime by <see cref="WorldEventDirector"/> (<see cref="Ensure"/>): no scene rebuild needed.
    /// </summary>
    public partial class HallTv : MonoBehaviour
    {
        public static HallTv Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            tvFont = null;
            tvOutline = null;
            AlwaysNews = false;
        }

        // ---------------- the board's text face ----------------

        /// <summary>The TV's reading face (Resources/Fonts, SIL OFL; owner: Bangers could not be read on the board). Bangers stays
        /// for the BREAKING NEWS burst and the station bugs only.</summary>
        public static string TvFontName = "ChakraPetch-Bold";
        static TMP_FontAsset tvFont;
        static Material tvOutline;
        public static readonly Color Cream = new(1f, 0.97f, 0.9f), Lavender = new(0.86f, 0.82f, 1f);

        public static TMP_FontAsset TvFont
        {
            get
            {
                if (tvFont) return tvFont;
                var f = Resources.Load<Font>("Fonts/" + TvFontName);
                if (f)
                {
                    tvFont = TMP_FontAsset.CreateFontAsset(f, 72, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
                    if (tvFont)
                    {
                        tvFont.name = TvFontName + " (runtime SDF)";
                        tvFont.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { ComicTheme.Body };
                    }
                }
                if (!tvFont) tvFont = ComicTheme.Readable;
                return tvFont;
            }
        }

        /// <summary>Light text on the dark board: a dark violet outline + a touch of weight, so it holds at 15-20 m.</summary>
        static Material TvOutline
        {
            get
            {
                if (tvOutline) return tvOutline;
                tvOutline = new Material(TvFont.material) { name = "TV text (outline)" };
                tvOutline.EnableKeyword(ShaderUtilities.Keyword_Outline);
                tvOutline.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.2f);
                tvOutline.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.07f, 0.04f, 0.16f));
                tvOutline.SetFloat(ShaderUtilities.ID_FaceDilate, 0.06f);
                return tvOutline;
            }
        }

        static readonly System.Collections.Generic.Dictionary<Material, Material> depthTested = new();

        /// <summary>The comic title material (Bangers: BREAKING NEWS!, LIVE, SKY 88, combo number...) is made for overlay UI and
        /// draws with ZTest Always, so on this world-space screen those words showed through the hall's walls. Every TV text
        /// with such a material gets a depth-tested copy (cached per source material).</summary>
        static void DepthTestText(Transform root)
        {
            int id = Shader.PropertyToID("unity_GUIZTestMode");
            foreach (TextMeshProUGUI t in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                Material m = t.fontSharedMaterial;
                // unset (0) = the canvas' own mode, which is depth-tested in world space; only explicit Always is fixed
                if (!m || !m.HasProperty(id) || Mathf.RoundToInt(m.GetFloat(id)) != (int)UnityEngine.Rendering.CompareFunction.Always) continue;
                if (!depthTested.TryGetValue(m, out Material d) || !d)
                {
                    d = new Material(m) { name = m.name + " (depth tested)" };
                    d.SetFloat(id, (float)UnityEngine.Rendering.CompareFunction.LessEqual);
                    depthTested[m] = d;
                }
                t.fontSharedMaterial = d;
            }
        }

        /// <summary>Board text: the TV face; light colors get the outline material; shrinks to fit (down to 60 %) instead of spilling.</summary>
        static TextMeshProUGUI TextT(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize,
                                     TextAlignmentOptions align, Color? color = null, bool body = false, Vector2? pivot = null)
        {
            TextMeshProUGUI t = ComicKit.Text(name, parent, anchor, pos, size, fontSize, align, color, false, pivot);
            t.font = TvFont;
            t.fontStyle = FontStyles.Normal;
            Color c = color ?? ComicTheme.Ink;
            if (c.grayscale > 0.5f) t.fontSharedMaterial = TvOutline;
            t.enableAutoSizing = true;
            t.fontSizeMax = fontSize;
            t.fontSizeMin = Mathf.Round(fontSize * 0.6f);
            return t;
        }

        static TextMeshProUGUI TitleT(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize, Color face,
                                      TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            TextMeshProUGUI t = TextT(name, parent, anchor, pos, size, fontSize, align, face);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        public const int W = 1280, H = 660;

        /// <summary>Animation steps per second while the screen is visible (smooth at 10-25 m, few canvas rebuilds).</summary>
        public static float TickHz = 30f;

        public enum Program { Auto, Dashboard, News }
        /// <summary>F9: force a program (Auto = dashboard, news breaks when they come).</summary>
        public Program Forced { get; set; } = Program.Auto;
        public bool ShowingNews => newsOn;

        // ---- test / perf hooks
        /// <summary>Average / worst main-thread ms of this component per frame (canvas rebuilds are counted by Unity separately).</summary>
        public float CpuMs { get; private set; }
        public float CpuMaxMs { get; private set; }
        public float RenderMs { get; private set; }
        public int Ticks { get; private set; }
        public Canvas Canvas => canvas;

        Renderer screen;
        Canvas canvas;
        RectTransform root, dashRoot, newsRoot;
        CanvasGroup dashGroup, newsGroup;
        ComicShape wipe;
        float tickClock, cpuAvg, hiddenFor, camCpu;
        /// <summary>Average ms per frame spent on the news cam (render included, live and replay recording), over all frames.</summary>
        public float CamCpuMs => camCpu;
        float wipeT = -1f;
        bool newsOn, wipeTo;
        WorldEventDirector director;
        TidyProgressTracker tracker;
        RunSession session;
        Transform playerT;

        /// <summary>Finds the hall's screen and puts the TV on it (once per scene).</summary>
        public static void Ensure(Transform parent, WorldEventDirector director)
        {
            if (Instance) return;
            GameObject big = GameObject.Find("Büyük Ekran");
            Transform quad = big ? big.transform.Find("Ekran") : null;
            Renderer r = quad ? quad.GetComponent<Renderer>() : null;
            if (!r) { Debug.LogWarning("[TidyHero] Hall TV: no 'Büyük Ekran/Ekran' screen in the scene, no TV."); return; }
            var go = new GameObject("Hall TV");
            go.transform.SetParent(parent, false);
            var tv = go.AddComponent<HallTv>();
            tv.screen = r;
            tv.director = director;
        }

        void Awake() => Instance = this;

        void Start()
        {
            tracker = FindAnyObjectByType<TidyProgressTracker>();
            session = FindAnyObjectByType<RunSession>();
            var fp = FindAnyObjectByType<TidyHero.Player.FirstPersonController>();
            playerT = fp ? fp.transform : null;

            Transform q = screen.transform;
            var cgo = new GameObject("Hall TV Canvas", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            root = (RectTransform)cgo.transform;
            root.sizeDelta = new Vector2(W, H);
            float sx = q.lossyScale.x / W, sy = q.lossyScale.y / H;
            root.localScale = new Vector3(sx, sy, sx);
            // quad and canvas both face along their -Z: same rotation, 1 cm toward the viewer
            root.SetPositionAndRotation(q.position - q.forward * 0.01f, q.rotation);

            // No RectMask2D here: clipping a world-space canvas costs every frame (~0.2 ms measured); nothing moves out
            // of the screen instead (the wipe grows and shrinks, cards pop in place, panels cross-fade).
            var mask = ComicKit.Stretch("Screen", root);
            dashRoot = ComicKit.Stretch("Dashboard", mask);
            dashGroup = dashRoot.gameObject.AddComponent<CanvasGroup>();
            newsRoot = ComicKit.Stretch("News", mask);
            newsGroup = newsRoot.gameObject.AddComponent<CanvasGroup>();
            BuildDashboard(dashRoot);
            BuildNews(newsRoot);
            DepthTestText(root);
            newsGroup.alpha = 0f;
            newsRoot.gameObject.SetActive(false);

            // The cut between programs: a red slash with a gold edge that sweeps across.
            wipe = ComicKit.StretchShape("Wipe", mask, new Color(0.82f, 0.12f, 0.12f), 14f, ComicShapeKind.Polygon, 10f, Vector2.zero);
            wipe.Ink = new Color(1f, 0.8f, 0.2f);
            wipe.SetPolygon(new[] { new Vector2(-0.9f, 1f), new Vector2(1f, 1f), new Vector2(0.9f, -1f), new Vector2(-1f, -1f) });
            Sub(wipe.rectTransform);
            wipe.rectTransform.localScale = new Vector3(0f, 1f, 1f);
            DepthTestAll();

            if (director) director.EventStarted += OnWorldEvent;
            HookGame();
            PrepareNewsAssets();
            tickClock = 1f; // first frame ticks at once
        }

        void OnDestroy()
        {
            if (director) director.EventStarted -= OnWorldEvent;
            UnhookGame();
            if (Instance == this) Instance = null;
            DestroyNewsAssets();
            foreach (Material m in depthCopies.Values) if (m) Destroy(m);
            depthCopies.Clear();
        }

        // ---------------- depth test ----------------

        // UI and TMP shaders take their ZTest from `unity_GUIZTestMode`, and a material value wins over the global one. The
        // shared comic lettering (ComicTheme.TitleMaterial) stores Always there for the screen-space HUD, so on this world-space
        // canvas the Bangers words (SKY 88 NEWS, LIVE, BREAKING NEWS!, the ticker bug, the combo number) drew through every wall
        // (owner: seen from the lab; reproduced). That undeclared value is not even stable (copies drop it, it read back 0 later
        // in a session), so the board does not use it at all: every graphic gets a copy of its material on our own shaders with
        // a FIXED ZTest LEqual (Resources/Shaders/TvText = TMP mobile SDF, TvUI = UI/Default). The canvas sits 1 cm in front of
        // the screen quad: no z-fight, and it still draws after the Comic Ink pass (transparent queue).
        readonly System.Collections.Generic.Dictionary<Material, Material> depthCopies = new();
        static Shader tvTextShader, tvUiShader;

        Material DepthTested(Material src, bool text)
        {
            if (!src) return src;
            if (depthCopies.TryGetValue(src, out Material m) && m) return m;
            if (!tvTextShader) tvTextShader = Resources.Load<Shader>("Shaders/TvText");
            if (!tvUiShader) tvUiShader = Resources.Load<Shader>("Shaders/TvUI");
            Shader sh = text ? tvTextShader : tvUiShader;
            m = new Material(src) { name = src.name + " (TV, depth-tested)" };
            // only swap a stock shader we have a twin of (TMP mobile SDF / UI default); anything else keeps its own
            if (sh && (text ? src.shader.name == "TextMeshPro/Mobile/Distance Field" : src.shader.name == "UI/Default")) m.shader = sh;
            else Debug.LogWarning($"[TidyHero] Hall TV: no depth-tested twin for shader '{src.shader.name}' ({src.name}).");
            depthCopies[src] = m;
            return m;
        }

        /// <summary>Gives every graphic on the board a depth-tested material (once, after the board is built).</summary>
        void DepthTestAll()
        {
            foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true))
            {
                if (g is TMP_SubMeshUI) continue; // fallback glyph meshes: TMP makes their materials from the parent's
                if (g is TMP_Text t) { t.fontSharedMaterial = DepthTested(t.fontSharedMaterial, true); continue; }
                g.material = DepthTested(g.material, false); // the default UI material unless one was set
            }
        }

        /// <summary>Test hook: graphics on the board not drawn with a fixed-LEqual TV shader (should be 0).</summary>
        public int NotDepthTested()
        {
            int n = 0;
            foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true))
            {
                if (g is TMP_SubMeshUI) continue;
                Material m = g is TMP_Text t ? t.fontSharedMaterial : g.material;
                if (!m || (m.shader != tvTextShader && m.shader != tvUiShader)) n++;
            }
            return n;
        }

        void Update()
        {
            if (!canvas) return;
            float t0 = Time.realtimeSinceStartup;
            float dt = Time.unscaledDeltaTime;

            UpdateNewsSchedule(dt);
            UpdateNewsSound(); // HallTv.Voice.cs
            tickClock += dt;
            bool visible = screen && screen.isVisible;
            float c0 = Time.realtimeSinceStartup;
            UpdateRecorder();
            UpdateNewsCam(dt, visible);
            camCpu = Mathf.Lerp(camCpu, (Time.realtimeSinceStartup - c0) * 1000f, 0.02f);
            // the canvas costs a little every frame while enabled: off while nobody can see the screen
            hiddenFor = visible ? 0f : hiddenFor + dt;
            bool on = hiddenFor < 0.5f;
            if (canvas.enabled != on) canvas.enabled = on;
            if (visible && tickClock >= 1f / Mathf.Max(1f, TickHz))
            {
                float step = Mathf.Min(tickClock, 0.25f);
                tickClock = 0f;
                float r0 = Time.realtimeSinceStartup;
                Tick(step);
                RenderMs = Mathf.Lerp(RenderMs, (Time.realtimeSinceStartup - r0) * 1000f, 0.1f);
                Ticks++;
            }
            float ms = (Time.realtimeSinceStartup - t0) * 1000f;
            cpuAvg = Mathf.Lerp(cpuAvg, ms, 0.02f);
            CpuMs = cpuAvg;
            if (Time.frameCount > 300) CpuMaxMs = Mathf.Max(CpuMaxMs, ms);
        }

        /// <summary>One animation step: program switch, wipe, the active program's animation.</summary>
        void Tick(float dt)
        {
            bool wantNews = Forced == Program.News || (Forced == Program.Auto && newsActive);
            if (wantNews != newsOn && wipeT < 0f) { wipeT = 0f; wipeTo = wantNews; }
            if (wipeT >= 0f)
            {
                wipeT += dt / 0.6f;
                // the slash grows from the left edge to cover the screen, then shrinks away to the right
                RectTransform wr = wipe.rectTransform;
                bool first = wipeT < 0.5f;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(first ? wipeT * 2f : (wipeT - 0.5f) * 2f));
                wr.pivot = new Vector2(first ? 0f : 1f, 0.5f);
                wr.anchoredPosition = new Vector2(first ? 14f : -14f, 0f); // keeps the 14 px inset whichever side the pivot is on
                wr.localScale = new Vector3(first ? k : 1f - k, 1f, 1f);
                if (wipeT >= 0.5f && newsOn != wipeTo)
                {
                    newsOn = wipeTo;
                    newsRoot.gameObject.SetActive(newsOn);
                    newsGroup.alpha = newsOn ? 1f : 0f;
                    dashGroup.alpha = newsOn ? 0f : 1f;
                    if (newsOn) OnNewsShown();
                }
                if (wipeT >= 1f) { wipeT = -1f; wr.localScale = new Vector3(0f, 1f, 1f); }
            }
            if (newsOn) TickNews(dt);
            else TickDashboard(dt);
        }

        /// <summary>A nested canvas: when something inside animates, only this part is re-batched, not the whole screen.</summary>
        static void Sub(RectTransform rt) => rt.gameObject.AddComponent<Canvas>();

        float PlayerDistance => playerT && screen ? Vector3.Distance(playerT.position, screen.transform.position) : 999f;

        /// <summary>A soft white ring (inner..outer as fractions of the half size) for the progress ring.</summary>
        static Sprite RingSprite(float inner, float outer, int n = 256)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "TV Ring", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color32[n * n];
            float aa = 1.5f / (n * 0.5f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Clamp01((d - inner) / aa + 0.5f) * Mathf.Clamp01((outer - d) / aa + 0.5f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static Texture2D GradientTex(Color top, Color bottom)
        {
            var tex = new Texture2D(2, 64, TextureFormat.RGBA32, false) { name = "TV Gradient", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[2 * 64];
            for (int y = 0; y < 64; y++) { Color c = Color.Lerp(bottom, top, y / 63f); px[y * 2] = px[y * 2 + 1] = c; }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
