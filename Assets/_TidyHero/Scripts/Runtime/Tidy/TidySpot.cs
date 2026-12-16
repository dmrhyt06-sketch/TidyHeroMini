using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// Where an item goes (or went): either an exact-item <see cref="PlacementSlot"/> or one slot of a
    /// <see cref="DisplayFixture"/>. Converts to bool like a Unity object ("if (spot)").
    /// </summary>
    public readonly struct TidySpot
    {
        public readonly PlacementSlot Slot;
        public readonly DisplayFixture Fixture;
        public readonly int Index;

        public TidySpot(PlacementSlot slot) { Slot = slot; Fixture = null; Index = -1; }
        public TidySpot(DisplayFixture fixture, int index) { Slot = null; Fixture = fixture; Index = index; }

        public static readonly TidySpot None = default;

        public bool IsValid => Slot ? true : Fixture && Index >= 0;
        public static implicit operator bool(TidySpot s) => s.IsValid;

        public RoomZone Room => Slot ? Slot.Room : Fixture ? Fixture.Room : null;

        /// <summary>The spot is still free (nothing put there yet).</summary>
        public bool IsFree => Slot ? !Slot.IsFilled : Fixture && Fixture.IsFree(Index);

        /// <summary>Visual center of the (placed or expected) item, world space.</summary>
        public Vector3 Center => Slot ? Slot.Center : Fixture ? Fixture.SlotCenter(Index) : Vector3.zero;

        /// <summary>Clear line of sight from the eye (the spot's own furniture doesn't block).</summary>
        public bool InSight(Vector3 eye) => Slot ? Slot.InSight(eye) : Fixture && Fixture.InSight(eye, Index);

        /// <summary>Snaps the item in. Returns false if the spot can't take it.</summary>
        public bool Place(TidyItem item, bool ignoreDrawer = false)
        {
            if (Slot)
            {
                if (Slot.IsFilled || !item || item.Definition != Slot.AcceptedItem) return false;
                Slot.Place(item, ignoreDrawer);
                return item.IsPlaced;
            }
            return Fixture && Fixture.PlaceAt(item, Index);
        }

        public bool Equals(TidySpot o) => Slot == o.Slot && Fixture == o.Fixture && Index == o.Index;

        /// <summary>Free spot for this item anywhere on the floor, nearest to <paramref name="from"/> (for hints).</summary>
        public static TidySpot TargetFor(TidyItem item, Vector3 from)
        {
            if (!item || !item.Definition) return None;
            PlacementSlot slot = PlacementSlot.TargetFor(item.Definition);
            if (slot) return new TidySpot(slot);
            return DisplayFixture.TargetFor(item.Definition, from);
        }

        /// <summary>The spot the held item would snap into if released now (look at it, or hold it close).</summary>
        public static TidySpot FindFor(TidyItem item)
        {
            if (!item || !item.Definition) return None;
            PlacementSlot slot = PlacementSlot.FindFor(item);
            if (slot) return new TidySpot(slot);
            return DisplayFixture.FindFor(item);
        }
    }
}
