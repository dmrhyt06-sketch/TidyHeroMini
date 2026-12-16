using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.Upgrades.Dog
{
    /// <summary>
    /// The title dog's flight as tables over time, made once: a closed route is smoothed (cubic B-spline, then a Gaussian over
    /// arc length), gets a speed profile (slower high up, faster low, never more sideways force than <see cref="MaxSide"/>,
    /// braking into the hovers), is re-sampled in equal time steps and smoothed again; heading, climb, bank (anticipating the
    /// turn), flare, hover weight and barrel rolls are derived from it and smoothed the same way. Reading it with a cubic
    /// B-spline gives C2 motion at any frame rate: nothing is integrated per frame, so a long frame can't make him jump.
    /// </summary>
    public sealed class TitleFlightPath
    {
        public struct Key
        {
            public Vector3 p;
            public int roll;    // barrel roll passing here: +1 / -1
            public bool hover;
        }

        const int Dense = 1600;
        const float Step = 1f / 60f;
        const float SmoothLength = 0.42f;   // m, Gaussian over the route
        const float Cruise = 3.7f, MinSpeed = 2.3f, MaxSpeed = 5.2f, HoverSpeed = 0.10f, HoverReach = 1.25f;
        const float MaxSide = 8.5f, MaxAlong = 4.2f; // m/s2
        const float BankLead = 0.12f, RollSeconds = 1.7f;

        public float Duration { get; private set; }
        public float Length { get; private set; }
        int n;
        Vector3[] pos;
        float[] heading, pitch, bank, lean, hover, speed;
        /// <summary>Times of the rolls and hovers (for sounds).</summary>
        public readonly List<float> RollTimes = new(), HoverTimes = new();

        public void Build(Key[] keys)
        {
            // 1. Route: periodic B-spline, equal arc steps, Gaussian.
            var raw = new Vector3[Dense];
            for (int i = 0; i < Dense; i++) raw[i] = Spline(keys, i * keys.Length / (float)Dense);
            Vector3[] route = Resample(raw, Dense, out float len);
            // Where each key lies along the route (the spline passes the same place more than once: a nearest point must be searched locally).
            var mark = new int[keys.Length];
            float walked = 0f;
            for (int k = 0, i = 0; k < keys.Length; k++)
            {
                for (; i < k * Dense / keys.Length; i++) walked += Vector3.Distance(raw[i], raw[i + 1]);
                mark[k] = W(Mathf.RoundToInt(walked / len * Dense));
            }
            Smooth(route, SmoothLength / (len / Dense));
            route = Resample(route, Dense, out len);
            Length = len;
            float ds = len / Dense;

            // 2. Speed over the route.
            var v = new float[Dense];
            var hoverAt = new List<int>();
            for (int k = 0; k < keys.Length; k++)
            {
                if (keys[k].hover) hoverAt.Add(mark[k] = Nearest(route, keys[k].p, mark[k]));
            }
            for (int i = 0; i < Dense; i++)
            {
                float b = Cruise + (3.9f - route[i].y) * 0.42f; // trades height for speed
                Vector3 c = (route[W(i + 6)] - 2f * route[i] + route[W(i - 6)]) / (36f * ds * ds);
                b = Mathf.Min(Mathf.Clamp(b, MinSpeed, MaxSpeed), Mathf.Sqrt(MaxSide / Mathf.Max(0.05f, c.magnitude)));
                foreach (int h in hoverAt)
                {
                    int d = Mathf.Abs(i - h);
                    float m = Mathf.Min(d, Dense - d) * ds;
                    float x = Mathf.Clamp01((m - 0.1f) / HoverReach);
                    b = Mathf.Min(b, HoverSpeed + (b - HoverSpeed) * x * x * (3f - 2f * x));
                }
                v[i] = b;
            }
            for (int pass = 0; pass < 2; pass++) // no harder braking or speeding up than MaxAlong
            {
                for (int i = 0; i < Dense * 2; i++)
                {
                    int a = i % Dense, b = (i + 1) % Dense;
                    v[b] = Mathf.Min(v[b], Mathf.Sqrt(v[a] * v[a] + 2f * MaxAlong * ds));
                }
                for (int i = Dense * 2; i > 0; i--)
                {
                    int a = i % Dense, b = (i - 1) % Dense;
                    v[b] = Mathf.Min(v[b], Mathf.Sqrt(v[a] * v[a] + 2f * MaxAlong * ds));
                }
                Smooth(v, 0.2f / ds);
            }

            // 3. Equal time steps.
            var time = new float[Dense + 1];
            for (int i = 0; i < Dense; i++) time[i + 1] = time[i] + 2f * ds / (v[i] + v[W(i + 1)]);
            Duration = time[Dense];
            n = Mathf.Max(16, Mathf.RoundToInt(Duration / Step));
            pos = new Vector3[n];
            var tangent = new Vector3[n];
            hover = new float[n];
            speed = new float[n];
            var arc = new float[n];
            for (int i = 0, j = 0; i < n; i++)
            {
                float t = Duration * i / n;
                while (j < Dense - 1 && time[j + 1] < t) j++;
                float f = Mathf.Clamp01((t - time[j]) / Mathf.Max(1e-6f, time[j + 1] - time[j]));
                pos[i] = Vector3.Lerp(route[j], route[W(j + 1)], f);
                tangent[i] = (route[W(j + 5)] - route[W(j - 5)]).normalized;
                arc[i] = (j + f) * ds;
            }
            Smooth(pos, 5f);
            Smooth(tangent, 6f);
            float dt = Duration / n;
            for (int i = 0; i < n; i++)
            {
                speed[i] = (pos[P(i + 1)] - pos[P(i - 1)]).magnitude / (2f * dt);
                hover[i] = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.5f, speed[i]));
            }
            Smooth(hover, 9f);

            // 4. Attitude.
            heading = new float[n];
            pitch = new float[n];
            bank = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 g = tangent[i];
                float h = Mathf.Atan2(g.x, g.z) * Mathf.Rad2Deg;
                heading[i] = i == 0 ? h : heading[i - 1] + Mathf.DeltaAngle(heading[i - 1], h);
                Vector3 a = (pos[P(i + 1)] - 2f * pos[i] + pos[P(i - 1)]) / (dt * dt);
                Vector3 flat = new Vector3(g.x, 0f, g.z).normalized, right = new(flat.z, 0f, -flat.x);
                bank[i] = -Mathf.Atan2(Vector3.Dot(a, right), 7f) * Mathf.Rad2Deg;
                float climb = -Mathf.Atan2(g.y, new Vector2(g.x, g.z).magnitude) * Mathf.Rad2Deg * 0.8f;
                // Braking lifts the nose (the flare), the take-off kick drops it.
                pitch[i] = Mathf.Clamp(climb, -30f, 32f) * (1f - hover[i]) - 3f + Mathf.Clamp(Vector3.Dot(a, g) * 4.2f, -20f, 13f) - 9f * hover[i];
            }
            Wind = Mathf.Round((heading[n - 1] + Mathf.DeltaAngle(heading[n - 1], heading[0]) - heading[0]) / 360f) * 360f;
            SmoothAngles(heading, 7f);
            for (int i = 0; i < n; i++) bank[i] = Mathf.Clamp(bank[i], -50f, 50f) * (1f - 0.9f * hover[i]);
            Smooth(bank, 7f);
            Smooth(pitch, 8f);
            // He banks a little before the turn itself.
            int lead = Mathf.RoundToInt(BankLead / dt);
            var led = new float[n];
            for (int i = 0; i < n; i++) led[i] = bank[P(i + lead)];
            bank = led;
            lean = (float[])led.Clone();

            // 5. Rolls: a small counter-dip, then one full turn (smootherstep). Opposite pairs, so the sum over a lap is zero.
            RollTimes.Clear();
            HoverTimes.Clear();
            for (int k = 0; k < keys.Length; k++)
            {
                if (keys[k].roll == 0 && !keys[k].hover) continue;
                float at = time[mark[k]];
                if (keys[k].hover) { HoverTimes.Add(at - 0.5f); continue; }
                RollTimes.Add(at - RollSeconds * 0.4f);
                for (int i = 0; i < n; i++)
                {
                    float t = i * dt - (at - RollSeconds * 0.5f);
                    float x = Mathf.Clamp01(t / RollSeconds);
                    float dip = t > -0.5f && t < 0.25f ? Mathf.Sin((t + 0.5f) / 0.75f * Mathf.PI) : 0f;
                    bank[i] += keys[k].roll * (360f * x * x * x * (x * (x * 6f - 15f) + 10f) - 13f * dip * dip);
                }
            }
            SmoothAngles(bank, 4f, 0f);
        }

        /// <summary>Degrees the heading turns over one lap.</summary>
        float Wind;

        /// <summary>Index of the route point nearest to p; within a twelfth of the lap around <paramref name="near"/> (-1: the lap's start).</summary>
        static int Nearest(Vector3[] route, Vector3 p, int near)
        {
            if (near < 0) near = 0;
            int best = near, reach = Dense / 12;
            for (int i = near - reach; i <= near + reach; i++)
                if ((route[W(i)] - p).sqrMagnitude < (route[W(best)] - p).sqrMagnitude) best = i;
            return W(best);
        }

        static int W(int i) => (i % Dense + Dense) % Dense;
        int P(int i) => (i % n + n) % n;

        static Vector3 Spline(Key[] k, float u)
        {
            int i = Mathf.FloorToInt(u), c = k.Length;
            float f = u - i, f2 = f * f, f3 = f2 * f;
            Vector3 a = k[(i - 1 + c) % c].p, b = k[i % c].p, d = k[(i + 1) % c].p, e = k[(i + 2) % c].p;
            return (a * (1f - 3f * f + 3f * f2 - f3) + b * (4f - 6f * f2 + 3f * f3) + d * (1f + 3f * f + 3f * f2 - 3f * f3) + e * f3) / 6f;
        }

        static Vector3[] Resample(Vector3[] src, int count, out float length)
        {
            int m = src.Length;
            var cum = new float[m + 1];
            for (int i = 0; i < m; i++) cum[i + 1] = cum[i] + Vector3.Distance(src[i], src[(i + 1) % m]);
            length = cum[m];
            var o = new Vector3[count];
            for (int i = 0, j = 0; i < count; i++)
            {
                float d = length * i / count;
                while (j < m - 1 && cum[j + 1] < d) j++;
                o[i] = Vector3.Lerp(src[j], src[(j + 1) % m], (d - cum[j]) / Mathf.Max(1e-6f, cum[j + 1] - cum[j]));
            }
            return o;
        }

        static float[] Kernel(float sigma, out int half)
        {
            half = Mathf.Max(1, Mathf.CeilToInt(sigma * 3f));
            var k = new float[half * 2 + 1];
            float sum = 0f;
            for (int i = -half; i <= half; i++) sum += k[i + half] = Mathf.Exp(-i * i / (2f * sigma * sigma));
            for (int i = 0; i < k.Length; i++) k[i] /= sum;
            return k;
        }

        static void Smooth(Vector3[] a, float sigma)
        {
            float[] k = Kernel(sigma, out int half);
            int m = a.Length;
            var o = new Vector3[m];
            for (int i = 0; i < m; i++)
            {
                Vector3 s = Vector3.zero;
                for (int j = -half; j <= half; j++) s += a[((i + j) % m + m) % m] * k[j + half];
                o[i] = s;
            }
            o.CopyTo(a, 0);
        }

        static void Smooth(float[] a, float sigma)
        {
            float[] k = Kernel(sigma, out int half);
            int m = a.Length;
            var o = new float[m];
            for (int i = 0; i < m; i++)
            {
                float s = 0f;
                for (int j = -half; j <= half; j++) s += a[((i + j) % m + m) % m] * k[j + half];
                o[i] = s;
            }
            o.CopyTo(a, 0);
        }

        void SmoothAngles(float[] a, float sigma, float? wind = null)
        {
            float w = wind ?? Wind;
            float[] k = Kernel(sigma, out int half);
            int m = a.Length;
            var o = new float[m];
            for (int i = 0; i < m; i++)
            {
                float s = 0f;
                for (int j = -half; j <= half; j++)
                {
                    int q = i + j;
                    s += (q < 0 ? a[q + m] - w : q >= m ? a[q - m] + w : a[q]) * k[j + half];
                }
                o[i] = s;
            }
            o.CopyTo(a, 0);
        }

        // ---------------- Reading (cubic B-spline in time) ----------------

        void At(float t, out int i, out float f)
        {
            float x = Mathf.Repeat(t, Duration) / Duration * n;
            i = Mathf.Min((int)x, n - 1);
            f = x - i;
        }

        static void Weights(float f, out float a, out float b, out float c, out float d)
        {
            float f2 = f * f, f3 = f2 * f;
            a = (1f - 3f * f + 3f * f2 - f3) / 6f;
            b = (4f - 6f * f2 + 3f * f3) / 6f;
            c = (1f + 3f * f + 3f * f2 - 3f * f3) / 6f;
            d = f3 / 6f;
        }

        public Vector3 Position(float t)
        {
            At(t, out int i, out float f);
            Weights(f, out float a, out float b, out float c, out float d);
            return pos[P(i - 1)] * a + pos[i] * b + pos[P(i + 1)] * c + pos[P(i + 2)] * d;
        }

        float Read(float[] v, float t)
        {
            At(t, out int i, out float f);
            Weights(f, out float a, out float b, out float c, out float d);
            return v[P(i - 1)] * a + v[i] * b + v[P(i + 1)] * c + v[P(i + 2)] * d;
        }

        float ReadAngle(float[] v, float t)
        {
            At(t, out int i, out float f);
            Weights(f, out float a, out float b, out float c, out float d);
            float m = v[i];
            return m + Mathf.DeltaAngle(m, v[P(i - 1)]) * a + Mathf.DeltaAngle(m, v[P(i + 1)]) * c + Mathf.DeltaAngle(m, v[P(i + 2)]) * d;
        }

        public float Heading(float t) => ReadAngle(heading, t);
        public float Bank(float t) => ReadAngle(bank, t);
        /// <summary>The bank of the turns only, without the barrel rolls.</summary>
        public float Lean(float t) => Read(lean, t);
        public float Pitch(float t) => Read(pitch, t);
        public float Hover(float t) => Read(hover, t);
        public float Speed(float t) => Read(speed, t);
    }
}
