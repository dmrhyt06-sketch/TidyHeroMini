using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using TidyHero.UI;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace TidyHero.Player
{
    /// <summary>
    /// Generic gamepad button glyphs in our comic style (ink outline, hard drop shadow, flat fills; no console brand art):
    /// A / B / X / Y face buttons, LB / RB bumpers, LT / RT triggers, LS / RS sticks, L3 / R3 stick clicks, the D-pad
    /// (one arm or up+down lit), START (three lines) and VIEW (two windows). Painted once per launch with
    /// <see cref="VectorCanvas"/> on a worker thread, packed into one atlas and registered as the TMP sprite asset
    /// "TidyPad", so any text can show one inline: <c>&lt;sprite="TidyPad" name="RT"&gt;</c> (see <see cref="Tag"/>).
    /// Until the atlas is ready (the first second after launch) <see cref="GameInput"/> falls back to "[RT]" text.
    /// </summary>
    public static class PadGlyphs
    {
        public const string AssetName = "TidyPad";
        const int CellH = 128, Canvas = 192, Pad = 10, AtlasW = 1024, AtlasH = 640; // 4 rows of 148 px

        // name, width
        static readonly (string name, int w)[] Glyphs =
        {
            ("A", 128), ("B", 128), ("X", 128), ("Y", 128),
            ("LB", 176), ("RB", 176), ("LT", 168), ("RT", 168),
            ("LS", 128), ("RS", 128), ("L3", 128), ("R3", 128),
            ("DUP", 128), ("DDOWN", 128), ("DLEFT", 128), ("DRIGHT", 128), ("DUD", 128), ("DPAD", 128),
            ("START", 168), ("VIEW", 168),
        };

        static readonly Color Ink = new(0.106f, 0.086f, 0.180f);           // ComicTheme ink family (navy-plum)
        static readonly Color Paper = new(0.86f, 0.83f, 0.92f);           // lavender-grey body
        static readonly Color PaperDark = new(0.72f, 0.68f, 0.82f);
        static readonly Color Body = new(0.25f, 0.21f, 0.38f);            // neutral buttons: plum-navy body, cream letters (reads on paper and HUD)
        static readonly Color BodyLit = new(0.38f, 0.33f, 0.54f);
        static readonly Color Cream = new(0.99f, 0.96f, 0.88f);
        static readonly Color GreenA = new(0.27f, 0.68f, 0.33f);          // hero palette (Grove / Ember / Tide / Spark)
        static readonly Color RedB = new(0.87f, 0.35f, 0.22f);
        static readonly Color BlueX = new(0.24f, 0.50f, 0.80f);
        static readonly Color YellowY = new(0.94f, 0.78f, 0.24f);
        static readonly Color Lit = new(0.94f, 0.78f, 0.24f);

        static Thread worker;
        static volatile bool painted;
        static Color32[] atlasPixels;
        static readonly List<(string name, RectInt rect)> cells = new();
        static TMP_SpriteAsset asset;
        static Texture2D atlas;
        static Material material;

        /// <summary>The sprite asset is registered and tags render (main thread).</summary>
        public static bool Ready
        {
            get
            {
                if (!asset) return false;
                EnsureRegistered();
                return true;
            }
        }

        /// <summary>
        /// TMP resets its sprite-asset registry (<c>MaterialReferenceManager</c>) and its request events at every Play start
        /// (AfterAssembliesLoaded), but with Domain Reload off our asset survives: without this every tag drew as raw
        /// "&lt;sprite=...&gt;" text. Re-registered here (cheap lookup) and at BeforeSceneLoad; the request hook is a fallback.
        /// </summary>
        static void EnsureRegistered()
        {
            if (!MaterialReferenceManager.TryGetSpriteAsset(asset.hashCode, out _)) MaterialReferenceManager.AddSpriteAsset(asset);
            if (!hooked) { TMP_Text.OnSpriteAssetRequest += OnRequest; hooked = true; }
        }

        static bool hooked;
        static TMP_SpriteAsset OnRequest(int hash, string name) => asset && name == AssetName ? asset : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ReRegisterOnPlay()
        {
            hooked = false; // TMP cleared its event list at AfterAssembliesLoaded
            if (asset) EnsureRegistered();
        }
        /// <summary>Test hook: milliseconds the worker spent painting.</summary>
        public static float PaintMs { get; private set; }

        /// <summary>Starts painting on a worker (once per launch; the asset survives Play sessions in the Editor).</summary>
        public static void BeginBuild()
        {
            // Running, or painted and waiting for the upload: nothing to do. A failed run or a lost asset paints again.
            if (asset || (worker != null && worker.IsAlive) || (painted && atlasPixels != null)) return;
            painted = false;
            worker = new Thread(Paint) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "TidyPad glyphs" };
            worker.Start();
        }

        /// <summary>Main thread: uploads the atlas once the worker is done. True on the frame it became ready.</summary>
        public static bool FinishIfReady()
        {
            if (asset || !painted || atlasPixels == null) return false;
            Upload();
            return true;
        }

        /// <summary>Rich text for a glyph ("RT", "A", "DUD" ...).</summary>
        public static string Tag(string glyph) => $"<sprite=\"{AssetName}\" name=\"{glyph}\">";

        // ------------------------------------------------------------ painting (worker)

        static void Paint()
        {
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                lock (cells) cells.Clear();
                var pixels = new Color32[AtlasW * AtlasH];
                int x = Pad, y = Pad; // y from the top of the atlas
                foreach ((string name, int w) in Glyphs)
                {
                    if (x + w + Pad > AtlasW) { x = Pad; y += CellH + Pad * 2; }
                    var vc = new VectorCanvas(Canvas, Vector2.zero, Canvas);
                    Draw(vc, name, w);
                    Color32[] src = vc.ToPixels(); // bottom row first, Canvas x Canvas
                    // The glyph lives in the canvas' top-left w x CellH (authoring is y-down).
                    for (int row = 0; row < CellH; row++)
                    {
                        int srcRow = Canvas - 1 - row;                 // authoring row 'row' from the top
                        int dstRow = AtlasH - 1 - (y + row);           // atlas row, bottom first
                        Array.Copy(src, srcRow * Canvas, pixels, dstRow * AtlasW + x, w);
                    }
                    lock (cells) cells.Add((name, new RectInt(x, AtlasH - (y + CellH), w, CellH)));
                    x += w + Pad * 2;
                }
                atlasPixels = pixels;
                PaintMs = (float)sw.Elapsed.TotalMilliseconds;
                painted = true;
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        static void Draw(VectorCanvas v, string name, int w)
        {
            switch (name)
            {
                case "A": Face(v, GreenA, "A", Color.white); break;
                case "B": Face(v, RedB, "B", Color.white); break;
                case "X": Face(v, BlueX, "X", Color.white); break;
                case "Y": Face(v, YellowY, "Y", Ink); break;
                case "LB": case "RB": Bumper(v, w, name); break;
                case "LT": case "RT": Trigger(v, w, name); break;
                case "LS": Stick(v, "L", false); break;
                case "RS": Stick(v, "R", false); break;
                case "L3": Stick(v, "L3", true); break;
                case "R3": Stick(v, "R3", true); break;
                case "DUP": DPad(v, true, false, false, false); break;
                case "DDOWN": DPad(v, false, true, false, false); break;
                case "DLEFT": DPad(v, false, false, true, false); break;
                case "DRIGHT": DPad(v, false, false, false, true); break;
                case "DUD": DPad(v, true, true, false, false); break;
                case "DPAD": DPad(v, false, false, false, false); break;
                case "START": Pill(v, w, true); break;
                case "VIEW": Pill(v, w, false); break;
            }
        }

        const float Line = 9f, Drop = 6f;

        static void Shadowed(VectorCanvas v, Func<float, string> path, Color fill)
        {
            v.Path(path(Drop)).Fill(Ink);
            v.Path(path(0f)).Fill(fill).Stroke(Ink, Line);
        }

        static void Face(VectorCanvas v, Color fill, string letter, Color letterColor)
        {
            v.Circle(60f + Drop, 60f + Drop, 52f).Fill(Ink);
            v.Circle(60f, 60f, 52f).Fill(fill).Stroke(Ink, Line);
            // A soft highlight arc, the comic "shine".
            v.Path(Arc(60f, 60f, 40f, 200f, 250f)).Stroke(Color.Lerp(fill, Color.white, 0.55f), 7f);
            Letters(v, letter, 60f, 60f, 64f, letterColor);
        }

        static void Bumper(VectorCanvas v, int w, string text)
        {
            float cx = (w - Drop) * 0.5f;
            v.RoundRect(cx + Drop, 62f + Drop, w - 22f, 76f, 26f).Fill(Ink);
            v.RoundRect(cx, 62f, w - 22f, 76f, 26f).Fill(Body).Stroke(Ink, Line);
            Letters(v, text, cx, 62f, 52f, Cream);
        }

        static void Trigger(VectorCanvas v, int w, string text)
        {
            float l = 12f, r = w - 18f, cx = (l + r) * 0.5f;
            string P(float o) => F("M{0} {1} L{0} {2} Q{0} {3} {4} {3} Q{5} {3} {5} {2} L{5} {1} Z",
                                    l + o, 114f + o, 46f + o, 8f + o, cx + o, r + o);
            Shadowed(v, P, Body);
            Letters(v, text, cx, 70f, 52f, Cream);
        }

        static void Stick(VectorCanvas v, string text, bool click)
        {
            v.Circle(60f + Drop, 60f + Drop, 52f).Fill(Ink);
            v.Circle(60f, 60f, 52f).Fill(Body).Stroke(Ink, Line);
            v.Circle(60f, 60f, 40f).Stroke(BodyLit, 6f);
            if (click)
            {
                // Pressed-in stick: a second inner ring + the "3".
                v.Circle(60f, 60f, 45f).Stroke(Cream, 4f);
                Letters(v, text, 60f, 60f, 48f, Cream);
            }
            else Letters(v, text, 60f, 60f, 60f, Cream);
        }

        static void DPad(VectorCanvas v, bool up, bool down, bool left, bool right)
        {
            const float c = 60f, a = 19f, len = 52f;
            // The cross: c-len..c+len both ways, arms 2a wide.
            string P(float o)
            {
                float l = c - len + o, r = c + len + o, t = c - len + o, b = c + len + o, il = c - a + o, ir = c + a + o, it = c - a + o, ib = c + a + o;
                return F("M{0} {1} L{2} {1} L{2} {3} L{4} {3} L{4} {1} L{5} {1} L{5} {6} L{4} {6} L{4} {7} L{2} {7} L{2} {6} L{0} {6} Z",
                         l, it, il, t, ir, r, ib, b);
            }
            v.Path(P(Drop)).Fill(Ink);
            v.Path(P(0f)).Fill(Body);
            if (up) v.RoundRect(c, c - len * 0.55f, a * 2f - 6f, len * 0.8f, 5f).Fill(Lit);
            if (down) v.RoundRect(c, c + len * 0.55f, a * 2f - 6f, len * 0.8f, 5f).Fill(Lit);
            if (left) v.RoundRect(c - len * 0.55f, c, len * 0.8f, a * 2f - 6f, 5f).Fill(Lit);
            if (right) v.RoundRect(c + len * 0.55f, c, len * 0.8f, a * 2f - 6f, 5f).Fill(Lit);
            v.Path(P(0f)).Stroke(Ink, Line);
            v.Circle(c, c, 7f).Fill(BodyLit);
            // Little arrow heads on the lit arms.
            if (up) v.Path(F("M{0} {1} L{2} {3} L{4} {1} Z", c - 9f, c - 30f, c, c - 42f, c + 9f)).Fill(Ink);
            if (down) v.Path(F("M{0} {1} L{2} {3} L{4} {1} Z", c - 9f, c + 30f, c, c + 42f, c + 9f)).Fill(Ink);
            if (left) v.Path(F("M{0} {1} L{2} {3} L{0} {4} Z", c - 30f, c - 9f, c - 42f, c, c + 9f)).Fill(Ink);
            if (right) v.Path(F("M{0} {1} L{2} {3} L{0} {4} Z", c + 30f, c - 9f, c + 42f, c, c + 9f)).Fill(Ink);
        }

        static void Pill(VectorCanvas v, int w, bool start)
        {
            float cx = (w - Drop) * 0.5f;
            v.RoundRect(cx + Drop, 62f + Drop, w - 26f, 78f, 39f).Fill(Ink);
            v.RoundRect(cx, 62f, w - 26f, 78f, 39f).Fill(Body).Stroke(Ink, Line);
            if (start)
            {
                for (int i = -1; i <= 1; i++)
                    v.Path(F("M{0} {1} L{2} {1}", cx - 26f, 62f + i * 16f, cx + 26f)).Stroke(Cream, 9f);
            }
            else
            {
                v.RoundRect(cx - 8f, 55f, 36f, 30f, 5f).Fill(Body).Stroke(Cream, 6f);
                v.RoundRect(cx + 8f, 69f, 36f, 30f, 5f).Fill(Body).Stroke(Cream, 6f);
            }
        }

        // ------------------------------------------------------------ letters (stroked, 6 x 10 unit cells, y down)

        static readonly Dictionary<char, string> Strokes = new()
        {
            ['A'] = "M0 10 L3 0 L6 10 M1.15 6.4 L4.85 6.4",
            ['B'] = "M0 5 L0 0 L3.2 0 Q5.6 0 5.6 2.5 Q5.6 5 3.2 5 L0 5 L0 10 L3.5 10 Q6 10 6 7.5 Q6 5 3.4 5",
            ['X'] = "M0 0 L6 10 M6 0 L0 10",
            ['Y'] = "M0 0 L3 5 L6 0 M3 5 L3 10",
            ['L'] = "M0 0 L0 10 L5.6 10",
            ['R'] = "M0 10 L0 0 L3.3 0 Q6 0 6 2.7 Q6 5.4 3.3 5.4 L0 5.4 M3 5.4 L6 10",
            ['T'] = "M0 0 L6 0 M3 0 L3 10",
            ['3'] = "M0.3 1.3 Q1.4 0 3 0 Q5.8 0 5.8 2.5 Q5.8 4.8 2.7 4.8 Q6 4.8 6 7.4 Q6 10 3 10 Q1.1 10 0 8.6",
        };

        /// <summary>Text centred on (cx, cy), letters <paramref name="h"/> tall: ink outline under the face stroke.</summary>
        static void Letters(VectorCanvas v, string text, float cx, float cy, float h, Color face)
        {
            float s = h / 10f, gap = 2.4f * s, advance = 6f * s + gap;
            float total = text.Length * 6f * s + (text.Length - 1) * gap;
            float x0 = cx - total * 0.5f, y0 = cy - h * 0.5f;
            var sb = new StringBuilder(256);
            for (int i = 0; i < text.Length; i++)
                if (Strokes.TryGetValue(text[i], out string d)) Transform(sb, d, x0 + i * advance, y0, s);
            string path = sb.ToString();
            float stroke = Mathf.Max(6f, h * 0.24f);
            bool light = face.grayscale > 0.5f;
            if (light) v.Path(path).Stroke(Ink, stroke + 8f);
            v.Path(path).Stroke(face, stroke);
        }

        static void Transform(StringBuilder sb, string d, float ox, float oy, float s)
        {
            int i = 0;
            bool isX = true;
            while (i < d.Length)
            {
                char ch = d[i];
                if (char.IsLetter(ch)) { sb.Append(ch).Append(' '); i++; isX = true; continue; }
                if (ch == ' ' || ch == ',') { i++; continue; }
                int b = i;
                if (d[i] == '-') i++;
                while (i < d.Length && (char.IsDigit(d[i]) || d[i] == '.')) i++;
                float n = float.Parse(d.AsSpan(b, i - b), NumberStyles.Float, CultureInfo.InvariantCulture);
                float t = isX ? ox + n * s : oy + n * s;
                sb.Append(t.ToString("0.##", CultureInfo.InvariantCulture)).Append(' ');
                isX = !isX;
            }
        }

        static string Arc(float cx, float cy, float r, float fromDeg, float toDeg)
        {
            var sb = new StringBuilder(128);
            const int n = 10;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, i / (float)n) * Mathf.Deg2Rad;
                sb.Append(i == 0 ? "M" : "L").Append((cx + Mathf.Cos(a) * r).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
                  .Append((cy + Mathf.Sin(a) * r).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ');
            }
            return sb.ToString();
        }

        static string F(string format, params float[] values)
        {
            var o = new object[values.Length];
            for (int i = 0; i < values.Length; i++) o[i] = values[i].ToString("0.##", CultureInfo.InvariantCulture);
            return string.Format(CultureInfo.InvariantCulture, format, o);
        }

        // ------------------------------------------------------------ TMP sprite asset (main thread)

        static void Upload()
        {
            atlas = new Texture2D(AtlasW, AtlasH, TextureFormat.RGBA32, true, false)
            {
                name = "TidyPad Glyphs",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            atlas.SetPixels32(atlasPixels);
            atlas.Apply(true, true);
            atlasPixels = null;

            material = new Material(UnityEngine.UI.Graphic.defaultGraphicMaterial) { name = "TidyPad Glyphs", hideFlags = HideFlags.HideAndDontSave };
            material.mainTexture = atlas;

            asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            asset.name = AssetName;
            asset.hideFlags = HideFlags.HideAndDontSave;
            // A sprite asset with a material but no version is "upgraded" from the legacy list (which would wipe our tables).
            typeof(TMP_Asset).GetField("m_Version", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(asset, "1.1.0");
            asset.spriteSheet = atlas;
            asset.material = material;
            // 88 "points" per 128 px glyph (round 34 follow-up: 112 drew them under the capitals' height next to the text).
            asset.faceInfo = new FaceInfo { pointSize = 88, scale = 1f, lineHeight = 128f, ascentLine = 110f, descentLine = -18f, baseline = 0f };
            lock (cells)
            {
                for (int i = 0; i < cells.Count; i++)
                {
                    RectInt r = cells[i].rect;
                    var glyph = new TMP_SpriteGlyph((uint)i, new GlyphMetrics(r.width, r.height, 2f, 110f, r.width + 8f),
                                                    new GlyphRect(r.x, r.y, r.width, r.height), 1f, 0);
                    asset.spriteGlyphTable.Add(glyph);
                    var ch = new TMP_SpriteCharacter(0xFFFE, asset, glyph) { name = cells[i].name, scale = 1f };
                    asset.spriteCharacterTable.Add(ch);
                }
            }
            asset.UpdateLookupTables();
            EnsureRegistered();
        }
    }
}
