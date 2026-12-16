using System.Collections.Generic;
using TidyHero.Tidy;
using TidyHero.Upgrades.Dog;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TidyHero.Environment
{
    /// <summary>
    /// Shadow budget and shadow quality (Settings > SHADOWS: LOW / MEDIUM / HIGH).
    ///
    /// Every lamp the scene builder makes is a real light; the ones over the display racks and the heap are spot
    /// lights that cast soft shadows (BlockoutBuilder.Lighting.cs). Each shadowed spot renders all items in its cone
    /// into the shadow atlas, so not every lamp can keep its shadow. Rules (owner playtest: "shadows and parts vanish
    /// when I walk away and pop back when I come closer"):
    /// - Key lights (<see cref="KeyLightName"/>, the hall's sky light from the dome) always keep their shadows on
    ///   Medium/High: they are the whole heap's shadow. They used to compete with the hall's ring spots for a budget
    ///   of 2 and lost it whenever the player stood in the south half of the hall, so the whole heap lost its shadows.
    /// - Who gets a shadow depends on where the camera is, not on what is in view at that moment, as a continuous weight
    ///   (owner playtest: "when I walk looking at the lamps they seem to turn on and off": the two nearest lamps of the
    ///   room and the ten nearest racks in view swapped their shadows 3-5 m in front of the player, about one lamp and
    ///   three racks per second in the armory, each changing up to 6-10 % of the picture within 0.6 s).
    ///   Every ceiling lamp casts shadows near the camera and fades with distance (<see cref="LampFadeHigh"/>) and with the
    ///   distance to its room (<see cref="RoomFade"/>); racks fade at <see cref="RackFadeHigh"/>. If more than the budget
    ///   are in reach, the weight runs down to 0 at the distance of the first one left out (<see cref="BudgetFade"/>), so
    ///   a swap always happens at weight 0. Lights behind the camera cost nothing (URP culls them).
    /// - Rack lights ("Raf Işığı") light at full strength up to 24 m (the old 8-11 m cut switched whole racks dark in
    ///   plain view) and only dim out gently by 34 m, across the floor (<see cref="RackLightFar"/>, Forward+ limit); the
    ///   dimming is set every frame (every 0.15 s it stepped by up to 5 %).
    /// - The hall's shadowed ring spots keep their shadows in the whole hall (room weight only).
    /// - Every change is also limited to a <see cref="FadeSeconds"/> cross-fade (fast turns); a teleport or a settings change snaps.
    /// Low: no lamp shadows at all (constant, so nothing pops), only the sun.
    ///
    /// Quality also scales the sun (main light) shadows on the active URP asset, in memory only: the Editor puts the
    /// original values back when Play mode ends, so the asset on disk is never changed by playing. The sun's shadow
    /// distance is <see cref="SunShadowDistance"/> on every level: past it the sun is unshadowed and floods the rooms
    /// (the ceilings only keep it out through the shadow map), and the tower is 66 m across.
    /// </summary>
    public class LampShadows : MonoBehaviour
    {
        public const int Low = 0, Medium = 1, High = 2;

        /// <summary>Sun shadow distance on every level: covers the longest view inside the tower (armory to lab).</summary>
        public const float SunShadowDistance = 80f;

        /// <summary>Current level (set through <see cref="ApplyQuality"/>).</summary>
        public static int Quality { get; private set; } = High;

        static LampShadows instance;

        struct Lamp
        {
            public Light light;
            public LightShadows shadows;
            public float strength;   // authored shadow strength
            public float intensity;  // authored light intensity
            public Bounds room;
            public DisplayFixture fixture; // the rack of a rack light
            public bool rack;        // a fixture's display light ("Raf Işığı"), not a ceiling lamp
            public bool key;         // always shadowed on Medium/High
            public bool ring;        // hall ring spot: room weight only
            public float target;     // 0..1, wanted share of the shadow
            public float current;    // 0..1, cross-faded toward target
        }
        readonly List<Lamp> lamps = new();
        Vector3 lastPos;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            Quality = High;
#if UNITY_EDITOR
            saved = false;
#endif
        }

        /// <summary>Shadowed lamps registered so far (test hook).</summary>
        public static int LampCount => instance ? instance.lamps.Count : 0;
        /// <summary>Lamps casting shadows right now (test hook).</summary>
        public static int ShadowedNow
        {
            get
            {
                if (!instance) return 0;
                int n = 0;
                foreach (Lamp l in instance.lamps) if (l.light && l.light.shadows != LightShadows.None) n++;
                return n;
            }
        }

        void Awake()
        {
            instance = this;
            foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (l.type == LightType.Directional || l.shadows == LightShadows.None) continue;
                RoomZone zone = l.GetComponentInParent<RoomZone>();
                Bounds b = zone ? zone.Bounds : new Bounds(l.transform.position, Vector3.one * 16f);
                bool rack = l.name == RackLightName;
                if (rack && !l.enabled) l.enabled = true; // scenes built before the fade was removed
                lamps.Add(new Lamp
                {
                    light = l, shadows = l.shadows, strength = l.shadowStrength, intensity = l.intensity, room = b, rack = rack,
                    fixture = rack ? l.GetComponentInParent<DisplayFixture>() : null,
                    key = l.name == KeyLightName, ring = l.name == RingLightName, target = 0f, current = 0f,
                });
                l.shadows = LightShadows.None;
            }
            AssignRackLayers();
            LampLenses.Build(transform);
            Refresh();
            // Start in the settled state: no fade-in of every shadow on the first frames.
            for (int i = 0; i < lamps.Count; i++) { Lamp l = lamps[i]; l.current = l.target; lamps[i] = l; }
            ApplyStrengths(0f);
        }

        // Every Awake has run (MessGenerator made the items): they are the only shadow casters of the rack lights.
        void Start()
        {
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Include)) r.renderingLayerMask |= LampShadowLayer;
            TagRackShadowCasters();
            foreach (Lamp l in lamps)
            {
                if (!l.fixture) continue;
                l.fixture.SlotsChanged += TagRackItems;
                TagRackItems(l.fixture);
            }
        }

        void OnDestroy()
        {
            foreach (Lamp l in lamps) if (l.fixture) l.fixture.SlotsChanged -= TagRackItems;
            if (instance == this) instance = null;
        }

        /// <summary>
        /// Puts every loose item's renderers on <see cref="RackShadowLayer"/> (on top of Default, so every other light still
        /// lights them and gets their shadows). The rack lights cast shadows from items only (custom shadow layers, set by
        /// the scene builder): the fixtures' shelves and cradles let their light through, the items still throw shadows.
        /// Once an item has settled on a rack it moves to that rack's own layer (<see cref="AssignRackLayers"/>), so only its
        /// rack's light renders it (25 items per shadow map instead of every rack within 4-5 m, ~5x fewer draws).
        /// </summary>
        public static void TagRackShadowCasters()
        {
            foreach (TidyItem item in FindObjectsByType<TidyItem>(FindObjectsInactive.Include))
            {
                item.GetComponentsInChildren(true, rendererBuffer);
                foreach (Renderer r in rendererBuffer) r.renderingLayerMask |= RackShadowLayer;
            }
            rendererBuffer.Clear();
        }

        static readonly List<Renderer> rendererBuffer = new();
        readonly Dictionary<DisplayFixture, uint> rackLayers = new();
        readonly Dictionary<DisplayFixture, TidyItem[]> rackItems = new();

        /// <summary>Rendering layer of the rack lights' shadow casters (bit 5, "Light Layer 5"): the loose items.</summary>
        public const uint RackShadowLayer = 1u << 5;
        /// <summary>Rendering layer of the ceiling lamps' and ring spots' shadow casters (bit 6): everything but the items on
        /// racks (a full room's racks were most of a lamp's ~1,000-2,000 draws; they stand under canopies and have their own
        /// light's shadows). Set in Start on all renderers; whatever is created later must be tagged (Freckles is).</summary>
        public const uint LampShadowLayer = 1u << 6;
        const int FirstRackBit = 8, RackBits = 20; // 8..27: the racks' own layers, reused by racks far apart

        /// <summary>One rendering layer per rack, reused only by racks out of reach; its light casts shadows from that + loose items.</summary>
        void AssignRackLayers()
        {
            var used = new List<(Vector3 p, int bit)>();
            var free = new float[RackBits];
            foreach (Lamp l in lamps)
            {
                if (!l.rack && !l.key)
                {
                    UniversalAdditionalLightData lampData = l.light.GetUniversalAdditionalLightData();
                    lampData.customShadowLayers = true;
                    lampData.shadowRenderingLayers = LampShadowLayer;
                }
                if (!l.fixture) continue;
                Vector3 p = l.fixture.transform.position;
                for (int b = 0; b < RackBits; b++) free[b] = float.MaxValue;
                foreach ((Vector3 q, int bit) in used) free[bit] = Mathf.Min(free[bit], (q - p).sqrMagnitude);
                int best = 0;
                for (int b = 1; b < RackBits; b++) if (free[b] > free[best]) best = b;
                used.Add((p, best));
                uint layer = 1u << (FirstRackBit + best);
                rackLayers[l.fixture] = layer;
                UniversalAdditionalLightData data = l.light.GetUniversalAdditionalLightData();
                data.customShadowLayers = true;
                data.shadowRenderingLayers = RackShadowLayer | layer;
            }
        }

        /// <summary>Freckles (created when gameplay starts) casts ceiling-lamp shadows too; again a bit later for parts he builds late.</summary>
        void TagDog()
        {
            FrecklesDog dog = FrecklesDog.Instance;
            if (!dog || (dog == taggedDog && Time.unscaledTime < retagDog)) return;
            retagDog = dog == taggedDog ? float.MaxValue : Time.unscaledTime + 5f;
            taggedDog = dog;
            dog.GetComponentsInChildren(true, rendererBuffer);
            foreach (Renderer r in rendererBuffer) r.renderingLayerMask |= LampShadowLayer;
            rendererBuffer.Clear();
        }

        FrecklesDog taggedDog;
        float retagDog;

        /// <summary>Settled items of a rack go to the rack's own shadow layer.</summary>
        void TagRackItems(DisplayFixture f)
        {
            if (!rackLayers.TryGetValue(f, out uint layer)) return;
            if (!rackItems.TryGetValue(f, out TidyItem[] tagged)) rackItems[f] = tagged = new TidyItem[f.SlotCount];
            for (int i = 0; i < tagged.Length; i++)
            {
                TidyItem item = f.IsSettled(i) ? f.OccupantAt(i) : null;
                if (!item || item == tagged[i]) continue;
                tagged[i] = item;
                item.GetComponentsInChildren(true, rendererBuffer);
                foreach (Renderer r in rendererBuffer) r.renderingLayerMask = (r.renderingLayerMask & ~(RackShadowLayer | LampShadowLayer)) | layer;
                rendererBuffer.Clear();
            }
        }

        void Update()
        {
            Camera cam = Camera.main;
            if (!cam) return;
            TagDog();
            Refresh();
            // Teleport (portal, loading, title camera): nothing to cross-fade from.
            Vector3 p = cam.transform.position;
            bool jumped = (p - lastPos).sqrMagnitude > 9f;
            lastPos = p;
            ApplyStrengths(jumped ? 0f : Time.unscaledDeltaTime);
        }

        /// <summary>Cross-fades each lamp's shadow strength toward its target; a lamp at 0 stops rendering its shadow map.</summary>
        void ApplyStrengths(float dt)
        {
            float step = dt / FadeSeconds;
            for (int i = 0; i < lamps.Count; i++)
            {
                Lamp l = lamps[i];
                if (!l.light) continue;
                if (dt <= 0f) l.current = l.target;
                else if (l.current != l.target) l.current = Mathf.MoveTowards(l.current, l.target, step);
                lamps[i] = l;
                LightShadows want = l.current > 0.004f ? l.shadows : LightShadows.None;
                if (l.light.shadows != want) l.light.shadows = want;
                if (want != LightShadows.None)
                {
                    float s = l.strength * Mathf.SmoothStep(0f, 1f, l.current);
                    if (!Mathf.Approximately(l.light.shadowStrength, s)) l.light.shadowStrength = s;
                }
            }
        }

        void Refresh()
        {
            Camera cam = Camera.main;
            if (!cam) return;
            Vector3 p = cam.transform.position, fwd = cam.transform.forward;
            fwd.y = 0f;
            fwd.Normalize();
            bool high = Quality >= High, off = Quality <= Low;

            for (int pass = 0; pass < 2; pass++)
            {
                bool racks = pass == 1;
                int budget = racks ? (high ? MaxRacksHigh : MaxRacksMedium) : high ? MaxLampsHigh : MaxLampsMedium;
                Vector2 fade = racks ? (high ? RackFadeHigh : RackFadeMedium) : high ? LampFadeHigh : LampFadeMedium;
                ranked.Clear();
                for (int i = 0; i < lamps.Count; i++)
                {
                    Lamp l = lamps[i];
                    if (!l.light || l.rack != racks || l.key || l.ring) continue;
                    l.target = 0f;
                    lamps[i] = l;
                    Vector3 to = l.light.transform.position - p;
                    float d = to.magnitude;
                    if (off || d >= fade.y) continue;
                    if (racks)
                    {
                        // A rack well outside the view counts as further away (smoothly, between 65 and 100 degrees off
                        // the view's heading; the picture ends at ~50), so the budget goes to the racks one can see.
                        to.y = 0f;
                        float c = Vector3.Dot(to, fwd) / Mathf.Max(to.magnitude, 0.01f);
                        d *= Mathf.Lerp(2.2f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.17f, 0.42f, c)));
                    }
                    if (d < fade.y) ranked.Add((d, i));
                }
                ranked.Sort(ByDistance);
                float cut = ranked.Count > budget ? ranked[budget].d : float.MaxValue; // the nearest one left out
                for (int r = 0; r < ranked.Count && r < budget; r++)
                {
                    (float d, int i) = ranked[r];
                    Lamp l = lamps[i];
                    float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fade.x, fade.y, d));
                    if (cut < float.MaxValue) w = Mathf.Min(w, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cut, cut * (1f - BudgetFade), d)));
                    l.target = racks ? w : w * RoomWeight(l.room, p);
                    lamps[i] = l;
                }
            }

            for (int i = 0; i < lamps.Count; i++)
            {
                Lamp l = lamps[i];
                if (!l.light) continue;
                // Key lights: always on Medium/High (URP itself skips the shadow map when the light is out of view).
                if (l.key || l.ring)
                {
                    l.target = off ? 0f : l.key ? 1f : RoomWeight(l.room, p);
                    lamps[i] = l;
                }
                // Rack lights across the tower: a long, gentle fade (24 -> 34 m) keeps the visible light count under
                // Forward+'s 256 (corner views across the whole floor reached 255 with every rack light on; past 256 URP
                // silently drops the weakest, which are exactly these).
                else if (l.rack)
                {
                    float d = Vector3.Distance(l.light.transform.position, p);
                    float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RackLightFar.x, RackLightFar.y, d));
                    bool on = k > 0.001f;
                    if (l.light.enabled != on) l.light.enabled = on;
                    float want = l.intensity * k;
                    if (on && !Mathf.Approximately(l.light.intensity, want)) l.light.intensity = want;
                }
            }
        }

        public const string RackLightName = "Raf Işığı";
        /// <summary>Lights that always keep their shadows on Medium/High (the hall's sky light through the dome).</summary>
        public const string KeyLightName = "Kubbe Gök Işığı";

        public const string RingLightName = "Halka Işığı";

        /// <summary>Shortest time for a shadow to fade in or out.</summary>
        public const float FadeSeconds = 0.4f;

        /// <summary>Rack-light shadows fade out between these camera distances (m): there they are a few pixels.</summary>
        static readonly Vector2 RackFadeHigh = new(8f, 13f), RackFadeMedium = new(5f, 9f);

        /// <summary>Ceiling-lamp shadows fade out between these camera distances (m): beyond, a lamp's shadow changes < 0.2 % of the view.</summary>
        static readonly Vector2 LampFadeHigh = new(7f, 11f), LampFadeMedium = new(4.5f, 7.5f);

        /// <summary>Lamps of another room fade out between these distances (m) from the camera to that room.</summary>
        static readonly Vector2 RoomFade = new(1f, 5f);

        /// <summary>Share of the cut-off distance over which the last budgeted lights run down to 0.</summary>
        const float BudgetFade = 0.35f;

        /// <summary>Rack lights themselves dim out between these camera distances (m): only racks across the floor.</summary>
        static readonly Vector2 RackLightFar = new(24f, 34f);

        /// <summary>
        /// Shadowed lights at once besides the key and ring lights. The cost is the number of shadow maps, not their draws:
        /// ~0.2 ms of main thread per map in the Editor (caster culling), whatever is in it and at any resolution.
        /// </summary>
        public const int MaxLampsHigh = 5, MaxLampsMedium = 3, MaxRacksHigh = 10, MaxRacksMedium = 5;

        readonly List<(float d, int i)> ranked = new();
        static readonly System.Comparison<(float d, int i)> ByDistance = (a, b) => a.d.CompareTo(b.d);

        /// <summary>1 inside the lamp's room, running down to 0 at <see cref="RoomFade"/>.y meters outside it.</summary>
        static float RoomWeight(Bounds b, Vector3 p)
        {
            Vector3 min = b.min, max = b.max;
            float dx = Mathf.Max(0f, min.x - p.x, p.x - max.x), dz = Mathf.Max(0f, min.z - p.z, p.z - max.z);
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RoomFade.x, RoomFade.y, Mathf.Sqrt(dx * dx + dz * dz)));
        }

        // ---------------- Sun shadows on the active URP asset ----------------

        /// <summary>Applies a shadow level (0 Low, 1 Medium, 2 High): sun cascades / map size, lamp shadows.</summary>
        public static void ApplyQuality(int level)
        {
            Quality = Mathf.Clamp(level, Low, High);
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                Remember(urp);
                // Same distance on every level (see class summary); the near cascades keep their size in meters.
                urp.shadowDistance = SunShadowDistance;
                switch (Quality)
                {
                    case Low:
                        // Sun only: two cascades, small map (softer far shadows, never missing ones).
                        urp.shadowCascadeCount = 2;
                        urp.cascade2Split = 12f / SunShadowDistance;
                        urp.mainLightShadowmapResolution = 2048;
                        urp.additionalLightsShadowmapResolution = 1024;
                        break;
                    case Medium:
                        urp.shadowCascadeCount = 3;
                        urp.cascade3Split = new Vector2(4.8f, 16f) / SunShadowDistance;
                        urp.mainLightShadowmapResolution = 2048;
                        // 4096 like High: in 2048 the hall's 2048 px sky shadow made URP halve every other lamp's map
                        // whenever it came into view.
                        urp.additionalLightsShadowmapResolution = 4096;
                        break;
                    default:
                        urp.shadowCascadeCount = 4;
                        urp.cascade4Split = new Vector3(2.8f, 8f, 22f) / SunShadowDistance;
                        urp.mainLightShadowmapResolution = 2048;
                        urp.additionalLightsShadowmapResolution = 4096;
                        break;
                }
            }
            if (!instance) return;
            instance.Refresh();
            instance.ApplyStrengths(0f); // a settings change snaps
        }

#if UNITY_EDITOR
        static bool saved;
        static UniversalRenderPipelineAsset savedAsset;
        static int savedCascades, savedMainRes, savedAddRes;
        static float savedDistance, savedSplit2;
        static Vector2 savedSplit3;
        static Vector3 savedSplit4;
#endif

        static void Remember(UniversalRenderPipelineAsset urp)
        {
#if UNITY_EDITOR
            if (saved) return;
            saved = true;
            savedAsset = urp;
            savedCascades = urp.shadowCascadeCount;
            savedDistance = urp.shadowDistance;
            savedSplit2 = urp.cascade2Split;
            savedSplit3 = urp.cascade3Split;
            savedSplit4 = urp.cascade4Split;
            savedMainRes = urp.mainLightShadowmapResolution;
            savedAddRes = urp.additionalLightsShadowmapResolution;
            Application.quitting += RestoreAsset;
#endif
        }

#if UNITY_EDITOR
        static void RestoreAsset()
        {
            Application.quitting -= RestoreAsset;
            if (!saved || !savedAsset) return;
            savedAsset.shadowCascadeCount = savedCascades;
            savedAsset.shadowDistance = savedDistance;
            savedAsset.cascade2Split = savedSplit2;
            savedAsset.cascade3Split = savedSplit3;
            savedAsset.cascade4Split = savedSplit4;
            savedAsset.mainLightShadowmapResolution = savedMainRes;
            savedAsset.additionalLightsShadowmapResolution = savedAddRes;
            saved = false;
        }
#endif
    }
}
