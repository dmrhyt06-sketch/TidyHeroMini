using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Environment
{
    /// <summary>
    /// Low mist banks drifting between the city's towers, far below the HQ floor: a few huge horizontal layers drawn
    /// with Resources/Shaders/CityMist (procedural noise, soft against the towers, run through the scene fog).
    /// Created at runtime by <c>WorldEventDirector</c> (<see cref="Ensure"/>), so the scene needs no rebuild.
    ///
    /// One value drives it: <see cref="Amount"/> (0 = a few wisps .. 1 = a closed cloud sea), easing toward the
    /// weather's <see cref="Target"/> (or the F9 menu's <see cref="Override"/>). Like the rain it is a weather event
    /// (owner: "always-on mist spoils the mood"): on a clear day the goal is <see cref="ClearAmount"/> 0, the layers fade
    /// out (<see cref="FadeBelow"/>) and are switched off. <see cref="Rise"/> (0..1) lifts the layers for a fog bank, so the mist climbs up the
    /// towers toward the windows. Colors follow the sun and <c>RenderSettings.fogColor</c> every frame, so storms and
    /// fog banks recolor the mist without extra code. No colliders, no shadows, no per-frame allocations.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class CityMist : MonoBehaviour
    {
        /// <summary>Clear-day mist: none. Only Storm / Drizzle / FogBank (or the F9 override) bring it.</summary>
        public const float ClearAmount = 0f;
        /// <summary>Below this amount the layers fade out (the shader still draws wisps at amount 0), and at 0 they are off.</summary>
        const float FadeBelow = 0.2f;

        public static CityMist Instance { get; private set; }

        /// <summary>Current (smoothed) mist, 0..1.</summary>
        public static float Amount { get; private set; }

        /// <summary>Current (smoothed) lift of the layers, 0..1 (1 = <see cref="RiseMeters"/> higher).</summary>
        public static float Rise { get; private set; }

        /// <summary>What the weather wants (negative = the clear-day breathing). Set by the weather event.</summary>
        public static float Target { get; set; } = -1f;

        /// <summary>Where the weather wants the layers (0..1).</summary>
        public static float RiseTarget { get; set; }

        /// <summary>Developer override (F9): 0..1 forces that amount, negative = follow the weather.</summary>
        public static float Override { get; set; } = -1f;

        const float RiseMeters = 26f;
        const float SecondsPerUnit = 18f; // full range in ~18 s (weather fades are slower anyway)

        // Layer heights (street level is -170 m, our floor 0, the creature lanes keep towers below -55 m),
        // noise seed, scale and opacity. Lower layers are bigger, thicker banks; the top one is thin wisps.
        static readonly (float y, float seed, float scale, float opacity, Vector2 wind)[] Layers =
        {
            (-146f, 0.0f, 0.0022f, 0.85f, new Vector2(2.0f, 0.8f)),
            (-118f, 3.1f, 0.0026f, 0.75f, new Vector2(2.4f, 1.1f)),
            (-90f, 7.7f, 0.0031f, 0.6f, new Vector2(2.9f, 1.0f)),
            (-64f, 12.4f, 0.0038f, 0.42f, new Vector2(3.4f, 1.4f)),
        };

        static readonly int LitId = Shader.PropertyToID("_LitColor");
        static readonly int ShadeId = Shader.PropertyToID("_ShadeColor");
        static readonly int AmountId = Shader.PropertyToID("_Amount");
        static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        static readonly int TimeId = Shader.PropertyToID("_TH_MistTime");

        Light sun;
        Material[] mats;
        Transform[] layers;
        MeshRenderer[] renderers;
        float time;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Amount = ClearAmount;
            Rise = 0f;
            Target = -1f;
            RiseTarget = 0f;
            Override = -1f;
        }

        /// <summary>Creates the mist once (no-op if it exists or the shader is missing).</summary>
        public static CityMist Ensure(Transform parent, Light sun)
        {
            if (Instance) return Instance;
            Shader shader = Resources.Load<Shader>("Shaders/CityMist");
            if (!shader || !shader.isSupported)
            {
                Debug.LogWarning("[TidyHero] City mist: shader Resources/Shaders/CityMist missing or unsupported, no mist.");
                return null;
            }
            var go = new GameObject("City Mist");
            go.transform.SetParent(parent, false);
            var mist = go.AddComponent<CityMist>();
            mist.Build(shader, sun);
            return mist;
        }

        void Build(Shader shader, Light light)
        {
            sun = light;
            Mesh quad = BuildQuad(3400f);
            mats = new Material[Layers.Length];
            layers = new Transform[Layers.Length];
            renderers = new MeshRenderer[Layers.Length];
            for (int i = 0; i < Layers.Length; i++)
            {
                var l = Layers[i];
                var go = new GameObject($"Mist Layer {i}");
                go.layer = 2; // Ignore Raycast
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(0f, l.y, 12f);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var mr = go.AddComponent<MeshRenderer>();
                var m = new Material(shader) { name = $"CityMist_{i}" };
                m.SetFloat("_Seed", l.seed);
                m.SetFloat("_Scale", l.scale);
                m.SetFloat("_Opacity", l.opacity);
                m.SetVector("_Wind", new Vector4(l.wind.x, l.wind.y, 0f, 0f));
                m.renderQueue = (int)RenderQueue.Transparent - 50 + i; // lowest first: back to front from above
                mr.sharedMaterial = m;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                mats[i] = m;
                layers[i] = go.transform;
                renderers[i] = mr;
                mr.enabled = Amount > 0f;
            }
            Debug.Log($"[TidyHero] City mist: {Layers.Length} layers between {Layers[0].y:0} and {Layers[^1].y:0} m.");
        }

        static Mesh BuildQuad(float size)
        {
            float h = size * 0.5f;
            var mesh = new Mesh { name = "CityMistQuad" };
            mesh.SetVertices(new[] { new Vector3(-h, 0f, -h), new Vector3(-h, 0f, h), new Vector3(h, 0f, h), new Vector3(h, 0f, -h) });
            mesh.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(size, 2f, size));
            return mesh;
        }

        void OnEnable() => Instance = this;

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            time += dt;
            if (time > 20000f) time -= 20000f;
            Shader.SetGlobalFloat(TimeId, time);

            float goal = Override >= 0f ? Override : Target >= 0f ? Target : ClearAmount;
            Amount = Mathf.MoveTowards(Amount, Mathf.Clamp01(goal), dt / SecondsPerUnit);
            Rise = Mathf.MoveTowards(Rise, Mathf.Clamp01(RiseTarget), dt / (SecondsPerUnit * 1.5f));

            // Lit tops: the fog color warmed by the sun, as bright as the sun is; shade: the fog, a bit cooler.
            Color fog = RenderSettings.fogColor;
            float sunK = sun && sun.isActiveAndEnabled ? Mathf.Clamp01(sun.intensity / 2.1f) : 0.4f;
            Color sunColor = sun ? sun.color : Color.white;
            Color lit = Color.Lerp(fog, sunColor, 0.32f * sunK) * (0.92f + 0.14f * sunK);
            lit.a = 1f;
            Color shade = Color.Lerp(fog * 0.84f, RenderSettings.ambientEquatorColor, 0.25f);
            shade.a = 1f;

            float fade = Mathf.SmoothStep(0f, 1f, Amount / FadeBelow);
            bool visible = fade > 0.001f;
            float lift = Rise * RiseMeters;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (!m) continue;
                if (renderers[i].enabled != visible) renderers[i].enabled = visible;
                if (!visible) continue;
                m.SetFloat(OpacityId, Layers[i].opacity * fade);
                m.SetColor(LitId, lit);
                m.SetColor(ShadeId, shade);
                // Lower layers fill in first, the top wisps only join when it gets really misty.
                m.SetFloat(AmountId, Mathf.Clamp01(Amount * (1.15f - 0.12f * i)));
                Vector3 p = layers[i].position;
                p.y = Layers[i].y + lift * (0.6f + 0.15f * i);
                layers[i].position = p;
            }
        }
    }
}
