using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// Starts every run with one big mess: for every <see cref="DisplayFixture"/> it spawns one loose item
    /// per slot (the fixture's family + owner, its shapes cycled evenly: 5 shapes x 5 copies for 25 slots = exactly
    /// one copy per slot of each variant group),
    /// and drops all loose items (these plus the hand-made ones, e.g. suit pieces) in heaps on the Great Hall
    /// floor. Items are stacked so they rest on each other without overlapping, then put to sleep.
    /// Runs before the rooms count their slots.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class MessGenerator : MonoBehaviour
    {
        [SerializeField] ItemCatalog catalog;
        [Tooltip("See-through material for the placement preview.")]
        [SerializeField] Material ghostMaterial;
        [Tooltip("Mess area (the Great Hall floor): x min, z min, width, depth.")]
        [SerializeField] Rect pileArea = new(-10.2f, 1.5f, 20.4f, 21f);
        [Tooltip("Floor circles (x, z, radius) where nothing is dropped: the hall decor's tree planters, sculptures and " +
                 "the bar (set by the scene builder). An item's footprint must stay outside them.")]
        [SerializeField] Vector3[] keepOut = new Vector3[0];
        [Tooltip("Number of heaps; the rest of the items are strewn all over the area.")]
        [SerializeField] int heaps = 9;
        [Range(0f, 1f)] [SerializeField] float inHeaps = 0.6f;
        [SerializeField] float maxPileHeight = 1.3f;
        [Tooltip("Sleep energy threshold of loose items (Unity default 0.005). Higher lets a settled heap fall " +
                 "asleep on its own, a whole touching group at once, so nothing freezes in mid-air (perf).")]
        [SerializeField] float heapSleepThreshold = 0.05f;
        [Tooltip("Seconds after spawning when the heap starts being watched; what still moves after " +
                 "maxSettleTime is forced to sleep (a last resort for bodies that jitter forever).")]
        [SerializeField] float sleepAfter = 3f;
        [SerializeField] float maxSettleTime = 12f;
        [Tooltip("0 = a different layout every run.")]
        [SerializeField] int seed;

        /// <summary>Items spawned for fixtures this run.</summary>
        public int Generated { get; private set; }
        /// <summary>Fixture slots left empty because the catalog has no items for them.</summary>
        public int Unplaced { get; private set; }

        System.Random rng;
        Transform pileRoot;
        readonly List<TidyItem> pileItems = new();
        readonly List<Vector3> heapCenters = new(); // x, z, spread
        Dictionary<(string, HeroId), List<TidyItemDefinition>> byFamily;

        static readonly Quaternion[] Poses =
        {
            Quaternion.identity,                 // as modeled (stable)
            Quaternion.Euler(0f, 0f, 90f),       // on its side
            Quaternion.Euler(-90f, 0f, 0f),      // stood up on its edge, top face toward the front (-z)
        };

        /// <summary>Seed of this run's heap (saved with the shift, so a loaded shift re-creates the same mess).</summary>
        public int Seed { get; private set; }
        public ItemCatalog Catalog => catalog;
        /// <summary>Loose items currently tracked on the heap (placed ones included).</summary>
        public int HeapCount => pileItems.Count;
        /// <summary>Every item tracked on the heap (placed / held ones included: filter them). For the lost-item safety net.</summary>
        public IReadOnlyList<TidyItem> PileItems => pileItems;
        /// <summary>The mess area on the hall floor: x min, z min, width, depth.</summary>
        public Rect PileArea => pileArea;

        // Loading a save: items that go straight back onto their spots, parked (kinematic, out of sight) until Start.
        Save.ShiftState restore;
        Dictionary<string, Queue<TidyItem>> parked;

        public static MessGenerator Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void OnDestroy() { if (Instance == this) Instance = null; }

        // Heap items by family + owner (placed ones stay in the lists; callers skip them). For the Vine Lasso.
        readonly Dictionary<(string, HeroId), List<TidyItem>> byKind = new();
        static readonly List<TidyItem> NoItems = new();

        /// <summary>Every heap item of this family and owner (placed / held ones included: filter them).</summary>
        public IReadOnlyList<TidyItem> ItemsOf(string family, HeroId owner) =>
            byKind.TryGetValue((family ?? "", owner), out var list) ? list : NoItems;

        void Track(TidyItem item)
        {
            if (!item || !item.Definition) return;
            var key = (item.Definition.family ?? "", item.Definition.owner);
            if (!byKind.TryGetValue(key, out var list)) byKind[key] = list = new List<TidyItem>();
            if (!list.Contains(item)) list.Add(item);
        }

        void Awake()
        {
            Instance = this;
            PlacementGhost.Material = ghostMaterial;
            restore = Save.SaveSlots.PendingShift;
            Seed = restore != null && restore.seed != 0 ? restore.seed : seed != 0 ? seed : System.Environment.TickCount;
            rng = new System.Random(Seed);
            pileRoot = new GameObject("Mess Heap").transform;
            CollectionStore.BeginRun();

            for (int h = 0; h < heaps; h++)
            {
                var c = new Vector2(Mathf.Lerp(pileArea.xMin + 1.5f, pileArea.xMax - 1.5f, (float)rng.NextDouble()),
                                    Mathf.Lerp(pileArea.yMin + 1.5f, pileArea.yMax - 1.5f, (float)rng.NextDouble()));
                heapCenters.Add(new Vector3(c.x, c.y, Mathf.Lerp(1f, 2.4f, (float)rng.NextDouble()))); // z = spread
            }

            // Hand-made items (suit pieces) already have their exact slots: they go on the heap too.
            var loose = new List<TidyItem>();
            foreach (TidyItem existing in FindObjectsByType<TidyItem>())
                if (!existing.IsPlaced) loose.Add(existing);

            DisplayFixture[] fixtures = FindObjectsByType<DisplayFixture>();
            foreach (DisplayFixture f in fixtures) loose.AddRange(CreateItemsFor(f));

            if (restore != null) ParkForRestore(loose);
            DropAll(loose);
            Debug.Log($"[TidyHero] Mess: {Generated} fixture items for {fixtures.Length} fixtures, {pileItems.Count} items on the heap");
            StartCoroutine(SleepPile());
            gameObject.AddComponent<LostItemRescue>().Init(this); // lost-item safety net (replaces the old fall check)
        }

        // Every Awake has run (fixtures initialised, rooms counted): put the saved items back.
        void Start()
        {
            if (restore != null) RestorePlaced();
        }

        /// <summary>Takes the items a loaded shift had placed out of the heap (kept in creation order, so it is deterministic).</summary>
        void ParkForRestore(List<TidyItem> loose)
        {
            var need = new Dictionary<string, int>();
            void Need(string id) { if (!string.IsNullOrEmpty(id)) need[id] = need.TryGetValue(id, out int n) ? n + 1 : 1; }
            foreach (Save.FixtureState f in restore.fixtures)
                if (f.items != null) foreach (string id in f.items) Need(id);
            foreach (Save.SlotState s in restore.slots) Need(s.item);

            parked = new Dictionary<string, Queue<TidyItem>>();
            for (int i = 0; i < loose.Count; i++)
            {
                TidyItem item = loose[i];
                string id = item.Definition ? item.Definition.itemId : null;
                if (id == null || !need.TryGetValue(id, out int n) || n <= 0) continue;
                need[id] = n - 1;
                if (!parked.TryGetValue(id, out var q)) parked[id] = q = new Queue<TidyItem>();
                q.Enqueue(item);
                item.EnsureSetUp();
                item.transform.position = new Vector3(0f, -50f, 0f);
                if (item.Body) { item.Body.isKinematic = true; item.Body.position = item.transform.position; }
                loose.RemoveAt(i--);
            }
            foreach (var kv in need)
                if (kv.Value > 0) Debug.LogWarning($"[TidyHero] Save: {kv.Value} x '{kv.Key}' in the save don't exist in this game; skipped");
        }

        void RestorePlaced()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int placed = 0, missing = 0, reslotted = 0;
            var wrongGroup = new List<TidyItem>();
            var fixtures = new Dictionary<string, DisplayFixture>();
            foreach (var (id, f) in Save.SpotIds.Fixtures()) fixtures[id] = f;
            var slots = new Dictionary<string, PlacementSlot>();
            foreach (var (id, s) in Save.SpotIds.Slots()) slots[id] = s;

            TidyItem Take(string id) => parked != null && parked.TryGetValue(id, out var q) && q.Count > 0 ? q.Dequeue() : null;

            foreach (Save.FixtureState fs in restore.fixtures)
            {
                if (fs.items == null) continue;
                if (!fixtures.TryGetValue(fs.id, out DisplayFixture f))
                {
                    Debug.LogWarning($"[TidyHero] Save: fixture '{fs.id}' no longer exists; its items go back on the heap");
                    continue;
                }
                // Saves from before the variant groups (or a changed slot table) may have an item in another group's
                // slot: first everything that still fits its saved slot, then the rest into the first free slot of
                // its own group, so nothing is lost and no correctly saved item gets pushed out.
                wrongGroup.Clear();
                for (int i = 0; i < fs.items.Length; i++)
                {
                    if (string.IsNullOrEmpty(fs.items[i])) continue;
                    TidyItem item = Take(fs.items[i]);
                    if (!item) { missing++; continue; }
                    if (i < f.SlotCount && f.Restore(item, i)) placed++;
                    else if (f.Accepts(item.Definition)) wrongGroup.Add(item);
                    else Requeue(item);
                }
                foreach (TidyItem item in wrongGroup)
                {
                    if (f.Restore(item, f.FirstFreeSlotFor(item.Definition))) { placed++; reslotted++; }
                    else Requeue(item);
                }
            }
            if (reslotted > 0)
                Debug.Log($"[TidyHero] Save: {reslotted} placed items moved into their own variant group's slots (save from before the size groups)");
            foreach (Save.SlotState ss in restore.slots)
            {
                if (!slots.TryGetValue(ss.id, out PlacementSlot slot)) { Debug.LogWarning($"[TidyHero] Save: slot '{ss.id}' no longer exists"); continue; }
                TidyItem item = Take(ss.item);
                if (!item) { missing++; continue; }
                if (slot.Restore(item)) placed++;
                else Requeue(item);
            }

            // Whatever could not be put back (changed scene/catalog) lands on the heap like the rest.
            var leftovers = new List<TidyItem>();
            if (parked != null)
                foreach (var q in parked.Values)
                    while (q.Count > 0) { TidyItem it = q.Dequeue(); if (it.Body) it.Body.isKinematic = false; leftovers.Add(it); }
            if (leftovers.Count > 0) DropAll(leftovers);
            parked = null;
            restore = null;
            Debug.Log($"[TidyHero] Save: restored {placed} placed items in {watch.Elapsed.TotalMilliseconds:F1} ms " +
                      $"({missing} missing, {leftovers.Count} back on the heap); {pileItems.Count} items on the heap");

            void Requeue(TidyItem item) => parked[item.Definition.itemId].Enqueue(item);
        }

        /// <summary>
        /// Puts a loose item back onto the hall heap (the lost-item safety net, <see cref="LostItemRescue"/>): a free spot in
        /// the mess area outside the decor keep-outs, landed on whatever is there.
        /// </summary>
        public void ReturnToHeap(TidyItem item)
        {
            if (!item || item.IsPlaced || item.IsHeld || !item.Body || item.Body.isKinematic) return;
            if (!pileItems.Contains(item)) { pileItems.Add(item); Track(item); }
            DropOnPile(item.transform, item.LocalBounds, item.Body);
        }

        // ---------------- Fixture items ----------------

        List<TidyItemDefinition> DefinitionsFor(string family, HeroId owner)
        {
            if (byFamily == null)
            {
                byFamily = new Dictionary<(string, HeroId), List<TidyItemDefinition>>();
                if (catalog)
                    foreach (TidyItemDefinition d in catalog.items)
                    {
                        if (!d || !d.HasModel || string.IsNullOrEmpty(d.family)) continue;
                        var key = (d.family, d.owner);
                        if (!byFamily.TryGetValue(key, out var list)) byFamily[key] = list = new List<TidyItemDefinition>();
                        list.Add(d);
                    }
                foreach (var list in byFamily.Values) list.Sort((a, b) => string.CompareOrdinal(a.itemId, b.itemId));
            }
            return byFamily.TryGetValue((family, owner), out var found) ? found : null;
        }

        /// <summary>One loose item per slot of the fixture (shapes cycled evenly). Not yet on the heap.</summary>
        List<TidyItem> CreateItemsFor(DisplayFixture fixture)
        {
            var result = new List<TidyItem>();
            List<TidyItemDefinition> defs = DefinitionsFor(fixture.Family, fixture.Owner);
            if (defs == null || defs.Count == 0)
            {
                Debug.LogWarning($"[TidyHero] Fixture {fixture.name}: no catalog items for family '{fixture.Family}' / {fixture.Owner}; its {fixture.SlotCount} slots stay empty.");
                Unplaced += fixture.SlotCount;
                return result;
            }
            if (defs.Count != 5)
                Debug.LogWarning($"[TidyHero] Fixture {fixture.name}: {defs.Count} shapes for '{fixture.Family}' / {fixture.Owner} (expected 5); cycling them over {fixture.SlotCount} slots.");
            for (int i = 0; i < fixture.SlotCount; i++)
            {
                TidyItemDefinition def = defs[i % defs.Count];
                result.Add(ItemFactory.Create(def, new Vector3(0f, -50f, 0f), Quaternion.identity, pileRoot));
            }
            Generated += result.Count;
            return result;
        }

        /// <summary>Spawns a fixture's items and throws them on the heap (for fixtures created after the start).</summary>
        public List<TidyItem> SpawnItemsFor(DisplayFixture fixture)
        {
            List<TidyItem> items = CreateItemsFor(fixture);
            DropAll(items);
            StartCoroutine(SleepPile());
            return items;
        }

        /// <summary>Big items first, so they end up at the bottom of the heaps.</summary>
        void DropAll(List<TidyItem> items)
        {
            // Out of the way first, so the drop sweep never lands an item on itself.
            foreach (TidyItem item in items)
            {
                item.EnsureSetUp();
                item.transform.position = new Vector3(0f, -50f, 0f);
                if (item.Body) item.Body.position = item.transform.position;
            }
            Shuffle(items);
            items.Sort((a, b) => b.LocalBounds.size.sqrMagnitude.CompareTo(a.LocalBounds.size.sqrMagnitude));
            Physics.SyncTransforms();
            foreach (TidyItem item in items)
            {
                pileItems.Add(item);
                Track(item);
                if (item.Body) item.Body.sleepThreshold = heapSleepThreshold;
                DropOnPile(item.transform, item.LocalBounds, item.Body);
            }
        }

        bool IsAwakeLoose(TidyItem item) =>
            item && !item.IsHeld && !item.IsPlaced && !item.Body.isKinematic && !item.Body.IsSleeping();

        /// <summary>
        /// Perf: the heap must end up asleep. Physics puts each touching group to sleep on its own once it is
        /// still (raised sleep threshold, see heapSleepThreshold); forcing single bodies to sleep early froze
        /// items that were still falling or whose support was still sliding away. Only what still moves after
        /// <see cref="maxSettleTime"/> (endless jitter) is forced.
        /// </summary>
        IEnumerator SleepPile()
        {
            float start = Time.time;
            yield return new WaitForSeconds(sleepAfter);
            while (Time.time - start < maxSettleTime)
            {
                int awake = 0;
                foreach (TidyItem item in pileItems) if (IsAwakeLoose(item)) awake++;
                if (awake == 0) break;
                yield return new WaitForSeconds(0.5f);
            }
            int forced = 0;
            foreach (TidyItem item in pileItems)
            {
                if (!IsAwakeLoose(item)) continue;
                item.Body.Sleep();
                forced++;
            }
            Debug.Log($"[TidyHero] Mess: heap asleep after {Time.time - start:F1} s ({forced} still-moving bodies forced to sleep)");
        }

        // ---------------- The heap ----------------

        /// <summary>
        /// Drops an item onto the heap: a box sweep from above finds the highest thing under it
        /// (floor, sofa or other items), and the item is set down right on top.
        /// </summary>
        void DropOnPile(Transform item, Bounds local, Rigidbody body)
        {
            // Poses that don't stand the item on its longest side (spears lie down, shields fall flat or on edge).
            Vector3 size = local.size;
            float[] dims = { size.x, size.y, size.z };
            System.Array.Sort(dims);
            var poses = new List<Quaternion>();
            foreach (Quaternion p in Poses)
                if (AabbHalf(local, p).y * 2f <= dims[1] + 0.001f) poses.Add(p);
            if (poses.Count == 0) poses.Add(Poses[0]);

            float bestY = float.MaxValue;
            Vector3 bestPos = new(pileArea.center.x, 0.5f, pileArea.center.y);
            Quaternion bestRot = Quaternion.identity;

            const int attempts = 10;
            for (int attempt = 0, tries = 0; attempt < attempts && tries < 60; tries++)
            {
                // Mostly the first (as modeled) pose; some toppled over for a messier look.
                Quaternion pose = poses.Count > 1 && rng.NextDouble() < 0.35 ? poses[1 + rng.Next(poses.Count - 1)] : poses[0];
                Quaternion rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * pose;
                Vector3 half = AabbHalf(local, rot);
                Vector3 c = rot * local.center;
                // Either onto one of the heaps (bunched up, so things land on each other) or anywhere in the hall;
                // after a few full spots, anywhere (the heaps carpet out instead of towering).
                float x, z;
                if (heapCenters.Count > 0 && attempt < 5 && rng.NextDouble() < inHeaps)
                {
                    Vector3 heap = heapCenters[rng.Next(heapCenters.Count)];
                    x = heap.x + Gauss() * heap.z;
                    z = heap.y + Gauss() * heap.z;
                }
                else
                {
                    x = Mathf.Lerp(pileArea.xMin, pileArea.xMax, (float)rng.NextDouble());
                    z = Mathf.Lerp(pileArea.yMin, pileArea.yMax, (float)rng.NextDouble());
                }
                x = Mathf.Clamp(x, pileArea.xMin + half.x, pileArea.xMax - half.x);
                z = Mathf.Clamp(z, pileArea.yMin + half.z, pileArea.yMax - half.z);
                if (InKeepOut(x, z, Mathf.Max(half.x, half.z))) continue;   // a new spot, not a spent attempt
                attempt++;

                // Sweep the item's own (rotated) box down, so it lands exactly on whatever is below
                // (a sofa seat, another item) instead of catching on a backrest with a too-big box.
                const float from = 4f;
                Vector3 start = new(x, from, z);
                float restCenterY;
                if (Physics.BoxCast(start, local.extents * 0.98f, Vector3.down, out RaycastHit hit, rot, from + 1f, ~0, QueryTriggerInteraction.Ignore))
                    restCenterY = from - hit.distance + 0.003f;
                else
                    restCenterY = half.y + 0.003f;
                float bottom = restCenterY - half.y;

                // Lowest spot tried so far; the first one under the height limit wins (keeps the heap mounded).
                if (bottom < bestY)
                {
                    bestY = bottom;
                    bestRot = rot;
                    bestPos = new Vector3(x, restCenterY, z) - c;
                }
                if (bottom <= maxPileHeight) break;
            }

            if (body) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            item.SetPositionAndRotation(bestPos, bestRot);
            if (body) { body.position = bestPos; body.rotation = bestRot; }
            Physics.SyncTransforms();
        }

        bool InKeepOut(float x, float z, float reach)
        {
            if (keepOut == null) return false;
            foreach (Vector3 k in keepOut)
            {
                float dx = x - k.x, dz = z - k.y, r = k.z + reach;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        static Vector3 AabbHalf(Bounds b, Quaternion rot)
        {
            Vector3 e = b.extents;
            Vector3 ax = rot * Vector3.right * e.x, ay = rot * Vector3.up * e.y, az = rot * Vector3.forward * e.z;
            return new Vector3(
                Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
                Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
        }

        float Gauss()
        {
            double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2));
        }

        void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
        }
    }
}
