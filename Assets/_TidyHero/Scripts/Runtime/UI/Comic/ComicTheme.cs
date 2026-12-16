using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.UI
{
    /// <summary>
    /// The comic UI theme: palette, line weights, shadow offset and fonts. Everything in
    /// <see cref="ComicKit"/> reads from here, so the whole UI stays consistent.
    /// Units are reference pixels of the 1920×1080 canvas.
    /// </summary>
    public static class ComicTheme
    {
        // ---------------- Palette ----------------
        public static readonly Color Ink = new(0.07f, 0.06f, 0.09f);          // outlines, shadows, text
        public static readonly Color Paper = new(1f, 0.965f, 0.885f);        // cream base
        public static readonly Color PaperDot = new(0.93f, 0.84f, 0.68f);    // halftone on paper
        public static readonly Color White = Color.white;
        public static readonly Color Yellow = new(1f, 0.82f, 0.13f);          // primary
        public static readonly Color YellowLight = new(1f, 0.92f, 0.5f);
        public static readonly Color YellowDot = new(0.98f, 0.66f, 0.07f);
        public static readonly Color Red = new(0.89f, 0.17f, 0.14f);          // accent
        public static readonly Color RedDot = new(0.7f, 0.08f, 0.1f);
        public static readonly Color Blue = new(0.25f, 0.69f, 0.95f);         // secondary
        public static readonly Color BlueLight = new(0.66f, 0.87f, 1f);
        public static readonly Color BlueDot = new(0.13f, 0.5f, 0.8f);
        public static readonly Color Green = new(0.33f, 0.8f, 0.4f);          // "done"
        public static readonly Color Grey = new(0.8f, 0.78f, 0.74f);
        public static readonly Color GreyDark = new(0.42f, 0.4f, 0.38f);
        public static readonly Color Dim = new(0.04f, 0.03f, 0.06f, 0.55f); // behind menus

        public const string RedHex = "#D8261C";
        public const string BlueHex = "#1C74B8";

        // ---------------- Metrics ----------------
        public const float Line = 5f;            // outline on panels, buttons, bubbles, bars
        public const float LineSmall = 3.5f;     // checkboxes, cells, chips, small things
        public static readonly Vector2 Drop = new(7f, -7f);       // hard offset shadow
        public static readonly Vector2 DropSmall = new(4f, -4f);
        public const float Corner = 10f;         // slightly rounded corners

        // ---------------- Fonts ----------------
        static TMP_FontAsset display;
        static Material titleMat, stickerMat;
        static Font source;

        /// <summary>
        /// Comic display face (Bangers, SIL OFL) as a dynamic SDF font. The TTF reference lives on the
        /// HUD (wired by the scene builder); <see cref="SetDisplaySource"/> can hand it over earlier.
        /// </summary>
        public static TMP_FontAsset Display
        {
            get
            {
                if (display) return display;
                if (!source)
                {
                    var hud = Object.FindAnyObjectByType<HudController>(FindObjectsInactive.Include);
                    if (hud) source = hud.ComicFont;
                }
                if (source)
                {
                    display = TMP_FontAsset.CreateFontAsset(source, 80, 10, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048);
                    if (display) display.name = "Bangers (runtime SDF)";
                }
                if (!display) display = TMP_Settings.defaultFontAsset;
                return display;
            }
        }

        /// <summary>Small body copy (TMP default, Liberation Sans) — used in bold for tiny text only.</summary>
        public static TMP_FontAsset Body => TMP_Settings.defaultFontAsset;

        static TMP_FontAsset readable;

        /// <summary>
        /// Sturdy, open sans for sentences people must actually read (shop level lines, taglines, footers):
        /// Inter SemiBold (SIL OFL, <c>Assets/_TidyHero/Resources/Fonts</c>) as a runtime dynamic SDF font, with the
        /// TMP default as fallback for missing glyphs. Bangers stays for titles, numbers and buttons.
        /// Use at ≥ 22 px on the 1080p canvas, dark ink on paper (<see cref="InkSoft"/> for secondary lines).
        /// </summary>
        public static TMP_FontAsset Readable
        {
            get
            {
                if (readable) return readable;
                var font = Resources.Load<Font>("Fonts/Inter-SemiBold");
                if (font)
                {
                    readable = TMP_FontAsset.CreateFontAsset(font, 72, 8, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
                    if (readable)
                    {
                        readable.name = "Inter SemiBold (runtime SDF)";
                        if (Body) readable.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { Body };
                    }
                }
                if (!readable) readable = Body;
                return readable;
            }
        }

        /// <summary>Secondary text on paper/white that still reads well (locked lines, taglines, footers).</summary>
        public static readonly Color InkSoft = new(0.27f, 0.25f, 0.26f);

        public static void SetDisplaySource(Font font)
        {
            if (font) source = font;
        }

        /// <summary>Lettering for logos and banners: thick ink outline plus an offset block shadow. Face color = text color.</summary>
        public static Material TitleMaterial
        {
            get
            {
                if (titleMat) return titleMat;
                titleMat = new Material(Display.material) { name = "Comic Title" };
                titleMat.SetColor(ShaderUtilities.ID_OutlineColor, Ink);
                titleMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.3f);
                titleMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.22f);
                titleMat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                titleMat.SetColor(ShaderUtilities.ID_UnderlayColor, Ink);
                titleMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.75f);
                titleMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.75f);
                titleMat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.55f);
                titleMat.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
                return titleMat;
            }
        }

        /// <summary>Light lettering on dark/colored stickers and tabs: a thin ink outline, no shadow.</summary>
        public static Material StickerMaterial
        {
            get
            {
                if (stickerMat) return stickerMat;
                stickerMat = new Material(Display.material) { name = "Comic Sticker" };
                stickerMat.SetColor(ShaderUtilities.ID_OutlineColor, Ink);
                stickerMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
                stickerMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.15f);
                return stickerMat;
            }
        }

        static Texture2D dotTex;

        /// <summary>Anti-aliased white disc with a solid center; shapes sample the center, halftone dots the whole quad.</summary>
        public static Texture2D DotTexture
        {
            get
            {
                if (dotTex) return dotTex;
                const int n = 64;
                dotTex = new Texture2D(n, n, TextureFormat.RGBA32, true)
                {
                    name = "ComicDot",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear,
                    hideFlags = HideFlags.DontSave,
                };
                var px = new Color32[n * n];
                float r = n * 0.5f;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    byte a = (byte)(Mathf.Clamp01(r - 1.5f - d + 0.5f) * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
                dotTex.SetPixels32(px);
                dotTex.Apply(true);
                return dotTex;
            }
        }

        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    }

    /// <summary>
    /// Size of the gameplay HUD (room card, floor card, credits, key chips, messages, prompt), in 1920×1080
    /// reference pixels. <see cref="Scale"/> is the one knob: everything on the HUD is sized from it in code
    /// (no scaled root transforms), so text stays crisp and outlines keep their real widths. Menus, the album,
    /// the shop window and the finish screen don't use it.
    /// </summary>
    public static class Hud
    {
        /// <summary>The HUD size relative to the original layout (cards, credits). 1 = the old, big HUD.</summary>
        public const float Scale = 0.64f;
        /// <summary>Key chips and the save sticker shrink a bit less (they hold small text).</summary>
        public const float ChipScale = Scale + (1f - Scale) * 0.3f;      // ≈ 0.75
        /// <summary>Speech bubbles, captions and the interaction prompt.</summary>
        public const float MessageScale = Scale + (1f - Scale) * 0.45f;  // ≈ 0.8

        /// <summary>Gap between the HUD and the screen edge.</summary>
        public const float Margin = 28f;
        /// <summary>Gap between stacked HUD elements.</summary>
        public const float Gap = 12f;

        /// <summary>Top edge of the room and floor cards (their tabs stick out ~14 px above it).</summary>
        public const float CardTop = 40f;
        /// <summary>Height of the room/floor progress cards (was 122).</summary>
        public const float CardHeight = 80f;
        /// <summary>Width of the floor card, top-right; the credits counter hangs under it, right-aligned.</summary>
        public const float FloorCardWidth = 290f;
        /// <summary>Lettering on the HUD cards: names, counts (the "/ total" part is smaller) and tabs.</summary>
        public const float CardFont = 25f, CardSmallFont = 19f, TabFont = 19f, TabHeight = 28f;
        /// <summary>Height of the bars on the HUD cards.</summary>
        public const float BarHeight = 22f;

        /// <summary>Outline of HUD cards and bars (the theme's small line), and of small pieces on them.</summary>
        public const float Line = ComicTheme.LineSmall;
        public const float LineThin = 2.5f;
        public static readonly Vector2 Drop = ComicTheme.DropSmall;     // (4, -4)
        public static readonly Vector2 DropThin = new(3f, -3f);

        /// <summary>A length from the original layout, scaled.</summary>
        public static float S(float v) => Mathf.Round(v * Scale);
        public static Vector2 S(Vector2 v) => new(S(v.x), S(v.y));
        public static Vector2 S(float x, float y) => new(S(x), S(y));
    }
}
