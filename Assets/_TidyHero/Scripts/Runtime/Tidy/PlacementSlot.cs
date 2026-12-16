using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// The "correct place" for one item. While the matching item is held, a ghost preview
    /// shows where it goes; clicking while looking at the ghost (or holding the item close to it)
    /// snaps it into place.
    /// </summary>
    public class PlacementSlot : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly List<PlacementSlot> all = new();
        static readonly Dictionary<TidyItemDefinition, List<PlacementSlot>> byItem = new();
        public static IReadOnlyList<PlacementSlot> All => all;

        /// <summary>The player's view ray this frame (set by the interactor), used for look-to-place.</summary>
        public static Ray ViewRay { get; set; }
        public static bool HasViewRay { get; set; }
        /// <summary>Range of the Super Vision beacon (TargetBeacon) around the held item's home.</summary>
        public static float RevealDistance { get; set; } = 9f;
        /// <summary>
        /// The see-through ghost of the held item (exact slots and fixture slots) only appears this close
        /// (eye to spot, meters). Finding the right place is the game; the ghost just confirms it up close.
        /// </summary>
        public const float GhostDistance = 2.5f;
        /// <summary>Extra look-to-place distance (Telekinesis upgrade), for exact slots and display fixtures.</summary>
        public static float AimReachBonus { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { all.Clear(); byItem.Clear(); shownGhosts.Clear(); HasViewRay = false; AimReachBonus = 0f; }

        [SerializeField] TidyItemDefinition accepts;
        [SerializeField] float snapRadius = 0.6f;
        [SerializeField] Renderer[] ghost; // one renderer per model part
        [SerializeField] Color ghostColor = new(0.55f, 0.95f, 1f, 0.5f);
        [SerializeField] float ghostNearAlpha = 0.75f;
        [SerializeField] float snapDuration = 0.35f;
        [Tooltip("Optional: the slot only takes the item while this drawer is open.")]
        [SerializeField] Drawer container;
        [Tooltip("Furniture the slot sits on/in; its own parts don't block the line of sight.")]
        [SerializeField] Transform owner;

        public TidyItemDefinition AcceptedItem => accepts;
        public bool IsFilled { get; private set; }
        public TidyItem Occupant { get; private set; }
        public RoomZone Room { get; internal set; }
        public Drawer Container => container;
        public bool Reachable => !container || container.IsOpen;

        /// <summary>Raised after the snap animation finishes.</summary>
        public event Action<PlacementSlot, TidyItem> Filled;

        MaterialPropertyBlock block;
        bool ghostShown;
        Vector3 centerLocal;
        float aimRadius = 0.3f;
        bool centerKnown;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            ApplyGhost(false, true);
        }

        void OnEnable()
        {
            all.Add(this);
            Register();
        }

        void OnDisable()
        {
            all.Remove(this);
            if (accepts && byItem.TryGetValue(accepts, out var list)) list.Remove(this);
        }

        void Register()
        {
            if (!accepts) return;
            if (!byItem.TryGetValue(accepts, out var list)) byItem[accepts] = list = new List<PlacementSlot>();
            if (!list.Contains(this)) list.Add(this);
        }

        /// <summary>Sets up a slot created at runtime (by the mess generator).</summary>
        public void Configure(TidyItemDefinition item, Renderer[] ghostParts, float radius, Drawer drawer, Transform furniture = null)
        {
            owner = furniture;
            if (accepts && byItem.TryGetValue(accepts, out var old)) old.Remove(this);
            accepts = item;
            ghost = ghostParts;
            snapRadius = radius;
            container = drawer;
            centerKnown = false;
            ApplyGhost(false, true);
            if (isActiveAndEnabled) Register();
        }

        /// <summary>Visual center of the item once placed (world space).</summary>
        public Vector3 Center
        {
            get
            {
                if (!centerKnown && ghost != null && ghost.Length > 0)
                {
                    // From the meshes themselves: a hidden (disabled) renderer reports empty bounds.
                    Bounds b = default;
                    bool any = false;
                    foreach (Renderer r in ghost)
                    {
                        if (!r) continue;
                        var mf = r.GetComponent<MeshFilter>();
                        if (!mf || !mf.sharedMesh) continue;
                        Bounds mb = mf.sharedMesh.bounds;
                        for (int i = 0; i < 8; i++)
                        {
                            Vector3 corner = mb.min + Vector3.Scale(mb.size, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1));
                            Vector3 w = r.transform.TransformPoint(corner);
                            if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
                        }
                    }
                    if (any)
                    {
                        centerLocal = transform.InverseTransformPoint(b.center);
                        aimRadius = Mathf.Clamp(b.extents.magnitude * 0.8f, 0.18f, 0.6f);
                        centerKnown = true;
                    }
                }
                return transform.TransformPoint(centerLocal);
            }
        }

        public bool CanAccept(TidyItem item) => !IsFilled && item && item.Definition == accepts && Reachable;

        /// <summary>The held item is close to the slot, or the player looks right at the ghost.</summary>
        public bool IsInRange(TidyItem item)
        {
            Vector3 c = Center;
            // Never through a wall: the player must actually see the spot.
            if (HasViewRay && !InSight(ViewRay.origin)) return false;
            if ((item.VisualBounds().center - c).sqrMagnitude <= (snapRadius + 0.15f) * (snapRadius + 0.15f)) return true;
            if (!HasViewRay) return false;
            Vector3 to = c - ViewRay.origin;
            float along = Vector3.Dot(to, ViewRay.direction);
            if (along < 0.2f || along > 4.5f + AimReachBonus) return false;
            float off = (to - ViewRay.direction * along).magnitude;
            return off <= aimRadius + 0.06f * along; // a little more forgiving further away
        }

        static readonly RaycastHit[] sightHits = new RaycastHit[16];
        int sightFrame = -1;
        bool sightCached;

        /// <summary>
        /// Clear line of sight from the eye to the spot. The slot's own furniture (its boards and sides),
        /// loose/placed items and the player don't count as blockers; walls, doors and other furniture do.
        /// </summary>
        public bool InSight(Vector3 eye)
        {
            if (sightFrame == Time.frameCount) return sightCached;
            sightFrame = Time.frameCount;
            Vector3 c = Center;
            Vector3 to = c - eye;
            float dist = to.magnitude;
            sightCached = true;
            if (dist < 0.05f) return true;
            int n = Physics.RaycastNonAlloc(eye, to / dist, sightHits, dist - 0.03f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider col = sightHits[i].collider;
                if (col is CharacterController) continue;
                if (col.attachedRigidbody && col.GetComponentInParent<TidyItem>()) continue;
                if (owner && col.transform.IsChildOf(owner)) continue;
                if (container && col.transform.IsChildOf(container.transform)) continue;
                sightCached = false;
                break;
            }
            return sightCached;
        }

        /// <summary>Free slot waiting for this item (there is normally exactly one).</summary>
        public static PlacementSlot TargetFor(TidyItemDefinition def)
        {
            if (!def || !byItem.TryGetValue(def, out var list)) return null;
            foreach (PlacementSlot s in list) if (!s.IsFilled) return s;
            return null;
        }

        /// <summary>Nearest free, matching slot in range, or null.</summary>
        public static PlacementSlot FindFor(TidyItem item)
        {
            if (!item || !item.Definition || !byItem.TryGetValue(item.Definition, out var list)) return null;
            PlacementSlot best = null;
            float bestDist = float.MaxValue;
            foreach (PlacementSlot slot in list)
            {
                if (!slot.CanAccept(item) || !slot.IsInRange(item)) continue;
                float d = (item.transform.position - slot.transform.position).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = slot; }
            }
            return best;
        }

        public void Place(TidyItem item, bool ignoreDrawer = false)
        {
            if (IsFilled || !item || item.IsPlaced || item.Definition != accepts || (!ignoreDrawer && !Reachable)) return;
            IsFilled = true;
            Occupant = item;
            item.NotifyPlaced(new TidySpot(this));
            ApplyGhost(false, true);
            StartCoroutine(SnapRoutine(item));
        }

        /// <summary>Loading a save: puts the item straight in place (no animation, no events), counted for the room.</summary>
        public bool Restore(TidyItem item)
        {
            if (IsFilled || !item || item.IsPlaced || item.Definition != accepts) return false;
            IsFilled = true;
            Occupant = item;
            item.NotifyPlaced(new TidySpot(this));
            ApplyGhost(false, true);
            item.transform.SetPositionAndRotation(transform.position, transform.rotation);
            item.transform.SetParent(transform, true);
            if (Room) Room.AddRestored();
            return true;
        }

        IEnumerator SnapRoutine(TidyItem item)
        {
            Transform t = item.transform;
            Vector3 fromPos = t.position;
            Quaternion fromRot = t.rotation;
            Vector3 baseScale = t.localScale;

            for (float time = 0f; time < snapDuration; time += Time.deltaTime)
            {
                float k = time / snapDuration;
                float eased = EaseOutBack(k);
                t.SetPositionAndRotation(
                    Vector3.LerpUnclamped(fromPos, transform.position, eased),
                    Quaternion.SlerpUnclamped(fromRot, transform.rotation, eased));
                yield return null;
            }
            t.SetPositionAndRotation(transform.position, transform.rotation);
            t.SetParent(transform, true); // ride along if the slot moves (e.g. inside a drawer)

            Filled?.Invoke(this, item);

            // Little "settle" pulse.
            const float pulse = 0.18f;
            for (float time = 0f; time < pulse; time += Time.deltaTime)
            {
                float s = 1f + Mathf.Sin(time / pulse * Mathf.PI) * 0.08f;
                t.localScale = baseScale * s;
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

        void ApplyGhost(bool on, bool force = false)
        {
            if (ghost == null || (on == ghostShown && !force)) return;
            ghostShown = on;
            foreach (Renderer r in ghost) if (r) r.enabled = on;
        }

        /// <summary>
        /// Updates the ghosts for the held item (call every frame while holding, and with null on release).
        /// Only the slots for that item are touched: no per-slot Update.
        /// </summary>
        public static void UpdateGhosts(TidyItem held)
        {
            List<PlacementSlot> list = null;
            if (held && held.Definition) byItem.TryGetValue(held.Definition, out list);
            for (int i = shownGhosts.Count - 1; i >= 0; i--)
            {
                PlacementSlot s = shownGhosts[i];
                if (s && (list == null || !list.Contains(s))) s.ApplyGhost(false);
            }
            shownGhosts.Clear();
            if (list == null) return;
            foreach (PlacementSlot s in list)
            {
                if (!s) continue;
                s.UpdateGhost(held);
                if (s.ghostShown) shownGhosts.Add(s);
            }
        }

        static readonly List<PlacementSlot> shownGhosts = new();

        void UpdateGhost(TidyItem held)
        {
            if (IsFilled) { ApplyGhost(false); return; }
            // The ghost only appears when you are close to the right spot: finding it is the game.
            float dist = HasViewRay ? Vector3.Distance(ViewRay.origin, Center) : float.MaxValue;
            bool show = held && held.Definition == accepts && dist < GhostDistance;
            ApplyGhost(show);
            if (!show) return;

            float fade = Mathf.InverseLerp(GhostDistance, GhostDistance - 1f, dist);
            float alpha = Reachable && IsInRange(held)
                ? ghostNearAlpha
                : ghostColor.a * fade * (0.7f + 0.3f * Mathf.Sin(Time.time * 4f));
            block.SetColor(BaseColorId, new Color(ghostColor.r, ghostColor.g, ghostColor.b, alpha));
            foreach (Renderer r in ghost) if (r) r.SetPropertyBlock(block);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = IsFilled ? new Color(0.4f, 1f, 0.5f, 0.6f) : new Color(0.4f, 0.9f, 1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, snapRadius);
        }
    }
}
