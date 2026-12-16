using System;

namespace TidyHero.Audio
{
    /// <summary>
    /// The title screen's theme, composed and synthesized in code (no Unity calls: <see cref="Render"/> runs on a worker).
    /// F major like <see cref="CozyMusic"/>, 120 BPM, straight eighths: a heroic Saturday-morning march-pop. The hook grows out of
    /// the in-game theme's head (C F G A ... G E C becomes C F G A, G A C | D C A) and is played by a square lead doubled by a bell.
    /// Five parts, rendered in the order the title needs them:
    ///  - <see cref="Part.IntroBase"/> (2 bars, loops): filtered pad F add9 | Bb/F, a tick-tock woodblock on the eighths, a soft
    ///    kick on 1 and 3, a muted F pulse in the bass, a bell teaser of the hook's first four notes. Played behind the purple page.
    ///  - <see cref="Part.IntroBuild"/> (2 bars, loops, same grid): snare on the beats, 16th hats, a low brass pickup on the last
    ///    eighth; faded in by <see cref="TitleMusic"/> while the page waits, so the build can run any number of bars.
    ///  - <see cref="Part.Fill"/> (2 beats + tail, one shot): 16th snare roll crescendo, noise/sine riser, brass swell on C7: it
    ///    ends exactly where the drop starts.
    ///  - <see cref="Part.Hit"/> (one shot at the drop): crash, sub boom, kick, a brass F-major stab and a bell sparkle.
    ///  - <see cref="Part.Main"/> (16 bars = 32 s, loops): hook (8 bars: F Dm Bb C F Dm Bb-C F-C, lead + brass stabs + octave bass +
    ///    drums) and bridge (8 bars: Bb C Am Dm Gm C Bb C, melody on brass, 16th hats, a snare fill back into the hook).
    /// Loop parts wrap their note tails and reverb around the end, so they are exactly periodic (no seam).
    /// Round 25 (owner: the round-24 band version was rejected, "put the old one back, make it better"): same tune, tempo, parts and
    /// roles, only better produced - layered / detuned lead with a gentle brightness envelope and vibrato only on long notes, a
    /// diatonic third harmony under the hook's second half, fuller bass, rounder kick, varied snare / hats with a softer top,
    /// warmer pad, wider stabs, a short plate (input diffusion, pre-delay), a 3 kHz dip + 13 kHz soft top on the master, a few ms of
    /// timing / velocity humanisation (no swing), a smoother riser end into the drop.
    /// </summary>
    public static class TitleTheme
    {
        public const int SampleRate = 32000;
        public const double Bpm = 120.0;
        public const double Beat = 60.0 / Bpm, Bar = Beat * 4.0;
        public const int IntroBars = 2, MainBars = 16;
        /// <summary>The fill starts this long before the drop (its tail rings on after it).</summary>
        public const double FillSeconds = Beat * 2.0;
        const double FillTail = 0.7, HitSeconds = 3.6;
        /// <summary>One gain for every part (calibrated: the main loop's RMS ~0.10 like the in-game score), so they keep their balance.</summary>
        public const float MasterGain = 1.17f;
        const float PeakLimit = 0.80f;

        public enum Part { IntroBase = 0, IntroBuild = 1, Fill = 2, Hit = 3, Main = 4 }
        public const int PartCount = 5;

        public static bool Loops(Part p) => p == Part.IntroBase || p == Part.IntroBuild || p == Part.Main;

        public static int Frames(Part p) => p switch
        {
            Part.IntroBase or Part.IntroBuild => (int)Math.Round(IntroBars * Bar * SampleRate),
            Part.Fill => (int)Math.Round((FillSeconds + FillTail) * SampleRate),
            Part.Hit => (int)Math.Round(HitSeconds * SampleRate),
            _ => (int)Math.Round(MainBars * Bar * SampleRate),
        };

        // ---------------- Score ----------------

        const int C = 0, D = 2, E = 4, F = 5, G = 7, A = 9, Bb = 10;
        static readonly int[] Maj = { 0, 4, 7 }, Min = { 0, 3, 7 }, Dom7 = { 0, 4, 7, 10 }, Add9 = { 0, 4, 7, 14 }, Min7 = { 0, 3, 7, 10 };

        struct Chord
        {
            public int Root;
            public int[] Tones;
            public Chord(int root, int[] tones) { Root = root; Tones = tones; }
        }

        static Chord Ch(int root, int[] tones) => new Chord(root, tones);

        // Two chords per bar (first half, second half).
        static readonly Chord[][] Hook =
        {
            P(Ch(F, Add9)), P(Ch(D, Min7)), P(Ch(Bb, Add9)), P(Ch(C, Dom7)),
            P(Ch(F, Add9)), P(Ch(D, Min7)), P(Ch(Bb, Maj), Ch(C, Maj)), P(Ch(F, Maj), Ch(C, Dom7)),
        };
        static readonly Chord[][] Bridge =
        {
            P(Ch(Bb, Add9)), P(Ch(C, Maj)), P(Ch(A, Min7)), P(Ch(D, Min7)),
            P(Ch(G, Min7)), P(Ch(C, Dom7)), P(Ch(Bb, Maj)), P(Ch(C, Dom7)),
        };

        static Chord[] P(Chord a) => new[] { a, a };
        static Chord[] P(Chord a, Chord b) => new[] { a, b };

        // "note:eighths", 8 eighths per bar.
        const string HookMelody =
            "C5:1 F5:1 G5:1 A5:2 G5:1 A5:1 C6:1  D6:2 C6:1 A5:3 r:2  Bb5:1 A5:1 G5:1 F5:2 G5:1 A5:1 C6:1  G5:4 r:2 E5:1 G5:1 " +
            "C5:1 F5:1 G5:1 A5:2 G5:1 A5:1 C6:1  D6:2 F6:1 E6:3 D6:1 C6:1  D6:2 C6:1 Bb5:1 A5:2 G5:2  F5:6 r:2";
        const string BridgeMelody =
            "D6:3 C6:1 Bb5:2 A5:2  G5:3 A5:1 C6:4  C6:3 A5:1 E6:4  D6:4 A5:2 F5:2 " +
            "Bb5:3 A5:1 G5:2 D6:2  C6:3 Bb5:1 G5:4  F5:1 G5:1 A5:1 Bb5:1 C6:1 D6:1 E6:1 F6:1  G6:4 r:4";

        static int ParseNote(string s)
        {
            int pc = s[0] switch { 'C' => 0, 'D' => 2, 'E' => 4, 'F' => 5, 'G' => 7, 'A' => 9, 'B' => 11, _ => throw new FormatException(s) };
            int i = 1;
            if (s[i] == 'b') { pc--; i++; }
            return 12 * (s[i] - '0' + 1) + pc;
        }

        // ---------------- Synthesis ----------------

        const int SineSize = 1 << 13;
        static float[] sine;

        static float Sin(double cycles)
        {
            double f = (cycles - Math.Floor(cycles)) * SineSize;
            int i = (int)f;
            float a = sine[i & (SineSize - 1)], b = sine[(i + 1) & (SineSize - 1)];
            return a + (b - a) * (float)(f - i);
        }

        static double Hz(int midi) => 440.0 * Math.Pow(2.0, (midi - 69) / 12.0);

        sealed class Mix
        {
            public float[] L, R, Send;
            public int N;
            public bool Wrap;
            public Random Rng;
            uint seed = 0x9E3779B9u;

            public void Add(int frame, float s, float gl, float gr, float send)
            {
                if (Wrap)
                {
                    frame %= N;
                    if (frame < 0) frame += N;
                }
                else if (frame < 0 || frame >= N) return;
                L[frame] += s * gl;
                R[frame] += s * gr;
                Send[frame] += s * send;
            }

            /// <summary>White noise in -1..1 (xorshift: cheap, deterministic).</summary>
            public float Noise()
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                return (int)seed * (1f / 2147483648f);
            }

            public double Humanize(double seconds) => (Rng.NextDouble() - 0.5) * seconds;
        }

        static void Pan(float pan, out float l, out float r)
        {
            double a = (pan + 1f) * Math.PI / 4.0;
            l = (float)Math.Cos(a);
            r = (float)Math.Sin(a);
        }

        static float Decay(double perSecond) => (float)Math.Exp(-perSecond / SampleRate);

        /// <summary>Last 5 ms of a voice fade whatever is left, so nothing ends in a click.</summary>
        static float Tail(int i, int len) => Math.Min(1f, (len - i) / (0.005f * SampleRate));

        static float SoftSat(float x)
        {
            x = Math.Max(-1.5f, Math.Min(1.5f, x));
            return x - x * x * x * (4f / 27f);
        }

        /// <summary>Kick: a quick pitch drop into a round body, a soft (low-passed) beater click, a shorter tail than before.</summary>
        static void Kick(Mix m, double at, float vel)
        {
            vel *= 0.94f + 0.12f * (float)m.Rng.NextDouble();
            int start = (int)((at + m.Humanize(0.003)) * SampleRate), len = (int)(0.30 * SampleRate);
            double phase = 0.0;
            float sweep = 1f, env = 1f, click = 1f, clp = 0f;
            float ks = Decay(38.0), ke = Decay(10.5), kc = Decay(220.0);
            for (int i = 0; i < len; i++)
            {
                phase += (50.0 + 105.0 * sweep) / SampleRate;
                sweep *= ks;
                clp += (m.Noise() - clp) * 0.35f;
                float a = Math.Min(1f, i / (0.002f * SampleRate));
                float s = (SoftSat(1.25f * Sin(phase)) * env + clp * click * 0.35f) * a;
                env *= ke;
                click *= kc;
                m.Add(start + i, s * Tail(i, len) * vel * 0.34f, 0.71f, 0.71f, 0.02f);
            }
        }

        /// <summary>Snare: tuned body (a little different each hit) + wire noise without the very top, slightly shorter.</summary>
        static void Snare(Mix m, double at, float vel, float pan)
        {
            Pan(pan, out float gl, out float gr);
            vel *= 0.92f + 0.14f * (float)m.Rng.NextDouble();
            double tune = 0.97 + 0.06 * m.Rng.NextDouble();
            int start = (int)(at * SampleRate), len = (int)(0.22 * SampleRate);
            float body = 1f, noiseEnv = 1f, lp = 0f, top = 0f;
            float kb = Decay(26.0), kn = Decay(19.0);
            for (int i = 0; i < len; i++)
            {
                double t = i / (double)SampleRate;
                float n = m.Noise();
                lp += (n - lp) * 0.16f;
                top += ((n - lp) - top) * 0.7f; // wires band: no harsh top
                float a = Math.Min(1f, i / (0.0012f * SampleRate));
                float s = ((0.75f * Sin(188.0 * tune * t) + 0.3f * Sin(335.0 * tune * t)) * body * 0.7f + top * 1.15f * noiseEnv) * a;
                body *= kb;
                noiseEnv *= kn;
                m.Add(start + i, s * Tail(i, len) * vel * 0.30f, gl, gr, 0.22f);
            }
        }

        /// <summary>Hats: high-passed noise with the top softened and less metallic ring; every hit a little louder or softer.</summary>
        static void Hat(Mix m, double at, float vel, bool open, float pan)
        {
            Pan(pan, out float gl, out float gr);
            vel *= 0.85f + 0.3f * (float)m.Rng.NextDouble();
            int start = (int)(at * SampleRate), len = (int)((open ? 0.36 : 0.06) * SampleRate);
            float env = 1f, k = Decay(open ? 8.0 : (55.0 + 15.0 * m.Rng.NextDouble())), prev = 0f, prev2 = 0f, soft = 0f;
            for (int i = 0; i < len; i++)
            {
                double t = i / (double)SampleRate;
                float n = m.Noise();
                float hp = n - 2f * prev + prev2; // second difference: steep high pass
                prev2 = prev;
                prev = n;
                soft += (hp - soft) * 0.78f;
                float metal = 0.12f * (Sin(6230.0 * t) + Sin(8410.0 * t));
                float a = Math.Min(1f, i / (0.0008f * SampleRate));
                m.Add(start + i, (soft * 0.6f + metal) * env * a * Tail(i, len) * vel * 0.085f, gl, gr, 0.12f);
                env *= k;
            }
        }

        static void Crash(Mix m, double at, float vel, double seconds)
        {
            int start = (int)(at * SampleRate), len = (int)(seconds * SampleRate);
            float env = 1f, k = Decay(2.0 / seconds * 2.4), shine = 1f, ks = Decay(7.0);
            float pl = 0f, pr = 0f, lpl = 0f, lpr = 0f;
            for (int i = 0; i < len; i++)
            {
                double t = i / (double)SampleRate;
                float nl = m.Noise(), nr = m.Noise();
                float hl = nl - pl, hr = nr - pr;
                pl = nl;
                pr = nr;
                lpl += (hl - lpl) * 0.55f; // tame the very top
                lpr += (hr - lpr) * 0.55f;
                float metal = 0.22f * shine * (Sin(3120.0 * t) + Sin(4370.0 * t) + 0.7f * Sin(5890.0 * t) + 0.5f * Sin(2470.0 * t));
                float a = Math.Min(1f, i / (0.0012f * SampleRate)) * env * Tail(i, len) * vel * 0.16f;
                int f = start + i;
                m.Add(f, (lpl + metal) * a, 1f, 0f, 0.25f);
                m.Add(f, (lpr + metal) * a, 0f, 1f, 0.25f);
                env *= k;
                shine *= ks;
            }
        }

        /// <summary>Plucky synth bass: a few saw harmonics, the upper ones fade fast (they carry it on small speakers).</summary>
        static void Bass(Mix m, double at, double dur, int midi, float vel)
        {
            double f = Hz(midi);
            vel *= 0.94f + 0.1f * (float)m.Rng.NextDouble();
            int start = (int)((at + 0.004 + m.Humanize(0.004)) * SampleRate), len = (int)((dur + 0.05) * SampleRate);
            float env = 1f, ke = Decay(1.1), bright = 1f, kb = Decay(6.0);
            for (int i = 0; i < len; i++)
            {
                double ph = f * i / SampleRate;
                float hi = 0.35f + 0.65f * bright;
                // Fuller: a steadier 2nd harmonic and a little saturation glue; the upper harmonics still carry it on small speakers.
                float s = Sin(ph) + 0.55f * Sin(2.0 * ph) * (0.7f + 0.3f * bright) + 0.3f * hi * Sin(3.0 * ph)
                          + 0.22f * hi * Sin(4.0 * ph) + 0.16f * hi * bright * Sin(5.0 * ph) + 0.1f * bright * Sin(6.0 * ph);
                s = SoftSat(0.75f * s) * 1.33f;
                double t = i / (double)SampleRate;
                float a = Math.Min(1f, i / (0.003f * SampleRate)) * (t > dur ? (float)Math.Exp(-(t - dur) * 32.0) : 1f);
                m.Add(start + i, s * env * a * Tail(i, len) * vel * 0.12f, 0.71f, 0.71f, 0.04f);
                env *= ke;
                bright *= kb;
            }
        }

        /// <summary>
        /// Brass: two detuned saw voices whose brightness opens with the attack (a little "blat"), a pitch scoop up into the note.
        /// <paramref name="swell"/> &gt; 0 = a slow crescendo over that many seconds (fill), else a punchy stab.
        /// </summary>
        static void Brass(Mix m, double at, double dur, int midi, float vel, float pan, double swell = 0.0)
        {
            double f0 = Hz(midi);
            Pan(pan, out float gl, out float gr);
            int start = (int)(at * SampleRate), len = (int)((dur + 0.12) * SampleRate);
            int harmonics = Math.Max(2, Math.Min(10, (int)(6500.0 / f0)));
            var w = new float[harmonics + 1];
            double ph1 = 0.0, ph2 = 0.0;
            for (int i = 0; i < len; i++)
            {
                double t = i / (double)SampleRate;
                if ((i & 31) == 0)
                {
                    double c = swell > 0.0 ? 1.15 - 0.7 * Math.Min(1.0, t / swell) : 0.42 + 0.85 * Math.Exp(-t * 45.0) + 0.24 * (1.0 - Math.Exp(-t * 5.0));
                    for (int k = 1; k <= harmonics; k++) w[k] = (float)(Math.Exp(-(k - 1) * c) / Math.Pow(k, 0.55));
                }
                double scoop = swell > 0.0 ? 1.0 : 1.0 - 0.018 * Math.Exp(-t * 32.0);
                ph1 += f0 * scoop * 1.0035 / SampleRate;
                ph2 += f0 * scoop * 0.9965 / SampleRate;
                float s = 0f;
                for (int k = 1; k <= harmonics; k++) s += w[k] * (Sin(ph1 * k) + Sin(ph2 * k));
                double env;
                if (swell > 0.0) env = Math.Pow(Math.Min(1.0, t / swell), 2.2);
                else env = Math.Min(1.0, t / 0.010) * (0.72 + 0.28 * Math.Exp(-t * 7.0));
                if (t > dur) env *= Math.Exp(-(t - dur) * 30.0);
                m.Add(start + i, s * (float)env * Tail(i, len) * vel * 0.045f, gl, gr, 0.24f);
            }
        }

        /// <summary>
        /// Square-ish lead, same tone family as before but layered: two voices 6 cents apart, slightly left / right of
        /// <paramref name="pan"/>; the upper harmonics open on the attack and settle (a gentle filter envelope), vibrato only on
        /// long notes and only after they have sounded a moment.
        /// </summary>
        static void Lead(Mix m, double at, double dur, int midi, float vel, float pan)
        {
            double f0 = Hz(midi);
            bool longNote = dur > 0.3;
            for (int voice = 0; voice < 2; voice++)
            {
                Pan(Math.Max(-1f, Math.Min(1f, pan + (voice == 0 ? -0.14f : 0.14f))), out float gl, out float gr);
                double detune = voice == 0 ? 0.99654 : 1.00347;
                int start = (int)((at + voice * 0.0015) * SampleRate), len = (int)((dur + 0.1) * SampleRate);
                double ph = voice * 0.37, vibPhase = voice * 0.9;
                for (int i = 0; i < len; i++)
                {
                    double t = i / (double)SampleRate;
                    double vibDepth = longNote ? 0.0045 * Math.Min(1.0, Math.Max(0.0, (t - 0.22) / 0.3)) : 0.0;
                    ph += f0 * detune * (1.0 + vibDepth * Sin(5.4 * t + vibPhase)) / SampleRate;
                    float bright = 0.8f + 0.2f * (float)Math.Exp(-t * 6.0);
                    float s = Sin(ph) + 0.2f * Sin(2.0 * ph) + 0.27f * bright * Sin(3.0 * ph) + 0.14f * bright * Sin(5.0 * ph);
                    if (f0 < 900.0) s += 0.08f * bright * Sin(7.0 * ph);
                    double env = Math.Min(1.0, t / 0.009) * (0.8 + 0.2 * Math.Exp(-t * 9.0));
                    if (t > dur) env *= Math.Exp(-(t - dur) * 38.0);
                    m.Add(start + i, s * (float)env * Tail(i, len) * vel * 0.062f, gl, gr, 0.28f);
                }
            }
        }

        static readonly int[] FScale = { 5, 7, 9, 10, 0, 2, 4 };

        /// <summary>The diatonic (F major) note <paramref name="steps"/> scale steps below <paramref name="midi"/>.</summary>
        static int ScaleBelow(int midi, int steps)
        {
            int pc = ((midi % 12) + 12) % 12, idx = Array.IndexOf(FScale, pc);
            if (idx < 0) return midi - 3;
            int n = midi;
            for (int s = 0; s < steps; s++)
            {
                int cur = FScale[(idx - s + 70) % 7], below = FScale[(idx - s - 1 + 70) % 7];
                n -= ((cur - below) + 12) % 12;
            }
            return n;
        }

        static void Bell(Mix m, double at, int midi, float vel, float pan)
        {
            double f = Hz(midi);
            Pan(pan, out float gl, out float gr);
            int start = (int)(at * SampleRate), len = (int)(1.1 * SampleRate);
            float e1 = 1f, e2 = 1f, k1 = Decay(4.0), k2 = Decay(14.0);
            for (int i = 0; i < len; i++)
            {
                double ph = f * i / SampleRate;
                float a = Math.Min(1f, i / (0.0015f * SampleRate));
                float s = (Sin(ph) * e1 + 0.32f * Sin(2.76 * ph) * e2 + 0.1f * Math.Min(1f, (float)(1500.0 / f)) * Sin(5.4 * ph) * e2 * e2) * a;
                m.Add(start + i, s * Tail(i, len) * vel * 0.11f, gl, gr, 0.40f);
                e1 *= k1;
                e2 *= k2;
            }
        }

        /// <summary>Soft saw pad, slow attack (intro).</summary>
        static void Pad(Mix m, double at, double dur, int midi, float vel, float pan)
        {
            double f = Hz(midi);
            Pan(pan, out float gl, out float gr);
            int start = (int)(at * SampleRate), len = (int)((dur + 0.6) * SampleRate);
            for (int i = 0; i < len; i++)
            {
                double t = i / (double)SampleRate;
                // Warmer: softer upper harmonics, a slow chorus drift between the two voices.
                double drift = 0.0015 * Math.Sin(0.31 * t + midi);
                double p1 = f * (1.004 + drift) * t, p2 = f * (0.996 - drift) * t;
                float s = Sin(p1) + Sin(p2) + 0.32f * (Sin(2.0 * p1) + Sin(2.0 * p2)) + 0.14f * (Sin(3.0 * p1) + Sin(3.0 * p2)) + 0.05f * Sin(4.0 * p1);
                double env = Math.Min(1.0, t / 0.35);
                if (t > dur) env *= Math.Exp(-(t - dur) * 7.0);
                m.Add(start + i, s * (float)env * Tail(i, len) * vel * 0.030f, gl, gr, 0.45f);
            }
        }

        /// <summary>Woodblock tick (high) / tock (low): the clock that waits with the player.</summary>
        static void Tick(Mix m, double at, bool high, float vel)
        {
            double f = high ? 1720.0 : 1260.0;
            Pan(high ? 0.3f : -0.3f, out float gl, out float gr);
            int start = (int)(at * SampleRate), len = (int)(0.07 * SampleRate);
            float e = 1f, k = Decay(70.0), e2 = 1f, k2 = Decay(160.0);
            for (int i = 0; i < len; i++)
            {
                double ph = f * i / SampleRate;
                float a = Math.Min(1f, i / (0.0006f * SampleRate));
                float s = (Sin(ph) * e + 0.4f * Sin(2.43 * ph) * e2) * a;
                m.Add(start + i, s * Tail(i, len) * vel * 0.12f, gl, gr, 0.15f);
                e *= k;
                e2 *= k2;
            }
        }

        /// <summary>Noise through a rising band (state-variable filter) plus a rising tone, growing to the end.</summary>
        static void Riser(Mix m, double at, double seconds, float vel)
        {
            int start = (int)(at * SampleRate), len = (int)(seconds * SampleRate);
            float low = 0f, band = 0f;
            double ph = 0.0;
            for (int i = 0; i < len; i++)
            {
                double u = i / (double)len;
                double cutoff = 300.0 * Math.Pow(30.0, u);
                float fc = (float)(2.0 * Math.Sin(Math.PI * Math.Min(cutoff, SampleRate * 0.2) / SampleRate));
                float n = m.Noise();
                low += fc * band;
                float high = n - low - 0.6f * band;
                band += fc * high;
                ph += 180.0 * Math.Pow(9.0, u) / SampleRate;
                float s = band * 0.9f + 0.35f * Sin(ph);
                float env = (float)(u * u) * Math.Min(1f, (len - i) / (0.012f * SampleRate));
                m.Add(start + i, s * env * vel * 0.20f, 0.71f, 0.71f, 0.3f);
            }
        }

        static void Boom(Mix m, double at, float vel)
        {
            int start = (int)(at * SampleRate), len = (int)(1.7 * SampleRate);
            double phase = 0.0;
            float sweep = 1f, ks = Decay(5.0), env = 1f, ke = Decay(2.6);
            for (int i = 0; i < len; i++)
            {
                phase += (36.0 + 34.0 * sweep) / SampleRate;
                sweep *= ks;
                float a = Math.Min(1f, i / (0.002f * SampleRate));
                m.Add(start + i, SoftSat(1.4f * Sin(phase)) * env * a * Tail(i, len) * vel * 0.28f, 0.71f, 0.71f, 0.05f);
                env *= ke;
            }
        }

        static int InRange(int pitchClass, int low) => low + (((pitchClass - low) % 12) + 12) % 12;

        static void Stab(Mix m, Chord c, double at, double dur, float vel)
        {
            for (int i = 0; i < c.Tones.Length; i++)
            {
                int note = InRange(c.Root + c.Tones[i], 55);
                Brass(m, at + i * 0.004 + m.Humanize(0.004), dur, note, vel * (i == 0 ? 1f : 0.82f) * (0.93f + 0.1f * (float)m.Rng.NextDouble()), (i - 1.5f) * 0.3f);
            }
        }

        // ---------------- Parts ----------------

        static void Melody(Mix m, string melody, int firstBar, bool brass, float vel)
        {
            int pos = 0;
            foreach (string token in melody.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = token.IndexOf(':');
                int eighths = int.Parse(token.Substring(colon + 1));
                string name = token.Substring(0, colon);
                if (name != "r")
                {
                    int note = ParseNote(name);
                    double at = firstBar * Bar + pos * Beat * 0.5 + m.Humanize(0.006);
                    double dur = eighths * Beat * 0.5 * (eighths == 1 ? 0.78 : 0.9);
                    float v = vel * (pos % 8 == 0 ? 1f : pos % 2 == 0 ? 0.92f : 0.86f);
                    if (brass)
                    {
                        Brass(m, at, dur, note - 12, v * 1.25f, -0.05f);
                        Lead(m, at, dur, note, v * 0.35f, 0.15f);
                    }
                    else
                    {
                        Lead(m, at, dur, note, v, 0f);
                        Bell(m, at, note + 12, v * 0.24f, 0.25f);
                        // Second time round (hook bars 5-8): a soft harmony a diatonic third below, on the other side.
                        if (pos >= 32) Lead(m, at + 0.008, dur, ScaleBelow(note, 2), v * 0.36f, -0.35f);
                    }
                }
                pos += eighths;
            }
            if (pos != 64) throw new InvalidOperationException($"Melody is {pos} eighths, expected 64");
        }

        static void RenderMain(Mix m)
        {
            Melody(m, HookMelody, 0, false, 1f);
            Melody(m, BridgeMelody, 8, true, 0.95f);
            for (int b = 0; b < MainBars; b++)
            {
                bool bridge = b >= 8;
                Chord[] bar = bridge ? Bridge[b - 8] : Hook[b];
                double t0 = b * Bar;
                bool last = b == MainBars - 1;

                // Pad underneath (body between the stabs).
                for (int h = 0; h < 2; h++)
                {
                    Chord c = bar[h];
                    if (h == 1 && c.Root == bar[0].Root) continue;
                    double len = (h == 0 && bar[1].Root == bar[0].Root) ? Bar : Bar * 0.5;
                    for (int i = 0; i < c.Tones.Length; i++)
                        Pad(m, t0 + h * Bar * 0.5, len * 0.95, InRange(c.Root + c.Tones[i], 57), bridge ? 0.85f : 0.6f, (i - 1.5f) * 0.3f);
                }

                // Brass stabs: hook on the "and" of 2 and on 4; bridge one long hit on 1 (the melody is on brass there).
                if (!bridge)
                {
                    Stab(m, bar[0], t0 + Beat * 1.5, 0.13, 0.85f);
                    Stab(m, bar[1], t0 + Beat * 3.0, 0.16, 0.95f);
                }
                else if (!last) Stab(m, bar[0], t0, 0.5, 0.55f);

                // Bass: driving eighths with octave pops.
                int[] pattern = bridge ? new[] { 0, 12, 0, 12, 0, 12, 0, 12 } : new[] { 0, 0, 12, 0, 0, 0, 12, 7 };
                for (int e = 0; e < 8; e++)
                {
                    if (last && e >= 4 && e != 7) continue;
                    Chord c = e < 4 ? bar[0] : bar[1];
                    int note = InRange(c.Root, 33) + pattern[e];
                    Bass(m, t0 + e * Beat * 0.5, Beat * 0.5 * 0.8, note, e % 2 == 0 ? 1f : 0.82f);
                }

                // Drums.
                if (b == 0 || b == 8) Crash(m, t0, b == 0 ? 0.55f : 0.8f, 2.0);
                Kick(m, t0, 1f);
                if (!last) Kick(m, t0 + Beat * 2, 0.95f);
                if (!bridge) Kick(m, t0 + Beat * 1.5, 0.7f);
                if (b % 2 == 1 && !last) Kick(m, t0 + Beat * 3.5, 0.75f);
                Snare(m, t0 + Beat + m.Humanize(0.003), 1f, -0.1f);
                if (!last) Snare(m, t0 + Beat * 3 + m.Humanize(0.003), 1f, -0.1f);
                if (bridge && !last) Snare(m, t0 + Beat * 2.75, 0.25f, -0.1f);
                if (last)
                {
                    // Snare fill on beats 3-4 back into the hook, with a pickup kick.
                    for (int s = 0; s < 8; s++) Snare(m, t0 + Beat * 2 + s * Beat * 0.25, 0.45f + 0.55f * s / 7f, -0.25f + 0.07f * s);
                    Kick(m, t0 + Beat * 2, 0.9f);
                    Kick(m, t0 + Beat * 3, 0.9f);
                }
                int steps = bridge ? 16 : 8;
                for (int s = 0; s < steps; s++)
                {
                    double at = t0 + s * Bar / steps;
                    if (last && at >= t0 + Beat * 2) break;
                    bool openHat = !bridge && s == 7;
                    float v = bridge ? (s % 4 == 2 ? 0.85f : s % 2 == 0 ? 0.6f : 0.4f) : (s % 2 == 1 ? 0.85f : 0.55f);
                    Hat(m, at + m.Humanize(0.002), v, openHat, 0.32f);
                }

                // Bell sparkle in the second half of the hook: chord tones on the off-beats.
                if (!bridge && b >= 4)
                    for (int e = 1; e < 8; e += 2)
                    {
                        Chord c = e < 4 ? bar[0] : bar[1];
                        Bell(m, t0 + e * Beat * 0.5, InRange(c.Root + c.Tones[(e / 2) % c.Tones.Length], 84), 0.3f, -0.35f);
                    }
            }
        }

        static void RenderIntroBase(Mix m)
        {
            Chord[] chords = { Ch(F, Add9), Ch(Bb, Add9) };
            for (int b = 0; b < IntroBars; b++)
            {
                double t0 = b * Bar;
                Chord c = chords[b];
                for (int i = 0; i < c.Tones.Length; i++) Pad(m, t0, Bar * 0.97, InRange(c.Root + c.Tones[i], 57), 0.8f, (i - 1.5f) * 0.35f);
                Bass(m, t0, Bar * 0.5, InRange(F, 29), 0.55f);       // F pedal
                Bass(m, t0 + Beat * 2, Bar * 0.4, InRange(F, 29), 0.45f);
                for (int e = 0; e < 8; e++)
                {
                    Tick(m, t0 + e * Beat * 0.5, e % 2 == 0, e % 4 == 0 ? 1f : 0.75f);
                    Bass(m, t0 + e * Beat * 0.5, Beat * 0.2, InRange(F, 41), 0.3f); // muted pulse an octave up
                }
                Kick(m, t0, 0.7f);
                Kick(m, t0 + Beat * 2, 0.6f);
            }
            // Teaser: the hook's first four notes on the bell at the end of the loop.
            string[] teaser = { "C5", "F5", "G5", "A5" };
            for (int i = 0; i < 4; i++) Bell(m, Bar + Beat * 2 + i * Beat * 0.5, ParseNote(teaser[i]), 0.85f, 0.2f);
        }

        static void RenderIntroBuild(Mix m)
        {
            for (int b = 0; b < IntroBars; b++)
            {
                double t0 = b * Bar;
                for (int q = 0; q < 4; q++) Snare(m, t0 + q * Beat, q % 2 == 1 ? 0.75f : 0.5f, -0.15f);
                if (b == 1)
                    for (int q = 0; q < 4; q++) Snare(m, t0 + q * Beat + Beat * 0.5, 0.35f, -0.15f);
                for (int s = 0; s < 16; s++) Hat(m, t0 + s * Bar / 16, s % 2 == 0 ? 0.6f : 0.35f, false, 0.35f);
                // Low brass pickup on the last eighth: points forward to the next bar.
                Stab(m, b == 0 ? Ch(C, Maj) : Ch(C, Dom7), t0 + Beat * 3.5, 0.15, 0.45f);
            }
        }

        static void RenderFill(Mix m)
        {
            // Time 0 = FillSeconds before the drop.
            for (int s = 0; s < 8; s++)
                Snare(m, s * Beat * 0.25, 0.35f + 0.65f * s / 7f, -0.3f + 0.08f * s);
            Kick(m, 0.0, 0.8f);
            Kick(m, Beat, 0.9f);
            Riser(m, 0.0, FillSeconds, 1f);
            Chord swell = Ch(C, Dom7);
            for (int i = 0; i < swell.Tones.Length; i++)
                Brass(m, 0.0, FillSeconds - 0.01, InRange(C + swell.Tones[i], 55), 0.8f, (i - 1.5f) * 0.3f, FillSeconds * 0.95);
        }

        static void RenderHit(Mix m)
        {
            Crash(m, 0.0, 1f, 3.0);
            Boom(m, 0.0, 1f);
            Kick(m, 0.0, 1f);
            int[] stab = { 53, 57, 60, 65, 69, 72 }; // F3 A3 C4 F4 A4 C5
            for (int i = 0; i < stab.Length; i++) Brass(m, i * 0.003, 0.42, stab[i], 1f, (i - 2.5f) * 0.18f);
            int[] sparkle = { 89, 93, 96, 101 };     // F6 A6 C7 F7
            for (int i = 0; i < sparkle.Length; i++) Bell(m, 0.05 + i * 0.045, sparkle[i], 0.7f, -0.4f + 0.27f * i);
        }

        /// <summary>
        /// Short stereo plate: the send is smeared by four input all-passes (dense, no flutter), low-passed, pre-delayed 12 ms,
        /// then damped combs and two output all-passes per side. Loops warm it up on the end so it wraps.
        /// </summary>
        static void Reverb(Mix m)
        {
            int[] combs = { 1009, 1163, 1327, 1471 }, passes = { 347, 113 }, diffuse = { 142, 107, 379, 277 };
            int pre = (int)(0.012 * SampleRate);
            for (int ch = 0; ch < 2; ch++)
            {
                float[] target = ch == 0 ? m.L : m.R;
                int spread = ch * 23;
                var buf = new float[combs.Length][];
                var idx = new int[combs.Length];
                var damp = new float[combs.Length];
                for (int c = 0; c < combs.Length; c++) buf[c] = new float[combs[c] + spread];
                var apBuf = new float[passes.Length][];
                var apIdx = new int[passes.Length];
                for (int p = 0; p < passes.Length; p++) apBuf[p] = new float[passes[p] + spread];
                var dfBuf = new float[diffuse.Length][];
                var dfIdx = new int[diffuse.Length];
                for (int p = 0; p < diffuse.Length; p++) dfBuf[p] = new float[diffuse[p] + ch * 11];
                float inLp = 0f;

                int warm = m.Wrap ? Math.Min(m.N, 3 * SampleRate) : 0;
                for (int n = -warm; n < m.N; n++)
                {
                    int j = n - pre;
                    float raw;
                    if (m.Wrap) { j %= m.N; if (j < 0) j += m.N; raw = m.Send[j]; }
                    else raw = j >= 0 ? m.Send[j] : 0f;
                    inLp += (raw - inLp) * 0.45f;   // a plate's top is soft
                    float input = inLp * 0.2f, wet = 0f;
                    for (int p = 0; p < diffuse.Length; p++)
                    {
                        float[] b = dfBuf[p];
                        int k = dfIdx[p];
                        float o = b[k];
                        b[k] = input + o * 0.5f;
                        input = o - input * 0.5f;
                        dfIdx[p] = k + 1 == b.Length ? 0 : k + 1;
                    }
                    for (int c = 0; c < combs.Length; c++)
                    {
                        float[] b = buf[c];
                        int k = idx[c];
                        float o = b[k];
                        damp[c] += (o - damp[c]) * 0.5f;
                        b[k] = input + damp[c] * 0.74f;
                        idx[c] = k + 1 == b.Length ? 0 : k + 1;
                        wet += o;
                    }
                    for (int p = 0; p < passes.Length; p++)
                    {
                        float[] b = apBuf[p];
                        int k = apIdx[p];
                        float o = b[k];
                        b[k] = wet + o * 0.5f;
                        wet = o - wet * 0.5f;
                        apIdx[p] = k + 1 == b.Length ? 0 : k + 1;
                    }
                    if (n >= 0) target[n] += wet * 0.5f;
                }
            }
        }

        /// <summary>
        /// Master tone: a gentle dip around 3 kHz (the "shrill" band of the square lead / hats on laptop speakers) and a soft top
        /// above ~11 kHz. Linear filters; loops run them twice so the state wraps.
        /// </summary>
        static void Tone(Mix m)
        {
            float f = (float)(2.0 * Math.Sin(Math.PI * 3000.0 / SampleRate)), q = 1f / 0.9f;
            float lpA = 1f - (float)Math.Exp(-2.0 * Math.PI * 13000.0 / SampleRate);
            for (int ch = 0; ch < 2; ch++)
            {
                float[] x = ch == 0 ? m.L : m.R;
                float low = 0f, band = 0f, lp = 0f;
                for (int pass = m.Wrap ? 0 : 1; pass < 2; pass++)
                    for (int i = 0; i < m.N; i++)
                    {
                        float v = x[i];
                        low += f * band;
                        float high = v - low - q * band;
                        band += f * high;
                        float y = v - 0.12f * band;
                        lp += lpA * (y - lp);
                        if (pass == 1) x[i] = lp;
                    }
            }
        }

        static void EnsureTables()
        {
            if (sine != null) return;
            var table = new float[SineSize];
            for (int i = 0; i < SineSize; i++) table[i] = (float)Math.Sin(2.0 * Math.PI * i / SineSize);
            sine = table;
        }

        /// <summary>One part as interleaved stereo floats (gain applied, soft-limited). Safe on any thread.</summary>
        public static float[] Render(Part part, float gain = MasterGain)
        {
            EnsureTables();
            int n = Frames(part);
            var m = new Mix { N = n, Wrap = Loops(part), L = new float[n], R = new float[n], Send = new float[n], Rng = new Random(4711 + (int)part * 97) };
            switch (part)
            {
                case Part.IntroBase: RenderIntroBase(m); break;
                case Part.IntroBuild: RenderIntroBuild(m); break;
                case Part.Fill: RenderFill(m); break;
                case Part.Hit: RenderHit(m); break;
                default: RenderMain(m); break;
            }
            Reverb(m);
            m.Send = null;

            if (m.Wrap)
            {
                // DC off (periodic-safe for loops).
                double meanL = 0, meanR = 0;
                for (int i = 0; i < n; i++) { meanL += m.L[i]; meanR += m.R[i]; }
                meanL /= n;
                meanR /= n;
                for (int i = 0; i < n; i++) { m.L[i] -= (float)meanL; m.R[i] -= (float)meanR; }
            }
            Tone(m);
            var pcm = new float[n * 2];
            for (int i = 0; i < n; i++)
            {
                pcm[i * 2] = Limit(m.L[i] * gain);
                pcm[i * 2 + 1] = Limit(m.R[i] * gain);
            }
            return pcm;
        }

        /// <summary>Memoryless soft knee (keeps loops periodic).</summary>
        static float Limit(float x)
        {
            const float knee = 0.55f;
            float a = Math.Abs(x);
            if (a <= knee) return x;
            float over = (a - knee) / (PeakLimit - knee);
            a = knee + (PeakLimit - knee) * (1f - (float)Math.Exp(-over));
            return x < 0f ? -a : a;
        }
    }
}
