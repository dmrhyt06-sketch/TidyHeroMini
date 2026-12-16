using System;
using System.Collections.Generic;
using TidyHero.Environment;
using TidyHero.Tidy;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Player
{
    /// <summary>
    /// Looks at, picks up, carries, rotates and drops <see cref="TidyItem"/>s.
    ///
    /// Items in the hands are a "view model": parented to a Hands rig under the camera, kinematic, colliders off,
    /// no shadow, and SCALED DOWN so the whole item sits within ~0.3 m of the eye. That keeps it inside the player's
    /// capsule (radius 0.35), which walls and racks can never enter, so a held item never pokes through geometry,
    /// and it needs no extra camera, layer or render pass (the comic ink and hatching treat it like any object).
    /// A small item close to the eye looks exactly like the full-size item further away; on release the item
    /// goes back to full size at that "equivalent" spot (pulled in if a wall is closer), so the swap is invisible.
    /// The active item rides lower-right, sized from its bounds; Super Strength carries more piled under it.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] FirstPersonController controller;
        [SerializeField] Camera viewCamera;
        [SerializeField] LayerMask interactionMask = ~0;

        [Header("Reach")]
        [SerializeField] float reach = 3f;

        [Header("Holding")]
        [SerializeField] float rotateSensitivity = 0.35f;
        [SerializeField] float zoomStep = 0.08f;

        public bool InteractionEnabled { get; set; } = true;
        /// <summary>How far away items can be grabbed (Telekinesis upgrade raises it).</summary>
        public float Reach { get => reach; set => reach = Mathf.Max(1f, value); }
        /// <summary>How many items the player can carry at once, the one in the hands included (Super Strength).</summary>
        public int CarryCapacity { get => carryCapacity; set => carryCapacity = Mathf.Max(1, value); }
        int carryCapacity = 1;
        /// <summary>Items carried besides the active one (piled under it in the hands).</summary>
        public IReadOnlyList<TidyItem> Carried => carriedItems;
        /// <summary>Everything carried, the item in the hands included.</summary>
        public int CarriedCount => (Held ? 1 : 0) + carried.Count;
        public bool CanCarryMore => CarriedCount < carryCapacity;
        /// <summary>Where the held item belongs (nearest free spot; for the "finder" upgrade), or invalid.</summary>
        public TidySpot Target { get; private set; }
        public TidyItem Hovered { get; private set; }
        public TidyItem Held { get; private set; }
        public bool IsRotating { get; private set; }
        /// <summary>Spot the held item would snap into if released now (invalid = just drop).</summary>
        public TidySpot PendingSpot { get; private set; }
        /// <summary>Aiming at the held item's own rack, but its row (variant group) has no free slot.</summary>
        public bool RowFullAimed { get; private set; }

        public event Action<TidyItem> PickedUp;
        /// <summary>The item left the hands; the spot is valid when it was put in place.</summary>
        public event Action<TidyItem, TidySpot> Dropped;

        void Update()
        {
            UpdateStack(); // a stack place finishes even while a menu is open (scaled time: the pause menu halts it)
            if (!InteractionEnabled || !controller.HasControl)
            {
                SetHovered(null);
                HoveredDrawer = null;
                HoveredDoor = null;
                if (!InteractionEnabled && CarriedCount > 0) DropAll();
                StopRotating();
                return;
            }

            if (Held) UpdateHeld();
            else UpdateHover();

            PlayerControls c = controller.Controls;
            bool clicked = !ClickBlocked && c.Grab.WasPressedThisFrame() && controller.CursorLockedFrame != Time.frameCount;
            if (clicked)
            {
                if (Held)
                {
                    if (PendingSpot) Release();                    // put it away (takes priority)
                    else if (HoveredDoor) HoveredDoor.Open();      // never drops the item at a door
                    else if (HoveredDrawer) HoveredDrawer.Toggle();
                    else if (Hovered && CanCarryMore) { Stow(); PickUp(Hovered); } // Super Strength: one more
                    else Release();                                // just drop it
                }
                else if (Hovered) PickUp(Hovered);
                else if (HoveredDoor) HoveredDoor.Open();
                else if (HoveredDrawer) HoveredDrawer.Toggle();
            }
            // Not on the frame a menu closed: pad B closes the shop / album and must not also drop the item.
            else if (Held && c.DropItem.WasPressedThisFrame() && controller.CursorLockedFrame != Time.frameCount) Release();
            else if (Held && carried.Count > 0 && c.SwitchItem.WasPressedThisFrame()) SwitchToNext();
        }

        /// <summary>Drawer under the crosshair (only while the hands are empty).</summary>
        public Drawer HoveredDrawer { get; private set; }

        /// <summary>Shut (or closing) blast door under the crosshair within reach, with or without an item in the hands.</summary>
        public BlastDoor HoveredDoor { get; private set; }

        /// <summary>Something else is under the crosshair this frame (Freckles has no collider): no item or drawer hover.</summary>
        public bool HoverBlocked { get; set; }

        /// <summary>The grab key belongs to something else this frame (Freckles' gift): it neither drops, places nor grabs.</summary>
        public bool ClickBlocked { get; set; }

        void UpdateHover()
        {
            TidyItem found = null;
            Drawer drawer = null;
            BlastDoor door = null;
            if (!HoverBlocked && LookRaycast(out RaycastHit hit))
            {
                TidyItem item = hit.collider.GetComponentInParent<TidyItem>();
                if (item && item.CanBeGrabbed) found = item;
                else if (!item) { drawer = hit.collider.GetComponentInParent<Drawer>(); door = DoorOf(hit); }
            }
            SetHovered(found);
            HoveredDrawer = drawer;
            HoveredDoor = door;
        }

        readonly RaycastHit[] lookHits = new RaycastHit[16];

        /// <summary>
        /// Nearest hit along the view ray, ignoring the player's own colliders. The camera sits inside the
        /// player's capsule, so a plain raycast hits the player itself when looking down at the floor.
        /// </summary>
        bool LookRaycast(out RaycastHit nearest)
        {
            nearest = default;
            Transform cam = viewCamera.transform;
            int n = Physics.RaycastNonAlloc(cam.position, cam.forward, lookHits, reach, interactionMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Collider c = lookHits[i].collider;
                if (c.transform.IsChildOf(controller.transform)) continue;
                if (lookHits[i].distance < best) { best = lookHits[i].distance; nearest = lookHits[i]; }
            }
            return best < float.MaxValue;
        }

        static BlastDoor DoorOf(in RaycastHit hit)
        {
            BlastDoor door = hit.distance < DoorReach ? hit.collider.GetComponentInParent<BlastDoor>() : null;
            return door && door.CanOpen ? door : null;
        }

        /// <summary>Doors are opened from nearby, also with Telekinesis.</summary>
        const float DoorReach = 3.2f;

        Drawer DrawerUnderCrosshair()
        {
            HoveredDoor = null;
            if (!LookRaycast(out RaycastHit hit)) return null;
            if (hit.collider.GetComponentInParent<TidyItem>()) return null;
            HoveredDoor = DoorOf(hit);
            return hit.collider.GetComponentInParent<Drawer>();
        }

        void SetHovered(TidyItem item)
        {
            if (Hovered == item) return;
            if (Hovered) Hovered.SetHighlighted(false);
            Hovered = item;
            if (Hovered) Hovered.SetHighlighted(true);
        }

        void UpdateHeld()
        {
            PlayerControls c = controller.Controls;

            // Wheel: the item in the hands comes closer (bigger) or goes further (smaller). Kept between items.
            float scroll = c.ReadZoom(); // wheel, or LT + D-pad up / down on a gamepad
            if (Mathf.Abs(scroll) > 0.01f) holdZoom = Mathf.Clamp(holdZoom - Mathf.Sign(scroll) * zoomStep, 0.7f, 1.4f);

            IsRotating = c.Rotate.IsPressed();
            controller.LookSuppressed = IsRotating;
            controller.HoldsItem = active != null;
            if (IsRotating && active != null)
            {
                // Mouse pixels, or the right stick (while LT is held) at up to ~240 degrees per second.
                Vector2 d = c.Look.ReadValue<Vector2>() * rotateSensitivity
                            + c.LookStick.ReadValue<Vector2>() * (240f * Mathf.Min(Time.unscaledDeltaTime, 0.05f));
                active.Turn = Quaternion.AngleAxis(-d.x, Vector3.up) * Quaternion.AngleAxis(d.y, Vector3.right) * active.Turn;
            }

            Transform cam = viewCamera.transform;
            PlacementSlot.ViewRay = new Ray(cam.position, cam.forward);
            PlacementSlot.HasViewRay = true;

            // Where it belongs (only shown by the HUD / beacon once the "finder" upgrade exists).
            Target = TidySpot.TargetFor(Held, cam.position);

            PendingSpot = TidySpot.FindFor(Held);
            // On its own rack but no free slot of its group: the HUD says so instead of a bare "DROP".
            RowFullAimed = !PendingSpot && DisplayFixture.FullRackUnderView(Held);
            // Stack place: how many items this click puts on the rack (the HUD shows "x4").
            StackPlaceCount = PendingSpot ? 1 + (PendingSpot.Fixture ? StackExtras(PendingSpot.Fixture, Held.Definition, false, default) : 0) : 0;
            PlacementSlot.UpdateGhosts(Held);
            // The ghost only shows up close (eye to where the item's middle will be, not its anchor point: a standing
            // spear's anchor is at its feet); from further away the prompt still says it will go on the rack.
            if (PendingSpot.Fixture && (PendingSpot.Fixture.CenterFor(PendingSpot.Index, Held.LocalBounds) - cam.position).sqrMagnitude
                                       < PlacementSlot.GhostDistance * PlacementSlot.GhostDistance)
            {
                PendingSpot.Fixture.PoseFor(PendingSpot.Index, Held.LocalBounds, out Vector3 gp, out Quaternion gr);
                PlacementGhost.Show(Held.Definition, gp, gr);
            }
            else PlacementGhost.Hide();
            // Hands full: a drawer under the crosshair can still be opened/closed with a click,
            // and with Super Strength another loose item can be picked up on top.
            if (PendingSpot) { HoveredDrawer = null; HoveredDoor = null; SetHovered(null); }
            else if (CanCarryMore) UpdateHover();
            else
            {
                SetHovered(null);
                HoveredDrawer = DrawerUnderCrosshair();
            }
        }

        void PickUp(TidyItem item)
        {
            SetHovered(null);
            // Whatever rested on it falls instead of hanging in the air (sleeping bodies don't notice on their own).
            ItemPhysics.WakeAround(item.VisualBounds(), item.Body);
            Held = item;
            item.NotifyGrabbed();
            active = TakeInHands(item);
            PickedUp?.Invoke(item);
        }

        public void Release()
        {
            if (!Held) return;
            TidyItem item = Held;
            HandItem entry = active;
            // Pick the spot first, while the view ray is still valid (look-to-place).
            TidySpot spot = TidySpot.FindFor(item);
            ClearHands();

            PutDown(entry, throwVelocity * 0.5f);
            item.NotifyReleased();

            if (!(spot && spot.Place(item))) spot = TidySpot.None;

            Dropped?.Invoke(item, spot);

            // Stack place (round 34): every other carried item that fits a free slot of the same rack follows in a quick cascade.
            if (spot.Fixture && InteractionEnabled) StackExtras(spot.Fixture, null, true, spot.Center);

            // Super Strength: the next carried item comes to the hands (one the cascade isn't taking).
            if (carried.Count > 0 && InteractionEnabled) MakeActive(PickNext(spot));
        }

        /// <summary>Forgets the active item (it stays wherever the caller puts it).</summary>
        void ClearHands()
        {
            Held = null;
            active = null;
            PendingSpot = TidySpot.None;
            StackPlaceCount = 0;
            RowFullAimed = false;
            Target = TidySpot.None;
            PlacementSlot.UpdateGhosts(null);
            PlacementGhost.Hide();
            PlacementSlot.HasViewRay = false;
            StopRotating();
        }

        // ---------------- Carrying several items (Super Strength) ----------------

        readonly List<HandItem> carried = new();
        readonly List<TidyItem> carriedItems = new();

        /// <summary>The active item goes onto the pile in the arms and the hands are free for one more.</summary>
        void Stow()
        {
            if (!Held) return;
            HandItem entry = active;
            ClearHands();
            entry.Item.SetDimmed(true);
            carried.Add(entry);
            carriedItems.Add(entry.Item);
        }

        /// <summary>Carried item <paramref name="index"/> comes up to the top of the pile, into the hands.</summary>
        void MakeActive(int index)
        {
            if (index < 0 || index >= carried.Count) return;
            HandItem entry = carried[index];
            carried.RemoveAt(index);
            carriedItems.RemoveAt(index);
            if (!entry.Item) { if (carried.Count > 0) MakeActive(0); return; }
            entry.Item.SetDimmed(false);
            SetPileHidden(entry, false);
            entry.Pop = 0f;
            active = entry;
            Held = entry.Item;
            Held.NotifyGrabbed();
            PickedUp?.Invoke(Held);
        }

        /// <summary>Next item for the hands, preferably one for the rack just used; never one a stack cascade is taking (-1 = none).</summary>
        int PickNext(TidySpot justUsed)
        {
            int first = -1;
            bool prefer = justUsed.Fixture && justUsed.Fixture.HasFreeSlot;
            for (int i = 0; i < carried.Count; i++)
            {
                TidyItem it = carried[i].Item;
                if (!it || IsQueued(it)) continue;
                if (first < 0) first = i;
                if (prefer && justUsed.Fixture.Accepts(it.Definition)) return i;
            }
            return first;
        }

        /// <summary>R: the item in the hands goes to the bottom of the pile, the next one comes up.</summary>
        public void SwitchToNext()
        {
            if (!Held || carried.Count == 0) return;
            Stow();
            MakeActive(PickNext(TidySpot.None));
        }

        // ---------------- Stack place: one click puts every fitting carried item on the aimed rack ----------------

        /// <summary>Seconds between two items of a stack place; each goes through the normal placement (snap, credits, combo).</summary>
        public const float StackStagger = 0.08f;
        /// <summary>Items a click would put on the aimed spot now, the one in the hands included (0 = not aiming at a spot).</summary>
        public int StackPlaceCount { get; private set; }
        /// <summary>Test hook: carried items placed by stack cascades.</summary>
        public int StackPlaced { get; private set; }
        /// <summary>Items still waiting in a cascade.</summary>
        public int StackPending => stack.Count;

        struct StackJob { public TidyItem Item; public DisplayFixture Fixture; public Vector3 From; }
        readonly List<StackJob> stack = new();
        readonly List<int> stackGroups = new();
        float stackNextAt;

        bool IsQueued(TidyItem item)
        {
            for (int i = 0; i < stack.Count; i++) if (stack[i].Item == item) return true;
            return false;
        }

        /// <summary>
        /// Carried items (not already queued) that fit a free slot of <paramref name="f"/>, counting slots per variant group;
        /// <paramref name="activeDef"/> = the item in the hands, which takes its slot first. <paramref name="queue"/> = queue them.
        /// </summary>
        int StackExtras(DisplayFixture f, TidyItemDefinition activeDef, bool queue, Vector3 from)
        {
            stackGroups.Clear();
            if (activeDef) stackGroups.Add(f.GroupOf(activeDef));
            for (int k = 0; k < stack.Count; k++)
                if (stack[k].Fixture == f && stack[k].Item) stackGroups.Add(f.GroupOf(stack[k].Item.Definition));
            int n = 0;
            for (int i = 0; i < carried.Count; i++)
            {
                TidyItem it = carried[i].Item;
                if (!it || !f.Accepts(it.Definition) || IsQueued(it)) continue;
                int g = f.GroupOf(it.Definition), used = 0;
                for (int k = 0; k < stackGroups.Count; k++) if (stackGroups[k] == g) used++;
                if (used >= f.FreeSlotsFor(it.Definition)) continue;
                stackGroups.Add(g);
                n++;
                if (!queue) continue;
                if (stack.Count == 0) stackNextAt = Time.time + StackStagger;
                stack.Add(new StackJob { Item = it, Fixture = f, From = from });
            }
            return n;
        }

        /// <summary>One cascade item per <see cref="StackStagger"/>: from the pile onto its rack through the normal placement.</summary>
        void UpdateStack()
        {
            if (stack.Count == 0 || Time.time < stackNextAt) return;
            stackNextAt = Time.time + StackStagger;
            StackJob job = stack[0];
            stack.RemoveAt(0);
            int idx = job.Item ? carriedItems.IndexOf(job.Item) : -1; // gone, dropped or back in the hands: skipped
            if (idx >= 0 && job.Fixture && InteractionEnabled)
            {
                int slot = job.Fixture.NearestFreeSlotFor(job.Item.Definition, job.From);
                if (slot >= 0) // else its row filled meanwhile (Freckles): it stays on the pile
                {
                    HandItem e = carried[idx];
                    carried.RemoveAt(idx);
                    carriedItems.RemoveAt(idx);
                    PutDown(e, Vector3.zero);
                    job.Item.NotifyReleased();
                    var spot = new TidySpot(job.Fixture, slot);
                    if (spot.Place(job.Item)) StackPlaced++;
                    else spot = TidySpot.None;
                    Dropped?.Invoke(job.Item, spot);
                }
            }
            // Empty hands but something stayed on the pile: it comes up.
            if (stack.Count == 0 && !Held && carried.Count > 0 && InteractionEnabled) MakeActive(PickNext(TidySpot.None));
        }

        /// <summary>Drops the item in the hands and everything carried (menus, end of shift, debug tools).</summary>
        public void DropAll()
        {
            if (Held)
            {
                TidyItem h = Held;
                HandItem entry = active;
                ClearHands(); // no auto take-out while emptying everything
                PutDown(entry, Vector3.zero);
                h.NotifyReleased();
                Dropped?.Invoke(h, TidySpot.None);
            }
            for (int i = 0; i < carried.Count; i++)
            {
                HandItem e = carried[i];
                if (!e.Item) continue;
                PutDown(e, Vector3.zero);
                e.Item.NotifyReleased();
            }
            carried.Clear();
            carriedItems.Clear();
            stack.Clear();
        }

        // ---------------- Hero powers (Upgrades/Powers) ----------------

        /// <summary>Room left in the hands (Super Strength capacity minus what is carried).</summary>
        public int FreeCarrySlots => Mathf.Max(0, carryCapacity - CarriedCount);

        /// <summary>
        /// Vine Lasso: a loose item goes straight onto the carry pile (into the hands if they are empty). It starts
        /// from where it is on screen, like a normal pick-up. False when the hands are full; <paramref name="overLimit"/>
        /// (Freckles' gift) takes it anyway: nothing more can be picked up until the pile is back under the limit.
        /// </summary>
        public bool AddToPile(TidyItem item, bool overLimit = false)
        {
            if (!item || item.IsPlaced || (!CanCarryMore && !overLimit) || !InteractionEnabled) return false;
            if (!Held) { PickUp(item); return true; }
            HandItem e = TakeInHands(item);
            item.NotifyCarried();
            item.SetDimmed(true);
            carried.Add(e);
            carriedItems.Add(item);
            return true;
        }

        /// <summary>
        /// Lightning Delivery: takes the item out of the hands at full size, where it appears to be (kinematic,
        /// colliders off, still counted as held so nobody grabs it in flight). The next carried item comes forward.
        /// The caller flies it and puts it in place (or calls <see cref="TidyItem.NotifyReleased"/> and turns physics back on).
        /// </summary>
        public TidyItem TakeHeldForPower()
        {
            if (!Held || active == null) return null;
            TidyItem item = Held;
            HandItem e = active;
            Transform h = Hands;
            Vector3 center = h.TransformPoint(e.Pos / Mathf.Max(0.01f, e.K));
            Quaternion rot = h.rotation * e.Rot;
            ClearHands();

            item.transform.SetParent(e.Parent, true);
            item.transform.localScale = e.Scale;
            item.transform.SetPositionAndRotation(center - rot * e.Center, rot);
            item.SetDimmed(false);
            SetPileHidden(e, false);
            for (int i = 0; i < e.Renderers.Length; i++) if (e.Renderers[i]) e.Renderers[i].shadowCastingMode = e.Shadows[i];

            if (carried.Count > 0 && InteractionEnabled) MakeActive(PickNext(TidySpot.None)); // not one a stack cascade is taking
            return item;
        }

        /// <summary>Pile items past the last pile point ride along unseen (the HUD chip counts them).</summary>
        static void SetPileHidden(HandItem e, bool hidden)
        {
            if (e.Hidden == hidden) return;
            e.Hidden = hidden;
            foreach (Renderer r in e.Renderers) if (r) r.forceRenderingOff = hidden;
        }

        void StopRotating()
        {
            IsRotating = false;
            controller.LookSuppressed = false;
            controller.HoldsItem = false;
        }

        // ---------------- The hands (view model) ----------------

        /// <summary>One item in the hands: what to restore on release and its current / wanted pose.</summary>
        sealed class HandItem
        {
            public TidyItem Item;
            public Transform Parent;
            public Vector3 Scale;
            public Renderer[] Renderers;
            public ShadowCastingMode[] Shadows;
            public float Radius;          // bounding-sphere radius at full size
            public Vector3 Center;        // pivot -> visual center, item space at full size
            public Quaternion Rest;       // hold rotation (relative to the line of sight)
            public Quaternion Turn = Quaternion.identity; // the player's own rotation (RMB)
            // Current pose in Hands space: visual center, rotation, scale factor (1 = full size).
            public Vector3 Pos;
            public Quaternion Rot;
            public float K;
            public float Pop;             // 0..1 grab / swap punch
            public bool Hidden;           // on the pile but past the visible ones
        }

        /// <summary>The hand point's distance from the eye. Item + distance stay under ~0.3 m (capsule radius 0.35).</summary>
        const float HandDistance = 0.21f, PileDistance = 0.235f, MaxReachFromEye = 0.3f;
        /// <summary>Hand points on screen (viewport 0..1): the active item lower-right, the pile under it.</summary>
        static readonly Vector2 ActivePoint = new(0.745f, 0.33f);
        /// One point per carried item at max Super Strength (10 in the hands = active + 9): nearest first, the heap grows
        /// outward along the bottom-right and stays clear of the "x3 [R]" chip (right edge, viewport y ~0.33).
        static readonly Vector2[] PilePoints =
        {
            new(0.76f, 0.11f), new(0.86f, 0.16f), new(0.665f, 0.12f),
            new(0.955f, 0.10f), new(0.58f, 0.10f), new(0.615f, 0.225f),
            new(0.935f, 0.215f), new(0.71f, 0.025f), new(0.525f, 0.19f),
        };
        static readonly Vector3[] PileTilt =
        {
            new(10f, -8f, 9f), new(6f, 14f, -12f), new(12f, -16f, 14f),
            new(8f, 20f, -6f), new(14f, -22f, 10f), new(4f, -10f, 18f),
            new(10f, 8f, -16f), new(16f, 4f, 6f), new(6f, -26f, 12f),
        };

        HandItem active;
        Transform hands;
        float holdZoom = 1f;
        Vector3 throwVelocity, lastEquivalent;
        bool hasLastEquivalent;
        // Sway / bob
        float lastYaw, lastPitch, bobPhase, bobAmount;
        Vector2 sway;
        bool hasLastLook;

        Transform Hands
        {
            get
            {
                if (hands) return hands;
                hands = new GameObject("Hands").transform;
                hands.SetParent(viewCamera.transform, false);
                return hands;
            }
        }

        HandItem TakeInHands(TidyItem item)
        {
            Transform h = Hands;
            var e = new HandItem
            {
                Item = item,
                Parent = item.transform.parent,
                Scale = item.transform.localScale,
                Renderers = item.GetComponentsInChildren<Renderer>(),
            };
            e.Shadows = new ShadowCastingMode[e.Renderers.Length];
            for (int i = 0; i < e.Renderers.Length; i++)
            {
                e.Shadows[i] = e.Renderers[i].shadowCastingMode;
                e.Renderers[i].shadowCastingMode = ShadowCastingMode.Off; // no tiny floating shadow at the eye
            }
            Bounds lb = item.LocalBounds;
            e.Radius = Mathf.Max(0.02f, lb.extents.magnitude);
            e.Center = lb.center;
            e.Rest = HoldPose.For(item.Definition, lb);

            // Start exactly where it is on screen: the same direction and apparent size, at hand distance.
            Vector3 worldCenter = item.transform.TransformPoint(Vector3.Scale(lb.center, Inverse(item.transform.localScale)));
            Vector3 local = h.InverseTransformPoint(worldCenter);
            float dist = Mathf.Max(0.05f, local.magnitude);
            e.K = HandDistance / dist;
            e.Pos = local / dist * HandDistance;
            e.Rot = Quaternion.Inverse(h.rotation) * item.transform.rotation;
            e.Pop = 0f;

            Rigidbody body = item.Body;
            if (!body.isKinematic) // already kinematic when a hero power hands it over (Vine Lasso)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; // kinematic bodies can't be ContinuousDynamic
            body.isKinematic = true;
            foreach (Collider col in item.Colliders) col.enabled = false;
            item.transform.SetParent(h, true);
            Apply(e);
            hasLastEquivalent = false;
            throwVelocity = Vector3.zero;
            return e;
        }

        static Vector3 Inverse(Vector3 s) => new(Mathf.Abs(s.x) > 1e-6f ? 1f / s.x : 0f, Mathf.Abs(s.y) > 1e-6f ? 1f / s.y : 0f, Mathf.Abs(s.z) > 1e-6f ? 1f / s.z : 0f);

        /// <summary>Back to full size and physics, at the spot it appears to be at (pulled in when a wall is closer).</summary>
        void PutDown(HandItem e, Vector3 velocity)
        {
            TidyItem item = e.Item;
            if (!item) return;
            SetPileHidden(e, false);
            Transform h = Hands;
            Vector3 eye = viewCamera.transform.position;
            Vector3 center = h.TransformPoint(e.Pos / Mathf.Max(0.01f, e.K));
            Quaternion rot = h.rotation * e.Rot;

            // Don't put it inside a wall or rack: stop short of the first static thing between the eye and that spot.
            Vector3 to = center - eye;
            float dist = to.magnitude;
            if (dist > 0.001f)
            {
                float r = Mathf.Min(e.Radius, 0.25f);
                int n = Physics.SphereCastNonAlloc(eye, r * 0.8f, to / dist, castHits, dist, StaticMask, QueryTriggerInteraction.Ignore);
                float free = dist;
                for (int i = 0; i < n; i++)
                {
                    if (castHits[i].collider.transform.IsChildOf(controller.transform)) continue;
                    if (castHits[i].distance > 0f) free = Mathf.Min(free, castHits[i].distance);
                    else free = Mathf.Min(free, 0.05f);
                }
                center = eye + to / dist * Mathf.Max(0.05f, free);
            }

            item.transform.SetParent(e.Parent, true);
            item.transform.localScale = e.Scale;
            item.transform.SetPositionAndRotation(center - rot * e.Center, rot);
            item.SetDimmed(false);
            for (int i = 0; i < e.Renderers.Length; i++) if (e.Renderers[i]) e.Renderers[i].shadowCastingMode = e.Shadows[i];
            foreach (Collider col in item.Colliders) col.enabled = true;
            Depenetrate(item);

            Rigidbody body = item.Body;
            body.position = item.transform.position;
            body.rotation = item.transform.rotation;
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.linearVelocity = Vector3.ClampMagnitude(velocity, 9f);
            body.angularVelocity = Vector3.zero;
            body.WakeUp();
        }

        static int StaticMask => ~((1 << ItemPhysics.ItemLayer) | (1 << ItemPhysics.PlayerLayer));

        readonly RaycastHit[] castHits = new RaycastHit[8];
        readonly Collider[] overlap = new Collider[16];

        /// <summary>A big item put down right at a wall would start inside it; push it out before physics does it violently.</summary>
        void Depenetrate(TidyItem item)
        {
            Physics.SyncTransforms();
            for (int pass = 0; pass < 3; pass++)
            {
                Vector3 push = Vector3.zero;
                foreach (Collider col in item.Colliders)
                {
                    Bounds b = col.bounds;
                    int n = Physics.OverlapBoxNonAlloc(b.center, b.extents, overlap, Quaternion.identity, StaticMask, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                    {
                        Collider other = overlap[i];
                        if (other.transform.IsChildOf(controller.transform)) continue;
                        if (Physics.ComputePenetration(col, col.transform.position, col.transform.rotation,
                                                       other, other.transform.position, other.transform.rotation, out Vector3 dir, out float d))
                        {
                            Vector3 p = dir * d;
                            if (p.sqrMagnitude > push.sqrMagnitude) push = p;
                        }
                    }
                }
                if (push.sqrMagnitude < 1e-6f) return;
                item.transform.position += push * 1.02f;
                Physics.SyncTransforms();
            }
        }

        void LateUpdate()
        {
            if (active == null && carried.Count == 0) { hasLastLook = false; return; }
            float dt = Time.deltaTime;
            Transform h = Hands;
            UpdateSwayAndBob(dt);

            float tanV = Mathf.Tan(viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float aspect = viewCamera.aspect;
            float posRate = 1f - Mathf.Exp(-16f * dt), rotRate = 1f - Mathf.Exp(-13f * dt);

            if (active != null && active.Item)
            {
                float frac = Mathf.Lerp(0.2f, 0.4f, Mathf.InverseLerp(0.04f, 0.5f, active.Radius)) * holdZoom;
                Step(active, ActivePoint, HandDistance, frac, Quaternion.identity, tanV, aspect, posRate, rotRate, dt);

                // Where the full-size item "is" (for throwing it with a flick).
                Vector3 eq = h.TransformPoint(active.Pos / Mathf.Max(0.01f, active.K));
                Vector3 eye = viewCamera.transform.position;
                Vector3 toEq = eq - eye;
                eq = eye + toEq.normalized * Mathf.Max(0.8f, toEq.magnitude);
                if (hasLastEquivalent && dt > 1e-5f)
                    throwVelocity = Vector3.Lerp(throwVelocity, (eq - lastEquivalent) / dt, 1f - Mathf.Exp(-25f * dt));
                lastEquivalent = eq;
                hasLastEquivalent = true;
            }
            for (int i = 0; i < carried.Count; i++)
            {
                HandItem e = carried[i];
                if (!e.Item) continue;
                // Every carried item shows (up to max Super Strength); anything past the points waits unseen at the last one.
                SetPileHidden(e, i >= PilePoints.Length);
                int slot = Mathf.Min(i, PilePoints.Length - 1);
                float frac = Mathf.Clamp(Mathf.Lerp(0.2f, 0.4f, Mathf.InverseLerp(0.04f, 0.5f, e.Radius)) * 0.58f, 0.13f, 0.22f);
                if (slot >= 3) frac *= 0.82f; // the outer ring a bit smaller, so a full pile stays a calm heap
                Step(e, PilePoints[slot], PileDistance, frac, Quaternion.Euler(PileTilt[slot]), tanV, aspect, posRate * 0.8f, rotRate * 0.8f, dt);
            }
        }

        /// <summary>Moves one hand item toward its hand point and applies the pose.</summary>
        void Step(HandItem e, Vector2 viewport, float distance, float frac, Quaternion extra, float tanV, float aspect, float posRate, float rotRate, float dt)
        {
            Vector3 dir = new Vector3((viewport.x * 2f - 1f) * tanV * aspect, (viewport.y * 2f - 1f) * tanV, 1f).normalized;
            Vector3 pos = dir * distance;
            // Physical radius for the wanted on-screen size (diameter = frac of the screen height), kept inside the capsule.
            float r = Mathf.Min(frac * pos.z * tanV, MaxReachFromEye - distance);
            float k = r / e.Radius;
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up) * e.Turn * e.Rest * extra;

            e.Pos = Vector3.Lerp(e.Pos, pos, posRate);
            e.Rot = Quaternion.Slerp(e.Rot, rot, rotRate);
            e.K = Mathf.Lerp(e.K, k, posRate);
            e.Pop = Mathf.Min(1f, e.Pop + dt / 0.3f);
            Apply(e);
        }

        static void Apply(HandItem e)
        {
            Transform t = e.Item.transform;
            float k = e.K * (1f + 0.1f * Mathf.Sin(e.Pop * Mathf.PI)); // a little punch when it lands in the hands
            t.localRotation = e.Rot;
            t.localScale = e.Scale * k;
            t.localPosition = e.Pos - e.Rot * (e.Center * k);
        }

        /// <summary>Gentle lag when turning, a small bob while walking and a slow breath when standing.</summary>
        void UpdateSwayAndBob(float dt)
        {
            Transform h = Hands;
            float yaw = controller.Yaw, pitch = controller.Pitch;
            if (!hasLastLook) { lastYaw = yaw; lastPitch = pitch; hasLastLook = true; }
            Vector2 look = dt > 1e-5f ? new Vector2(Mathf.DeltaAngle(lastYaw, yaw), pitch - lastPitch) / dt : Vector2.zero;
            lastYaw = yaw;
            lastPitch = pitch;
            Vector2 want = new(Mathf.Clamp(-look.x * 0.012f, -3.5f, 3.5f), Mathf.Clamp(-look.y * 0.012f, -3f, 3f));
            sway = Vector2.Lerp(sway, want, 1f - Mathf.Exp(-9f * dt));

            Vector3 v = controller.Character ? controller.Character.velocity : Vector3.zero;
            float speed = new Vector2(v.x, v.z).magnitude;
            bobAmount = Mathf.Lerp(bobAmount, Mathf.Clamp01(speed / 4f), 1f - Mathf.Exp(-6f * dt));
            bobPhase += dt * Mathf.Lerp(4f, 9f, Mathf.Clamp01(speed / 6f));
            float breath = Mathf.Sin(Time.time * 1.7f) * 0.0012f;

            float k = Comfort.SwayScale; // VIEW BOB & HAND SWAY setting: 1 / 0.4 / 0
            Vector3 pos = new Vector3(Mathf.Sin(bobPhase) * 0.0035f * bobAmount + sway.x * 0.0015f,
                                      Mathf.Sin(bobPhase * 2f) * 0.0045f * bobAmount + breath - sway.y * 0.001f, 0f) * k;
            h.localPosition = pos;
            h.localRotation = Quaternion.Euler(-sway.y * k, sway.x * k, sway.x * 0.8f * k);
            float m = pos.magnitude, deg = sway.magnitude * 1.6f * k;
            if (m > SwayPeakOffset) SwayPeakOffset = m;
            if (deg > SwayPeakDegrees) SwayPeakDegrees = deg;
        }

        /// <summary>Test hooks: largest hand sway/bob offset (m) and rough tilt (deg) since the test last reset them to 0.</summary>
        public float SwayPeakOffset { get; set; }
        public float SwayPeakDegrees { get; set; }
    }
}
