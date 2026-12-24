using System;
using System.Collections;
using System.Collections.Generic;
using TidyHero.Audio;
using TidyHero.Environment;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace TidyHero.World
{
    /// <summary>
    /// Random, purely visual world events seen through the windows: bird flocks, heroes flying by,
    /// distant explosions with smoke, a TV news helicopter, a colossal flying sky base, hero-vs-villain
    /// battles, a giant creature in the haze, a hero waving at the nearest window and rare weather changes.
    ///
    /// Several events can play at the same time without getting in each other's way:
    /// - Space: the HQ has four facades. Every event reserves one facade's sector (a 90° wedge) and keeps all
    ///   its motion inside it, so two events never share the same view. Weather is the only global event.
    /// - Sound: important one-shots (booms, screams, sirens, thunder, whooshes...) share one "foreground lane";
    ///   a sound from another event waits for a gap or is skipped. Continuous loops (rotor, drone, flock, rain)
    ///   are ducked so only one is in front at a time, and all loops dip under foreground sounds.
    /// All sounds are muffled for "high up, behind glass".
    /// </summary>
    public partial class WorldEventDirector : MonoBehaviour
    {
        public enum EventKind { Birds, Heroes, Explosion, Helicopter, SkyBase, Battle, Creature, HeroWave, Weather }

        [Header("Scene")]
        [SerializeField] Transform listener;
        [SerializeField] Vector3 hqCenter = new(0f, 0f, 12f);
        [SerializeField] Vector2 hqHalfSize = new(33f, 21f);
        [SerializeField] float streetLevel = -170f;
        [SerializeField] Vector3[] incidentSpots = Array.Empty<Vector3>();

        [Header("Look")]
        [SerializeField] Material particleMaterial;
        [SerializeField] Material glowMaterial;
        [SerializeField] Material birdMaterial;

        [Header("Vehicles")]
        [SerializeField] Transform helicopter;
        [SerializeField] Transform helicopterRotor;
        [SerializeField] Transform helicopterTailRotor;
        [SerializeField] Transform skyBase;
        [SerializeField] Transform[] skyBaseFans = Array.Empty<Transform>();

        [Header("Legacy waving hero (old OpenSCAD figure, only hidden; the hero figures are built at runtime)")]
        [SerializeField] Transform heroFigure;

        [Header("HQ glass (for the waving hero and rain on the windows)")]
        [SerializeField] Vector3[] glassStart = Array.Empty<Vector3>(); // (x, height, z)
        [SerializeField] Vector3[] glassEnd = Array.Empty<Vector3>();

        [Header("Weather")]
        [SerializeField] Light sun;

        [Header("Timing")]
        [SerializeField] float firstEventDelay = 35f;
        [SerializeField] Vector2 gapRange = new(12f, 35f);
        [SerializeField] int maxConcurrent = 3;
        [SerializeField] bool debugHotkeys = true;

        [Header("Audio")]
        [SerializeField, Range(0f, 2f)] float volume = 1f;
        [SerializeField, Range(0f, 1f)] float ambienceVolume = 0.35f;

        /// <summary>Own volume times the player's "Effects" setting (city and world events are effects).</summary>
        float Vol => volume * GameAudio.Effects;

        /// <summary>Raised when any event begins (e.g. for a future news ticker).</summary>
        public event Action<EventKind> EventStarted;

        AudioClip screamsClip, sirenClip, heliClip, whooshClip, flockClip, ambienceClip;
        AudioClip cheerClip, groanClip, windClip, rainClip, thunderClip, fogHornClip;
        AudioClip[] hornClips;
        AudioSource ambience;
        float sunNominal = 1f; // the sun's normal brightness, restored after storms and creature shadows

        Vector3 lastIncident;
        float lastIncidentTime = -9999f;
        bool heliBusy, skyBaseBusy, birdsBusy;

        // Minimum seconds between two runs of the same kind, earliest first appearance, pick weight.
        static readonly Dictionary<EventKind, (float cooldown, float earliest, float weight)> Rules = new()
        {
            { EventKind.Birds, (60f, 0f, 3f) },
            { EventKind.Heroes, (70f, 0f, 2.2f) },
            { EventKind.Explosion, (180f, 90f, 1.3f) },
            { EventKind.Helicopter, (120f, 0f, 1.8f) },
            { EventKind.SkyBase, (300f, 120f, 0.8f) },
            { EventKind.Battle, (150f, 90f, 1.2f) },
            { EventKind.Creature, (420f, 240f, 0.6f) },
            { EventKind.HeroWave, (120f, 45f, 1.5f) },
            { EventKind.Weather, (480f, 300f, 0.9f) },
        };
        readonly Dictionary<EventKind, float> lastRun = new();

        Vector3 ListenerPos => listener ? listener.position : hqCenter;

        // =====================================================================
        // Event context & facade sectors
        // =====================================================================

        /// <summary>One running event: its id (sound ownership) and the facade sector it owns.</summary>
        public sealed class EventContext
        {
            public int id;
            public EventKind kind;
            public int sideIndex = -1;
            public Vector3 side;
            public bool HasSide => sideIndex >= 0;
        }

        static readonly Vector3[] Sides = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
        readonly EventContext[] sideOwner = new EventContext[4];
        readonly List<EventContext> running = new();
        int nextEventId = 1;

        // =====================================================================
        // Lifecycle
        // =====================================================================

        void Awake()
        {
            screamsClip = CityAudio.Screams();
            sirenClip = CityAudio.Siren();
            heliClip = CityAudio.Helicopter();
            whooshClip = CityAudio.Whoosh();
            flockClip = CityAudio.Flock();
            PrepareSkyBaseAudio(); // engine loop + horn rendered on a worker (WorldEventDirector.SkyBase.cs)
            ambienceClip = CityAudio.CityAmbience();
            hornClips = new[] { CityAudio.Horn(11), CityAudio.Horn(12), CityAudio.Horn(13) };
            PrepareBattleAudio(); // the sky battle's 53 clips rendered on a worker (WorldEventDirector.BattleAudio.cs)
            cheerClip = CityAudio.Cheer();
            groanClip = CityAudio.CreatureGroan();
            windClip = CityAudio.WindGust();
            rainClip = CityAudio.Rain();
            thunderClip = CityAudio.Thunder();
            fogHornClip = CityAudio.FogHorn();
            PrepareCreatureAudio();
            PrepareExplosionAudio();

            sunNominal = sun ? sun.intensity : 1f;
            CreateMaterials();
            if (helicopter) helicopter.gameObject.SetActive(false);
            if (skyBase) skyBase.gameObject.SetActive(false);
            if (heroFigure) heroFigure.gameObject.SetActive(false);
            BuildFlock();
            CityMist.Ensure(transform, sun);
            // Course build: no Hall TV news or dashboard (city events are cut).
            // HallTv.Ensure(transform, this); // the hall's wall screen: HQ dashboard + SKY 88 NEWS breaks for these events
        }

        void Start()
        {
            ambience = gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(ambience, TidyHero.Audio.GameAudio.Bus.Ambience);
            ambience.clip = ambienceClip;
            ambience.loop = true;
            ambience.spatialBlend = 0f;
            ambience.volume = ambienceVolume * Vol;
            ambience.Play();

            // Course build: the city ambience bed, distant street horns and only the three outside events voiced by our own
            // Foley (CourseEvents): the sky duel, the hero flyby and the hero knocking on the glass.
            StartCoroutine(Schedule());
            StartCoroutine(StreetHorns());
            StartCoroutine(BattleAudioRoutine()); // battle voices + clips, then mixes them every frame
            StartCoroutine(PreloadEventAssets()); // hero / Tripo assets in the background (WorldEventDirector.Preload.cs)
            BuildRooftops();
        }

        void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!debugHotkeys || Keyboard.current == null) return;
            if (Keyboard.current.f1Key.wasPressedThisFrame) Trigger(EventKind.Birds);
            if (Keyboard.current.f2Key.wasPressedThisFrame) Trigger(EventKind.Heroes);
            if (Keyboard.current.f3Key.wasPressedThisFrame) Trigger(EventKind.Explosion);
            if (Keyboard.current.f4Key.wasPressedThisFrame) Trigger(EventKind.Helicopter);
            if (Keyboard.current.f5Key.wasPressedThisFrame) Trigger(EventKind.SkyBase);
            if (Keyboard.current.f6Key.wasPressedThisFrame) Trigger(EventKind.Battle);
            if (Keyboard.current.f7Key.wasPressedThisFrame) Trigger(EventKind.Creature);
            if (Keyboard.current.f8Key.wasPressedThisFrame) Trigger(EventKind.HeroWave);
            // F9 opens the developer event menu (WorldEventDevMenu).
#endif
        }

        void LateUpdate()
        {
            MixLoops();
            UpdateRainFx();
            UpdateRooftops();
        }

        // =====================================================================
        // Status for tools (developer menu)
        // =====================================================================

        /// <summary>True while at least one event is playing.</summary>
        public bool IsBusy => running.Count > 0;

        /// <summary>Manually requested events waiting for a free facade (or for the same kind to finish).</summary>
        public int QueuedCount { get; private set; }

        /// <summary>Stops the automatic random schedule (manual triggers still work).</summary>
        public bool SchedulerPaused { get; set; }

        public bool IsRunning(EventKind kind)
        {
            // a plain loop: the hall TV's news cam / replay recorder asks every frame (a capturing lambda allocated per call)
            for (int i = 0; i < running.Count; i++) if (running[i].kind == kind) return true;
            return false;
        }

        /// <summary>Human-readable list of running events and the facade each one uses.</summary>
        public string RunningSummary()
        {
            if (running.Count == 0) return "idle";
            var parts = new List<string>();
            foreach (EventContext c in running)
                parts.Add(c.HasSide ? $"{DisplayName(c.kind)} ({SideName(c.sideIndex)})"
                    : c.kind == EventKind.Weather ? $"Weather: {CurrentWeather} (whole sky)" : $"{DisplayName(c.kind)} (whole sky)");
            return string.Join(", ", parts);
        }

        public static string SideName(int index) => index switch { 0 => "north", 1 => "east", 2 => "south", _ => "west" };

        /// <summary>Seconds until the random schedule may pick this kind again (0 = ready).</summary>
        public float CooldownRemaining(EventKind kind)
        {
            (float cooldown, float earliest, float _) = Rules[kind];
            float wait = Mathf.Max(0f, earliest - Time.timeSinceLevelLoad);
            if (lastRun.TryGetValue(kind, out float t)) wait = Mathf.Max(wait, cooldown - (Time.time - t));
            return wait;
        }

        /// <summary>Whether the scene has what this event needs (models, rooftops, glass).</summary>
        public bool IsSupported(EventKind kind) => kind switch
        {
            EventKind.Explosion or EventKind.Battle => incidentSpots.Length > 0,
            EventKind.Helicopter => helicopter,
            EventKind.SkyBase => skyBase,
            EventKind.HeroWave => HeroFigure.Available && glassStart.Length > 0,
            _ => true,
        };

        /// <summary>Could this kind start right now (not already running, and a suitable facade is free)?</summary>
        public bool CanStartNow(EventKind kind)
        {
            if (!IsSupported(kind) || IsRunning(kind)) return false;
            if (kind == EventKind.Weather) return true;
            if (kind == EventKind.HeroWave) return sideOwner[NearestGlassSide()] == null;
            for (int i = 0; i < Sides.Length; i++)
                if (sideOwner[i] == null && SideSuits(kind, i)) return true;
            return false;
        }

        public static string DisplayName(EventKind kind) => kind switch
        {
            EventKind.Birds => "Bird flock",
            EventKind.Heroes => "Flying heroes",
            EventKind.Explosion => "Building explosion",
            EventKind.Helicopter => "News helicopter",
            EventKind.SkyBase => "Sky base",
            EventKind.Battle => "Hero vs. villain battle",
            EventKind.Creature => "Giant creature",
            EventKind.HeroWave => "Hero waving at the window",
            _ => "Weather change (storm, drizzle or fog)",
        };

        // =====================================================================
        // Scheduling
        // =====================================================================

        /// <summary>
        /// Start an event (debug keys, dev menu or other systems). If the same kind is already running or no
        /// suitable facade is free, it waits until it can start without overlapping anything.
        /// </summary>
        public void Trigger(EventKind kind) => StartCoroutine(RunEvent(kind));

        IEnumerator Schedule()
        {
            yield return new WaitForSeconds(firstEventDelay);
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(gapRange.x, gapRange.y));
                if (SchedulerPaused || running.Count >= maxConcurrent) continue;
                if (PickEvent(out EventKind kind)) StartCoroutine(RunEvent(kind));
            }
        }

        bool PickEvent(out EventKind kind)
        {
            var options = new List<(EventKind kind, float weight)>();
            float total = 0f;
            foreach (var pair in Rules)
            {
                float w = Available(pair.Key) ? pair.Value.weight : 0f;
                if (pair.Key == EventKind.HeroWave && w > 0f && DistanceToGlass(out _, out _) < 8f) w *= 2f; // standing at a window
                options.Add((pair.Key, w));
                total += w;
            }
            kind = EventKind.Birds;
            if (total <= 0f) return false;

            float roll = Random.value * total;
            foreach (var o in options)
            {
                roll -= o.weight;
                if (roll <= 0f && o.weight > 0f) { kind = o.kind; return true; }
            }
            return false;
        }

        /// <summary>Course build: the only events that run. Each is voiced by the team's own Foley recordings (OwnFoley): sword
        /// clash / hits / bone crack / swings in the sky duel, a swing whoosh on the flyby, hits as knocks on the glass.</summary>
        public static readonly EventKind[] CourseEvents = { EventKind.Battle, EventKind.Heroes, EventKind.HeroWave };

        bool Available(EventKind kind)
        {
            if (System.Array.IndexOf(CourseEvents, kind) < 0) return false;
            (float cooldown, float earliest, float _) = Rules[kind];
            if (Time.timeSinceLevelLoad < earliest) return false;
            if (lastRun.TryGetValue(kind, out float t) && Time.time - t < cooldown) return false;
            return CanStartNow(kind);
        }

        IEnumerator RunEvent(EventKind kind)
        {
            QueuedCount++;
            EventContext ctx;
            while (!TryBegin(kind, out ctx)) yield return new WaitForSeconds(0.5f);
            QueuedCount--;

            IEnumerator routine = kind switch
            {
                EventKind.Birds => BirdsEvent(ctx),
                EventKind.Heroes => HeroesEvent(ctx, null),
                EventKind.Explosion => ExplosionEvent(ctx),
                EventKind.Helicopter => HelicopterEvent(ctx, null),
                EventKind.SkyBase => SkyBaseEvent(ctx),
                EventKind.Battle => BattleEvent(ctx),
                EventKind.Creature => CreatureEvent(ctx),
                EventKind.HeroWave => HeroWaveEvent(ctx),
                _ => WeatherEvent(ctx),
            };
            yield return StartCoroutine(routine);
            End(ctx);
        }

        bool TryBegin(EventKind kind, out EventContext ctx)
        {
            ctx = null;
            if (!CanStartNow(kind)) return false;

            int side = -1;
            if (kind == EventKind.HeroWave) side = NearestGlassSide();
            else if (kind != EventKind.Weather) side = BestFreeSide(kind);
            if (kind != EventKind.Weather && side < 0) return false;

            ctx = new EventContext { id = nextEventId++, kind = kind, sideIndex = side, side = side >= 0 ? Sides[side] : Vector3.zero };
            if (side >= 0) sideOwner[side] = ctx;
            running.Add(ctx);
            lastRun[kind] = Time.time;
            EventStarted?.Invoke(kind);
            return true;
        }

        void End(EventContext ctx)
        {
            if (ctx.HasSide && sideOwner[ctx.sideIndex] == ctx) sideOwner[ctx.sideIndex] = null;
            running.Remove(ctx);
        }

        /// <summary>Free facade that suits the event, preferring where the player is looking / standing.</summary>
        int BestFreeSide(EventKind kind)
        {
            Vector3 p = ListenerPos - hqCenter;
            Vector3 fwd = listener ? Vector3.ProjectOnPlane(listener.forward, Vector3.up).normalized : Vector3.forward;
            int best = -1;
            float bestScore = float.MinValue;
            for (int i = 0; i < Sides.Length; i++)
            {
                if (sideOwner[i] != null || !SideSuits(kind, i)) continue;
                float toFacade = HalfDepth(Sides[i]) - Vector3.Dot(p, Sides[i]);
                float score = Vector3.Dot(fwd, Sides[i]) * 1.2f + Mathf.Clamp01(1f - toFacade / 30f) + Random.Range(0f, 0.3f);
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        bool SideSuits(EventKind kind, int sideIndex) => kind switch
        {
            EventKind.Explosion => SpotsInSide(sideIndex, 950f).Count > 0,
            EventKind.Battle => SpotsInSide(sideIndex, 520f).Count > 0,
            EventKind.Creature => CreatureSideOk(sideIndex),
            _ => true,
        };

        // =====================================================================
        // Placement helpers
        // =====================================================================

        /// <summary>Distance from the HQ center to the facade on this side.</summary>
        float HalfDepth(Vector3 side) => Mathf.Abs(side.x) > 0.5f ? hqHalfSize.x : hqHalfSize.y;

        Vector3 FacadePoint(Vector3 side) =>
            hqCenter + new Vector3(side.x * hqHalfSize.x, 0f, side.z * hqHalfSize.y);

        static Vector3 Across(Vector3 side) => Vector3.Cross(Vector3.up, side);

        /// <summary>
        /// A point inside a facade's 90° sector: <paramref name="outFromFacade"/> meters out from the glass,
        /// <paramref name="acrossFrac"/> in [-1, 1] across the wedge (kept under ~40° so it never reaches the
        /// neighboring sector), at height <paramref name="y"/>.
        /// </summary>
        Vector3 SectorPoint(Vector3 side, float outFromFacade, float acrossFrac, float y)
        {
            float outward = HalfDepth(side) + outFromFacade;
            float across = Mathf.Clamp(acrossFrac, -1f, 1f) * outward * 0.82f;
            return hqCenter + side * outward + Across(side) * across + Vector3.up * y;
        }

        /// <summary>Legacy helper for events that only need a direction (lightning, rainbow).</summary>
        Vector3 ViewSide()
        {
            Vector3 p = ListenerPos - hqCenter;
            Vector3 fwd = listener ? Vector3.ProjectOnPlane(listener.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 best = Vector3.forward;
            float bestScore = float.MinValue;
            foreach (Vector3 side in Sides)
            {
                float toFacade = HalfDepth(side) - Vector3.Dot(p, side);
                float score = Vector3.Dot(fwd, side) * 1.2f + Mathf.Clamp01(1f - toFacade / 30f);
                if (score > bestScore) { bestScore = score; best = side; }
            }
            return best;
        }

        List<Vector3> SpotsInSide(int sideIndex, float maxDistance)
        {
            var list = new List<Vector3>();
            Vector3 side = Sides[sideIndex];
            foreach (Vector3 s in incidentSpots)
            {
                Vector3 flat = new(s.x - hqCenter.x, 0f, s.z - hqCenter.z);
                float dist = flat.magnitude;
                if (dist < 230f || dist > maxDistance) continue;
                if (Vector3.Dot(flat / dist, side) > 0.78f) list.Add(s); // well inside the 90° wedge
            }
            return list;
        }

        Vector3 PickIncidentSpot(EventContext ctx, float maxDistance)
        {
            List<Vector3> candidates = SpotsInSide(ctx.sideIndex, maxDistance);
            if (candidates.Count == 0) candidates.AddRange(incidentSpots);
            return candidates[Random.Range(0, candidates.Count)];
        }

        Vector3 StreetPointNear(Vector3 spot, float radius)
        {
            Vector2 r = Random.insideUnitCircle * radius;
            return new Vector3(spot.x + r.x, streetLevel + 2f, spot.z + r.y);
        }

        /// <summary>Which facade's glass the player is closest to.</summary>
        int NearestGlassSide()
        {
            DistanceToGlass(out _, out Vector3 outward);
            return SideIndexOf(outward);
        }

        static int SideIndexOf(Vector3 dir)
        {
            int best = 0;
            float bestDot = float.MinValue;
            for (int i = 0; i < Sides.Length; i++)
            {
                float d = Vector3.Dot(dir, Sides[i]);
                if (d > bestDot) { bestDot = d; best = i; }
            }
            return best;
        }

        /// <summary>Pushes a point out of the HQ tower (with a margin) so nothing flies through the building.</summary>
        static Vector3 KeepOutsideHq(Vector3 p, float margin)
        {
            p = PushOutOfBox(p, new Vector3(-33f, -171f, 1f), new Vector3(33f, 8.6f, 33f), margin);   // main floor + tower
            p = PushOutOfBox(p, new Vector3(-7f, -171f, -12.4f), new Vector3(7f, 4.4f, 1f), margin);  // reception + elevator
            return p;
        }

        static Vector3 PushOutOfBox(Vector3 p, Vector3 min, Vector3 max, float m)
        {
            min -= Vector3.one * m;
            max += Vector3.one * m;
            if (p.x <= min.x || p.x >= max.x || p.y <= min.y || p.y >= max.y || p.z <= min.z || p.z >= max.z) return p;
            float toMinX = p.x - min.x, toMaxX = max.x - p.x, toMinZ = p.z - min.z, toMaxZ = max.z - p.z, toTop = max.y - p.y;
            float best = Mathf.Min(Mathf.Min(toMinX, toMaxX), Mathf.Min(Mathf.Min(toMinZ, toMaxZ), toTop));
            if (best == toMinX) p.x = min.x;
            else if (best == toMaxX) p.x = max.x;
            else if (best == toMinZ) p.z = min.z;
            else if (best == toMaxZ) p.z = max.z;
            else p.y = max.y;
            return p;
        }

        // =====================================================================
        // Audio: one foreground lane + ducked loops
        // =====================================================================

        struct LaneSlot { public float start, end; public int owner; }
        readonly List<LaneSlot> lane = new();
        readonly List<AudioSource> sfxPool = new();
        readonly List<float> sfxBusyUntil = new();
        readonly List<(int owner, float volume)> sfxMix = new(); // who plays on each pooled source, at what volume
        int blastOwner = -1;        // the explosion whose boom everything else steps back for
        float blastUntil = -1f, blastDuck = 1f;

        /// <summary>
        /// Books a time window on the foreground lane. Sounds of the same event may overlap each other;
        /// sounds of different events never do. Returns the start time, or -1 if it would have to wait too long.
        /// </summary>
        float BookLane(int owner, float start, float length, float maxWait)
        {
            float now = Time.time;
            lane.RemoveAll(s => s.end < now);
            float t = start;
            for (int guard = 0; guard < 32; guard++)
            {
                bool moved = false;
                foreach (LaneSlot s in lane)
                {
                    if (s.owner == owner || s.end <= t || s.start >= t + length) continue;
                    t = s.end + 0.2f;
                    moved = true;
                }
                if (!moved) break;
            }
            if (t - start > maxWait) return -1f;
            lane.Add(new LaneSlot { start = t, end = t + length, owner = owner });
            return t;
        }

        int LaneOwnerNow()
        {
            float now = Time.time;
            if (now < blastUntil) return blastOwner; // a boom is the foreground, whatever the lane says
            foreach (LaneSlot s in lane)
                if (s.start <= now && s.end >= now) return s.owner;
            return -1;
        }

        /// <summary>
        /// One-shot 3D sound that reaches the listener after the speed-of-sound delay, through the
        /// foreground lane. Returns false if it was skipped to avoid talking over another event.
        /// </summary>
        bool PlayAt(EventContext ctx, AudioClip clip, Vector3 pos, float vol, float minDist, float maxDist,
                    float pitch = 1f, float extraDelay = 0f, float maxWait = 2.5f)
        {
            int owner = ctx?.id ?? 0;
            float arrive = Time.time + Vector3.Distance(pos, ListenerPos) / 343f + extraDelay;
            float length = clip.length / Mathf.Max(0.1f, pitch) * 0.85f; // the last echo tail may overlap
            float start = BookLane(owner, arrive, length, maxWait);
            if (start < 0f) return false;

            int index = -1;
            for (int i = 0; i < sfxPool.Count; i++)
                if (Time.time > sfxBusyUntil[i]) { index = i; break; }
            if (index < 0)
            {
                var go = new GameObject("WorldSfx");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                TidyHero.Audio.GameAudio.Route(src, TidyHero.Audio.GameAudio.Bus.Ambience);
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.dopplerLevel = 0f;
                sfxPool.Add(src);
                sfxBusyUntil.Add(0f);
                sfxMix.Add(default);
                index = sfxPool.Count - 1;
            }

            AudioSource s = sfxPool[index];
            s.transform.position = pos;
            s.clip = clip;
            sfxMix[index] = (owner, Mathf.Min(1f, vol * Vol)); // AudioSource clamps at 1
            s.volume = sfxMix[index].volume * (owner == blastOwner ? 1f : blastDuck);
            s.pitch = pitch;
            s.minDistance = minDist;
            s.maxDistance = maxDist;
            s.PlayDelayed(start - Time.time);
            sfxBusyUntil[index] = start + clip.length / Mathf.Max(0.1f, pitch) + 0.1f;
            return true;
        }

        /// <summary>One-shot that travels with a moving object (whoosh, wind gust), also through the lane.</summary>
        bool PlayAttached(EventContext ctx, GameObject go, AudioClip clip, float vol, float minDist, float maxDist, float doppler, float maxWait = 0.6f)
        {
            float start = BookLane(ctx?.id ?? 0, Time.time, clip.length * 0.85f, maxWait);
            if (start < 0f) return false;
            var s = go.GetComponent<AudioSource>();
            if (!s) s = go.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(s, TidyHero.Audio.GameAudio.Bus.Ambience);
            s.clip = clip;
            s.loop = false;
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = minDist;
            s.maxDistance = maxDist;
            s.dopplerLevel = doppler;
            s.volume = vol * Vol;
            s.PlayDelayed(start - Time.time);
            return true;
        }

        /// <summary>A continuous event sound (rotor, drone, flock, rain). Mixed every frame by <see cref="MixLoops"/>.</summary>
        sealed class LoopSound
        {
            public AudioSource source;
            public int owner, priority;
            public float baseVolume, fade = 1f, current;
            public bool stopped;
            /// <summary>Background bed (rain): never ducked by other events and never ducks them, so it stays steady.</summary>
            public bool ambient;
        }

        readonly List<LoopSound> loops = new();

        LoopSound StartLoop(EventContext ctx, GameObject go, AudioClip clip, float vol, float minDist, float maxDist,
                            float doppler, int priority, bool spatial = true)
        {
            var src = go.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(src, TidyHero.Audio.GameAudio.Bus.Ambience);
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = spatial ? 1f : 0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = doppler;
            src.volume = 0f;
            src.Play();
            var loop = new LoopSound { source = src, owner = ctx?.id ?? 0, priority = priority, baseVolume = vol };
            loops.Add(loop);
            return loop;
        }

        void StopLoop(LoopSound loop)
        {
            if (loop == null || loop.stopped) return;
            loop.stopped = true;
            loops.Remove(loop);
            if (loop.source) Destroy(loop.source);
        }

        /// <summary>
        /// Only one event loop is in front at a time (highest priority, then oldest); the others are ducked.
        /// Every loop and the city ambience dip while another event owns the foreground lane.
        /// </summary>
        void MixLoops()
        {
            int laneOwner = LaneOwnerNow();
            LoopSound top = null;
            foreach (LoopSound l in loops)
                if (!l.ambient && l.fade > 0.05f && (top == null || l.priority > top.priority)) top = l;

            float dt = Time.deltaTime;
            // A boom owns the mix for its first seconds: other events' one-shots dip under it (its own screams don't).
            float duckTo = Time.time < blastUntil ? 0.35f : 1f;
            if (!Mathf.Approximately(blastDuck, duckTo))
            {
                blastDuck = Mathf.MoveTowards(blastDuck, duckTo, dt * (duckTo < blastDuck ? 6f : 0.7f));
                for (int i = 0; i < sfxPool.Count; i++)
                    if (sfxMix[i].owner != blastOwner) sfxPool[i].volume = sfxMix[i].volume * blastDuck;
            }
            foreach (LoopSound l in loops)
            {
                if (!l.source) continue;
                float target = l.baseVolume * Vol * l.fade;
                if (!l.ambient)
                {
                    if (laneOwner >= 0 && laneOwner != l.owner) target *= 0.3f;
                    if (top != null && l != top && l.owner != top.owner) target *= 0.35f;
                }
                l.current = Mathf.MoveTowards(l.current, target, dt * 1.2f);
                l.source.volume = l.current;
            }

            if (ambience)
            {
                float target = ambienceVolume * Vol * (laneOwner >= 0 ? 0.6f : 1f);
                ambience.volume = Mathf.MoveTowards(ambience.volume, target, dt * 0.5f);
            }
        }

        IEnumerator StreetHorns()
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(14f, 45f));
                Vector3 p = StreetPointNear(hqCenter + Sides[Random.Range(0, 4)] * 150f, 220f);
                // Background detail: never waits, simply skipped if an event is speaking.
                PlayAt(null, hornClips[Random.Range(0, hornClips.Length)], p, 0.55f, 40f, 900f, Random.Range(0.9f, 1.1f), 0f, 0f);
            }
        }
    }
}
