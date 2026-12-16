using System;
using System.Collections.Generic;
using TidyHero.Save;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// The player's collection album, kept between runs: every catalog item the player has ever
    /// put in its place. Belongs to the active save slot (<c>saves/slotN/collection.json</c>, see
    /// <see cref="SaveSlots"/>); changes are written by the save system's autosave, not here.
    /// With no active slot the collection is empty and only kept in memory.
    /// </summary>
    public static class CollectionStore
    {
        static CollectionData data;
        static HashSet<string> set;

        /// <summary>Items added during this play session (since the scene loaded).</summary>
        public static int NewThisRun { get; private set; }
        public static int Count { get { Load(); return set.Count; } }
        public static int RunsCompleted { get { Load(); return data.runsCompleted; } }
        public static float BestRunSeconds { get { Load(); return data.bestRunSeconds; } }
        /// <summary>Changed since the last save.</summary>
        public static bool Dirty { get; private set; }

        public static event Action<TidyItemDefinition> Added;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { data = null; set = null; Added = null; NewThisRun = 0; Dirty = false; }

        public static void BeginRun() => NewThisRun = 0;

        /// <summary>Forget the cached data; the next access reads the active slot.</summary>
        public static void Reload()
        {
            data = null;
            set = null;
            Dirty = false;
        }

        static void Load()
        {
            if (data != null) return;
            int slot = SaveSlots.ActiveSlot;
            if (slot > 0) data = SaveSlots.ReadJson<CollectionData>(SaveSlots.PathOf(slot, SaveSlots.CollectionFile));
            if (data == null)
            {
                if (slot > 0 && SaveSlots.Exists(slot)) Debug.LogWarning($"[TidyHero] Collection of slot {slot} could not be read, starting fresh");
                data = new CollectionData();
            }
            SaveSlots.Upgrade(data);
            set = new HashSet<string>(data.items);
        }

        static void Changed(bool immediate)
        {
            Dirty = true;
            SaveSlots.RequestSave(immediate);
        }

        /// <summary>A copy for the save writer (main thread; the copy is serialized on a worker thread).</summary>
        public static CollectionData Snapshot()
        {
            Load();
            Dirty = false;
            return new CollectionData
            {
                version = SaveSlots.FormatVersion,
                items = new List<string>(data.items),
                runsCompleted = data.runsCompleted,
                bestRunSeconds = data.bestRunSeconds,
            };
        }

        public static bool Has(string itemId) { Load(); return set.Contains(itemId); }

        /// <summary>
        /// Collected items that exist in this catalog. The save file may still hold ids from older
        /// catalogs; they are kept but not counted.
        /// </summary>
        public static int CountIn(ItemCatalog catalog)
        {
            if (!catalog) return Count;
            Load();
            int n = 0;
            foreach (TidyItemDefinition d in catalog.items) if (d && set.Contains(d.itemId)) n++;
            return n;
        }

        /// <summary>Adds a catalog item; returns true the first time it is ever collected.</summary>
        public static bool Register(TidyItemDefinition def)
        {
            if (!def || string.IsNullOrEmpty(def.family)) return false; // only catalog items are collectible
            Load();
            if (!set.Add(def.itemId)) return false;
            data.items.Add(def.itemId);
            NewThisRun++;
            Changed(false);
            Added?.Invoke(def);
            return true;
        }

        public static void CompleteRun(float seconds)
        {
            Load();
            data.runsCompleted++;
            if (seconds >= 1f && (data.bestRunSeconds <= 0f || seconds < data.bestRunSeconds)) data.bestRunSeconds = seconds;
            Changed(true);
        }

        /// <summary>Developer tool: forget everything (in the active slot).</summary>
        public static void ResetAll()
        {
            data = new CollectionData();
            set = new HashSet<string>();
            Changed(true);
        }
    }
}
