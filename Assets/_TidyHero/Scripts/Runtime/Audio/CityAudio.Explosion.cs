using UnityEngine;

namespace TidyHero.Audio
{
    /// <summary>
    /// The building explosion's sounds, all pure math (<c>*Samples</c> run on a worker thread, WorldEventDirector.Explosion.cs):
    /// a layered cartoon-cinematic boom, the roll that follows it, the roof fire's crackle loop and the hiss of Tide's water.
    /// The boom used to be one 48 Hz sine under a 520 Hz low-pass (95 % of its energy under 100 Hz): nothing a laptop speaker
    /// can play. The body now sits at 120-900 Hz; the sub layer is a bonus for headphones.
    /// </summary>
    public static partial class CityAudio
    {
        static float Tanh(float x) => (float)System.Math.Tanh(x);

        static void HighPass(float[] d, float cutoff)
        {
            var lp = new OnePole(cutoff);
            for (int i = 0; i < d.Length; i++) d[i] -= lp.Process(d[i]);
        }

        /// <summary>A short burst of band-passed noise added at <paramref name="at"/> seconds.</summary>
        static void Grain(float[] d, System.Random rng, float at, float freq, float q, float decay, float amp)
        {
            var bp = new BandPass(freq, q);
            int s = (int)(at * Rate), n = (int)(5f / decay * Rate);
            for (int i = 0; i < n && s + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t * 600f) * Mathf.Exp(-t * decay);
                d[s + i] += bp.Process((float)(rng.NextDouble() * 2.0 - 1.0)) * env * amp;
            }
        }

        /// <summary>
        /// The boom (8 s): crack + second crack, a saturated mid-band body sweeping 900 → 150 Hz, a pitch-drop punch, a sub
        /// layer, crumbling debris, glass raining down, facade slap-backs and a dark tail in the city reverb.
        /// </summary>
        public static float[] ExplosionSamples(int seed = 1)
        {
            var rng = new System.Random(seed);
            float Nz() => (float)(rng.NextDouble() * 2.0 - 1.0);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float[] d = Buffer(8f);

            // Crack, body, punch, sub.
            var crackA = new BandPass(1500f, 0.8f);
            var crackB = new BandPass(3200f, 0.9f);
            var body = new BandPass(700f, 0.8f);
            var low = new BandPass(170f, 0.9f);
            var air = new BandPass(420f, 0.7f);
            float punchPhase = 0f, subPhase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Nz();
                float crackEnv = Mathf.Exp(-t * 26f) + (t > 0.045f ? 0.75f * Mathf.Exp(-(t - 0.045f) * 20f) : 0f);
                float crack = (crackA.Process(n) * 1.5f + crackB.Process(n)) * crackEnv;

                if ((i & 31) == 0) { body.Set(220f + 640f * Mathf.Exp(-t * 2.6f), 0.8f); air.Set(260f + 500f * Mathf.Exp(-t * 1.2f), 0.7f); }
                float bodyEnv = Mathf.Min(1f, t * 250f) * (Mathf.Exp(-t * 2.6f) + 0.4f * Mathf.Exp(-t * 0.75f));
                float mid = Tanh((body.Process(n) * 3.2f + low.Process(n) * 2.6f) * bodyEnv * 2.4f);

                float pf = 62f + 210f * Mathf.Exp(-t * 9f);
                punchPhase += pf / Rate;
                float punch = Tanh(Mathf.Sin(TwoPi * punchPhase) * 2.6f * Mathf.Min(1f, t * 400f) * Mathf.Exp(-t * 4.2f));

                subPhase += (54f - 20f * Mathf.Min(1f, t * 0.8f)) / Rate;
                float sub = Mathf.Sin(TwoPi * subPhase) * Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 1.9f);

                // the fireball's rush of air swelling behind the hit
                float rushEnv = Mathf.Min(1f, t * 2.2f) * Mathf.Exp(-t * 0.8f);
                float rush = air.Process(Nz()) * rushEnv * 1.2f;

                d[i] = crack * 0.95f + mid + punch * 0.65f + sub * 0.4f + rush * 1.2f;
            }

            // Debris: masonry crumbling, dense at first, a few late falls.
            for (int g = 0; g < 230; g++)
            {
                float at = 0.28f + 5.2f * Mathf.Pow((float)rng.NextDouble(), 1.9f);
                float size = (float)rng.NextDouble();                    // 0 pebble .. 1 slab
                float amp = (0.18f + 0.62f * size * size) * Mathf.Exp(-(at - 0.28f) * 0.42f);
                Grain(d, rng, at, Mathf.Lerp(1500f, 190f, size) * R(0.85f, 1.2f), 1.6f, Mathf.Lerp(75f, 15f, size), amp * 4.2f);
            }
            foreach (float at in new[] { 1.15f, 1.9f, 3.1f }) // three bigger collapses
            {
                Grain(d, rng, at, R(150f, 210f), 1f, 6.5f, 3.2f * Mathf.Exp(-at * 0.2f));
                Grain(d, rng, at + 0.03f, R(420f, 600f), 1f, 9f, 2.4f * Mathf.Exp(-at * 0.2f));
            }

            // Glass rain: thin inharmonic pings, far and light.
            for (int g = 0; g < 130; g++)
            {
                float at = 0.45f + 3.6f * Mathf.Pow((float)rng.NextDouble(), 1.4f);
                float f = R(2100f, 5200f), dec = R(26f, 70f), amp = R(0.08f, 0.24f) * Mathf.Exp(-(at - 0.45f) * 0.45f);
                int s = (int)(at * Rate), n = (int)(4.5f / dec * Rate);
                for (int i = 0; i < n && s + i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    d[s + i] += (Mathf.Sin(TwoPi * f * t) + 0.5f * Mathf.Sin(TwoPi * f * 1.47f * t)) * Mathf.Exp(-t * dec) * amp;
                }
            }

            // Facade slap-backs: the hit again off the towers around us, darker each time.
            var dry = (float[])d.Clone();
            (float delay, float gain, float cut)[] slaps = { (0.31f, 0.4f, 1900f), (0.64f, 0.27f, 1300f), (1.12f, 0.18f, 900f) };
            foreach (var (delay, gain, cut) in slaps)
            {
                var lp = new OnePole(cut);
                int off = (int)(delay * Rate);
                for (int i = off; i < d.Length; i++) d[i] += lp.Process(dry[i - off]) * gain;
            }
            CityReverb(d, 0.4f);

            // Behind the glass: no fizz; under 60 Hz is headroom no speaker here gives back.
            HighPass(d, 34f);
            LowPass(d, 3000f, 2);
            Squash(d, 1.7f);
            Fade(d, 0.001f, 2.4f);
            Normalize(d, 0.97f);
            return d;
        }

        /// <summary>Soft saturation against the clip's own peak: raises the body, keeps the crack in front.</summary>
        static void Squash(float[] d, float drive)
        {
            Normalize(d, 1f);
            for (int i = 0; i < d.Length; i++) d[i] = Tanh(d[i] * drive);
        }

        /// <summary>
        /// The long roll after the boom (9 s): a rumble that swells in slow waves between the towers, with a 150-480 Hz
        /// "stone" band so it is heard (it used to stop at 140 Hz), two late thuds (floors giving way) and a falling sub.
        /// </summary>
        public static float[] DistantRumbleSamples(int seed = 41)
        {
            var rng = new System.Random(seed);
            float Nz() => (float)(rng.NextDouble() * 2.0 - 1.0);
            float[] d = Buffer(9f);
            var stone = new BandPass(260f, 0.8f);
            var grit = new BandPass(430f, 1.1f);
            float brown = 0f, subPhase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                brown = Mathf.Clamp(brown + Nz() * 0.05f, -1f, 1f) * 0.998f;
                float env = Mathf.Min(1f, t * 2.5f) * Mathf.Exp(-t * 0.36f);
                float wave = 0.62f + 0.38f * Mathf.Sin(TwoPi * 0.55f * t + 0.8f) * Mathf.Sin(TwoPi * 0.23f * t + 2f);
                float flutter = 0.7f + 0.3f * Mathf.Sin(TwoPi * 6.3f * t + 2f * Mathf.Sin(TwoPi * 0.9f * t));
                if ((i & 63) == 0) stone.Set(320f - 110f * Mathf.Min(1f, t / 6f), 0.8f);
                subPhase += (46f - 12f * Mathf.Min(1f, t / 6f)) / Rate;
                d[i] = (brown * 0.42f + (stone.Process(Nz()) * 1.8f + grit.Process(Nz()) * 0.5f) * flutter) * env * wave
                       + Mathf.Sin(TwoPi * subPhase) * Mathf.Exp(-t * 0.5f) * 0.12f;
            }
            float thud1 = 2.6f + (float)rng.NextDouble() * 0.8f, thud2 = 4.9f + (float)rng.NextDouble() * 1.1f;
            Grain(d, rng, thud1, 150f, 0.9f, 4.5f, 1.6f);
            Grain(d, rng, thud2, 130f, 0.9f, 4f, 1.1f);
            HighPass(d, 34f);
            LowPass(d, 900f, 2);
            Echo(d, 0.45f);
            Fade(d, 0.05f, 2.5f);
            Normalize(d, 0.9f);
            return d;
        }

        /// <summary>Roof fire, far off (6 s loop): a soft fluttering roar with loose bursts of crackle.</summary>
        public static float[] FireCrackleSamples(int seed = 51)
        {
            var rng = new System.Random(seed);
            float Nz() => (float)(rng.NextDouble() * 2.0 - 1.0);
            float[] d = Buffer(6.8f);
            var roar = new BandPass(240f, 0.7f);
            var lick = new BandPass(620f, 0.9f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float gust = 0.7f + 0.3f * Mathf.Sin(TwoPi * 0.42f * t) * Mathf.Sin(TwoPi * 1.13f * t + 1f);
                float flap = 0.75f + 0.25f * Mathf.Sin(TwoPi * 7.1f * t + 3f * Mathf.Sin(TwoPi * 0.7f * t));
                d[i] = roar.Process(Nz()) * gust + lick.Process(Nz()) * 0.32f * gust * flap;
            }
            for (int c = 0; c < 34; c++) // crackles come in little clusters
            {
                float at = (float)rng.NextDouble() * 6.4f;
                int n = 1 + rng.Next(4);
                for (int k = 0; k < n; k++, at += 0.02f + (float)rng.NextDouble() * 0.07f)
                    Grain(d, rng, at, 900f + (float)rng.NextDouble() * 1900f, 1.4f, 130f + (float)rng.NextDouble() * 160f, 0.5f + (float)rng.NextDouble() * 1.1f);
            }
            LowPass(d, 3800f, 1);
            d = MakeLoop(d, 0.8f);
            Normalize(d, 0.8f);
            return d;
        }

        /// <summary>Tide's water on the fire (6 s): a steam hiss that swells, boils and dies down.</summary>
        public static float[] DouseHissSamples(int seed = 61)
        {
            var rng = new System.Random(seed);
            float Nz() => (float)(rng.NextDouble() * 2.0 - 1.0);
            float[] d = Buffer(6f);
            var hiss = new BandPass(2600f, 0.7f);
            var wash = new BandPass(700f, 0.8f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.SmoothStep(0f, 1f, t / 0.25f) * (0.35f + 0.65f * Mathf.Exp(-t * 0.8f));
                float boil = 0.8f + 0.2f * Mathf.Sin(TwoPi * 11f * t + 4f * Mathf.Sin(TwoPi * 1.7f * t));
                if ((i & 63) == 0) hiss.Set(3300f - 1500f * Mathf.Min(1f, t / 5f), 0.7f);
                d[i] = (hiss.Process(Nz()) * boil + wash.Process(Nz()) * 0.5f) * env;
            }
            LowPass(d, 5200f, 1);
            Echo(d, 0.25f);
            Fade(d, 0.02f, 2f);
            Normalize(d, 0.8f);
            return d;
        }

        /// <summary>Main thread: a clip from samples rendered on a worker thread.</summary>
        public static AudioClip FromSamples(string name, float[] samples) => Clip(name, samples);
    }
}
