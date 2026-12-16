using TidyHero.Player;
using TidyHero.Tidy;
using UnityEngine;

namespace TidyHero.Feedback
{
    /// <summary>
    /// While carrying an item, its home lights up once the player is within range: a soft pulsing
    /// light and slowly rising sparkles around the ghost, easy to spot from across the room.
    /// </summary>
    public class TargetBeacon : MonoBehaviour
    {
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] Material particleMaterial;
        [SerializeField] Color color = new(0.55f, 0.95f, 1f);
        [Tooltip("Off: the finder is a purchasable upgrade (enable through Active).")]
        [SerializeField] bool active;

        public bool Active { get => active; set => active = value; }

        Light glow;
        ParticleSystem sparkles;
        Object current; // slot or fixture being shown

        void Awake()
        {
            var lightGo = new GameObject("Beacon Light");
            lightGo.transform.SetParent(transform, false);
            glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = color;
            glow.range = 2.4f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
            glow.enabled = false;
            sparkles = CreateSparkles();
        }

        void Update()
        {
            TidySpot target = active && interactor && interactor.Held ? interactor.Target : TidySpot.None;
            bool show = false;
            // Fixtures: the beacon sits on the whole rack (the nearest one with room for the item).
            Vector3 c = target.Fixture ? target.Fixture.AreaCenter : target.Center;
            if (target && target.IsFree && PlacementSlot.HasViewRay)
                show = Vector3.Distance(PlacementSlot.ViewRay.origin, c) < PlacementSlot.RevealDistance
                       && target.InSight(PlacementSlot.ViewRay.origin); // no glow through walls

            if (!show)
            {
                if (glow.enabled) { glow.enabled = false; sparkles.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
                current = null;
                return;
            }

            Object key = target.Fixture ? (Object)target.Fixture : target.Slot;
            if (current != key)
            {
                current = key;
                sparkles.Play();
            }
            glow.enabled = true;
            glow.transform.position = c + Vector3.up * 0.15f;
            float near = Mathf.InverseLerp(PlacementSlot.RevealDistance, 1.5f, Vector3.Distance(PlacementSlot.ViewRay.origin, c));
            glow.intensity = Mathf.Lerp(1.6f, 2.8f, near) * (0.75f + 0.25f * Mathf.Sin(Time.time * 4f));
            sparkles.transform.position = c;
        }

        ParticleSystem CreateSparkles()
        {
            var go = new GameObject("Beacon Sparkles");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 36f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.3f;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (particleMaterial)
            {
                var mat = new Material(particleMaterial);
                mat.SetTexture("_BaseMap", UI.RuntimeSprites.SoftDotTexture(32));
                renderer.sharedMaterial = mat;
            }
            return ps;
        }
    }
}
