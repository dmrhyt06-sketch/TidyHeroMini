using System;
using System.Text;
using TidyHero.Tidy;
using TidyHero.Upgrades;
using UnityEngine;

namespace TidyHero.Save
{
    /// <summary>
    /// The three save slots: which one is active, reading/writing their small files, migration of the
    /// pre-slot save, and the hand-over of a shift to resume across the scene reload
    /// (<see cref="PendingShift"/>). File IO goes through <see cref="SaveStorage"/>; the in-scene
    /// <see cref="SaveSystem"/> does the autosaving.
    /// Layout: <c>saves/slot{1..3}/meta.json, shift.json, collection.json, progress.json</c> (+ <c>.bak</c>),
    /// <c>saves/migration.json</c>.
    /// </summary>
    public static class SaveSlots
    {
        public const int SlotCount = 3;
        /// <summary>Save format version. Raise it and add a step to the Upgrade methods when a format changes.</summary>
        public const int FormatVersion = 2;

        public const string MetaFile = "meta.json", ShiftFile = "shift.json", CollectionFile = "collection.json", ProgressFile = "progress.json";

        /// <summary>Slot whose collection and credits are loaded (1..3), or -1 (none yet: title screen of a fresh install).</summary>
        public static int ActiveSlot { get; private set; } = -1;

        /// <summary>Set before reloading the scene to resume this shift (read by MessGenerator and SaveSystem).</summary>
        public static ShiftState PendingShift;

        /// <summary>The game's item catalog (collection counts in slot metas).</summary>
        public static ItemCatalog Catalog { get; private set; }

        static bool booted;
        static bool saveRequested, saveImmediate;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ActiveSlot = -1;
            PendingShift = null;
            booted = false;
            Catalog = null;
            saveRequested = saveImmediate = false;
        }

        public static string Dir(int slot) => "slot" + slot;
        public static string PathOf(int slot, string file) => Dir(slot) + "/" + file;

        // ---------------- Boot ----------------

        /// <summary>
        /// Once per game launch (main thread): imports the old save if needed and makes the most recently
        /// played slot active, so the title screen's CONTINUE needs no loading.
        /// </summary>
        public static void Boot(ItemCatalog catalog = null)
        {
            SaveStorage.Init();
            if (catalog) Catalog = catalog;
            if (booted) return;
            booted = true;
            // Company/Product name changed since the saves were written: bring them over once (before anything reads).
            try { SaveStorage.CopyFromOldCompanyFolderIfNeeded(); }
            catch (Exception e) { Debug.LogWarning($"[TidyHero] Save: copying saves from the old company folder failed: {e.Message}"); }
            try { MigrateLegacyIfNeeded(); }
            catch (Exception e) { Debug.LogWarning($"[TidyHero] Save: legacy import failed: {e.Message}"); }
            try { ApplyRefundsToSlots(); }
            catch (Exception e) { Debug.LogWarning($"[TidyHero] Save: refund of removed powers failed: {e.Message}"); }
            if (ActiveSlot < 0)
            {
                int recent = MostRecentSlot();
                if (recent > 0) SetActive(recent);
            }
            Debug.Log($"[TidyHero] Save: root {SaveStorage.Root}{(SaveStorage.IsOverridden ? " (TEST OVERRIDE)" : "")}, active slot {ActiveSlot}");
        }

        // ---------------- Slots ----------------

        public static bool Exists(int slot) => SaveStorage.Exists(PathOf(slot, MetaFile));

        /// <summary>Any slot with a readable meta (a damaged one shows as empty).</summary>
        public static bool AnyExists()
        {
            for (int s = 1; s <= SlotCount; s++) if (Exists(s) && ReadMeta(s) != null) return true;
            return false;
        }

        public static SlotMeta ReadMeta(int slot)
        {
            var m = ReadJson<SlotMeta>(PathOf(slot, MetaFile));
            if (m != null) { Upgrade(m); m.slot = slot; }
            return m;
        }

        /// <summary>The shift of a slot (unfinished, or the finished floor: see <see cref="ShiftState.finished"/>), or null.</summary>
        public static ShiftState ReadShift(int slot)
        {
            if (!SaveStorage.Exists(PathOf(slot, ShiftFile))) return null;
            var s = ReadJson<ShiftState>(PathOf(slot, ShiftFile));
            if (s != null) Upgrade(s);
            return s;
        }

        /// <summary>Slot played last (by lastPlayedUtc), or -1.</summary>
        public static int MostRecentSlot()
        {
            int best = -1;
            DateTime bestTime = DateTime.MinValue;
            for (int s = 1; s <= SlotCount; s++)
            {
                SlotMeta m = ReadMeta(s);
                if (m == null) continue;
                if (best < 0 || m.LastPlayed > bestTime) { best = s; bestTime = m.LastPlayed; }
            }
            return best;
        }

        public static int FirstEmptySlot()
        {
            for (int s = 1; s <= SlotCount; s++) if (!Exists(s)) return s;
            return -1;
        }

        /// <summary>Makes a slot active and reloads the collection and credits from it (in place, no scene reload).</summary>
        public static void SetActive(int slot)
        {
            ActiveSlot = slot;
            CollectionStore.Reload();
            HeroProgress.Reload();
        }

        /// <summary>Makes an empty slot active keeping the collection/credits in memory (they are written by the next save).</summary>
        public static void AdoptActive(int slot) => ActiveSlot = slot;

        /// <summary>Wipes a slot and writes a fresh profile into it (NEW GAME). Does not change the active slot.</summary>
        public static void CreateNew(int slot)
        {
            Delete(slot);
            var meta = new SlotMeta
            {
                slot = slot, createdUtc = SlotMeta.Now(), lastPlayedUtc = SlotMeta.Now(), gameVersion = Application.version,
            };
            WriteJson(PathOf(slot, MetaFile), meta);
            WriteJson(PathOf(slot, CollectionFile), new CollectionData());
            WriteJson(PathOf(slot, ProgressFile), new ProgressData());
            Debug.Log($"[TidyHero] Save: new game in slot {slot}");
        }

        /// <summary>Deletes a slot's folder. If it was active, nothing is active afterwards (empty profile in memory).</summary>
        public static void Delete(int slot)
        {
            try { SaveStorage.Delete(Dir(slot)); }
            catch (Exception e) { Debug.LogWarning($"[TidyHero] Save: could not delete slot {slot}: {e.Message}"); }
            if (ActiveSlot == slot) SetActive(-1);
        }

        /// <summary>
        /// The player chose a new shift: forgets the slot's floor arrangement (shift.json and its backup).
        /// Collection, credits and upgrades are separate files and stay.
        /// </summary>
        public static void ClearFloor(int slot)
        {
            try { SaveStorage.Delete(PathOf(slot, ShiftFile)); }
            catch (Exception e) { Debug.LogWarning($"[TidyHero] Save: could not clear the floor of slot {slot}: {e.Message}"); }
            SlotMeta m = ReadMeta(slot);
            if (m == null) return;
            m.shiftInProgress = m.floorFinished = false;
            m.placed = m.total = 0;
            WriteJson(PathOf(slot, MetaFile), m);
        }

        // ---------------- Save requests (polled by SaveSystem) ----------------

        /// <summary>Something in the profile changed. Throttled autosave, or as soon as possible when <paramref name="immediate"/>.</summary>
        public static void RequestSave(bool immediate = false)
        {
            saveRequested = true;
            saveImmediate |= immediate;
        }

        internal static bool TakeRequest(out bool immediate)
        {
            bool r = saveRequested;
            immediate = saveImmediate;
            saveRequested = saveImmediate = false;
            return r;
        }

        // ---------------- JSON helpers ----------------

        /// <summary>Reads a JSON file, falling back to its .bak; null (and a warning) when neither parses.</summary>
        public static T ReadJson<T>(string rel) where T : class
        {
            for (int pass = 0; pass < 2; pass++)
            {
                bool backup = pass == 1;
                byte[] bytes;
                try { bytes = SaveStorage.Read(rel, backup); }
                catch (Exception e) { Debug.LogWarning($"[TidyHero] Save: could not read {rel}{(backup ? ".bak" : "")}: {e.Message}"); continue; }
                if (bytes == null) continue;
                T value = Parse<T>(bytes);
                if (value != null)
                {
                    if (backup) Debug.LogWarning($"[TidyHero] Save: {rel} was missing or damaged; recovered it from {rel}.bak");
                    return value;
                }
                Debug.LogWarning($"[TidyHero] Save: {rel}{(backup ? ".bak" : "")} is damaged (unreadable JSON)");
            }
            return null;
        }

        public static T Parse<T>(byte[] bytes) where T : class
        {
            try
            {
                string json = Encoding.UTF8.GetString(bytes).Trim();
                if (json.Length < 2 || json[0] != '{' || json[^1] != '}') return null; // truncated
                return JsonUtility.FromJson<T>(json);
            }
            catch (Exception) { return null; }
        }

        public static byte[] ToBytes(object value) => Encoding.UTF8.GetBytes(JsonUtility.ToJson(value));

        public static void WriteJson(string rel, object value)
        {
            try { SaveStorage.Write(rel, ToBytes(value)); }
            catch (Exception e) { Debug.LogWarning($"[TidyHero] Save: could not write {rel}: {e.Message}"); }
        }

        // ---------------- Format migration hook ----------------

        // Add one step per format change: if (x.version < 2) { ...convert...; x.version = 2; }
        // 1 -> 2: finished floors are kept (SlotMeta.floorFinished, ShiftState.finished). Older files simply have neither
        // (false): their shift is unfinished, or the arrangement was already deleted by the old game.
        public static void Upgrade(SlotMeta m)
        {
            if (m.version > FormatVersion) WarnNewer("meta", m.version);
            if (m.version < 2) { m.floorFinished = false; m.version = 2; }
            // Sanity (damaged / hand-edited files): nothing negative or non-finite reaches the slot screen.
            m.placed = Mathf.Max(0, m.placed);
            m.total = Mathf.Max(0, m.total);
            m.credits = Mathf.Max(0, m.credits);
            m.collection = Mathf.Max(0, m.collection);
            m.shiftsCompleted = Mathf.Max(0, m.shiftsCompleted);
            if (!double.IsFinite(m.playSeconds) || m.playSeconds < 0) m.playSeconds = 0;
        }
        public static void Upgrade(ShiftState s)
        {
            if (s.version > FormatVersion) WarnNewer("shift", s.version);
            if (s.version < 2) { s.finished = false; s.version = 2; }
            s.fixtures ??= new();
            s.slots ??= new();
            // Entries without an id would throw in the restore's dictionary lookups; a bad clock would show nonsense.
            int dropped = s.fixtures.RemoveAll(f => f == null || string.IsNullOrEmpty(f.id))
                        + s.slots.RemoveAll(x => x == null || string.IsNullOrEmpty(x.id) || string.IsNullOrEmpty(x.item));
            if (dropped > 0) Debug.LogWarning($"[TidyHero] Save: {dropped} damaged entries in the shift file skipped");
            if (!float.IsFinite(s.elapsed) || s.elapsed < 0f) s.elapsed = 0f;
        }
        public static void Upgrade(CollectionData c)
        {
            if (c.version > FormatVersion) WarnNewer("collection", c.version);
            if (c.version < 2) c.version = 2;
            c.items ??= new();
            c.items.RemoveAll(string.IsNullOrEmpty);
            c.runsCompleted = Mathf.Max(0, c.runsCompleted);
            if (!float.IsFinite(c.bestRunSeconds) || c.bestRunSeconds < 0f) c.bestRunSeconds = 0f;
        }
        public static void Upgrade(ProgressData p)
        {
            if (p.version > FormatVersion) WarnNewer("progress", p.version);
            if (p.version < 2) p.version = 2;
            p.upgradeIds ??= new();
            p.upgradeLevels ??= new();
            SanitizeProgress(p);
            RefundRetiredUpgrades(p);
            RefundHiddenUpgrades(p);
        }

        /// <summary>
        /// Damaged / hand-edited progress: credits never negative, the tidied share finite 0..100, ids and levels paired, no
        /// empty ids (they threw in HeroProgress' level table), levels of known powers within 0..max (the power code indexes
        /// its per-level tables with them).
        /// </summary>
        static void SanitizeProgress(ProgressData p)
        {
            int fixes = 0;
            if (p.credits < 0) { p.credits = 0; fixes++; }
            if (p.earnedTotal < 0) { p.earnedTotal = 0; fixes++; }
            if (!float.IsFinite(p.bestTidiedPercent) || p.bestTidiedPercent < 0f || p.bestTidiedPercent > 100f)
            {
                p.bestTidiedPercent = float.IsFinite(p.bestTidiedPercent) ? Mathf.Clamp(p.bestTidiedPercent, 0f, 100f) : 0f;
                fixes++;
            }
            int n = Mathf.Min(p.upgradeIds.Count, p.upgradeLevels.Count);
            if (p.upgradeIds.Count != n || p.upgradeLevels.Count != n)
            {
                fixes++;
                if (p.upgradeIds.Count > n) p.upgradeIds.RemoveRange(n, p.upgradeIds.Count - n);
                if (p.upgradeLevels.Count > n) p.upgradeLevels.RemoveRange(n, p.upgradeLevels.Count - n);
            }
            for (int i = p.upgradeIds.Count - 1; i >= 0; i--)
            {
                string id = p.upgradeIds[i];
                if (string.IsNullOrEmpty(id)) { p.upgradeIds.RemoveAt(i); p.upgradeLevels.RemoveAt(i); fixes++; continue; }
                int level = p.upgradeLevels[i], max = int.MaxValue;
                foreach (UpgradeDef d in UpgradeCatalog.AllDefs)
                    if (d.Id.ToString() == id) { max = d.MaxLevel; break; }
                int clamped = Mathf.Clamp(level, 0, max);
                if (clamped != level) { p.upgradeLevels[i] = clamped; fixes++; }
            }
            if (fixes > 0) Debug.LogWarning($"[TidyHero] Save: progress file had {fixes} invalid values; corrected");
        }

        // Powers taken out of the game, with the prices they were sold at (index 0 = level 1).
        static readonly (string id, int[] costs)[] RetiredUpgrades =
        {
            ("TidalWave", new[] { 120, 400, 900 }),
            ("FlameDash", new[] { 180, 550, 1100 }),
            // Freckles: sold as a late-game upgrade until he became the free companion dog.
            ("Freckles", new[] { 2500, 3500, 5000 }),
            ("HeroPortal", new[] { 350, 900, 1800 }),
            // Telekinesis: full-version only, then replaced by the teaser powers (round 31); the demo refunded it already as hidden.
            ("Telekinesis", new[] { 300, 900, 1900 }),
        };

        /// <summary>
        /// Removes levels of retired powers and pays back everything spent on them. Keyed on the entries themselves
        /// (no version flag): once they are gone there is nothing left to refund, so it can never pay twice.
        /// Returns the credits refunded.
        /// </summary>
        public static int RefundRetiredUpgrades(ProgressData p)
        {
            int refund = 0;
            foreach ((string id, int[] costs) in RetiredUpgrades) refund += TakeBack(p, id, costs);
            if (refund > 0)
            {
                p.credits += refund;
                Debug.Log($"[TidyHero] Save: refunded {refund} credits for removed powers (now {p.credits})");
            }
            return refund;
        }

        /// <summary>
        /// Powers not sold in this build (<see cref="UpgradeDef.FullVersionOnly"/> in the demo: Lightning Delivery; teasers never have levels):
        /// their levels are removed and everything spent on them (catalog prices) is paid back. Same idempotence as the
        /// retired ones: keyed on the save entries themselves, which are gone afterwards, so it pays exactly once. The ids and
        /// code stay; in the full version (TIDYHERO_FULL) only the never-bought teasers are unsold, so this does nothing (the player buys Lightning anew).
        /// </summary>
        public static int RefundHiddenUpgrades(ProgressData p)
        {
            int refund = 0;
            foreach (UpgradeDef d in UpgradeCatalog.AllDefs)
                if (!UpgradeCatalog.IsAvailable(d.Id)) refund += TakeBack(p, d.Id.ToString(), d.Costs);
            if (refund > 0)
            {
                p.credits += refund;
                Debug.Log($"[TidyHero] Save: refunded {refund} credits for powers not in the demo (now {p.credits})");
            }
            return refund;
        }

        static bool HasHiddenUpgrades(ProgressData p)
        {
            foreach (UpgradeDef d in UpgradeCatalog.AllDefs)
                if (!UpgradeCatalog.IsAvailable(d.Id) && p.upgradeIds.Contains(d.Id.ToString())) return true;
            return false;
        }

        /// <summary>Removes every entry of <paramref name="id"/>; returns the price of the levels it held.</summary>
        static int TakeBack(ProgressData p, string id, int[] costs)
        {
            int owned = 0, refund = 0;
            for (int i = p.upgradeIds.Count - 1; i >= 0; i--)
            {
                if (p.upgradeIds[i] != id) continue;
                if (i < p.upgradeLevels.Count)
                {
                    owned = Mathf.Max(owned, p.upgradeLevels[i]);
                    p.upgradeLevels.RemoveAt(i);
                }
                p.upgradeIds.RemoveAt(i);
            }
            for (int l = 0; l < owned && l < costs.Length; l++) refund += costs[l];
            return refund;
        }

        /// <summary>Writes the refund into every slot at launch, so the slot screen shows the right credits before a slot is loaded.</summary>
        static void ApplyRefundsToSlots()
        {
            for (int s = 1; s <= SlotCount; s++)
            {
                if (!Exists(s)) continue;
                var p = ReadJson<ProgressData>(PathOf(s, ProgressFile));
                if (p == null || p.upgradeIds == null) continue;
                bool retired = false;
                foreach ((string id, int[] _) in RetiredUpgrades) retired |= p.upgradeIds.Contains(id);
                if (!retired && !HasHiddenUpgrades(p)) continue;
                Upgrade(p);
                WriteJson(PathOf(s, ProgressFile), p);
                SlotMeta m = ReadMeta(s);
                if (m != null) { m.credits = p.credits; WriteJson(PathOf(s, MetaFile), m); }
            }
        }

        static void WarnNewer(string what, int v) =>
            Debug.LogWarning($"[TidyHero] Save: {what} was written by a newer game (format {v} > {FormatVersion}); reading what we understand.");

        /// <summary>Collected ids that exist in the current catalog (old catalogs left extra ids behind).</summary>
        public static int CountInCatalog(CollectionData c)
        {
            if (!Catalog) return c.items.Count;
            var set = new System.Collections.Generic.HashSet<string>(c.items);
            int n = 0;
            foreach (TidyItemDefinition d in Catalog.items) if (d && set.Contains(d.itemId)) n++;
            return n;
        }

        // ---------------- Legacy import ----------------

        const string MigrationFile = "migration.json";

        /// <summary>
        /// First launch with slots: if the old <c>collection.json</c>/<c>progress.json</c> exist and no slot does,
        /// they become slot 1 (collection + credits, no unfinished shift). The old files are left untouched.
        /// Runs once (saves/migration.json records it), so deleting slot 1 later doesn't bring them back.
        /// </summary>
        static void MigrateLegacyIfNeeded()
        {
            if (SaveStorage.Exists(MigrationFile)) return;
            var record = new MigrationRecord { doneUtc = SlotMeta.Now() };
            string legacy = SaveStorage.LegacyRoot;
            byte[] col = SaveStorage.ReadAbsolute(System.IO.Path.Combine(legacy, "collection.json"));
            byte[] prog = SaveStorage.ReadAbsolute(System.IO.Path.Combine(legacy, "progress.json"));
            if ((col != null || prog != null) && !AnyExists())
            {
                CollectionData c = (col != null ? Parse<CollectionData>(col) : null) ?? new CollectionData();
                ProgressData p = (prog != null ? Parse<ProgressData>(prog) : null) ?? new ProgressData();
                if (col != null && c.items.Count == 0) Debug.LogWarning("[TidyHero] Save: old collection.json could not be read; importing an empty collection");
                Upgrade(c);
                Upgrade(p);
                c.version = p.version = FormatVersion;
                const int slot = 1;
                var meta = new SlotMeta
                {
                    slot = slot, createdUtc = SlotMeta.Now(), lastPlayedUtc = SlotMeta.Now(), gameVersion = Application.version,
                    collection = CountInCatalog(c), collectionTotal = Catalog ? Catalog.Count : 0, credits = p.credits, shiftsCompleted = c.runsCompleted, imported = true,
                };
                WriteJson(PathOf(slot, CollectionFile), c);
                WriteJson(PathOf(slot, ProgressFile), p);
                WriteJson(PathOf(slot, MetaFile), meta);
                record.importedToSlot = slot;
                record.collectionIds = c.items.Count;
                record.credits = p.credits;
                Debug.Log($"[TidyHero] Save: imported the old save into slot 1 ({c.items.Count} collection ids, {c.runsCompleted} shifts, {p.credits} credits); old files left in place");
            }
            WriteJson(MigrationFile, record);
        }
    }
}
