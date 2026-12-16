using UnityEngine;

namespace TidyHero.Audio
{
    /// <summary>
    /// Voices of the two newer sky creatures (the Hexfin Leviathan's roar and wing whoosh are in CityAudio.cs).
    /// All samples are pure math (safe on a worker thread); only the *Clip methods touch Unity.
    /// <list type="bullet">
    /// <item>Sickleclaw (the red mecha serpent): a robotic roar that is still an animal - an animal voice through ring modulation,
    /// bit-crush and a metal comb, a synthetic growl under it, servo whirs, clanks, hydraulic hiss.</item>
    /// <item>Glimmerwhip Eel: a high animal screech with a throat (breath intake, a rough, jittery voice through moving
    /// formants, subharmonics, a growly undertone, a falling raspy tail) and an airy skin swish.</item>
    /// </list>
    /// Built like voices, never pure tone sweeps: a glottal pulse train (harmonics, per-period amplitude shimmer, pitch
    /// jitter) plus pulsed breath noise, through band-pass formants, softly saturated.
    /// </summary>
    public static partial class CityAudio
    {
        /// <summary>One voiced layer: pulse train (harmonics to <paramref name="maxHz"/>, tilt h^-<paramref name="tilt"/>) with
        /// jitter / shimmer, an optional subharmonic (period doubling), pulsed breath noise, three formants, tanh drive.
        /// <paramref name="f0"/>, <paramref name="formant"/> and <paramref name="env"/> are functions of k = 0..1.</summary>
        static void Voice(float[] d, float start, float len, System.Random rng, System.Func<float, float> f0, System.Func<float, float> env,
                          System.Func<float, Vector3> formant, Vector3 formantQ, Vector3 formantGain, float maxHz, float tilt,
                          float jitter, float shimmer, float sub, float breath, float drive, float gain)
        {
            float Nz() => (float)(rng.NextDouble() * 2.0 - 1.0);
            int i0 = (int)(start * Rate), i1 = Mathf.Min(d.Length, (int)((start + len) * Rate));
            var fa = new BandPass(500f, formantQ.x);
            var fb = new BandPass(1500f, formantQ.y);
            var fc = new BandPass(2500f, formantQ.z);
            float ph = 0f, jit = 0f, jitTarget = 0f, periodAmp = 1f, lastFloor = 0f;
            for (int i = i0; i < i1; i++)
            {
                float k = (i - i0) / (float)(i1 - i0);
                if ((i & 255) == 0) jitTarget = Mathf.Clamp(jitTarget + Nz() * jitter, -2.5f * jitter, 2.5f * jitter);
                jit += (jitTarget - jit) * 0.004f;
                float f = Mathf.Max(20f, f0(k) * (1f + jit));
                ph += f / Rate;
                if (Mathf.Floor(ph) > lastFloor) { lastFloor = Mathf.Floor(ph); periodAmp = 1f - shimmer * (float)rng.NextDouble(); }
                if ((i & 31) == 0)
                {
                    Vector3 fm = formant(k);
                    fa.Set(fm.x, formantQ.x); fb.Set(fm.y, formantQ.y); fc.Set(fm.z, formantQ.z);
                }
                int hMax = Mathf.Clamp((int)(maxHz / f), 1, 60);
                float src = 0f;
                for (int h = 1; h <= hMax; h++) src += Mathf.Sin(TwoPi * ph * h) * Mathf.Pow(h, -tilt);
                src *= periodAmp;
                if (sub > 0f) src += sub * Mathf.Sin(Mathf.PI * ph) * periodAmp;          // f0/2: the rough, doubled period
                float open = 0.5f + 0.5f * Mathf.Cos(TwoPi * ph);                         // breath comes in with each pulse
                src += breath * Nz() * (0.35f + 0.65f * open);
                float y = fa.Process(src) * formantGain.x + fb.Process(src) * formantGain.y + fc.Process(src) * formantGain.z;
                d[i] += (float)System.Math.Tanh(y * drive) * gain * env(k);
            }
        }

        /// <summary>Breath noise through a band moving from <paramref name="f0"/> to <paramref name="f1"/> Hz.</summary>
        static void BreathBand(float[] d, float start, float len, System.Random rng, float f0, float f1, float q, float gain,
                               float flutterHz, System.Func<float, float> env)
        {
            var bp = new BandPass(f0, q);
            int i0 = (int)(start * Rate), i1 = Mathf.Min(d.Length, (int)((start + len) * Rate));
            for (int i = i0; i < i1; i++)
            {
                float k = (i - i0) / (float)(i1 - i0), t = (i - i0) / (float)Rate;
                if ((i & 31) == 0) bp.Set(Mathf.Lerp(f0, f1, k), q);
                float fl = flutterHz > 0f ? 0.65f + 0.35f * Mathf.Sin(TwoPi * flutterHz * t) : 1f;
                d[i] += bp.Process((float)(rng.NextDouble() * 2.0 - 1.0)) * gain * fl * env(k);
            }
        }

        /// <summary>A long, dark tail on top of <see cref="CityReverb"/> (three slow feedback combs).</summary>
        static void LongTail(float[] d, float mix)
        {
            var dry = (float[])d.Clone();
            foreach (float cd in new[] { 0.293f, 0.371f, 0.457f })
            {
                int delay = (int)(cd * Rate);
                var buf = new float[d.Length];
                float lp = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float fb = i >= delay ? buf[i - delay] : 0f;
                    lp += 0.25f * (fb - lp);
                    buf[i] = dry[i] + lp * 0.72f;
                    d[i] += (buf[i] - dry[i]) * mix / 3f;
                }
            }
        }

        static float Bump(float k, float a, float b, float c) =>
            Mathf.SmoothStep(0f, 1f, (k - a) / Mathf.Max(1e-4f, b - a)) * (1f - Mathf.SmoothStep(0f, 1f, (k - c) / Mathf.Max(1e-4f, 1f - c)));

        // ---------------- Sickleclaw (the red mecha serpent) ----------------

        /// <summary>A struck / strained metal body: inharmonic modes decaying at their own rates.</summary>
        static void Clank(float[] d, float at, float gain, System.Random rng)
        {
            float[] modes = { 380f, 1040f, 1910f, 2790f, 3620f };
            float[] decay = { 0.32f, 0.18f, 0.11f, 0.07f, 0.05f };
            int s0 = (int)(at * Rate);
            for (int m = 0; m < modes.Length; m++)
            {
                float f = modes[m] * (0.97f + 0.06f * (float)rng.NextDouble());
                float amp = gain * (0.5f + 0.5f * (float)rng.NextDouble()) / (1f + m * 0.4f);
                for (int j = 0; j < (int)(decay[m] * 5f * Rate) && s0 + j < d.Length; j++)
                {
                    float t = j / (float)Rate;
                    d[s0 + j] += Mathf.Sin(TwoPi * f * t) * Mathf.Exp(-t / decay[m]) * amp;
                }
            }
        }

        /// <summary>
        /// A servo motor whirring from <paramref name="f0"/> to <paramref name="f1"/> Hz: a buzzy odd-harmonic motor tone with
        /// gear-tooth ripple and brush noise, through a band around its second harmonic (never a clean sine sweep).
        /// </summary>
        static void Servo(float[] d, float start, float len, float f0, float f1, float gain, System.Random rng)
        {
            int i0 = (int)(start * Rate), i1 = Mathf.Min(d.Length, (int)((start + len) * Rate));
            var bp = new BandPass(f0 * 2f, 2.2f);
            float ph = 0f;
            for (int i = i0; i < i1; i++)
            {
                float k = (i - i0) / (float)(i1 - i0), t = (i - i0) / (float)Rate;
                float f = Mathf.Lerp(f0, f1, Mathf.SmoothStep(0f, 1f, k)) * (1f + 0.012f * Mathf.Sin(TwoPi * 7f * t));
                ph += f / Rate;
                if ((i & 31) == 0) bp.Set(f * 2f, 2.2f);
                float x = 0f;
                for (int h = 1; h <= 9; h += 2) x += Mathf.Sin(TwoPi * ph * h) / h;
                x *= 0.72f + 0.28f * Mathf.Sin(TwoPi * ph / 6f);                       // gear teeth
                x += 0.35f * (float)(rng.NextDouble() * 2.0 - 1.0);                      // brushes
                float env = Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(Mathf.PI * k)));
                d[i] += (x * 0.35f + bp.Process(x) * 0.9f) * env * gain;
            }
        }

        /// <summary>
        /// Makes a voice robotic but keeps the animal in it: ring modulation by a slow-gliding carrier (metallic sidebands),
        /// a bit-crushed / sample-held copy (digital grit), and a short feedback comb (the hollow ring of a metal throat).
        /// </summary>
        static void Robotize(float[] v, float carrier0, float carrier1, float ring, float crush, float comb, float combMs)
        {
            int n = v.Length, hold = 4, bits = 6;
            float q = (1 << bits) * 0.5f, held = 0f, ph = 0f;
            int delay = Mathf.Max(1, (int)(combMs * 0.001f * Rate));
            var buf = new float[n];
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                ph += Mathf.Lerp(carrier0, carrier1, k) / Rate;
                float x = v[i];
                float rm = x * Mathf.Sin(TwoPi * ph);
                if (i % hold == 0) held = Mathf.Round(Mathf.Clamp(x, -1f, 1f) * q) / q;
                float y = x * (1f - ring * 0.5f) + rm * ring + held * crush;
                float fb = i >= delay ? buf[i - delay] : 0f;
                buf[i] = y + fb * 0.72f;
                v[i] = y * (1f - comb) + buf[i] * comb * 0.45f;
            }
        }

        public static AudioClip SickleRoarClip(float[] samples) => Clip("SickleclawRoar", samples);

        /// <summary>
        /// 8.5 s: a robot that is still an animal. Servo whir + hydraulic intake, then a big animal roar (a 62 -> 96 -> 50 Hz
        /// voice with a doubled period, breath and formants that open 380 / 1050 / 2300 Hz -> 560 / 1400 / 2700 Hz and close
        /// again) run through <see cref="Robotize"/> (ring-mod carrier 70 -> 38 Hz, 6-bit sample-held grit, a 4.6 ms metal
        /// comb), a low synthetic growl (a distorted 41-47 Hz saw) under it, a second raspy machine voice an octave up,
        /// two servo whirs as the arms spread and fold, a clank as they lock, a hiss of released pressure, city reverb and a
        /// long dark tail.
        /// </summary>
        public static float[] SickleRoarSamples(int seed = 131)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(8.5f);

            // Intake: pressure drawn in, a servo winding up (the arms spread).
            BreathBand(d, 0f, 0.7f, rng, 900f, 2600f, 1.4f, 1.1f, 23f, k => Mathf.Sin(Mathf.PI * k) * Mathf.SmoothStep(0f, 1f, k * 3f));
            Servo(d, 0.1f, 0.9f, 240f, 520f, 0.5f, rng);

            // The animal voice, rendered alone, then made robotic.
            float[] v = Buffer(8.5f);
            Voice(v, 0.65f, 5.6f, rng,
                k => k < 0.22f ? Mathf.Lerp(62f, 96f, Mathf.SmoothStep(0f, 1f, k / 0.22f)) : Mathf.Lerp(96f, 50f, Mathf.SmoothStep(0f, 1f, (k - 0.22f) / 0.78f)),
                k => Bump(k, 0f, 0.07f, 0.74f),
                k => { float o = Mathf.Sin(Mathf.PI * Mathf.Clamp01(k * 1.25f)); return new Vector3(380f + 180f * o, 1050f + 350f * o, 2300f + 400f * o); },
                new Vector3(4f, 5f, 7f), new Vector3(1.3f, 1.0f, 0.55f), 4200f, 0.75f, 0.035f, 0.35f, 0.55f, 0.45f, 3.0f, 0.75f);
            Voice(v, 0.9f, 4.8f, rng,
                k => Mathf.Lerp(150f, 110f, k) + 9f * Mathf.Sin(TwoPi * 2.1f * k),
                k => Bump(k, 0f, 0.12f, 0.68f) * 0.65f,
                k => new Vector3(700f, 1700f, 3000f),
                new Vector3(5f, 6f, 8f), new Vector3(0.9f, 0.8f, 0.5f), 5000f, 0.6f, 0.04f, 0.3f, 0.3f, 0.5f, 2.6f, 0.4f);
            Robotize(v, 70f, 38f, 0.55f, 0.32f, 0.5f, 4.6f);
            for (int i = 0; i < d.Length; i++) d[i] += v[i];

            // Low synthetic growl: a distorted saw under the voice, low-passed.
            var low = new BandPass(110f, 0.7f);
            float sp = 0f;
            for (int i = (int)(0.7f * Rate); i < (int)(6.4f * Rate) && i < d.Length; i++)
            {
                float t = i / (float)Rate, k = (t - 0.7f) / 5.7f;
                sp += (41f + 6f * Mathf.Sin(Mathf.PI * k)) / Rate;
                float saw = 2f * (sp - Mathf.Floor(sp)) - 1f;
                d[i] += (float)System.Math.Tanh(low.Process(saw) * 3f) * 0.32f * Bump(k, 0f, 0.1f, 0.75f);
            }

            // Arms fold back as it ends: servo down, a clank as they lock, released pressure.
            Servo(d, 5.4f, 1.0f, 520f, 210f, 0.42f, rng);
            Clank(d, 6.35f, 0.3f, rng);
            BreathBand(d, 6.4f, 1.0f, rng, 3400f, 2000f, 1.6f, 0.8f, 0f, k => Mathf.Exp(-k * 2.5f) * Mathf.SmoothStep(0f, 1f, k * 10f));

            LowPass(d, 8500f, 1);
            Normalize(d, 0.8f);
            CityReverb(d, 0.45f);
            LongTail(d, 0.35f);
            Fade(d, 0.01f, 1.4f);
            Normalize(d, 0.93f);
            return d;
        }

        // (Sickleclaw has no movement sound: the owner removed the servo / arm-flex one; only its roar stays.)

        // ---------------- Glimmerwhip Eel ----------------

        public static AudioClip GlimmerShriekClip(float[] samples) => Clip("GlimmerwhipShriek", samples);

        /// <summary>
        /// 5 s: a gasping intake, then a high animal screech (380 → 700 → 330 Hz, irregular pitch jitter, per-period shimmer,
        /// a subharmonic, pulsed breath through formants ~1 / 2.4 / 3.6 kHz that open and close, saturated), a growly
        /// undertone (~95 Hz voice through 180 / 300 Hz) under it, and a falling raspy exhale. No pure tones, no chimes.
        /// </summary>
        public static float[] GlimmerShriekSamples(int seed = 93)
        {
            var rng = new System.Random(seed);
            float[] d = Buffer(5f);

            BreathBand(d, 0f, 0.42f, rng, 1100f, 2400f, 3f, 1.3f, 31f, k => Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * k)), 1.5f));
            Voice(d, 0.35f, 3.6f, rng,
                k => k < 0.12f ? Mathf.Lerp(380f, 640f, Mathf.SmoothStep(0f, 1f, k / 0.12f))
                   : k < 0.6f ? Mathf.Lerp(640f, 700f, (k - 0.12f) / 0.48f)
                   : Mathf.Lerp(700f, 330f, Mathf.SmoothStep(0f, 1f, (k - 0.6f) / 0.4f)),
                k => Bump(k, 0f, 0.06f, 0.78f),
                k => { float o = Mathf.Sin(Mathf.PI * Mathf.Clamp01(k * 1.2f)); return new Vector3(900f + 350f * o, 2100f + 600f * o, 3600f); },
                new Vector3(6f, 8f, 9f), new Vector3(1.0f, 0.8f, 0.45f), 5500f, 0.8f, 0.05f, 0.4f, 0.3f, 0.7f, 2.4f, 0.55f);
            Voice(d, 0.5f, 3.1f, rng,
                k => 95f + 10f * Mathf.Sin(TwoPi * 1.3f * k),
                k => Bump(k, 0f, 0.15f, 0.7f),
                k => new Vector3(180f, 300f, 420f),
                new Vector3(2f, 2f, 3f), new Vector3(0.9f, 0.8f, 0.3f), 1200f, 0.9f, 0.04f, 0.5f, 0.4f, 0.4f, 2.6f, 0.38f);
            BreathBand(d, 3.2f, 1.5f, rng, 1800f, 900f, 2.5f, 1.1f, 17f, k => Mathf.Exp(-k * 3f) * Mathf.SmoothStep(0f, 1f, k * 8f));

            LowPass(d, 8500f, 1);
            Normalize(d, 0.85f);
            CityReverb(d, 0.3f);
            Fade(d, 0.01f, 0.6f);
            Normalize(d, 0.88f);
            return d;
        }

        public static AudioClip SilkSwishClip(float[] samples) => Clip("SilkSwish", samples);

        /// <summary>1.5 s: a soft double rush of air past skin and frills (broad noise band sweeping 700 → 2200 → 1100 Hz, the
        /// second one fluttering like a flag) over a faint low whoosh.</summary>
        public static float[] SilkSwishSamples(int seed = 82)
        {
            var rng = new System.Random(seed);
            float Nz() => (float)(rng.NextDouble() * 2.0 - 1.0);
            const float length = 1.5f;
            float[] d = Buffer(length);
            var band = new BandPass(700f, 1.2f);
            var low = new BandPass(220f, 1.0f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float g1 = Mathf.Exp(-Mathf.Pow((t - 0.45f) / 0.17f, 2f));
                float g2 = 0.6f * Mathf.Exp(-Mathf.Pow((t - 0.88f) / 0.15f, 2f)) * (0.6f + 0.4f * Mathf.Sin(TwoPi * 18f * t));
                float sweep = t < 0.6f ? Mathf.Lerp(700f, 2200f, Mathf.SmoothStep(0f, 1f, t / 0.6f)) : Mathf.Lerp(2200f, 1100f, Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.6f));
                if ((i & 31) == 0) band.Set(sweep, 1.2f);
                float n = Nz();
                d[i] = band.Process(n) * (g1 + g2) * 1.6f + low.Process(n) * (g1 + g2 * 0.5f) * 0.7f;
            }
            LowPass(d, 6000f, 1);
            Fade(d, 0.02f, 0.3f);
            Normalize(d, 0.7f);
            return d;
        }
    }
}
