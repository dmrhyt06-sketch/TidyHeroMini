using System;
using System.IO;
using UnityEngine;

namespace TidyMini.EditorTools
{
    /// <summary>Tiny offline DSP kit used by SoundSynth to render the placeholder / AI sounds to .wav.</summary>
    public static class Dsp
    {
        public const int SR = 44100;
        public static System.Random R = new System.Random(1);

        public static float Noise() => (float)(R.NextDouble() * 2.0 - 1.0);
        public static float Range(float a, float b) => a + (float)R.NextDouble() * (b - a);
        public static float[] Buf(float seconds) => new float[Mathf.CeilToInt(seconds * SR)];
        public static int S(float seconds) => Mathf.RoundToInt(seconds * SR);

        /// <summary>Attack then exponential decay (d = time constant).</summary>
        public static float Env(float t, float a, float d)
        {
            if (t < 0f) return 0f;
            if (t < a) return t / Mathf.Max(a, 1e-5f);
            return Mathf.Exp(-(t - a) / Mathf.Max(d, 1e-5f));
        }

        /// <summary>Smooth bump 0 → 1 → 0 over [0, len].</summary>
        public static float Bump(float t, float len)
        {
            if (t <= 0f || t >= len) return 0f;
            return Mathf.Sin(Mathf.PI * t / len);
        }

        public struct Biquad
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;

            public static Biquad LP(float f, float q = 0.707f) { var b = new Biquad(); b.SetLP(f, q); return b; }
            public static Biquad HP(float f, float q = 0.707f) { var b = new Biquad(); b.SetHP(f, q); return b; }
            public static Biquad BP(float f, float q = 1f) { var b = new Biquad(); b.SetBP(f, q); return b; }

            public void SetLP(float f, float q)
            {
                Calc(f, q, out float w, out float cs, out float alpha);
                float a0 = 1 + alpha;
                b0 = (1 - cs) / 2 / a0; b1 = (1 - cs) / a0; b2 = b0;
                a1 = -2 * cs / a0; a2 = (1 - alpha) / a0;
            }

            public void SetHP(float f, float q)
            {
                Calc(f, q, out float w, out float cs, out float alpha);
                float a0 = 1 + alpha;
                b0 = (1 + cs) / 2 / a0; b1 = -(1 + cs) / a0; b2 = b0;
                a1 = -2 * cs / a0; a2 = (1 - alpha) / a0;
            }

            /// <summary>Band-pass with 0 dB peak gain.</summary>
            public void SetBP(float f, float q)
            {
                Calc(f, q, out float w, out float cs, out float alpha);
                float a0 = 1 + alpha;
                b0 = alpha / a0; b1 = 0; b2 = -alpha / a0;
                a1 = -2 * cs / a0; a2 = (1 - alpha) / a0;
            }

            static void Calc(float f, float q, out float w, out float cs, out float alpha)
            {
                f = Mathf.Clamp(f, 10f, SR * 0.45f);
                w = 2f * Mathf.PI * f / SR;
                cs = Mathf.Cos(w);
                alpha = Mathf.Sin(w) / (2f * Mathf.Max(q, 0.05f));
            }

            public float Run(float x)
            {
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }

        /// <summary>Adds struck-bar partials (bell / marimba / clink) starting at t0.</summary>
        public static void Partials(float[] buf, float t0, float f0, float[] ratios, float[] amps, float[] decays,
            float gain, float attack = 0.001f, bool wrap = false)
        {
            int start = S(t0);
            int len = buf.Length;
            for (int p = 0; p < ratios.Length; p++)
            {
                float f = f0 * ratios[p];
                if (f > SR * 0.45f) continue;
                float ph = Range(0f, 6.28f);
                float dph = 2f * Mathf.PI * f / SR;
                int n = Mathf.Min(S(decays[p] * 7f + attack), wrap ? len : len - start);
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR;
                    int idx = start + i;
                    if (wrap) idx = ((idx % len) + len) % len; else if (idx < 0) continue; else if (idx >= len) break;
                    buf[idx] += gain * amps[p] * Env(t, attack, decays[p]) * Mathf.Sin(ph + dph * i);
                }
            }
        }

        public static void Normalize(float[] buf, float peak)
        {
            float m = 1e-6f;
            for (int i = 0; i < buf.Length; i++) m = Mathf.Max(m, Mathf.Abs(buf[i]));
            float g = peak / m;
            for (int i = 0; i < buf.Length; i++) buf[i] *= g;
        }

        /// <summary>Short fade in/out so one-shots never click.</summary>
        public static void Fade(float[] buf, float inSec, float outSec, int channels = 1)
        {
            int frames = buf.Length / channels;
            int fi = Mathf.Max(1, S(inSec)), fo = Mathf.Max(1, S(outSec));
            for (int i = 0; i < frames; i++)
            {
                float g = 1f;
                if (i < fi) g = i / (float)fi;
                int r = frames - 1 - i;
                if (r < fo) g = Mathf.Min(g, r / (float)fo);
                for (int c = 0; c < channels; c++) buf[i * channels + c] *= g;
            }
        }

        /// <summary>Makes a seamless loop by cross-fading the tail into the head. Returns a shorter buffer.</summary>
        public static float[] Loopify(float[] buf, float xfadeSec, int channels = 1)
        {
            int frames = buf.Length / channels;
            int xf = Mathf.Min(S(xfadeSec), frames / 3);
            int outFrames = frames - xf;
            var o = new float[outFrames * channels];
            for (int i = 0; i < outFrames; i++)
            {
                for (int c = 0; c < channels; c++)
                {
                    float v = buf[i * channels + c];
                    if (i < xf)
                    {
                        float t = i / (float)xf;
                        float tail = buf[(outFrames + i) * channels + c];
                        v = v * Mathf.Sqrt(t) + tail * Mathf.Sqrt(1f - t);
                    }
                    o[i * channels + c] = v;
                }
            }
            return o;
        }

        public static void WriteWav(string path, float[] data, int channels)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int bytes = data.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + bytes);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16);
                w.Write((short)1);
                w.Write((short)channels);
                w.Write(SR);
                w.Write(SR * channels * 2);
                w.Write((short)(channels * 2));
                w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(bytes);
                for (int i = 0; i < data.Length; i++)
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(data[i] * 32767f), -32768, 32767));
            }
        }

        public static float Midi(float note) => 440f * Mathf.Pow(2f, (note - 69f) / 12f);
    }
}
