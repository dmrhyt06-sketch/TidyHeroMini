using TidyHero.Audio;
using TidyHero.Player;
using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;

namespace TidyHero.Feedback
{
    /// <summary>
    /// Sounds, sparkles and HUD messages for the tidy-up loop.
    /// </summary>
    public class FeedbackService : MonoBehaviour
    {
        [SerializeField] TidyProgressTracker tracker;
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] HudController hud;
        [SerializeField] Material particleMaterial;
        [SerializeField] ItemCatalog catalog;

        /// <summary>The scene's particle material (URP Particles/Unlit), shared with the hero-power effects.</summary>
        public Material ParticleMaterial => particleMaterial;

        AudioSource sfx;
        AudioClip roomClip, allClip, pickupClip, dropClip, setClip;
        AudioClip[] placeClips;
        AudioSource placeSfx;
        const float ComboWindow = 3.5f;
        int combo;
        float lastPlaceTime = -100f;
        ParticleSystem sparkles, confetti;
        static readonly Color[] PopColors = { new(0.96f, 0.22f, 0.45f), new(0.18f, 0.7f, 0.82f), new(1f, 0.85f, 0.2f), new(0.98f, 0.95f, 0.86f), new(0.55f, 0.85f, 0.4f) };

        void Awake()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(sfx, TidyHero.Audio.GameAudio.Bus.Sfx);
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;

            placeSfx = gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(placeSfx, TidyHero.Audio.GameAudio.Bus.Sfx);
            placeSfx.playOnAwake = false;
            placeSfx.spatialBlend = 0f;

            placeClips = new AudioClip[ProceduralAudio.ComicPlaceSteps];
            for (int i = 0; i < placeClips.Length; i++) placeClips[i] = ProceduralAudio.ComicPlace(i);
            roomClip = ProceduralAudio.RoomComplete();
            allClip = ProceduralAudio.AllComplete();
            setClip = ProceduralAudio.SetComplete();
            pickupClip = ProceduralAudio.Pickup();
            dropClip = ProceduralAudio.Drop();

            sparkles = CreateSparkles();
            confetti = CreateConfetti();
        }

        void ApplyVolume() => sfx.volume = placeSfx.volume = GameAudio.Effects;

        void OnEnable()
        {
            ApplyVolume();
            GameAudio.Changed += ApplyVolume;
            if (tracker)
            {
                tracker.ItemPlaced += OnItemPlaced;
                tracker.FixtureCompleted += OnFixtureCompleted;
                tracker.RoomCompleted += OnRoomCompleted;
                tracker.AllCompleted += OnAllCompleted;
            }
            if (interactor)
            {
                interactor.PickedUp += OnPickedUp;
                interactor.Dropped += OnDropped;
            }
        }

        void OnDisable()
        {
            GameAudio.Changed -= ApplyVolume;
            if (tracker)
            {
                tracker.ItemPlaced -= OnItemPlaced;
                tracker.FixtureCompleted -= OnFixtureCompleted;
                tracker.RoomCompleted -= OnRoomCompleted;
                tracker.AllCompleted -= OnAllCompleted;
            }
            if (interactor)
            {
                interactor.PickedUp -= OnPickedUp;
                interactor.Dropped -= OnDropped;
            }
        }

        void OnPickedUp(TidyItem item) => Play(pickupClip, 0.6f, Random.Range(0.95f, 1.08f));

        void OnDropped(TidyItem item, TidySpot spot)
        {
            if (spot) return;
            // Course build: the toss is our own Foley (sword swing takes, 3D at the item); code drop sound as fallback.
            AudioClip swish = OwnFoley.Pick(OwnFoley.ItemSwish);
            if (swish && item) OwnFoley.PlayAt(swish, item.transform.position, 0.45f, 0.08f, 1.2f);
            else Play(dropClip, 0.5f, Random.Range(0.9f, 1.1f));
            if (item) ItemImpactSound.Arm(item, dropClip); // thud when it lands (trigger: Collision)
        }

        float lastClang = -1f;

        void OnItemPlaced(RoomZone room, TidySpot spot, TidyItem item)
        {
            // Comic "tok-bloop-pling!": each quick placement in a row rings one note higher (a little tune),
            // plus a pop-art word burst, a sparkle burst and confetti. Kept small: the set completion is the big one.
            bool isNewItem = CollectionStore.Register(item.Definition);
            bool byDog = TidyHero.Upgrades.Dog.FrecklesDog.ConsumeDogPop(item); // before the throttle: never left in his set
            // Many at once (F10 tidy-all): only the first few per frame get effects.
            if (!Throttle(ref placedFrame, ref placedThisFrame, 4)) return;
            combo = Time.unscaledTime - lastPlaceTime < ComboWindow ? combo + 1 : 0;
            lastPlaceTime = Time.unscaledTime;
            int step = combo < placeClips.Length ? combo : placeClips.Length - 2 + (combo % 2); // top: alternate the last two notes
            placeSfx.PlayOneShot(placeClips[step], 0.75f);
            Vector3 at = spot.Center;
            // Course build: metal on the rack, our own Foley (sword clash takes), 3D at the slot under the comic chord.
            if (Time.unscaledTime - lastClang > 0.07f) { lastClang = Time.unscaledTime; OwnFoley.PlayAt(OwnFoley.Pick(OwnFoley.RackClang), at, 0.55f, 0.07f, 1.5f); } // a mass fill (F10) rings once per 70 ms, not 250 times at once
            Burst(at, HeroInfo.Color(item.Definition.owner), 30);
            Burst(at, new Color(1f, 0.95f, 0.8f), 15);
            Confetti(at, 25);
            if (hud) hud.ComicPop(at, byDog); // his deliveries carry his paw badge
            DisplayFixture fixture = spot.Fixture;
            if (isNewItem)
            {
                Burst(at, new Color(1f, 0.85f, 0.4f), 30);
                if (hud) hud.Toast($"<color=#D8261C>NEW!</color> {item.Definition.displayName} joins the collection  {CollectionStore.CountIn(catalog)}/{(catalog ? catalog.Count : 0)}",
                                   3f, HudController.MessageStyle.Thought);
            }
            else if (hud && fixture && !fixture.IsComplete)
                hud.Toast($"{HeroInfo.DisplayName(fixture.Owner)} · {fixture.DisplayName}  {fixture.FilledCount}/{fixture.SlotCount}");
            else if (hud && !fixture && room && !room.IsComplete)
                hud.Toast($"{item.Definition.displayName} is back in place  {room.FilledCount}/{room.Total}");
        }

        /// <summary>A whole set is on its rack: lights come on (fixture), chord, big burst and a banner.</summary>
        void OnFixtureCompleted(RoomZone room, DisplayFixture fixture)
        {
            if (!Throttle(ref setFrame, ref setsThisFrame, 2)) return;
            GameMusic.Duck(1.6f);
            Play(setClip, 0.85f, 1f);
            Color hero = HeroInfo.Color(fixture.Owner);
            for (int i = 0; i < fixture.SlotCount; i++)
            {
                Vector3 p = fixture.SlotCenter(i);
                Burst(p, hero, 14);
                Burst(p, new Color(1f, 0.95f, 0.8f), 5);
            }
            Vector3 c = fixture.AreaCenter;
            Burst(c, hero, 120);
            Confetti(c, 160);
            if (hud)
            {
                hud.ComicPop(c);
                // The same placement made a Hero Combo TEAM-UP!: its banner already holds the top of the screen.
                if (!(room && room.IsComplete) && Time.frameCount != TidyHero.Upgrades.HeroCombo.TeamUpFrame)
                    hud.Banner("SET COMPLETE!", $"{HeroInfo.DisplayName(fixture.Owner)} · {fixture.DisplayName}  —  lights on!", 3f);
            }
        }

        void OnRoomCompleted(RoomZone room)
        {
            GameMusic.Duck(2f);
            Play(roomClip, 0.8f, 1f);
            foreach (PlacementSlot slot in room.Slots)
                Burst(slot.Center, new Color(1f, 0.9f, 0.6f), 6);
            foreach (DisplayFixture f in room.Fixtures)
                Burst(f.AreaCenter, new Color(1f, 0.9f, 0.6f), 20);
            if (hud && !tracker.IsAllComplete)
                hud.Banner("ROOM CLEAN!", $"{room.DisplayName} is spotless");
        }

        void OnAllCompleted()
        {
            GameMusic.Duck(3f);
            Play(allClip, 0.9f, 1f);
            if (hud) hud.Banner("FLOOR CLEAN!", "The heroes will be thrilled when they get home.", 6f);
        }

        int placedFrame = -1, placedThisFrame, setFrame = -1, setsThisFrame;

        static bool Throttle(ref int frame, ref int count, int max)
        {
            if (frame != Time.frameCount) { frame = Time.frameCount; count = 0; }
            return ++count <= max;
        }

        void Play(AudioClip clip, float volume, float pitch)
        {
            sfx.pitch = pitch;
            sfx.PlayOneShot(clip, volume);
        }

        void Burst(Vector3 position, Color color, int count)
        {
            var emit = new ParticleSystem.EmitParams
            {
                position = position,
                applyShapeToPosition = true,
                startColor = color,
            };
            sparkles.Emit(emit, count);
        }

        void Confetti(Vector3 position, int count)
        {
            // A few colors per burst, emitted in small batches (one color each).
            for (int i = 0; i < 5; i++)
            {
                var emit = new ParticleSystem.EmitParams { position = position, applyShapeToPosition = true, startColor = PopColors[Random.Range(0, PopColors.Length)] };
                confetti.Emit(emit, count / 5);
            }
        }

        /// <summary>Little paper squares that pop up and flutter down.</summary>
        ParticleSystem CreateConfetti()
        {
            var go = new GameObject("Confetti");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // cone points up
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            main.startSizeZ = 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.9f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 800;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.08f;

            ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 2.2f;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (particleMaterial)
            {
                var mat = new Material(particleMaterial);
                var white = new Texture2D(4, 4); var px = new Color[16]; for (int i = 0; i < 16; i++) px[i] = Color.white; white.SetPixels(px); white.Apply();
                mat.SetTexture("_BaseMap", white);
                renderer.sharedMaterial = mat;
            }
            return ps;
        }

        ParticleSystem CreateSparkles()
        {
            var go = new GameObject("Sparkles");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.gravityModifier = -0.15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 2000;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = gradient;

            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (particleMaterial)
            {
                var mat = new Material(particleMaterial);
                mat.SetTexture("_BaseMap", RuntimeSprites.SoftDotTexture(32));
                renderer.sharedMaterial = mat;
            }
            return ps;
        }
    }
}
