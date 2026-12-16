using System;
using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>Floor-wide progress: listens to every room and reports totals.</summary>
    public class TidyProgressTracker : MonoBehaviour
    {
        [SerializeField] List<RoomZone> rooms = new();

        public IReadOnlyList<RoomZone> Rooms => rooms;

        /// <summary>All places on the floor (fixture slots + exact slots). Live: fixtures may register late.</summary>
        public int TotalSlots
        {
            get { int n = 0; foreach (RoomZone r in rooms) if (r) n += r.Total; return n; }
        }

        public int FilledSlots
        {
            get { int n = 0; foreach (RoomZone r in rooms) if (r) n += r.FilledCount; return n; }
        }

        public bool IsAllComplete => TotalSlots > 0 && FilledSlots >= TotalSlots;

        public event Action<RoomZone, TidySpot, TidyItem> ItemPlaced;
        public event Action<RoomZone, DisplayFixture> FixtureCompleted;
        public event Action<RoomZone> RoomCompleted;
        public event Action AllCompleted;

        void OnEnable()
        {
            foreach (RoomZone room in rooms)
            {
                if (!room) continue;
                room.SlotFilled += HandleSlotFilled;
                room.FixtureCompleted += HandleFixtureCompleted;
                room.Completed += HandleRoomCompleted;
            }
        }

        void OnDisable()
        {
            foreach (RoomZone room in rooms)
            {
                if (!room) continue;
                room.SlotFilled -= HandleSlotFilled;
                room.FixtureCompleted -= HandleFixtureCompleted;
                room.Completed -= HandleRoomCompleted;
            }
        }

        void HandleSlotFilled(RoomZone room, TidySpot spot, TidyItem item) => ItemPlaced?.Invoke(room, spot, item);

        void HandleFixtureCompleted(RoomZone room, DisplayFixture fixture) => FixtureCompleted?.Invoke(room, fixture);

        void HandleRoomCompleted(RoomZone room)
        {
            RoomCompleted?.Invoke(room);
            if (IsAllComplete) AllCompleted?.Invoke();
        }

        public RoomZone RoomAt(Vector3 worldPos)
        {
            foreach (RoomZone room in rooms)
                if (room && room.Contains(worldPos)) return room;
            return null;
        }

        /// <summary>Margin (m) the player's current room reaches past its walls before another room takes over.</summary>
        public const float DoorwayHysteresis = 0.2f;

        /// <summary>
        /// The room of the player (HUD room card, autosave on room change, Steam's RoomEntered): <paramref name="current"/>
        /// stays while <paramref name="worldPos"/> is within <see cref="DoorwayHysteresis"/> of its footprint, so standing
        /// in a doorway (walls are 0.2 m thick, the boundary is the wall's middle) never flickers between two rooms.
        /// </summary>
        public RoomZone PlayerRoom(Vector3 worldPos, RoomZone current)
        {
            if (current && current.Bounds.Contains(worldPos)) return current;
            if (current)
            {
                Bounds b = current.Bounds;
                b.Expand(new Vector3(DoorwayHysteresis * 2f, 0f, DoorwayHysteresis * 2f));
                if (b.Contains(worldPos)) return current;
            }
            return RoomAt(worldPos);
        }
    }
}
