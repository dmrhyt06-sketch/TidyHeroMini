using TidyHero.Tidy;
using UnityEngine;
using UnityEngine.AI;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // Getting around: paths on the floor navmesh (the same runtime bake as the Super Vision trail, so closed rooms
    // stay closed), followed by hand with no agent or collider. If he makes no progress for a while or no path
    // exists, he vanishes in a poof and reappears at the goal: he can never stay stuck.
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        const float StuckAfter = 2.2f;

        NavMeshPath path;
        readonly Vector3[] corners = new Vector3[48];
        int cornerCount, cornerIndex;
        Vector3 pathGoal;
        float repathAt, stuckTimer, lastProgressDist = float.MaxValue;
        int stuckStrikes;
        bool moving, hasPath;
        bool lookOn;
        Vector3 lookPoint;

        void ClearPath()
        {
            hasPath = false;
            cornerCount = 0;
            stuckTimer = 0f;
            stuckStrikes = 0;
            lastProgressDist = float.MaxValue;
        }

        bool SolvePath(Vector3 goal)
        {
            pathGoal = goal;
            repathAt = Time.time + 1.2f;
            hasPath = false;
            if (!NavMesh.SamplePosition(goal, out NavMeshHit end, 2.2f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(floorPos, out NavMeshHit start, 0.5f, NavMesh.AllAreas)) return false;
            if (!NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)) return false;
            if (path.status != NavMeshPathStatus.PathComplete) return false;
            cornerCount = path.GetCornersNonAlloc(corners);
            cornerIndex = cornerCount > 1 ? 1 : 0;
            hasPath = cornerCount > 0;
            return hasPath;
        }

        // Speed and heading are eased (no steps): ground speed accelerates at most AccelUp / brakes at AccelDown m/s²,
        // the heading is a critically damped spring. Steps in either read as glitches (legs jumped between gaits, the
        // body snapped round at path corners).
        const float AccelUp = 9f, AccelDown = 14f, HeadingSmooth = 0.09f, MaxTurn = 460f;
        float headingVel;

        /// <summary>Walks toward the goal. True on arrival. Falls back to a poof teleport when he can't get there.
        /// brake: slow down on the last 0.9 m (off while pacing beside the player).</summary>
        bool MoveTo(Vector3 goal, float speed, float arrive, float dt, bool brake = true)
        {
            if (flyPhase == FlyPhase.Liftoff || flyPhase == FlyPhase.Landing) return false; // no sliding while taking off or landing
            if (beamOn) { Face(beamSweep, dt); return false; } // plants himself (or hovers) to aim: the beams never cut through his own cape
            Vector3 flatToGoal = goal - floorPos;
            flatToGoal.y = 0f;
            float toGoal = flatToGoal.magnitude;
            // Arrived once inside the radius and slowed down (he used to stop dead from a run); a flight lands its own way.
            if (toGoal <= arrive && (!brake || rig.Speed < 1.4f || flyPhase != FlyPhase.None)) { ClearPath(); return true; }

            if (!hasPath || Time.time >= repathAt || (goal - pathGoal).sqrMagnitude > 0.36f)
            {
                if (!SolvePath(goal))
                {
                    stuckStrikes++;
                    repathAt = Time.time + 0.4f;
                    if (stuckStrikes >= 3) { PoofTo(goal, "no path"); return true; }
                    return false;
                }
            }

            // Next corner.
            while (cornerIndex < cornerCount - 1 && FlatDist(floorPos, corners[cornerIndex]) < 0.22f) cornerIndex++;
            Vector3 target = corners[Mathf.Clamp(cornerIndex, 0, cornerCount - 1)];
            Vector3 dir = target - floorPos;
            float y = dir.y;
            dir.y = 0f;
            float dist = dir.magnitude;
            if (dist < 0.001f) { if (cornerIndex >= cornerCount - 1) { ClearPath(); return true; } cornerIndex++; return false; }
            dir /= dist;

            // Turn first when the corner is well off to the side; ease in on arrival.
            float wanted = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float diff = Mathf.DeltaAngle(heading, wanted);
            heading = Mathf.SmoothDampAngle(heading, wanted, ref headingVel, HeadingSmooth, MaxTurn, dt);
            float turnScale = Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(35f, 120f, Mathf.Abs(diff)));
            float slow = brake ? Mathf.Lerp(0.25f, 1f, Mathf.Clamp01((toGoal - arrive * 0.5f) / 1.1f)) : 1f;
            float v = speed * turnScale * slow * BoostScale * (flyPhase == FlyPhase.Cruise ? FlySpeedScale : 1f);
            if (flyPhase == FlyPhase.None) // on foot: ease toward the wanted speed (flights keep their own profile)
                v = Mathf.MoveTowards(rig.Speed, v, (v > rig.Speed ? AccelUp : AccelDown) * dt);
            float gate = DoorGate(speed, dt); // the blast door ahead: opened in time, else he brakes in front of it
            if (gate < 1f) v = Mathf.Min(v, speed * gate);
            float step = Mathf.Min(v * dt, dist);
            Vector3 next = floorPos + dir * step;
            next.y = Mathf.MoveTowards(floorPos.y, floorPos.y + y, Mathf.Abs(y) * Mathf.Clamp01(step / dist));
            // Never leaves the walkable floor: a straight step that would cross an edge stops at it and re-plans.
            // (Path corners lie on the mesh boundary: a hit right at the start or right at the target is just that.)
            if (NavMesh.Raycast(floorPos, next, out NavMeshHit edge, NavMesh.AllAreas) &&
                (edge.position - next).sqrMagnitude > 0.03f * 0.03f && (edge.position - floorPos).sqrMagnitude > 0.02f * 0.02f)
            {
                next = edge.position;
                hasPath = false;
            }

            // Keep a polite distance from the player: slide around them instead of walking through.
            Vector3 away = next - PlayerFloor;
            away.y = 0f;
            float awayDist = away.magnitude;
            const float personal = 0.62f;
            if (awayDist < personal && awayDist > 0.01f && toGoal > personal + 0.3f)
            {
                // Walks round them at his speed: the part of the step heading into them turns into a step along the
                // circle (toward the goal's side), and he eases out if already inside (≤ 3 m/s). The old radial shove
                // cancelled his step (speed 2.4 -> 0.4 m/s in a frame) or threw him 0.25 m in one frame.
                Vector3 n = away / awayDist;
                Vector3 stepV = next - floorPos;
                stepV.y = 0f;
                float len = stepV.magnitude, inward = Vector3.Dot(stepV, n);
                if (inward < 0f && len > 1e-5f)
                {
                    Vector3 tangent = Vector3.Cross(Vector3.up, n);
                    if (Vector3.Dot(goal - PlayerFloor, tangent) < 0f) tangent = -tangent;
                    Vector3 slide = stepV - n * inward;
                    slide = slide.sqrMagnitude > 1e-8f && Vector3.Dot(slide, tangent) > 0f ? slide.normalized : tangent;
                    stepV = slide * len;
                }
                Vector3 now = floorPos - PlayerFloor;
                now.y = 0f;
                float out0 = Mathf.Max(0f, personal - now.magnitude);
                Vector3 pushed = floorPos + stepV + n * Mathf.Min(out0, 3f * dt);
                pushed.y = next.y;
                if (!NavMesh.Raycast(floorPos, pushed, out NavMeshHit around, NavMesh.AllAreas)) next = around.position;
            }

            floorPos = next;
            rig.Speed = v;
            moving = true;
            StepSound(v, dt);

            // Stuck: the distance to the goal stopped shrinking.
            stuckTimer += dt;
            if (stuckTimer >= StuckAfter)
            {
                stuckTimer = 0f;
                if (toGoal > lastProgressDist - 0.25f)
                {
                    stuckStrikes++;
                    hasPath = false;
                    if (stuckStrikes >= 2) { PoofTo(goal, "no progress"); return true; }
                }
                else stuckStrikes = 0;
                lastProgressDist = toGoal;
            }
            return false;
        }

        /// <summary>
        /// A reachable point on his own floor level near <paramref name="around"/>. The navmesh also covers the tops of
        /// racks and sofas: a plain nearest-point query can land up there, so height and a complete path are checked.
        /// </summary>
        bool FloorNear(Vector3 around, float maxRadius, out Vector3 result)
        {
            Vector3 c = new(around.x, floorPos.y, around.z);
            int tries = 0;
            Vector3 toDog = floorPos - c;
            toDog.y = 0f;
            float baseAngle = toDog.sqrMagnitude > 0.01f ? Mathf.Atan2(toDog.x, toDog.z) : 0f;
            for (float r = 0f; r <= maxRadius + 0.01f; r += 0.45f)
            {
                int spokes = r <= 0f ? 1 : 12;
                for (int i = 0; i < spokes; i++)
                {
                    // Dog's side first, then alternating left and right.
                    int step = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1);
                    float a = baseAngle + step * Mathf.PI / 6f;
                    Vector3 p = c + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
                    if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 0.4f, NavMesh.AllAreas)) continue;
                    if (Mathf.Abs(hit.position.y - floorPos.y) > 0.3f) continue;
                    if (++tries > 14) { result = floorPos; return false; } // bounded cost in the worst case
                    if (!NavMesh.CalculatePath(floorPos, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    result = hit.position;
                    return true;
                }
            }
            result = floorPos;
            return false;
        }

        static float FlatDist(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return Mathf.Sqrt(x * x + z * z);
        }

        void PoofTo(Vector3 goal, string why)
        {
            Teleports++;
            CancelFlight();
            ResetGuard();
            Puff(root.position + Vector3.up * 0.3f, 18);
            if (FloorNear(goal, 3f, out Vector3 floor)) floorPos = floor;
            else if (NavMesh.SamplePosition(PlayerFloor, out NavMeshHit hit, 2f, NavMesh.AllAreas)) floorPos = hit.position; // last resort: beside the player
            heapLift = heapTarget = 0f;
            root.position = floorPos;
            rig.SnapCape();
            Puff(floorPos + Vector3.up * 0.3f, 18);
            PlayVoice(poofClip, 0.45f, Random.Range(0.95f, 1.1f));
            ClearPath();
            Debug.Log($"[TidyHero] Freckles: poof to {floorPos} ({why}, teleport #{Teleports})");
        }

        void FacePlayer(float dt)
        {
            Vector3 to = PlayerFloor - floorPos;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) heading = Mathf.SmoothDampAngle(heading, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, ref faceVel, 0.12f, 300f, dt);
        }

        void Face(Vector3 point, float dt)
        {
            Vector3 to = point - floorPos;
            to.y = 0f;
            if (to.sqrMagnitude > 0.001f) heading = Mathf.SmoothDampAngle(heading, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, ref faceVel, 0.1f, 360f, dt);
        }

        /// <summary>Turn rate of the in-place turns (FacePlayer / Face): eased in and out like the walking turns.</summary>
        float faceVel;

        readonly RaycastHit[] heapHits = new RaycastHit[6];

        /// <summary>He walks on top of the mess, not through it: a few height probes a second against loose items.</summary>
        void ProbeHeap()
        {
            if (Time.time < nextHeapProbe) return;
            nextHeapProbe = Time.time + 0.09f;
            Vector3 fwd = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            float front = HeapTop(floorPos + fwd * 0.2f), back = HeapTop(floorPos - fwd * 0.2f);
            heapTarget = flyPhase != FlyPhase.None ? heapLift : Mathf.Clamp(Mathf.Max(front, back), 0f, 0.8f);
            ApplyBedLift();
        }

        float HeapTop(Vector3 at)
        {
            Vector3 from = at + Vector3.up * 2f;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, heapHits, 2.1f, 1 << ItemPhysics.ItemLayer, QueryTriggerInteraction.Ignore);
            float top = 0f;
            for (int i = 0; i < n; i++) top = Mathf.Max(top, heapHits[i].point.y - at.y);
            return top;
        }
    }
}
