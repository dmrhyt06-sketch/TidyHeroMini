using TidyHero.Tidy;
using TidyHero.Upgrades;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TidyHero.Player
{
    /// <summary>
    /// Gamepad vibration: the ONE place that drives the pad's motors (<see cref="Gamepad.SetMotorSpeeds"/>). Short envelopes
    /// (attack, hold, eased decay) on the low (heavy) and high (light) motor; overlapping pulses mix by taking the max per motor.
    /// Rumbles only while the pad is the device in use (<see cref="GameInput.UsingGamepad"/>), the game has focus, the player is in
    /// control (no pause, menu, shop, album) and time runs; otherwise the motors are stopped at once and queued pulses dropped.
    /// Setting: Settings > CONTROLS > VIBRATION (<see cref="Level"/>, PlayerPrefs <c>th.ctl.vibration</c>).
    /// Events (player placements only; Freckles, F10 and save restores never rumble): grab tick, drop tap, a release tick at
    /// the placing click, the "thunk" when the item settles in its slot (stack cascade items lighter, rate limited),
    /// ROW! (two pulses), set complete / TEAM-UP! / room / floor (rolling pulses &lt;= 0.6 s), camera shake (soft low rumble,
    /// already scaled by the CAMERA SHAKE comfort setting).
    /// </summary>
    public static class Haptics
    {
        public static readonly string[] LevelNames = { "OFF", "LOW", "NORMAL" };
        public const int LevelDefault = 2;
        /// <summary>0 off, 1 low (x0.55), 2 normal.</summary>
        public static int Level { get; private set; } = LevelDefault;
        static float LevelScale => Level == 0 ? 0f : Level == 1 ? 0.55f : 1f;

        public static void SetLevel(int level)
        {
            Level = Mathf.Clamp(level, 0, 2);
            StopNow(); // a change applies at once: whatever was playing stops
        }

        // ------------------------------------------------------------ envelopes (all numbers here)

        // Placement: a light release tick at the click, the thunk when the item lands in its slot (snap 0.35 s later).
        const float ReleaseHigh = 0.22f, ReleaseLen = 0.035f;
        const float ThunkHigh = 0.60f, ThunkLow = 0.32f, ThunkLen = 0.055f;
        // Stack cascade (another thunk within CascadeWindow): lighter and shorter, never closer than CascadeGap.
        const float CascadeHigh = 0.40f, CascadeLow = 0.16f, CascadeLen = 0.045f, CascadeWindow = 0.2f, CascadeGap = 0.06f;
        const float GrabHigh = 0.14f, GrabLen = 0.03f;
        const float DropHigh = 0.12f, DropLow = 0.20f, DropLen = 0.05f;
        // Camera shake (elevator ride, explosion tremble, power shakes; offset already scaled by CAMERA SHAKE).
        const float ShakeLow = 0.2f, ShakeFullMeters = 0.006f;

        // ------------------------------------------------------------ state

        /// <summary><c>Seen</c>: the pulse reached its peak in at least one frame (a 35 ms tick must not fall between two 40 ms frames).</summary>
        struct Pulse { public float Start, Attack, Hold, Decay, Low, High; public bool Seen; }
        const int MaxPulses = 24;
        static readonly Pulse[] pulses = new Pulse[MaxPulses];
        static int pulseCount;
        static float shakeLevel, shakeSetAt = -10f;
        static float lastThunkAt = -10f, lastPlaceDropAt = -10f, lastAnyPlaceAt = -10f;
        static Gamepad sentPad;
        static float sentLow, sentHigh;

        // player-placed items waiting for their snap to settle (ring)
        const int PendingMax = 32;
        static readonly TidyItem[] pending = new TidyItem[PendingMax];
        static readonly float[] pendingAt = new float[PendingMax];
        static int pendingNext;

        // what happened this frame (resolved in LateUpdate: the tracker / combo events of one snap arrive in any order)
        static int playerSettleFrame = -1, rowFrame = -1, teamUpFrame = -1, fixtureFrame = -1, roomFrame = -1, allFrame = -1;

        // ------------------------------------------------------------ test hooks

        /// <summary>Last values sent to the pad, the largest since <see cref="ResetStats"/>, pulses queued, motor writes.</summary>
        public static float LastLow => sentLow;
        public static float LastHigh => sentHigh;
        public static float PeakLow { get; private set; }
        public static float PeakHigh { get; private set; }
        public static int Pulses { get; private set; }
        public static int Thunks { get; private set; }
        public static int CascadeThunks { get; private set; }
        public static int RateLimited { get; private set; }
        public static int Rows { get; private set; }
        public static int BigPulses { get; private set; }
        public static int MotorWrites { get; private set; }
        public static int Stops { get; private set; }
        /// <summary>Why the motors are off right now ("" = rumbling allowed).</summary>
        public static string Gate { get; private set; } = "";
        /// <summary>Per-frame record of the values sent (unscaled time, low, high) while <see cref="TraceOn"/>.</summary>
        public static bool TraceOn;
        /// <summary>Tests driving a background Editor: rumble without window focus (reset every Play).</summary>
        public static bool TestIgnoreFocus;
        public const int TraceMax = 4096;
        public static readonly Vector3[] Trace = new Vector3[TraceMax];
        public static int TraceCount;

        public static void ResetStats()
        {
            PeakLow = PeakHigh = 0f;
            Pulses = Thunks = CascadeThunks = RateLimited = Rows = BigPulses = MotorWrites = Stops = 0;
            TraceCount = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pulseCount = 0;
            shakeLevel = 0f; shakeSetAt = -10f;
            lastThunkAt = lastPlaceDropAt = lastAnyPlaceAt = -10f;
            sentPad = null; sentLow = sentHigh = 0f;
            System.Array.Clear(pending, 0, PendingMax);
            pendingNext = 0;
            playerSettleFrame = rowFrame = teamUpFrame = fixtureFrame = roomFrame = allFrame = -1;
            TraceOn = TestIgnoreFocus = false;
            ResetStats();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            Level = Mathf.Clamp(PlayerPrefs.GetInt("th.ctl.vibration", LevelDefault), 0, 2); // GameSettings.Load sets it again
            HeroCombo.RowCompleted += (f, g) => rowFrame = Time.frameCount;      // cleared at SubsystemRegistration, so once per Play
            HeroCombo.TeamUp += (fam, v) => teamUpFrame = Time.frameCount;
            var go = new GameObject("Haptics") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            go.AddComponent<HapticsDriver>();
        }

        // ------------------------------------------------------------ API

        /// <summary>Queues one envelope (unscaled seconds; 0..1 motor speeds before the VIBRATION level).</summary>
        public static void Play(float low, float high, float attack, float hold, float decay, float delay = 0f)
        {
            if (Level == 0 || !Allowed) return;
            if (pulseCount >= MaxPulses) // full: replace the one that ends first
            {
                int k = 0; float end = float.MaxValue;
                for (int i = 0; i < pulseCount; i++)
                {
                    float e = pulses[i].Start + pulses[i].Attack + pulses[i].Hold + pulses[i].Decay;
                    if (e < end) { end = e; k = i; }
                }
                pulseCount--;
                pulses[k] = pulses[pulseCount];
            }
            pulses[pulseCount++] = new Pulse
            {
                Start = Time.unscaledTime + delay, Attack = attack, Hold = hold, Decay = Mathf.Max(0.001f, decay), Low = low, High = high,
            };
            Pulses++;
        }

        /// <summary>Camera shake offset as applied (m, comfort-scaled): a soft low rumble while it lasts.</summary>
        public static void Shake(float appliedMeters)
        {
            // A decaying peak (the offset itself oscillates through 0): 6 mm = the full 0.2 on the low motor.
            float now = Time.unscaledTime;
            shakeLevel = Mathf.Max(shakeLevel * Mathf.Exp(-(now - shakeSetAt) * 6f), Mathf.Clamp01(appliedMeters / ShakeFullMeters) * ShakeLow);
            shakeSetAt = now;
        }

        /// <summary>Stops the motors and drops every queued pulse.</summary>
        public static void StopNow()
        {
            pulseCount = 0;
            shakeLevel = 0f;
            Send(0f, 0f, true);
            Stops++;
        }

        // ------------------------------------------------------------ events (wired by the driver)

        internal static void OnPickedUp(TidyItem item)
        {
            // The next carried item coming up after a place / drop is not a grab.
            if (Time.unscaledTime - lastAnyPlaceAt < 0.3f) return;
            Play(0f, GrabHigh, 0f, 0.008f, GrabLen);
        }

        internal static void OnDropped(TidyItem item, TidySpot spot)
        {
            float now = Time.unscaledTime;
            if (!spot)
            {
                if (now - lastAnyPlaceAt > 0.12f) Play(DropLow, DropHigh, 0.005f, 0.01f, DropLen);
                lastAnyPlaceAt = now;
                return;
            }
            // Remember it: its thunk comes when it settles (tracker.ItemPlaced).
            pending[pendingNext] = item;
            pendingAt[pendingNext] = now;
            pendingNext = (pendingNext + 1) % PendingMax;
            // The click itself gets a release tick; cascade items (within the stagger of the last one) don't.
            if (now - lastPlaceDropAt > CascadeWindow) Play(0f, ReleaseHigh, 0f, 0.008f, ReleaseLen);
            lastPlaceDropAt = lastAnyPlaceAt = now;
        }

        internal static void OnSettled(TidyItem item)
        {
            float now = Time.unscaledTime;
            bool mine = false;
            for (int i = 0; i < PendingMax; i++)
                if (pending[i] == item && item && now - pendingAt[i] < 3f) { pending[i] = null; mine = true; break; }
            if (!mine) return; // Freckles' or someone else's placement
            playerSettleFrame = Time.frameCount;
            float since = now - lastThunkAt;
            if (since < CascadeGap) { RateLimited++; return; }
            if (since < CascadeWindow)
            {
                Play(CascadeLow, CascadeHigh, 0f, 0.01f, CascadeLen);
                CascadeThunks++;
            }
            else
            {
                Play(ThunkLow, ThunkHigh, 0f, 0.012f, ThunkLen);
                Thunks++;
            }
            lastThunkAt = now;
        }

        internal static void OnFixtureCompleted() => fixtureFrame = Time.frameCount;
        internal static void OnRoomCompleted() => roomFrame = Time.frameCount;
        internal static void OnAllCompleted() => allFrame = Time.frameCount;

        /// <summary>The celebration of a player's snap, biggest one only.</summary>
        static void ResolveFrame()
        {
            int f = Time.frameCount;
            if (playerSettleFrame != f) return;
            if (allFrame == f || roomFrame == f)
            {
                // Room / floor: a heavy roll that swells and fades (0.6 s) with a crisp start.
                Play(0.75f, 0.30f, 0.12f, 0.12f, 0.36f, 0.06f);
                Play(0f, 0.55f, 0f, 0.02f, 0.06f, 0.06f);
                BigPulses++;
            }
            else if (teamUpFrame == f)
            {
                // TEAM-UP!: five taps on the emblems' slam (0.11 s apart) over a low swell (0.58 s).
                for (int i = 0; i < 5; i++) Play(0.20f, 0.45f, 0f, 0.012f, 0.04f, 0.06f + i * 0.11f);
                Play(0.45f, 0f, 0.15f, 0.15f, 0.28f, 0.06f);
                BigPulses++;
            }
            else if (fixtureFrame == f)
            {
                // Set complete (a whole rack): one rolling pulse (0.45 s).
                Play(0.55f, 0.25f, 0.10f, 0.08f, 0.27f, 0.07f);
                BigPulses++;
            }
            else if (rowFrame == f)
            {
                // ROW!: two quick pulses after the thunk.
                Play(0.35f, 0.50f, 0f, 0.02f, 0.05f, 0.08f);
                Play(0.40f, 0.55f, 0f, 0.02f, 0.06f, 0.19f);
                Rows++;
            }
        }

        // ------------------------------------------------------------ driver

        static FirstPersonController player;
        static bool focused = true;

        static bool Allowed => Gate.Length == 0;

        static string ComputeGate()
        {
            if (Level == 0) return "off";
            if (!focused && !TestIgnoreFocus) return "focus";
            if (!GameInput.UsingGamepad) return "keyboard";
            if (Gamepad.current == null) return "no pad";
            if (Time.timeScale < 0.01f) return "paused";
            if (!player || !player.HasControl) return "menu";
            return "";
        }

        internal static void Tick(FirstPersonController controller, bool hasFocus)
        {
            player = controller;
            focused = hasFocus;
            ResolveFrame();
            string gate = ComputeGate();
            if (!ReferenceEquals(gate, Gate))
            {
                bool wasOn = Gate.Length == 0;
                Gate = gate;
                if (wasOn && gate.Length > 0) StopNow(); // pause, menu, focus loss, keyboard: off at once, nothing resumes later
            }
            if (gate.Length > 0) { Send(0f, 0f, false); Record(); return; }

            float now = Time.unscaledTime, low = 0f, high = 0f;
            for (int i = pulseCount - 1; i >= 0; i--)
            {
                Pulse p = pulses[i];
                float t = now - p.Start;
                if (t < 0f) continue;
                if (!p.Seen)
                {
                    // First frame it plays: never later than its peak, so short ticks always reach the motor once.
                    if (t > p.Attack) t = p.Attack;
                    pulses[i].Seen = true;
                }
                float a;
                if (t < p.Attack) a = t / p.Attack;
                else if (t < p.Attack + p.Hold) a = 1f;
                else
                {
                    float s = (t - p.Attack - p.Hold) / p.Decay;
                    if (s >= 1f) { pulses[i] = pulses[--pulseCount]; continue; }
                    a = (1f - s) * (1f - s); // ease out
                }
                if (p.Low * a > low) low = p.Low * a;
                if (p.High * a > high) high = p.High * a;
            }
            if (now - shakeSetAt < 0.15f)
            {
                float sh = shakeLevel * Mathf.Exp(-(now - shakeSetAt) * 6f);
                if (sh > low) low = sh;
            }
            else shakeLevel = 0f;
            float k = LevelScale;
            Send(low * k, high * k, false);
            Record();
        }

        static void Record()
        {
            if (!TraceOn || TraceCount >= TraceMax) return;
            Trace[TraceCount++] = new Vector3(Time.unscaledTime, sentLow, sentHigh);
        }

        static void Send(float low, float high, bool force)
        {
            Gamepad pad = Gamepad.current;
            if (sentPad != null && sentPad != pad && sentPad.added) { sentPad.SetMotorSpeeds(0f, 0f); MotorWrites++; }
            if (sentPad != pad) { sentPad = pad; force = true; }
            if (pad == null) { sentLow = sentHigh = 0f; return; }
            low = Mathf.Clamp01(low); high = Mathf.Clamp01(high);
            if (!force && Mathf.Abs(low - sentLow) < 0.004f && Mathf.Abs(high - sentHigh) < 0.004f) return;
            if (low < 0.004f) low = 0f;
            if (high < 0.004f) high = 0f;
            pad.SetMotorSpeeds(low, high);
            MotorWrites++;
            sentLow = low; sentHigh = high;
            if (low > PeakLow) PeakLow = low;
            if (high > PeakHigh) PeakHigh = high;
        }

        /// <summary>Quit / domain teardown: every pad's motors off.</summary>
        internal static void ShutDown()
        {
            pulseCount = 0;
            shakeLevel = 0f;
            if (sentPad != null && sentPad.added) sentPad.SetMotorSpeeds(0f, 0f);
            sentLow = sentHigh = 0f;
            InputSystem.ResetHaptics();
        }
    }

    /// <summary>Hidden DontDestroyOnLoad driver of <see cref="Haptics"/>: wires the scene's player events and writes the motors.</summary>
    sealed class HapticsDriver : MonoBehaviour
    {
        PlayerInteractor interactor;
        TidyProgressTracker tracker;
        FirstPersonController controller;
        float nextFind;
        bool focus = true;

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            Application.quitting += Haptics.ShutDown;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            Application.quitting -= Haptics.ShutDown;
            Unwire();
            Haptics.ShutDown();
        }

        void OnApplicationFocus(bool has)
        {
            focus = has;
            if (!has) Haptics.Tick(controller, false); // stop now, not next frame
        }

        void OnApplicationPause(bool paused) { if (paused) Haptics.StopNow(); }

        void OnSceneLoaded(Scene s, LoadSceneMode m) { Unwire(); Haptics.StopNow(); nextFind = 0f; }
        void OnSceneUnloaded(Scene s) { Unwire(); Haptics.StopNow(); }

        void Unwire()
        {
            if (interactor) { interactor.PickedUp -= Haptics.OnPickedUp; interactor.Dropped -= Haptics.OnDropped; }
            if (tracker)
            {
                tracker.ItemPlaced -= OnItemPlaced;
                tracker.FixtureCompleted -= OnFixtureCompleted;
                tracker.RoomCompleted -= OnRoomCompleted;
                tracker.AllCompleted -= Haptics.OnAllCompleted;
            }
            interactor = null; tracker = null; controller = null;
        }

        static void OnItemPlaced(RoomZone r, TidySpot s, TidyItem item) => Haptics.OnSettled(item);
        static void OnFixtureCompleted(RoomZone r, DisplayFixture f) => Haptics.OnFixtureCompleted();
        static void OnRoomCompleted(RoomZone r) => Haptics.OnRoomCompleted();

        void LateUpdate()
        {
            if ((!interactor || !tracker || !controller) && Time.unscaledTime >= nextFind)
            {
                nextFind = Time.unscaledTime + 1f;
                if (!interactor)
                {
                    interactor = FindAnyObjectByType<PlayerInteractor>();
                    if (interactor) { interactor.PickedUp += Haptics.OnPickedUp; interactor.Dropped += Haptics.OnDropped; }
                }
                if (!tracker)
                {
                    tracker = FindAnyObjectByType<TidyProgressTracker>();
                    if (tracker)
                    {
                        tracker.ItemPlaced += OnItemPlaced;
                        tracker.FixtureCompleted += OnFixtureCompleted;
                        tracker.RoomCompleted += OnRoomCompleted;
                        tracker.AllCompleted += Haptics.OnAllCompleted;
                    }
                }
                if (!controller) controller = FindAnyObjectByType<FirstPersonController>();
            }
            Haptics.Tick(controller, focus && Application.isFocused);
        }
    }
}
