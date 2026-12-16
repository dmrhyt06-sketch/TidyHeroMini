using System.Collections.Generic;
using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;
using UnityEngine.AI;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // The job: pick a rack with room, fetch up to DogCarry look-alikes of it from the heap (one in the mouth, the rest
    // riding on his back), walk to the rack, hop and put them in. Items count as held while he has them (nobody else
    // can take them); a slot is only picked at the last moment, so one the player just filled is never doubled.
    // Anything unfinished goes back on the heap: on a stop, a fetch, F10 or a load it was never "placed".
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        // Largest size in the mouth per shape (m). Anything smaller is carried at its true size.
        const float LongMax = 0.85f, PlateMax = 0.42f, RoundMax = 0.21f, BackFit = 0.30f, SettleTime = 0.16f;
        /// <summary>He fetches another look-alike for the same trip only within this distance (round 34: 5 -> 8 m, fuller trips).</summary>
        const float MoreRadius = 8f;

        sealed class Carried
        {
            public TidyItem Item;
            public Vector3 Scale;
            public Quaternion Hold;
            public float Fit;
            public float Pop;
            public Vector3 Grip;   // relative to the mouth point, in head space
            public float JawOpen;  // how wide he opens for this shape
        }

        sealed class Flight
        {
            public TidyItem Item;
            public Vector3 Scale, From, To;
            public Quaternion FromRot, ToRot;
            public TidySpot Spot;
            public float T, Duration, FromScale;
        }

        readonly List<Carried> carried = new();
        readonly List<Flight> flights = new();
        readonly Stack<Carried> carriedPool = new();
        readonly Stack<Flight> flightPool = new();

        TidyItem targetItem;
        string jobFamily;
        HeroId jobOwner;
        TidyItemDefinition jobExact;
        TidySpot jobSpot;
        int jobWanted, nextFixture;
        Vector3 rackStand;
        float nextJobSearch;
        Vector3 itemGoal;
        TidyItem itemGoalFor;
        readonly HashSet<TidyItem> unreachable = new(); // on a sofa, behind a rack: left for the player

        float TrotSpeed => UpgradeCatalog.DogSpeed;
        float RestSeconds => UpgradeCatalog.DogRest;

        void UpdateWaiting()
        {
            rig.SitTarget = 0f;
            rig.WagTarget = 0.2f;
            lookOn = NearPlayer(4.5f);
            if (lookOn) lookPoint = cam.transform.position;
            if (mode == Mode.Stay) { Enter(State.Sitting); return; }
            if (mode == Mode.Follow) { Enter(State.ToPlayer); return; }
            if (FloorDone) { Enter(NearPlayer(3.2f) ? State.Sitting : State.ToPlayer); return; } // nothing left: he relaxes with you
            if (TakeBreakIfDue()) return;
            if (Time.time < nextJobSearch) return;
            nextJobSearch = Time.time + 0.75f;
            if (FindJob()) { ClearPath(); MaybeFly(targetItem.transform.position, false); Enter(State.ToItem); }
            else if (!NearPlayer(3.2f)) { idleFollow = true; Enter(State.ToPlayer); } // nothing to do: keep the player company
        }

        bool idleFollow;

        bool NearPlayer(float meters) => FlatDist(floorPos, PlayerFloor) < meters;

        // ---------------- Choosing a job (once per trip: cached lists, no per-frame scans) ----------------

        bool FindJob()
        {
            IReadOnlyList<DisplayFixture> fixtures = DisplayFixture.All;
            MessGenerator mess = MessGenerator.Instance;
            if (!mess) return false;
            int n = fixtures.Count;
            for (int k = 0; k < n; k++)
            {
                DisplayFixture f = fixtures[(nextFixture + k) % n];
                if (!f || !f.HasFreeSlot) continue;
                int free = f.SlotCount - f.ReservedCount - HeldByPlayer(f.Family, f.Owner, null);
                if (free <= 0) continue;
                TidyItem best = NearestLoose(mess.ItemsOf(f.Family, f.Owner), null);
                if (!best) continue;
                if (!TidySpot.TargetFor(best, floorPos)) continue;
                nextFixture = (nextFixture + k + 1) % Mathf.Max(n, 1);
                targetItem = best;
                jobFamily = f.Family;
                jobOwner = f.Owner;
                jobExact = null;
                jobWanted = Mathf.Min(Random.Range(1, UpgradeCatalog.DogCarry + 1), free); // 1-4 per trip, equal odds (owner)
                return true;
            }
            // The rest of the floor: suit pieces into their capsules.
            IReadOnlyList<PlacementSlot> slots = PlacementSlot.All;
            for (int i = 0; i < slots.Count; i++)
            {
                PlacementSlot s = slots[i];
                if (!s || s.IsFilled || !s.AcceptedItem) continue;
                if (HeldByPlayer(s.AcceptedItem.family, s.AcceptedItem.owner, s.AcceptedItem) > 0) continue;
                TidyItem best = NearestLoose(mess.ItemsOf(s.AcceptedItem.family, s.AcceptedItem.owner), s.AcceptedItem);
                if (!best) continue;
                targetItem = best;
                jobFamily = s.AcceptedItem.family;
                jobOwner = s.AcceptedItem.owner;
                jobExact = s.AcceptedItem;
                jobWanted = 1;
                return true;
            }
            return false;
        }

        /// <summary>What the player is carrying of this kind: those need their slots too.</summary>
        int HeldByPlayer(string family, HeroId owner, TidyItemDefinition exact)
        {
            int count = 0;
            if (Matches(interactor.Held, family, owner, exact)) count++;
            IReadOnlyList<TidyItem> pile = interactor.Carried;
            for (int i = 0; i < pile.Count; i++) if (Matches(pile[i], family, owner, exact)) count++;
            return count;
        }

        static bool Matches(TidyItem item, string family, HeroId owner, TidyItemDefinition exact)
        {
            if (!item || !item.Definition) return false;
            if (exact) return item.Definition == exact;
            return item.Definition.owner == owner && item.Definition.family == family;
        }

        TidyItem NearestLoose(IReadOnlyList<TidyItem> list, TidyItemDefinition exact)
        {
            TidyItem best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < list.Count; i++)
            {
                TidyItem it = list[i];
                if (!it || it.IsPlaced || it.IsHeld || it == interactor.Hovered || unreachable.Contains(it)) continue;
                if (exact && it.Definition != exact) continue;
                Vector3 p = it.transform.position;
                if (p.y < -1f) continue;
                float d = (p - floorPos).sqrMagnitude;
                if (d < bestD) { bestD = d; best = it; }
            }
            return best;
        }

        // ---------------- Fetching from the heap ----------------

        void UpdateToItem(float dt)
        {
            if (!StillWorking()) return;
            if (!targetItem || targetItem.IsPlaced || targetItem.IsHeld)
            {
                // Someone took it: another of the same kind, or on with what he has.
                targetItem = MessGenerator.Instance ? NearestLoose(MessGenerator.Instance.ItemsOf(jobFamily, jobOwner), jobExact) : null;
                if (!targetItem) { GoToRackOrWait(); return; }
            }
            Vector3 at = targetItem.VisualBounds().center;
            lookOn = true;
            lookPoint = at;
            rig.SitTarget = 0f;
            rig.WagTarget = 0.35f;
            if (itemGoalFor != targetItem)
            {
                if (!FloorNear(at, 1.35f, out itemGoal))
                {
                    unreachable.Add(targetItem);
                    targetItem = null;
                    return; // next frame: another of the same kind
                }
                itemGoalFor = targetItem;
                ClearPath();
            }
            if (MoveTo(itemGoal, TrotSpeed, 0.3f, dt)) Enter(State.Grabbing);
        }

        void UpdateGrabbing()
        {
            if (!StillWorking()) return;
            if (!targetItem || targetItem.IsPlaced || targetItem.IsHeld) { Enter(State.ToItem); return; }
            lookOn = true;
            lookPoint = targetItem.VisualBounds().center;
            Face(lookPoint, Time.deltaTime);
            Land();
            if (flyPhase != FlyPhase.None) return; // comes down to pick it up
            rig.BowTarget = 1f;
            rig.JawTarget = 0.85f;
            if (stateTime < 0.34f) return;

            TakeItem(targetItem);
            targetItem = null;
            rig.BowTarget = 0f;
            rig.MouthFull = true;
            rig.JawTarget = carried[carried.Count > 0 ? 0 : 0].JawOpen;
            if (carried.Count < jobWanted)
            {
                // More look-alikes close by? Otherwise off to the rack with what he has.
                TidyItem more = MessGenerator.Instance ? NearestLoose(MessGenerator.Instance.ItemsOf(jobFamily, jobOwner), jobExact) : null;
                if (more && (more.transform.position - floorPos).sqrMagnitude < MoreRadius * MoreRadius)
                {
                    targetItem = more;
                    ClearPath();
                    Enter(State.ToItem);
                    return;
                }
            }
            GoToRackOrWait();
        }

        void TakeItem(TidyItem item)
        {
            ItemPhysics.WakeAround(item.VisualBounds(), item.Body);
            if (!item.Body.isKinematic)
            {
                item.Body.linearVelocity = Vector3.zero;
                item.Body.angularVelocity = Vector3.zero;
            }
            item.NotifyCarried();
            item.Body.isKinematic = true;
            foreach (Collider c in item.Colliders) c.enabled = false;

            Carried e = carriedPool.Count > 0 ? carriedPool.Pop() : new Carried();
            e.Item = item;
            e.Scale = item.transform.localScale;
            PlanGrip(e, item);
            e.Pop = 0f;
            carried.Insert(0, e);
            PlayVoice(pickClip, 0.3f, Random.Range(1.05f, 1.2f));
        }

        /// <summary>
        /// How he holds this shape, as near its true size as reads well. Long things crosswise, bitten at the middle of the shaft,
        /// about the same length out on each side of the muzzle. Flat things by the rear edge like a
        /// flying disc. Compact things between the jaws, sticking out in front. The jaw opens for the thickness.
        /// </summary>
        static void PlanGrip(Carried e, TidyItem item)
        {
            Bounds b = item.LocalBounds;
            Vector3 s = b.size;
            int l = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
            int a = (l + 1) % 3, c = (l + 2) % 3;
            int shortest = s[a] <= s[c] ? a : c, middle = shortest == a ? c : a;
            float L = Mathf.Max(s[l], 0.01f), M = Mathf.Max(s[middle], 0.005f), S = Mathf.Max(s[shortest], 0.005f);
            Vector3 axisLong = Vector3.zero, axisMid = Vector3.zero, axisShort = Vector3.zero;
            axisLong[l] = 1f;
            axisMid[middle] = 1f;
            axisShort[shortest] = 1f;
            float thickness;
            if (L > 2.1f * M)
            {
                // Crosswise, bitten at the middle of the shaft: about the same length out on each side of the muzzle.
                // A bow's middle is its grip, not the empty bounds center, and its curve bulges forward, away from his face.
                Vector3 shaft = ShaftOffset(item, l, b);
                float bulge = Vector3.Dot(shaft, axisMid);
                Vector3 outward = bulge > 0.005f ? -axisMid : axisMid;
                Quaternion tilt = Quaternion.Euler(0f, 0f, -4f);
                e.Hold = tilt * Quaternion.Inverse(Quaternion.LookRotation(outward, axisShort));
                e.Fit = Mathf.Min(1f, LongMax / L);
                thickness = Mathf.Min(S * e.Fit, 0.05f);
                e.Grip = new Vector3(0f, -(thickness * 0.5f - 0.006f), -0.035f) - e.Hold * (shaft * e.Fit);
            }
            else if (S < 0.5f * M)
            {
                e.Hold = Quaternion.Euler(10f, 0f, 0f) * Quaternion.Inverse(Quaternion.LookRotation(axisMid, axisShort));
                e.Fit = Mathf.Min(1f, PlateMax / L, 0.075f / S);
                thickness = S * e.Fit;
                e.Grip = new Vector3(0f, -(thickness * 0.5f - 0.006f) - 0.004f, M * e.Fit * 0.5f - 0.030f);
            }
            else
            {
                e.Hold = Quaternion.Inverse(Quaternion.LookRotation(axisShort, Vector3.Cross(axisShort, axisLong)));
                e.Fit = Mathf.Min(1f, RoundMax / L);
                float size = L * e.Fit;
                thickness = Mathf.Min(size, 0.085f);
                e.Grip = new Vector3(0f, -Mathf.Min(0.036f, thickness * 0.5f - 0.006f), Mathf.Max(0.02f, size * 0.5f - 0.030f));
            }
            e.JawOpen = Mathf.Clamp((0.014f + thickness) / 0.103f, 0.32f, 1f); // the gap between the lip and the jaw's rim
        }

        /// <summary>
        /// Where the shaft really runs at the middle of the length, relative to the bounds center (across the long axis only).
        /// Straight items give about zero; a bow gives the offset to its grip.
        /// </summary>
        static Vector3 ShaftOffset(TidyItem item, int axis, Bounds whole)
        {
            Transform root = item.transform;
            Vector3 k = root.localScale, sum = Vector3.zero;
            Matrix4x4 toItem = root.worldToLocalMatrix;
            float length = Mathf.Max(whole.size[axis], 0.01f);
            int count = 0;
            foreach (MeshFilter mf in item.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = mf.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                Matrix4x4 m = toItem * mf.transform.localToWorldMatrix;
                foreach (Vector3 vertex in mesh.vertices)
                {
                    Vector3 p = Vector3.Scale(m.MultiplyPoint3x4(vertex), k) - whole.center;
                    if (Mathf.Abs(p[axis]) > 0.08f * length) continue;
                    sum += p;
                    count++;
                }
            }
            if (count == 0) return Vector3.zero;
            sum /= count;
            sum[axis] = 0f;
            return sum;
        }

        // Editor-only test pose: holds one chosen item, standing still.
#if UNITY_EDITOR
        bool debugHold;
        public bool DebugHolding => debugHold;
        public void DebugCarry(TidyItem item)
        {
            ReleaseAll();
            CancelFlight();
            debugHold = true;
            state = State.Waiting;
            rig.BowTarget = 0f;
            rig.SitTarget = 0f;
            rig.PantTarget = 0f;
            TakeItem(item);
            rig.MouthFull = true;
            rig.JawTarget = carried[0].JawOpen;
        }
        public void DebugEndCarry()
        {
            debugHold = false;
            DropCarried();
            Enter(State.Waiting);
        }
#endif

        void GoToRackOrWait()
        {
            if (carried.Count == 0) { Enter(State.Waiting); return; }
            jobSpot = TidySpot.TargetFor(carried[0].Item, floorPos);
            if (!jobSpot) { DropCarried(); Enter(State.Waiting); return; }
            rackStand = StandPointFor(jobSpot);
            ClearPath();
            rackHeight = jobSpot.Center.y - floorPos.y;
            MaybeFly(rackStand, rackHeight > 1.25f);
            Enter(State.ToRack);
        }

        /// <summary>The nearest floor in front of the spot.</summary>
        Vector3 StandPointFor(TidySpot spot)
        {
            Vector3 goal = spot.Fixture ? spot.Fixture.AreaCenter : spot.Center;
            return FloorNear(goal, 3.2f, out Vector3 floor) ? floor : new Vector3(goal.x, floorPos.y, goal.z);
        }

        void UpdateToRack(float dt)
        {
            if (!StillWorking()) return;
            rig.SitTarget = 0f;
            rig.WagTarget = 0.45f;
            if (carried.Count > 0) rig.JawTarget = carried[0].JawOpen;
            lookOn = false;
            if (MoveTo(rackStand, TrotSpeed, 0.35f, dt))
            {
                placedThisStop = 0;
                if (flyPhase == FlyPhase.Cruise)
                {
                    // Hovers at the height of the slot while he puts it in.
                    flyPhase = FlyPhase.Hover;
                    flyGoalAlt = Mathf.Clamp(rackHeight - 0.5f, 0.35f, 2.1f);
                    nextClearAt = 0f;
                }
                Enter(State.Placing);
            }
        }

        int placedThisStop;
        float rackHeight;

        void UpdatePlacing()
        {
            if (!StillWorking()) return;
            float dt = Time.deltaTime;
            Vector3 c = jobSpot.Fixture ? jobSpot.Fixture.AreaCenter : jobSpot.Center;
            Face(c, dt);
            lookOn = true;
            lookPoint = c;
            float cycle = stateTime - placedThisStop * 0.62f;
            rig.Hop = !IsFlying && cycle > 0f && cycle < 0.42f ? Mathf.Sin(cycle / 0.42f * Mathf.PI) * 0.26f : 0f;
            if (flyPhase == FlyPhase.Hover && Mathf.Abs(flyAlt - flyClearAlt) > 0.12f && stateTime < 1.1f) { placedThisStop = 0; stateTime = Mathf.Min(stateTime, 0.05f); return; }
            if (carried.Count == 0)
            {
                if (flights.Count > 0 || stateTime - placedThisStop * 0.62f < 0.5f) return;
                rig.Hop = 0f;
                rig.JawTarget = 0f;
                rig.MouthFull = false;
                Land();
                tripsUntilBreak--;
                restFor = RestSeconds;
                Enter(State.Resting);
                return;
            }
            if (cycle < 0.18f) return;

            // Picked now, never earlier: a slot the player just filled is simply not free anymore.
            Carried e = carried[0];
            TidySpot spot = TidySpot.TargetFor(e.Item, floorPos);
            if (!spot)
            {
                carried.RemoveAt(0);
                ReleaseEntry(e);
                placedThisStop++;
                return;
            }
            carried.RemoveAt(0);
            StartFlight(e, spot);
            placedThisStop++;
            rig.JawTarget = carried.Count > 0 ? carried[0].JawOpen : 0f; // closes as the last item leaves
            rig.MouthFull = carried.Count > 0;
        }

        void StartFlight(Carried e, TidySpot spot)
        {
            TidyItem item = e.Item;
            Flight f = flightPool.Count > 0 ? flightPool.Pop() : new Flight();
            f.Item = item;
            f.Scale = e.Scale;
            f.From = item.transform.position;
            f.FromRot = item.transform.rotation;
            f.FromScale = Mathf.Abs(e.Scale.x) > 1e-5f ? item.transform.localScale.x / e.Scale.x : e.Fit; // exactly as it is now: no pop
            f.Spot = spot;
            f.T = 0f;
            if (spot.Fixture) spot.Fixture.PoseFor(spot.Index, item.LocalBounds, out f.To, out f.ToRot);
            else { f.To = spot.Slot.transform.position; f.ToRot = spot.Slot.transform.rotation; }
            f.Duration = 0.3f + Mathf.Min(Vector3.Distance(f.From, f.To), 4f) * 0.04f;
            flights.Add(f);
            carriedPool.Push(e);
            PlayVoice(pickClip, 0.24f, Random.Range(1.3f, 1.45f));
        }

        void UpdateFlights(float dt)
        {
            UpdateSettling(dt);
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                Flight f = flights[i];
                if (!f.Item) { flights.RemoveAt(i); flightPool.Push(f); continue; }
                f.T += dt;
                float k = Mathf.Clamp01(f.T / f.Duration);
                float e = k * k * (3f - 2f * k);
                Vector3 p = Vector3.Lerp(f.From, f.To, e) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.22f);
                Transform t = f.Item.transform;
                t.SetPositionAndRotation(p, Quaternion.Slerp(f.FromRot, f.ToRot, e));
                t.localScale = f.Scale * Mathf.Lerp(f.FromScale, 1f, e);
                if (k < 1f) continue;
                flights.RemoveAt(i);
                Land(f);
                flightPool.Push(f);
            }
        }

        void Land(Flight f)
        {
            TidyItem item = f.Item;
            Transform t = item.transform;
            t.localScale = f.Scale;
            t.SetPositionAndRotation(f.To, f.ToRot);
            foreach (Collider c in item.Colliders) c.enabled = true;
            item.NotifyReleased();

            halfPay.Add(item);
            dogPops.Add(item);
            bool ok = f.Spot.IsFree && f.Spot.Place(item, true);
            if (!ok)
            {
                TidySpot other = TidySpot.TargetFor(item, f.To);
                ok = other && other.Place(item, true);
            }
            if (ok)
            {
                Delivered++;
                SpendDelivery(); // what the walk there did not drain yet (Energy.cs)
                NotePaced();
                if (Delivered <= 3 || Delivered % 10 == 0)
                    Debug.Log($"[TidyHero] Freckles delivered {item.Definition.displayName} ({Delivered} so far)");
                Sparkle(f.To + f.ToRot * item.LocalBounds.center);
            }
            else
            {
                halfPay.Remove(item);
                dogPops.Remove(item);
                item.Body.isKinematic = false;
                item.Body.WakeUp();
            }
        }

        void UpdateResting()
        {
            rig.SitTarget = 0f;
            rig.JawTarget = 0f;
            rig.PantTarget = Random.value < 0f ? 0f : (restPants ? 0.5f : 0f);
            rig.WagTarget = 0.5f;
            lookOn = NearPlayer(5f);
            if (lookOn) lookPoint = cam.transform.position;
            if (stateTime < restFor) return;
            rig.PantTarget = 0f;
            Enter(State.Waiting);
        }

        float restFor;
        bool restPants => Delivered % 3 == 0; // a little pant after every few deliveries, otherwise a closed, happy mouth

        /// <summary>Called in work states: leaves the job if the mode changed. False = the state was changed.</summary>
        bool StillWorking()
        {
            if (mode == Mode.Work && !RunSession.FinishScreenOpen) return true;
            DropCarried();
            Land();
            Enter(mode == Mode.Follow ? State.ToPlayer : State.Sitting);
            return false;
        }

        // ---------------- Holding ----------------

        void PoseCarried(float dt)
        {
            if (carried.Count == 0) return;
            Quaternion mouthRot = rig.MouthRotation;
            for (int i = 0; i < carried.Count; i++)
            {
                Carried e = carried[i];
                if (!e.Item) { carried.RemoveAt(i--); continue; }
                e.Pop = Mathf.Min(1f, e.Pop + dt * 5f);
                float pop = 1f + Mathf.Sin(e.Pop * Mathf.PI) * 0.12f;
                Transform t = e.Item.transform;
                if (i == 0)
                {
                    Quaternion r = mouthRot * e.Hold;
                    t.localScale = e.Scale * (e.Fit * pop);
                    Vector3 grip = rig.LipPoint + mouthRot * e.Grip;
                    t.SetPositionAndRotation(grip - r * (e.Item.LocalBounds.center * (e.Fit * pop)), r);
                }
                else
                {
                    // Riding on his back, on top of the cape.
                    Vector3 s = e.Item.LocalBounds.size;
                    float fit = Mathf.Min(e.Fit, BackFit / Mathf.Max(s.x, Mathf.Max(s.y, s.z), 0.01f));
                    Quaternion r = rig.Body.rotation * e.Hold;
                    t.localScale = e.Scale * (fit * pop);
                    Vector3 at = rig.BackPoint + rig.Body.up * ((i - 1) * 0.075f + 0.035f);
                    t.SetPositionAndRotation(at - r * (e.Item.LocalBounds.center * fit), r);
                }
            }
        }

        /// <summary>Everything he is holding goes back on the floor (loose again).</summary>
        void DropCarried()
        {
            for (int i = carried.Count - 1; i >= 0; i--)
            {
                Carried e = carried[i];
                carried.RemoveAt(i);
                ReleaseEntry(e);
            }
            targetItem = null;
            if (rig != null) { rig.JawTarget = 0f; rig.Hop = 0f; rig.MouthFull = ballInMouth; }
        }

        // A dropped item grows back to full size for a moment before physics takes it (still "held", so nobody grabs it mid-way).
        readonly List<Carried> settling = new();

        void ReleaseEntry(Carried e)
        {
            TidyItem item = e.Item;
            if (item && !item.IsPlaced)
            {
                e.Fit = Mathf.Abs(e.Scale.x) > 1e-5f ? item.transform.localScale.x / e.Scale.x : 1f;
                e.Pop = 0f;
                settling.Add(e);
                return;
            }
            e.Item = null;
            carriedPool.Push(e);
        }

        void UpdateSettling(float dt)
        {
            for (int i = settling.Count - 1; i >= 0; i--)
            {
                Carried e = settling[i];
                e.Pop += dt / SettleTime;
                if (e.Pop >= 1f) { settling.RemoveAt(i); FinishSettle(e); continue; }
                if (e.Item) e.Item.transform.localScale = e.Scale * Mathf.Lerp(e.Fit, 1f, e.Pop * e.Pop * (3f - 2f * e.Pop));
            }
        }

        void FinishSettle(Carried e)
        {
            TidyItem item = e.Item;
            if (item && !item.IsPlaced)
            {
                item.transform.localScale = e.Scale;
                foreach (Collider c in item.Colliders) c.enabled = true;
                item.Body.isKinematic = false;
                item.NotifyReleased();
                item.Body.WakeUp();
            }
            e.Item = null;
            carriedPool.Push(e);
        }

        /// <summary>Scene changes, F10, the dog being removed: nothing stays held or scaled down.</summary>
        public void ReleaseAll()
        {
            DropCarried();
            for (int i = settling.Count - 1; i >= 0; i--)
            {
                Carried e = settling[i];
                settling.RemoveAt(i);
                FinishSettle(e);
            }
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                Flight f = flights[i];
                if (f.Item && !f.Item.IsPlaced)
                {
                    f.Item.transform.localScale = f.Scale;
                    foreach (Collider c in f.Item.Colliders) c.enabled = true;
                    f.Item.Body.isKinematic = false;
                    f.Item.NotifyReleased();
                }
                flights.RemoveAt(i);
            }
        }
    }
}
