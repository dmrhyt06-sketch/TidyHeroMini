using System;

namespace TidyHero.Audio
{
    /// <summary>
    /// SKY 88 NEWS sound (Hall TV breaking news): the station's jingle. Pure math (no Unity calls): runs on a worker thread.
    /// Our own melody. (The procedural anchor voice was removed: the owner found it sounded artificial.)
    /// </summary>
    public static class NewsAudio
    {
        public const int Rate = 32000;

        // =====================================================================================================
        // Jingle: "ta-ta-TAAA" brass call over a stab + boom, a rising arpeggio and riser, a final D major chord with a bell.
        // =====================================================================================================

        /// <summary>The SKY 88 NEWS jingle (~2.7 s, mono, <see cref="Rate"/>). Always the same: a station ident has to be recognisable.</summary>
        public static float[] JingleSamples()
        {
            const float len = 2.75f;
            var d = new float[(int)(len * Rate)];
            var rng = new Random(88);
            // D major. Brass call, 150 BPM (16th = 0.1 s).
            float D4 = 293.66f, Fs4 = 369.99f, A4 = 440f, D5 = 587.33f, E5 = 659.25f, Fs5 = 739.99f, G5 = 783.99f, A5 = 880f, D6 = 1174.66f;
            float G3 = 196f, B3 = 246.94f, D3 = 146.83f, A3 = 220f;
            // opening stab + boom
            foreach (float f in new[] { D4, Fs4, A4, D5 }) Brass(d, 0f, 0.24f, f, 0.16f, 0.08f, rng);
            Brass(d, 0f, 0.3f, D3, 0.2f, 0.1f, rng);
            Boom(d, 0f, 1f);
            // "ta-ta-TAAA"
            Brass(d, 0.30f, 0.09f, D5, 0.34f, 0.04f, rng);
            Brass(d, 0.42f, 0.09f, D5, 0.34f, 0.04f, rng);
            Brass(d, 0.54f, 0.52f, A5, 0.40f, 0.10f, rng);
            Brass(d, 0.54f, 0.52f, A4, 0.16f, 0.10f, rng);
            // rising arpeggio (synth pluck) under the held note
            float[] arp = { D4, Fs4, A4, D5, Fs5, A5 };
            for (int i = 0; i < arp.Length; i++) Pluck(d, 0.58f + i * 0.08f, 0.16f, arp[i], 0.13f);
            // second call, climbing, a G major stab under it
            foreach (float f in new[] { G3, B3, D4 }) Brass(d, 1.14f, 0.2f, f, 0.13f, 0.06f, rng);
            Brass(d, 1.14f, 0.11f, E5, 0.32f, 0.04f, rng);
            Brass(d, 1.28f, 0.11f, Fs5, 0.32f, 0.04f, rng);
            Brass(d, 1.42f, 0.11f, G5, 0.33f, 0.04f, rng);
            Brass(d, 1.56f, 0.13f, A5, 0.35f, 0.05f, rng);
            float[] arp2 = { A3, D4, Fs4, A4, D5, E5 };
            for (int i = 0; i < arp2.Length; i++) Pluck(d, 1.14f + i * 0.1f, 0.14f, arp2[i], 0.1f);
            Riser(d, 0.95f, 0.78f, 0.16f, rng);
            // final chord + bell + boom + shimmer
            foreach (float f in new[] { D4, A4, D5, Fs5 }) Brass(d, 1.72f, 0.85f, f, 0.15f, 0.35f, rng);
            Brass(d, 1.72f, 0.85f, D6, 0.26f, 0.35f, rng);
            Brass(d, 1.72f, 0.9f, D3, 0.18f, 0.35f, rng);
            Bell(d, 1.72f, D6, 0.22f);
            Boom(d, 1.72f, 0.8f);
            Shimmer(d, 1.72f, 0.9f, 0.08f, rng);
            Room(d, 0.16f);
            Finish(d, 0.82f, 0.12f);
            return d;
        }

        /// <summary>A brass voice: two detuned band-limited saws whose brightness opens with the attack (the "blat").</summary>
        static void Brass(float[] d, float start, float dur, float f, float amp, float release, Random rng)
        {
            int s0 = (int)(start * Rate), n = (int)((dur + release) * Rate);
            int harm = Math.Max(1, Math.Min(18, (int)(11000f / f)));
            float detune = 1.0035f;
            float ph1 = (float)rng.NextDouble(), ph2 = (float)rng.NextDouble();
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float env = t < 0.012f ? t / 0.012f : t < dur ? 1f - 0.22f * Math.Min(1f, (t - 0.012f) / 0.15f) : 0.78f * MathF.Exp(-(t - dur) / (release * 0.35f + 0.01f));
                float bright = 0.42f + 0.38f * MathF.Exp(-t / 0.06f) + 0.1f * env;
                float vib = t > 0.25f ? 1f + 0.004f * MathF.Sin(2f * MathF.PI * 5.6f * t) * Math.Min(1f, (t - 0.25f) / 0.2f) : 1f;
                float fa = f * vib, fb = f * vib * detune;
                ph1 += fa / Rate; if (ph1 > 1f) ph1 -= 1f;
                ph2 += fb / Rate; if (ph2 > 1f) ph2 -= 1f;
                float v = 0f, w = 1f;
                for (int k = 1; k <= harm; k++)
                {
                    float a = w / k;
                    v += a * (MathF.Sin(2f * MathF.PI * k * ph1) + 0.8f * MathF.Sin(2f * MathF.PI * k * ph2));
                    w *= bright;
                    if (w < 0.002f) break;
                }
                d[s0 + i] += v * env * amp * 0.5f;
            }
        }

        /// <summary>A short square-ish synth pluck (the rising tones).</summary>
        static void Pluck(float[] d, float start, float dur, float f, float amp)
        {
            int s0 = (int)(start * Rate), n = (int)(dur * Rate);
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Math.Min(1f, t / 0.004f) * MathF.Exp(-t / 0.06f);
                float ph = 2f * MathF.PI * f * t;
                float v = MathF.Sin(ph) + 0.3f * MathF.Sin(3f * ph) + 0.14f * MathF.Sin(5f * ph) + 0.25f * MathF.Sin(2f * ph);
                d[s0 + i] += v * env * amp;
            }
        }

        /// <summary>Timpani-like boom: a falling sine + a soft click.</summary>
        static void Boom(float[] d, float start, float amp)
        {
            int s0 = (int)(start * Rate), n = (int)(0.6f * Rate);
            float ph = 0f;
            var rng = new Random(7);
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 58f + 70f * MathF.Exp(-t / 0.05f);
                ph += 2f * MathF.PI * f / Rate;
                float v = MathF.Sin(ph) * MathF.Exp(-t / 0.22f) * Math.Min(1f, t / 0.003f);
                v += 0.35f * MathF.Sin(ph * 2.02f) * MathF.Exp(-t / 0.09f);
                v += ((float)rng.NextDouble() * 2f - 1f) * 0.3f * MathF.Exp(-t / 0.008f);
                d[s0 + i] += v * amp * 0.3f;
            }
        }

        /// <summary>Noise swept up through a resonator into the final chord.</summary>
        static void Riser(float[] d, float start, float dur, float amp, Random rng)
        {
            int s0 = (int)(start * Rate), n = (int)(dur * Rate);
            var r = new Reso();
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float u = i / (float)n;
                if ((i & 15) == 0) r.Set(500f * MathF.Pow(10f, u * 1.0f), 300f + 900f * u);
                float x = (float)rng.NextDouble() * 2f - 1f;
                d[s0 + i] += r.Run(x) * amp * u * u;
            }
        }

        /// <summary>Bell: inharmonic partials with their own decays.</summary>
        static void Bell(float[] d, float start, float f, float amp)
        {
            int s0 = (int)(start * Rate), n = (int)(1.0f * Rate);
            float[] p = { 1f, 2.0f, 2.76f, 5.4f }, a = { 1f, 0.5f, 0.4f, 0.18f }, tau = { 0.5f, 0.3f, 0.22f, 0.1f };
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)Rate, v = 0f;
                for (int k = 0; k < p.Length; k++) v += a[k] * MathF.Sin(2f * MathF.PI * f * p[k] * t) * MathF.Exp(-t / tau[k]);
                d[s0 + i] += v * amp * Math.Min(1f, t / 0.002f);
            }
        }

        /// <summary>A soft high noise tail (cymbal shimmer) on the final chord.</summary>
        static void Shimmer(float[] d, float start, float dur, float amp, Random rng)
        {
            int s0 = (int)(start * Rate), n = (int)(dur * Rate);
            float prev = 0f;
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float x = (float)rng.NextDouble() * 2f - 1f;
                float hp = x - prev; prev = x; // crude high-pass
                d[s0 + i] += hp * amp * MathF.Exp(-t / 0.3f) * Math.Min(1f, t / 0.003f);
            }
        }

        /// <summary>Klatt-style two-pole resonator with its gain normalised to 1 at the centre.</summary>
        struct Reso
        {
            float a, b, c, y1, y2;
            public void Set(float f, float bw)
            {
                float T = 1f / Rate;
                c = -MathF.Exp(-2f * MathF.PI * bw * T);
                b = 2f * MathF.Exp(-MathF.PI * bw * T) * MathF.Cos(2f * MathF.PI * f * T);
                a = 1f - b - c;
            }
            public float Run(float x)
            {
                float y = a * x + b * y1 + c * y2;
                y2 = y1; y1 = y;
                return y;
            }
        }

        /// <summary>A small, cheap room: a few feedback delays (no allocation beyond the delay lines).</summary>
        static void Room(float[] d, float mix)
        {
            int[] lens = { (int)(0.0297f * Rate), (int)(0.0371f * Rate), (int)(0.0411f * Rate), (int)(0.0437f * Rate) };
            var lines = new float[lens.Length][];
            var pos = new int[lens.Length];
            for (int k = 0; k < lens.Length; k++) lines[k] = new float[lens[k]];
            float lpState = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float x = d[i], wet = 0f;
                for (int k = 0; k < lens.Length; k++)
                {
                    float y = lines[k][pos[k]];
                    wet += y;
                    lines[k][pos[k]] = x + y * 0.6f;
                    if (++pos[k] >= lens[k]) pos[k] = 0;
                }
                lpState += (wet * 0.25f - lpState) * 0.35f;
                d[i] = x + lpState * mix;
            }
        }

        /// <summary>Normalise to <paramref name="peak"/>, short fade in / out.</summary>
        static void Finish(float[] d, float peak, float fadeOut)
        {
            float m = 0f;
            for (int i = 0; i < d.Length; i++) m = Math.Max(m, Math.Abs(d[i]));
            if (m <= 0f) return;
            float g = peak / m;
            int fo = (int)(fadeOut * Rate), fi = (int)(0.003f * Rate);
            for (int i = 0; i < d.Length; i++)
            {
                float e = 1f;
                if (i < fi) e = i / (float)fi;
                if (i > d.Length - fo) e = Math.Min(e, (d.Length - i) / (float)fo);
                d[i] *= g * e;
            }
        }
    }
}



