using UnityEngine;

namespace TidyHero.Audio
{
    /// <summary>
    /// Placeholder sounds generated in code until real audio exists.
    /// Soft bell tones to keep the cozy mood.
    /// </summary>
    public static class ProceduralAudio
    {
        const int Rate = 44100;
        const float TwoPi = Mathf.PI * 2f;

        static AudioClip Create(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Bell(float t, float freq, float start, float decay)
        {
            float tt = t - start;
            if (tt < 0f) return 0f;
            float env = Mathf.Min(1f, tt / 0.004f) * Mathf.Exp(-tt * decay);
            return env * (Mathf.Sin(TwoPi * freq * tt)
                          + 0.3f * Mathf.Sin(TwoPi * freq * 2f * tt) * Mathf.Exp(-tt * decay)
                          + 0.1f * Mathf.Sin(TwoPi * freq * 3.01f * tt));
        }

        static AudioClip Notes(string name, float length, float amp, float decay, float spacing, params float[] freqs) =>
            Create(name, NotesSamples(length, amp, decay, spacing, freqs));

        static float[] NotesSamples(float length, float amp, float decay, float spacing, params float[] freqs)
        {
            var data = new float[(int)(length * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, s = 0f;
                for (int n = 0; n < freqs.Length; n++) s += Bell(t, freqs[n], n * spacing, decay);
                data[i] = s * amp;
            }
            return data;
        }

        /// <summary>Item snapped into its slot: quick two-note "pling".</summary>
        public static AudioClip Place() => Notes("Place", 0.8f, 0.3f, 8f, 0.07f, 1046.5f, 1568f);

        /// <summary>Hero Combo ROW!: a quick bright three-note sparkle over the placement sound.</summary>
        public static AudioClip RowChime() => Notes("RowChime", 1.1f, 0.2f, 5.5f, 0.055f, 1046.5f, 1318.5f, 1568f);

        /// <summary>Hero Combo chain step: one short soft bell in F (its source's pitch climbs with the chain).</summary>
        public static AudioClip ComboBlip() => Notes("ComboBlip", 0.5f, 0.24f, 11f, 0f, 698.46f);

        /// <summary>Hero Combo steps down a tier: two soft falling notes, no alarm.</summary>
        public static AudioClip ComboDown() => Notes("ComboDown", 0.9f, 0.16f, 5.5f, 0.12f, 523.25f, 440f);

        /// <summary>Hero Combo chain reaches a new tier: a tiny four-note run in F major.</summary>
        public static AudioClip ComboTier() => Notes("ComboTier", 0.9f, 0.18f, 6.5f, 0.05f, 698.46f, 880f, 1046.5f, 1396.91f);

        /// <summary>Hero Combo TEAM-UP!: five rising notes (one per hero rack the wave runs along), in the score's F major.</summary>
        public static AudioClip TeamUp() => Notes("TeamUp", 2.2f, 0.17f, 3f, 0.11f, 698.46f, 880f, 1046.5f, 1396.91f, 1760f);

        /// <summary>Menu button pressed: two soft wooden "toks" rising F5 -> C6 (same family as <see cref="UiTick"/>).</summary>
        public static AudioClip UiClick() => Create("UiClick", UiClickSamples());

        /// <summary>Menu hover / focus move: one tiny wooden "tok", <paramref name="variant"/> 0..3 (see <see cref="UiTickNotes"/>).</summary>
        public static AudioClip UiTick(int variant) => Create($"UiTick{variant}", UiTickSamples(variant));

        /// <summary>UI tick pitches: C5 D5 F5 G5 from the score's F major pentatonic (warm, never above G5).</summary>
        public static readonly float[] UiTickNotes = { 523.25f, 587.33f, 698.46f, 783.99f };
        static readonly float[] UiTickWood = { 2.76f, 2.62f, 2.9f, 2.7f };

        /// <summary>
        /// 65 ms muted wooden pluck: sine body + a sub-octave for warmth + a fast inharmonic "wood" partial + a
        /// low-passed noise tap; raised-cosine 3.5 ms attack (no click), cosine fade over the last 12 ms, peak 0.2.
        /// </summary>
        public static float[] UiTickSamples(int variant)
        {
            variant = Mathf.Clamp(variant, 0, UiTickNotes.Length - 1);
            var data = new float[(int)(0.065f * Rate)];
            AddTok(data, 0f, UiTickNotes[variant], 62f, 1f, UiTickWood[variant], 70 + variant);
            Finish(data, 0.012f, 0.2f);
            return data;
        }

        public static float[] UiClickSamples()
        {
            var data = new float[(int)(0.2f * Rate)];
            AddTok(data, 0f, 698.46f, 34f, 1f, 2.76f, 90);
            AddTok(data, 0.042f, 1046.5f, 30f, 0.75f, 2.7f, 91);
            Finish(data, 0.03f, 0.3f);
            return data;
        }

        static void AddTok(float[] data, float start, float freq, float decay, float gain, float wood, int seed)
        {
            var rng = new System.Random(seed);
            const float attack = 0.0035f;
            float lp1 = 0f, lp2 = 0f;
            for (int i = (int)(start * Rate); i < data.Length; i++)
            {
                float t = i / (float)Rate - start;
                float att = t < attack ? 0.5f - 0.5f * Mathf.Cos(Mathf.PI * t / attack) : 1f;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 += (n - lp1) * 0.1f;
                lp2 += (lp1 - lp2) * 0.1f;
                float body = Mathf.Sin(TwoPi * freq * t) * Mathf.Exp(-t * decay);
                float warm = 0.35f * Mathf.Sin(TwoPi * freq * 0.5f * t) * Mathf.Exp(-t * decay * 1.3f);
                float knock = 0.18f * Mathf.Sin(TwoPi * freq * wood * t) * Mathf.Exp(-t * decay * 2.8f);
                float tap = 2.2f * lp2 * Mathf.Exp(-t * 240f);
                data[i] += gain * att * (body + warm + knock + tap);
            }
        }

        /// <summary>Cosine fade to exactly 0 over the last <paramref name="fade"/> s, then scale to <paramref name="peak"/>.</summary>
        static void Finish(float[] data, float fade, float peak)
        {
            int n = Mathf.Min(data.Length, (int)(fade * Rate));
            for (int i = 0; i < n; i++)
                data[data.Length - 1 - i] *= 0.5f - 0.5f * Mathf.Cos(Mathf.PI * i / n);
            Normalize(data, peak);
        }

        /// <summary>Number of combo steps <see cref="ComicPlace"/> has (each one a note higher).</summary>
        public const int ComicPlaceSteps = 8;

        /// <summary>
        /// Cute comic "tok-bloop-pling!" for an item snapping into place:
        /// a soft wooden tok, a round bubble pop that bends upward, a warm marimba two-note chime
        /// and a few tiny sparkle pings, with a short cozy room echo.
        /// <paramref name="step"/> is the combo count: each quick placement in a row rings one
        /// note higher on the C major pentatonic, so tidying fast "plays a tune".
        /// </summary>
        public static AudioClip ComicPlace(int step)
        {
            const float len = 1.05f;
            float[] scale = { 523.25f, 587.33f, 659.25f, 783.99f, 880f, 1046.5f, 1174.66f, 1318.5f }; // C5..E6 pentatonic
            step = Mathf.Clamp(step, 0, scale.Length - 1);
            float root = scale[step];
            float upper = root * (step % 2 == 0 ? 1.5f : 1.25f); // fifth / major third above
            var rng = new System.Random(300 + step);
            var data = new float[(int)(len * Rate)];
            float lp = 0f, bubblePhase = 0f;
            float[] sparkT = { 0.13f, 0.18f, 0.24f };
            float[] sparkF = { 2637f, 3136f, 3951f };
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;

                // 1. Wooden "tok": a short damped sine with a soft low-passed tap of noise.
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.18f;
                float tok = (Mathf.Sin(TwoPi * 240f * t) * 0.8f + Mathf.Sin(TwoPi * 610f * t) * 0.25f) * Mathf.Exp(-t * 45f)
                            + lp * Mathf.Exp(-t * 120f) * 1.6f;
                tok *= Mathf.Min(1f, t / 0.002f);

                // 2. Bubble "bloop": sine sweeping up (380 -> ~1150 Hz) over ~70 ms.
                float bt = t - 0.018f;
                float bubble = 0f;
                if (bt > 0f)
                {
                    float f = 380f + 770f * (1f - Mathf.Exp(-bt * 32f));
                    bubblePhase += TwoPi * f / Rate;
                    bubble = Mathf.Sin(bubblePhase) * Mathf.Min(1f, bt / 0.004f) * Mathf.Exp(-bt * 26f);
                }

                // 3. Marimba chime: fundamental + 4th partial (fades fast) for that soft mallet sound.
                float chime = Marimba(t, root, 0.06f) * 0.55f + Marimba(t, upper, 0.125f) * 0.45f;

                // 4. Sparkles: tiny high pings.
                float spark = 0f;
                for (int k = 0; k < sparkT.Length; k++)
                {
                    float st = t - sparkT[k];
                    if (st > 0f) spark += Mathf.Sin(TwoPi * sparkF[k] * st) * Mathf.Exp(-st * 30f) * Mathf.Min(1f, st / 0.002f);
                }

                data[i] = tok * 0.32f + bubble * 0.34f + chime * 0.5f + spark * 0.05f;
            }
            Echo(data, 0.083f, 0.28f, 0.5f);
            Normalize(data, 0.8f);
            return Create($"ComicPlace{step}", data);
        }

        static float Marimba(float t, float freq, float start)
        {
            float tt = t - start;
            if (tt < 0f) return 0f;
            float att = Mathf.Min(1f, tt / 0.003f);
            return att * (Mathf.Sin(TwoPi * freq * tt) * Mathf.Exp(-tt * 6.5f)
                          + 0.35f * Mathf.Sin(TwoPi * freq * 3.98f * tt) * Mathf.Exp(-tt * 28f)
                          + 0.12f * Mathf.Sin(TwoPi * freq * 2f * tt) * Mathf.Exp(-tt * 12f));
        }

        // ---------------- Elevator music ----------------

        /// <summary>
        /// A cheesy, happy elevator-muzak loop (8 bars, light swing, C major): electric piano comping
        /// Cmaj7–Am7–Dm7–G7, a bouncy bass, a soft shaker, a vibraphone tune with a cheeky chromatic
        /// sneak, and a slide-whistle "bwoop" at the turnaround. Filtered like a tinny cab speaker.
        /// Seamless loop: note tails that run past the end wrap around to the start.
        /// </summary>
        public static AudioClip ElevatorMusic() => ElevatorMusicClip(ElevatorMusicSamples());

        const int ElevatorMusicRate = 22050;

        /// <summary>Main thread: the muzak clip from <see cref="ElevatorMusicSamples"/>.</summary>
        public static AudioClip ElevatorMusicClip(float[] data)
        {
            AudioClip clip = AudioClip.Create("ElevatorMusic", data.Length, 1, ElevatorMusicRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>The muzak's samples (pure math, no Unity objects: safe on a worker thread).</summary>
        public static float[] ElevatorMusicSamples()
        {
            const int rate = ElevatorMusicRate;
            const float bpm = 112f;
            const float beat = 60f / bpm;
            const int bars = 8;
            int loopLen = (int)(bars * 4 * beat * rate);
            var buf = new float[loopLen + rate * 3];

            float Swing(float b)
            {
                float whole = Mathf.Floor(b), frac = b - whole;
                return (whole + (Mathf.Abs(frac - 0.5f) < 0.01f ? 0.6f : frac)) * beat;
            }
            float Hz(float midi) => 440f * Mathf.Pow(2f, (midi - 69f) / 12f);

            // Chords (voicings without the root; the bass plays it).
            int[][] chords =
            {
                new[] { 52, 55, 59, 62 }, // Cmaj9
                new[] { 55, 57, 60, 64 }, // Am7
                new[] { 53, 57, 60, 64 }, // Dm9
                new[] { 53, 57, 59, 64 }, // G13
                new[] { 52, 55, 59, 62 }, // Cmaj9
                new[] { 55, 57, 61, 64 }, // A7 (cheeky C#)
                new[] { 53, 57, 60, 64 }, // Dm9
                new[] { 53, 56, 59, 65 }, // G7b9-ish wink
            };
            int[] roots = { 36, 45, 38, 43, 36, 45, 38, 43 };
            int[] fifths = { 43, 40, 45, 38, 43, 40, 45, 38 };

            for (int bar = 0; bar < bars; bar++)
            {
                float b0 = bar * 4f;
                // Electric piano: syncopated stabs.
                float[] stabs = bar % 2 == 0 ? new[] { 0f, 1.5f, 3f } : new[] { 0.5f, 2f, 3.5f };
                float[] stabLen = bar % 2 == 0 ? new[] { 1.2f, 1f, 0.8f } : new[] { 1.2f, 1f, 0.4f };
                for (int s = 0; s < stabs.Length; s++)
                    foreach (int m in chords[bar])
                        AddNote(buf, rate, Swing(b0 + stabs[s]) + Random01(bar * 13 + s * 7 + m) * 0.008f, stabLen[s] * beat, Hz(m), 0.075f, Inst.EPiano);

                // Bass: root, a push, the fifth, then a chromatic walk-up into the next root.
                int nextRoot = roots[(bar + 1) % bars];
                AddNote(buf, rate, Swing(b0), beat * 1.3f, Hz(roots[bar]), 0.36f, Inst.Bass);
                AddNote(buf, rate, Swing(b0 + 1.5f), beat * 0.4f, Hz(roots[bar]), 0.24f, Inst.Bass);
                AddNote(buf, rate, Swing(b0 + 2f), beat * 0.9f, Hz(fifths[bar]), 0.3f, Inst.Bass);
                AddNote(buf, rate, Swing(b0 + 3f), beat * 0.45f, Hz(fifths[bar] + 2), 0.24f, Inst.Bass);
                AddNote(buf, rate, Swing(b0 + 3.5f), beat * 0.45f, Hz(nextRoot - 1 + (nextRoot - 1 < 33 ? 12 : 0)), 0.26f, Inst.Bass);

                // Shaker: swung eighths, offbeats a bit louder.
                for (int e = 0; e < 8; e++)
                    AddNote(buf, rate, Swing(b0 + e * 0.5f), 0.08f, 0f, e % 2 == 1 ? 0.05f : 0.028f, Inst.Shaker, bar * 8 + e);
            }

            // Vibraphone tune: (beat, midi, length in beats).
            float[,] tune =
            {
                { 0, 76, 1 }, { 1, 79, 0.5f }, { 1.5f, 83, 1.5f }, { 3, 81, 0.5f }, { 3.5f, 79, 0.5f },
                { 4, 76, 1.5f }, { 6, 72, 0.5f }, { 6.5f, 74, 0.5f }, { 7, 76, 1 },
                { 8, 77, 0.5f }, { 8.5f, 81, 0.5f }, { 9, 84, 1.5f }, { 10.5f, 83, 0.5f }, { 11, 81, 1 },
                { 12, 79, 1.5f }, { 14, 77, 0.5f }, { 14.5f, 76, 0.5f }, { 15, 74, 0.5f }, { 15.5f, 71, 0.5f },
                { 16, 72, 0.5f }, { 16.5f, 76, 0.5f }, { 17, 79, 0.5f }, { 17.5f, 84, 1.5f }, { 19.5f, 83, 0.5f },
                { 20, 81, 1 }, { 21.5f, 79, 0.5f }, { 22, 76, 1 }, { 23, 79, 0.25f }, { 23.25f, 80, 0.25f }, { 23.5f, 81, 0.5f },
                { 24, 77, 1 }, { 25, 76, 0.5f }, { 25.5f, 74, 1 }, { 27, 77, 0.5f }, { 27.5f, 81, 0.5f },
                { 28, 79, 0.5f }, { 29, 74, 0.3f }, { 29.5f, 71, 0.3f }, { 30, 67, 0.5f },
            };
            for (int i = 0; i < tune.GetLength(0); i++)
                AddNote(buf, rate, Swing(tune[i, 0]), tune[i, 2] * beat, Hz(tune[i, 1]), 0.2f, Inst.Vibes);

            // Slide whistle "bwoop" up into the loop restart.
            {
                int start = (int)(30.6f * beat * rate), len = (int)(1.3f * beat * rate);
                float phase = 0f;
                for (int i = 0; i < len; i++)
                {
                    float k = i / (float)len;
                    float f = Hz(Mathf.Lerp(67f, 86f, Mathf.SmoothStep(0f, 1f, k))) * (1f + 0.012f * Mathf.Sin(TwoPi * 6f * i / rate));
                    phase += TwoPi * f / rate;
                    float env = Mathf.Min(1f, k / 0.08f) * Mathf.Min(1f, (1f - k) / 0.12f);
                    buf[start + i] += Mathf.Sin(phase) * env * 0.11f;
                }
            }

            // Wrap tails into the start so the loop is seamless.
            var data = new float[loopLen];
            for (int i = 0; i < buf.Length; i++) data[i % loopLen] += buf[i];

            // Tinny elevator speaker: high-pass ~220 Hz, two low-pass poles ~3.4 kHz, a touch of saturation.
            float hpA = Mathf.Exp(-TwoPi * 220f / rate), lpA = 1f - Mathf.Exp(-TwoPi * 3400f / rate);
            float hpIn = 0f, hpOut = 0f, lp1 = 0f, lp2 = 0f;
            for (int pass = 0; pass < 2; pass++) // second pass = filter state settled across the loop point
                for (int i = 0; i < data.Length; i++)
                {
                    float x = data[i];
                    hpOut = hpA * (hpOut + x - hpIn); hpIn = x;
                    lp1 += (hpOut - lp1) * lpA;
                    lp2 += (lp1 - lp2) * lpA;
                    if (pass == 1) data[i] = (float)System.Math.Tanh(lp2 * 1.6f) * 0.7f;
                }
            Normalize(data, 0.75f);
            return data;
        }

        enum Inst { EPiano, Bass, Vibes, Shaker }

        static float Random01(int seed)
        {
            uint h = (uint)seed * 2654435761u;
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFF) / 65535f;
        }

        static void AddNote(float[] buf, int rate, float start, float length, float freq, float amp, Inst inst, int seed = 0)
        {
            float release = inst == Inst.Shaker ? 0.02f : inst == Inst.Bass ? 0.06f : 0.35f;
            int s0 = (int)(start * rate);
            int n = (int)((length + release) * rate);
            var rng = inst == Inst.Shaker ? new System.Random(seed + 77) : null;
            float hp = 0f;
            for (int i = 0; i < n; i++)
            {
                int idx = s0 + i;
                if (idx < 0 || idx >= buf.Length) continue;
                float t = i / (float)rate;
                float gate = t < length ? 1f : Mathf.Max(0f, 1f - (t - length) / release);
                float v;
                switch (inst)
                {
                    case Inst.EPiano:
                    {
                        // FM-ish tine: bright bark at the attack, mellow sine after, gentle tremolo.
                        float mod = Mathf.Sin(TwoPi * freq * t) * 1.1f * Mathf.Exp(-t * 9f);
                        v = (Mathf.Sin(TwoPi * freq * t + mod) + 0.18f * Mathf.Sin(TwoPi * freq * 2f * t))
                            * Mathf.Exp(-t * 1.6f) * (1f + 0.12f * Mathf.Sin(TwoPi * 4.6f * t))
                            * Mathf.Min(1f, t / 0.004f);
                        break;
                    }
                    case Inst.Bass:
                        v = (Mathf.Sin(TwoPi * freq * t) + 0.35f * Mathf.Sin(TwoPi * freq * 2f * t) + 0.12f * Mathf.Sin(TwoPi * freq * 3f * t))
                            * Mathf.Exp(-t * 2.6f) * Mathf.Min(1f, t / 0.006f);
                        break;
                    case Inst.Vibes:
                        v = (Mathf.Sin(TwoPi * freq * t) + 0.3f * Mathf.Sin(TwoPi * freq * 4f * t) * Mathf.Exp(-t * 14f))
                            * Mathf.Exp(-t * 2.2f) * (1f - 0.3f * (0.5f + 0.5f * Mathf.Sin(TwoPi * 5.5f * t)))
                            * Mathf.Min(1f, t / 0.003f);
                        break;
                    default: // Shaker: high-passed noise burst
                    {
                        float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                        hp += (x - hp) * 0.35f;
                        v = (x - hp) * Mathf.Exp(-t * 55f) * Mathf.Min(1f, t / 0.003f);
                        break;
                    }
                }
                buf[idx] += v * gate * amp;
            }
        }

        /// <summary>Simple feedback echo (a small, warm room).</summary>
        static void Echo(float[] data, float delay, float feedback, float lowpass)
        {
            int d = Mathf.Max(1, (int)(delay * Rate));
            float lp = 0f;
            for (int i = d; i < data.Length; i++)
            {
                lp += (data[i - d] - lp) * lowpass;
                data[i] += lp * feedback;
            }
        }

        static void Normalize(float[] data, float peak)
        {
            float max = 0f;
            foreach (float s in data) max = Mathf.Max(max, Mathf.Abs(s));
            if (max < 1e-5f) return;
            float k = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= k;
        }

        /// <summary>Room finished: rising C major arpeggio.</summary>
        public static AudioClip RoomComplete() => Notes("RoomComplete", 1.8f, 0.2f, 3.5f, 0.11f, 523.25f, 659.25f, 783.99f, 1046.5f);

        /// <summary>
        /// A display set completed: a quick rising C major 9 arpeggio that rings on as a chord,
        /// with a soft shimmer on top. Between the item "pling" and the room fanfare.
        /// </summary>
        public static AudioClip SetComplete()
        {
            const float len = 2.2f;
            float[] freqs = { 523.25f, 659.25f, 783.99f, 987.77f, 1174.66f }; // C5 E5 G5 B5 D6
            var data = new float[(int)(len * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, s = 0f;
                for (int n = 0; n < freqs.Length; n++) s += Marimba(t, freqs[n], n * 0.055f) * 0.6f + Bell(t, freqs[n], n * 0.055f, 2.4f) * 0.35f;
                float st = t - 0.32f; // shimmer
                if (st > 0f) s += (Mathf.Sin(TwoPi * 2093f * st) + Mathf.Sin(TwoPi * 2637f * st)) * 0.12f * Mathf.Exp(-st * 5f) * Mathf.Min(1f, st / 0.01f);
                data[i] = s;
            }
            Echo(data, 0.11f, 0.3f, 0.45f);
            Normalize(data, 0.75f);
            return Create("SetComplete", data);
        }

        /// <summary>Whole floor finished.</summary>
        public static AudioClip AllComplete() => Notes("AllComplete", 2.8f, 0.18f, 2.5f, 0.12f, 392f, 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f);

        /// <summary>Elevator arrival chime.</summary>
        public static AudioClip Ding() => Create("Ding", DingSamples());

        /// <summary>The arrival chime's samples (worker-thread safe).</summary>
        public static float[] DingSamples() => NotesSamples(2.2f, 0.3f, 2.2f, 0.35f, 659.25f, 523.25f);

        /// <summary>Soft upward "pop" when picking something up.</summary>
        public static AudioClip Pickup()
        {
            const float len = 0.12f;
            var data = new float[(int)(len * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float phase = TwoPi * (300f * t + 0.5f * (220f / len) * t * t);
                data[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 30f) * Mathf.Min(1f, t / 0.003f) * 0.25f;
            }
            return Create("Pickup", data);
        }

        /// <summary>Muted thud when an item is dropped without snapping.</summary>
        public static AudioClip Drop()
        {
            const float len = 0.2f;
            var rng = new System.Random(7);
            var data = new float[(int)(len * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 60f) * 0.3f;
                data[i] = (Mathf.Sin(TwoPi * 140f * t) * Mathf.Exp(-t * 25f) + noise) * 0.25f;
            }
            return Create("Drop", data);
        }

        /// <summary>Seamless 2 s low hum for the elevator ride.</summary>
        public static AudioClip ElevatorHum() => Create("ElevatorHum", ElevatorHumSamples());

        /// <summary>Main thread: a clip at the procedural rate from samples made by a *Samples method.</summary>
        public static AudioClip FromSamples(string name, float[] data) => Create(name, data);

        /// <summary>The hum's samples (worker-thread safe).</summary>
        public static float[] ElevatorHumSamples()
        {
            const float len = 2f;
            var data = new float[(int)(len * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float s = 0.5f * Mathf.Sin(TwoPi * 55f * t) + 0.3f * Mathf.Sin(TwoPi * 110f * t) + 0.1f * Mathf.Sin(TwoPi * 165f * t);
                data[i] = s * (0.8f + 0.2f * Mathf.Sin(TwoPi * 0.5f * t)) * 0.3f;
            }
            return data;
        }

        /// <summary>Short wooden slide + soft knock for a drawer (open = knock at the end, close = knock harder).</summary>
        public static AudioClip DrawerSlide(bool closing)
        {
            const float len = 0.42f;
            var rng = new System.Random(closing ? 19 : 17);
            var data = new float[(int)(len * Rate)];
            float lp = 0f, knockAt = 0.3f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.08f;
                float slide = t < knockAt ? Mathf.Sin(Mathf.PI * t / knockAt) * 0.7f : 0f;
                float k = t - knockAt;
                float knock = k < 0f ? 0f : Mathf.Sin(TwoPi * (closing ? 180f : 230f) * k) * Mathf.Exp(-k * 45f) * (closing ? 0.9f : 0.45f);
                data[i] = (lp * slide + knock) * 0.35f;
            }
            return Create(closing ? "DrawerClose" : "DrawerOpen", data);
        }

        /// <summary>Elevator passing a floor: a soft low "tk" with a short puff of air.</summary>
        public static AudioClip FloorTick()
        {
            const float len = 0.16f;
            var rng = new System.Random(11);
            var data = new float[(int)(len * Rate)];
            float lp = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.06f;
                float knock = Mathf.Sin(TwoPi * 210f * t) * Mathf.Exp(-t * 60f) * Mathf.Min(1f, t / 0.002f);
                float puff = lp * Mathf.Sin(Mathf.PI * t / len) * 0.8f;
                data[i] = (knock * 0.35f + puff) * 0.5f;
            }
            return Create("FloorTick", data);
        }

        // ---------------- Hero powers (Upgrades/Powers) ----------------
        // Our own cartoon sounds, built from noise and sines. All end with Normalize(≤ 0.85).

        /// <summary>One-pole low-pass coefficient for a cutoff in Hz.</summary>
        static float Lp(float hz) => 1f - Mathf.Exp(-TwoPi * hz / Rate);

        /// <summary>Vine Lasso: a rising swish, a whip crack and a leafy rustle trailing off.</summary>
        public static AudioClip VineWhip()
        {
            const float len = 0.75f;
            var rng = new System.Random(41);
            var data = new float[(int)(len * Rate)];
            float lpA = 0f, lpB = 0f, bp = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Swish: band of noise whose cutoff climbs over 0.14 s.
                float cut = Mathf.Lerp(500f, 5000f, Mathf.Clamp01(t / 0.14f));
                lpA += (n - lpA) * Lp(cut);
                float swish = lpA * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.16f)) * 1.3f;
                // Crack at 0.15 s: a very short bright click plus a low thump.
                float ct = t - 0.15f;
                float crack = ct < 0f ? 0f : (n * Mathf.Exp(-ct * 400f) * 1.8f + Mathf.Sin(TwoPi * 180f * ct) * Mathf.Exp(-ct * 40f) * 0.6f);
                // Rustle: mid noise with a fast random flutter, fading out (leaves shaking).
                lpB += (n - lpB) * Lp(3200f);
                bp += (lpB - bp) * Lp(700f);
                float rt = t - 0.12f;
                float flutter = 0.5f + 0.5f * Mathf.Sin(TwoPi * (23f + 9f * Mathf.Sin(TwoPi * 3f * t)) * t);
                float rustle = rt < 0f ? 0f : (lpB - bp) * flutter * Mathf.Exp(-rt * 5f) * 1.4f;
                data[i] = swish * 0.5f + crack * 0.35f + rustle * 0.7f;
            }
            Normalize(data, 0.82f);
            return Create("VineWhip", data);
        }

        /// <summary>An item reeled in by a vine arrives: a soft round "plop" with a leafy tick.</summary>
        public static AudioClip VinePop()
        {
            const float len = 0.2f;
            var rng = new System.Random(43);
            var data = new float[(int)(len * Rate)];
            float phase = 0f, lp = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 900f * Mathf.Exp(-t * 18f) + 260f;
                phase += TwoPi * f / Rate;
                float pop = Mathf.Sin(phase) * Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t * 28f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * Lp(4000f);
                data[i] = pop * 0.8f + lp * Mathf.Exp(-t * 90f) * 0.5f;
            }
            Normalize(data, 0.7f);
            return Create("VinePop", data);
        }

        /// <summary>Lightning Delivery: a crackling buzz that rips into a falling "zzap!" and a bright snap.</summary>
        public static AudioClip Zap()
        {
            const float len = 0.7f;
            var rng = new System.Random(47);
            var data = new float[(int)(len * Rate)];
            float phase = 0f, hp = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                hp += (n - hp) * Lp(2500f);
                float hiss = n - hp; // high-passed noise
                // Crackle: random sparse impulses, densest at the start.
                float crackle = rng.NextDouble() < 0.012 * Mathf.Exp(-t * 3f) + 0.002 ? n * 1.6f : 0f;
                // Buzz: a square-ish wave sweeping down from 1.8 kHz to 90 Hz ("zzzap").
                float f = 90f + 1700f * Mathf.Exp(-t * 7f);
                phase += TwoPi * f / Rate;
                float buzz = Mathf.Clamp(Mathf.Sin(phase) * 3f, -1f, 1f) * (0.6f + 0.4f * Mathf.Sin(TwoPi * 60f * t));
                float env = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 5.5f);
                // Snap at the start.
                float snap = n * Mathf.Exp(-t * 300f) * 1.5f;
                data[i] = (buzz * 0.35f + hiss * 0.45f) * env + crackle * Mathf.Exp(-t * 4f) * 0.3f + snap * 0.25f;
            }
            Normalize(data, 0.8f);
            return Create("Zap", data);
        }

        /// <summary>Lightning with nowhere to go: a few weak sputters, pitching down.</summary>
        public static AudioClip Fizzle()
        {
            const float len = 0.5f;
            var rng = new System.Random(53);
            var data = new float[(int)(len * Rate)];
            float phase = 0f, lp = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * Lp(1800f);
                float sputter = Mathf.Max(0f, Mathf.Sin(TwoPi * 11f * t)) ; // bursts ~11 per second
                float f = 420f * Mathf.Exp(-t * 2.5f);
                phase += TwoPi * f / Rate;
                float buzz = Mathf.Clamp(Mathf.Sin(phase) * 2f, -1f, 1f);
                data[i] = (lp * 0.8f + buzz * 0.25f) * sputter * Mathf.Exp(-t * 4f) * Mathf.Min(1f, t / 0.005f);
            }
            Normalize(data, 0.6f);
            return Create("Fizzle", data);
        }

        /// <summary>A power still recharging: a muted double tick.</summary>
        public static AudioClip PowerNotReady() => Notes("PowerNotReady", 0.22f, 0.16f, 35f, 0.07f, 330f, 294f);

        /// <summary>
        /// Soft filtered-noise slide for doors moving with SmoothStep over <paramref name="len"/> seconds:
        /// loudness and brightness follow the door's speed (6x(1-x)), with a faint motor tone under it.
        /// </summary>
        public static AudioClip DoorSlide(float len) => Create("DoorSlide", DoorSlideSamples(len));

        /// <summary>The door slide's samples (worker-thread safe).</summary>
        public static float[] DoorSlideSamples(float len)
        {
            var rng = new System.Random(3);
            var data = new float[(int)(len * Rate)];
            float lp = 0f, phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float x = i / (float)data.Length;
                float speed = 4f * x * (1f - x); // 0..1
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * (0.015f + 0.03f * speed);
                phase += TwoPi * (62f + 26f * speed) / Rate;
                if (phase > TwoPi) phase -= TwoPi;
                data[i] = (lp * 1.1f + Mathf.Sin(phase) * 0.05f) * Mathf.Pow(speed, 1.1f);
            }
            return data;
        }
    }
}
