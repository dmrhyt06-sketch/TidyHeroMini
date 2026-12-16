using System;
using System.Collections.Generic;
using TidyHero.Save;
using UnityEngine;

namespace TidyHero.Upgrades
{
    /// <summary>
    /// Hero Credits and bought upgrade levels, kept between shifts. Belongs to the active save slot
    /// (<c>saves/slotN/progress.json</c>, see <see cref="SaveSlots"/>); the save system writes it.
    /// </summary>
    public static class HeroProgress
    {
        static ProgressData data;
        static Dictionary<string, int> levels;

        /// <summary>Credits or a level changed (any reason, also a slot switch).</summary>
        public static event Action Changed;
        /// <summary>Credits were earned: amount.</summary>
        public static event Action<int> Earned;

        public static int Credits { get { Load(); return data.credits; } }
        public static int EarnedThisSession { get; private set; }
        /// <summary>Changed since the last save.</summary>
        public static bool Dirty { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { data = null; levels = null; Changed = null; Earned = null; EarnedThisSession = 0; Dirty = false; pendingEarn = false; }

        /// <summary>Re-reads the active slot (slot switched) and tells listeners.</summary>
        public static void Reload()
        {
            data = null;
            levels = null;
            Dirty = false;
            pendingEarn = false;
            Changed?.Invoke();
        }

        static void Load()
        {
            if (data != null) return;
            int slot = SaveSlots.ActiveSlot;
            if (slot > 0) data = SaveSlots.ReadJson<ProgressData>(SaveSlots.PathOf(slot, SaveSlots.ProgressFile));
            if (data == null)
            {
                if (slot > 0 && SaveSlots.Exists(slot)) Debug.LogWarning($"[TidyHero] Progress of slot {slot} could not be read, starting fresh");
                data = new ProgressData();
            }
            int entries = data.upgradeIds?.Count ?? 0;
            SaveSlots.Upgrade(data);
            levels = new Dictionary<string, int>();
            for (int i = 0; i < data.upgradeIds.Count && i < data.upgradeLevels.Count; i++) levels[data.upgradeIds[i]] = data.upgradeLevels[i];
            // Refunded while loading (e.g. recovered from a .bak written before the refund): keep it on disk.
            if (data.upgradeIds.Count != entries) MarkChanged(true);
        }

        /// <summary>Best share of the floor ever tidied in this slot (0..100); opens gated shop cards for good.</summary>
        public static float BestTidiedPercent { get { Load(); return data.bestTidiedPercent; } }

        /// <summary>Records the floor's tidied share. Saved with the next write; only rises.</summary>
        public static void NoteTidied(float percent)
        {
            Load();
            if (percent <= data.bestTidiedPercent) return;
            bool crossed = false;
            foreach (UpgradeDef d in UpgradeCatalog.All)
                crossed |= d.UnlockAtTidiedPercent > data.bestTidiedPercent && d.UnlockAtTidiedPercent <= percent;
            data.bestTidiedPercent = Mathf.Min(100f, percent);
            Dirty = true;
            if (crossed) Changed?.Invoke(); // a card just unlocked
        }

        /// <summary>Freckles sits and waits instead of working (kept per slot).</summary>
        public static bool DogStaying
        {
            get { Load(); return data.dogStaying; }
            set
            {
                Load();
                if (data.dogStaying == value) return;
                data.dogStaying = value;
                MarkChanged(false);
            }
        }

        /// <summary>His first entrance has played in this slot.</summary>
        public static bool DogIntroSeen { get { Load(); return data.dogIntroSeen; } }

        public static void MarkDogIntroSeen()
        {
            Load();
            if (data.dogIntroSeen) return;
            data.dogIntroSeen = true;
            MarkChanged(false);
        }

        /// <summary>Guided start (UI/Help/PlayerHelp): placements guided in this slot, 100 = over. Saved with the slot.</summary>
        public static int TutorialStage
        {
            get { Load(); return data.tutorialStage; }
            set
            {
                Load();
                if (data.tutorialStage == value) return;
                data.tutorialStage = value;
                MarkChanged(false);
            }
        }

        /// <summary>The card is still behind its <see cref="UpgradeDef.UnlockAtTidiedPercent"/> gate (owned levels always count as open).</summary>
        public static bool IsLocked(UpgradeDef def) =>
            def.UnlockAtTidiedPercent > 0f && Level(def.Id) == 0 && BestTidiedPercent < def.UnlockAtTidiedPercent;

        static void MarkChanged(bool immediate)
        {
            Dirty = true;
            SaveSlots.RequestSave(immediate);
        }

        /// <summary>A copy for the save writer (main thread; serialized on a worker thread).</summary>
        public static ProgressData Snapshot()
        {
            Load();
            Dirty = false;
            pendingEarn = false;
            var copy = new ProgressData { version = SaveSlots.FormatVersion, credits = data.credits, earnedTotal = data.earnedTotal, bestTidiedPercent = data.bestTidiedPercent, dogStaying = data.dogStaying, dogIntroSeen = data.dogIntroSeen, tutorialStage = data.tutorialStage };
            foreach (var kv in levels) { copy.upgradeIds.Add(kv.Key); copy.upgradeLevels.Add(kv.Value); }
            return copy;
        }

        /// <summary>Bought level; always 0 for a power not sold in this build (demo: Lightning Delivery; every build: the teasers, retired ids).</summary>
        public static int Level(UpgradeId id)
        {
            Load();
            if (!UpgradeCatalog.IsAvailable(id)) return 0;
            return levels.TryGetValue(id.ToString(), out int l) ? l : 0;
        }

        public static void Earn(int amount)
        {
            if (amount <= 0) return;
            Load();
            data.credits += amount;
            data.earnedTotal += amount;
            EarnedThisSession += amount;
            Dirty = true;
            pendingEarn = true;
            Earned?.Invoke(amount);
            Changed?.Invoke();
        }

        // Earning happens in bursts (F10 fills 2,500 slots in a frame): it only asks for a (throttled) autosave
        // here, once per frame at most, from the upgrade system's Update.
        static bool pendingEarn;

        /// <summary>Asks the save system to write pending earnings (throttled; <paramref name="force"/> = as soon as possible).</summary>
        public static void Flush(bool force = false)
        {
            if (!pendingEarn && !(force && Dirty)) return;
            pendingEarn = false;
            SaveSlots.RequestSave(force);
        }

        public static bool CanBuy(UpgradeId id)
        {
            if (!UpgradeCatalog.IsAvailable(id)) return false;
            UpgradeDef def = UpgradeCatalog.Get(id);
            int l = Level(id);
            return l < def.MaxLevel && !IsLocked(def) && Credits >= def.Cost(l + 1);
        }

        /// <summary>Buys the next level if affordable. True on success.</summary>
        public static bool Buy(UpgradeId id)
        {
            if (!CanBuy(id)) return false;
            int next = Level(id) + 1;
            data.credits -= UpgradeCatalog.Get(id).Cost(next);
            levels[id.ToString()] = next;
            MarkChanged(true);
            Changed?.Invoke();
            return true;
        }

        // ---------------- Developer ----------------

        public static void DevSetCredits(int credits)
        {
            Load();
            data.credits = Mathf.Max(0, credits);
            MarkChanged(true);
            Changed?.Invoke();
        }

        public static void DevSetLevel(UpgradeId id, int level)
        {
            Load();
            // Hidden in this build: a free level would only be "refunded" as credits on the next load.
            if (!UpgradeCatalog.IsAvailable(id)) { Debug.LogWarning($"[TidyHero] {id} is not sold in this build (full version only or a teaser card)"); return; }
            levels[id.ToString()] = Mathf.Clamp(level, 0, UpgradeCatalog.Get(id).MaxLevel);
            MarkChanged(true);
            Changed?.Invoke();
        }

        /// <summary>Forget credits and upgrades (in the active slot).</summary>
        public static void DevResetAll()
        {
            data = new ProgressData();
            levels = new Dictionary<string, int>();
            MarkChanged(true);
            Changed?.Invoke();
        }
    }
}
