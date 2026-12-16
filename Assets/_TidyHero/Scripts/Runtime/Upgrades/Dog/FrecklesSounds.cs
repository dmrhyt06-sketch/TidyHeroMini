using UnityEngine;

namespace TidyHero.Upgrades.Dog
{
    /// <summary>Freckles' voice and foley, generated in code (small, soft, never harsh). Played through GameAudio.Effects.</summary>
    public static class FrecklesSounds
    {
        const int Rate = 22050;

        static AudioClip Clip(string name, float[] data)
        {
            AudioClip c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        /// <summary>A small friendly bark: a pitch that jumps up and falls, with a soft formant and a breath of noise.</summary>
        public static AudioClip Bark(float pitch, float length, int seed)
        {
            var rng = new System.Random(seed);
            int n = (int)(length * Rate);
            var data = new float[n];
            float ph = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Min(1f, t / 0.06f) * Mathf.Pow(1f - t, 2.2f);
                float f = pitch * (1f + 0.75f * Mathf.Sin(Mathf.Min(1f, t * 2.6f) * Mathf.PI) - 0.34f * t);
                ph += f / Rate;
                float saw = 2f * (ph - Mathf.Floor(ph)) - 1f;
                float body = Mathf.Sin(ph * Mathf.PI * 2f) * 0.62f + saw * 0.3f + Mathf.Sin(ph * Mathf.PI * 6f) * 0.18f;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp += (body + noise * 0.14f - lp) * 0.42f;
                data[i] = lp * env * 0.55f;
            }
            return Clip("FrecklesBark", data);
        }

        /// <summary>One soft pant: breath in and out (filtered noise).</summary>
        public static AudioClip Pant()
        {
            var rng = new System.Random(5);
            int n = (int)(0.62f * Rate);
            var data = new float[n];
            float lp = 0f, hp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f)), 1.4f) * (t < 0.5f ? 0.72f : 1f);
                float w = (float)rng.NextDouble() * 2f - 1f;
                lp += (w - lp) * 0.34f;
                hp += (lp - hp) * 0.05f;
                data[i] = (lp - hp) * env * 0.20f;
            }
            return Clip("FrecklesPant", data);
        }

        /// <summary>The rubber ball: a quick rising "squee".</summary>
        public static AudioClip Squeak()
        {
            int n = (int)(0.17f * Rate);
            var data = new float[n];
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float f = 980f + 950f * Mathf.Sin(t * Mathf.PI * 0.8f);
                ph += f / Rate;
                float env = Mathf.Min(1f, t / 0.08f) * Mathf.Pow(1f - t, 1.4f);
                data[i] = (Mathf.Sin(ph * Mathf.PI * 2f) + 0.25f * Mathf.Sin(ph * Mathf.PI * 4f)) * env * 0.3f;
            }
            return Clip("FrecklesSqueak", data);
        }

        /// <summary>A soft paw on the floor.</summary>
        public static AudioClip Paw()
        {
            var rng = new System.Random(9);
            int n = (int)(0.06f * Rate);
            var data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                lp += ((float)rng.NextDouble() * 2f - 1f - lp) * 0.16f;
                data[i] = (lp + Mathf.Sin(t * 62f) * 0.4f) * Mathf.Pow(1f - t, 3f) * 0.34f;
            }
            return Clip("FrecklesPaw", data);
        }

        /// <summary>Take-off: a soft rising rush of air.</summary>
        public static AudioClip Whoosh()
        {
            var rng = new System.Random(21);
            int n = (int)(0.5f * Rate);
            var data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                lp += ((float)rng.NextDouble() * 2f - 1f - lp) * Mathf.Lerp(0.05f, 0.34f, Mathf.Sin(t * Mathf.PI));
                data[i] = lp * Mathf.Sin(t * Mathf.PI) * 0.75f;
            }
            return Clip("FrecklesWhoosh", data);
        }

        /// <summary>Eye beams: a short, soft, buzzy "bzzt" that falls in pitch.</summary>
        public static AudioClip Beam()
        {
            int n = (int)(0.62f * Rate);
            var data = new float[n];
            float ph = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                ph += Mathf.Lerp(1180f, 420f, t) * (1f + 0.05f * Mathf.Sin(t * 170f)) / Rate;
                float tri = 2f * Mathf.Abs(2f * (ph - Mathf.Floor(ph + 0.5f))) - 1f;
                lp += (tri - lp) * 0.32f;
                data[i] = lp * Mathf.Min(1f, t / 0.03f) * Mathf.Pow(1f - t, 1.4f) * 0.32f;
            }
            return Clip("FrecklesBeam", data);
        }

        /// <summary>Little poof for the teleport fallback and the entrance.</summary>
        public static AudioClip Poof()
        {
            var rng = new System.Random(3);
            int n = (int)(0.3f * Rate);
            var data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                lp += ((float)rng.NextDouble() * 2f - 1f - lp) * Mathf.Lerp(0.5f, 0.05f, t);
                data[i] = lp * Mathf.Min(1f, t / 0.04f) * Mathf.Pow(1f - t, 2f) * 0.5f;
            }
            return Clip("FrecklesPoof", data);
        }
    }
}
