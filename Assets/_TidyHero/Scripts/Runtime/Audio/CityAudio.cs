using UnityEngine;

namespace TidyHero.Audio
{
    /// <summary>
    /// Procedural placeholder sounds for city world events.
    /// The player is ~170 m up and behind thick glass, so everything is generated already muffled
    /// (low-passed, no crisp highs); Unity's 3D rolloff, doppler and a speed-of-sound delay do the rest.
    /// </summary>
    public static partial class CityAudio
    {
        public const int Rate = 22050;
        const float TwoPi = Mathf.PI * 2f;

        // ---------------- Filters & helpers ----------------

        struct OnePole
        {
            float a, y;
            public OnePole(float cutoff) { a = 1f - Mathf.Exp(-TwoPi * cutoff / Rate); y = 0f; }
            public float Process(float x) => y += a * (x - y);
        }

        struct BandPass
        {
            float b0, b2, a1, a2, x1, x2, y1, y2;
            public BandPass(float freq, float q) { b0 = b2 = a1 = a2 = x1 = x2 = y1 = y2 = 0f; Set(freq, q); }

            public void Set(float freq, float q)
            {
                float w = TwoPi * Mathf.Clamp(freq, 20f, Rate * 0.45f) / Rate;
                float alpha = Mathf.Sin(w) / (2f * q);
                float a0 = 1f + alpha;
                b0 = alpha / a0; b2 = -alpha / a0;
                a1 = -2f * Mathf.Cos(w) / a0; a2 = (1f - alpha) / a0;
            }

            public float Process(float x)
            {
                float y = b0 * x + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }

        static float[] Buffer(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];

        static void Normalize(float[] d, float peak)
        {
            float max = 1e-6f;
            foreach (float v in d) max = Mathf.Max(max, Mathf.Abs(v));
            float g = peak / max;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
        }

        static void LowPass(float[] d, float cutoff, int passes = 2)
        {
            for (int p = 0; p < passes; p++)
            {
                var f = new OnePole(cutoff);
                for (int i = 0; i < d.Length; i++) d[i] = f.Process(d[i]);
            }
        }

        static void Fade(float[] d, float inSec, float outSec)
        {
            int fi = (int)(inSec * Rate), fo = (int)(outSec * Rate);
            for (int i = 0; i < fi && i < d.Length; i++) d[i] *= i / (float)fi;
            for (int i = 0; i < fo && i < d.Length; i++) d[d.Length - 1 - i] *= i / (float)fo;
        }

        /// <summary>Crossfades the tail into the head so the clip loops without a click.</summary>
        static float[] MakeLoop(float[] d, float crossSec)
        {
            int x = (int)(crossSec * Rate);
            var o = new float[d.Length - x];
            System.Array.Copy(d, o, o.Length);
            for (int i = 0; i < x; i++)
            {
                float k = i / (float)x;
                o[i] = d[i] * k + d[o.Length + i] * (1f - k);
            }
            return o;
        }

        /// <summary>Small "distant city" reflections: two feedback combs.</summary>
        static void Echo(float[] d, float amount)
        {
            int[] delays = { (int)(0.061f * Rate), (int)(0.113f * Rate) };
            var src = (float[])d.Clone();
            foreach (int delay in delays)
            {
                var buf = new float[d.Length];
                for (int i = 0; i < d.Length; i++)
                {
                    float fb = i >= delay ? buf[i - delay] : 0f;
                    buf[i] = src[i] + fb * 0.45f;
                    d[i] += (buf[i] - src[i]) * amount;
                }
            }
        }

        static AudioClip Clip(string name, float[] d)
        {
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        // ---------------- Clips ----------------

        /// <summary>Crowd screams from far below: several formant-filtered voices with rising/falling pitch.</summary>
        public static AudioClip Screams(int seed = 2)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float[] d = Buffer(5f);

            int voices = 7;
            for (int v = 0; v < voices; v++)
            {
                float start = R(0f, 1.6f), dur = R(0.9f, 2.2f);
                float f0 = rng.NextDouble() < 0.65 ? R(380f, 620f) : R(220f, 330f);
                float vibRate = R(5f, 7.5f), vibDepth = R(0.02f, 0.05f);
                float amp = R(0.5f, 1f);
                // Vowel "aaah" / "eeeh" formants.
                bool ah = rng.NextDouble() < 0.6;
                var f1 = new BandPass(ah ? 850f : 600f, 6f);
                var f2 = new BandPass(ah ? 1250f : 1900f, 8f);
                var f3 = new BandPass(2800f, 10f);
                float phase = 0f;

                int i0 = (int)(start * Rate), i1 = Mathf.Min(d.Length, (int)((start + dur) * Rate));
                for (int i = i0; i < i1; i++)
                {
                    float t = (i - i0) / (float)Rate, k = t / dur;
                    float contour = 1f + 0.35f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 1.6f)) - 0.25f * k;
                    float f = f0 * contour * (1f + vibDepth * Mathf.Sin(TwoPi * vibRate * t));
                    phase += f / Rate;
                    phase -= Mathf.Floor(phase);
                    float saw = 2f * phase - 1f;
                    float breath = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.25f;
                    float src = saw + breath;
                    float voice = f1.Process(src) + 0.6f * f2.Process(src) + 0.25f * f3.Process(src);
                    float env = Mathf.Min(1f, t / 0.06f) * Mathf.Min(1f, (dur - t) / 0.25f);
                    d[i] += voice * env * amp;
                }
            }
            LowPass(d, 1700f, 2);
            Echo(d, 0.5f);
            Fade(d, 0.01f, 0.6f);
            Normalize(d, 0.8f);
            return Clip("Screams", d);
        }

        /// <summary>Wailing emergency siren, far away.</summary>
        public static AudioClip Siren()
        {
            float[] d = Buffer(9f);
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 720f + 420f * (0.5f - 0.5f * Mathf.Cos(TwoPi * t / 3.2f));
                phase += f / Rate;
                float s = Mathf.Sin(TwoPi * phase) + 0.35f * Mathf.Sin(TwoPi * phase * 2f) + 0.15f * Mathf.Sin(TwoPi * phase * 3f);
                d[i] = s;
            }
            LowPass(d, 1400f, 2);
            Echo(d, 0.4f);
            Fade(d, 1.5f, 2f);
            Normalize(d, 0.7f);
            return Clip("Siren", d);
        }

        /// <summary>Seamless 2 s helicopter loop: blade slap at 16 Hz plus turbine whine.</summary>
        public static AudioClip Helicopter()
        {
            var rng = new System.Random(5);
            float[] d = Buffer(2f);
            const float bladeHz = 16f;
            float period = Rate / bladeHz;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float local = (i % period) / Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float slap = noise * Mathf.Exp(-local * 70f) + Mathf.Sin(TwoPi * 60f * local) * Mathf.Exp(-local * 40f) * 0.8f;
                float whine = Mathf.Sin(TwoPi * 1100f * t) * 0.05f;
                float body = Mathf.Sin(TwoPi * 32f * t) * 0.25f;
                d[i] = slap + whine + body;
            }
            LowPass(d, 900f, 2);
            Normalize(d, 0.85f);
            return Clip("Helicopter", d);
        }

        /// <summary>Air rushing past: a band-passed noise sweep (doppler comes from the moving source).</summary>
        public static AudioClip Whoosh(int seed = 6)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(3f);
            var bp = new BandPass(400f, 1.2f);
            for (int i = 0; i < d.Length; i++)
            {
                float k = i / (float)d.Length;
                float bell = Mathf.Exp(-Mathf.Pow((k - 0.45f) / 0.18f, 2f));
                if ((i & 31) == 0) bp.Set(300f + 1500f * bell, 1.2f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                d[i] = bp.Process(n) * bell + Mathf.Sin(TwoPi * 70f * i / Rate) * bell * 0.15f;
            }
            LowPass(d, 2200f, 1);
            Normalize(d, 0.9f);
            return Clip("Whoosh", d);
        }

        /// <summary>Flock: soft wing flutter with a few chirps, loopable.</summary>
        public static AudioClip Flock()
        {
            var rng = new System.Random(8);
            float[] d = Buffer(4.5f);
            var bp = new BandPass(500f, 1f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float flutter = bp.Process(n) * (0.5f + 0.5f * Mathf.Sin(TwoPi * 9f * t)) * 0.6f;
                d[i] = flutter;
            }
            for (int c = 0; c < 9; c++)
            {
                int start = rng.Next(d.Length - Rate / 4);
                float f0 = 2400f + (float)rng.NextDouble() * 1400f;
                float len = 0.06f + (float)rng.NextDouble() * 0.08f;
                float phase = 0f;
                for (int i = 0; i < len * Rate; i++)
                {
                    float t = i / (float)Rate;
                    phase += (f0 + 2500f * t / len) / Rate;
                    d[start + i] += Mathf.Sin(TwoPi * phase) * Mathf.Sin(Mathf.PI * t / len) * 0.8f;
                }
            }
            LowPass(d, 2600f, 1);
            d = MakeLoop(d, 0.5f);
            Normalize(d, 0.7f);
            return Clip("Flock", d);
        }

        /// <summary>Colossal flying base: seamless deep drone with slow beating.</summary>
        public static AudioClip SkyBaseDrone()
        {
            var rng = new System.Random(9);
            float[] d = Buffer(4.6f);
            float brown = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                brown = Mathf.Clamp(brown + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.05f, -1f, 1f);
                d[i] = Mathf.Sin(TwoPi * 30f * t) * 0.6f + Mathf.Sin(TwoPi * 30.25f * t) * 0.5f
                       + Mathf.Sin(TwoPi * 60f * t) * 0.3f + Mathf.Sin(TwoPi * 90.5f * t) * 0.15f
                       + brown * 0.5f;
            }
            LowPass(d, 300f, 2);
            d = MakeLoop(d, 0.6f);
            Normalize(d, 0.9f);
            return Clip("SkyBaseDrone", d);
        }

        /// <summary>City bed heard through the glass: low traffic rumble and soft wind on the facade.</summary>
        public static AudioClip CityAmbience()
        {
            var rng = new System.Random(10);
            float[] d = Buffer(10f);
            float brown = 0f;
            var wind = new BandPass(450f, 0.8f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown + n * 0.03f, -1f, 1f);
                float gust = 0.5f + 0.5f * Mathf.Sin(TwoPi * t / 7f) * Mathf.Sin(TwoPi * t / 3.1f);
                d[i] = brown * 0.9f + wind.Process(n) * 0.25f * gust;
            }
            LowPass(d, 380f, 1);
            d = MakeLoop(d, 1f);
            Normalize(d, 0.6f);
            return Clip("CityAmbience", d);
        }

        /// <summary>Energy beam: a falling electric sweep with crackle.</summary>
        public static AudioClip Zap(int seed = 20)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(0.8f);
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, k = t / 0.8f;
                float f = Mathf.Lerp(950f, 180f, Mathf.Sqrt(k));
                phase += f / Rate;
                float tone = Mathf.Sign(Mathf.Sin(TwoPi * phase)) * 0.6f + Mathf.Sin(TwoPi * phase * 1.5f) * 0.4f;
                float crackle = rng.NextDouble() < 0.02 ? (float)(rng.NextDouble() * 2.0 - 1.0) * 2f : 0f;
                d[i] = (tone + crackle) * Mathf.Min(1f, t / 0.01f) * Mathf.Pow(1f - k, 1.5f);
            }
            LowPass(d, 1800f, 2);
            Echo(d, 0.3f);
            Normalize(d, 0.8f);
            return Clip("Zap", d);
        }

        /// <summary>Two super-beings clashing: deep thud, shockwave crack and rumble.</summary>
        public static AudioClip Impact(int seed = 21)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(2.2f);
            float brown = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown + n * 0.1f, -1f, 1f);
                float thud = Mathf.Sin(TwoPi * (75f - 35f * Mathf.Min(t * 3f, 1f)) * t) * Mathf.Exp(-t * 5f);
                float crack = n * Mathf.Exp(-t * 35f);
                d[i] = thud * 1.2f + crack * 0.8f + brown * Mathf.Exp(-t * 2f) * 0.8f;
            }
            LowPass(d, 700f, 2);
            Echo(d, 0.4f);
            Normalize(d, 0.95f);
            return Clip("Impact", d);
        }

        /// <summary>Distant crowd cheering and clapping after a hero wins.</summary>
        public static AudioClip Cheer(int seed = 22)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float[] d = Buffer(4.5f);
            for (int v = 0; v < 12; v++)
            {
                float start = R(0f, 0.8f), dur = R(1.2f, 2.8f), f0 = R(190f, 460f);
                var f1 = new BandPass(R(450f, 650f), 5f);
                var f2 = new BandPass(R(1600f, 2000f), 7f);
                float phase = 0f;
                int i0 = (int)(start * Rate), i1 = Mathf.Min(d.Length, (int)((start + dur) * Rate));
                for (int i = i0; i < i1; i++)
                {
                    float t = (i - i0) / (float)Rate, k = t / dur;
                    phase += f0 * (1f + 0.15f * Mathf.Sin(Mathf.PI * k)) / Rate;
                    phase -= Mathf.Floor(phase);
                    float src = (2f * phase - 1f) + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.4f;
                    float env = Mathf.Min(1f, t / 0.15f) * Mathf.Min(1f, (dur - t) / 0.5f);
                    d[i] += (f1.Process(src) + 0.5f * f2.Process(src)) * env * 0.6f;
                }
            }
            // Applause: dense little noise bursts.
            for (int c = 0; c < 900; c++)
            {
                int start = (int)(R(0.3f, 4.2f) * Rate);
                float amp = R(0.2f, 0.6f);
                for (int i = 0; i < 90 && start + i < d.Length; i++)
                    d[start + i] += (float)(rng.NextDouble() * 2.0 - 1.0) * amp * Mathf.Exp(-i / 18f);
            }
            LowPass(d, 1600f, 2);
            Echo(d, 0.5f);
            Fade(d, 0.2f, 1.2f);
            Normalize(d, 0.75f);
            return Clip("Cheer", d);
        }

        /// <summary>A colossal creature's distant call: a slow, very low, gliding groan.</summary>
        public static AudioClip CreatureGroan(int seed = 23)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(8f);
            var formantA = new BandPass(170f, 3f);
            var formantB = new BandPass(420f, 4f);
            float phase = 0f, brown = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, k = t / 8f;
                float f0 = 38f + 18f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 1.4f)) - 8f * k;
                phase += f0 / Rate;
                float src = 0f;
                for (int h = 1; h <= 7; h++) src += Mathf.Sin(TwoPi * phase * h) / h;
                brown = Mathf.Clamp(brown + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.04f, -1f, 1f);
                float env = Mathf.Sin(Mathf.PI * k) * (0.75f + 0.25f * Mathf.Sin(TwoPi * 0.6f * t));
                d[i] = (formantA.Process(src) * 1.4f + formantB.Process(src) * 0.6f + brown * 0.4f) * env;
            }
            LowPass(d, 480f, 2);
            Echo(d, 0.6f);
            Normalize(d, 0.9f);
            return Clip("CreatureGroan", d);
        }

        /// <summary>
        /// The Hexfin Leviathan's roar (7.5 s): a short throaty intake, then a deep layered roar (sub body 40-70 Hz with a
        /// sub-octave, a gritty formant growl with vocal-fry roughness that opens up at its peak), handing over to a hollow,
        /// whale-like resonant call gliding down, all in a city-sized reverb with two facade slap-backs.
        /// </summary>
        public static AudioClip LeviathanRoar(int seed = 31) => LeviathanRoarClip(LeviathanRoarSamples(seed));

        /// <summary>Main thread: the roar clip from samples rendered (on a worker thread) by <see cref="LeviathanRoarSamples"/>.</summary>
        public static AudioClip LeviathanRoarClip(float[] samples) => Clip("LeviathanRoar", samples);

        /// <summary>Mono samples of <see cref="LeviathanRoar"/> at <see cref="Rate"/> Hz (also used to export a WAV).</summary>
        public static float[] LeviathanRoarSamples(int seed = 31)
        {
            var rng = new System.Random(seed);
            float Nz() => (float)(rng.NextDouble() * 2.0 - 1.0);
            const float length = 7.5f;
            float[] d = Buffer(length);

            // 1) Throaty intake: a rising breath through the throat with a slow flutter.
            var intake = new BandPass(260f, 2.5f);
            int intakeEnd = (int)(0.8f * Rate);
            for (int i = 0; i < intakeEnd; i++)
            {
                float t = i / (float)Rate, k = t / 0.8f;
                if ((i & 31) == 0) intake.Set(240f + 380f * k, 2.5f);
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * k), 1.5f) * 0.5f;
                d[i] += intake.Process(Nz()) * env * (0.7f + 0.3f * Mathf.Sin(TwoPi * 23f * t)) * 3f;
            }

            // 2) Roar body: sub + growl through moving formants, soft-saturated.
            const float roarStart = 0.72f, roarLen = 4.9f;
            var f1 = new BandPass(300f, 3.5f);
            var f2 = new BandPass(700f, 5f);
            var f3 = new BandPass(1350f, 7f);
            var grit = new BandPass(900f, 1.4f);
            float ph = 0f, roughPh = 0f;
            int r0 = (int)(roarStart * Rate), r1 = Mathf.Min(d.Length, (int)((roarStart + roarLen) * Rate));
            for (int i = r0; i < r1; i++)
            {
                float t = (i - r0) / (float)Rate, k = t / roarLen;
                float f0 = 46f + 22f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 1.6f)) * (1f - 0.3f * k) - 10f * k;
                ph += f0 / Rate;
                roughPh += (29f + 4f * Mathf.Sin(TwoPi * 0.7f * t)) / Rate;
                float rough = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(TwoPi * roughPh));
                float open = Mathf.Sin(Mathf.PI * Mathf.Clamp01(k * 1.3f));
                if ((i & 31) == 0) { f1.Set(250f + 130f * open, 3.5f); f2.Set(600f + 280f * open, 5f); f3.Set(1200f + 300f * open, 7f); }

                float src = 0f;
                for (int h = 1; h <= 28; h++) src += Mathf.Sin(TwoPi * ph * h) / h;
                src *= rough;
                float noise = grit.Process(Nz()) * (0.35f + 0.4f * open);
                float growl = f1.Process(src + noise) * 1.3f + f2.Process(src + noise) * 0.9f + f3.Process(src + noise) * 0.4f;
                growl = (float)System.Math.Tanh(growl * 2.2f) * 0.55f;
                float sub = Mathf.Sin(TwoPi * ph) * 0.8f + Mathf.Sin(Mathf.PI * ph) * 0.3f;

                float env = Mathf.SmoothStep(0f, 1f, k / 0.1f) * (1f - Mathf.SmoothStep(0f, 1f, (k - 0.72f) / 0.28f));
                env *= 0.85f + 0.15f * Mathf.Sin(TwoPi * 0.9f * t);
                d[i] += (sub * 0.6f + growl) * env;
            }

            // 3) Hollow, whale-like tail: a resonant tone gliding down with a slow vibrato.
            const float tailStart = 3.7f, tailLen = 3.6f;
            var res1 = new BandPass(240f, 10f);
            var res2 = new BandPass(650f, 14f);
            var breath = new BandPass(900f, 2f);
            float tph = 0f;
            int t0 = (int)(tailStart * Rate), t1 = Mathf.Min(d.Length, (int)((tailStart + tailLen) * Rate));
            for (int i = t0; i < t1; i++)
            {
                float t = (i - t0) / (float)Rate, k = t / tailLen;
                float f = Mathf.Lerp(250f, 150f, Mathf.SmoothStep(0f, 1f, k)) * (1f + 0.02f * Mathf.Sin(TwoPi * 4.5f * t));
                tph += f / Rate;
                if ((i & 31) == 0) { res1.Set(f, 10f); res2.Set(f * 2.7f, 14f); }
                float src = Mathf.Sin(TwoPi * tph) + 0.4f * Mathf.Sin(TwoPi * tph * 2f) + 0.15f * Mathf.Sin(TwoPi * tph * 3f);
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(k)) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(k)) * 0.2f; // an afterglow under the roar, not a second call
                d[i] += (res1.Process(src) * 2.2f + res2.Process(src) * 1.2f + breath.Process(Nz()) * 0.25f + src * 0.15f) * env;
            }

            LowPass(d, 5200f, 1);
            CityReverb(d, 0.38f);
            Fade(d, 0.02f, 0.6f);
            Normalize(d, 0.92f);
            return d;
        }

        /// <summary>A deep wing downstroke: a low air "whump" with a short sub thump.</summary>
        public static AudioClip WingWhoosh(int seed = 32) => WingWhooshClip(WingWhooshSamples(seed));

        /// <summary>Main thread: the downstroke clip from <see cref="WingWhooshSamples"/>.</summary>
        public static AudioClip WingWhooshClip(float[] samples) => Clip("WingWhoosh", samples);

        /// <summary>Mono samples of <see cref="WingWhoosh"/> (pure math: safe on a worker thread).</summary>
        public static float[] WingWhooshSamples(int seed = 32)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(2.2f);
            var body = new BandPass(120f, 1.2f);
            float brown = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, k = t / 2.2f;
                float swell = Mathf.Exp(-Mathf.Pow((k - 0.28f) / 0.14f, 2f));
                if ((i & 63) == 0) body.Set(90f + 190f * swell, 1.2f);
                brown = Mathf.Clamp(brown * 0.98f + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.2f, -1f, 1f);
                float thump = Mathf.Sin(TwoPi * 36f * t) * Mathf.Exp(-Mathf.Pow((t - 0.6f) / 0.18f, 2f)) * 0.5f;
                d[i] = body.Process(brown) * (0.2f + swell) * 2f + thump;
            }
            LowPass(d, 900f, 2);
            Fade(d, 0.05f, 0.8f);
            Normalize(d, 0.85f);
            return d;
        }

        /// <summary>A big outdoor space: four feedback combs + two allpasses, and two facade slap-backs.</summary>
        static void CityReverb(float[] d, float mix)
        {
            var dry = (float[])d.Clone();
            var wet = new float[d.Length];
            float[] combDelays = { 0.0713f, 0.0971f, 0.1307f, 0.1733f };
            foreach (float cd in combDelays)
            {
                int delay = (int)(cd * Rate);
                var buf = new float[d.Length];
                float lp = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float fb = i >= delay ? buf[i - delay] : 0f;
                    lp += 0.35f * (fb - lp); // damping: the tail darkens
                    buf[i] = dry[i] + lp * 0.62f;
                    wet[i] += buf[i] * 0.25f;
                }
            }
            foreach (float ad in new[] { 0.0123f, 0.0047f })
            {
                int delay = (int)(ad * Rate);
                var buf = new float[d.Length];
                for (int i = 0; i < d.Length; i++)
                {
                    float z = i >= delay ? buf[i - delay] : 0f;
                    buf[i] = wet[i] + z * 0.5f;
                    wet[i] = z - buf[i] * 0.5f;
                }
            }
            (float delay, float gain)[] slaps = { (0.38f, 0.26f), (0.83f, 0.14f) };
            var slapLp = new OnePole(1200f);
            for (int i = 0; i < d.Length; i++)
            {
                float s = 0f;
                foreach (var (sd, g) in slaps)
                {
                    int j = i - (int)(sd * Rate);
                    if (j >= 0) s += dry[j] * g;
                }
                d[i] = dry[i] + wet[i] * mix + slapLp.Process(s);
            }
        }

        /// <summary>Wind rushing past the facade as something flies up to the glass.</summary>
        public static AudioClip WindGust(int seed = 24)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(4f);
            var body = new BandPass(400f, 0.9f);
            var whistle = new BandPass(1100f, 14f);
            for (int i = 0; i < d.Length; i++)
            {
                float k = i / (float)d.Length;
                float swell = Mathf.Exp(-Mathf.Pow((k - 0.4f) / 0.22f, 2f));
                if ((i & 63) == 0) { body.Set(250f + 700f * swell, 0.9f); whistle.Set(900f + 500f * swell, 14f); }
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                d[i] = (body.Process(n) + whistle.Process(n) * 0.5f) * (0.15f + swell);
            }
            LowPass(d, 2500f, 1);
            Fade(d, 0.1f, 0.6f);
            Normalize(d, 0.85f);
            return Clip("WindGust", d);
        }

        /// <summary>Seamless rain on the glass: soft hiss plus little droplet ticks.</summary>
        public static AudioClip Rain(int seed = 25)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(7f);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.08f;
                d[i] = (n - lp) * 0.35f + lp * 0.5f;
            }
            for (int c = 0; c < 900; c++)
            {
                int start = rng.Next(d.Length - 200);
                // softer, lower drop ticks (owner: the old 1.8-4 kHz pings were ear-grating)
                float f = 1200f + (float)rng.NextDouble() * 1500f, amp = 0.1f + (float)rng.NextDouble() * 0.3f;
                for (int i = 0; i < 160; i++)
                    d[start + i] += Mathf.Sin(TwoPi * f * i / Rate) * amp * Mathf.Exp(-i / 25f);
            }
            LowPass(d, 2600f, 2);
            d = MakeLoop(d, 1f);
            Normalize(d, 0.6f);
            return Clip("Rain", d);
        }

        /// <summary>Distant thunder: a muffled crack and a long rolling rumble.</summary>
        public static AudioClip Thunder(int seed = 26)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(8f);
            float brown = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown + n * 0.06f, -1f, 1f);
                float crack = n * Mathf.Exp(-t * 18f);
                float roll = brown * (Mathf.Exp(-t * 0.45f) * (0.6f + 0.4f * Mathf.Sin(TwoPi * 0.7f * t) * Mathf.Sin(TwoPi * 0.23f * t)));
                d[i] = crack * 0.9f + roll * 1.5f;
            }
            LowPass(d, 380f, 3);
            Echo(d, 0.5f);
            Fade(d, 0.005f, 2f);
            Normalize(d, 0.95f);
            return Clip("Thunder", d);
        }

        /// <summary>
        /// A harbor fog horn far away (fog bank weather): a two-tone diaphone, a long reedy "beee" that drops to a
        /// lower "ohh", soft attack, heavy low-pass and the city echo so it sounds kilometers off.
        /// </summary>
        public static AudioClip FogHorn(int seed = 27)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(6.5f);
            const float high = 2.3f, drop = 0.25f, low = 1.7f;
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                if (t > high + drop + low) break;
                // Pitch: 104 Hz, gliding down to 78 Hz with a little waver.
                float k = Mathf.Clamp01((t - high) / drop);
                float f = Mathf.Lerp(104f, 78f, k * k * (3f - 2f * k)) * (1f + 0.004f * Mathf.Sin(TwoPi * 4.3f * t));
                phase += TwoPi * f / Rate;
                float s = 0f;
                for (int h = 1; h <= 7; h++) s += Mathf.Sin(phase * h) / (h * 0.9f + 0.1f); // reedy, saw-like
                float env = Mathf.Min(1f, t / 0.35f) * Mathf.Min(1f, (high + drop + low - t) / 0.9f) * (k > 0f ? 1f - 0.25f * k : 1f);
                float breath = 1f + 0.04f * (float)(rng.NextDouble() * 2.0 - 1.0);
                d[i] = s * env * breath;
            }
            LowPass(d, 520f, 3);
            Echo(d, 0.7f);
            Fade(d, 0.01f, 1.2f);
            Normalize(d, 0.8f);
            return Clip("FogHorn", d);
        }

        /// <summary>A short car horn from the street.</summary>
        public static AudioClip Horn(int seed = 11)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(0.9f);
            float f1 = 380f + (float)rng.NextDouble() * 120f, f2 = f1 * 1.26f;
            float len = 0.25f + (float)rng.NextDouble() * 0.4f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                if (t > len) break;
                float sq = Mathf.Sign(Mathf.Sin(TwoPi * f1 * t)) + Mathf.Sign(Mathf.Sin(TwoPi * f2 * t));
                d[i] = sq * Mathf.Min(1f, t / 0.01f) * Mathf.Min(1f, (len - t) / 0.03f);
            }
            LowPass(d, 900f, 2);
            Echo(d, 0.4f);
            Normalize(d, 0.6f);
            return Clip("Horn", d);
        }
    }
}
