using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;
using UnityEngine.AI;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // Companion moments (all cheap: a few checks a frame, queries only when a moment starts):
    // - Cheer: a finished rack = a double hop-and-spin with a bark; a finished room = a victory lap around the player first.
    // - Zoomies: now and then on a break in the hall he races a few laps for no reason at all.
    // - Head tilt: stand still and look at him and he tilts his head, one side then the other.
    // Naps (Nap.cs) and the lost-and-found gift (Gift.cs) are their own files. He never starts one while carrying,
    // flying, beaming or fetching, so tidying is never interrupted halfway.
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        const float CheerSeconds = 1.5f, ZoomSpeed = 5.2f, ZoomRadius = 1.8f, ZoomCooldown = 100f, ZoomBreakChance = 0.14f;
        const int ZoomPoints = 10;

        // Counters for tests and the report.
        public int Cheers { get; private set; }
        public int ZoomiesRuns { get; private set; }
        public int HeadTilts { get; private set; }

        float cheerQueuedUntil, nextSmallCheerAt, nextZoomAt = 40f;
        bool cheerBig, cheerAfterZoom;
        State funReturn;
        readonly Vector3[] zoomRing = new Vector3[ZoomPoints];
        int zoomCount, zoomIndex, zoomPointsLeft;

        // Head tilt
        Vector3 lastPlayerPos;
        float playerStillFor, tiltWatch, tiltPhaseT, nextTiltCheck;
        int tiltSide = 1;
        bool tiltSeen, tiltOn;

        void InitFun()
        {
            if (tracker)
            {
                tracker.FixtureCompleted += OnFixtureDone;
                tracker.RoomCompleted += OnRoomDone;
            }
            BuildZs();
        }

        void DestroyFun()
        {
            if (tracker)
            {
                tracker.FixtureCompleted -= OnFixtureDone;
                tracker.RoomCompleted -= OnRoomDone;
            }
            DestroyZs();
        }

        /// <summary>Hero Combo TEAM-UP!: the same small cheer as a finished rack (same 4 s guard against F10 floods).</summary>
        public void QueueCheer() => OnFixtureDone(null, null);

        void OnFixtureDone(RoomZone room, DisplayFixture fixture)
        {
            if (Time.time < nextSmallCheerAt && !cheerBig) return; // F10 fills 100 racks in one frame: one cheer
            nextSmallCheerAt = Time.time + 4f;
            cheerQueuedUntil = Time.time + 10f;
        }

        void OnRoomDone(RoomZone room)
        {
            cheerBig = true;
            cheerQueuedUntil = Time.time + 12f;
        }

        /// <summary>Free for a fun moment: not carrying, flying, beaming, fetching or already busy with one.</summary>
        bool CanStartFun =>
            spawned && carried.Count == 0 && flights.Count == 0 && !IsFlying && !beamOn && !ballActive && !ballInMouth
            && (state == State.Waiting || state == State.Resting || state == State.Sitting || state == State.Break
                || state == State.ToPlayer || state == State.ToItem)
            && !RunSession.FinishScreenOpen;

        bool IsFunBusy => state == State.Cheer || state == State.Zoomies || state == State.Nap
                          || state == State.GiftFetch || state == State.GiftBring || state == State.GiftWait;

        State ReturnState(State from) =>
            from == State.Break && mode == Mode.Work ? State.Break : from == State.Sitting ? State.Sitting : State.Waiting;

        void BackFromFun()
        {
            rig.Hop = 0f;
            rig.SpinDegrees = 0f;
            EndBedRest();
            State back = funReturn;
            if (back == State.Break && (mode != Mode.Work || FloorDone || breakLeft <= 0f)) back = State.Waiting;
            if (back == State.Break) breakAct = BreakAct.Pick;
            Enter(back);
        }

        void UpdateFun(float dt)
        {
            UpdateHeadTilt(dt);
            if (cheerQueuedUntil <= 0f) return;
            if (Time.time > cheerQueuedUntil) { cheerQueuedUntil = 0f; cheerBig = false; return; }
            if (!CanStartFun) return;
            bool big = cheerBig;
            cheerQueuedUntil = 0f;
            cheerBig = false;
            StartCheer(big);
        }

        // ---------------- Cheer ----------------

        /// <summary>Tests: a cheer right now (big = the room version with a victory lap around the player).</summary>
        public bool ForceCheer(bool big)
        {
            if (!CanStartFun) return false;
            StartCheer(big);
            return true;
        }

        void StartCheer(bool big)
        {
            funReturn = ReturnState(state);
            ClearPath();
            Land();
            // The victory lap circles a spot just in front of the player, where they can watch all of it.
            Vector3 ahead = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            ahead = ahead.sqrMagnitude > 0.01f ? ahead.normalized : player.transform.forward;
            if (big && BuildZoomRing(PlayerFloor + ahead * (ZoomRadius + 1.4f), ZoomRadius))
            {
                cheerAfterZoom = true;
                StartZoomLaps(1);
                Word("HOORAY!");
                Bark(1f, true);
                return;
            }
            EnterCheer();
        }

        void EnterCheer()
        {
            Cheers++;
            Enter(State.Cheer);
            Word(Random.value < 0.5f ? "YIP-YIP!" : "WOO-WOOF!");
            Bark(0.9f, true);
            Hearts(5);
            Debug.Log($"[TidyHero] Freckles: cheer #{Cheers}");
        }

        void UpdateCheer(float dt)
        {
            float t = stateTime;
            rig.SitTarget = 0f;
            rig.WagTarget = 1f;
            rig.HappyTarget = 1f;
            rig.PantTarget = 0.5f;
            lookOn = true;
            lookPoint = cam.transform.position;
            if (t < 0.15f) FacePlayer(dt);
            // Two hops, a full spin on each (the second one the other way).
            float hopT = t - 0.15f;
            if (hopT > 0f && hopT < 1.1f)
            {
                int hop = hopT < 0.55f ? 0 : 1;
                float k = (hopT - hop * 0.55f) / 0.55f;
                rig.Hop = Mathf.Sin(k * Mathf.PI) * 0.3f;
                rig.SpinDegrees = (hop == 0 ? 1f : -1f) * k * 360f;
                if (hop == 1 && k < 0.08f && !cheerSecondBark) { cheerSecondBark = true; Bark(0.7f, true); }
            }
            else { rig.Hop = 0f; rig.SpinDegrees = 0f; }
            if (t < CheerSeconds) return;
            cheerSecondBark = false;
            rig.PantTarget = 0f;
            BackFromFun();
        }

        bool cheerSecondBark;

        // ---------------- Zoomies ----------------

        /// <summary>Tests: zoomies right here (false if there's no room for a lap).</summary>
        public bool ForceZoomies()
        {
            if (!CanStartFun) return false;
            funReturn = ReturnState(state);
            return StartRandomZoomies();
        }

        bool StartRandomZoomies()
        {
            if (!BuildZoomRing(floorPos, ZoomRadius)) return false;
            ClearPath();
            Land();
            cheerAfterZoom = false;
            StartZoomLaps(2);
            Word("ZOOMIES!");
            Bark(0.8f, true);
            nextZoomAt = Time.time + ZoomCooldown;
            return true;
        }

        void StartZoomLaps(int laps)
        {
            ZoomiesRuns++;
            zoomPointsLeft = laps * zoomCount + 1; // whole laps from wherever he joins the ring
            // Start at the ring point nearest to him.
            float best = float.MaxValue;
            for (int i = 0; i < zoomCount; i++)
            {
                float d = FlatDist(zoomRing[i], floorPos);
                if (d < best) { best = d; zoomIndex = i; }
            }
            Puff(floorPos + Vector3.up * 0.1f, 10);
            Enter(State.Zoomies);
            Debug.Log($"[TidyHero] Freckles: zoomies #{ZoomiesRuns} ({laps} laps, {zoomCount} points)");
        }

        /// <summary>
        /// A ring of floor points around <paramref name="center"/>, each one straight-line reachable from the previous one on
        /// his own floor level (navmesh raycasts: walls, racks and furniture are holes in it). One query burst per lap.
        /// </summary>
        bool BuildZoomRing(Vector3 center, float radius)
        {
            // Too close to a wall, a rack or the dais: try the spot itself, then rings of nearby spots (1 m, 2 m out),
            // first at full size, then smaller. A one-off burst of navmesh queries when the moment starts.
            for (int size = 0; size < 2; size++)
            {
                float r = size == 0 ? radius : radius * 0.72f;
                if (TryZoomRing(center, r)) return true;
                for (int ring = 1; ring <= 2; ring++)
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI * 0.25f;
                        if (TryZoomRing(center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * ring, r)) return true;
                    }
            }
            return false;
        }

        bool TryZoomRing(Vector3 center, float radius)
        {
            zoomCount = 0;
            float start = Random.value * Mathf.PI * 2f, dir = Random.value < 0.5f ? 1f : -1f;
            for (int i = 0; i < ZoomPoints; i++)
            {
                float a = start + dir * i * Mathf.PI * 2f / ZoomPoints;
                Vector3 p = new(center.x + Mathf.Sin(a) * radius, floorPos.y, center.z + Mathf.Cos(a) * radius);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 0.3f, NavMesh.AllAreas)) return false;
                if (Mathf.Abs(hit.position.y - floorPos.y) > 0.15f) return false;
                if (i > 0 && NavMesh.Raycast(zoomRing[i - 1], hit.position, out NavMeshHit _, NavMesh.AllAreas)) return false;
                zoomRing[i] = hit.position;
            }
            if (NavMesh.Raycast(zoomRing[ZoomPoints - 1], zoomRing[0], out NavMeshHit _, NavMesh.AllAreas)) return false;
            // He must be able to run onto the ring from where he stands.
            Vector3 nearest = zoomRing[0];
            for (int i = 1; i < ZoomPoints; i++) if (FlatDist(zoomRing[i], floorPos) < FlatDist(nearest, floorPos)) nearest = zoomRing[i];
            if (NavMesh.Raycast(floorPos, nearest, out NavMeshHit _, NavMesh.AllAreas)) return false;
            zoomCount = ZoomPoints;
            return true;
        }

        void UpdateZoomies(float dt)
        {
            rig.SitTarget = 0f;
            rig.WagTarget = 1f;
            rig.PantTarget = 0.8f;
            rig.HappyTarget = 0.6f;
            lookOn = false;
            Vector3 target = zoomRing[zoomIndex];
            Vector3 to = target - floorPos;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.25f)
            {
                zoomIndex = (zoomIndex + 1) % zoomCount;
                if (--zoomPointsLeft <= 0) EndZoomies();
                return;
            }
            Vector3 dir = to / dist;
            float wanted = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            heading = Mathf.MoveTowardsAngle(heading, wanted, 720f * dt);
            float ramp = Mathf.Clamp01(stateTime / 0.35f);
            float v = ZoomSpeed * ramp;
            Vector3 next = floorPos + dir * Mathf.Min(v * dt, dist);
            next.y = Mathf.MoveTowards(floorPos.y, target.y, 0.5f * dt);
            floorPos = next;
            rig.Speed = v;
            moving = true;
            StepSound(v, dt);
            if (stateTime > 12f) EndZoomies(); // safety: never runs forever
        }

        void EndZoomies()
        {
            Puff(floorPos + Vector3.up * 0.1f, 8);
            if (cheerAfterZoom) { cheerAfterZoom = false; EnterCheer(); return; }
            PlayVoice(pantClip, 0.3f, 1.05f);
            BackFromFun();
        }

        /// <summary>Break act: zoomies in the hall now and then (only where the player can see).</summary>
        bool TryBreakZoomies()
        {
            if (Time.time < nextZoomAt || Random.value > ZoomBreakChance) return false;
            if (!hallZone || !hallZone.Bounds.Contains(floorPos + Vector3.up * 0.5f) || !NearPlayer(18f)) return false;
            funReturn = State.Break;
            return StartRandomZoomies();
        }

        // ---------------- Head tilt ----------------

        void UpdateHeadTilt(float dt)
        {
            Vector3 p = player.transform.position;
            float moved = FlatDist(p, lastPlayerPos);
            lastPlayerPos = p;
            playerStillFor = moved < 0.25f * dt + 0.0005f ? playerStillFor + dt : 0f;

            bool calm = state == State.Sitting || state == State.Waiting || state == State.Resting || state == State.GiftWait
                        || (state == State.Break && (breakAct == BreakAct.SitLook || breakAct == BreakAct.BesidePlayer || breakAct == BreakAct.Sniff));
            bool looked = LookedAt();
            bool eligible = calm && !IsFlying && !beamOn && playerStillFor > 0.6f && NearPlayer(7f) && InGameplay && looked;
#if UNITY_EDITOR
            dbgCalm = calm; dbgLooked = looked; dbgMoved = moved;
#endif
            if (eligible && Time.time >= nextTiltCheck && !tiltSeen)
            {
                // A wall between us? (Only when it starts, not every frame.)
                nextTiltCheck = Time.time + 0.3f;
                Vector3 eye = cam.transform.position, head = rig.HeadCenter;
                tiltSeen = !Physics.Linecast(eye, head, SolidMask, QueryTriggerInteraction.Ignore);
            }
            if (!eligible) tiltSeen = false;
            tiltWatch = eligible && tiltSeen ? tiltWatch + dt : 0f;

            if (tiltWatch > 0.45f)
            {
                lookOn = true;
                lookPoint = cam.transform.position;
                tiltPhaseT += dt;
                if (!tiltOn)
                {
                    tiltOn = true;
                    tiltPhaseT = 0f;
                    HeadTilts++;
                    if (HeadTilts <= 3) Debug.Log($"[TidyHero] Freckles: head tilt #{HeadTilts}");
                }
                // One side for a moment, a short straighten, then the other side.
                if (tiltPhaseT > 2.1f) { tiltPhaseT = 0f; tiltSide = -tiltSide; HeadTilts++; }
                rig.TiltTarget = tiltPhaseT < 1.75f ? tiltSide : 0f;
                rig.WagTarget = Mathf.Max(rig.WagTarget, 0.45f);
            }
            else
            {
                if (tiltOn) { tiltOn = false; tiltSide = -tiltSide; }
                rig.TiltTarget = 0f;
            }
        }

        /// <summary>The view points at his head (about 9 degrees, wider up close).</summary>
        bool LookedAt()
        {
            Transform t = cam.transform;
            Vector3 to = rig.HeadCenter - t.position;
            float d = to.magnitude;
            if (d < 0.2f) return false;
            float cos = Vector3.Dot(t.forward, to / d);
            float need = Mathf.Cos(Mathf.Clamp(0.45f / d, 0.12f, 0.35f) + 0.04f);
            return cos > need;
        }

        public string FunStateName => state.ToString();
#if UNITY_EDITOR
        bool dbgCalm, dbgLooked;
        float dbgMoved;
        public string DebugTiltInfo => $"calm {dbgCalm} still {playerStillFor:0.00} moved {dbgMoved:0.0000} looked {dbgLooked} seen {tiltSeen} watch {tiltWatch:0.00} on {tiltOn} tilts {HeadTilts}";
#endif
        public float DebugTilt => rig != null ? rig.TiltTarget : 0f;
    }
}
