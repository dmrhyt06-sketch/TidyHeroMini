using System;
using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// A room on the floor. Owns the exact-item slots and display fixtures under it and tracks how many
    /// of their places are filled. Total = fixture slots + exact slots (the hall has none).
    /// </summary>
    public class RoomZone : MonoBehaviour
    {
        [SerializeField] string roomId;
        [SerializeField] string displayName;
        [SerializeField] Bounds bounds; // world space

        public string RoomId => roomId;
        public string DisplayName => displayName;
        public Bounds Bounds => bounds;
        public IReadOnlyList<PlacementSlot> Slots => slots;
        public IReadOnlyList<DisplayFixture> Fixtures => fixtures;
        public int Total { get; private set; }
        public int FilledCount { get; private set; }
        public bool IsComplete => Total > 0 && FilledCount >= Total;
        public float Progress => Total == 0 ? 1f : (float)FilledCount / Total;

        /// <summary>One item was put in its place (exact slot or fixture slot).</summary>
        public event Action<RoomZone, TidySpot, TidyItem> SlotFilled;
        public event Action<RoomZone, DisplayFixture> FixtureCompleted;
        public event Action<RoomZone> Completed;

        readonly List<PlacementSlot> slots = new();
        readonly List<DisplayFixture> fixtures = new();

        void Awake()
        {
            GetComponentsInChildren(true, slots);
            foreach (PlacementSlot slot in slots)
            {
                slot.Room = this;
                slot.Filled += OnSlotFilled;
                Total++;
            }
            var found = new List<DisplayFixture>();
            GetComponentsInChildren(true, found);
            foreach (DisplayFixture f in found) AddFixture(f);
        }

        /// <summary>Adds a fixture to this room's count (fixtures under the room are added automatically).</summary>
        public void AddFixture(DisplayFixture fixture)
        {
            if (!fixture || fixtures.Contains(fixture)) return;
            if (fixture.Room && fixture.Room != this) return;
            fixtures.Add(fixture);
            fixture.Room = this;
            fixture.ItemPlaced += OnFixtureItemPlaced;
            fixture.Completed += OnFixtureCompleted;
            Total += fixture.SlotCount;
            FilledCount += fixture.FilledCount;
        }

        /// <summary>An item was put back in place while loading a save (silent: no events).</summary>
        internal void AddRestored() => FilledCount++;

        void OnSlotFilled(PlacementSlot slot, TidyItem item) => Filled(new TidySpot(slot), item);

        void OnFixtureItemPlaced(DisplayFixture fixture, int index, TidyItem item) => Filled(new TidySpot(fixture, index), item);

        void OnFixtureCompleted(DisplayFixture fixture)
        {
            FixtureCompleted?.Invoke(this, fixture);
            if (IsComplete) Completed?.Invoke(this);
        }

        void Filled(TidySpot spot, TidyItem item)
        {
            FilledCount++;
            SlotFilled?.Invoke(this, spot, item);
            // A fixture's last item: the room check happens after the fixture celebration (OnFixtureCompleted).
            if (IsComplete && !(spot.Fixture && spot.Fixture.IsComplete)) Completed?.Invoke(this);
        }

        public bool Contains(Vector3 worldPos) => bounds.Contains(worldPos);

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.5f);
            Gizmos.DrawWireCube(bounds.center, bounds.size);
        }
    }
}
