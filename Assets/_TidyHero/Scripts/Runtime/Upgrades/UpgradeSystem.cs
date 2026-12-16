using TidyHero.Feedback;
using TidyHero.Player;
using TidyHero.Tidy;
using TidyHero.UI;
using TidyHero.Upgrades.Dog;
using UnityEngine;

namespace TidyHero.Upgrades
{
    /// <summary>
    /// Super-power upgrades: pays Hero Credits for tidying (items, finished sets, clean rooms) and applies
    /// the bought levels to the player, the interactor and the HUD. Owns the shop (U) and the floor navmesh (VisionTrail).
    /// Wired by the scene builder (BuildSystems).
    /// </summary>
    public class UpgradeSystem : MonoBehaviour
    {
        [SerializeField] FirstPersonController player;
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] HudController hud;
        [SerializeField] TidyProgressTracker tracker;
        [SerializeField] TargetBeacon beacon;

        public static UpgradeSystem Instance { get; private set; }
        public UpgradeShop Shop { get; private set; }

        VisionTrail trail;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
            Shop = gameObject.AddComponent<UpgradeShop>();
            Shop.Init(player);
            trail = gameObject.AddComponent<VisionTrail>();
            trail.Init(player ? player.transform : null, tracker);
            Powers = gameObject.AddComponent<HeroPowers>();
            Powers.Init(player, interactor, hud, Shop);
            Powers.SetVisionBeacon(beacon); // Super Vision's X-ray runs the beacon sparkle while it lasts
            Combo = gameObject.AddComponent<HeroCombo>();
            Combo.Init(hud, player, interactor, tracker);
        }

        /// <summary>Hero Combo (ROW!, TEAM-UP!, Family Chain).</summary>
        public HeroCombo Combo { get; private set; }

        /// <summary>The activated hero powers (Vine Lasso, Lightning Delivery, Super Vision).</summary>
        public HeroPowers Powers { get; private set; }

        void Start() => Apply();

        /// <summary>Records how much of the floor is tidied (opens cards gated by <see cref="UpgradeDef.UnlockAtTidiedPercent"/>).</summary>
        public void NoteTidied()
        {
            if (!tracker) return;
            int total = tracker.TotalSlots;
            if (total > 0) HeroProgress.NoteTidied(100f * tracker.FilledSlots / total);
        }

        void OnEnable()
        {
            HeroProgress.Changed += Apply;
            if (tracker)
            {
                tracker.ItemPlaced += OnItemPlaced;
                tracker.FixtureCompleted += OnFixtureCompleted;
                tracker.RoomCompleted += OnRoomCompleted;
            }
        }

        void OnDisable()
        {
            HeroProgress.Changed -= Apply;
            if (tracker)
            {
                tracker.ItemPlaced -= OnItemPlaced;
                tracker.FixtureCompleted -= OnFixtureCompleted;
                tracker.RoomCompleted -= OnRoomCompleted;
            }
            HeroProgress.Flush(force: true);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update() => HeroProgress.Flush();

        void OnApplicationQuit() => HeroProgress.Flush(force: true);

        // ---------------- Earning ----------------

        void OnItemPlaced(RoomZone room, TidySpot spot, TidyItem item)
        {
            bool byDog = FrecklesDog.ConsumeHalfPay(item);
            HeroProgress.Earn(spot.Fixture
                ? byDog ? UpgradeCatalog.DogPerFixtureItem : UpgradeCatalog.PerFixtureItem
                : byDog ? UpgradeCatalog.DogPerExactItem : UpgradeCatalog.PerExactItem);
            if (Combo) Combo.OnPlaced(spot, item, byDog);
            NoteTidied();
        }

        void OnFixtureCompleted(RoomZone room, DisplayFixture fixture) => HeroProgress.Earn(UpgradeCatalog.PerSetComplete);

        void OnRoomCompleted(RoomZone room) => HeroProgress.Earn(UpgradeCatalog.PerRoomComplete);

        // ---------------- Effects ----------------

        void Apply()
        {
            int strength = HeroProgress.Level(UpgradeId.Strength);
            int speed = HeroProgress.Level(UpgradeId.Speed);
            int tk = HeroProgress.Level(UpgradeId.Telekinesis);

            if (interactor)
            {
                interactor.CarryCapacity = UpgradeCatalog.CarryCapacity[strength];
                interactor.Reach = UpgradeCatalog.GrabReach[tk];
            }
            PlacementSlot.AimReachBonus = UpgradeCatalog.PlaceReachBonus[tk];
            if (player) player.SpeedMultiplier = UpgradeCatalog.SpeedMultiplier[speed];

            // Super Vision is an activated X-ray (HeroPowers.Vision.cs: item ghost, rack glow, beacon while it lasts).
            if (hud) hud.ShowTargetMarker = false;
            ApplyDog();
        }

        // ---------------- Freckles ----------------

        FrecklesDog dog;

        /// <summary>
        /// One dog, always: Freckles is the player's companion from the first shift (no longer an upgrade; old levels are
        /// refunded by SaveSlots). Created once; he appears when gameplay starts.
        /// </summary>
        void ApplyDog()
        {
            if (dog) return;
            return; // Course build: no Freckles.
#pragma warning disable CS0162
            var go = new GameObject("Freckles Dog");
            go.transform.SetParent(transform, false);
            dog = go.AddComponent<FrecklesDog>();
            dog.Init(player, interactor, hud, tracker, Shop, trail);
#pragma warning restore CS0162
        }
    }
}
