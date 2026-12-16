using System;
using System.Collections.Generic;
using TidyHero.UI;
using UnityEngine;

namespace TidyHero.Upgrades
{
    /// <summary>
    /// The shop icons as flat vector art (solid fills, one ink line with round joins), painted once into a
    /// mipmapped texture by <see cref="VectorCanvas"/> and shared by the shop cards and the power bar.
    /// Authoring space: y-down, the white circle's center at (228, 240), radius ~205; the texture shows <see cref="View"/>.
    /// Our own designs. Freckles keeps his limits: teal mask, one eye patch, violet collar, hexagon + chevron tag.
    /// </summary>
    public static class UpgradeIconArt
    {
        public const string Strength = "strength", Speed = "speed", Vision = "vision", Telekinesis = "telekinesis",
                            VineLasso = "vine", Lightning = "lightning", Freckles = "freckles",
                            BubbleLift = "bubble", HeroDouble = "double", SortingCyclone = "cyclone", TimeOut = "timeout";
        public static readonly string[] All = { Strength, Speed, Vision, Telekinesis, VineLasso, Lightning, Freckles, BubbleLift, HeroDouble, SortingCyclone, TimeOut };

        /// <summary>Locked cards: share of the color taken out, and how far everything moves toward the pale paper.</summary>
        const float MuteDesaturate = 0.72f, MuteFade = 0.2f;
        static readonly Color MutePaper = new(0.93f, 0.92f, 0.94f);
        const string MutedSuffix = "~muted";

        /// <summary>Canvas units the texture covers (centered on the icon rect).</summary>
        public const float UiSize = 128f;

        const int TexSize = 360;
        const float View = 354f;
        static readonly Vector2 ViewMin = new(228f - View * 0.5f, 240f - View * 0.5f);
        const float W = 11.5f, D = 8f;

        static readonly Color Ink = ComicTheme.Ink, White = Color.white;
        static readonly Dictionary<string, Texture2D> Cache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (Texture2D t in Cache.Values)
                if (t != null) UnityEngine.Object.Destroy(t);
            Cache.Clear();
        }

        public static Texture2D Get(string id)
        {
            if (Cache.TryGetValue(id, out Texture2D t) && t != null) return t;
            t = Render(id).ToTexture("Icon_" + id);
            Cache[id] = t;
            return t;
        }

        /// <summary>The muted copy of an icon (locked teaser cards): mostly grey, lighter ink. Painted once, cached.</summary>
        public static Texture2D GetMuted(string id)
        {
            string key = id + MutedSuffix;
            if (Cache.TryGetValue(key, out Texture2D t) && t != null) return t;
            t = Render(id).Mute(MuteDesaturate, MutePaper, MuteFade).ToTexture("Icon_" + key);
            Cache[key] = t;
            return t;
        }

        /// <summary>The muted copy of one of these icon textures (anything else comes back unchanged).</summary>
        public static Texture MutedOf(Texture texture)
        {
            if (!texture) return texture;
            string id = null;
            foreach (KeyValuePair<string, Texture2D> kv in Cache)
                if (kv.Value == texture && !kv.Key.EndsWith(MutedSuffix, StringComparison.Ordinal)) { id = kv.Key; break; }
            return id != null ? GetMuted(id) : texture; // after the loop: GetMuted adds to the cache
        }

        public static VectorCanvas Render(string id, int size = TexSize)
        {
            var v = new VectorCanvas(size, ViewMin, View);
            switch (id)
            {
                case Strength: DrawStrength(v); break;
                case Speed: DrawSpeed(v); break;
                case Vision: DrawVision(v); break;
                case Telekinesis: DrawTelekinesis(v); break;
                case VineLasso: DrawVine(v); break;
                case Lightning: DrawLightning(v); break;
                case Freckles: DrawFreckles(v); break;
                case BubbleLift: DrawBubbleLift(v); break;
                case HeroDouble: DrawHeroDouble(v); break;
                case SortingCyclone: DrawCyclone(v); break;
                case TimeOut: DrawTimeOut(v); break;
                default: throw new ArgumentException("Unknown icon " + id);
            }
            return v;
        }

        static Color Hex(int rgb) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        static void Shape(VectorCanvas v, string d, Color fill, float line = W) => v.Path(d).Fill(fill).Stroke(Ink, line);
        static void Line(VectorCanvas v, string d, float width = W) => v.Path(d).Stroke(Ink, width);

        static void Sparkle(VectorCanvas v, float x, float y, float r, Color c)
        {
            float k = r * 0.14f;
            v.Path($"M{F(x)} {F(y - r)} Q{F(x + k)} {F(y - k)} {F(x + r)} {F(y)} Q{F(x + k)} {F(y + k)} {F(x)} {F(y + r)} " +
                   $"Q{F(x - k)} {F(y + k)} {F(x - r)} {F(y)} Q{F(x - k)} {F(y - k)} {F(x)} {F(y - r)} Z").Fill(c);
        }

        static string F(float n) => n.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        // ------------------------------------------------------------ Super Strength

        static void DrawStrength(VectorCanvas v)
        {
            Color skin = Hex(0xF7CBA4), shade = Hex(0xE6A873), light = Hex(0xFFF1E2);
            const string arm =
                "M134 138 C134 120 148 112 166 112 L214 112 C232 112 241 124 240 140 C239 158 230 168 222 178 " +
                "C216 196 213 214 214 236 C232 212 262 198 292 200 C332 203 360 236 359 276 L359 349 L148 349 " +
                "C124 349 110 332 115 306 C122 268 134 232 137 196 C138 176 134 160 134 138 Z";

            v.Path(arm).Fill(skin).BeginClip();
            v.Path("M90 324 C180 326 290 314 372 284 L372 366 L90 366 Z").Fill(shade);
            v.Path("M246 216 C268 198 312 198 338 228 C342 236 336 240 328 234 C304 214 274 212 252 224 C244 228 240 221 246 216 Z").Fill(light);
            v.EndClip();
            v.Path(arm).Stroke(Ink, W);

            Line(v, "M236 250 C252 222 300 220 324 246", D + 1f);
            Line(v, "M176 122 L176 146", D);
            Line(v, "M202 122 L202 146", D);
            Line(v, "M150 146 L226 146", D);

            Line(v, "M284 130 L280 168");
            Line(v, "M344 152 L320 184");
            Line(v, "M380 200 L346 216");
        }

        // ------------------------------------------------------------ Super Speed

        static void DrawSpeed(VectorCanvas v)
        {
            Color red = Hex(0xE5484D), feather = Hex(0xF4F1EC);

            Shape(v, "M178 238 C140 226 102 194 88 152 C128 156 168 190 178 238 Z", feather, D + 1f);
            Line(v, "M166 222 C146 202 124 182 106 168", 4.5f);
            Shape(v, "M186 210 C152 184 124 148 128 114 C162 132 192 170 186 210 Z", feather, D + 1f);
            Line(v, "M178 192 C164 170 150 150 138 132", 4.5f);

            const string shoe =
                "M146 292 L150 238 C151 224 160 215 170 208 L176 176 C177 168 183 164 190 164 L238 164 " +
                "C246 164 250 168 252 176 C256 196 266 208 282 216 C306 228 336 236 350 258 C356 268 360 280 360 292 Z";
            Shape(v, shoe, red);
            Line(v, "M186 186 L240 186", D);
            Line(v, "M180 208 L246 208", D);
            Line(v, "M270 208 L256 224", D);
            Line(v, "M292 220 L278 236", D);

            v.Path("M202 240 L228 260 L202 280").Stroke(White, 10f);
            v.Path("M240 240 L266 260 L240 280").Stroke(White, 10f);

            Shape(v, "M122 292 L370 292 C382 292 385 304 376 312 L358 326 C354 329 350 330 344 330 L146 330 C140 330 136 328 132 324 L116 308 C108 300 112 292 122 292 Z", White);

            Line(v, "M80 270 L114 270");
            Line(v, "M86 310 L114 310");
        }

        // ------------------------------------------------------------ Super Vision

        static void DrawVision(VectorCanvas v)
        {
            Color blue = Hex(0x3D86DC);
            const string eye = "M94 252 C136 208 182 185 232 185 C282 185 328 208 370 252 C328 296 282 319 232 319 C182 319 136 296 94 252 Z";

            v.Path(eye).Fill(White);
            v.Circle(232, 252, 56).Fill(blue).Stroke(Ink, W);
            v.Circle(232, 251, 25).Fill(Ink);
            v.Circle(249, 234, 11).Fill(White);
            v.Path(eye).Stroke(Ink, W + 0.5f);

            Line(v, "M102 170 L130 192");
            Line(v, "M158 124 L175 156");
            Line(v, "M232 108 L232 146");
            Line(v, "M306 122 L287 156");
            Line(v, "M362 170 L334 192");
        }

        // ------------------------------------------------------------ Telekinesis

        static void DrawTelekinesis(VectorCanvas v)
        {
            Color violet = Hex(0x8E5CD9), yellow = Hex(0xF6C244), glove = White;

            v.RoundRect(232, 138, 70, 72, 9f, -13f).Fill(yellow).Stroke(Ink, W);
            Line(v, "M222 112 L232 160", D + 1f);
            Line(v, "M244 108 L254 156", D + 1f);

            v.Path("M176 181 L190 186 M210 191 L226 193 M246 193 L262 191 M282 186 L296 181").Stroke(violet, 7.5f);
            v.Path("M156 198 C190 224 276 224 310 198").Stroke(violet, 9f);

            Sparkle(v, 130, 132, 23, Ink);
            Sparkle(v, 332, 160, 18, Ink);

            // Fingers as capsules: one ink pass, then one white pass, so the outline is a single clean union.
            const string fingers = "M206 300 L206 252 M232 300 L232 238 M258 300 L258 242 M283 300 L283 258 M212 322 L164 276";
            const string palm = "M197 296 L292 296 L292 318 C292 332 285 340 280 348 L208 348 C203 340 197 332 197 318 Z";
            v.Path(fingers).Stroke(Ink, 36f);
            v.Path(palm).Fill(Ink).Stroke(Ink, 20f);
            v.Path(fingers).Stroke(glove, 18f);
            v.Path(palm).Fill(glove);
            Line(v, "M216 326 C232 333 256 332 274 322", D);

            v.RoundRect(242, 359, 122, 40, 11f).Fill(violet).Stroke(Ink, W);
        }

        // ------------------------------------------------------------ Vine Lasso

        static void Leaf(VectorCanvas v, float cx, float cy, float len, float wide, float deg, Color fill)
        {
            float c = Mathf.Cos(deg * Mathf.Deg2Rad), s = Mathf.Sin(deg * Mathf.Deg2Rad);
            string P(float x, float y) => $"{F(cx + x * c - y * s)} {F(cy + x * s + y * c)}";
            float l = len * 0.5f, w = wide * 0.5f;
            v.Path($"M{P(-l, 0)} C{P(-l * 0.5f, -w * 1.25f)} {P(l * 0.45f, -w * 1.05f)} {P(l, 0)} " +
                   $"C{P(l * 0.45f, w * 1.05f)} {P(-l * 0.5f, w * 1.25f)} {P(-l, 0)} Z").Fill(fill).Stroke(Ink, 7.5f);
            v.Path($"M{P(-l * 0.62f, 0)} L{P(l * 0.55f, 0)}").Stroke(Hex(0x2F8A45), 3.4f);
        }

        static void DrawVine(VectorCanvas v)
        {
            Color vine = Hex(0x3FA651), dark = Hex(0x25793A), leaf = Hex(0x8FD56F);
            const string tail = "M170 218 C150 246 148 266 170 280 C190 294 184 310 158 312 C124 316 106 342 120 364 C136 386 186 380 206 352 C218 332 196 314 166 326";

            Line(v, "M183 97 C142 106 112 130 98 168", 7f);

            v.Path(tail).Stroke(Ink, 27f);
            v.Path(tail).Stroke(vine, 15f);
            v.Path(tail).Dashed(dark, 3.2f, 8f, 8f);

            v.Ellipse(268, 188, 112, 70, -14f).Stroke(Ink, 35f);
            v.Ellipse(268, 188, 112, 70, -14f).Stroke(vine, 22f);
            v.Ellipse(268, 188, 112, 70, -14f).Dashed(dark, 3.4f, 10f, 9f);

            v.RoundRect(172, 216, 34, 34, 7f, 38f).Fill(vine).Stroke(Ink, 7.5f);

            Leaf(v, 240, 100, 52, 32, -62f, leaf);
            Leaf(v, 366, 218, 50, 32, 74f, leaf);
            Leaf(v, 296, 282, 50, 32, 74f, leaf);
            Leaf(v, 140, 280, 54, 32, 170f, leaf);
            Leaf(v, 366, 136, 40, 26, -40f, leaf);
        }

        // ------------------------------------------------------------ Lightning Delivery

        static void DrawLightning(VectorCanvas v)
        {
            Color front = Hex(0xE9B76C), top = Hex(0xF4D398), side = Hex(0xCB9148), bolt = Hex(0xF7C93E);

            Line(v, "M85 227 L146 227");
            Line(v, "M100 266 L156 266");
            Line(v, "M85 305 L140 305");
            Line(v, "M126 348 L140 368", D + 1f);
            Line(v, "M149 340 L156 368", D + 1f);

            Shape(v, "M316 202 L347 146 L360 286 L322 336 Z", side);
            Shape(v, "M158 214 L236 166 L347 146 L316 202 Z", top);
            Shape(v, "M158 214 L316 202 L322 336 L176 351 Z", front);
            Line(v, "M250 163 L226 208", D);
            Line(v, "M272 159 L250 206", D);

            Shape(v, "M262 224 L206 292 L240 290 L222 336 L286 262 L250 264 L276 224 Z", bolt, D + 1f);
            Shape(v, "M356 88 L330 120 L346 120 L334 148 L370 110 L353 111 L368 88 Z", bolt, 5.5f);
        }

        // ------------------------------------------------------------ Freckles

        static void DrawFreckles(VectorCanvas v)
        {
            Color coat = Hex(0xFBF6EA), muzzle = Hex(0xF4E7D2), spot = Hex(0x2B2940), teal = Hex(0x22AFA5),
                  violet = Hex(0x7E3F9E), tag = Hex(0xF0D993), tongue = Hex(0xEF8FA0);

            // Bow tie and collar under the chin.
            Shape(v, "M226 352 L178 330 C170 346 170 366 178 384 Z", teal, D + 1f);
            Shape(v, "M234 352 L282 330 C290 346 290 366 282 384 Z", teal, D + 1f);

            // Floppy ears.
            Shape(v, "M166 168 C136 158 106 186 102 226 C99 258 114 284 134 282 C154 280 166 244 170 210 Z", spot);
            Shape(v, "M294 168 C324 158 354 186 358 226 C361 258 346 284 326 282 C306 280 294 244 290 210 Z", spot);

            const string head =
                "M164 196 C166 158 196 140 230 140 C264 140 294 158 296 196 L298 250 C300 292 270 326 230 326 C190 326 160 292 162 250 Z";
            v.Path(head).Fill(coat).BeginClip();
            v.Circle(198, 164, 8).Fill(spot);
            v.Circle(258, 158, 6).Fill(spot);
            v.Circle(284, 178, 7).Fill(spot);
            v.Circle(176, 292, 7).Fill(spot);
            v.Circle(286, 286, 8).Fill(spot);
            v.Circle(272, 308, 5).Fill(spot);
            v.Path("M140 204 C180 198 280 198 320 204 L320 246 C280 240 180 240 140 246 Z").Fill(teal);
            v.Path("M140 204 C180 198 280 198 320 204 M320 246 C280 240 180 240 140 246").Stroke(Ink, D);
            // The one eye patch: an irregular Dalmatian blotch over the mask on his right eye.
            v.Path("M160 204 C176 188 212 190 222 210 C230 230 216 252 194 252 C176 252 158 240 156 224 Z").Fill(spot);
            v.EndClip();

            v.Ellipse(195, 225, 15, 13).Fill(White).Stroke(Ink, 4.5f);
            v.Ellipse(265, 225, 15, 13).Fill(White).Stroke(Ink, 4.5f);
            v.Circle(197, 226, 7).Fill(Ink);
            v.Circle(267, 226, 7).Fill(Ink);
            v.Circle(200, 222, 2.6f).Fill(White);
            v.Circle(270, 222, 2.6f).Fill(White);

            v.Path(head).Stroke(Ink, W);

            v.Ellipse(230, 282, 43, 33).Fill(muzzle).Stroke(Ink, D);
            v.Path("M218 262 C222 256 238 256 242 262 C244 268 236 275 230 276 C224 275 216 268 218 262 Z").Fill(Ink);
            Line(v, "M230 276 L230 288", 4.5f);
            v.Path("M222 296 C224 306 236 306 238 296 Z").Fill(tongue).Stroke(Ink, 3.5f);
            Line(v, "M210 288 C216 298 226 297 230 288 C234 297 244 298 250 288", 4.5f);

            // Violet collar with the hexagon + chevron tag.
            v.RoundRect(230, 331, 86, 15, 7f).Fill(violet).Stroke(Ink, 6f);
            Shape(v, "M230 337 L245 345.5 L245 362.5 L230 371 L215 362.5 L215 345.5 Z", tag, 5f);
            v.Path("M222 358 L230 350 L238 358").Stroke(violet, 4.6f);
        }

        // ============================================================ Teaser cards (full game, effects not made yet)

        /// <summary>Pointy-top hexagon path.</summary>
        static string HexPath(float cx, float cy, float r)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 6; i++)
            {
                float a = (-90f + 60f * i) * Mathf.Deg2Rad;
                sb.Append(i == 0 ? "M" : " L").Append(F(cx + Mathf.Cos(a) * r)).Append(' ').Append(F(cy + Mathf.Sin(a) * r));
            }
            return sb.Append(" Z").ToString();
        }

        // ------------------------------------------------------------ Bubble Lift: a dumbbell floating up in a bubble

        static void DrawBubbleLift(VectorCanvas v)
        {
            Color water = Hex(0xCBE9FA), shade = Hex(0xA4D4F2), plate = Hex(0xE5484D), steel = Hex(0xC3CAD6);

            // Small bubbles rising beside it.
            v.Circle(110, 322, 21).Fill(water).Stroke(Ink, D);
            v.Circle(104, 315, 6).Fill(White);
            v.Circle(354, 312, 15).Fill(water).Stroke(Ink, D);
            v.Circle(380, 250, 10).Fill(water).Stroke(Ink, 6f);

            // The big bubble: pale water, a deeper crescent at the lower right.
            v.Circle(228, 214, 124).Fill(shade).BeginClip();
            v.Circle(214, 198, 118).Fill(water);
            v.EndClip();

            // The item inside: a dumbbell, tilted.
            v.RoundRect(228, 222, 150, 20, 10f, -18f).Fill(steel).Stroke(Ink, D);
            v.RoundRect(262.2f, 210.9f, 24, 64, 8f, -18f).Fill(plate).Stroke(Ink, D);
            v.RoundRect(193.8f, 233.1f, 24, 64, 8f, -18f).Fill(plate).Stroke(Ink, D);
            v.RoundRect(285.1f, 203.5f, 30, 88, 10f, -18f).Fill(plate).Stroke(Ink, D + 1f);
            v.RoundRect(170.9f, 240.5f, 30, 88, 10f, -18f).Fill(plate).Stroke(Ink, D + 1f);

            // Glints, then the bubble's ink.
            v.Path("M144 170 C158 138 186 116 218 108").Stroke(White, 13f);
            v.Circle(134, 200, 7).Fill(White);
            v.Circle(228, 214, 124).Stroke(Ink, W);

            // Lift lines under it.
            Line(v, "M196 354 L196 380", D);
            Line(v, "M228 352 L228 392", D);
            Line(v, "M260 354 L260 380", D);
        }

        // ------------------------------------------------------------ Hero Double: a hero and the hologram copy behind

        /// <summary>Head-and-shoulders bust body: shoulders at <paramref name="y0"/>, cut flat at <paramref name="bottom"/>.</summary>
        static string Bust(float cx, float y0, float bottom) =>
            $"M{F(cx - 64)} {F(bottom)} L{F(cx - 64)} {F(y0 + 44)} C{F(cx - 64)} {F(y0 + 14)} {F(cx - 42)} {F(y0)} {F(cx - 16)} {F(y0)} " +
            $"L{F(cx + 16)} {F(y0)} C{F(cx + 42)} {F(y0)} {F(cx + 64)} {F(y0 + 14)} {F(cx + 64)} {F(y0 + 44)} L{F(cx + 64)} {F(bottom)} Z";

        static void DrawHeroDouble(VectorCanvas v)
        {
            Color holo = Hex(0xE6D9F8), scan = Hex(0xCDB5EE), glow = Hex(0x9A63D8), suit = Hex(0x7E3F9E), skin = Hex(0xF7CBA4),
                  mask = Hex(0x4A2768), hair = Hex(0x5B3A2E), gold = Hex(0xF0C63E);
            const float bottom = 362f;

            // The hologram double, behind: pale violet, scanlines, a dashed glowing outline.
            const float hx = 290f, hy = 96f;
            string hBody = Bust(hx, hy + 88f, bottom);
            v.Path(hBody).Fill(holo).BeginClip();
            for (float y = hy + 100f; y < bottom; y += 18f) v.Path($"M{F(hx - 70)} {F(y)} L{F(hx + 70)} {F(y)}").Stroke(scan, 5f);
            v.EndClip();
            v.Circle(hx, hy + 40f, 40f).Fill(holo).BeginClip();
            for (float y = hy + 8f; y < hy + 82f; y += 18f) v.Path($"M{F(hx - 46)} {F(y)} L{F(hx + 46)} {F(y)}").Stroke(scan, 5f);
            v.EndClip();
            v.Path(hBody).Dashed(glow, 7f, 15f, 9f);
            v.Circle(hx, hy + 40f, 40f).Dashed(glow, 7f, 15f, 9f);
            v.Circle(hx - 14f, hy + 38f, 5f).Fill(glow);
            v.Circle(hx + 14f, hy + 38f, 5f).Fill(glow);
            Sparkle(v, 368, 104, 20, glow);
            Sparkle(v, 378, 300, 13, glow);

            // The hero, in front: Team violet suit with the hexagon + chevron, eye mask.
            const float cx = 176f, ty = 112f;
            v.Path(Bust(cx, ty + 88f, bottom)).Fill(suit).Stroke(Ink, W);
            Shape(v, HexPath(cx, ty + 152f, 24f), gold, D);
            v.Path($"M{F(cx - 11)} {F(ty + 159)} L{F(cx)} {F(ty + 147)} L{F(cx + 11)} {F(ty + 159)}").Stroke(suit, 6f);
            v.RoundRect(cx, ty + 84f, 34, 22, 6f).Fill(skin).Stroke(Ink, D);
            v.Circle(cx, ty + 40f, 42f).Fill(skin).BeginClip();
            v.Circle(cx + 6f, ty - 6f, 44f).Fill(hair);
            v.RoundRect(cx, ty + 38f, 100, 22, 6f).Fill(mask);
            v.EndClip();
            v.Ellipse(cx - 15f, ty + 38f, 8f, 5.5f).Fill(White);
            v.Ellipse(cx + 15f, ty + 38f, 8f, 5.5f).Fill(White);
            v.Circle(cx, ty + 40f, 42f).Stroke(Ink, W);
            Line(v, $"M{F(cx - 11)} {F(ty + 60)} C{F(cx - 4)} {F(ty + 67)} {F(cx + 4)} {F(ty + 67)} {F(cx + 11)} {F(ty + 60)}", 5f);
        }

        // ------------------------------------------------------------ Sorting Cyclone: a whirlwind, items flying, neat piles below

        static void DrawCyclone(VectorCanvas v)
        {
            Color wind = Hex(0xA6E6DA), top = Hex(0xD3F4EE), box = Hex(0xF0C63E), ball = Hex(0xE5484D), gem = Hex(0x3D80CC);
            const string funnel =
                "M100 116 C150 136 312 136 362 116 C356 160 322 186 292 208 C266 228 252 258 248 292 C246 318 240 334 232 344 " +
                "C224 334 218 318 216 292 C212 258 196 230 170 210 C138 186 106 160 100 116 Z";

            Shape(v, funnel, wind);
            v.Ellipse(231, 116, 131, 24).Fill(top).Stroke(Ink, D);
            Line(v, "M118 156 C170 176 292 176 344 154", D);
            Line(v, "M156 198 C196 214 268 212 306 194", D);
            Line(v, "M194 240 C214 250 248 250 266 238", D - 1f);
            Line(v, "M214 284 C224 290 240 290 250 282", 6f);

            // Items it whirls around.
            v.RoundRect(82, 196, 34, 34, 6f, 22f).Fill(box).Stroke(Ink, D);
            v.Circle(376, 184, 17).Fill(ball).Stroke(Ink, D);
            Shape(v, HexPath(362, 254, 17), gem, D - 1f);
            Line(v, "M96 160 C84 168 76 178 72 190", 6f);
            Line(v, "M372 222 C380 230 382 238 380 246", 6f);

            // ...and drops them in neat piles, one family each.
            v.RoundRect(132, 352, 52, 32, 6f).Fill(box).Stroke(Ink, D);
            v.RoundRect(132, 320, 52, 32, 6f).Fill(box).Stroke(Ink, D);
            v.Circle(312, 352, 17).Fill(ball).Stroke(Ink, D);
            v.Circle(348, 352, 17).Fill(ball).Stroke(Ink, D);
            v.Circle(330, 322, 17).Fill(ball).Stroke(Ink, D);
            Line(v, "M94 374 L170 374", D);
            Line(v, "M286 374 L374 374", D);
        }

        // ------------------------------------------------------------ Time Out: a stopwatch on pause, a ball hanging in the air

        static void DrawTimeOut(VectorCanvas v)
        {
            Color amber = Hex(0xF2A93B), face = Hex(0xFFF4DC), deep = Hex(0xC97F1E), blue = Hex(0x3D80CC);

            // Side button, stem and crown (the case covers their bottoms).
            v.RoundRect(318, 140, 30, 22, 6f, 42f).Fill(amber).Stroke(Ink, D);
            v.RoundRect(228, 124, 22, 30, 4f).Fill(deep).Stroke(Ink, D);
            v.RoundRect(228, 102, 52, 26, 8f).Fill(amber).Stroke(Ink, W);

            v.Circle(228, 246, 120).Fill(amber).Stroke(Ink, W);
            v.Circle(228, 246, 94).Fill(face).Stroke(Ink, D);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a);
                bool major = i % 3 == 0;
                float r0 = major ? 68f : 76f, r1 = 84f;
                Line(v, $"M{F(228 + s * r0)} {F(246 - c * r0)} L{F(228 + s * r1)} {F(246 - c * r1)}", major ? D : 5f);
            }

            // Pause.
            v.RoundRect(206, 246, 24, 72, 8f).Fill(Ink);
            v.RoundRect(250, 246, 24, 72, 8f).Fill(Ink);

            // A falling ball, stopped in mid-air.
            v.Path("M86 254 L86 298").Dashed(Ink, 5f, 8f, 8f);
            v.Circle(86, 322, 19).Fill(blue).Stroke(Ink, D);
            Sparkle(v, 364, 96, 22, Ink);
            Sparkle(v, 378, 340, 15, Ink);
        }
    }
}
