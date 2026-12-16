using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Environment
{
    /// <summary>
    /// The one rain value everything follows. The weather event sets <see cref="Target"/> (the F9 menu can
    /// force it with <see cref="Override"/>); this fades <see cref="Intensity"/> towards it and publishes:
    ///   _TH_RainIntensity (0..1), _TH_RainTime (s), _TH_RainWind (world m/s), _TH_RainOpaque, _TH_RainSkyColor.
    /// The rain overlays on the exterior glass (TidyHero/RainGlass: facade panes, elevator shaft, hall dome)
    /// are separate renderers that are switched on only while it rains, so dry glass costs nothing.
    /// The falling rain streaks (WorldEventDirector) read <see cref="Intensity"/> and <see cref="Wind"/> too.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class RainOnGlass : MonoBehaviour
    {
        [SerializeField] Renderer[] surfaces = System.Array.Empty<Renderer>();
        [SerializeField] float fadeInSeconds = 10f;
        [SerializeField] float fadeOutSeconds = 25f; // drops linger a while after the rain stops
        [SerializeField] Vector3 wind = new(3.2f, 0f, 1.4f);

        static readonly int IntensityId = Shader.PropertyToID("_TH_RainIntensity");
        static readonly int TimeId = Shader.PropertyToID("_TH_RainTime");
        static readonly int WindId = Shader.PropertyToID("_TH_RainWind");
        static readonly int OpaqueId = Shader.PropertyToID("_TH_RainOpaque");
        static readonly int SkyId = Shader.PropertyToID("_TH_RainSkyColor");

        public static RainOnGlass Instance { get; private set; }

        /// <summary>Current (smoothed) rain strength, 0 = dry .. 1 = downpour.</summary>
        public static float Intensity { get; private set; }

        /// <summary>Where the weather wants the rain to go (0..1). Set by the weather event.</summary>
        public static float Target { get; set; }

        /// <summary>Developer override (F9 menu): 0..1 forces that strength, negative = follow <see cref="Target"/>.</summary>
        public static float Override { get; set; } = -1f;

        /// <summary>World-space wind (m/s): slants the falling streaks and the runs on the windows alike.</summary>
        public static Vector3 Wind => Instance ? Instance.wind : new Vector3(3.2f, 0f, 1.4f);

        static float rainTime;
        bool visible = true;
        RenderPipelineAsset checkedPipeline;
        bool opaqueAvailable;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Intensity = 0f;
            Target = 0f;
            Override = -1f;
            rainTime = 0f;
            Shader.SetGlobalFloat(IntensityId, 0f);
        }

        void OnEnable()
        {
            Instance = this;
            SetVisible(false);
            Shader.SetGlobalFloat(IntensityId, 0f);
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            Shader.SetGlobalFloat(IntensityId, 0f);
        }

        void Update()
        {
            float goal = Mathf.Clamp01(Override >= 0f ? Override : Target);
            float seconds = goal > Intensity ? fadeInSeconds : fadeOutSeconds;
            Intensity = Mathf.MoveTowards(Intensity, goal, Time.deltaTime / Mathf.Max(0.1f, seconds));

            bool wet = Intensity > 0.002f;
            SetVisible(wet);
            if (!wet)
            {
                Shader.SetGlobalFloat(IntensityId, 0f);
                return;
            }

            // Heavier rain: everything on the glass moves a little faster. Integrated, so no jumps.
            rainTime += Time.deltaTime * (0.45f + 0.55f * Intensity);
            if (rainTime > 4000f) rainTime -= 4000f;

            Shader.SetGlobalFloat(IntensityId, Intensity);
            Shader.SetGlobalFloat(TimeId, rainTime);
            Shader.SetGlobalVector(WindId, wind);
            Shader.SetGlobalFloat(OpaqueId, OpaqueTextureAvailable() ? 1f : 0f);
            Color sky = RenderSettings.fogColor.linear;
            Shader.SetGlobalVector(SkyId, new Vector4(sky.r, sky.g, sky.b, 1f));
        }

        Bounds[] glassBounds;

        /// <summary>Distance (m) from <paramref name="p"/> to the nearest rain-wet glass (facade panes, elevator shaft, hall
        /// dome); the rain sound gets louder and brighter near it. The panes are thin, so their bounds are a good fit.</summary>
        public static float GlassDistance(Vector3 p)
        {
            RainOnGlass r = Instance;
            if (!r || r.surfaces.Length == 0) return 0f;
            if (r.glassBounds == null)
            {
                r.glassBounds = new Bounds[r.surfaces.Length];
                for (int i = 0; i < r.surfaces.Length; i++)
                    r.glassBounds[i] = r.surfaces[i] ? r.surfaces[i].bounds : new Bounds(new Vector3(0f, -1e5f, 0f), Vector3.zero);
            }
            float best = float.MaxValue;
            foreach (Bounds b in r.glassBounds) best = Mathf.Min(best, (b.ClosestPoint(p) - p).sqrMagnitude);
            return Mathf.Sqrt(best);
        }

        void SetVisible(bool on)
        {
            if (on == visible) return;
            visible = on;
            foreach (Renderer r in surfaces)
                if (r) r.enabled = on;
        }

        /// <summary>
        /// Whether the active URP asset copies the opaque scene color (the drops refract it). The Mobile quality
        /// level doesn't; the shader then fakes the lens. Read by name so the runtime assembly needs no URP reference.
        /// </summary>
        bool OpaqueTextureAvailable()
        {
            RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
            if (rp == checkedPipeline) return opaqueAvailable;
            checkedPipeline = rp;
            var prop = rp ? rp.GetType().GetProperty("supportsCameraOpaqueTexture") : null;
            opaqueAvailable = prop != null && prop.GetValue(rp) is bool b && b;
            return opaqueAvailable;
        }
    }
}
