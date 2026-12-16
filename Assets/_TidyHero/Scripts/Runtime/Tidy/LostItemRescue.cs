using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace TidyHero.Tidy
{
    /// <summary>
    /// Safety net for loose items that can no longer be reached: fell through the floor or out of the building,
    /// flew up through the open dome, left the open rooms (outside, a closed room, the elevator shaft), got a
    /// non-finite position, or have rested for <see cref="UnreachableSeconds"/> where no reachable floor spot can see
    /// them within grab reach (inside a solid, on top of something high, behind a closed panel). Such an item goes back
    /// onto the hall heap (<see cref="MessGenerator.ReturnToHeap"/>) with a small comic poof, is counted and logged once.
    /// Added by <see cref="MessGenerator"/> at runtime (no scene rebuild).
    /// Cheap: a round-robin over the heap list, <see cref="HardPerFrame"/> position checks and at most
    /// <see cref="ReachPerFrame"/> reachability tests per frame (time-capped), only on resting bodies; no allocations
    /// after warm-up (the floor-cell cache grows once). Never touches held / carried / placed / kinematic items.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class LostItemRescue : MonoBehaviour
    {
        public enum Reason { NotFinite, BelowFloor, AboveRooms, OutsideTower, Unreachable }
        public const int ReasonCount = 5;

        /// <summary>Seconds an item must stay unreachable (resting, not moved) before it is returned (tests lower it).</summary>
        public static float UnreachableSeconds = 25f;
        /// <summary>Seconds a hard case (below the floor, above the rooms, outside the open rooms) must last.</summary>
        public static float HardSeconds = 1.0f;
        /// <summary>Off = checks nothing (tests).</summary>
        public static bool Enabled = true;

        const int HardPerFrame = 32;         // 2,530 items: one position sweep every ~80 frames (~1.3 s at 60 fps)
        const int ReachPerFrame = 1;         // ~60 tests/s: every resting item about every 40 s
        const int PriorityPerFrame = 2;      // suspects found by the position sweep
        const int ReachScan = 24;            // items the reach cursor looks at per frame for a due one
        const float ReachBudgetMs = 0.25f;
        const float ReachInterval = 12f;     // at least this long between reach tests of one resting item
        const float FloorBelow = -1.0f;      // the top floor is y 0
        const float RoomsTop = 8.0f;         // the hall dome has no collider (the orb's lid is 6.8 m)
        const float WallMargin = 0.4f;       // room bounds end at the wall's middle
        const float ClosedAreaSeconds = 3f;  // in the tower but outside the open rooms (closed room, shaft) and unreachable
        // The tower's footprint (top floor + facade): beyond it nothing is ever reachable.
        static readonly Vector2 TowerMin = new(-36.5f, -17.5f), TowerMax = new(36.5f, 36.5f);
        const float Reach = 3.0f;            // PlayerInteractor.Reach (Telekinesis retired)
        const float StartDelay = 15f;        // the fresh heap settles first
        const float RestSpeed = 0.06f;

        static readonly string[] ClosedRooms = { "briefing", "lounge", "wc", "training", "lab" }; // course build: training + lab closed too
        static readonly float[] EyeHeights = { 1.62f, 0.9f }; // standing, crouched (capsule 1.05 m)

        public static LostItemRescue Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            UnreachableSeconds = 25f;
            HardSeconds = 1.0f;
            Enabled = true;
        }

        // ---------------- Hooks (tests / report) ----------------
        public int Rescued { get; private set; }
        readonly int[] byReason = new int[ReasonCount];
        public int RescuedFor(Reason r) => byReason[(int)r];
        public int ReachTests { get; private set; }
        public int ReachFailures { get; private set; }
        public int Sweeps { get; private set; }
        public float CpuMs { get; private set; }     // smoothed per frame
        public float CpuMaxMs { get; private set; }
        public int FloorCells => cellReach.Count;
        public string LastRescue { get; private set; }
        public bool AnchorFound => anchorOk;

        MessGenerator mess;
        TidyProgressTracker tracker;
        readonly List<Bounds> openRooms = new();
        int cursor, reachCursor;
        float[] badSince = new float[0];
        Vector3[] badPos = new Vector3[0];
        byte[] badReason = new byte[0];
        float[] nextReach = new float[0];
        bool[] logged = new bool[0];
        float startTime;

        NavMeshPath path;
        readonly Dictionary<int, bool> cellReach = new(4096);
        Vector3 anchor;
        bool anchorOk;
        float anchorRetry;
        int solidMask;

        ParticleSystem poof;
        readonly System.Diagnostics.Stopwatch watch = new();

        public void Init(MessGenerator generator)
        {
            mess = generator;
            Instance = this;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            if (!mess) mess = GetComponent<MessGenerator>();
            Instance = this;
            tracker = FindAnyObjectByType<TidyProgressTracker>();
            path = new NavMeshPath();
            startTime = Time.time;
            solidMask = ~((1 << ItemPhysics.ItemLayer) | (1 << ItemPhysics.PlayerLayer) | (1 << 31) | (1 << 2) | (1 << 5));
        }

        void EnsureRooms()
        {
            if (openRooms.Count > 0 || !tracker) return;
            foreach (RoomZone r in tracker.Rooms)
            {
                if (!r || System.Array.IndexOf(ClosedRooms, r.RoomId) >= 0) continue;
                openRooms.Add(r.Bounds);
            }
        }

        void EnsureArrays(int n)
        {
            if (badSince.Length >= n) return;
            int m = Mathf.Max(n, badSince.Length * 2, 64);
            System.Array.Resize(ref badSince, m);
            System.Array.Resize(ref badPos, m);
            System.Array.Resize(ref badReason, m);
            System.Array.Resize(ref nextReach, m);
            System.Array.Resize(ref logged, m);
        }

        void Update()
        {
            if (!Enabled || !mess || Time.timeScale <= 0f || Time.time - startTime < StartDelay) return;
            IReadOnlyList<TidyItem> items = mess.PileItems;
            int n = items.Count;
            if (n == 0) return;
            watch.Restart();
            EnsureRooms();
            EnsureArrays(n);
            EnsureAnchor();

            pathBudget = 1;
            // 1) Position sweep; suspects (outside the open rooms, or already found unreachable) get their reach test here.
            int priorityLeft = PriorityPerFrame;
            for (int k = 0; k < HardPerFrame && k < n; k++)
            {
                if (cursor >= n) { cursor = 0; Sweeps++; }
                int i = cursor++;
                CheckItem(i, items[i], ref priorityLeft);
            }
            // 2) Everyone else: its own cursor, the first due resting item gets the frame's reach test (no starving: the
            //    position sweep's chunks used to hand the tests to the same few items).
            int reachLeft = ReachPerFrame;
            for (int k = 0; k < ReachScan && k < n && reachLeft > 0; k++)
            {
                if (reachCursor >= n) reachCursor = 0;
                int j = reachCursor++;
                TidyItem it = items[j];
                if (!Loose(it) || Time.time < nextReach[j]) continue;
                ReachStep(j, it, ref reachLeft);
            }

            float ms = (float)watch.Elapsed.TotalMilliseconds;
            CpuMs = Mathf.Lerp(CpuMs, ms, 0.05f);
            if (ms > CpuMaxMs) CpuMaxMs = ms;
        }

        static bool Loose(TidyItem item) =>
            item && item.isActiveAndEnabled && !item.IsHeld && !item.IsPlaced && item.Body && !item.Body.isKinematic;

        void CheckItem(int i, TidyItem item, ref int priorityLeft)
        {
            if (!Loose(item))
            {
                badSince[i] = 0f;
                return;
            }
            Vector3 p = item.transform.position;
            float now = Time.time;
            if (!Finite(p) || !Finite(item.Body.linearVelocity))
            {
                Rescue(i, item, Reason.NotFinite);
                return;
            }

            int hard = -1;
            if (p.y < FloorBelow) hard = (int)Reason.BelowFloor;
            else if (p.y > RoomsTop) hard = (int)Reason.AboveRooms;
            else if (p.x < TowerMin.x || p.x > TowerMax.x || p.z < TowerMin.y || p.z > TowerMax.y) hard = (int)Reason.OutsideTower;
            if (hard >= 0)
            {
                if (badSince[i] <= 0f || badReason[i] != hard) { badSince[i] = now; badReason[i] = (byte)hard; badPos[i] = p; return; }
                if (now - badSince[i] >= HardSeconds) Rescue(i, item, (Reason)hard);
                return;
            }
            if (badSince[i] > 0f && badReason[i] != (byte)Reason.Unreachable) badSince[i] = 0f;

            // In the tower but outside the open rooms (a closed room, the elevator cab or shaft, a wall): the reach test
            // decides, soon and with a short timer (the cab is walkable, so an item dropped there stays).
            bool outside = !InOpenRoom(p);
            if (outside && nextReach[i] > now + 1f) nextReach[i] = now + 1f; // just got there (thrown): test it soon
            if ((outside || badSince[i] > 0f) && now >= nextReach[i]) ReachStep(i, item, ref priorityLeft);
        }

        /// <summary>One reachability test of a loose item (resting only), and the timer that returns it.</summary>
        void ReachStep(int i, TidyItem item, ref int reachLeft)
        {
            Vector3 p = item.transform.position;
            float now = Time.time;
            bool closedArea = !InOpenRoom(p);
            float limit = closedArea ? ClosedAreaSeconds : UnreachableSeconds;
            if (reachLeft <= 0 || !anchorOk) return;
            if (!item.Body.IsSleeping() && item.Body.linearVelocity.sqrMagnitude > RestSpeed * RestSpeed) return;
            if (watch.Elapsed.TotalMilliseconds > ReachBudgetMs) return;
            reachLeft--;
            int reach = Reachability(item);
            if (reach < 0) { nextReach[i] = now + 0.3f; return; } // floor-path budget used up this frame: soon again
            nextReach[i] = closedArea ? now + 1f : now + ReachInterval * (0.8f + 0.4f * ((i * 7919) % 100) / 100f); // spread the cadence
            if (reach > 0)
            {
                if (badSince[i] > 0f) badSince[i] = 0f;
                return;
            }
            ReachFailures++;
            if (badSince[i] <= 0f || (p - badPos[i]).sqrMagnitude > 0.15f * 0.15f)
            {
                badSince[i] = now;
                badReason[i] = (byte)Reason.Unreachable;
                badPos[i] = p;
                nextReach[i] = now + Mathf.Min(ReachInterval, limit * 0.5f);
                return;
            }
            if (now - badSince[i] >= limit) Rescue(i, item, Reason.Unreachable);
            else nextReach[i] = Mathf.Min(nextReach[i], badSince[i] + limit + 0.05f);
        }

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        bool InOpenRoom(Vector3 p)
        {
            if (openRooms.Count == 0) return true; // no rooms known: never call everything lost
            for (int r = 0; r < openRooms.Count; r++)
            {
                Bounds b = openRooms[r];
                if (p.x >= b.min.x - WallMargin && p.x <= b.max.x + WallMargin && p.z >= b.min.z - WallMargin && p.z <= b.max.z + WallMargin) return true;
            }
            return false;
        }

        // ---------------- Reachability ----------------

        void EnsureAnchor()
        {
            if (anchorOk || Time.time < anchorRetry) return;
            anchorRetry = Time.time + 2f;
            Rect a = mess.PileArea;
            // The hall's free floor: the pile area's centre line, a few tries (decor keep-outs).
            for (int t = 0; t < 9 && !anchorOk; t++)
            {
                Vector3 p = new(a.center.x + (t % 3 - 1) * 2.5f, 0.2f, a.yMin + a.height * (0.25f + 0.25f * (t / 3)));
                if (NavMesh.SamplePosition(p, out NavMeshHit hit, 1.0f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y) < 0.5f)
                {
                    anchor = hit.position;
                    anchorOk = true;
                }
            }
        }

        int pathBudget;

        /// <summary>
        /// Whether the player can walk to this floor point from the hall (cached per 0.5 m cell): 1 yes, 0 no, -1 not known
        /// yet (one new path search per frame: the cache fills over the first sweep).
        /// </summary>
        int CellReachable(Vector3 floor)
        {
            int key = (Mathf.FloorToInt(floor.x * 2f) + 400) * 800 + Mathf.FloorToInt(floor.z * 2f) + 400;
            key = key * 4 + Mathf.Clamp(Mathf.FloorToInt(floor.y * 2f) + 1, 0, 3);
            if (cellReach.TryGetValue(key, out bool ok)) return ok ? 1 : 0;
            if (pathBudget <= 0) return -1;
            pathBudget--;
            ok = NavMesh.CalculatePath(anchor, floor, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            cellReach[key] = ok;
            return ok ? 1 : 0;
        }

        static readonly float[] Rings = { 0f, 0.75f, 1.5f, 2.25f };

        /// <summary>
        /// True when some floor spot the player can walk to (from the hall) has the item within grab reach and in
        /// sight (no wall, rack, glass or panel between the eye and the item's nearest point or centre). Tests: no budget.
        /// </summary>
        public bool IsReachable(TidyItem item)
        {
            int keep = pathBudget;
            pathBudget = int.MaxValue;
            int r = Reachability(item);
            pathBudget = keep;
            return r != 0;
        }

        /// <summary>1 reachable, 0 not, -1 undecided (path budget of this frame used up before a stand point was found).</summary>
        int Reachability(TidyItem item)
        {
            ReachTests++;
            if (!anchorOk) return 1;
            bool unknown = false;
            Bounds b = item.VisualBounds();
            Vector3 c = b.center;
            float baseY = anchor.y + 0.2f;
            int samples = 0;
            for (int ring = 0; ring < Rings.Length; ring++)
            {
                float r = Rings[ring];
                int spokes = r <= 0f ? 1 : 8;
                for (int s = 0; s < spokes; s++)
                {
                    float ang = s * Mathf.PI * 0.25f + ring * 0.4f;
                    Vector3 probe = new(c.x + Mathf.Sin(ang) * r, baseY, c.z + Mathf.Cos(ang) * r);
                    if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, 0.6f, NavMesh.AllAreas)) continue;
                    if (++samples > 14) return unknown ? -1 : 0; // bounded cost
                    int cell = CellReachable(hit.position);
                    if (cell < 0) { unknown = true; continue; }
                    if (cell == 0) continue;
                    if (Sees(hit.position, item, c)) return 1;
                }
            }
            return unknown ? -1 : 0;
        }

        bool Sees(Vector3 floor, TidyItem item, Vector3 center)
        {
            Collider[] cols = item.Colliders;
            for (int e = 0; e < EyeHeights.Length; e++)
            {
                Vector3 eye = floor + Vector3.up * EyeHeights[e];
                // Nearest point on the item's own (convex) colliders.
                Vector3 best = center;
                float bestD = (center - eye).sqrMagnitude;
                if (cols != null)
                    for (int k = 0; k < cols.Length; k++)
                    {
                        Collider col = cols[k];
                        if (!col || !col.enabled) continue;
                        Vector3 q = col.ClosestPoint(eye);
                        float d = (q - eye).sqrMagnitude;
                        if (d < bestD) { bestD = d; best = q; }
                    }
                if (Clear(eye, best, Reach)) return true;
                if (Clear(eye, center, Reach + 0.3f)) return true;
            }
            return false;
        }

        bool Clear(Vector3 eye, Vector3 target, float reach)
        {
            Vector3 d = target - eye;
            float dist = d.magnitude;
            if (dist > reach) return false;
            if (dist < 0.02f) return true;
            return !Physics.Raycast(eye, d / dist, dist - 0.015f, solidMask, QueryTriggerInteraction.Ignore);
        }

        // ---------------- Rescue ----------------

        void Rescue(int i, TidyItem item, Reason why)
        {
            badSince[i] = 0f;
            nextReach[i] = Time.time + ReachInterval;
            Vector3 from = item.transform.position;
            bool finiteFrom = Finite(from);
            if (finiteFrom) ItemPhysics.WakeAround(item.VisualBounds(), item.Body); // what rested on it falls
            Rigidbody body = item.Body;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            if (!finiteFrom || !Finite(item.transform.rotation.eulerAngles))
            {
                item.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                body.position = Vector3.zero;
                body.rotation = Quaternion.identity;
            }
            // Back onto the heap; a spot that tests unreachable (rare: a decor corner) gets another try.
            for (int t = 0; t < 3; t++)
            {
                mess.ReturnToHeap(item);
                if (!anchorOk || IsReachable(item)) break;
            }
            body.WakeUp();
            Rescued++;
            byReason[(int)why]++;
            Vector3 to = item.transform.position;
            Poof(to);
            if (finiteFrom && (from - to).sqrMagnitude > 4f) Poof(from);
            LastRescue = $"{item.name} ({why})";
            if (!logged[i])
            {
                logged[i] = true;
                Debug.Log($"[TidyHero] Lost item: {item.name} ({why}) at {(finiteFrom ? from.ToString("F2") : "non-finite")} returned to the heap at {to.ToString("F2")} (#{Rescued})");
            }
        }

        /// <summary>Tests: runs a whole position sweep now (reach tests not included). Returns the number rescued.</summary>
        public int SweepHardNow()
        {
            int before = Rescued;
            IReadOnlyList<TidyItem> items = mess.PileItems;
            EnsureRooms();
            EnsureArrays(items.Count);
            int none = 0;
            float keep = HardSeconds;
            HardSeconds = 0f;
            for (int i = 0; i < items.Count; i++)
            {
                CheckItem(i, items[i], ref none);
                CheckItem(i, items[i], ref none); // second pass confirms
            }
            HardSeconds = keep;
            return Rescued - before;
        }

        /// <summary>Tests: makes the next reach test of every item due now.</summary>
        public void ReachAllSoon()
        {
            for (int i = 0; i < nextReach.Length; i++) nextReach[i] = 0f;
        }

        /// <summary>Tests: pretend the scene has been running long enough.</summary>
        public void SkipStartDelay() => startTime = -999f;

        // ---------------- Poof ----------------

        void Poof(Vector3 at)
        {
            if (!poof) poof = MakePoof();
            if (!poof) return;
            var p = new ParticleSystem.EmitParams { position = at + Vector3.up * 0.15f, applyShapeToPosition = true, startColor = new Color(0.96f, 0.93f, 0.99f, 0.95f) };
            poof.Emit(p, 14);
            p.startColor = new Color(0.72f, 0.62f, 0.92f, 0.9f);
            poof.Emit(p, 6);
        }

        ParticleSystem MakePoof()
        {
            var fb = FindAnyObjectByType<Feedback.FeedbackService>();
            Material src = fb ? fb.ParticleMaterial : null;
            if (!src) return null;
            var go = new GameObject("Lost Item Poof");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
            main.gravityModifier = -0.08f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.18f;
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 3f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.3f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(src) { name = "LostItem_Poof" };
            mat.SetTexture("_BaseMap", UI.RuntimeSprites.SoftDotTexture(32));
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }
    }
}
