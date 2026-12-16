using System.IO;
using UnityEditor;
using UnityEngine;
using static TidyMini.EditorTools.Dsp;

namespace TidyMini.EditorTools
{
    /// <summary>
    /// Renders every "AI – code-generated" sound of the game to Assets/TidyMini/Audio/Generated/*.wav.
    /// The synthesis code was written with Claude (AI). Own recordings dropped into Audio/Own with the
    /// same key (e.g. Own/step_hard_01.wav) replace the generated ones when the scene is built.
    /// </summary>
    public static class SoundSynth
    {
        public const string Folder = "Assets/TidyMini/Audio/Generated";
        const int Version = 1;

        [MenuItem("TidyMini/Regenerate Sounds")]
        public static void RegenerateMenu()
        {
            GenerateAll(true);
            AssetDatabase.Refresh();
        }

        public static void GenerateAll(bool force)
        {
            string stamp = Path.Combine(Folder, "version.txt");
            if (!force && File.Exists(stamp) && File.ReadAllText(stamp).Trim() == Version.ToString()) return;
            if (Directory.Exists(Folder))
                foreach (var f in Directory.GetFiles(Folder, "*.wav")) { File.Delete(f); if (File.Exists(f + ".meta")) File.Delete(f + ".meta"); }
            Directory.CreateDirectory(Folder);

            R = new System.Random(20261218);
            for (int v = 0; v < 6; v++) { Save("step_hard", v, StepHard()); Save("step_carpet", v, StepCarpet()); }
            string[] mats = { "metal", "cloth", "wood", "plastic" };
            foreach (var m in mats)
                for (int v = 0; v < 3; v++) { Save("pick_" + m, v, Pick(m)); Save("hit_" + m, v, Hit(m)); }
            for (int v = 0; v < 4; v++) Save("place_click", v, PlaceClick());
            for (int v = 0; v < 2; v++)
            {
                Save("hero_ember", v, Ember());
                Save("hero_tide", v, Tide());
                Save("hero_grove", v, Grove());
                Save("hero_spark", v, Spark());
                Save("wrong_bonk", v, Bonk());
            }
            Save("hum_ember", 0, Hum(0));
            Save("hum_tide", 0, Hum(1));
            Save("hum_grove", 0, Hum(2));
            Save("hum_spark", 0, Hum(3));
            Save("stand_complete", 0, Complete());
            float[] pent = { 72, 74, 76, 79, 81, 84, 86, 88 };
            for (int i = 0; i < pent.Length; i++) Save("combo", i, MarimbaNote(Midi(pent[i]), 0.9f));
            Save("tv_jingle", 0, TvJingle());
            Save("victory", 0, Victory());
            Save("ui_click", 0, UiClick(1f));
            Save("ui_click", 1, UiClick(1.08f));
            Save("ui_pause_in", 0, Swoosh(2600f, 600f, 392f, 330f));
            Save("ui_pause_out", 0, Swoosh(600f, 2600f, 330f, 392f));
            Save("amb_city", 0, City(), 2);
            Save("amb_wind", 0, Wind());
            Save("amb_room", 0, Room());
            Save("amb_siren", 0, Siren());
            Save("amb_chopper", 0, Chopper());
            Music();

            File.WriteAllText(stamp, Version.ToString());
        }

        static void Save(string key, int variant, float[] data, int channels = 1)
        {
            Dsp.WriteWav(Path.Combine(Folder, key + "_" + variant.ToString("00") + ".wav"), data, channels);
        }

        // ------------------------------------------------------------------ footsteps

        static void Hit(float[] b, float t0, float g, float thudF, float bodyF, float clickG, float grit)
        {
            var hp = Biquad.HP(2500f); var bp = Biquad.BP(bodyF, 1.2f); var gr = Biquad.BP(4200f, 1f);
            int s0 = S(t0);
            float ph = 0;
            for (int i = 0; i < S(0.25f) && s0 + i < b.Length; i++)
            {
                float t = i / (float)SR;
                float n = Noise();
                float f = thudF * (1f - 0.35f * Mathf.Min(1f, t / 0.05f));
                ph += 2f * Mathf.PI * f / SR;
                float v = clickG * hp.Run(n) * Env(t, 0.0005f, 0.006f)
                          + 0.9f * Mathf.Sin(ph) * Env(t, 0.002f, 0.035f)
                          + 0.8f * bp.Run(n) * Env(t, 0.001f, 0.025f)
                          + grit * gr.Run(n) * Env(t, 0.001f, 0.015f);
                b[s0 + i] += g * v;
            }
        }

        static float[] StepHard()
        {
            var b = Buf(0.32f);
            Hit(b, 0f, 1f, Range(80, 110), Range(350, 600), Range(0.5f, 0.8f), 0.18f);
            Hit(b, Range(0.055f, 0.08f), Range(0.35f, 0.5f), Range(110, 140), Range(600, 900), 0.5f, 0.25f);
            Normalize(b, 0.9f); Fade(b, 0.001f, 0.03f);
            return b;
        }

        static float[] StepCarpet()
        {
            var b = Buf(0.35f);
            for (int k = 0; k < 2; k++)
            {
                float t0 = k == 0 ? 0f : Range(0.06f, 0.09f);
                float g = k == 0 ? 1f : 0.5f;
                var lp = Biquad.LP(Range(450, 750)); var sc = Biquad.BP(Range(1500, 2200), 0.7f);
                float ph = 0, f0 = Range(60, 80);
                int s0 = S(t0);
                for (int i = 0; i < S(0.25f) && s0 + i < b.Length; i++)
                {
                    float t = i / (float)SR, n = Noise();
                    ph += 2f * Mathf.PI * f0 / SR;
                    b[s0 + i] += g * (lp.Run(n) * Env(t, 0.006f, 0.05f) * 1.2f
                                      + 0.5f * Mathf.Sin(ph) * Env(t, 0.004f, 0.04f)
                                      + 0.12f * sc.Run(n) * Env(t, 0.02f, 0.06f));
                }
            }
            Normalize(b, 0.8f); Fade(b, 0.002f, 0.05f);
            return b;
        }

        // ------------------------------------------------------------------ items

        static void NoiseBurst(float[] b, float t0, float g, Biquad f, float a, float d, float len)
        {
            int s0 = S(t0);
            for (int i = 0; i < S(len) && s0 + i < b.Length; i++)
            {
                float t = i / (float)SR;
                b[s0 + i] += g * f.Run(Noise()) * Env(t, a, d);
            }
        }

        static void Grains(float[] b, float t0, float len, float g, float centre, float rate)
        {
            var bp = Biquad.BP(centre, 0.8f); var mod = Biquad.LP(rate);
            int s0 = S(t0);
            for (int i = 0; i < S(len) && s0 + i < b.Length; i++)
            {
                float t = i / (float)SR;
                float m = Mathf.Abs(mod.Run(Noise())) * 12f;
                b[s0 + i] += g * bp.Run(Noise()) * m * Bump(t, len);
            }
        }

        static float[] Pick(string m)
        {
            var b = Buf(0.6f);
            switch (m)
            {
                case "metal":
                    NoiseBurst(b, 0f, 0.15f, Biquad.BP(2500, 1), 0.01f, 0.05f, 0.2f);
                    Partials(b, 0.02f, Range(1300, 1700), new[] { 1f, 2.76f, 5.4f, 8.93f }, new[] { 1f, 0.5f, 0.25f, 0.12f },
                        new[] { 0.22f, 0.12f, 0.07f, 0.04f }, 0.5f);
                    break;
                case "cloth":
                    Grains(b, 0f, Range(0.3f, 0.42f), 0.7f, Range(1800, 3200), 30f);
                    break;
                case "wood":
                    Partials(b, 0f, Range(380, 520), new[] { 1f, 2.3f, 4.1f }, new[] { 1f, 0.5f, 0.25f }, new[] { 0.05f, 0.03f, 0.02f }, 0.8f);
                    NoiseBurst(b, 0f, 0.3f, Biquad.HP(3000), 0.0005f, 0.004f, 0.03f);
                    Partials(b, 0.06f, Range(450, 600), new[] { 1f, 2.3f }, new[] { 1f, 0.4f }, new[] { 0.04f, 0.02f }, 0.4f);
                    break;
                default:
                    Partials(b, 0f, Range(1100, 1500), new[] { 1f, 2.4f, 3.9f }, new[] { 1f, 0.5f, 0.3f }, new[] { 0.03f, 0.02f, 0.012f }, 0.7f);
                    NoiseBurst(b, 0f, 0.3f, Biquad.HP(3000), 0.0005f, 0.003f, 0.02f);
                    Partials(b, 0.045f, Range(1200, 1600), new[] { 1f, 2.4f }, new[] { 1f, 0.4f }, new[] { 0.025f, 0.015f }, 0.4f);
                    break;
            }
            Normalize(b, 0.85f); Fade(b, 0.001f, 0.05f);
            return b;
        }

        static void Thud(float[] b, float t0, float g, float f0, float f1, float d)
        {
            int s0 = S(t0); float ph = 0;
            for (int i = 0; i < S(d * 7) && s0 + i < b.Length; i++)
            {
                float t = i / (float)SR;
                float f = Mathf.Lerp(f0, f1, Mathf.Min(1f, t / (d * 2f)));
                ph += 2f * Mathf.PI * f / SR;
                b[s0 + i] += g * Mathf.Sin(ph) * Env(t, 0.002f, d);
            }
        }

        static float[] Hit(string m)
        {
            var b = Buf(m == "metal" ? 1.2f : 0.5f);
            switch (m)
            {
                case "metal":
                    Thud(b, 0f, 0.6f, 120, 90, 0.05f);
                    Partials(b, 0f, Range(420, 560), new[] { 1f, 2.76f, 5.4f, 8.93f, 13.3f }, new[] { 1f, 0.6f, 0.4f, 0.25f, 0.15f },
                        new[] { 0.6f, 0.35f, 0.2f, 0.12f, 0.08f }, 0.5f);
                    NoiseBurst(b, 0f, 0.4f, Biquad.HP(3000), 0.0005f, 0.01f, 0.05f);
                    break;
                case "cloth":
                    NoiseBurst(b, 0f, 1f, Biquad.LP(Range(300, 420)), 0.003f, 0.07f, 0.4f);
                    Thud(b, 0f, 0.5f, 70, 55, 0.05f);
                    break;
                case "wood":
                    Thud(b, 0f, 0.8f, 140, 100, 0.06f);
                    Partials(b, 0f, Range(220, 300), new[] { 1f, 2.3f, 4.1f }, new[] { 1f, 0.5f, 0.3f }, new[] { 0.09f, 0.05f, 0.03f }, 0.6f);
                    NoiseBurst(b, 0f, 0.4f, Biquad.BP(800, 1), 0.0005f, 0.03f, 0.1f);
                    break;
                default:
                    for (int k = 0; k < 3; k++)
                    {
                        float t0 = k == 0 ? 0f : k == 1 ? Range(0.08f, 0.1f) : Range(0.14f, 0.17f);
                        float g = k == 0 ? 1f : k == 1 ? 0.45f : 0.2f;
                        Partials(b, t0, Range(650, 850), new[] { 1f, 2.4f, 3.9f, 6.2f }, new[] { 1f, 0.6f, 0.35f, 0.2f },
                            new[] { 0.05f, 0.035f, 0.02f, 0.012f }, 0.6f * g);
                        NoiseBurst(b, t0, 0.3f * g, Biquad.HP(3500), 0.0005f, 0.004f, 0.02f);
                    }
                    break;
            }
            Normalize(b, 0.9f); Fade(b, 0.001f, 0.08f);
            return b;
        }

        static float[] PlaceClick()
        {
            var b = Buf(0.35f);
            float t2 = Range(0.035f, 0.05f);
            NoiseBurst(b, 0f, 0.8f, Biquad.HP(3500), 0.0003f, 0.003f, 0.02f);
            Partials(b, 0f, Range(2000, 2400), new[] { 1f, 2.7f }, new[] { 1f, 0.4f }, new[] { 0.025f, 0.012f }, 0.45f);
            NoiseBurst(b, t2, 0.9f, Biquad.HP(4000), 0.0003f, 0.003f, 0.02f);
            Partials(b, t2, Range(2500, 2900), new[] { 1f, 2.7f }, new[] { 1f, 0.4f }, new[] { 0.03f, 0.015f }, 0.5f);
            Thud(b, 0f, 0.5f, 160, 120, 0.04f);
            NoiseBurst(b, 0.005f, 0.4f, Biquad.BP(900, 1.5f), 0.001f, 0.02f, 0.08f);
            Normalize(b, 0.9f); Fade(b, 0.0005f, 0.05f);
            return b;
        }

        // ------------------------------------------------------------------ hero layers

        static float[] Ember()
        {
            float len = 0.75f;
            var b = Buf(len);
            var bp = Biquad.BP(400, 1.2f); var lp = Biquad.LP(220); var cr = Biquad.HP(2200);
            float crackle = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR, u = t / len;
                if ((i & 31) == 0) bp.SetBP(300f + 1500f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.4f)), 1.2f);
                float env = Mathf.Pow(Bump(t, len), 1.5f);
                float n = Noise();
                if (R.NextDouble() < 0.0025) crackle = Range(0.5f, 1f);
                crackle *= 0.985f;
                b[i] = env * (bp.Run(n) * 1.2f + 0.3f * lp.Run(n)) + 0.5f * cr.Run(crackle * Noise()) * env;
            }
            Normalize(b, 0.85f); Fade(b, 0.01f, 0.05f);
            return b;
        }

        static void Drop(float[] b, float t0, float f0, float g)
        {
            int s0 = S(t0); float ph = 0;
            for (int i = 0; i < S(0.25f) && s0 + i < b.Length; i++)
            {
                float t = i / (float)SR;
                float f = f0 * (1f + 0.9f * Mathf.Min(1f, t / 0.035f));
                ph += 2f * Mathf.PI * f / SR;
                b[s0 + i] += g * Mathf.Sin(ph) * Env(t, 0.002f, 0.05f);
            }
        }

        static float[] Tide()
        {
            var b = Buf(0.5f);
            float f0 = Range(500, 700);
            Drop(b, 0f, f0, 1f);
            Drop(b, Range(0.1f, 0.13f), f0 * Range(1.2f, 1.4f), 0.5f);
            NoiseBurst(b, 0f, 0.12f, Biquad.HP(4000), 0.0005f, 0.01f, 0.05f);
            Normalize(b, 0.85f); Fade(b, 0.001f, 0.05f);
            return b;
        }

        static float[] Grove()
        {
            var b = Buf(0.55f);
            Grains(b, 0f, 0.5f, 0.6f, Range(3800, 4800), 45f);
            NoiseBurst(b, 0f, 0.25f, Biquad.LP(600), 0.05f, 0.15f, 0.5f);
            Partials(b, 0f, Range(850, 950), new[] { 1f, 2.3f }, new[] { 1f, 0.3f }, new[] { 0.02f, 0.01f }, 0.3f);
            Normalize(b, 0.8f); Fade(b, 0.003f, 0.05f);
            return b;
        }

        static float[] Spark()
        {
            float len = 0.4f;
            var b = Buf(len);
            var lp = Biquad.LP(3500); var hp = Biquad.HP(3000);
            float ph = 0, gate = 1;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                float f = Mathf.Lerp(Range(170, 190), 90f, Mathf.Min(1f, t / 0.3f));
                ph += 2f * Mathf.PI * f / SR;
                if (i % S(0.008f) == 0) gate = R.NextDouble() < 0.5 ? 1f : 0.1f;
                float buzz = Mathf.Sign(Mathf.Sin(ph)) * 0.5f + Mathf.Sin(ph * 3f) * 0.2f;
                b[i] = lp.Run(buzz) * Env(t, 0.002f, 0.12f) * 0.8f
                       + hp.Run(Noise()) * gate * Env(t, 0.001f, 0.1f) * 0.6f
                       + 0.3f * Mathf.Sin(2f * Mathf.PI * 2400f * t) * Env(t, 0.0005f, 0.01f);
            }
            Normalize(b, 0.8f); Fade(b, 0.001f, 0.05f);
            return b;
        }

        static float[] Bonk()
        {
            var b = Buf(0.45f);
            Thud(b, 0f, 1f, Range(165, 180), 130, 0.09f);
            NoiseBurst(b, 0f, 0.6f, Biquad.BP(280, 2), 0.001f, 0.06f, 0.2f);
            Thud(b, 0.12f, 0.6f, 130, 105, 0.08f);
            NoiseBurst(b, 0.12f, 0.35f, Biquad.BP(240, 2), 0.001f, 0.05f, 0.2f);
            Normalize(b, 0.8f); Fade(b, 0.001f, 0.06f);
            return b;
        }

        // ------------------------------------------------------------------ stands

        /// <summary>8 s loop, a fifth in the hero's own timbre (all in C major so they blend).</summary>
        static float[] Hum(int hero)
        {
            float len = 9f;
            var b = Buf(len);
            float[][] notes = { new[] { 48f, 55f }, new[] { 45f, 52f }, new[] { 41f, 48f }, new[] { 43f, 50f } };
            var lp = Biquad.LP(hero == 0 ? 900f : hero == 3 ? 2000f : 1400f);
            var flick = Biquad.LP(6f); var breath = Biquad.BP(1200, 0.8f);
            float[] ph = new float[2];
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR, v = 0f;
                for (int k = 0; k < 2; k++)
                {
                    float f = Midi(notes[hero][k]);
                    if (hero == 1) f *= 1f + 0.004f * Mathf.Sin(2f * Mathf.PI * 0.3f * t + k);
                    ph[k] += 2f * Mathf.PI * f / SR;
                    float x = ph[k];
                    switch (hero)
                    {
                        case 0: for (int h = 1; h <= 6; h++) v += Mathf.Sin(x * h) / h * 0.5f; break;      // warm saw
                        case 1: v += Mathf.Sin(x) + 0.3f * Mathf.Sin(2 * x); break;                         // soft sines
                        case 2: for (int h = 1; h <= 7; h += 2) v += Mathf.Sin(x * h) / (h * h); break;     // triangle
                        default: for (int h = 1; h <= 8; h++) v += Mathf.Sin(x * h) / h * (h % 2 == 0 ? 0.8f : 0.4f); break; // buzzy
                    }
                }
                v = lp.Run(v);
                switch (hero)
                {
                    case 0: v *= 1f + 0.25f * flick.Run(Noise()) * 10f; break;                       // flicker
                    case 1: v *= 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 0.2f * t); break;          // tide swell
                    case 2: v *= 1f + 0.15f * Mathf.Sin(2f * Mathf.PI * 2.5f * t); v += 0.05f * breath.Run(Noise()); break;
                    default: v += 0.08f * Mathf.Sin(2f * Mathf.PI * Midi(86) * t) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 7f * t)); break;
                }
                b[i] = v;
            }
            b = Loopify(b, 1f);
            Normalize(b, 0.6f);
            return b;
        }

        static float[] Complete()
        {
            var b = Buf(2.4f);
            float[] arp = { 72, 76, 79, 84 };
            for (int i = 0; i < arp.Length; i++)
                Partials(b, i * 0.09f, Midi(arp[i]), new[] { 1f, 2.76f, 5.4f }, new[] { 1f, 0.35f, 0.12f }, new[] { 0.9f, 0.3f, 0.12f }, 0.5f, 0.002f);
            float[] pad = { 60, 64, 67 };
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR, v = 0;
                foreach (var n in pad) v += Mathf.Sin(2f * Mathf.PI * Midi(n) * t);
                b[i] += 0.08f * v * Bump(t, 2.3f);
            }
            NoiseBurst(b, 0.27f, 0.05f, Biquad.HP(6000), 0.05f, 0.5f, 1.8f);
            Normalize(b, 0.85f); Fade(b, 0.001f, 0.3f);
            return b;
        }

        static float[] MarimbaNote(float f, float g)
        {
            var b = Buf(0.8f);
            AddMarimba(b, 0f, f, g, false);
            Normalize(b, 0.8f); Fade(b, 0.0005f, 0.1f);
            return b;
        }

        static void AddMarimba(float[] b, float t0, float f, float g, bool wrap)
        {
            Partials(b, t0, f, new[] { 1f, 3.9f, 9.2f }, new[] { 1f, 0.25f, 0.05f }, new[] { 0.32f, 0.06f, 0.02f }, g, 0.001f, wrap);
        }

        static void AddBell(float[] b, float t0, float f, float g, bool wrap)
        {
            Partials(b, t0, f, new[] { 1f, 2.76f, 5.4f }, new[] { 1f, 0.3f, 0.1f }, new[] { 0.7f, 0.25f, 0.1f }, g, 0.002f, wrap);
        }

        /// <summary>Brass-like voice: saw harmonics with a filter that opens on the attack.</summary>
        static void AddBrass(float[] b, float t0, float f, float dur, float g, bool wrap = false)
        {
            int s0 = S(t0), n = S(dur + 0.4f), len = b.Length;
            var lp = Biquad.LP(500);
            float ph = Range(0, 6f);
            for (int i = 0; i < n; i++)
            {
                int idx = s0 + i;
                if (wrap) idx %= len; else if (idx >= len) break;
                float t = i / (float)SR;
                if ((i & 15) == 0)
                {
                    float cut = 600f + 2600f * Env(t, 0.04f, 0.25f) + 800f;
                    lp.SetLP(cut, 0.8f);
                }
                ph += 2f * Mathf.PI * f * (1f + 0.003f * Mathf.Sin(2f * Mathf.PI * 5f * t)) / SR;
                float v = 0;
                for (int h = 1; h <= 10; h++) v += Mathf.Sin(ph * h) / h;
                float env = Mathf.Min(1f, t / 0.02f) * (t < dur ? 1f : Mathf.Exp(-(t - dur) / 0.08f)) * (0.8f + 0.2f * Mathf.Exp(-t / 0.1f));
                b[idx] += g * lp.Run(v) * env;
            }
        }

        static void Timpani(float[] b, float t0, float g)
        {
            Thud(b, t0, g, 95, 82, 0.35f);
            NoiseBurst(b, t0, g * 0.5f, Biquad.LP(300), 0.002f, 0.08f, 0.4f);
        }

        static float[] TvJingle()
        {
            var b = Buf(2.9f);
            Timpani(b, 0f, 0.8f);
            AddBrass(b, 0.00f, Midi(67), 0.12f, 0.3f);
            AddBrass(b, 0.18f, Midi(67), 0.12f, 0.3f);
            foreach (var n in new[] { 60f, 64f, 67f, 72f }) AddBrass(b, 0.36f, Midi(n), 1.3f, 0.22f);
            AddBell(b, 0.36f, Midi(84), 0.35f, false);
            Timpani(b, 0.36f, 0.6f);
            Normalize(b, 0.85f); Fade(b, 0.002f, 0.4f);
            return b;
        }

        static float[] Victory()
        {
            var b = Buf(5.2f);
            float[][] chords = { new[] { 60f, 64f, 67f }, new[] { 60f, 64f, 67f }, new[] { 65f, 69f, 72f }, new[] { 67f, 71f, 74f } };
            float[] times = { 0f, 0.3f, 0.6f, 1.0f };
            float[] durs = { 0.2f, 0.2f, 0.3f, 0.3f };
            for (int c = 0; c < chords.Length; c++)
                foreach (var n in chords[c]) AddBrass(b, times[c], Midi(n), durs[c], 0.18f);
            for (float t = 0.9f; t < 1.4f; t += 0.05f) Timpani(b, t, 0.15f + (t - 0.9f) * 0.6f);
            foreach (var n in new[] { 48f, 60f, 64f, 67f, 72f }) AddBrass(b, 1.4f, Midi(n), 2.6f, 0.17f);
            foreach (var n in new[] { 84f, 88f, 91f }) AddBell(b, 1.4f, Midi(n), 0.2f, false);
            Timpani(b, 1.4f, 0.9f);
            NoiseBurst(b, 1.4f, 0.25f, Biquad.HP(5000), 0.005f, 1.2f, 3.6f);
            Normalize(b, 0.9f); Fade(b, 0.002f, 0.8f);
            return b;
        }

        // ------------------------------------------------------------------ UI

        static float[] UiClick(float pitch)
        {
            var b = Buf(0.15f);
            NoiseBurst(b, 0f, 0.6f, Biquad.HP(4000), 0.0002f, 0.002f, 0.01f);
            Partials(b, 0f, 3000f * pitch, new[] { 1f }, new[] { 1f }, new[] { 0.012f }, 0.4f);
            NoiseBurst(b, 0.025f, 0.4f, Biquad.HP(4000), 0.0002f, 0.002f, 0.01f);
            Partials(b, 0.025f, 2400f * pitch, new[] { 1f }, new[] { 1f }, new[] { 0.012f }, 0.3f);
            Normalize(b, 0.7f); Fade(b, 0.0005f, 0.03f);
            return b;
        }

        static float[] Swoosh(float f0, float f1, float t0, float t1)
        {
            float len = 0.4f;
            var b = Buf(len);
            var bp = Biquad.BP(f0, 1.5f);
            float ph = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR, u = t / len;
                if ((i & 31) == 0) bp.SetBP(Mathf.Lerp(f0, f1, u), 1.5f);
                ph += 2f * Mathf.PI * Mathf.Lerp(t0, t1, Mathf.Min(1f, u * 2f)) / SR;
                b[i] = bp.Run(Noise()) * Bump(t, len) + 0.2f * Mathf.Sin(ph) * Env(t, 0.01f, 0.12f);
            }
            Normalize(b, 0.6f); Fade(b, 0.005f, 0.05f);
            return b;
        }

        // ------------------------------------------------------------------ ambience

        static float[] City()
        {
            float len = 27f;
            int frames = S(len);
            var b = new float[frames * 2];
            for (int ch = 0; ch < 2; ch++)
            {
                var lp = Biquad.LP(400); var mid = Biquad.BP(700, 0.5f); var glass = Biquad.LP(2500);
                float brown = 0;
                for (int i = 0; i < frames; i++)
                {
                    float t = i / (float)SR, w = Noise();
                    brown = brown * 0.995f + w * 0.03f;
                    float v = lp.Run(brown) * 3f + mid.Run(w) * 0.15f;
                    v *= 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / 7f + ch * 1.3f);
                    b[i * 2 + ch] = glass.Run(v);
                }
            }
            // Cars passing far below, panned left or right.
            for (float t0 = Range(0.5f, 2f); t0 < len - 3f; t0 += Range(2.5f, 5f))
            {
                float pan = Range(0f, 1f), dur = Range(2f, 3.5f);
                var bp = Biquad.BP(Range(350, 650), 0.7f);
                int s0 = S(t0);
                for (int i = 0; i < S(dur) && s0 + i < frames; i++)
                {
                    float v = bp.Run(Noise()) * Bump(i / (float)SR, dur) * 0.6f;
                    b[(s0 + i) * 2] += v * (1f - pan);
                    b[(s0 + i) * 2 + 1] += v * pan;
                }
            }
            b = Loopify(b, 3f, 2);
            Normalize(b, 0.5f);
            return b;
        }

        static float[] Wind()
        {
            float len = 18f;
            var b = Buf(len);
            var bp = Biquad.BP(450, 2.5f); var wh = Biquad.BP(900, 30f);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                if ((i & 31) == 0)
                {
                    bp.SetBP(450f + 250f * Mathf.Sin(2f * Mathf.PI * 0.11f * t) + 120f * Mathf.Sin(2f * Mathf.PI * 0.29f * t + 1f), 2.5f);
                    wh.SetBP(900f + 60f * Mathf.Sin(2f * Mathf.PI * 0.2f * t), 30f);
                }
                float a = 0.6f + 0.4f * Mathf.Pow(Mathf.Sin(2f * Mathf.PI * 0.07f * t), 2f);
                float n = Noise();
                b[i] = a * (bp.Run(n) + 0.15f * wh.Run(n));
            }
            b = Loopify(b, 2f);
            Normalize(b, 0.6f);
            return b;
        }

        static float[] Room()
        {
            var b = Buf(14f);
            var lp = Biquad.LP(150); var air = Biquad.BP(2500, 0.7f);
            float brown = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float w = Noise();
                brown = brown * 0.996f + w * 0.03f;
                b[i] = lp.Run(brown) * 3f + air.Run(w) * 0.01f;
            }
            b = Loopify(b, 2f);
            Normalize(b, 0.5f);
            return b;
        }

        static void Echo(float[] b, float delay, float g)
        {
            int d = S(delay);
            for (int i = b.Length - 1; i >= d; i--) b[i] += g * b[i - d];
        }

        static float[] Siren()
        {
            float len = 7.5f;
            var b = Buf(len);
            var lp = Biquad.LP(1800);
            float ph = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                float f = (650f + 400f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / 2.6f))) * (1f - 0.01f * t / len);
                ph += 2f * Mathf.PI * f / SR;
                float v = 0;
                for (int h = 1; h <= 5; h++) v += Mathf.Sin(ph * h) / h;
                b[i] = lp.Run(v);
            }
            Echo(b, 0.27f, 0.2f);
            Echo(b, 0.11f, 0.35f);
            Normalize(b, 0.6f); Fade(b, 1.2f, 2.5f);
            return b;
        }

        static float[] Chopper()
        {
            float len = 9f;
            var b = Buf(len);
            float rate = 11.5f, next = 0f;
            while (next < len - 0.1f)
            {
                float g = Bump(next, len);
                float cut = 200f + 400f * g;
                NoiseBurst(b, next, g, Biquad.LP(cut), 0.003f, 0.03f, 0.12f);
                Thud(b, next, 0.6f * g, 75, 65, 0.025f);
                rate = Mathf.Lerp(11.8f, 10.6f, next / len);
                next += 1f / rate;
            }
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                b[i] += 0.03f * Bump(t, len) * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(1800, 1700, t / len) * t);
            }
            Normalize(b, 0.6f); Fade(b, 0.5f, 0.5f);
            return b;
        }

        // ------------------------------------------------------------------ music

        /// <summary>
        /// Five stems of one 8-bar loop at 90 bpm (C – Am – F – G). Every stem is rendered with
        /// wrap-around so its tail continues at the start: seamless loops that stay in sync.
        /// </summary>
        static void Music()
        {
            const float beat = 60f / 90f;
            int L = S(beat * 32);
            float[][] chord = { new[] { 60f, 64f, 67f }, new[] { 57f, 60f, 64f }, new[] { 53f, 57f, 60f }, new[] { 55f, 59f, 62f } };
            float[] bass = { 36f, 33f, 41f, 43f };

            // Base: soft pad + bass
            var basePart = new float[L];
            for (int c = 0; c < 4; c++)
            {
                float t0 = c * 8 * beat;
                foreach (var n in chord[c])
                {
                    float f = Midi(n), ph = Range(0, 6);
                    int n0 = S(t0), len = S(8 * beat + 1f);
                    for (int i = 0; i < len; i++)
                    {
                        float t = i / (float)SR;
                        float env = Mathf.Min(1f, t / 0.8f) * (t < 8 * beat ? 1f : Mathf.Exp(-(t - 8 * beat) / 0.4f));
                        ph += 2f * Mathf.PI * f / SR;
                        basePart[(n0 + i) % L] += 0.12f * env * (Mathf.Sin(ph) + 0.25f * Mathf.Sin(2 * ph));
                    }
                }
                for (int bar = 0; bar < 2; bar++)
                {
                    float[] at = { 0f, 2f, 3.5f };
                    float[] note = { bass[c], bass[c], bass[c] + 7 };
                    for (int k = 0; k < 3; k++)
                    {
                        float f = Midi(note[k]), ph = 0;
                        int n0 = S(t0 + (bar * 4 + at[k]) * beat), len = S(1.2f);
                        for (int i = 0; i < len; i++)
                        {
                            float t = i / (float)SR;
                            ph += 2f * Mathf.PI * f / SR;
                            basePart[(n0 + i) % L] += 0.45f * Env(t, 0.01f, 0.45f) * (Mathf.Sin(ph) + 0.3f * Mathf.Sin(2 * ph));
                        }
                    }
                }
            }
            Normalize(basePart, 0.7f);
            Save("music_base", 0, basePart);

            // Layer 1: marimba arpeggio in eighths
            var mar = new float[L];
            for (int c = 0; c < 4; c++)
            {
                float r = chord[c][0] + 12, third = chord[c][1] + 12, fifth = chord[c][2] + 12;
                float[] pat = { r, fifth, third + 12, fifth, r + 12, fifth, third + 12, fifth };
                for (int e = 0; e < 16; e++)
                {
                    float t0 = c * 8 * beat + e * beat * 0.5f + Range(-0.005f, 0.005f);
                    AddMarimba(mar, t0, Midi(pat[e % 8]), e % 2 == 0 ? 0.3f : 0.22f, true);
                }
            }
            Normalize(mar, 0.55f);
            Save("music_marimba", 0, mar);

            // Layer 2: soft drums (kick, rim, shaker)
            var dr = new float[L];
            for (int bt = 0; bt < 32; bt++)
            {
                float t0 = bt * beat;
                if (bt % 2 == 0) WrapThud(dr, t0, 0.8f, 62, 45, 0.12f, L);
                else
                {
                    WrapNoise(dr, t0, 0.35f, Biquad.BP(1800, 1.5f), 0.001f, 0.04f, 0.2f, L);
                    WrapNoise(dr, t0, 0.2f, Biquad.HP(5000), 0.0003f, 0.004f, 0.03f, L);
                }
                for (int h = 0; h < 2; h++)
                    WrapNoise(dr, t0 + h * beat * 0.5f, h == 1 ? 0.18f : 0.1f, Biquad.HP(6000), 0.008f, 0.035f, 0.15f, L);
            }
            Normalize(dr, 0.5f);
            Save("music_drums", 0, dr);

            // Layer 3: bell melody (C major pentatonic), one note per beat, 0 = rest
            float[] mel =
            {
                76, 79, 81, 79, 76, 0, 74, 72,
                72, 76, 81, 79, 76, 0, 74, 0,
                69, 72, 74, 72, 69, 0, 67, 0,
                74, 79, 81, 79, 74, 76, 74, 0,
            };
            var bel = new float[L];
            for (int i = 0; i < mel.Length; i++)
                if (mel[i] > 0) AddBell(bel, i * beat, Midi(mel[i]), 0.3f, true);
            Normalize(bel, 0.45f);
            Save("music_bells", 0, bel);

            // Layer 4: warm strings counter-melody, two long notes per chord
            float[] str = { 64, 67, 64, 72, 69, 72, 71, 74 };
            var st = new float[L];
            for (int i = 0; i < str.Length; i++)
            {
                float f = Midi(str[i] - 12), dur = 4 * beat;
                int n0 = S(i * 4 * beat), len = S(dur + 0.8f);
                var lp = Biquad.LP(1800);
                float ph = 0;
                for (int k = 0; k < len; k++)
                {
                    float t = k / (float)SR;
                    ph += 2f * Mathf.PI * f * (1f + 0.004f * Mathf.Sin(2f * Mathf.PI * 5f * t)) / SR;
                    float v = 0;
                    for (int h = 1; h <= 8; h++) v += Mathf.Sin(ph * h) / h;
                    float env = Mathf.Min(1f, t / 0.5f) * (t < dur ? 1f : Mathf.Exp(-(t - dur) / 0.3f));
                    st[(n0 + k) % L] += 0.15f * env * lp.Run(v);
                }
            }
            Normalize(st, 0.45f);
            Save("music_strings", 0, st);
        }

        static void WrapThud(float[] b, float t0, float g, float f0, float f1, float d, int L)
        {
            int s0 = S(t0); float ph = 0;
            for (int i = 0; i < S(d * 6); i++)
            {
                float t = i / (float)SR;
                ph += 2f * Mathf.PI * Mathf.Lerp(f0, f1, Mathf.Min(1f, t / 0.08f)) / SR;
                b[(s0 + i) % L] += g * Mathf.Sin(ph) * Env(t, 0.002f, d);
            }
        }

        static void WrapNoise(float[] b, float t0, float g, Biquad f, float a, float d, float len, int L)
        {
            int s0 = S(t0);
            for (int i = 0; i < S(len); i++)
            {
                float t = i / (float)SR;
                b[(s0 + Mathf.Max(0, i)) % L] += g * f.Run(Noise()) * Env(t, a, d);
            }
        }
    }
}
