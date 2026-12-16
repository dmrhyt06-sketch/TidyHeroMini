using System.Collections.Generic;
using TidyHero.Audio;
using TidyHero.Feedback;
using TidyHero.Player;
using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;
using UnityEngine.AI;

namespace TidyHero.Upgrades.Dog
{
    /// <summary>
    /// Freckles, our caped Dalmatian companion (with the player from the first shift, not sold). One dog only. He finds a loose item whose rack has
    /// room, trots over, carries it in his mouth, hops up and puts it in place through <see cref="TidySpot.Place"/>
    /// (events, collection and saves as usual; item credits at half rate). The player can pet him (E), call him (T),
    /// make him stay or go back to work (hold T) and play fetch (B). Partial files: Work, Moves, Play.
    /// Fun (Fun.cs, Nap.cs, Gift.cs): cheers for finished racks and rooms, zoomies, naps in his bed, a lost-and-found gift,
    /// head tilts. No colliders: he never blocks or shoves the player. Created by <see cref="UpgradeSystem"/> at startup.
    /// </summary>
    [DefaultExecutionOrder(5)] // before PlayerInteractor (10): the hover block is set for this frame
    public partial class FrecklesDog : MonoBehaviour
    {
        public enum Mode { Work, Follow, Stay }

        enum State
        {
            Waiting, ToItem, Grabbing, ToRack, Placing, Resting, Break, ToPlayer, Sitting, Petted,
            ChaseBall, BringBall, DropBall, Intro,
            Cheer, Zoomies, Nap, GiftFetch, GiftBring, GiftWait,
        }

        public static FrecklesDog Instance { get; private set; }

        /// <summary>Items he placed whose credit is still to be paid (the tracker's event fires after the snap).</summary>
        static readonly HashSet<TidyItem> halfPay = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            halfPay.Clear();
            dogPops.Clear();
        }

        /// <summary>Items he placed whose placement pop has not shown yet (the tracker's event fires after the snap, frames later).</summary>
        static readonly HashSet<TidyItem> dogPops = new();

        /// <summary>True (once) when this placement is Freckles' (its own set, so the order of the ItemPlaced listeners does not
        /// matter): the placement pop shows his paw badge.</summary>
        public static bool ConsumeDogPop(TidyItem item) => item && dogPops.Remove(item);

        /// <summary>True (once) when this item was put away by Freckles: it pays half credits.</summary>
        public static bool ConsumeHalfPay(TidyItem item) => halfPay.Remove(item);

        FirstPersonController player;
        PlayerInteractor interactor;
        HudController hud;
        TidyProgressTracker tracker;
        UpgradeShop shop;
        VisionTrail nav;
        Camera cam;
        FrecklesRig rig;
        Transform root;

        Mode mode = Mode.Work;
        State state = State.Waiting;
        float stateTime;
        bool spawned;
        Vector3 floorPos;     // on the navmesh
        float heading, heapLift, heapTarget, nextHeapProbe;

        // Counters for tests and the report.
        public int Delivered { get; private set; }
        public int Teleports { get; private set; }
        public int Fetches { get; private set; }
        public int Pets { get; private set; }
        public bool IsSpawned => spawned;
        public Mode CurrentMode => mode;
        public string StateName => state.ToString();
        public Vector3 Position => root ? root.position : transform.position;
        public int CarriedCount => carried.Count;
        public int ModelTriangles => rig != null ? rig.Triangles : 0;
        /// <summary>Tests only: the posed body.</summary>
        public FrecklesRig DebugRig => rig;

        public void Init(FirstPersonController player, PlayerInteractor interactor, HudController hud, TidyProgressTracker tracker, UpgradeShop shop, VisionTrail nav)
        {
            Instance = this;
            this.player = player;
            this.interactor = interactor;
            this.hud = hud;
            this.tracker = tracker;
            this.shop = shop;
            this.nav = nav;
            cam = player ? player.CameraTransform.GetComponent<Camera>() : Camera.main;
            path = new NavMeshPath();
            // Perf: his model asset loads in the background now (during the ride), not in the frame he appears.
            modelLoad = Resources.LoadAsync<FrecklesModelData>(FrecklesModelData.ResourcePath);
            mode = HeroProgress.DogStaying ? Mode.Stay : Mode.Work;
            InitPlay();
            BuildBeams();
            InitFun();
        }

        void OnDestroy()
        {
            DestroyFun();
            ReleaseAll();
            DestroyPlay();
            DestroyBall();
            DestroyBeams();
            if (interactor) interactor.HoverBlocked = interactor.ClickBlocked = false;
            if (hud) hud.ExternalPrompt = null;
            rig?.Cape.Destroy();
            rig?.Tongue.Destroy();
            if (Instance == this) Instance = null;
        }

        bool InGameplay =>
            player && player.MovementEnabled && player.HasControl && interactor && interactor.InteractionEnabled
            && !(shop && shop.IsOpen) && !RunSession.FinishScreenOpen;

        Vector3 PlayerFloor => player.transform.position;

#if UNITY_EDITOR
        // Measured in the Editor only (tests): CPU and managed allocations of his Update + LateUpdate.
        readonly System.Diagnostics.Stopwatch perf = new();
        public double PerfMs { get; private set; }
        public long PerfBytes { get; private set; }
        public int PerfFrames { get; private set; }
        public void PerfReset() { PerfMs = 0; PerfBytes = 0; PerfFrames = 0; PerfMaxMs = 0; }
        long allocAtStart;
        void PerfBegin() { allocAtStart = System.GC.GetAllocatedBytesForCurrentThread(); perf.Restart(); }
        public double PerfMaxMs { get; private set; }
        public string PerfMaxAt { get; private set; }
        void PerfEnd() { perf.Stop(); PerfMs += perf.Elapsed.TotalMilliseconds; if (perf.Elapsed.TotalMilliseconds > PerfMaxMs) { PerfMaxMs = perf.Elapsed.TotalMilliseconds; PerfMaxAt = state.ToString() + "/" + flyPhase + (beamOn ? "/beam" : ""); } PerfBytes += System.GC.GetAllocatedBytesForCurrentThread() - allocAtStart; }
#endif

        void Update()
        {
#if UNITY_EDITOR
            if (spawned && Time.deltaTime > 0f) DriveStep(Time.deltaTime); // tests only, outside the perf window
            PerfBegin();
            UpdateInner();
            PerfEnd();
            PerfFrames++;
        }

        void UpdateInner()
        {
#endif
            if (!spawned)
            {
                if (!InGameplay) return;
                if (!nav.Baked) { nav.EnsureBaked(); return; }
                Spawn();
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            GuardFinite();
            stateTime += dt;
            moving = false;

            UpdatePlayInput(dt);
            TrackPlayerMotion(dt);
            UpdateFollow(dt);
            UpdateBoost(dt);
            UpdatePace(dt);
            UpdateEnergyDrain(dt);
            UpdateState(dt);
            UpdateFlights(dt);
            UpdateFlight(dt);
            UpdateBall(dt);
            UpdateLaser(dt);
            UpdateIdleLife(dt);
            UpdateFun(dt);

            if (!moving) { rig.Speed = Mathf.MoveTowards(rig.Speed, 0f, dt * 9f); headingVel = 0f; }
            else faceVel = 0f;
            ProbeHeap();
        }

        void LateUpdate()
        {
            if (!spawned) return;
#if UNITY_EDITOR
            PerfBegin();
#endif
            float dt = Time.deltaTime;
            heapLift = Mathf.Lerp(heapLift, heapTarget, 1f - Mathf.Exp(-8f * dt));
            GuardFinite();
            root.SetPositionAndRotation(floorPos + Vector3.up * (heapLift * (1f - rig_flyFade()) + rig.Hop + flyAlt), Quaternion.Euler(0f, heading + rig.SpinDegrees, 0f));
            GuardWalls();
            rig.HasLook = lookOn;
            rig.LookAt = lookPoint;
            rig.CapeLowRate = !NearPlayer(12f);
            rig.Tick(dt);
            PoseCarried(dt);
            PoseBall();
            PoseBeams();
#if UNITY_EDITOR
            PerfEnd();
            DriveMeasure(dt);
#endif
        }

        float rig_flyFade() => Mathf.Clamp01(flyAlt / 0.4f);

        // ---------------- Non-finite guard ----------------
        // A NaN/Infinity in his position, heading or lifts (a bad navmesh answer, a test writing a bad point) used to reach
        // the transforms and the rig, which then refused every rotation with an error each frame for good. Now: snap back to
        // the floor near the last good spot, rest pose, one warning.

        Vector3 lastGoodFloor;
        float lastGoodHeading;
        bool hasGoodFloor;
        /// <summary>Times his position state went non-finite and was snapped back (tests).</summary>
        public int NonFiniteRecoveries { get; private set; }

        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

        void GuardFinite()
        {
            if (Finite(floorPos.x + floorPos.y + floorPos.z + heading + heapLift + heapTarget + flyAlt + flyGoalAlt + flyClearAlt + rig.Hop + rig.SpinDegrees))
            {
                lastGoodFloor = floorPos;
                lastGoodHeading = heading;
                hasGoodFloor = true;
                return;
            }
            NonFiniteRecoveries++;
            if (NonFiniteRecoveries == 1) // one warning, never a spam
                Debug.LogWarning($"[TidyHero] Freckles: non-finite position state (state {state}), snapped back to the floor near {lastGoodFloor}");
            Vector3 good = hasGoodFloor ? lastGoodFloor : (player ? PlayerFloor : Vector3.zero);
            floorPos = good; // FloorNear measures from floorPos: give it a finite start first
            if (FloorNear(good, 2f, out Vector3 floor)) floorPos = floor;
            else if (NavMesh.SamplePosition(good, out NavMeshHit hit, 3f, NavMesh.AllAreas)) floorPos = hit.position;
            heading = Finite(lastGoodHeading) ? lastGoodHeading : 0f;
            heapLift = heapTarget = 0f;
            flyGoalAlt = flyClearAlt = 0f;
            CancelFlight();
            ClearPath();
            ResetGuard();
            rig.ResetPose();
            root.SetPositionAndRotation(floorPos, Quaternion.Euler(0f, heading, 0f));
            rig.SnapCape();
        }

        // Editor-only proof for tests: did his body cross anything solid since the last frame?
        public int WallCrossings { get; private set; }
        public int InsideSolidFrames { get; private set; }
        Vector3 guardLast;
        bool guardValid;
        void ResetGuard() => guardValid = false;

        void GuardWalls()
        {
#if UNITY_EDITOR
            Vector3 p = root.position + Vector3.up * 0.3f;
            if (guardValid && (p - guardLast).sqrMagnitude > 1e-6f &&
                Physics.Linecast(guardLast, p, out RaycastHit hit, SolidMask, QueryTriggerInteraction.Ignore))
            {
                WallCrossings++;
                if (WallCrossings <= 12) Debug.LogWarning($"[TidyHero] Freckles crossed {hit.collider.name} at {hit.point} (state {state}, fly {flyPhase})");
            }
            if (Physics.CheckSphere(p, 0.05f, SolidMask, QueryTriggerInteraction.Ignore)) InsideSolidFrames++;
            guardLast = p;
            guardValid = true;
#endif
        }

        // ---------------- Spawn ----------------

        ResourceRequest modelLoad;

        void Spawn()
        {
            FrecklesModelData data = modelLoad != null && modelLoad.isDone ? modelLoad.asset as FrecklesModelData : null;
            if (!data) data = Resources.Load<FrecklesModelData>(FrecklesModelData.ResourcePath);
            if (!data)
            {
                Debug.LogWarning("[TidyHero] Freckles: model asset is missing (TidyHero > Build Freckles Model)");
                enabled = false;
                return;
            }
            var go = new GameObject("Freckles");
            go.transform.SetParent(transform, false);
            root = go.transform;
            rig = new FrecklesRig(data, root);

            Vector3 ahead = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (ahead.sqrMagnitude < 0.01f) ahead = player.transform.forward;
            ahead.Normalize();
            Vector3 want = PlayerFloor + ahead * 3f; // far enough to see all of him land
            if (!NavMesh.SamplePosition(want, out NavMeshHit hit, 3f, NavMesh.AllAreas) &&
                !NavMesh.SamplePosition(PlayerFloor, out hit, 4f, NavMesh.AllAreas))
            {
                Destroy(go);
                rig = null;
                root = null;
                return; // try again next frame, from a better spot
            }
            floorPos = hit.position;
            Vector3 toPlayer = PlayerFloor - floorPos;
            heading = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
            root.SetPositionAndRotation(floorPos, Quaternion.Euler(0f, heading, 0f));
            rig.SnapCape();
            spawned = true;
            BuildHud();
            SetChip();

            if (!HeroProgress.DogIntroSeen)
            {
                HeroProgress.MarkDogIntroSeen();
                Enter(State.Intro);
                rig.Hop = 2.6f;
                Debug.Log("[TidyHero] Freckles: first arrival");
            }
            else Enter(mode == Mode.Stay ? State.Sitting : State.Waiting);
            Debug.Log($"[TidyHero] Freckles spawned at {floorPos} (companion, {mode}, {rig.Triangles} triangles)");
        }

        void Enter(State s)
        {
            state = s;
            stateTime = 0f;
            rig.BowTarget = 0f;
            if (carried.Count == 0 && !ballInMouth) { rig.JawTarget = 0f; rig.MouthFull = false; }
            if (s != State.Resting && s != State.ToPlayer && s != State.ChaseBall && s != State.Petted) rig.PantTarget = 0f;
            rig.LeanTarget = 0f;
            rig.HappyTarget = 0f;
            rig.LieTarget = 0f;
            rig.EyesShut = false;
            rig.ShakeTarget = 0f;
            if (s != State.Petted) pendingGift = false;
            if (s != State.Nap) bedRest = false; // petted, called or fetching: the bed rest is over
            if (s != State.Cheer && s != State.Zoomies) { rig.SpinDegrees = 0f; if (s != State.Placing) rig.Hop = 0f; }
            SetChip();
        }

        void UpdateState(float dt)
        {
#if UNITY_EDITOR
            if (debugHold) { lookOn = false; return; }
#endif
            switch (state)
            {
                case State.Intro: UpdateIntro(dt); break;
                case State.Waiting: UpdateWaiting(); break;
                case State.ToItem: UpdateToItem(dt); break;
                case State.Grabbing: UpdateGrabbing(); break;
                case State.ToRack: UpdateToRack(dt); break;
                case State.Placing: UpdatePlacing(); break;
                case State.Resting: UpdateResting(); break;
                case State.Break: UpdateBreak(dt); break;
                case State.ToPlayer: UpdateToPlayer(dt); break;
                case State.Sitting: UpdateSitting(); break;
                case State.Petted: UpdatePetted(); break;
                case State.ChaseBall: UpdateChaseBall(dt); break;
                case State.BringBall: UpdateBringBall(dt); break;
                case State.DropBall: UpdateDropBall(); break;
                case State.Cheer: UpdateCheer(dt); break;
                case State.Zoomies: UpdateZoomies(dt); break;
                case State.Nap: UpdateNap(dt); break;
                case State.GiftFetch: UpdateGiftFetch(dt); break;
                case State.GiftBring: UpdateGiftBring(dt); break;
                case State.GiftWait: UpdateGiftWait(dt); break;
            }
        }

        void UpdateIntro(float dt)
        {
            rig.SitTarget = 0f;
            float t = stateTime;
            if (t < 0.5f)
            {
                rig.Hop = Mathf.Lerp(2.6f, 0f, (t / 0.5f) * (t / 0.5f));
                rig.SpinDegrees = (1f - t / 0.5f) * 720f;
                return;
            }
            if (rig.SpinDegrees != 0f || rig.Hop != 0f)
            {
                rig.Hop = 0f;
                rig.SpinDegrees = 0f;
                Puff(root.position + Vector3.up * 0.08f, 22);
                Bark(1f, true);
                Word("WOOF!");
                if (hud) hud.Toast($"Meet <b>FRECKLES</b>, your caped helper!  {KeyPet} pet   {KeyCall} call   {KeyBall} ball", 6f, HudController.MessageStyle.Caption);
            }
            FacePlayer(dt);
            lookOn = true;
            lookPoint = cam.transform.position;
            rig.WagTarget = 1f;
            rig.HappyTarget = t < 1.5f ? 0.6f : 0f;
            if (t > 2.6f) Enter(mode == Mode.Stay ? State.Sitting : State.Waiting);
        }
    }
}
