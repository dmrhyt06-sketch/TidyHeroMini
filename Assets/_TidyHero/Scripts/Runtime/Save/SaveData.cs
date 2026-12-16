using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TidyHero.Save
{
    // Plain JSON records (JsonUtility). Field names are the file format: rename only with a migration step
    // (SaveSlots.Upgrade). Every file has a "version" (0 = written before the slot system).

    /// <summary><c>slotN/meta.json</c>: what the slot screen shows, readable without loading anything else.</summary>
    [Serializable]
    public class SlotMeta
    {
        public int version = SaveSlots.FormatVersion;
        public int slot;
        public string createdUtc;      // ISO 8601, round-trip ("o")
        public string lastPlayedUtc;
        public double playSeconds;     // time spent in the game (title screen and pause excluded)
        public bool shiftInProgress;
        /// <summary>Format 2: the floor is finished and its arrangement is kept in shift.json (absent in old saves = false).</summary>
        public bool floorFinished;
        public int placed, total;      // tidy progress of the shift in shift.json (unfinished or finished)
        public int collection, collectionTotal;
        public int credits;
        public int shiftsCompleted;
        public string room;            // room id the player was last in
        public string roomName;        // its display name (slot screen)
        public string gameVersion;
        public bool imported;          // made from the pre-slot save files

        public SlotMeta Clone() => (SlotMeta)MemberwiseClone();

        public DateTime LastPlayed => Parse(lastPlayedUtc);
        public DateTime Created => Parse(createdUtc);

        static DateTime Parse(string s) =>
            DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime d) ? d.ToUniversalTime() : DateTime.MinValue;

        public static string Now() => DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// <c>slotN/shift.json</c>: the current shift, unfinished or (<see cref="finished"/>) the finished floor, which
    /// stays until the player explicitly starts a new shift. Only placed items are stored; the rest of the heap is
    /// re-generated from <see cref="seed"/> on load. Item instances are implicit: the n-th occurrence of an
    /// item id in file order (fixtures in file order, slots ascending, then exact slots) is instance n.
    /// </summary>
    [Serializable]
    public class ShiftState
    {
        public int version = SaveSlots.FormatVersion;
        /// <summary>Format 2: every spot was filled; <see cref="elapsed"/> is the final shift time.</summary>
        public bool finished;
        public int seed;
        public float elapsed;
        public Vector3 playerPosition;
        public float playerYaw, playerPitch;
        public string room;
        public List<FixtureState> fixtures = new();
        public List<SlotState> slots = new();

        public int PlacedCount
        {
            get
            {
                int n = slots.Count;
                foreach (FixtureState f in fixtures)
                    if (f.items != null) foreach (string s in f.items) if (!string.IsNullOrEmpty(s)) n++;
                return n;
            }
        }
    }

    /// <summary>One display fixture with at least one item: <c>items[slotIndex]</c> = item id, "" = empty.</summary>
    [Serializable]
    public class FixtureState
    {
        public string id;      // SpotIds.FixtureKey, e.g. "trophy.Ember"
        public string[] items;
    }

    /// <summary>A filled exact slot (suit pieces).</summary>
    [Serializable]
    public class SlotState
    {
        public string id;      // SpotIds slot key (the accepted item id, "#n" for duplicates)
        public string item;
    }

    /// <summary><c>slotN/collection.json</c> (same fields as the old <c>collection.json</c>).</summary>
    [Serializable]
    public class CollectionData
    {
        public int version = SaveSlots.FormatVersion;
        public List<string> items = new();
        public int runsCompleted;
        public float bestRunSeconds;
    }

    /// <summary><c>slotN/progress.json</c> (same fields as the old <c>progress.json</c>).</summary>
    [Serializable]
    public class ProgressData
    {
        public int version = SaveSlots.FormatVersion;
        public int credits;
        public int earnedTotal;
        /// <summary>Best share of the floor ever tidied in this slot, 0..100 (unlocks gated shop cards for good).</summary>
        public float bestTidiedPercent;
        /// <summary>Freckles was told to stay (absent in old saves = back to work).</summary>
        public bool dogStaying;
        /// <summary>His entrance has played in this slot.</summary>
        public bool dogIntroSeen;
        /// <summary>Guided start (UI/Help/PlayerHelp): placements guided so far, 100 = over (absent in old saves = 0; a slot
        /// that has placed anything before is set to 100 the first time, so old players never get the guide).</summary>
        public int tutorialStage;
        public List<string> upgradeIds = new();
        public List<int> upgradeLevels = new();
    }

    /// <summary><c>saves/migration.json</c>: the one-time import of the pre-slot files happened (never import twice).</summary>
    [Serializable]
    public class MigrationRecord
    {
        public int version = SaveSlots.FormatVersion;
        public string doneUtc;
        public int importedToSlot;     // 0 = nothing to import
        public int collectionIds;
        public int credits;
    }
}
