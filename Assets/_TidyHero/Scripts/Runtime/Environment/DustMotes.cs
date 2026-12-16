using System.Collections.Generic;
using TidyHero.Tidy;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Environment
{
    /// <summary>
    /// Cozy dust motes in the air of the open rooms (reception, hall, armory, training, lab): one particle system per
    /// room, built here at startup (the builder only adds this component and the shader). Tiny soft dots drifting slowly
    /// in a noise field; <c>Shaders/DustMote.shader</c> lights each one at its center, so they show mostly in the sun
    /// patches (through the glass and the hall dome) and in lamp / rack-light cones: warm gold in the sun, the room's tint
    /// elsewhere. Far motes fade out (8-14 m) instead of turning into pixel noise.
    ///
    /// Cost: ~6,500 particles in all, only the rooms in view simulate (usually 1-3 rooms, 1-4k particles), no colliders, no collision module, layer Ignore Raycast (aim and grab never see
    /// them). A room's system is paused and hidden when its room is out of view or far from the camera. Fewer on
    /// SHADOWS = LOW. No per-frame allocations.
    /// </summary>
    public class DustMotes : MonoBehaviour
    {
        [SerializeField] Shader shader;

        /// <summary>Motes per cubic meter of room air (before the quality scale).</summary>
        public const float Density = 0.72f;
        const int MaxPerRoom = 2000;
        const float LowScale = 0.5f;
        /// <summary>A room's motes run only while the camera is within this distance of the room (motes fade at 12 m).</summary>
        const float ActiveDistance = 15f;

        /// <summary>Room air tints: each room's identity hue, lightened (see CLAUDE.md "Visual direction").</summary>
        static readonly (string id, Color tint)[] Rooms =
        {
            ("reception", new Color(1f, 0.93f, 0.80f)),
            ("hall", new Color(0.93f, 0.86f, 1f)),
            ("armory", new Color(0.84f, 0.90f, 1f)),
            ("training", new Color(1f, 0.88f, 0.74f)),
            ("lab", new Color(0.82f, 1f, 0.94f)),
        };

        struct Cloud
        {
            public ParticleSystem system;
            public ParticleSystemRenderer renderer;
            public Bounds bounds;
            public int max;
            public bool active;
        }

        readonly List<Cloud> clouds = new();
        readonly Plane[] planes = new Plane[6];
        Material baseMaterial;
        float nextCheck;
        int lastQuality = -1;

        /// <summary>Test hooks: systems built, and how many are running right now.</summary>
        public int SystemCount => clouds.Count;
        public int ActiveCount { get { int n = 0; foreach (Cloud c in clouds) if (c.active) n++; return n; } }
        public int ParticleCount { get { int n = 0; foreach (Cloud c in clouds) if (c.system) n += c.system.particleCount; return n; } }

        void Start()
        {
            if (!shader) shader = Shader.Find("TidyHero/DustMote");
            if (!shader || !shader.isSupported) { Debug.LogWarning("[TidyHero] Dust motes: shader missing, no motes"); return; }
            baseMaterial = new Material(shader) { name = "Dust Motes", hideFlags = HideFlags.DontSave };
            foreach (RoomZone zone in FindObjectsByType<RoomZone>())
            {
                int k = System.Array.FindIndex(Rooms, r => r.id == zone.RoomId);
                if (k < 0) continue;
                clouds.Add(Build(zone, Rooms[k].tint));
            }
            Refresh(true);
        }

        void OnDestroy()
        {
            foreach (Cloud c in clouds) if (c.renderer && c.renderer.sharedMaterial) Destroy(c.renderer.sharedMaterial);
            if (baseMaterial) Destroy(baseMaterial);
        }

        Cloud Build(RoomZone zone, Color tint)
        {
            // Room air: the footprint less 0.4 m at the walls, from 0.15 m to just under the ceiling (the hall: up into
            // the dome's light, capped at 9 m).
            Bounds rb = zone.Bounds;
            float height = rb.size.y - 2f;
            float top = Mathf.Min(height - 0.4f, 9f);
            var size = new Vector3(rb.size.x - 0.8f, top - 0.15f, rb.size.z - 0.8f);
            var center = new Vector3(rb.center.x, 0.15f + size.y * 0.5f, rb.center.z);
            int max = Mathf.Clamp(Mathf.RoundToInt(size.x * size.y * size.z * Density), 40, MaxPerRoom);

            var go = new GameObject($"Dust Motes ({zone.RoomId})");
            go.layer = 2; // Ignore Raycast
            go.transform.SetParent(transform, false);
            go.transform.position = center;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.duration = 20f;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(12f, 20f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.026f, 0.06f);
            main.startColor = Color.white;
            main.gravityModifier = 0f;
            main.maxParticles = max;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate; // we pause it ourselves (see Refresh)

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = max / 16f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;

            // Slow lazy drift: a faint rise plus a soft noise field.
            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.015f, 0.015f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.004f, 0.012f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.015f, 0.015f);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.05f;
            noise.frequency = 0.18f;
            noise.scrollSpeed = 0.04f;
            noise.damping = true;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Low;

            // Fade in and out over the life, and a gentle twinkle in size.
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.8f)));

            ParticleSystem.CollisionModule collision = ps.collision;
            collision.enabled = false;

            var mat = new Material(baseMaterial) { name = $"Dust Motes {zone.RoomId}", hideFlags = HideFlags.DontSave };
            mat.SetColor("_Tint", tint);
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.alignment = ParticleSystemRenderSpace.View;
            pr.sharedMaterial = mat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.lightProbeUsage = LightProbeUsage.Off;
            pr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            pr.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            pr.minParticleSize = 0.0016f; // ~1.5 px: far motes fade out (shader) instead of shimmering below a pixel
            pr.maxParticleSize = 0.05f;
            pr.SetActiveVertexStreams(Streams);
            pr.enabled = false;

            return new Cloud { system = ps, renderer = pr, bounds = new Bounds(center, size + Vector3.one), max = max, active = false };
        }

        static readonly List<ParticleSystemVertexStream> Streams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.Center,
        };

        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.25f;
            Refresh(false);
        }

        void Refresh(bool force)
        {
            Camera cam = Camera.main;
            if (!cam || clouds.Count == 0) return;
            int q = LampShadows.Quality;
            bool qualityChanged = q != lastQuality;
            lastQuality = q;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            Vector3 p = cam.transform.position;
            for (int i = 0; i < clouds.Count; i++)
            {
                Cloud c = clouds[i];
                if (!c.system) continue;
                if (qualityChanged || force)
                {
                    int max = q == LampShadows.Low ? Mathf.RoundToInt(c.max * LowScale) : c.max;
                    ParticleSystem.MainModule main = c.system.main;
                    main.maxParticles = max;
                    ParticleSystem.EmissionModule emission = c.system.emission;
                    emission.rateOverTime = max / 16f;
                }
                bool want = c.bounds.SqrDistance(p) < ActiveDistance * ActiveDistance && GeometryUtility.TestPlanesAABB(planes, c.bounds);
                if (want != c.active || force)
                {
                    c.active = want;
                    c.renderer.enabled = want;
                    if (want) c.system.Play(true);
                    else c.system.Pause(true);
                    clouds[i] = c;
                }
            }
        }
    }
}
