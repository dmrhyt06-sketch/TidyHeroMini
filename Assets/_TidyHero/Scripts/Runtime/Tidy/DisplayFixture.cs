using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// A display rack for one item family in one hero color. Every variant of the family has its own group of
    /// slots (slotGroups / groupVariants from fixtures.json: same-size items line up together); a free slot takes
    /// an item of that family + owner + its group's variant. Slots are plain data (no per-slot objects or Update). When every slot is filled
    /// the fixture's glow parts light up in the owner's color.
    /// Pose rule (spec 3.3): rotation = fixture * Euler(slotEuler) * Euler(itemEuler); the anchor point of
    /// the item's rotated bounds lands on the slot point.
    /// </summary>
    public class DisplayFixture : MonoBehaviour
    {
        public enum Anchor { Bottom = 0, Top = 1, Back = 2, Center = 3 }

        static readonly List<DisplayFixture> all = new();
        public static IReadOnlyList<DisplayFixture> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { all.Clear(); }

        // ---- Contract (spec 3.4): the scene builder sets these by name. ----
        [SerializeField] string family;
        [SerializeField] HeroId owner;
        [SerializeField] string displayName;
        [SerializeField] int anchor;
        [SerializeField] Vector3 itemEuler;
        [SerializeField] Vector3[] slotPositions = Array.Empty<Vector3>();
        [SerializeField] Vector3[] slotEulers = Array.Empty<Vector3>();
        [SerializeField] Renderer[] glowRenderers = Array.Empty<Renderer>();
        [Tooltip("Variant group of every slot (0 = biggest variant). Empty = any slot takes any variant.")]
        [SerializeField] int[] slotGroups = Array.Empty<int>();
        [Tooltip("Catalog variant number of each group (index = group).")]
        [SerializeField] int[] groupVariants = Array.Empty<int>();

        // ---- Optional tuning ----
        [Tooltip("How close the held item must be to the slot area to snap without aiming.")]
        [SerializeField] float snapRadius = 0.45f;
        [Tooltip("Max distance along the view ray for look-to-place.")]
        [SerializeField] float aimReach = 4.5f;
        [SerializeField] float snapDuration = 0.35f;
        [SerializeField] float dimEmission = 0.12f;
        [SerializeField] float litEmission = 3.2f;

        public string Family => family;
        public HeroId Owner => owner;
        public string DisplayName => displayName;
        public Anchor AnchorMode => (Anchor)anchor;
        public int SlotCount => slotPositions != null ? slotPositions.Length : 0;
        /// <summary>Items that finished snapping in.</summary>
        public int FilledCount { get; private set; }
        /// <summary>Slots taken (including items still snapping in).</summary>
        public int ReservedCount { get; private set; }
        public bool IsComplete => SlotCount > 0 && FilledCount >= SlotCount;
        public bool HasFreeSlot => ReservedCount < SlotCount;
        public RoomZone Room { get; internal set; }

        /// <summary>Raised after an item finished snapping into slot <c>index</c>.</summary>
        public event Action<DisplayFixture, int, TidyItem> ItemPlaced;
        /// <summary>Raised once, when the last slot is filled.</summary>
        public event Action<DisplayFixture> Completed;
        /// <summary>Raised whenever a slot's settled state changes (snap finished, save restore): rack markers
        /// (RackShadowSlots) redraw their empty-slot silhouettes then, never per frame.</summary>
        public event Action<DisplayFixture> SlotsChanged;

        /// <summary>Slot <paramref name="index"/> holds an item that finished snapping in (or was restored).</summary>
        public bool IsSettled(int index) => index >= 0 && index < settled.Length && settled[index] && occupants[index];

        TidyItem[] occupants = Array.Empty<TidyItem>();
        bool[] settled = Array.Empty<bool>(); // the occupant finished snapping in (or was restored)
        Bounds areaLocal;          // slot points, padded (fixture space)
        Material[][] glowMaterials; // per-fixture instances
        Coroutine glowCo;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        void Awake() => Init();

        void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        void OnDisable() => all.Remove(this);

        void Start()
        {
            if (Room) return;
            RoomZone room = GetComponentInParent<RoomZone>();
            if (!room)
                foreach (RoomZone z in FindObjectsByType<RoomZone>())
                    if (z.Contains(transform.position)) { room = z; break; }
            if (room) room.AddFixture(this);
            else Debug.LogWarning($"[TidyHero] Fixture {name} is in no room; its slots don't count toward progress.");
        }

        void OnDestroy()
        {
            if (glowMaterials == null) return;
            foreach (Material[] mats in glowMaterials)
                if (mats != null) foreach (Material m in mats) if (m) Destroy(m);
        }

        /// <summary>Sets the contract fields at runtime (tests / code-built fixtures). Builders use SerializedObject.</summary>
        public void Configure(string familyId, HeroId hero, string niceName, int anchorMode, Vector3 itemRotation,
                              Vector3[] positions, Vector3[] eulers, Renderer[] glow, int[] groups = null, int[] variants = null)
        {
            slotGroups = groups ?? Array.Empty<int>();
            groupVariants = variants ?? Array.Empty<int>();
            family = familyId;
            owner = hero;
            displayName = niceName;
            anchor = anchorMode;
            itemEuler = itemRotation;
            slotPositions = positions ?? Array.Empty<Vector3>();
            slotEulers = eulers ?? Array.Empty<Vector3>();
            glowRenderers = glow ?? Array.Empty<Renderer>();
            if (glowMaterials != null)
            {
                OnDestroy();
                glowMaterials = null;
            }
            Init();
        }

        void Init()
        {
            int n = SlotCount;
            if (slotEulers == null || slotEulers.Length != n)
            {
                var e = new Vector3[n];
                if (slotEulers != null) Array.Copy(slotEulers, e, Mathf.Min(n, slotEulers.Length));
                slotEulers = e;
            }
            occupants = new TidyItem[n];
            settled = new bool[n];
            FilledCount = ReservedCount = 0;

            areaLocal = new Bounds(n > 0 ? slotPositions[0] : Vector3.zero, Vector3.zero);
            for (int i = 1; i < n; i++) areaLocal.Encapsulate(slotPositions[i]);
            areaLocal.Expand(0.5f); // ~half an item on every side: generous aim

            SetupGlow();
        }

        // ---------------- Queries ----------------

        public bool Accepts(TidyItemDefinition def) => def && def.owner == owner && def.family == family;
        public bool IsFree(int index) => index >= 0 && index < occupants.Length && !occupants[index];
        public TidyItem OccupantAt(int index) => index >= 0 && index < occupants.Length ? occupants[index] : null;
        public Vector3 SlotPoint(int index) => transform.TransformPoint(slotPositions[index]);

        // ---- Variant groups: each variant has its own 5 slots (same size in the same row) ----

        bool HasGroups => slotGroups != null && slotGroups.Length == SlotCount && groupVariants != null && groupVariants.Length > 0;

        /// <summary>Group of slot <paramref name="index"/> (0 = biggest variant), -1 = takes any variant.</summary>
        public int SlotGroup(int index) => HasGroups && index >= 0 && index < slotGroups.Length ? slotGroups[index] : -1;

        /// <summary>Group this item's variant belongs to on this fixture, -1 = any slot (no groups / unknown variant).</summary>
        public int GroupOf(TidyItemDefinition def) => HasGroups && def ? Array.IndexOf(groupVariants, def.Variant) : -1;

        /// <summary>Number of variant groups (rows of 5), 0 = no groups.</summary>
        public int GroupCount => HasGroups ? groupVariants.Length : 0;

        /// <summary>Catalog variant of group <paramref name="group"/>, -1 = none.</summary>
        public int VariantOfGroup(int group) => HasGroups && group >= 0 && group < groupVariants.Length ? groupVariants[group] : -1;

        /// <summary>Group holding catalog variant <paramref name="variant"/>, -1 = none.</summary>
        public int GroupOfVariant(int variant) => HasGroups ? Array.IndexOf(groupVariants, variant) : -1;

        /// <summary>Slots of group <paramref name="group"/> nobody has taken yet (items still snapping in count as taken).</summary>
        public int FreeInGroup(int group)
        {
            if (!HasGroups || group < 0) return 0;
            int n = 0;
            for (int i = 0; i < slotGroups.Length; i++) if (slotGroups[i] == group && !occupants[i]) n++;
            return n;
        }

        /// <summary>Every slot of group <paramref name="group"/> holds an item that finished snapping in (a full row).</summary>
        public bool IsGroupFull(int group)
        {
            if (!HasGroups || group < 0) return false;
            bool any = false;
            for (int i = 0; i < slotGroups.Length; i++)
            {
                if (slotGroups[i] != group) continue;
                if (!settled[i]) return false;
                any = true;
            }
            return any;
        }

        /// <summary>Slot <paramref name="index"/> is one of this item's slots (its family, owner and variant group).</summary>
        public bool Takes(int index, TidyItemDefinition def)
        {
            if (!Accepts(def) || index < 0 || index >= SlotCount) return false;
            int g = GroupOf(def), s = SlotGroup(index);
            return g < 0 || s < 0 || g == s;
        }

        /// <summary>Slot <paramref name="index"/> is free and takes this item.</summary>
        public bool IsFreeFor(int index, TidyItemDefinition def) => IsFree(index) && Takes(index, def);

        /// <summary>Some slot of this item's group is still free.</summary>
        public bool HasFreeSlotFor(TidyItemDefinition def) => HasFreeSlot && FirstFreeSlotFor(def) >= 0;

        /// <summary>Free slots of this item's group.</summary>
        public int FreeSlotsFor(TidyItemDefinition def)
        {
            int n = 0;
            if (Accepts(def)) for (int i = 0; i < occupants.Length; i++) if (IsFreeFor(i, def)) n++;
            return n;
        }

        /// <summary>Lowest free slot of this item's group (save restore, tidy-all), or -1.</summary>
        public int FirstFreeSlotFor(TidyItemDefinition def)
        {
            if (!Accepts(def)) return -1;
            for (int i = 0; i < occupants.Length; i++) if (IsFreeFor(i, def)) return i;
            return -1;
        }

        /// <summary>
        /// "Which slot would this item take": the free slot of its group whose slot point is nearest to
        /// <paramref name="from"/>, or -1. The query behind <see cref="TargetFor"/> / <see cref="TidySpot.TargetFor"/>
        /// (hints, Super Vision, Freckles, Lightning Delivery).
        /// </summary>
        public int NearestFreeSlotFor(TidyItemDefinition def, Vector3 from)
        {
            if (!Accepts(def)) return -1;
            int index = -1;
            float best = float.MaxValue;
            for (int i = 0; i < occupants.Length; i++)
            {
                if (!IsFreeFor(i, def)) continue;
                float d = (SlotPoint(i) - from).sqrMagnitude;
                if (d < best) { best = d; index = i; }
            }
            return index;
        }

        /// <summary>Visual center of the item in that slot (or of the slot point when empty).</summary>
        public Vector3 SlotCenter(int index)
        {
            if (index < 0 || index >= SlotCount) return transform.position;
            TidyItem o = occupants[index];
            return o ? o.VisualBounds().center : SlotPoint(index);
        }

        /// <summary>Center of the whole slot area, world space.</summary>
        public Vector3 AreaCenter => transform.TransformPoint(areaLocal.center);

        /// <summary>World pose an item gets in slot <paramref name="index"/> (spec 3.3).</summary>
        public void PoseFor(int index, Bounds itemLocal, out Vector3 position, out Quaternion rotation)
        {
            LocalPose(index, itemLocal, out Vector3 p, out Quaternion local);
            position = transform.TransformPoint(p);
            rotation = transform.rotation * local;
        }

        /// <summary><see cref="PoseFor"/> in fixture space.</summary>
        void LocalPose(int index, Bounds itemLocal, out Vector3 position, out Quaternion local)
        {
            local = Quaternion.Euler(slotEulers[index]) * Quaternion.Euler(itemEuler);
            Vector3 c = local * itemLocal.center;
            Vector3 h = AabbHalf(itemLocal.extents, local);
            Vector3 a = (Anchor)anchor switch
            {
                Anchor.Top => c + new Vector3(0f, h.y, 0f),
                Anchor.Back => c + new Vector3(0f, 0f, h.z),
                Anchor.Center => c,
                _ => c - new Vector3(0f, h.y, 0f),
            };
            position = slotPositions[index] - a;
        }

        /// <summary>Visual center an item would have in that slot (world).</summary>
        public Vector3 CenterFor(int index, Bounds itemLocal)
        {
            PoseFor(index, itemLocal, out Vector3 p, out Quaternion r);
            return p + r * itemLocal.center;
        }

        static Vector3 AabbHalf(Vector3 e, Quaternion rot)
        {
            Vector3 ax = rot * new Vector3(e.x, 0f, 0f), ay = rot * new Vector3(0f, e.y, 0f), az = rot * new Vector3(0f, 0f, e.z);
            return new Vector3(
                Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
                Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
        }

        /// <summary>Free slot of the item's group whose item center would be nearest to <paramref name="point"/>, or -1.</summary>
        public int NearestFreeSlot(TidyItemDefinition def, Vector3 point, Bounds itemLocal)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < occupants.Length; i++)
            {
                if (!IsFreeFor(i, def)) continue;
                float d = (CenterFor(i, itemLocal) - point).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>
        /// Free slot of the item's group closest to the view ray (what the crosshair is on), or -1. Aiming at another
        /// group's slot lands on the nearest free one of the item's own group (friendly snap, never a refusal).
        /// </summary>
        int SlotNearestRay(TidyItemDefinition def, Ray ray, Bounds itemLocal, bool rackInView, out float offAxis)
        {
            // Nearest to the crosshair first; a slot hidden from the eye (another rack's post, a wall edge) hands over
            // to the next one of the group instead of refusing (that left a rack with free slots and no target). If every
            // free slot of the group is hidden (the last one of a row behind the neighbouring island's shelf) but the
            // crosshair itself is on this rack in plain view, the nearest one is still taken: the player sees the rack.
            offAxis = float.MaxValue;
            int first = -1;
            float firstOff = float.MaxValue;
            ulong tried = 0;
            for (int attempt = 0; attempt < occupants.Length; attempt++)
            {
                int best = -1;
                float bestScore = float.MaxValue, bestOff = 0f;
                for (int i = 0; i < occupants.Length; i++)
                {
                    if (i < 64 && (tried & (1UL << i)) != 0) continue;
                    if (!IsFreeFor(i, def)) continue;
                    Vector3 to = CenterFor(i, itemLocal) - ray.origin;
                    // Distance to the ray as a half-line: right under the eye (looking up at a tall rack's top from
                    // close by) a slot is behind the ray's start, and it still counts, by its distance from the eye.
                    float along = Mathf.Max(0f, Vector3.Dot(to, ray.direction));
                    float off = (to - ray.direction * along).magnitude;
                    float score = off + along * 0.02f; // on a tie, the nearer one
                    if (score < bestScore) { bestScore = score; best = i; bestOff = off; }
                }
                if (best < 0) break;
                if (first < 0) { first = best; firstOff = bestOff; }
                if (InSight(ray.origin, best, itemLocal)) { offAxis = bestOff; return best; }
                if (best >= 64) break;
                tried |= 1UL << best;
            }
            if (rackInView && first >= 0) { offAxis = firstOff; return first; }
            return -1;
        }

        // ---- Aiming: where the view ray counts as "on this rack" for one item ----

        /// <summary>Padding around the held item's own volume on the rack (meters, each side).</summary>
        const float AimPad = 0.12f;
        TidyItemDefinition aimDef;
        Bounds aimLocal;

        /// <summary>
        /// Fixture-space box the view ray must cross to aim at this rack with <paramref name="def"/> in the hands: the slot
        /// points (+0.5 m, the old area) AND the item itself posed in every slot of its group (+<see cref="AimPad"/>). The slot
        /// points alone are the items' anchors: for standing long items (polearms, staffs, bows) that is their feet, so the
        /// box ended ~0.8 m up a 2.3 m rack and looking at the spear's middle (or at the X-ray ghost) gave no target.
        /// Cached per definition (only this fixture's 5 variants ever ask).
        /// </summary>
        Bounds AimVolume(TidyItemDefinition def, Bounds itemLocal)
        {
            if (aimDef == def) return aimLocal;
            Bounds box = areaLocal;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!Takes(i, def)) continue;
                LocalPose(i, itemLocal, out Vector3 p, out Quaternion r);
                box.Encapsulate(new Bounds(p + r * itemLocal.center, AabbHalf(itemLocal.extents, r) * 2f + Vector3.one * (2f * AimPad)));
            }
            aimDef = def;
            aimLocal = box;
            return box;
        }

        /// <summary>
        /// The view ray is on this rack: it crosses the item's aim volume or the rack's own drawn box (its corners, the
        /// header, a canopy), or the first solid thing it hits is the rack itself.
        /// </summary>
        bool Aimed(TidyItemDefinition def, Bounds itemLocal, Ray ray) => Aimed(def, itemLocal, ray, out _);

        /// <param name="rackInView">The crosshair really reaches the rack: it is the first solid thing on the ray, or
        /// nothing solid lies between the eye and where the ray enters the rack's box.</param>
        bool Aimed(TidyItemDefinition def, Bounds itemLocal, Ray ray, out bool rackInView)
        {
            rackInView = false;
            float reach = aimReach + PlacementSlot.AimReachBonus;
            var localRay = new Ray(transform.InverseTransformPoint(ray.origin), transform.InverseTransformDirection(ray.direction));
            float enter = float.MaxValue;
            if (AimVolume(def, itemLocal).IntersectRay(localRay, out float dist) && dist <= reach) enter = Mathf.Max(0f, dist);
            if (RackBox.IntersectRay(localRay, out dist) && dist <= reach) enter = Mathf.Min(enter, Mathf.Max(0f, dist));
            bool hit = FixtureUnderRay(ray, reach) == this;
            if (hit) rackInView = true;
            else if (enter < float.MaxValue) rackInView = SightTo(ray.origin, transform.TransformPoint(localRay.GetPoint(enter + 0.02f)));
            return hit || enter < float.MaxValue;
        }

        bool rackBoxKnown;
        Bounds rackBox;

        /// <summary>
        /// The rack's drawn parts in its own space (measured once, on first use): no placed items, no lamp bar hung above
        /// it ("Raf Lambası"), no shadow-slot quads.
        /// </summary>
        Bounds RackBox
        {
            get
            {
                if (rackBoxKnown) return rackBox;
                rackBoxKnown = true;
                rackBox = areaLocal;
                bool any = false;
                foreach (Renderer r in GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || r.GetComponentInParent<TidyItem>()) continue; // a disabled renderer reports empty bounds
                    Transform p = r.transform.parent;
                    if (p && (p.name == "Raf Lambası" || p.name == "Raf Gölgeleri") || r.name == "Raf Gölgeleri") continue;
                    Bounds wb = r.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 q = transform.InverseTransformPoint(wb.min + Vector3.Scale(wb.size, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1)));
                        if (!any) { rackBox = new Bounds(q, Vector3.zero); any = true; } else rackBox.Encapsulate(q);
                    }
                }
                return rackBox;
            }
        }

        static readonly RaycastHit[] aimHits = new RaycastHit[16];
        static int aimFrame = -1;
        static Ray aimRay;
        static float aimReachUsed;
        static DisplayFixture aimFixture;

        /// <summary>Items (loose or placed) and the player never block, so they are not in the masks.</summary>
        static int SolidMask => ~((1 << ItemPhysics.ItemLayer) | (1 << ItemPhysics.PlayerLayer));

        /// <summary>The fixture whose own parts are the first solid thing on the view ray (items and the player ignored), or null.</summary>
        static DisplayFixture FixtureUnderRay(Ray ray, float reach)
        {
            if (aimFrame == Time.frameCount && aimRay.origin == ray.origin && aimRay.direction == ray.direction && aimReachUsed == reach) return aimFixture;
            aimFrame = Time.frameCount;
            aimRay = ray;
            aimReachUsed = reach;
            aimFixture = null;
            int n = Physics.RaycastNonAlloc(ray, aimHits, reach, SolidMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Collider nearest = null;
            for (int i = 0; i < n; i++)
            {
                Collider col = aimHits[i].collider;
                if (col is CharacterController) continue;
                if (aimHits[i].distance < best) { best = aimHits[i].distance; nearest = col; }
            }
            if (nearest) aimFixture = nearest.GetComponentInParent<DisplayFixture>();
            return aimFixture;
        }

        /// <summary>
        /// The view ray is on <paramref name="item"/>'s own rack but its group has no free slot (HUD: "ROW FULL"), or null.
        /// </summary>
        public static DisplayFixture FullRackUnderView(TidyItem item)
        {
            if (!item || !item.Definition || !PlacementSlot.HasViewRay) return null;
            foreach (DisplayFixture f in all)
                if (f.Accepts(item.Definition) && !f.HasFreeSlotFor(item.Definition) && f.Aimed(item.Definition, item.LocalBounds, PlacementSlot.ViewRay))
                    return f;
            return null;
        }

        /// <summary>
        /// Which free slot the held item would go to: when the view ray is on this rack (<see cref="Aimed"/>), the free slot
        /// of the item's group nearest the crosshair that the eye can see; else the slot nearest the item when it is held
        /// close. -1 = none.
        /// </summary>
        public int PickSlot(TidyItem item, out float score)
        {
            score = float.MaxValue;
            if (!item || !HasFreeSlotFor(item.Definition)) return -1;
            TidyItemDefinition def = item.Definition;
            Bounds b = item.LocalBounds;

            if (PlacementSlot.HasViewRay)
            {
                Ray ray = PlacementSlot.ViewRay;
                if (Aimed(def, b, ray, out bool rackInView))
                {
                    int i = SlotNearestRay(def, ray, b, rackInView, out float off);
                    if (i >= 0) { score = off; return i; }
                }
            }

            Vector3 c = item.VisualBounds().center;
            Vector3 lc = transform.InverseTransformPoint(c);
            Bounds near = areaLocal;
            near.Expand(snapRadius * 2f);
            if (!near.Contains(lc)) return -1;
            int j = NearestFreeSlot(def, c, b);
            if (j < 0) return -1;
            float d = Vector3.Distance(CenterFor(j, b), c);
            if (d > snapRadius + 0.6f) return -1;
            if (PlacementSlot.HasViewRay && !InSight(PlacementSlot.ViewRay.origin, j, b)) return -1;
            score = 0.5f + d;
            return j;
        }

        static readonly RaycastHit[] sightHits = new RaycastHit[16];

        public bool InSight(Vector3 eye, int index) => index >= 0 && index < SlotCount && SightTo(eye, SlotCenter(index));
        bool InSight(Vector3 eye, int index, Bounds itemLocal) => SightTo(eye, CenterFor(index, itemLocal));

        /// <summary>Walls and other furniture block; the player, items and this fixture don't.</summary>
        bool SightTo(Vector3 eye, Vector3 target)
        {
            Vector3 to = target - eye;
            float dist = to.magnitude;
            if (dist < 0.05f) return true;
            // Items are left out by the mask: a ray through the heap filled the 16 hits with item parts and could miss the wall.
            int n = Physics.RaycastNonAlloc(eye, to / dist, sightHits, dist - 0.03f, SolidMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider col = sightHits[i].collider;
                if (col is CharacterController) continue;
                if (col.attachedRigidbody && col.attachedRigidbody.GetComponent<TidyItem>()) continue;
                if (col.transform.IsChildOf(transform)) continue;
                return false;
            }
            return true;
        }

        /// <summary>Best fixture slot in range for the held item (look-to-place or held close).</summary>
        public static TidySpot FindFor(TidyItem item)
        {
            if (!item || !item.Definition) return TidySpot.None;
            DisplayFixture best = null;
            int bestIndex = -1;
            float bestScore = float.MaxValue;
            foreach (DisplayFixture f in all)
            {
                if (!f.HasFreeSlotFor(item.Definition)) continue;
                int i = f.PickSlot(item, out float score);
                if (i >= 0 && score < bestScore) { best = f; bestIndex = i; bestScore = score; }
            }
            return best ? new TidySpot(best, bestIndex) : TidySpot.None;
        }

        /// <summary>
        /// Nearest fixture with room for this item's variant, at the free slot of its group nearest to
        /// <paramref name="from"/> (<see cref="NearestFreeSlotFor"/>).
        /// </summary>
        public static TidySpot TargetFor(TidyItemDefinition def, Vector3 from)
        {
            DisplayFixture best = null;
            float bestD = float.MaxValue;
            foreach (DisplayFixture f in all)
            {
                if (!f.HasFreeSlotFor(def)) continue;
                float d = (f.AreaCenter - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = f; }
            }
            if (!best) return TidySpot.None;
            int index = best.NearestFreeSlotFor(def, from);
            return index >= 0 ? new TidySpot(best, index) : TidySpot.None;
        }

        // ---------------- Placing ----------------

        /// <summary>Places the item in the nearest free slot of its group (debug / tidy-all). False if it doesn't fit here.</summary>
        public bool TryPlace(TidyItem item)
        {
            if (!item || !HasFreeSlotFor(item.Definition)) return false;
            return PlaceAt(item, NearestFreeSlot(item.Definition, item.VisualBounds().center, item.LocalBounds));
        }

        /// <summary>Snaps the item into slot <paramref name="index"/>; false if that slot is taken or belongs to another variant.</summary>
        public bool PlaceAt(TidyItem item, int index)
        {
            if (!item || item.IsPlaced || !IsFreeFor(index, item.Definition)) return false;
            occupants[index] = item;
            ReservedCount++;
            item.NotifyPlaced(new TidySpot(this, index));
            StartCoroutine(SnapRoutine(item, index));
            return true;
        }

        /// <summary>
        /// Loading a save: puts the item straight into the slot (no snap animation, no events, no credits),
        /// counts it for the room and lights the fixture if this completes it. False if the slot is taken or belongs to
        /// another variant (an older save): the caller re-slots it with <see cref="FirstFreeSlotFor"/>.
        /// </summary>
        public bool Restore(TidyItem item, int index)
        {
            if (!item || item.IsPlaced || !IsFreeFor(index, item.Definition)) return false;
            occupants[index] = item;
            settled[index] = true;
            ReservedCount++;
            FilledCount++;
            item.NotifyPlaced(new TidySpot(this, index));
            PoseFor(index, item.LocalBounds, out Vector3 p, out Quaternion r);
            item.transform.SetPositionAndRotation(p, r);
            item.transform.SetParent(transform, true);
            if (Room) Room.AddRestored();
            if (IsComplete) SetLit(true, animate: false);
            SlotsChanged?.Invoke(this);
            return true;
        }

        IEnumerator SnapRoutine(TidyItem item, int index)
        {
            Transform t = item.transform;
            PoseFor(index, item.LocalBounds, out Vector3 toPos, out Quaternion toRot);
            Vector3 fromPos = t.position;
            Quaternion fromRot = t.rotation;
            Vector3 baseScale = t.localScale;

            for (float time = 0f; time < snapDuration; time += Time.deltaTime)
            {
                float eased = EaseOutBack(time / snapDuration);
                t.SetPositionAndRotation(Vector3.LerpUnclamped(fromPos, toPos, eased), Quaternion.SlerpUnclamped(fromRot, toRot, eased));
                yield return null;
            }
            t.SetPositionAndRotation(toPos, toRot);
            t.SetParent(transform, true);

            settled[index] = true;
            FilledCount++;
            SlotsChanged?.Invoke(this);
            ItemPlaced?.Invoke(this, index, item);
            if (IsComplete)
            {
                SetLit(true, animate: true);
                Completed?.Invoke(this);
            }

            const float pulse = 0.18f;
            for (float time = 0f; time < pulse; time += Time.deltaTime)
            {
                t.localScale = baseScale * (1f + Mathf.Sin(time / pulse * Mathf.PI) * 0.08f);
                yield return null;
            }
            t.localScale = baseScale;
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.4f, c3 = c1 + 1f;
            float p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }

        // ---------------- Glow ----------------

        void SetupGlow()
        {
            if (glowRenderers == null || glowRenderers.Length == 0) return;
            if (glowMaterials == null || glowMaterials.Length != glowRenderers.Length)
            {
                var cache = new Dictionary<Material, Material>();
                glowMaterials = new Material[glowRenderers.Length][];
                for (int r = 0; r < glowRenderers.Length; r++)
                {
                    Renderer rend = glowRenderers[r];
                    if (!rend) continue;
                    Material[] shared = rend.sharedMaterials;
                    var mats = new Material[shared.Length];
                    for (int m = 0; m < shared.Length; m++)
                    {
                        if (!shared[m]) continue;
                        if (!cache.TryGetValue(shared[m], out Material inst))
                        {
                            inst = new Material(shared[m]) { name = shared[m].name + " (" + name + ")" };
                            inst.EnableKeyword("_EMISSION");
                            inst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                            cache[shared[m]] = inst;
                        }
                        mats[m] = inst;
                    }
                    rend.sharedMaterials = mats;
                    glowMaterials[r] = mats;
                }
            }
            SetLit(IsComplete, animate: false);
        }

        void SetLit(bool lit, bool animate)
        {
            if (glowMaterials == null) return;
            if (glowCo != null) { StopCoroutine(glowCo); glowCo = null; }
            if (lit && animate && isActiveAndEnabled) glowCo = StartCoroutine(LightUp());
            else ApplyGlow(lit ? litEmission : dimEmission, lit ? 1f : 0f);
        }

        IEnumerator LightUp()
        {
            // Quick flash above the final brightness, then settle.
            const float rise = 0.25f, settle = 0.9f;
            float over = TidyHero.Player.Comfort.ReducedFlashes ? 1.4f : 2.2f; // FLASHES: REDUCED = a smaller overshoot
            for (float t = 0f; t < rise; t += Time.deltaTime)
            {
                float k = t / rise;
                ApplyGlow(Mathf.Lerp(dimEmission, litEmission * over, k * k), k);
                yield return null;
            }
            for (float t = 0f; t < settle; t += Time.deltaTime)
            {
                ApplyGlow(Mathf.Lerp(litEmission * over, litEmission, Mathf.SmoothStep(0f, 1f, t / settle)), 1f);
                yield return null;
            }
            ApplyGlow(litEmission, 1f);
            glowCo = null;
        }

        /// <summary>
        /// Hero Combo: the status LED blinks up for a moment after <paramref name="delay"/> s (a finished row, the
        /// Team-Up wave along a run) and settles back to its state (dim, or lit when the fixture is full). The full-rack
        /// light-up wins: no flash while it runs.
        /// </summary>
        public void FlashStatus(float delay, float peak = 1f)
        {
            if (glowMaterials == null || !isActiveAndEnabled) return;
            StartCoroutine(FlashRoutine(delay, peak));
        }

        IEnumerator FlashRoutine(float delay, float peak)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            const float rise = 0.12f, fall = 0.55f;
            float top = litEmission * (TidyHero.Player.Comfort.ReducedFlashes ? 1.25f : 1.6f) * peak;
            for (float t = 0f; t < rise + fall; t += Time.deltaTime)
            {
                if (glowCo != null) yield break;
                float baseI = IsComplete ? litEmission : dimEmission;
                float k = t < rise ? t / rise : 1f - Mathf.SmoothStep(0f, 1f, (t - rise) / fall);
                ApplyGlow(Mathf.Lerp(baseI, top, k), IsComplete ? 1f : k);
                yield return null;
            }
            if (glowCo == null) SetLit(IsComplete, animate: false);
        }

        /// <summary>Emission = owner color x intensity; base color goes from a dark tint (off) to the hero color (on).</summary>
        void ApplyGlow(float intensity, float baseLit)
        {
            Color hero = HeroInfo.Color(owner);
            Color baseCol = Color.Lerp(hero * 0.45f, hero, baseLit); // dim = a deep tint of the hero color, never black
            baseCol.a = 1f;
            Color emission = hero * intensity;
            emission.a = 1f;
            foreach (Material[] mats in glowMaterials)
            {
                if (mats == null) continue;
                foreach (Material m in mats)
                {
                    if (!m) continue;
                    if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, baseCol);
                    if (m.HasProperty(EmissionColorId)) m.SetColor(EmissionColorId, emission);
                }
            }
        }

        // ---------------- Debug ----------------

        void OnDrawGizmosSelected()
        {
            if (slotPositions == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.8f);
            foreach (Vector3 p in slotPositions) Gizmos.DrawWireSphere(p, 0.04f);
        }
    }
}
