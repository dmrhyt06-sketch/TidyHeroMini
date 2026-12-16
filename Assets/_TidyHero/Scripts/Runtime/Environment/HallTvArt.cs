using System.Globalization;
using System.Text;
using TidyHero.UI;
using UnityEngine;

namespace TidyHero.Environment
{
    /// <summary>
    /// The SKY 88 NEWS picture cards: one flat comic illustration per news topic (sky, skyline, the event), painted once by
    /// <see cref="VectorCanvas"/> on a worker thread (pure math, no Unity calls) and uploaded later. Authoring space 0..100,
    /// y down; the card shows y 17..83 (the RawImage's uvRect). Our own shapes: no real logos, no copied creature designs.
    /// </summary>
    public static class HallTvArt
    {
        public const int Size = 320;
        static readonly Color Ink = new(0.07f, 0.06f, 0.12f);

        public static Color32[] Paint(HallTv.NewsTopic topic)
        {
            var v = new VectorCanvas(Size, Vector2.zero, 100f);
            switch (topic)
            {
                case HallTv.NewsTopic.CreatureHexfin:
                    Sky(v, C(0.42f, 0.6f, 0.86f), C(0.66f, 0.8f, 0.95f)); Skyline(v, C(0.33f, 0.27f, 0.5f));
                    Creature(v, C(0.2f, 0.2f, 0.32f), C(0.4f, 0.9f, 0.9f), C(0.8f, 0.86f, 0.95f), false); break;
                case HallTv.NewsTopic.CreatureSickleclaw:
                    Sky(v, C(0.55f, 0.5f, 0.82f), C(0.92f, 0.72f, 0.62f)); Skyline(v, C(0.3f, 0.22f, 0.42f));
                    Creature(v, C(0.62f, 0.14f, 0.2f), C(1f, 0.72f, 0.2f), C(0.25f, 0.18f, 0.32f), false); break;
                case HallTv.NewsTopic.CreatureGlimmerwhip:
                    Sky(v, C(0.25f, 0.32f, 0.62f), C(0.5f, 0.62f, 0.86f)); Skyline(v, C(0.2f, 0.18f, 0.38f));
                    Creature(v, C(0.12f, 0.45f, 0.48f), C(1f, 0.5f, 0.7f), C(0.85f, 0.95f, 0.9f), true); break;
                case HallTv.NewsTopic.Explosion:
                    Sky(v, C(0.48f, 0.6f, 0.85f), C(0.9f, 0.76f, 0.6f)); Explosion(v); break;
                case HallTv.NewsTopic.BattleLive:
                case HallTv.NewsTopic.BattleHeroWins: Sky(v, C(0.4f, 0.55f, 0.85f), C(0.9f, 0.8f, 0.6f)); Skyline(v, C(0.33f, 0.27f, 0.5f)); Battle(v, true); break;
                case HallTv.NewsTopic.BattleVillainWins: Sky(v, C(0.36f, 0.3f, 0.55f), C(0.75f, 0.5f, 0.55f)); Skyline(v, C(0.25f, 0.2f, 0.38f)); Battle(v, false); break;
                case HallTv.NewsTopic.HeroFlyby: Sky(v, C(0.4f, 0.62f, 0.9f), C(0.72f, 0.86f, 0.98f)); Skyline(v, C(0.33f, 0.27f, 0.5f)); Flyby(v); break;
                case HallTv.NewsTopic.HeroWave: Sky(v, C(0.45f, 0.65f, 0.92f), C(0.75f, 0.88f, 1f)); Wave(v); break;
                case HallTv.NewsTopic.Helicopter: Sky(v, C(0.42f, 0.62f, 0.9f), C(0.74f, 0.86f, 0.98f)); Skyline(v, C(0.33f, 0.27f, 0.5f)); Helicopter(v); break;
                case HallTv.NewsTopic.SkyBase: Sky(v, C(0.45f, 0.58f, 0.86f), C(0.86f, 0.8f, 0.72f)); Skyline(v, C(0.33f, 0.27f, 0.5f)); SkyBase(v); break;
                case HallTv.NewsTopic.Birds: Sky(v, C(0.45f, 0.66f, 0.92f), C(0.78f, 0.9f, 1f)); Skyline(v, C(0.33f, 0.27f, 0.5f)); Birds(v); break;
                case HallTv.NewsTopic.Storm: Sky(v, C(0.22f, 0.22f, 0.36f), C(0.38f, 0.38f, 0.52f)); Skyline(v, C(0.16f, 0.14f, 0.26f)); Storm(v, true); break;
                case HallTv.NewsTopic.Drizzle: Sky(v, C(0.5f, 0.56f, 0.7f), C(0.68f, 0.72f, 0.82f)); Skyline(v, C(0.3f, 0.28f, 0.44f)); Storm(v, false); break;
                case HallTv.NewsTopic.FogBank: Sky(v, C(0.78f, 0.8f, 0.86f), C(0.9f, 0.9f, 0.92f)); Skyline(v, C(0.62f, 0.6f, 0.72f)); Fog(v); break;
                default: Sky(v, C(0.45f, 0.68f, 0.95f), C(0.8f, 0.92f, 1f)); Rainbow(v); Skyline(v, C(0.33f, 0.27f, 0.5f)); break;
            }
            return v.ToPixels();
        }

        static Color C(float r, float g, float b, float a = 1f) => new(r, g, b, a);
        static string F(float x) => x.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>SVG ellipse (4 cubic arcs) to combine several shapes into one path (Ellipse() replaces the path).</summary>
        static string E(float cx, float cy, float rx, float ry)
        {
            const float k = 0.5523f;
            return $"M{F(cx + rx)} {F(cy)} C{F(cx + rx)} {F(cy + ry * k)} {F(cx + rx * k)} {F(cy + ry)} {F(cx)} {F(cy + ry)} " +
                   $"C{F(cx - rx * k)} {F(cy + ry)} {F(cx - rx)} {F(cy + ry * k)} {F(cx - rx)} {F(cy)} " +
                   $"C{F(cx - rx)} {F(cy - ry * k)} {F(cx - rx * k)} {F(cy - ry)} {F(cx)} {F(cy - ry)} " +
                   $"C{F(cx + rx * k)} {F(cy - ry)} {F(cx + rx)} {F(cy - ry * k)} {F(cx + rx)} {F(cy)} Z ";
        }

        /// <summary>Fill a union of shapes with one clean outer ink line (ink first, the fill covers the inner lines).</summary>
        static void Blob(VectorCanvas v, string path, Color c, float ink = 1f)
        {
            v.Path(path).Stroke(Ink, ink * 2f).Fill(c);
        }

        static void Sky(VectorCanvas v, Color top, Color bottom)
        {
            const int bands = 10;
            for (int i = 0; i < bands; i++)
            {
                float y0 = i * 10f, y1 = y0 + 10.5f;
                v.Path($"M0 {F(y0)} L100 {F(y0)} L100 {F(y1)} L0 {F(y1)} Z").Fill(Color.Lerp(top, bottom, i / (bands - 1f)));
            }
        }

        /// <summary>A row of towers at the bottom of the card with a few lit windows.</summary>
        static void Skyline(VectorCanvas v, Color c)
        {
            float[] xs = { 0, 9, 16, 27, 35, 46, 53, 63, 70, 81, 88, 100 };
            float[] hs = { 66, 58, 70, 61, 54, 64, 57, 68, 60, 55, 63 };
            var sb = new StringBuilder();
            for (int i = 0; i < hs.Length; i++)
                sb.Append($"M{F(xs[i])} 100 L{F(xs[i])} {F(hs[i])} L{F(xs[i + 1])} {F(hs[i])} L{F(xs[i + 1])} 100 Z ");
            v.Path(sb.ToString()).Fill(c).Stroke(Ink, 1.2f);
            Color win = C(1f, 0.86f, 0.45f, 0.85f);
            for (int i = 0; i < hs.Length; i++)
                for (float y = hs[i] + 3f; y < 82f; y += 5f)
                    for (float x = xs[i] + 2f; x < xs[i + 1] - 2f; x += 3.5f)
                        if (((int)(x * 7 + y * 3 + i) % 5) == 0) v.Path($"M{F(x)} {F(y)} L{F(x + 1.4f)} {F(y)} L{F(x + 1.4f)} {F(y + 2f)} L{F(x)} {F(y + 2f)} Z").Fill(win);
        }

        static void Burst(VectorCanvas v, float cx, float cy, float r0, float r1, int n, float rot, Color c)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < n * 2; i++)
            {
                float a = (rot + i * 180f / n) * Mathf.Deg2Rad, r = (i & 1) == 0 ? r0 : r1;
                sb.Append(i == 0 ? "M" : "L").Append(F(cx + Mathf.Cos(a) * r)).Append(' ').Append(F(cy + Mathf.Sin(a) * r)).Append(' ');
            }
            sb.Append('Z');
            v.Path(sb.ToString()).Fill(c).Stroke(Ink, 1f);
        }

        static void Cloud(VectorCanvas v, float cx, float cy, float s, Color c)
        {
            Blob(v, E(cx - 8f * s, cy + 2f * s, 8f * s, 6f * s) + E(cx, cy - 3f * s, 10f * s, 8f * s) + E(cx + 9f * s, cy + 1f * s, 8f * s, 6.5f * s)
                    + E(cx, cy + 4f * s, 14f * s, 5f * s), c);
        }

        // ---------------- topics ----------------

        static void Creature(VectorCanvas v, Color body, Color glow, Color belly, bool eel)
        {
            const string spine = "M6 50 C 20 34, 34 60, 50 44 C 62 32, 74 40, 88 30";
            if (!eel)
            {
                // wings: two tattered triangles behind the body
                v.Path("M36 48 L44 22 L50 30 L55 20 L58 42 Z").Fill(ComicKit.Shade(body, 0.75f)).Stroke(Ink, 1.2f);
                v.Path("M52 42 L66 18 L68 28 L74 22 L70 40 Z").Fill(ComicKit.Shade(body, 0.85f)).Stroke(Ink, 1.2f);
            }
            else
            {
                // trailing streamers with lanterns
                v.Path("M10 50 C 6 58, 12 64, 8 70").Stroke(glow, 1.4f);
                v.Path("M20 46 C 18 56, 24 60, 20 68").Stroke(glow, 1.4f);
                Blob(v, E(8f, 70f, 2.2f, 2.2f) + E(20f, 68f, 2.2f, 2.2f), glow, 0.6f);
            }
            v.Path(spine).Stroke(Ink, 13f).Stroke(body, 10f);
            v.Path("M8 52 C 22 37, 35 62, 50 47 C 62 35, 74 43, 87 33").Stroke(belly, 3f);
            v.Path(spine).Dashed(glow, 1.6f, 2f, 5f);
            // head: a blunt wedge with a glowing eye and a few teeth
            v.Path("M84 24 L97 29 L84 37 Z").Fill(body).Stroke(Ink, 1.2f);
            v.Path("M87 33 L89 36 L90 33 L92 35 L93 32").Stroke(C(1f, 1f, 1f), 0.9f);
            v.Path(E(88.5f, 28.5f, 1.8f, 1.8f)).Fill(glow).Stroke(Ink, 0.6f);
            if (!eel)
                for (int i = 0; i < 4; i++) // dorsal fins
                {
                    float x = 22f + i * 14f, y = i % 2 == 0 ? 42f : 46f;
                    v.Path($"M{F(x)} {F(y)} L{F(x + 3f)} {F(y - 7f)} L{F(x + 6f)} {F(y - 1f)} Z").Fill(ComicKit.Shade(body, 0.7f)).Stroke(Ink, 0.8f);
                }
        }

        static void Explosion(VectorCanvas v)
        {
            Skyline(v, C(0.33f, 0.27f, 0.5f));
            v.Path("M44 100 L44 42 L62 42 L62 100 Z").Fill(C(0.42f, 0.36f, 0.6f)).Stroke(Ink, 1.2f); // the tower that got hit
            Color plum = C(0.36f, 0.24f, 0.42f);
            Blob(v, E(48f, 24f, 8f, 8f) + E(58f, 20f, 9f, 9f) + E(66f, 27f, 7f, 7f) + E(54f, 30f, 8f, 8f), plum);
            Burst(v, 53f, 40f, 22f, 11f, 12, 8f, C(0.86f, 0.16f, 0.12f));
            Burst(v, 53f, 40f, 16f, 8f, 10, 20f, C(1f, 0.55f, 0.12f));
            Burst(v, 53f, 40f, 10f, 5f, 8, 0f, C(1f, 0.9f, 0.3f));
            // Tide's water arc from the left
            v.Path("M10 30 C 24 18, 36 22, 44 36").Stroke(Ink, 4.4f).Stroke(C(0.24f, 0.5f, 0.8f), 3f).Stroke(C(0.75f, 0.9f, 1f), 1f);
            Figure(v, 9f, 32f, C(0.24f, 0.5f, 0.8f), C(0.6f, 0.85f, 1f), 0.8f, -20f);
        }

        /// <summary>A little caped figure (head, body, cape) at x, y facing right, scaled and tilted.</summary>
        static void Figure(VectorCanvas v, float x, float y, Color suit, Color cape, float s, float tilt)
        {
            float a = tilt * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            string P(float px, float py) { float rx = px * s, ry = py * s; return F(x + rx * ca - ry * sa) + " " + F(y + rx * sa + ry * ca); }
            v.Path($"M{P(-1, -2)} L{P(-9, 2)} L{P(-7, 10)} L{P(1, 5)} Z").Fill(cape).Stroke(Ink, 0.9f);
            v.Path($"M{P(0, -3)} L{P(0, 7)}").Stroke(Ink, 5.4f * Mathf.Abs(s)).Stroke(suit, 4f * Mathf.Abs(s));
            v.Path($"M{P(0, 0)} L{P(5, -4)}").Stroke(Ink, 3f * Mathf.Abs(s)).Stroke(suit, 1.9f * Mathf.Abs(s));
            float hr = 2.8f * Mathf.Abs(s);
            v.Path(E(x + 6f * sa * s, y - 6f * ca * s, hr, hr)).Fill(C(0.98f, 0.82f, 0.66f)).Stroke(Ink, 0.8f);
        }

        static void Battle(VectorCanvas v, bool heroWins)
        {
            Color hero = C(0.24f, 0.5f, 0.8f), villain = C(0.32f, 0.3f, 0.36f), ember = C(1f, 0.42f, 0.18f);
            // beams meeting in a clash ball
            v.Path("M26 42 L50 40").Stroke(Ink, 4.4f).Stroke(hero, 3f).Stroke(C(0.85f, 0.95f, 1f), 1f);
            v.Path("M74 38 L50 40").Stroke(Ink, 4.4f).Stroke(ember, 3f).Stroke(C(1f, 0.9f, 0.6f), 1f);
            Burst(v, 50f, 40f, 11f, 5.5f, 10, 0f, C(1f, 0.85f, 0.3f));
            Figure(v, 22f, 44f, hero, C(0.6f, 0.85f, 1f), 1.2f, 0f);
            // the villain faces left (mirror by drawing with negative scale)
            Figure(v, 78f, 40f, villain, C(0.5f, 0.2f, 0.25f), -1.2f, 0f);
            // the loser tumbles toward the sun (top right / top left) with a twinkle
            float sx = heroWins ? 88f : 12f;
            v.Path(E(sx, 22f, 5f, 5f)).Fill(C(1f, 0.92f, 0.5f)).Stroke(Ink, 0.8f);
            Burst(v, sx, 22f, 7f, 2f, 4, 45f, C(1f, 1f, 0.85f));
        }

        static void Flyby(VectorCanvas v)
        {
            for (int i = 0; i < 4; i++)
            {
                float y = 34f + i * 5f;
                v.Path($"M{F(8f + i * 4f)} {F(y)} L{F(40f + i * 2f)} {F(y - 6f)}").Stroke(C(1f, 1f, 1f, 0.8f), 1.4f);
            }
            Figure(v, 56f, 30f, C(0.87f, 0.35f, 0.22f), C(0.95f, 0.6f, 0.3f), 1.6f, -30f);
            Figure(v, 76f, 42f, C(0.27f, 0.68f, 0.33f), C(0.6f, 0.85f, 0.4f), 1.2f, -24f);
        }

        static void Wave(VectorCanvas v)
        {
            Figure(v, 50f, 46f, C(0.49f, 0.25f, 0.62f), C(0.95f, 0.78f, 0.25f), 2.4f, 0f);
            v.Path("M58 40 L64 24").Stroke(Ink, 3.4f).Stroke(C(0.49f, 0.25f, 0.62f), 2.2f); // the waving arm
            v.Path("M61 20 C 62 17, 66 17, 67 20").Stroke(C(1f, 1f, 1f), 1f);
            // window frame in front (mullions)
            v.Path("M2 17 L98 17 L98 83 L2 83 Z M5 20 L5 80 L48 80 L48 20 Z M52 20 L52 80 L95 80 L95 20 Z").Fill(C(0.4f, 0.36f, 0.55f)).Stroke(Ink, 1f);
            v.Path("M8 24 L18 24 M8 27 L14 27").Stroke(C(1f, 1f, 1f, 0.7f), 1.2f);
        }

        static void Helicopter(VectorCanvas v)
        {
            Color plum = C(0.36f, 0.18f, 0.48f), white = C(0.95f, 0.95f, 0.98f);
            v.Path("M30 40 L70 40").Stroke(Ink, 2.4f).Stroke(C(0.7f, 0.72f, 0.78f), 1.2f); // rotor
            v.Path("M50 40 L50 44").Stroke(Ink, 2f);
            v.Path("M58 50 L84 46 L86 41 L89 41 L88 50 L60 54 Z").Fill(white).Stroke(Ink, 1f); // tail boom
            v.Path(E(50f, 50f, 14f, 8f)).Fill(white).Stroke(Ink, 1.2f);
            v.Path("M37 50 L63 50 L63 54 L38 54 Z").Fill(plum);
            v.Path(E(42f, 48f, 5f, 4f)).Fill(C(0.5f, 0.75f, 0.95f)).Stroke(Ink, 0.8f);
            v.Path("M40 60 L62 60 M44 56 L43 60 M58 56 L59 60").Stroke(Ink, 1.2f);
        }

        static void SkyBase(VectorCanvas v)
        {
            // the flying warship "88" in side view, prow to the right (matches sky_bastion: steel hull, slate keel,
            // red waterline, stepped superstructure with a mast, deck turrets, lift pods glowing cyan under the hull)
            Color hull = C(0.62f, 0.63f, 0.72f), keel = C(0.36f, 0.33f, 0.5f), red = C(0.78f, 0.2f, 0.22f),
                  glow = C(0.45f, 0.85f, 1f), win = C(1f, 0.86f, 0.45f);
            v.Path("M28 47 L36 47 L36 52 L28 52 Z M46 47 L54 47 L54 52 L46 52 Z M64 47 L72 47 L72 52 L64 52 Z").Fill(keel).Stroke(Ink, 0.9f); // lift pods
            v.Path("M29 52 L35 52 M47 52 L53 52 M65 52 L71 52").Stroke(glow, 1.4f);
            v.Path("M8 38 L86 38 L96 37 L88 44 L84 47 L16 47 L8 43 Z").Fill(hull).Stroke(Ink, 1.4f); // hull
            v.Path("M10 43.5 L87 43.5 L84 47 L16 47 Z").Fill(keel);
            v.Path("M10 42.5 L88 42.5").Stroke(red, 1f);
            v.Path("M2 40 L8 39.5 L8 42.5 L2 42 Z").Fill(keel).Stroke(Ink, 0.8f); // stern engines
            v.Path("M1 40.6 L2 40.6 L2 41.6 L1 41.6 Z").Fill(glow);
            v.Path("M36 38 L36 33 L62 33 L62 38 Z M42 33 L42 27 L56 27 L56 33 Z M46 27 L46 22 L54 22 L54 27 Z").Fill(ComicKit.Shade(hull, 0.92f)).Stroke(Ink, 1f); // superstructure
            v.Path("M47 24 L53 24").Stroke(win, 1f);
            v.Path("M38 35.5 L60 35.5").Dashed(win, 0.8f, 1.2f, 1.6f);
            v.Path("M50 22 L50 13 M47 16 L53 16").Stroke(Ink, 0.9f); // mast + yard
            foreach (float tx in new[] { 20f, 28f, 70f, 78f }) // deck turrets with barrels toward the nearer end
            {
                float dir = tx < 50f ? -1f : 1f;
                v.Path($"M{F(tx - 3f)} 38 L{F(tx - 2.4f)} 35.5 L{F(tx + 2.4f)} 35.5 L{F(tx + 3f)} 38 Z").Fill(ComicKit.Shade(hull, 0.82f)).Stroke(Ink, 0.8f);
                v.Path($"M{F(tx)} 36.4 L{F(tx + dir * 7f)} 36").Stroke(Ink, 1.3f).Stroke(hull, 0.6f);
            }
            v.Path(E(80f, 40.5f, 1.6f, 1.6f)).Fill(red).Stroke(Ink, 0.6f); // bow marking
        }

        static void Birds(VectorCanvas v)
        {
            for (int i = 0; i < 14; i++)
            {
                float x = 14f + (i * 37 % 70), y = 22f + (i * 23 % 30), s = 1.4f + (i % 3) * 0.5f;
                v.Path($"M{F(x - 3f * s)} {F(y)} Q{F(x - 1.5f * s)} {F(y - 2f * s)} {F(x)} {F(y)} Q{F(x + 1.5f * s)} {F(y - 2f * s)} {F(x + 3f * s)} {F(y)}").Stroke(Ink, 0.9f);
            }
        }

        static void Storm(VectorCanvas v, bool thunder)
        {
            Color cloud = thunder ? C(0.34f, 0.33f, 0.46f) : C(0.66f, 0.68f, 0.78f);
            Cloud(v, 34f, 28f, 1.5f, cloud);
            Cloud(v, 68f, 24f, 1.7f, ComicKit.Shade(cloud, 0.92f));
            for (int i = 0; i < 22; i++)
            {
                float x = 14f + (i * 29 % 76), y = 36f + (i * 17 % 26);
                v.Path($"M{F(x)} {F(y)} L{F(x - 2f)} {F(y + (thunder ? 6f : 3.5f))}").Stroke(C(0.7f, 0.82f, 1f, 0.9f), thunder ? 0.9f : 0.7f);
            }
            if (thunder) v.Path("M62 32 L55 46 L61 46 L54 62 L70 42 L63 42 L69 32 Z").Fill(C(1f, 0.88f, 0.3f)).Stroke(Ink, 1f);
        }

        static void Fog(VectorCanvas v)
        {
            for (int i = 0; i < 5; i++)
            {
                float y = 44f + i * 7f, x = (i % 2) * 10f - 5f;
                v.Path($"M{F(x - 10f)} {F(y - 3f)} L{F(x + 110f)} {F(y - 3f)} L{F(x + 110f)} {F(y + 3f)} L{F(x - 10f)} {F(y + 3f)} Z").Fill(C(1f, 1f, 1f, 0.55f));
            }
        }

        static void Rainbow(VectorCanvas v)
        {
            Color[] bands = { C(0.9f, 0.25f, 0.25f), C(1f, 0.6f, 0.2f), C(1f, 0.88f, 0.3f), C(0.36f, 0.78f, 0.4f), C(0.3f, 0.6f, 0.95f), C(0.55f, 0.36f, 0.85f) };
            for (int i = 0; i < bands.Length; i++)
            {
                float r = 46f - i * 3.2f;
                v.Path($"M{F(50f - r)} 80 C {F(50f - r)} {F(80f - r * 1.3f)}, {F(50f + r)} {F(80f - r * 1.3f)}, {F(50f + r)} 80").Stroke(bands[i], 3.4f);
            }
            Cloud(v, 22f, 70f, 1.1f, C(1f, 1f, 1f));
            Cloud(v, 80f, 72f, 1.2f, C(1f, 1f, 1f));
        }
    }
}
