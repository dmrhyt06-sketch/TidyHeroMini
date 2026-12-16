using UnityEngine;

namespace TidyHero.Audio
{
    /// <summary>
    /// The sky battle's sounds (round 32, owner: "the fight's sound effects are weak; look at how laser sounds are made").
    /// All pure math (<see cref="BattleSamples"/> runs on a worker thread, WorldEventDirector.BattleAudio.cs). Built on the
    /// usual sound-design recipe for energy weapons:
    /// <list type="bullet">
    /// <item>the blaster "pew" = a struck tensioned cable / spring: dispersion lets the high parts arrive first, so a hit
    /// rings out as a fast falling chirp, repeated by each round-trip reflection (<see cref="Pew"/>), plus a real
    /// all-pass-cascade dispersion on the transient (<see cref="SpringTwang"/>) and a tight flanger on the tail;</item>
    /// <item>every hit = transient (crack, &gt; 1 kHz) + body (saturated mid band) + punch (pitch-dropping sine) + tail
    /// (slap-backs off the towers), lined up on the same instant; saturation for small speakers;</item>
    /// <item>charge-ups = rising pitch with a tremolo that speeds up and a noise riser, cut at the peak by the release;</item>
    /// <item>each fighter has its own beam timbre (FM, ring modulation, gated buzz, bubbles, plucked string...);</item>
    /// <item>variation: two renders per shot / hit with different seeds + pitch / volume jitter when played.</item>
    /// </list>
    /// Fights are 115-190 m away behind glass: the energy sits at 250 Hz - 5 kHz (laptop speakers), nothing relies on the sub.
    /// </summary>
    public static partial class CityAudio
    {
        /// <summary>Beam timbres: 0 Ember, 1 Tide, 2 Grove, 3 Spark, 4 Team, 5 Cinderveil, 6 Brightbolt, 7 Dreadcrown.</summary>
        public const int BattleTimbres = 8;
        public const int BattleChargeBase = 0, BattleShotBase = 8, BattleHitBase = 24, BattleBlockBase = 40, BattleWhiffBase = 42,
            BattleMeleeBase = 44, BattleClashTension = 47, BattleOverload = 48, BattleFinale = 49, BattleLaunch = 50,
            BattleTwinkle = 51, BattleChaseRush = 52, BattleClipCount = 53;
        /// <summary>Seconds of whoosh before the contact in the melee clips (played that much earlier).</summary>
        public const float BattleMeleePreroll = 0.12f;

        static readonly string[] TimbreNames = { "Ember", "Tide", "Grove", "Spark", "Team", "Cinderveil", "Brightbolt", "Dreadcrown" };

        public static string BattleClipName(int i)
        {
            if (i < BattleShotBase) return "BattleCharge_" + TimbreNames[i];
            if (i < BattleHitBase) return "BattleShot_" + TimbreNames[(i - BattleShotBase) / 2] + "_" + (i - BattleShotBase) % 2;
            if (i < BattleBlockBase) return "BattleHit_" + TimbreNames[(i - BattleHitBase) / 2] + "_" + (i - BattleHitBase) % 2;
            if (i < BattleWhiffBase) return "BattleBlock_" + (i - BattleBlockBase);
            if (i < BattleMeleeBase) return "BattleWhiff_" + (i - BattleWhiffBase);
            if (i < BattleClashTension) return "BattleMelee_" + (i - BattleMeleeBase);
            return i switch
            {
                BattleClashTension => "BattleClashTension", BattleOverload => "BattleOverload", BattleFinale => "BattleFinale",
                BattleLaunch => "BattleLaunch", BattleTwinkle => "BattleTwinkle", _ => "BattleChaseRush",
            };
        }

        /// <summary>Renders battle clip <paramref name="i"/> (0 .. <see cref="BattleClipCount"/>-1). Thread-safe, pure math.</summary>
        public static float[] BattleSamples(int i)
        {
            if (i < BattleShotBase) return BattleChargeSamples(i);
            if (i < BattleHitBase) return BattleShotSamples((i - BattleShotBase) / 2, (i - BattleShotBase) % 2);
            if (i < BattleBlockBase) return BattleHitSamples((i - BattleHitBase) / 2, (i - BattleHitBase) % 2);
            if (i < BattleWhiffBase) return BattleBlockSamples(i - BattleBlockBase);
            if (i < BattleMeleeBase) return BattleWhiffSamples(i - BattleWhiffBase);
            if (i < BattleClashTension) return BattleMeleeSamples(i - BattleMeleeBase);
            return i switch
            {
                BattleClashTension => BattleClashTensionSamples(),
                BattleOverload => BattleBigBlastSamples(false),
                BattleFinale => BattleBigBlastSamples(true),
                BattleLaunch => BattleLaunchSamples(),
                BattleTwinkle => BattleTwinkleSamples(),
                _ => BattleChaseRushSamples(),
            };
        }

        // =====================================================================
        // Building blocks
        // =====================================================================

        static float Nz(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
        static float Rr(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        static float Saw(float phase) => 2f * (phase - Mathf.Floor(phase)) - 1f;
        static float Sq(float phase) => phase - Mathf.Floor(phase) < 0.5f ? 1f : -1f;

        /// <summary>
        /// The blaster "pew": a struck tensioned cable / spring. Dispersion makes the high frequencies arrive first, so one strike
        /// is heard as a fast falling chirp (f0 -> f1, exponential), and each round-trip reflection brings another, a little lower,
        /// darker and quieter. A few slightly inharmonic partials make it metallic instead of a plain sine sweep.
        /// </summary>
        static void Pew(float[] d, float at, float len, float f0, float f1, float amp, float bright, int echoes, float gap, System.Random rng)
        {
            for (int e = 0; e < echoes; e++)
            {
                float a = amp * Mathf.Pow(0.52f, e), sh = Mathf.Pow(0.94f, e), br = bright * Mathf.Pow(0.6f, e);
                float l = len * (1f + 0.15f * e);
                int s = (int)((at + e * gap * Rr(rng, 0.9f, 1.1f)) * Rate), n = (int)(l * 1.6f * Rate);
                float p1 = (float)rng.NextDouble(), p2 = (float)rng.NextDouble(), p3 = (float)rng.NextDouble();
                for (int i = 0; i < n && s + i < d.Length; i++)
                {
                    float t = i / (float)Rate, k = t / l;
                    float f = (f1 + (f0 - f1) * Mathf.Exp(-k * 3.2f)) * sh;
                    p1 += f / Rate; p2 += f * 2.03f / Rate; p3 += f * 3.11f / Rate;
                    float env = Mathf.Min(1f, t * 900f) * Mathf.Exp(-k * 2.4f);
                    float v = Mathf.Sin(TwoPi * p1) + br * 0.55f * Mathf.Sin(TwoPi * p2) + br * br * 0.35f * Mathf.Sin(TwoPi * p3);
                    d[s + i] += v * env * a;
                }
            }
        }

        /// <summary>A band-passed noise burst at <paramref name="at"/> with a 1.5 ms attack: the crack / smack of a hit.</summary>
        static void Crack(float[] d, System.Random rng, float at, float freq, float q, float decay, float amp)
        {
            var bp = new BandPass(freq, q);
            int s = (int)(at * Rate), n = (int)(6f / decay * Rate);
            for (int i = 0; i < n && s + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[s + i] += bp.Process(Nz(rng)) * Mathf.Min(1f, t * 700f) * Mathf.Exp(-t * decay) * amp;
            }
        }

        /// <summary>
        /// A few-ms burst through a cascade of first-order all-pass filters (the spring-reverb dispersion model: a negative
        /// coefficient delays the lows more than the highs), so the click itself rings as a short metallic "tew".
        /// </summary>
        static void SpringTwang(float[] d, System.Random rng, float at, float amp, int stages = 110, float coef = -0.62f)
        {
            int s = (int)(at * Rate), n = Mathf.Min(d.Length - s, (int)(0.12f * Rate));
            if (n <= 0) return;
            var x = new float[n];
            for (int i = 0; i < (int)(0.004f * Rate) && i < n; i++) x[i] = Nz(rng) * (1f - i / (0.004f * Rate));
            for (int st = 0; st < stages; st++)
            {
                float xp = 0f, yp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float y = coef * x[i] + xp - coef * yp;
                    xp = x[i]; yp = y; x[i] = y;
                }
            }
            for (int i = 0; i < n; i++) d[s + i] += x[i] * amp * Mathf.Min(1f, (n - i) / (0.02f * Rate));
        }

        /// <summary>A sine whose pitch drops fast (fStart -> fEnd), saturated: the punch of a hit (its harmonics carry it on small speakers).</summary>
        static void Punch(float[] d, float at, float fStart, float fEnd, float drop, float decay, float amp, float drive)
        {
            int s = (int)(at * Rate), n = (int)(6f / decay * Rate);
            float ph = 0f;
            for (int i = 0; i < n && s + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                ph += (fEnd + (fStart - fEnd) * Mathf.Exp(-t * drop)) / Rate;
                float env = Mathf.Min(1f, t * 500f) * Mathf.Exp(-t * decay);
                d[s + i] += Tanh(Mathf.Sin(TwoPi * ph) * drive * env) * amp;
            }
        }

        /// <summary>A rising-pitch bubble (Minnaert resonance as the bubble closes): water.</summary>
        static void Bubble(float[] d, float at, float f, float len, float amp)
        {
            int s = (int)(at * Rate), n = (int)(len * Rate);
            float ph = 0f;
            for (int i = 0; i < n && s + i < d.Length; i++)
            {
                float t = i / (float)Rate, k = t / len;
                ph += f * (1f + 1.6f * k * k) / Rate;
                d[s + i] += Mathf.Sin(TwoPi * ph) * Mathf.Min(1f, t * 2000f) * Mathf.Exp(-k * 4f) * amp;
            }
        }

        /// <summary>A plucked string (Karplus-Strong): Grove's bowstring "thwip".</summary>
        static void Pluck(float[] d, System.Random rng, float at, float freq, float len, float amp, float damp = 0.996f)
        {
            int p = Mathf.Max(2, (int)(Rate / freq));
            var line = new float[p];
            for (int i = 0; i < p; i++) line[i] = Nz(rng);
            int s = (int)(at * Rate), n = (int)(len * Rate), j = 0;
            for (int i = 0; i < n && s + i < d.Length; i++)
            {
                int nx = (j + 1) % p;
                float v = line[j];
                line[j] = (line[j] + line[nx]) * 0.5f * damp;
                j = nx;
                d[s + i] += v * amp * Mathf.Min(1f, (n - i) / (0.03f * Rate));
            }
        }

        /// <summary>Bell / struck-bar partials (inharmonic), each with its own decay.</summary>
        static void Bell(float[] d, float at, float f0, float[] ratios, float[] amps, float decay, float amp)
        {
            int s = (int)(at * Rate), n = (int)(6f / decay * Rate);
            for (int i = 0; i < n && s + i < d.Length; i++)
            {
                float t = i / (float)Rate, v = 0f;
                for (int h = 0; h < ratios.Length; h++)
                    v += Mathf.Sin(TwoPi * f0 * ratios[h] * t) * amps[h] * Mathf.Exp(-t * decay * (1f + 0.6f * h));
                d[s + i] += v * Mathf.Min(1f, t * 3000f) * amp;
            }
        }

        /// <summary>Tight flanger on [from, end): a 0.6-3.6 ms swept delay mixed back (the "flanged tails" of film blasters).</summary>
        static void Flange(float[] d, float from, float rate, float mix)
        {
            var src = (float[])d.Clone();
            for (int i = (int)(from * Rate); i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float delay = (0.0021f + 0.0015f * Mathf.Sin(TwoPi * rate * t)) * Rate;
                float j = i - delay;
                int j0 = (int)j;
                if (j0 < 0) continue;
                float fr = j - j0;
                d[i] += (src[j0] * (1f - fr) + src[Mathf.Min(j0 + 1, d.Length - 1)] * fr) * mix;
            }
        }

        /// <summary>Slap-backs off the towers round the fight: the hit again, darker and quieter each time.</summary>
        static void SlapBacks(float[] d, float g0)
        {
            var dry = (float[])d.Clone();
            (float delay, float gain, float cut)[] slaps = { (0.17f, g0, 2600f), (0.36f, g0 * 0.6f, 1700f), (0.61f, g0 * 0.35f, 1100f) };
            foreach (var (delay, gain, cut) in slaps)
            {
                var lp = new OnePole(cut);
                int off = (int)(delay * Rate);
                for (int i = off; i < d.Length; i++) d[i] += lp.Process(dry[i - off]) * gain;
            }
        }

        /// <summary>The shared master: no rumble under 80-90 Hz (headroom), a soft top, soft saturation, fades, peak.</summary>
        static float[] Finish(float[] d, float hp, float lp, float drive, float fadeOut, float peak)
        {
            HighPass(d, hp);
            HighPass(d, hp);
            LowPass(d, lp, 1);
            Squash(d, drive);
            Fade(d, 0.0008f, fadeOut);
            Normalize(d, peak);
            return d;
        }

        // =====================================================================
        // Charge-up (before every shot): rising whine + speeding tremolo + noise riser, cut at the peak by the release
        // =====================================================================

        static readonly (float fa, float fb)[] ChargeRange =
        {
            (300f, 1250f), (340f, 1100f), (220f, 760f), (520f, 2400f), (330f, 1320f), (170f, 660f), (560f, 2000f), (150f, 600f),
        };

        static float[] BattleChargeSamples(int c)
        {
            var rng = new System.Random(200 + c);
            const float len = 0.75f;
            float[] d = Buffer(len);
            var (fa, fb) = ChargeRange[c];
            var riser = new BandPass(fa * 3f, 1.4f);
            var tint = new BandPass(900f, 2f);
            float ph = 0f, ph2 = 0f, trem = 0f, ring = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, k = t / len;
                float f = fa * Mathf.Pow(fb / fa, Mathf.Pow(k, 1.25f));
                ph += f / Rate;
                ph2 += f * 1.007f / Rate; // a second voice a few cents off: it shimmers instead of a pure sweep
                trem += (6f + 22f * k * k) / Rate;
                float tremolo = 0.62f + 0.38f * Mathf.Sin(TwoPi * trem);
                if ((i & 31) == 0) riser.Set(Mathf.Min(f * 2.5f, 4800f), 1.4f);
                float env = Mathf.Pow(k, 1.4f) * Mathf.Min(1f, t * 60f);
                float tone;
                switch (c)
                {
                    case 0: // Ember: crackling saw + flame flutter
                        tone = Saw(ph) * 0.5f + Saw(ph2) * 0.4f;
                        break;
                    case 1: // Tide: rounder, pressure building (hiss grows below)
                        tone = Mathf.Sin(TwoPi * ph) * 0.7f + Mathf.Sin(TwoPi * ph * 2f) * 0.25f + Saw(ph2) * 0.15f;
                        break;
                    case 2: // Grove: a bowstring drawn tight - stick-slip bow pulses through a woody band
                        if ((i & 31) == 0) tint.Set(700f + 600f * k, 3f);
                        tone = tint.Process(Saw(ph * 0.5f) + Nz(rng) * 0.3f) * 2.2f + Mathf.Sin(TwoPi * ph) * 0.35f;
                        break;
                    case 3: // Spark: buzzy square, ring-modulated, arcing (random drop-outs)
                        ring += 1250f / Rate;
                        tone = Sq(ph) * 0.45f * (0.6f + 0.4f * Mathf.Sin(TwoPi * ring)) + Sq(ph2 * 0.5f) * 0.2f;
                        if (rng.NextDouble() < 0.0015) tone *= 0.1f;
                        break;
                    case 4: // Team: smooth FM shimmer (violet hum)
                        tone = Mathf.Sin(TwoPi * ph + 1.6f * k * Mathf.Sin(TwoPi * ph * 1.5f)) * 0.7f + Mathf.Sin(TwoPi * ph2 * 1.5f) * 0.25f;
                        break;
                    case 5: // Cinderveil: dark, saturated low saws, a tritone grinding over them
                        tone = Tanh((Saw(ph) + Saw(ph2 * 1.414f) * 0.6f) * 2.2f) * 0.6f;
                        break;
                    case 6: // Brightbolt: high, bright FM whine
                        tone = Mathf.Sin(TwoPi * ph + (1.2f + 0.8f * k) * Mathf.Sin(TwoPi * ph * 2f)) * 0.7f + Saw(ph2 * 0.5f) * 0.25f;
                        break;
                    default: // Dreadcrown: ring-mod growl rising underneath
                        ring += (380f + 260f * k) / Rate;
                        tone = Tanh(Saw(ph) * 2f) * Mathf.Sin(TwoPi * ring) * 0.8f + Saw(ph2 * 0.5f) * 0.25f;
                        break;
                }
                float noise = riser.Process(Nz(rng)) * (c == 1 ? 1.6f : 0.8f);
                d[i] = (tone * tremolo + noise) * env;
            }
            // character grains on top
            for (int g = 0; g < 40; g++)
            {
                float at = len * Mathf.Sqrt((float)rng.NextDouble()); // denser toward the release
                float k = at / len;
                switch (c)
                {
                    case 0: case 5: Crack(d, rng, at, Rr(rng, 1400f, 3800f), 1.4f, Rr(rng, 180f, 320f), 0.7f * k); break; // ember crackle
                    case 1: Bubble(d, at, Rr(rng, 500f, 1300f), Rr(rng, 0.02f, 0.05f), 0.35f * k); break;
                    case 3: case 6: Crack(d, rng, at, Rr(rng, 2500f, 5500f), 2f, Rr(rng, 300f, 600f), 0.9f * k); break; // arcs
                }
            }
            return Finish(d, 120f, 7500f, 1.3f, 0.01f, 0.85f);
        }

        // =====================================================================
        // Beam shot: crack + spring twang + "pew" chirps + the fighter's beam body + flanged tail + slap-backs
        // =====================================================================

        // f0, f1, pew length, pew level, crack centre
        static readonly (float f0, float f1, float len, float amp, float crack)[] ShotPew =
        {
            (1700f, 260f, 0.22f, 0.9f, 2200f), // Ember
            (1400f, 340f, 0.25f, 0.6f, 2700f), // Tide
            (1150f, 230f, 0.20f, 0.7f, 1600f), // Grove
            (2600f, 480f, 0.16f, 0.8f, 3600f), // Spark
            (1500f, 300f, 0.25f, 0.85f, 2400f), // Team
            (1000f, 150f, 0.30f, 0.9f, 1400f), // Cinderveil
            (2300f, 420f, 0.14f, 0.85f, 4000f), // Brightbolt
            (900f, 125f, 0.32f, 0.9f, 1200f),  // Dreadcrown
        };

        static float[] BattleShotSamples(int c, int v)
        {
            var rng = new System.Random(300 + c * 10 + v);
            float[] d = Buffer(1.05f);
            var (f0, f1, plen, pamp, crack) = ShotPew[c];
            float vp = v == 0 ? 1f : Rr(rng, 0.9f, 0.96f);
            // transient
            Crack(d, rng, 0f, crack * vp, 0.8f, 190f, 1.3f);
            Crack(d, rng, 0.002f, crack * 0.45f, 1f, 90f, 0.6f);
            SpringTwang(d, rng, 0.001f, 0.9f);
            // the "pew" (cable dispersion) - Brightbolt's as an FM chirp below instead
            if (c != 6) Pew(d, 0.004f, plen, f0 * vp, f1 * vp, pamp, 1f, v == 0 ? 3 : 2, 0.045f, rng);
            BeamBody(d, c, 0.015f, 0.36f, rng);
            Flange(d, 0.08f, c == 3 || c == 6 ? 6f : 2.2f, 0.55f);
            SlapBacks(d, 0.3f);
            CityReverb(d, 0.12f);
            return Finish(d, 95f, c == 5 || c == 7 ? 6000f : 8200f, 1.5f, 0.3f, 0.9f);
        }

        /// <summary>The sustained part of each fighter's beam (<paramref name="len"/> s, then a quick fade).</summary>
        static void BeamBody(float[] d, int c, float at, float len, System.Random rng)
        {
            int s = (int)(at * Rate), n = (int)((len + 0.14f) * Rate);
            var bpA = new BandPass(900f, 0.8f);
            var bpB = new BandPass(2800f, 0.7f);
            var bpC = new BandPass(500f, 1f);
            float ph = 0f, ph2 = 0f, ph3 = 0f, ring = 0f, gate = 1f;
            int gateLeft = 0;
            for (int i = 0; i < n && s + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t * 120f) * (t < len ? 1f - 0.35f * t / len : 0.65f * Mathf.Exp(-(t - len) * 26f));
                float v;
                switch (c)
                {
                    case 0: // Ember: fiery - detuned saws under a fluttering flame roar
                        ph += 190f / Rate; ph2 += 193.5f / Rate;
                        v = (Saw(ph) + Saw(ph2)) * 0.25f + bpA.Process(Nz(rng)) * 1.4f * (0.65f + 0.35f * Mathf.Sin(TwoPi * 13f * t));
                        break;
                    case 1: // Tide: pressurised hiss + a low water jet + gurgle
                        if ((i & 31) == 0) bpC.Set(620f + 120f * Mathf.Sin(TwoPi * 7f * t), 1.2f);
                        v = bpB.Process(Nz(rng)) * 1.3f + bpC.Process(Nz(rng)) * 1.5f * (0.7f + 0.3f * Mathf.Sin(TwoPi * 22f * t));
                        break;
                    case 2: // Grove: hollow "oo" formant hum on a woody saw + leafy rustle
                        ph += 131f / Rate;
                        bpC.Set(350f, 3f);
                        v = bpC.Process(Saw(ph)) * 2.2f + bpA.Process(Saw(ph)) * 0.6f
                            + bpB.Process(Nz(rng)) * 0.5f * (Mathf.PerlinNoise(t * 40f, 0.3f) > 0.55f ? 1f : 0.2f);
                        break;
                    case 3: // Spark: arcing buzz - a ring-modulated square, gated on and off at random
                        ph += 120f / Rate; ring += 1250f / Rate;
                        if (--gateLeft <= 0) { gateLeft = (int)(Rr(rng, 0.008f, 0.025f) * Rate); gate = rng.NextDouble() < 0.75 ? 1f : 0.15f; }
                        v = Sq(ph) * Mathf.Sin(TwoPi * ring) * 0.55f * gate + bpB.Process(Nz(rng)) * 0.6f * gate;
                        break;
                    case 4: // Team: violet hum - FM tone + a fifth + two detuned saws (beating)
                        ph += 220f / Rate; ph2 += 110f / Rate; ph3 += 110.9f / Rate;
                        v = Mathf.Sin(TwoPi * ph + 1.8f * Mathf.Sin(TwoPi * ph * 1.5f)) * 0.45f + Mathf.Sin(TwoPi * ph * 1.5f) * 0.2f
                            + bpA.Process(Saw(ph2) + Saw(ph3)) * 0.9f;
                        break;
                    case 5: // Cinderveil: dark - saturated low saws a tritone apart, ash roar
                        ph += 82f / Rate; ph2 += 116f / Rate;
                        v = bpA.Process(Tanh((Saw(ph) + Saw(ph2)) * 2.5f)) * 1.4f + bpC.Process(Nz(rng)) * 0.9f;
                        break;
                    case 6: // Brightbolt: bright zap - FM chirp (2.3 kHz -> 420 Hz) on a gated high buzz
                    {
                        float f = 420f + 1880f * Mathf.Exp(-t * 18f);
                        ph += f / Rate;
                        ring += 1800f / Rate; ph2 += 330f / Rate;
                        float idx = 3f * Mathf.Exp(-t * 6f) + 0.6f;
                        v = Mathf.Sin(TwoPi * ph + idx * Mathf.Sin(TwoPi * ph * 2f)) * 0.8f + Saw(ph2) * Mathf.Sin(TwoPi * ring) * 0.3f;
                        break;
                    }
                    default: // Dreadcrown: dark magenta - ring-modulated growl, sub-octave, wobble
                        ph += 90f / Rate; ring += 470f / Rate; ph2 += 45f / Rate;
                        v = (Tanh(Saw(ph) * 2.2f) * Mathf.Sin(TwoPi * ring) * 0.8f + Tanh(Saw(ph2) * 2f) * 0.25f)
                            * (0.7f + 0.3f * Mathf.Sin(TwoPi * 7f * t)) + bpC.Process(Nz(rng)) * 0.6f;
                        break;
                }
                d[s + i] += v * env * 0.75f;
            }
            // texture grains through the beam
            int grains = c switch { 0 => 26, 1 => 22, 3 => 30, 5 => 18, 6 => 24, _ => 8 };
            for (int g = 0; g < grains; g++)
            {
                float a = at + Rr(rng, 0f, len);
                switch (c)
                {
                    case 0: case 5: Crack(d, rng, a, Rr(rng, 1200f, 3500f), 1.5f, Rr(rng, 200f, 380f), 0.55f); break;
                    case 1: Bubble(d, a, Rr(rng, 480f, 1400f), Rr(rng, 0.025f, 0.06f), 0.4f); break;
                    case 3: Crack(d, rng, a, Rr(rng, 2500f, 6000f), 2.2f, Rr(rng, 350f, 700f), 0.8f); break;
                    case 6: Crack(d, rng, a, Rr(rng, 3000f, 6000f), 2.5f, Rr(rng, 400f, 700f), 0.5f); break;
                    case 2: Pluck(d, rng, a, Rr(rng, 180f, 300f), 0.12f, 0.25f, 0.99f); break;
                    default: Crack(d, rng, a, Rr(rng, 300f, 900f), 1.5f, Rr(rng, 60f, 120f), 0.35f); break;
                }
            }
            if (c == 2) { Pluck(d, rng, at, 196f, 0.35f, 0.7f); Pluck(d, rng, at + 0.004f, 294f, 0.3f, 0.45f); } // the bowstring "thwip"
        }

        // =====================================================================
        // Hit: crack + punch + saturated body + the shooter's element in the tail + slap-backs
        // =====================================================================

        static float[] BattleHitSamples(int c, int v)
        {
            var rng = new System.Random(400 + c * 10 + v);
            float[] d = Buffer(1.35f);
            float vp = v == 0 ? 1f : Rr(rng, 0.9f, 0.95f);
            Crack(d, rng, 0f, 2500f * vp, 0.8f, 120f, 1.4f);
            Crack(d, rng, 0f, 4600f * vp, 1f, 220f, 0.7f);
            Crack(d, rng, Rr(rng, 0.012f, 0.02f), 1800f * vp, 0.9f, 140f, 0.6f);
            Punch(d, 0.002f, 280f * vp, 88f, 16f, 10f, 0.5f, 2.6f);
            // body: a saturated noise band sweeping down
            var body = new BandPass(1200f, 0.9f);
            int bn = (int)(0.6f * Rate);
            for (int i = 0; i < bn; i++)
            {
                float t = i / (float)Rate;
                if ((i & 31) == 0) body.Set(300f + 900f * Mathf.Exp(-t * 9f), 0.9f);
                d[i] += Tanh(body.Process(Nz(rng)) * 4f * Mathf.Min(1f, t * 600f) * Mathf.Exp(-t * 7f)) * 0.8f;
            }
            HitTail(d, c, rng);
            SlapBacks(d, 0.32f);
            CityReverb(d, 0.2f);
            return Finish(d, 80f, c == 5 || c == 7 ? 6000f : 7800f, 1.8f, 0.45f, 0.92f);
        }

        static void HitTail(float[] d, int c, System.Random rng)
        {
            switch (c)
            {
                case 0: // Ember: a fire whoosh + crackle
                {
                    var bp = new BandPass(700f, 0.8f);
                    for (int i = (int)(0.01f * Rate); i < (int)(0.9f * Rate); i++)
                    {
                        float t = i / (float)Rate;
                        if ((i & 31) == 0) bp.Set(450f + 500f * Mathf.Exp(-t * 3f), 0.8f);
                        d[i] += bp.Process(Nz(rng)) * Mathf.Min(1f, t * 20f) * Mathf.Exp(-t * 3.2f) * 1.6f * (0.7f + 0.3f * Mathf.Sin(TwoPi * 11f * t));
                    }
                    for (int g = 0; g < 40; g++) Crack(d, rng, 0.03f + 0.8f * Mathf.Pow((float)rng.NextDouble(), 1.6f), Rr(rng, 1100f, 3600f), 1.5f, Rr(rng, 180f, 380f), 0.6f);
                    break;
                }
                case 1: // Tide: splash + droplets
                {
                    var bp = new BandPass(3000f, 0.7f);
                    for (int i = 0; i < (int)(0.7f * Rate); i++)
                    {
                        float t = i / (float)Rate;
                        if ((i & 31) == 0) bp.Set(1100f + 1900f * Mathf.Exp(-t * 5f), 0.7f);
                        d[i] += bp.Process(Nz(rng)) * Mathf.Min(1f, t * 300f) * Mathf.Exp(-t * 5.5f) * 2.2f;
                    }
                    for (int g = 0; g < 34; g++) Bubble(d, 0.04f + 0.6f * Mathf.Pow((float)rng.NextDouble(), 1.4f), Rr(rng, 800f, 2600f), Rr(rng, 0.015f, 0.04f), 0.35f);
                    break;
                }
                case 2: // Grove: wood cracking, a woody knock, leaves
                    for (int g = 0; g < 7; g++) Crack(d, rng, 0.01f + g * Rr(rng, 0.008f, 0.016f), Rr(rng, 500f, 1300f), 3f, Rr(rng, 60f, 110f), 0.8f);
                    Bell(d, 0.005f, 235f, new[] { 1f, 2.32f, 4.05f }, new[] { 1f, 0.6f, 0.35f }, 16f, 0.6f);
                    for (int g = 0; g < 26; g++) Crack(d, rng, 0.05f + 0.5f * (float)rng.NextDouble(), Rr(rng, 3000f, 5000f), 2f, Rr(rng, 70f, 150f), 0.25f);
                    break;
                case 3: // Spark: an electric sizzle - gated ring-mod buzz decaying
                case 6: // Brightbolt: the same idea, higher + a zing
                {
                    bool bright = c == 6;
                    float ph = 0f, ring = 0f, gate = 1f;
                    int gl = 0;
                    for (int i = (int)(0.01f * Rate); i < (int)(0.85f * Rate); i++)
                    {
                        float t = i / (float)Rate;
                        ph += (bright ? 160f : 100f) / Rate; ring += (bright ? 1700f : 900f) / Rate;
                        if (--gl <= 0) { gl = (int)(Rr(rng, 0.006f, 0.03f) * Rate); gate = rng.NextDouble() < 0.6 ? 1f : 0f; }
                        d[i] += Sq(ph) * Mathf.Sin(TwoPi * ring) * gate * Mathf.Exp(-t * 4.5f) * 0.55f;
                    }
                    for (int g = 0; g < 36; g++) Crack(d, rng, 0.02f + 0.6f * (float)rng.NextDouble(), Rr(rng, 2800f, 6500f), 2.2f, Rr(rng, 300f, 700f), 0.7f);
                    if (bright) Pew(d, 0.02f, 0.18f, 3200f, 1500f, 0.35f, 0.6f, 2, 0.06f, rng);
                    break;
                }
                case 4: // Team: a chime shimmer + the violet hum dying away
                    Bell(d, 0.01f, 1180f, new[] { 1f, 2.42f, 3.93f, 5.4f }, new[] { 1f, 0.5f, 0.3f, 0.2f }, 3.2f, 0.4f);
                    Bell(d, 0.07f, 1580f, new[] { 1f, 2.42f, 3.93f }, new[] { 0.8f, 0.4f, 0.2f }, 4f, 0.28f);
                    break;
                case 5: // Cinderveil: ash crumbling, a low growl, embers
                {
                    float ph = 0f;
                    var bp = new BandPass(500f, 1f);
                    for (int i = 0; i < (int)(0.8f * Rate); i++)
                    {
                        float t = i / (float)Rate;
                        ph += (95f - 20f * t) / Rate;
                        d[i] += bp.Process(Tanh(Saw(ph) * 3f)) * Mathf.Exp(-t * 4f) * 1.2f;
                    }
                    for (int g = 0; g < 50; g++) Crack(d, rng, 0.03f + 0.7f * Mathf.Pow((float)rng.NextDouble(), 1.5f), Rr(rng, 250f, 1400f), 1.4f, Rr(rng, 50f, 130f), 0.5f);
                    break;
                }
                default: // Dreadcrown: a dark whoosh down + magenta buzz
                {
                    var bp = new BandPass(900f, 0.9f);
                    float ph = 0f, ring = 0f;
                    for (int i = 0; i < (int)(0.9f * Rate); i++)
                    {
                        float t = i / (float)Rate;
                        if ((i & 31) == 0) bp.Set(220f + 800f * Mathf.Exp(-t * 3.5f), 0.9f);
                        ph += 88f / Rate; ring += (520f - 200f * t) / Rate;
                        d[i] += bp.Process(Nz(rng)) * Mathf.Exp(-t * 3f) * 1.6f + Tanh(Saw(ph) * 2f) * Mathf.Sin(TwoPi * ring) * Mathf.Exp(-t * 4f) * 0.5f;
                    }
                    break;
                }
            }
        }

        // =====================================================================
        // Block: shield clang (struck plate, inharmonic modes) + energy deflected away (ricochet chirp) + spark spray
        // =====================================================================

        static float[] BattleBlockSamples(int v)
        {
            var rng = new System.Random(500 + v);
            float[] d = Buffer(1.2f);
            float f = v == 0 ? 470f : 540f;
            Crack(d, rng, 0f, 3400f, 0.9f, 260f, 1.2f);
            Punch(d, 0f, 210f, 90f, 25f, 14f, 0.5f, 2f);
            Bell(d, 0.001f, f, new[] { 1f, 1.59f, 2.14f, 2.3f, 2.65f, 2.92f, 3.5f, 4.15f },
                new[] { 1f, 0.8f, 0.7f, 0.65f, 0.5f, 0.45f, 0.3f, 0.25f }, 5.5f, 0.55f);
            Bell(d, 0.001f, f * 1.013f, new[] { 1f, 2.14f, 2.92f }, new[] { 0.6f, 0.5f, 0.4f }, 6f, 0.4f); // slightly off: beating "clang"
            // the deflected energy: a ricochet - up fast, then a long falling "pyeww"
            float ph = 0f;
            int s = (int)(0.02f * Rate), n = (int)(0.45f * Rate);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float fr = t < 0.035f ? Mathf.Lerp(900f, 2600f, t / 0.035f) : 700f + 1900f * Mathf.Exp(-(t - 0.035f) * 9f);
                ph += fr / Rate;
                float env = Mathf.Min(1f, t * 400f) * Mathf.Exp(-t * 6f);
                d[s + i] += (Mathf.Sin(TwoPi * ph) + 0.4f * Mathf.Sin(TwoPi * ph * 2.02f)) * env * 0.45f;
            }
            for (int g = 0; g < 30; g++) Crack(d, rng, 0.01f + 0.35f * Mathf.Pow((float)rng.NextDouble(), 1.5f), Rr(rng, 2500f, 6000f), 2.2f, Rr(rng, 350f, 700f), 0.6f);
            Flange(d, 0.05f, 3f, 0.4f);
            SlapBacks(d, 0.28f);
            CityReverb(d, 0.15f);
            return Finish(d, 110f, 8500f, 1.5f, 0.35f, 0.9f);
        }

        // =====================================================================
        // Whiff: the beam misses and flies on past the side-stepper (pitch falls as it passes: doppler baked in)
        // =====================================================================

        static float[] BattleWhiffSamples(int v)
        {
            var rng = new System.Random(600 + v);
            float[] d = Buffer(0.9f);
            var bp = new BandPass(2000f, 1f);
            var tone = new BandPass(900f, 2f);
            float ph = 0f, pass = v == 0 ? 0.2f : 0.24f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float dop = 1f + 0.18f * -Tanh((t - pass) * 18f);    // 1.18 before the pass -> 0.82 after
                float bell = Mathf.Exp(-Mathf.Pow((t - pass) / 0.12f, 2f)) + 0.35f * Mathf.Exp(-Mathf.Max(0f, t - pass) * 4f) * (t > pass ? 1f : 0f);
                if ((i & 31) == 0) { bp.Set(1600f * dop, 0.9f); tone.Set(900f * dop, 2f); }
                ph += 600f * dop / Rate;
                d[i] = (bp.Process(Nz(rng)) * 1.3f + tone.Process(Saw(ph)) * 0.8f + Mathf.Sin(TwoPi * ph * 2f) * 0.15f) * bell * Mathf.Min(1f, t * 40f);
            }
            Flange(d, 0f, 4f, 0.5f);
            return Finish(d, 150f, 7000f, 1.2f, 0.25f, 0.8f);
        }

        // =====================================================================
        // Melee (WHAM! / KA-RUNCH!): whoosh in, then the body punch + smack (+ crunch) + both energies flaring
        // =====================================================================

        static float[] BattleMeleeSamples(int v)
        {
            var rng = new System.Random(700 + v);
            float[] d = Buffer(1.4f);
            const float c = BattleMeleePreroll;
            // whoosh in: two swings meeting
            var bp = new BandPass(600f, 1f);
            for (int i = 0; i < (int)(c * Rate); i++)
            {
                float t = i / (float)Rate, k = t / c;
                if ((i & 31) == 0) bp.Set(500f + 1700f * k * k, 1f);
                d[i] += bp.Process(Nz(rng)) * k * k * 2f;
            }
            // contact
            Crack(d, rng, c, 1500f, 0.7f, 70f, 2.2f);
            Crack(d, rng, c, 650f, 0.8f, 30f, 1.6f);
            Crack(d, rng, c, 3200f, 1f, 160f, 0.9f);
            Punch(d, c, 230f, 82f, 14f, 11f, 0.5f, 3f);
            if (v == 1) // KA-RUNCH: a crunch burst
                for (int g = 0; g < 28; g++) Crack(d, rng, c + 0.005f + 0.09f * (float)rng.NextDouble(), Rr(rng, 300f, 1900f), 1.6f, Rr(rng, 70f, 160f), 0.8f);
            if (v == 2) // a double hit (fists then shoulders)
            {
                Crack(d, rng, c + 0.028f, 1200f, 0.8f, 60f, 1.6f);
                Punch(d, c + 0.028f, 180f, 75f, 12f, 11f, 0.4f, 3f);
            }
            // both energies flare off the contact
            var flare = new BandPass(1000f, 0.8f);
            for (int i = (int)(c * Rate); i < (int)((c + 0.35f) * Rate); i++)
            {
                float t = i / (float)Rate - c;
                if ((i & 31) == 0) flare.Set(2400f - 1500f * t / 0.35f, 0.8f);
                d[i] += flare.Process(Nz(rng)) * Mathf.Exp(-t * 9f) * 0.9f;
            }
            Pew(d, c + 0.01f, 0.2f, 1300f, 300f, 0.3f, 0.8f, 1, 0.05f, rng);
            SlapBacks(d, 0.35f);
            CityReverb(d, 0.2f);
            return Finish(d, 80f, 7500f, 1.9f, 0.45f, 0.93f);
        }

        // =====================================================================
        // Beam clash: two beams grinding against each other, tension growing (cut at the release)
        // =====================================================================

        static float[] BattleClashTensionSamples()
        {
            var rng = new System.Random(800);
            const float len = 2.1f;
            float[] d = Buffer(len);
            var bp = new BandPass(700f, 1.4f);
            var roar = new BandPass(1200f, 0.8f);
            float pa = 0f, pb = 0f, wob = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, k = t / len;
                float rise = 1f + 0.4f * Mathf.Pow(k, 1.5f);
                pa += 150f * rise / Rate;
                pb += (157f + 6f * k) * rise / Rate; // the two beams beat against each other, faster and faster
                wob += (5f + 18f * k * k) / Rate;
                if ((i & 31) == 0) { bp.Set(700f + 1700f * k, 1.4f); roar.Set(1000f + 1400f * k, 0.8f); }
                float grind = Tanh((Saw(pa) + Saw(pb)) * 1.6f + Saw(pa) * Saw(pb) * 1.2f);
                float am = 0.55f + 0.45f * Mathf.Sin(TwoPi * wob);
                float env = Mathf.Min(1f, t * 8f) * (0.45f + 0.55f * k);
                d[i] = (bp.Process(grind) * 2f * am + roar.Process(Nz(rng)) * (0.5f + 1.2f * k)) * env;
            }
            for (int g = 0; g < 140; g++) // crackle density grows with the tension
            {
                float at = len * Mathf.Pow((float)rng.NextDouble(), 0.6f);
                Crack(d, rng, at, Rr(rng, 1800f, 5500f), 2f, Rr(rng, 250f, 600f), 0.4f + 0.6f * at / len);
            }
            Flange(d, 0f, 0.8f, 0.5f);
            return Finish(d, 110f, 8000f, 1.4f, 0.02f, 0.85f);
        }

        // =====================================================================
        // Overload (beam clash release) / KA-BLAMM finale: the big layered blast
        // =====================================================================

        static float[] BattleBigBlastSamples(bool finale)
        {
            var rng = new System.Random(finale ? 901 : 900);
            float len = finale ? 3.6f : 2.4f, big = finale ? 1.25f : 1f;
            float[] d = Buffer(len);
            Crack(d, rng, 0f, 2600f, 0.8f, 90f, 1.6f);
            Crack(d, rng, 0f, 5000f, 1f, 200f, 0.8f);
            Crack(d, rng, 0.038f, 1900f, 0.8f, 70f, 1.1f);
            if (finale) Crack(d, rng, 0.085f, 1400f, 0.8f, 50f, 0.9f);
            SpringTwang(d, rng, 0f, 1.2f, 150, -0.66f);
            Pew(d, 0.005f, 0.38f * big, 2000f, 150f, 0.8f, 1f, 3, 0.06f, rng);
            Pew(d, 0.012f, 0.42f * big, 1450f, 110f, 0.6f, 1f, 2, 0.07f, rng);
            Pew(d, 0.02f, 0.3f * big, 2700f, 210f, 0.45f, 0.8f, 2, 0.05f, rng);
            Punch(d, 0.003f, 300f, 66f, 9f, 4.5f / big, 0.75f, 3f);
            if (finale) Punch(d, 0.11f, 220f, 60f, 9f, 4f, 0.5f, 3f);
            // the mid body: saturated noise sweeping down + a roar swelling behind
            var body = new BandPass(1100f, 0.8f);
            var air = new BandPass(500f, 0.7f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                if ((i & 31) == 0) { body.Set(220f + 900f * Mathf.Exp(-t * 3.5f / big), 0.8f); air.Set(300f + 500f * Mathf.Exp(-t * 1.2f), 0.7f); }
                float be = Mathf.Min(1f, t * 300f) * (Mathf.Exp(-t * 3f / big) + 0.3f * Mathf.Exp(-t * 0.9f / big));
                d[i] += Tanh(body.Process(Nz(rng)) * 4f * be) * 0.9f + air.Process(Nz(rng)) * Mathf.Min(1f, t * 3f) * Mathf.Exp(-t * 1.1f / big) * 1.3f;
            }
            // an energy shower crackling out, then shimmering sparkle
            int grains = finale ? 160 : 90;
            for (int g = 0; g < grains; g++)
            {
                float at = 0.04f + (len * 0.55f) * Mathf.Pow((float)rng.NextDouble(), 1.8f);
                Crack(d, rng, at, Rr(rng, 1500f, 6000f), 2f, Rr(rng, 250f, 600f), 0.55f * Mathf.Exp(-at * 1.2f));
            }
            if (finale)
            {
                Bell(d, 0.12f, 1320f, new[] { 1f, 2.42f, 3.93f, 5.4f }, new[] { 1f, 0.5f, 0.3f, 0.2f }, 1.6f, 0.22f);
                Bell(d, 0.2f, 1760f, new[] { 1f, 2.42f, 3.93f }, new[] { 1f, 0.5f, 0.3f }, 1.8f, 0.16f);
            }
            Flange(d, 0.1f, 1.3f, 0.35f);
            SlapBacks(d, 0.38f);
            CityReverb(d, finale ? 0.38f : 0.28f);
            return Finish(d, 70f, 7200f, 1.9f, finale ? 1.4f : 0.9f, 0.95f);
        }

        // =====================================================================
        // The loser launched toward the sun / the twinkle / the chase
        // =====================================================================

        /// <summary>Knocked away: a big whoosh off the hit, then a receding falling whistle-and-rush, tumbling (flutter).</summary>
        static float[] BattleLaunchSamples()
        {
            var rng = new System.Random(1000);
            float[] d = Buffer(2.8f);
            var bp = new BandPass(1800f, 0.9f);
            var tone = new BandPass(800f, 3f);
            float ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 380f + 1500f * Mathf.Exp(-t * 1.6f);
                if ((i & 31) == 0) { bp.Set(f, 0.9f); tone.Set(f * 0.6f, 3f); }
                ph += f * 0.42f / Rate;
                float env = Mathf.Min(1f, t * 30f) * Mathf.Exp(-t * 1.15f);
                float flutter = 0.65f + 0.35f * Mathf.Sin(TwoPi * 9f * t + 2f * Mathf.Sin(TwoPi * 1.3f * t));
                d[i] = (bp.Process(Nz(rng)) * 1.6f * flutter + tone.Process(Saw(ph)) * 0.9f) * env;
            }
            return Finish(d, 160f, 6500f, 1.2f, 0.8f, 0.85f);
        }

        /// <summary>"Ting!": three bell pings (struck-bar partials) a little higher each, with a sparkle shimmer (matches the
        /// twinkle's three pings in 1.6 s).</summary>
        static float[] BattleTwinkleSamples()
        {
            var rng = new System.Random(1100);
            float[] d = Buffer(2f);
            float[] r = { 1f, 2.756f, 5.404f }, a = { 1f, 0.42f, 0.2f };
            Bell(d, 0f, 2350f, r, a, 4.5f, 0.8f);
            Bell(d, 0.53f, 2640f, r, a, 5f, 0.6f);
            Bell(d, 1.06f, 3140f, r, a, 5.5f, 0.5f);
            for (int g = 0; g < 50; g++) Crack(d, rng, 1.5f * (float)rng.NextDouble(), Rr(rng, 4500f, 8000f), 3f, Rr(rng, 200f, 400f), 0.22f);
            CityReverb(d, 0.2f);
            return Finish(d, 600f, 9500f, 1.1f, 0.4f, 0.8f);
        }

        /// <summary>
        /// Loop (~4.5 s): soft wind round a fighter at full speed (attached to the runner, own doppler). Round 36d (owner: "the
        /// flying / gliding sound in the chase is too much and grating"): pink noise through two slowly sweeping resonances, a
        /// warm body (~300-600 Hz) with only a faint airy top, slow swells; no fast flutter (the old 11 Hz tremolo on a 1.6 kHz band
        /// rasped) and nothing above ~2.6 kHz.
        /// </summary>
        static float[] BattleChaseRushSamples()
        {
            var rng = new System.Random(1200);
            float[] d = Buffer(5.4f);
            var body = new BandPass(420f, 0.7f);
            var air = new BandPass(1200f, 0.8f);
            float b0 = 0f, b1 = 0f, b2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float w = Nz(rng);
                b0 = 0.99765f * b0 + w * 0.0990460f;
                b1 = 0.96300f * b1 + w * 0.2965164f;
                b2 = 0.57000f * b2 + w * 1.0526913f;
                float pink = (b0 + b1 + b2 + w * 0.1848f) * 0.25f;
                float sweep = 0.5f + 0.5f * Mathf.Sin(TwoPi * t / 2.7f);
                if ((i & 63) == 0) { body.Set(300f + 300f * sweep, 0.7f); air.Set(950f + 450f * sweep, 0.8f); }
                float swell = 0.78f + 0.14f * Mathf.Sin(TwoPi * t / 2.7f) + 0.08f * Mathf.Sin(TwoPi * t / 1.8f + 1f);
                d[i] = (body.Process(pink) + air.Process(pink) * 0.25f + pink * 0.22f) * swell;
            }
            HighPass(d, 90f);
            LowPass(d, 2600f, 2);
            d = MakeLoop(d, 0.9f);
            Normalize(d, 0.6f);
            return d;
        }
    }
}
