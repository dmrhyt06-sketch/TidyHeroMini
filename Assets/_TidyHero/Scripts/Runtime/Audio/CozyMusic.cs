using System;

namespace TidyHero.Audio
{
    /// <summary>
    /// The background track, composed and synthesized in code: F major (lydian colour in section C), 84 BPM,
    /// 48 bars = 137 s, form A A' B A'' C A'''. Felt piano melody, Rhodes-style chords, kalimba, warm bass, brushes.
    /// Pure managed code without Unity calls, so <see cref="Render"/> runs on a worker thread. Note tails and the
    /// reverb wrap around the end of the buffer, which makes the loop exactly periodic.
    /// </summary>
    public static class CozyMusic
    {
        public const int SampleRate = 32000;
        public const int Bpm = 84;
        public const int Bars = 48;
        const float TargetRms = 0.10f, PeakLimit = 0.78f;

        public static int FrameCount => (int)Math.Round(Bars * 4 * 60.0 / Bpm * SampleRate);

        // ---------------- Score ----------------

        struct Chord
        {
            public int Root, Bass;
            public int[] Tones;
            public Chord(int root, int bass, params int[] tones) { Root = root; Bass = bass; Tones = tones; }
        }

        const int C = 0, D = 2, Eb = 3, E = 4, F = 5, G = 7, A = 9, Bb = 10;
        static readonly int[] Maj7 = { 0, 4, 7, 11 }, Maj9 = { 4, 7, 11, 14 }, Min7 = { 0, 3, 7, 10 }, Min9 = { 3, 7, 10, 14 },
                              Dom9 = { 4, 7, 10, 14 }, Sus = { 0, 5, 7, 10 }, Lyd = { 4, 6, 7, 11 }, Triad = { 0, 4, 7, 14 };

        static Chord Ch(int root, int[] tones, int bass = -1) => new Chord(root, bass < 0 ? root : bass, tones);

        // Two chords per bar (first half, second half).
        static readonly Chord[][] SectionA =
        {
            Pair(Ch(F, Maj9)), Pair(Ch(A, Min7)), Pair(Ch(Bb, Maj7)), Pair(Ch(C, Sus), Ch(C, Dom9)),
            Pair(Ch(F, Maj9)), Pair(Ch(D, Min9)), Pair(Ch(G, Min7), Ch(C, Dom9)), Pair(Ch(F, Maj7), Ch(C, Sus)),
        };
        static readonly Chord[][] SectionB =
        {
            Pair(Ch(Bb, Maj7)), Pair(Ch(C, Triad, Bb)), Pair(Ch(A, Min7)), Pair(Ch(D, Min9)),
            Pair(Ch(G, Min7)), Pair(Ch(Eb, Maj7)), Pair(Ch(Bb, Maj7)), Pair(Ch(C, Sus), Ch(C, Dom9)),
        };
        static readonly Chord[][] SectionC =
        {
            Pair(Ch(F, Lyd)), Pair(Ch(G, Triad, F)), Pair(Ch(F, Lyd)), Pair(Ch(G, Triad, F)),
            Pair(Ch(D, Min9)), Pair(Ch(Bb, Maj7)), Pair(Ch(G, Min7)), Pair(Ch(C, Sus), Ch(C, Dom9)),
        };

        static Chord[] Pair(Chord a) => new[] { a, a };
        static Chord[] Pair(Chord a, Chord b) => new[] { a, b };

        // Melodies: "note:eighths" ("r" = rest), 8 eighths per bar, 8 bars each.
        const string ThemeHead = "r:2 C5:2 F5:1 G5:1 A5:2  G5:3 E5:1 C5:4  r:2 D5:2 F5:1 G5:1 A5:2  G5:3 F5:1 G5:4 ";
        const string ThemeA = ThemeHead + "r:2 C5:2 F5:1 G5:1 A5:2  C6:3 A5:1 F5:4  G5:2 A5:1 Bb5:1 A5:2 G5:2  F5:6 r:2";
        const string ThemeA2 = ThemeHead + "r:2 A5:2 C6:1 D6:1 E6:2  F6:3 D6:1 A5:4  Bb5:2 C6:1 D6:1 C6:2 Bb5:2  A5:4 G5:2 r:2";
        const string ThemeA3 = "r:2 F5:2 A5:1 C6:1 E6:2  D6:3 C6:1 A5:4  r:2 F5:2 Bb5:1 C6:1 D6:2  C6:3 Bb5:1 G5:4 " +
                               "r:2 C6:2 D6:1 E6:1 F6:2  E6:3 D6:1 A5:4  Bb5:2 D6:1 C6:1 Bb5:2 G5:2  A5:6 r:2";
        const string ThemeEnd = ThemeHead + "r:2 C5:2 F5:1 G5:1 A5:2  C6:3 A5:1 F5:4  G5:2 Bb5:1 A5:1 G5:2 E5:2  F5:4 r:1 C5:1 D5:1 E5:1";
        const string ThemeB = "D6:4 C6:2 Bb5:2  C6:4 G5:4  A5:2 C6:2 E6:2 D6:2  C6:4 A5:4 " +
                              "Bb5:2 D6:2 F6:2 E6:1 D6:1  Eb6:3 D6:1 Bb5:4  D6:2 C6:2 Bb5:2 A5:2  G5:6 r:2";
        const string ThemeC = "A5:2 B5:2 C6:4  B5:2 D6:2 G5:4  A5:2 B5:2 E6:4  D6:4 B5:2 G5:2 " +
                              "A5:4 F5:4  D6:4 F6:4  E6:2 D6:2 C6:2 Bb5:2  A5:2 G5:6";

        enum Lead { Piano, Kalimba }

        struct Section
        {
            public Chord[][] Chords;
            public string Melody;
            public Lead Lead;
            public float MelodyLevel, CompLevel, ArpLevel, DrumLevel;
            public bool WalkingBass;
        }

        static Section[] Form() => new[]
        {
            new Section { Chords = SectionA, Melody = ThemeA,   Lead = Lead.Piano,   MelodyLevel = 0.85f, CompLevel = 0.8f,  ArpLevel = 0f,    DrumLevel = 0.55f },
            new Section { Chords = SectionA, Melody = ThemeA2,  Lead = Lead.Piano,   MelodyLevel = 0.9f,  CompLevel = 0.9f,  ArpLevel = 0.55f, DrumLevel = 0.8f },
            new Section { Chords = SectionB, Melody = ThemeB,   Lead = Lead.Piano,   MelodyLevel = 0.85f, CompLevel = 1f,    ArpLevel = 0.3f,  DrumLevel = 0.9f, WalkingBass = true },
            new Section { Chords = SectionA, Melody = ThemeA3,  Lead = Lead.Piano,   MelodyLevel = 0.95f, CompLevel = 1f,    ArpLevel = 0.7f,  DrumLevel = 1f,   WalkingBass = true },
            new Section { Chords = SectionC, Melody = ThemeC,   Lead = Lead.Kalimba, MelodyLevel = 1f,    CompLevel = 0.6f,  ArpLevel = 0f,    DrumLevel = 0.2f },
            new Section { Chords = SectionA, Melody = ThemeEnd, Lead = Lead.Piano,   MelodyLevel = 0.85f, CompLevel = 0.85f, ArpLevel = 0.4f,  DrumLevel = 0.7f },
        };

        static int ParseNote(string s)
        {
            int pc = s[0] switch { 'C' => 0, 'D' => 2, 'E' => 4, 'F' => 5, 'G' => 7, 'A' => 9, 'B' => 11, _ => throw new FormatException(s) };
            int i = 1;
            if (s[i] == 'b') { pc--; i++; }
            return 12 * (s[i] - '0' + 1) + pc;
        }

        // ---------------- Rendering ----------------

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
            public Random Rng = new Random(8417);
            public double Beat = 60.0 / Bpm;

            public void Add(int frame, float s, float gainL, float gainR, float send)
            {
                int i = frame % N;
                if (i < 0) i += N;
                L[i] += s * gainL;
                R[i] += s * gainR;
                Send[i] += s * send;
            }

            public double Humanize(double seconds) => (Rng.NextDouble() - 0.5) * seconds;
        }

        static void Pan(float pan, out float l, out float r)
        {
            double a = (pan + 1f) * Math.PI / 4.0;
            l = (float)Math.Cos(a);
            r = (float)Math.Sin(a);
        }

        /// <summary>Felt piano: soft hammer, a few partials that die away from the top.</summary>
        static void Piano(Mix m, double at, double dur, int midi, float vel, float pan)
        {
            double f = Hz(midi);
            Pan(pan, out float gl, out float gr);
            int start = (int)(at * SampleRate), len = (int)((Math.Min(dur, 2.4) + 0.9) * SampleRate);
            double release = Math.Min(dur, 2.4);
            for (int i = 0; i < len; i++)
            {
                double t = i / (double)SampleRate;
                double env = Math.Min(1.0, t / 0.007) * (t > release ? Math.Exp(-(t - release) * 7.0) : 1.0);
                float s = (float)(Sin(f * t) * Math.Exp(-t * 1.5)
                                  + 0.34 * Sin(2.001 * f * t) * Math.Exp(-t * 3.0)
                                  + 0.12 * Sin(3.004 * f * t) * Math.Exp(-t * 5.5)
                                  + 0.04 * Sin(4.008 * f * t) * Math.Exp(-t * 9.0));
                m.Add(start + i, s * (float)env * Tail(i, len) * vel * 0.25f, gl, gr, 0.34f);
            }
        }

        /// <summary>Electric-piano chord tone: gentle phase modulation that fades, a slow tremolo across the stereo field.</summary>
        static void Keys(Mix m, double at, double dur, int midi, float vel, float pan)
        {
            double f = Hz(midi);
            Pan(pan, out float gl, out float gr);
            int start = (int)(at * SampleRate), len = (int)((dur + 0.6) * SampleRate);
            for (int i = 0; i < len; i++)
            {
                double t = i / (double)SampleRate;
                double env = Math.Min(1.0, t / 0.012) * Math.Exp(-t * 0.9) * (t > dur ? Math.Exp(-(t - dur) * 8.0) : 1.0);
                double index = (0.10 + 0.20 * vel * Math.Exp(-t * 5.0)) * Sin(f * t);
                float s = Sin(f * t + index) * (float)env * Tail(i, len) * vel * 0.088f;
                float wobble = 0.14f * Sin(at * 0.37 + t * 3.1);
                m.Add(start + i, s, gl * (1f + wobble), gr * (1f - wobble), 0.26f);
            }
        }

        static void Kalimba(Mix m, double at, int midi, float vel, float pan)
        {
            double f = Hz(midi);
            Pan(pan, out float gl, out float gr);
            int start = (int)(at * SampleRate), len = (int)(1.3 * SampleRate);
            for (int i = 0; i < len; i++)
            {
                double t = i / (double)SampleRate;
                double env = Math.Min(1.0, t / 0.002);
                float s = (float)(env * (Sin(f * t) * Math.Exp(-t * 4.6)
                                         + 0.16 * Sin(2.01 * f * t) * Math.Exp(-t * 10.0)
                                         + 0.11 * Math.Min(1.0, 700.0 / f) * Sin(5.43 * f * t) * Math.Exp(-t * 38.0))); // high notes: no tinny tick
                m.Add(start + i, s * Tail(i, len) * vel * 0.155f, gl, gr, 0.42f);
            }
        }

        static void Bass(Mix m, double at, double dur, int midi, float vel)
        {
            double f = Hz(midi);
            int start = (int)(at * SampleRate), len = (int)((dur + 0.14) * SampleRate);
            for (int i = 0; i < len; i++)
            {
                double t = i / (double)SampleRate;
                double env = Math.Min(1.0, t / 0.014) * Math.Exp(-t * 0.9) * (t > dur ? Math.Exp(-(t - dur) * 30.0) : 1.0);
                float s = (float)(env * (Sin(f * t) + 0.22 * Sin(2.0 * f * t) * Math.Exp(-t * 3.5)));
                m.Add(start + i, s * Tail(i, len) * vel * 0.155f, 0.71f, 0.71f, 0.03f);
            }
        }

        /// <summary>Brush on the snare: band-limited noise with a soft swish.</summary>
        static void Brush(Mix m, double at, double length, float vel, float pan)
        {
            Pan(pan, out float gl, out float gr);
            int start = (int)(at * SampleRate), len = (int)(length * SampleRate);
            float low = 0f, high = 0f;
            for (int i = 0; i < len; i++)
            {
                double t = i / (double)len;
                float noise = (float)(m.Rng.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * 0.30f;
                high += (low - high) * 0.06f;
                double env = Math.Min(1.0, t * 14.0) * Math.Pow(1.0 - t, 2.4);
                m.Add(start + i, (low - high) * (float)env * vel * 0.07f, gl, gr, 0.16f);
            }
        }

        static void Kick(Mix m, double at, float vel)
        {
            int start = (int)(at * SampleRate), len = (int)(0.24 * SampleRate);
            double phase = 0.0;
            for (int i = 0; i < len; i++)
            {
                double t = i / (double)SampleRate;
                phase += (56.0 + 34.0 * Math.Exp(-t * 34.0)) / SampleRate;
                double env = Math.Min(1.0, t / 0.004) * Math.Exp(-t * 15.0);
                m.Add(start + i, Sin(phase) * (float)env * Tail(i, len) * vel * 0.12f, 0.71f, 0.71f, 0f);
            }
        }

        /// <summary>Last 6 ms of a voice: fades whatever is left of its decay, so no note ends in a click.</summary>
        static float Tail(int i, int len) => Math.Min(1f, (len - i) / (0.006f * SampleRate));

        static int InRange(int pitchClass, int low)
        {
            int n = low + (((pitchClass - low) % 12) + 12) % 12;
            return n;
        }

        static double Swing(int eighth, double beat) => eighth * beat * 0.5 + (eighth % 2 == 1 ? beat * 0.085 : 0.0);

        static void RenderSection(Mix m, in Section s, int firstBar)
        {
            double beat = m.Beat, bar = beat * 4.0;

            // Melody
            int pos = 0;
            foreach (string token in s.Melody.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = token.IndexOf(':');
                int eighths = int.Parse(token.Substring(colon + 1));
                string name = token.Substring(0, colon);
                if (name != "r")
                {
                    int note = ParseNote(name) - 12;
                    double at = firstBar * bar + Swing(pos, beat) + m.Humanize(0.012);
                    double dur = eighths * beat * 0.5 * 0.96;
                    float vel = s.MelodyLevel * (0.82f + 0.18f * (float)m.Rng.NextDouble()) * (pos % 8 == 0 ? 1f : 0.92f);
                    if (s.Lead == Lead.Kalimba) Kalimba(m, at, note + 12, vel * 1.25f, 0.12f);
                    else Piano(m, at, dur, note + 12, vel, -0.06f);
                }
                pos += eighths;
            }
            if (pos != s.Chords.Length * 8) throw new InvalidOperationException($"Melody is {pos} eighths, expected {s.Chords.Length * 8}: {s.Melody}");

            for (int b = 0; b < s.Chords.Length; b++)
            {
                double t0 = (firstBar + b) * bar;
                Chord first = s.Chords[b][0], second = s.Chords[b][1];
                bool changes = first.Root != second.Root || first.Tones != second.Tones;

                // Chords: a long touch, then a light push on the "and" of 2 (or the new chord on 3).
                Comp(m, first, t0 + m.Humanize(0.010), changes ? beat * 1.9 : beat * 1.4, 0.92f * s.CompLevel);
                if (changes) Comp(m, second, t0 + beat * 2 + m.Humanize(0.010), beat * 1.9, 0.86f * s.CompLevel);
                else
                {
                    Comp(m, first, t0 + Swing(3, beat) + m.Humanize(0.010), beat * 0.8, 0.52f * s.CompLevel);
                    Comp(m, first, t0 + beat * 3 + m.Humanize(0.010), beat * 0.9, 0.64f * s.CompLevel);
                }

                // Bass
                int root = InRange(first.Bass, 36);
                Bass(m, t0, beat * 1.7, root, 0.95f);
                int third = InRange(second.Bass == first.Bass ? second.Root + 7 : second.Bass, 36);
                Bass(m, t0 + beat * 2, beat * (s.WalkingBass ? 0.9 : 1.6), third, 0.78f);
                if (s.WalkingBass)
                {
                    Chord next = s.Chords[(b + 1) % s.Chords.Length][0];
                    int target = InRange(next.Bass, 36);
                    int approach = target + (target > third ? -1 : 1);
                    Bass(m, t0 + beat * 3, beat * 0.85, approach, 0.62f);
                }

                // Kalimba broken chords, a different figure every other bar.
                if (s.ArpLevel > 0f)
                {
                    int[] figure = (b % 2 == 0) ? new[] { 0, 2, 1, 3, 2, 1, 3, 2 } : new[] { 3, 1, 2, 0, 2, 3, 1, 2 };
                    for (int e = 0; e < 8; e++)
                    {
                        if (e % 4 == 0 && b % 4 == 3) continue; // a little air at phrase ends
                        Chord c = e < 4 ? first : second;
                        int tone = c.Tones[figure[e] % c.Tones.Length];
                        int note = InRange(c.Root + tone, 72);
                        float vel = s.ArpLevel * (e % 2 == 0 ? 0.62f : 0.44f) * (0.85f + 0.15f * (float)m.Rng.NextDouble());
                        Kalimba(m, t0 + Swing(e, beat) + m.Humanize(0.008), note, vel, e % 2 == 0 ? 0.42f : -0.34f);
                    }
                }

                // Brushes and a soft felt kick.
                if (s.DrumLevel > 0f)
                {
                    float d = s.DrumLevel;
                    Kick(m, t0, 0.8f * d);
                    if (d > 0.5f) Kick(m, t0 + Swing(5, beat), 0.42f * d);
                    Brush(m, t0 + beat + m.Humanize(0.006), 0.34, 0.9f * d, -0.18f);
                    Brush(m, t0 + beat * 3 + m.Humanize(0.006), 0.34, 0.85f * d, -0.18f);
                    for (int e = 0; e < 8; e++)
                        Brush(m, t0 + Swing(e, beat) + m.Humanize(0.005), 0.09, (e % 2 == 0 ? 0.34f : 0.2f) * d, 0.28f);
                }
            }
        }

        static void Comp(Mix m, in Chord c, double at, double dur, float vel)
        {
            for (int i = 0; i < c.Tones.Length; i++)
            {
                int note = InRange(c.Root + c.Tones[i], 53);
                Keys(m, at + i * 0.006, dur, note, vel * (i == c.Tones.Length - 1 ? 1f : 0.86f), (i - 1.5f) * 0.2f);
            }
        }

        /// <summary>Small stereo Schroeder reverb on the send bus, warmed up on the end of the loop so it wraps.</summary>
        static void Reverb(Mix m)
        {
            int[] combs = { 1009, 1163, 1327, 1471 }, passes = { 347, 113 };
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

                int warm = Math.Min(m.N, 4 * SampleRate);
                for (int n = -warm; n < m.N; n++)
                {
                    float input = m.Send[n < 0 ? n + m.N : n] * 0.32f, wet = 0f;
                    for (int c = 0; c < combs.Length; c++)
                    {
                        float[] b = buf[c];
                        int k = idx[c];
                        float o = b[k];
                        damp[c] += (o - damp[c]) * 0.62f;
                        b[k] = input + damp[c] * 0.80f;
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

        /// <summary>The finished loop as interleaved 16-bit stereo. Safe on any thread; takes about a second.</summary>
        public static short[] Render()
        {
            if (sine == null)
            {
                var table = new float[SineSize];
                for (int i = 0; i < SineSize; i++) table[i] = (float)Math.Sin(2.0 * Math.PI * i / SineSize);
                sine = table;
            }

            int n = FrameCount;
            var m = new Mix { N = n, L = new float[n], R = new float[n], Send = new float[n] };
            Section[] form = Form();
            int bar = 0;
            foreach (Section s in form)
            {
                RenderSection(m, s, bar);
                bar += s.Chords.Length;
            }
            if (bar != Bars) throw new InvalidOperationException($"Form is {bar} bars, expected {Bars}");
            Reverb(m);
            m.Send = null;

            // Remove DC, set the level, then a gentle memoryless soft clip (all of which keep the loop periodic).
            double meanL = 0, meanR = 0, energy = 0;
            for (int i = 0; i < n; i++) { meanL += m.L[i]; meanR += m.R[i]; }
            meanL /= n; meanR /= n;
            for (int i = 0; i < n; i++)
            {
                m.L[i] -= (float)meanL;
                m.R[i] -= (float)meanR;
                energy += m.L[i] * m.L[i] + m.R[i] * m.R[i];
            }
            float gain = TargetRms / (float)Math.Sqrt(energy / (2.0 * n));
            var pcm = new short[n * 2];
            for (int i = 0; i < n; i++)
            {
                pcm[i * 2] = ToPcm(m.L[i] * gain);
                pcm[i * 2 + 1] = ToPcm(m.R[i] * gain);
            }
            return pcm;
        }

        static short ToPcm(float x)
        {
            const float knee = 0.55f;
            float a = Math.Abs(x);
            if (a > knee)
            {
                float over = (a - knee) / (PeakLimit - knee);
                a = knee + (PeakLimit - knee) * (1f - (float)Math.Exp(-over));
                x = x < 0f ? -a : a;
            }
            return (short)Math.Round(x * 32767f);
        }
    }
}
