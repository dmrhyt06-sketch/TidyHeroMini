using UnityEngine;

namespace TidyHero.Audio
{
    /// <summary>
    /// The sky base (sky_bastion, our flying battleship "88") sounds. All samples are pure math (safe on a worker thread);
    /// only the *Clip methods touch Unity.
    /// <list type="bullet">
    /// <item>Engine loop (12 s, exactly periodic: every frequency and modulation is a multiple of 1/12 Hz, every filter runs
    /// circularly and the one-shot layers are written round the loop, so the wrap point is just the next sample): two stern
    /// turbines as harmonic stacks on 36.75 / 37 Hz with a "hull" formant round 230 Hz, a band-noise turbine roar (170 / 420 Hz),
    /// the six lift fans' wash pulsing at their blade pass (9 blades x 0.5 rev/s = 4.5 Hz, the second set at 4.58 Hz drifting
    /// in and out of step), a sub rumble, the wing nacelles' jet whine (1150 / 1150.5 Hz with a slow waver, plus jet hiss),
    /// three metallic hull groans per loop (noise through narrow, slowly sagging resonators) and two faint radar pings.</item>
    /// <item>Horn: our own two-blast warship call - a dark F#2 + C#3 blast, then a longer A2 + E3 blast, each three detuned
    /// reeds per note through brassy formants, in the city reverb. Once per pass.</item>
    /// </list>
    /// </summary>
    public static partial class CityAudio
    {
        public const float SkyBaseLoopSeconds = 12f;

        /// <summary>Lift fan spin (WorldEventDirector turns the fan models with it): 0.5 rev/s.</summary>
        public const float SkyBaseFanDegPerSec = 180f;

        /// <summary>Blade-pass rate of the lift fans (9 blades x 0.5 rev/s = 54 / 12 Hz); the second set runs at 55/12 Hz.</summary>
        public const float SkyBaseBladeHz = 54f / 12f;

        public static AudioClip SkyBaseEngineClip(float[] samples) => Clip("SkyBaseEngine", samples);
        public static AudioClip SkyBaseHornClip(float[] samples) => Clip("SkyBaseHorn", samples);

        // ---------------- circular (loop-exact) filters ----------------

        /// <summary>Band-pass run over the buffer twice; the second pass is the steady-state (periodic) response.</summary>
        static float[] LoopBand(float[] src, float freq, float q)
        {
            var bp = new BandPass(freq, q);
            var o = new float[src.Length];
            for (int i = 0; i < src.Length; i++) bp.Process(src[i]);
            for (int i = 0; i < src.Length; i++) o[i] = bp.Process(src[i]);
            return o;
        }

        static void LoopLowPass(float[] d, float cutoff, int passes)
        {
            for (int p = 0; p < passes; p++)
            {
                var f = new OnePole(cutoff);
                for (int i = 0; i < d.Length; i++) f.Process(d[i]);
                for (int i = 0; i < d.Length; i++) d[i] = f.Process(d[i]);
            }
        }

        /// <summary>Leaky-integrated (brown) noise, circular.</summary>
        static float[] LoopBrown(float[] white, float leak)
        {
            var o = new float[white.Length];
            float y = 0f;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < white.Length; i++)
                {
                    y = y * leak + white[i] * (1f - leak) * 8f;
                    if (pass == 1) o[i] = y;
                }
            return o;
        }

        static float Pow4(float x) { x *= x; return x * x; }

        /// <summary>Scales a layer to RMS 1, so the mix weights below are plain RMS levels.</summary>
        static float[] UnitRms(float[] d)
        {
            double s = 0.0;
            foreach (float v in d) s += v * v;
            float g = (float)(1.0 / System.Math.Sqrt(s / d.Length + 1e-20));
            for (int i = 0; i < d.Length; i++) d[i] *= g;
            return d;
        }

        /// <summary>Mono samples of the sky base's engine loop at <see cref="Rate"/> Hz (pure math; also used to export a WAV).</summary>
        public static float[] SkyBaseEngineSamples(int seed = 81) => SkyBaseEngine(seed, 1);

        /// <summary><paramref name="periods"/> &gt; 1 renders several loops (seam test: they must equal the 1-loop render tiled).</summary>
        internal static float[] SkyBaseEngine(int seed, int periods)
        {
            var rng = new System.Random(seed);
            int n = Mathf.RoundToInt(SkyBaseLoopSeconds * Rate);
            const double TwoPiD = System.Math.PI * 2.0;
            double L = SkyBaseLoopSeconds;

            // Noise beds: white noise of one loop length, filtered circularly.
            var white = new float[n];
            var white2 = new float[n];
            var white3 = new float[n];
            for (int i = 0; i < n; i++) white[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            for (int i = 0; i < n; i++) white2[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            for (int i = 0; i < n; i++) white3[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            float[] roarLo = UnitRms(LoopBand(white, 170f, 0.8f));
            float[] roarMid = UnitRms(LoopBand(white, 420f, 1.0f));
            float[] washLo = UnitRms(LoopBand(white2, 260f, 1.3f));
            float[] washHi = UnitRms(LoopBand(white2, 640f, 1.1f));
            float[] jet = UnitRms(LoopBand(white3, 1700f, 0.9f));
            float[] hiss = UnitRms(LoopBand(white3, 3200f, 1.2f));
            float[] rumble = LoopBrown(white2, 0.996f);
            LoopLowPass(rumble, 70f, 2);
            UnitRms(rumble);

            // Turbine drone: two engines, harmonic stacks on 441/12 and 444/12 Hz (beat every 4 s), hull formant ~230 Hz.
            const int H = 18;
            double[] engF = { 441.0 / 12.0, 444.0 / 12.0 };
            float[] engAmp = { 1f, 0.7f };
            var hf = new double[2 * H];
            var ha = new float[2 * H];
            var hp = new double[2 * H];
            var wr = new double[2 * H];
            var wp = new double[2 * H];
            for (int s = 0; s < 2; s++)
                for (int h = 0; h < H; h++)
                {
                    int j = s * H + h;
                    double f = engF[s] * (h + 1);
                    float x = (float)((f - 230.0) / 120.0);
                    hf[j] = f;
                    ha[j] = engAmp[s] / Mathf.Pow(h + 1, 0.8f) * (1f + 1.6f * Mathf.Exp(-x * x));
                    hp[j] = rng.NextDouble() * TwoPiD;
                    wr[j] = (1 + rng.Next(3)) / L;
                    wp[j] = rng.NextDouble() * TwoPiD;
                }
            var drone = new float[n];
            var wob = new float[2 * H];
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)Rate;
                if (i % 56 == 0) // 264600 / 56 = 4725 steps: the wobble steps line up at the wrap
                    for (int j = 0; j < 2 * H; j++) wob[j] = ha[j] * (1f + 0.25f * (float)System.Math.Sin(TwoPiD * wr[j] * t + wp[j]));
                float v = 0f;
                for (int j = 0; j < 2 * H; j++) v += wob[j] * (float)System.Math.Sin(TwoPiD * hf[j] * t + hp[j]);
                drone[i] = v;
            }
            UnitRms(drone);

            // Jet whine of the two wing nacelles: 1150 / 1150.5 Hz, slow +-6 Hz waver (analytic phase, exact over the loop) and an octave.
            var whine = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)Rate;
                double p1 = 1150.0 * t + 6.0 / (TwoPiD * 0.25) * System.Math.Sin(TwoPiD * 0.25 * t);
                double p2 = 1150.5 * t + 4.0 / (TwoPiD / 6.0) * System.Math.Sin(TwoPiD * t / 6.0 + 1.3);
                whine[i] = (float)(System.Math.Sin(TwoPiD * p1) * 0.6 + System.Math.Sin(TwoPiD * p2) * 0.5 + System.Math.Sin(TwoPiD * 2.0 * p1) * 0.15)
                           * (0.65f + 0.35f * (float)System.Math.Sin(TwoPiD * t / 12.0 + 0.4));
            }
            UnitRms(whine);

            // One-shot layers, written round the loop.
            var groans = new float[n];
            SkyBaseGroan(groans, 2.1f, 1.00f, 1.7f, rng);
            SkyBaseGroan(groans, 6.6f, 0.86f, 2.1f, rng);
            SkyBaseGroan(groans, 10.2f, 1.14f, 1.4f, rng);
            var pings = new float[n];
            SkyBasePing(pings, 2.9f);
            SkyBasePing(pings, 8.9f);

            const double pA = 54.0 / 12.0, pB = 55.0 / 12.0;
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)Rate;
                float pulseA = Pow4(0.5f + 0.5f * (float)System.Math.Cos(TwoPiD * pA * t));
                float pulseB = Pow4(0.5f + 0.5f * (float)System.Math.Cos(TwoPiD * pB * t + 1.1));
                float wash = (washLo[i] + 0.6f * washHi[i]) * (0.4f + 0.75f * pulseA + 0.55f * pulseB);
                float surge = 1f + 0.12f * (float)System.Math.Sin(TwoPiD * t / 6.0) + 0.06f * (float)System.Math.Sin(TwoPiD * t / 4.0 + 0.9);
                float roar = (0.62f * roarLo[i] + 0.5f * roarMid[i]) * surge;
                float jets = (jet[i] + 0.3f * hiss[i]) * (0.8f + 0.2f * (float)System.Math.Sin(TwoPiD * t / 12.0 + 2.2));
                d[i] = drone[i] * 0.42f * surge + roar * 0.42f + wash * 0.36f + rumble[i] * 0.34f
                       + jets * 0.085f + whine[i] * 0.05f + groans[i] * 0.8f + pings[i] * 0.16f;
            }

            for (int i = 0; i < n; i++) d[i] = (float)System.Math.Tanh(d[i] * 0.9f);
            LoopLowPass(d, 5200f, 1);
            double mean = 0.0;
            for (int i = 0; i < n; i++) mean += d[i];
            float m = (float)(mean / n);
            for (int i = 0; i < n; i++) d[i] -= m;
            Normalize(d, 0.8f);
            if (periods <= 1) return d;
            var o = new float[n * periods];
            for (int i = 0; i < o.Length; i++) o[i] = d[i % n];
            return o;
        }

        /// <summary>A metallic hull groan written round the loop: rough noise through five narrow resonators whose pitch sags 7 %.</summary>
        static void SkyBaseGroan(float[] d, float start, float scale, float len, System.Random rng)
        {
            int n = d.Length, s0 = Mathf.RoundToInt(start * Rate), total = Mathf.RoundToInt((len + 1.6f) * Rate);
            (float f, float a)[] modes = { (147f, 1f), (311f, 0.85f), (523f, 0.6f), (788f, 0.42f), (1210f, 0.22f) };
            var y1 = new double[modes.Length];
            var y2 = new double[modes.Length];
            var src = new OnePole(900f);
            var ev = new float[total];
            double r = System.Math.Exp(-System.Math.PI * 7.0 / Rate); // ~7 Hz bandwidth: a ringing, metallic tone
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)Rate;
                float k = Mathf.Clamp01(t / len);
                float env = t < len ? Mathf.SmoothStep(0f, 1f, t / 0.3f) * (1f - 0.55f * k) : 0f;
                float rough = 1f + 0.6f * Mathf.Sin(TwoPi * 19f * t) + 0.3f * Mathf.Sin(TwoPi * 31f * t);
                float x = src.Process((float)(rng.NextDouble() * 2.0 - 1.0)) * env * rough;
                float glide = scale * (1f - 0.07f * k);
                float v = 0f;
                for (int m = 0; m < modes.Length; m++)
                {
                    double w = 2.0 * System.Math.PI * modes[m].f * glide / Rate;
                    double y = 2.0 * r * System.Math.Cos(w) * y1[m] - r * r * y2[m] + (1.0 - r) * x;
                    y2[m] = y1[m]; y1[m] = y;
                    v += (float)y * modes[m].a;
                }
                ev[i] = v;
            }
            float peak = 1e-6f;
            foreach (float v in ev) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int i = 0; i < total; i++) d[(s0 + i) % n] += ev[i] / peak;
        }

        /// <summary>A faint radar ping (1480 Hz + octave, fast decay) with two city echoes, written round the loop.</summary>
        static void SkyBasePing(float[] d, float start)
        {
            int n = d.Length, s0 = Mathf.RoundToInt(start * Rate), len = Mathf.RoundToInt(0.7f * Rate);
            (float delay, float gain)[] taps = { (0f, 1f), (0.42f, 0.35f), (0.84f, 0.12f) };
            foreach (var tap in taps)
            {
                int o = s0 + Mathf.RoundToInt(tap.delay * Rate);
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.Min(1f, t / 0.004f);
                    float v = Mathf.Sin(TwoPi * 1480f * t) * Mathf.Exp(-t / 0.16f) + 0.3f * Mathf.Sin(TwoPi * 2960f * t) * Mathf.Exp(-t / 0.07f);
                    d[(o + i) % n] += v * env * tap.gain;
                }
            }
        }

        /// <summary>Mono samples of the sky base's horn call (pure math): two blasts, F#2 + C#3 then A2 + E3.</summary>
        public static float[] SkyBaseHornSamples(int seed = 82)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(7f);
            (float start, float len, float f1, float f2, float scoop)[] notes =
            {
                (0.05f, 1.25f, 92.50f, 138.59f, -0.035f),
                (1.6f, 2.7f, 110.0f, 164.81f, -0.045f),
            };
            float[] detune = { 1f, 1.004f, 0.9965f };
            var ph = new double[2, 6];
            var formA = new BandPass(380f, 1.8f);
            var formB = new BandPass(920f, 2.4f);
            var formC = new BandPass(2200f, 3f);
            var air = new OnePole(1800f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float x = 0f;
                for (int nIdx = 0; nIdx < notes.Length; nIdx++)
                {
                    var note = notes[nIdx];
                    float local = t - note.start;
                    if (local < 0f || local > note.len) continue;
                    float env = Mathf.SmoothStep(0f, 1f, local / 0.12f) * Mathf.SmoothStep(0f, 1f, (note.len - local) / 0.35f);
                    float bend = (1f + note.scoop * Mathf.Exp(-local / 0.18f)) * (1f + 0.0025f * Mathf.Sin(TwoPi * 4.6f * t));
                    float src = 0f;
                    for (int p = 0; p < 2; p++)
                    {
                        float f = (p == 0 ? note.f1 : note.f2) * bend;
                        int maxH = Mathf.Min(24, (int)(Rate * 0.45f / f));
                        for (int v = 0; v < 3; v++)
                        {
                            int k = p * 3 + v;
                            ph[nIdx, k] += f * detune[v] / Rate;
                            if (ph[nIdx, k] > 1.0) ph[nIdx, k] -= 1.0;
                            double a = ph[nIdx, k] * System.Math.PI * 2.0;
                            float saw = 0f;
                            for (int h = 1; h <= maxH; h++) saw += (float)System.Math.Sin(a * h) / h;
                            src += saw * (p == 0 ? 1f : 0.75f);
                        }
                    }
                    // a breath of air at each onset
                    float breath = air.Process((float)(rng.NextDouble() * 2.0 - 1.0)) * Mathf.Exp(-local / 0.12f) * 1.5f;
                    x += (src + breath) * env;
                }
                float y = formA.Process(x) * 1.5f + formB.Process(x) * 0.9f + formC.Process(x) * 0.35f + x * 0.18f;
                d[i] = (float)System.Math.Tanh(y * 0.45f);
            }
            LowPass(d, 2600f, 2);
            CityReverb(d, 0.5f);
            Fade(d, 0.01f, 1.0f);
            Normalize(d, 0.8f);
            return d;
        }
    }
}
