#if UNITY_EDITOR || DEVELOPMENT_BUILD
using TidyHero.UI;
using UnityEngine;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // Developer menu (F9) shortcuts: each one starts a feature right away, so it can be watched without waiting for the
    // random rolls. Moments the player should see first bring him in front of the player (a poof if he's far) and clear
    // whatever he was doing (carried items go back on the heap). Editor and Development builds only.
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        public enum DevAction { Summon, Cheer, VictoryLap, Zoomies, Nap, Wake, Gift, Fetch, FlyNext, Laser, Call, Stay }

        /// <summary>Runs one developer shortcut; returns (and toasts) what happened.</summary>
        public string DevRun(DevAction action)
        {
            if (!spawned) return "not here yet (start a shift first)";
            string result = action switch
            {
                DevAction.Summon => DevReady(2.2f, false) ? "right here" : "?",
                DevAction.Cheer => DevReady(2.2f, false) && ForceCheer(false) ? "cheer!" : "couldn't cheer now",
                DevAction.VictoryLap => DevReady(2.2f, false) && ForceCheer(true) ? "victory lap!" : "couldn't start the lap",
                DevAction.Zoomies => DevReady(3.2f, false) && ForceZoomies() ? "zoomies!" : "no room for a lap here",
                DevAction.Nap => DevReady(2.2f, false) && ForceNap() ? "nap (off to his bed)" : "couldn't nap now (no bed?)",
                DevAction.Wake => DevWake(),
                DevAction.Gift => DevReady(2.2f, false) && ForceGift() ? "fetching a gift from the heap" : "no gift item in reach",
                DevAction.Fetch => DevFetch(),
                DevAction.FlyNext => DevFly(),
                DevAction.Laser => DevReady(1.4f, true) && FireLaser() ? "eye beams!" : "needs loose items in the middle of the Great Hall in front of you",
                DevAction.Call => DevCall(),
                DevAction.Stay => DevStay(),
                _ => "?",
            };
            Debug.Log($"[TidyHero] Freckles dev: {action} -> {result}");
            if (hud) hud.Toast($"<b>DEV</b>  Freckles: {result}", 2.6f, HudController.MessageStyle.Caption);
            return result;
        }

        /// <summary>Free and in view: nothing carried, on the ground, no fetch or beam, idle in front of the player.</summary>
        bool DevReady(float ahead, bool faceAway)
        {
            if (ballActive) { ReturnBall("dev"); PutBallAway(); }
            if (beamOn) StopBeam();
            DropCarried();
            CancelFlight();
            ClearPath();
            Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            f = f.sqrMagnitude > 0.01f ? f.normalized : player.transform.forward;
            Vector3 want = PlayerFloor + f * ahead;
            if (FlatDist(floorPos, want) > 1.2f) PoofTo(want, "dev menu");
            Vector3 look = faceAway ? f : PlayerFloor - floorPos;
            if (look.sqrMagnitude > 1e-4f) heading = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
            Enter(mode == Mode.Stay ? State.Sitting : State.Waiting);
            return true;
        }

        string DevWake()
        {
            if (state != State.Nap) return "he isn't napping";
            WakeUp();
            return "waking up";
        }

        string DevFetch()
        {
            DevReady(1.6f, false);
            if (!EquipBall()) return "hands full: put your items away first";
            return ThrowOrb(0.6f) ? "orb thrown, fetch!" : "couldn't throw";
        }

        string DevFly()
        {
            if (mode == Mode.Stay) return "he's staying: toggle stay first";
            if (FloorDone) return "floor done: no trips left to fly";
            if (ballActive) { ReturnBall("dev"); PutBallAway(); }
            DropCarried();
            ClearPath();
            mode = Mode.Work;
            SaveStay();
            ForceFlyNext = true;
            Enter(State.Waiting);
            return "his next trip is flown";
        }

        string DevCall()
        {
            Call();
            return $"following you for {UpgradeCatalog.DogFollowSeconds:0} s";
        }

        string DevStay()
        {
            ToggleStay();
            return mode == Mode.Stay ? "stay" : "back to work";
        }

#if UNITY_EDITOR
        // ---------------- Test driver (Editor): scripted player moves + per-frame jitter metrics ----------------
        // The player walks a circle (walk, stop, sprint, turn around, walk, stop, Super Speed, stop) while every frame his
        // heading, ground speed, gait, state and every cape point (in body space) are measured. Optional screenshot bursts.

        static readonly (float until, float speed, bool reverse)[] DriveScript =
        {
            (3f, 3.2f, false), (5f, 0f, false), (8f, 5.2f, false), (8.8f, 0f, true),
            (11.8f, 3.2f, false), (13.8f, 0f, false), (16f, 7.8f, false), (19f, 0f, false),
        };

        public bool DriveRunning => driveOn;
        public string DriveReport { get; private set; } = "";
        bool driveOn, driveLookAtDog, driveKeepFollow;
        float driveT, driveAngle, driveDir = 1f, driveSpeed, driveYaw, drivePitch, driveRadius;
        Vector3 driveCenter;
        string driveShotDir, driveTag;
        float[] driveBursts;
        int driveBurst, driveShot;
        float driveShotAt;

        float mHeadStep, mHeadJerk, mSpeedJump, mCapeStep, mCapeJerk, mLag, mPrevHeadStep, mPrevHeading, mPrevSpeed, mCapeStepSum;
        Vector3 mPrevFloor;
        int mFrames, mGaitFlips, mStateChanges, mSits, mCapeFrames, mGallopFlips, mTeleports0;
        float mPen, mHeadRate;
        int mSpikes;
        bool mPrevGallop;
        bool mValid, mPrevRun;
        State mPrevState;
        Vector3[] capeA, capeB;
        int capeValid;
        double mPerfStart;
        int mPerfFramesStart;

        /// <summary>
        /// Starts the scripted drive around <paramref name="center"/>. lookAtDog: the camera keeps the dog in view (the owner's
        /// video), else it looks where the player walks. keepFollow: tap-T follow kept running for the whole drive.
        /// </summary>
        public void DebugDrive(Vector3 center, float radius, bool lookAtDog, bool keepFollow, string shotDir, string tag, float[] bursts)
        {
            driveCenter = center;
            driveRadius = radius;
            driveLookAtDog = lookAtDog;
            driveKeepFollow = keepFollow;
            driveShotDir = shotDir;
            driveTag = tag;
            driveBursts = bursts;
            driveBurst = 0;
            driveShot = -1;
            Vector3 off = player.transform.position - center;
            driveAngle = Mathf.Atan2(off.x, off.z);
            driveDir = 1f;
            driveSpeed = 0f;
            driveT = 0f;
            driveYaw = player.Yaw;
            drivePitch = 18f;
            mHeadStep = mHeadJerk = mSpeedJump = mCapeStep = mCapeJerk = mLag = mCapeStepSum = 0f;
            mFrames = mGaitFlips = mStateChanges = mSits = mCapeFrames = mGallopFlips = 0;
            mPen = mHeadRate = 0f;
            mSpikes = 0;
            FrecklesCape.DebugMs = 0; FrecklesCape.DebugTicks = 0;
            mTeleports0 = Teleports;
            mValid = false;
            capeValid = 0;
            mPerfStart = PerfMs;
            mPerfFramesStart = PerfFrames;
            DriveReport = "running";
            driveOn = true;
        }

        void DriveStep(float dt)
        {
            if (!driveOn) return;
            driveT += dt;
            int seg = 0;
            while (seg < DriveScript.Length && driveT > DriveScript[seg].until) seg++;
            if (seg >= DriveScript.Length) { DriveFinish(); return; }
            if (DriveScript[seg].reverse && !driveReversed) { driveDir = -driveDir; driveReversed = true; } // one turn-around
            if (keepFollowTop()) followLeft = UpgradeCatalog.DogFollowSeconds;

            driveSpeed = Mathf.MoveTowards(driveSpeed, DriveScript[seg].speed, 14f * dt);
            driveAngle += driveDir * driveSpeed * dt / driveRadius;
            Vector3 p = driveCenter + new Vector3(Mathf.Sin(driveAngle), 0f, Mathf.Cos(driveAngle)) * driveRadius;
            p.y = player.transform.position.y;
            Vector3 tangent = new Vector3(Mathf.Cos(driveAngle), 0f, -Mathf.Sin(driveAngle)) * driveDir;
            float wantYaw = driveSpeed > 0.05f ? Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg : driveYaw, wantPitch = 12f;
            if (driveLookAtDog)
            {
                Vector3 to = root.position + Vector3.up * 0.3f - player.CameraTransform.position;
                wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                wantPitch = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, 5f, 60f);
            }
            float k = 1f - Mathf.Exp(-(driveLookAtDog ? 7f : 12f) * dt);
            driveYaw = Mathf.LerpAngle(driveYaw, wantYaw, k);
            drivePitch = Mathf.Lerp(drivePitch, wantPitch, k);
            player.Teleport(p, driveYaw, drivePitch);

            // Screenshot bursts: 10 frames, 0.1 s apart.
            if (driveShotDir != null && driveBursts != null && driveBurst < driveBursts.Length)
            {
                if (driveShot < 0 && driveT >= driveBursts[driveBurst]) { driveShot = 0; driveShotAt = driveT; }
                if (driveShot >= 0 && driveT >= driveShotAt)
                {
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(driveShotDir, $"{driveTag}_b{driveBurst}_{driveShot:00}.png"));
                    driveShot++;
                    driveShotAt += 0.1f;
                    if (driveShot >= 10) { driveShot = -1; driveBurst++; }
                }
            }
        }

        bool driveReversed;
        bool keepFollowTop() => driveKeepFollow && mode == Mode.Follow;

        void DriveMeasure(float dt)
        {
            if (!driveOn || dt <= 0f) return;
            mFrames++;
            float h = root.eulerAngles.y;
            Vector3 f = floorPos;
            float speed = mValid ? FlatDist(f, mPrevFloor) / dt : 0f;
            if (mValid)
            {
                float step = Mathf.Abs(Mathf.DeltaAngle(mPrevHeading, h));
                mHeadStep = Mathf.Max(mHeadStep, step);
                mHeadJerk = Mathf.Max(mHeadJerk, Mathf.Abs(step - mPrevHeadStep));
                mPrevHeadStep = step;
                mSpeedJump = Mathf.Max(mSpeedJump, Mathf.Abs(speed - mPrevSpeed));
                mHeadRate = Mathf.Max(mHeadRate, step / dt);
                if ((step / dt > 500f || Mathf.Abs(speed - mPrevSpeed) > 1.5f) && ++mSpikes <= 15)
                    Debug.Log($"[TidyHero] Freckles drive spike t={driveT:0.00} dt={dt * 1000f:0.0}ms state={state} heading step {step:0.0} speed {mPrevSpeed:0.00}->{speed:0.00} rig {rig.Speed:0.00} playerMoving={playerMoving} pv={playerVel.magnitude:0.00} dist={FlatDist(f, PlayerFloor):0.00}");
            }
            bool run = rig.Speed > 3.45f;
            if (mValid && run != mPrevRun) mGaitFlips++;
            if (mValid && state != mPrevState) { mStateChanges++; if (state == State.Sitting) mSits++; }
            if (mValid && rig.Galloping != mPrevGallop) mGallopFlips++;
            mPrevGallop = rig.Galloping;
            mPrevRun = run;
            mPrevState = state;
            mPrevHeading = h;
            mPrevFloor = f;
            mPrevSpeed = speed;
            mValid = true;
            mLag = Mathf.Max(mLag, FlatDist(f, PlayerFloor));

            FrecklesCape cape = rig.Cape;
            int n = cape.DebugPointCount;
            if (capeA == null || capeA.Length != n) { capeA = new Vector3[n]; capeB = new Vector3[n]; capeValid = 0; }
            float frameMax = 0f, jerkMax = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 c = cape.DebugPointInBody(i);
                if (capeValid >= 1) frameMax = Mathf.Max(frameMax, (c - capeA[i]).magnitude);
                if (capeValid >= 2) jerkMax = Mathf.Max(jerkMax, (c - 2f * capeA[i] + capeB[i]).magnitude);
                capeB[i] = capeA[i];
                capeA[i] = c;
            }
            if (capeValid >= 1) { mCapeStep = Mathf.Max(mCapeStep, frameMax); mCapeStepSum += frameMax; mCapeFrames++; }
            mCapeJerk = Mathf.Max(mCapeJerk, jerkMax);
            mPen = Mathf.Max(mPen, cape.DebugMaxPenetration());
            capeValid++;
        }

        void DriveFinish()
        {
            driveOn = false;
            driveReversed = false;
            int frames = PerfFrames - mPerfFramesStart;
            DriveReport = $"frames {mFrames}, heading max step {mHeadStep:0.0} deg/frame, heading max jerk {mHeadJerk:0.0} deg/frame, " +
                          $"speed max jump {mSpeedJump:0.00} m/s per frame, gait flips {mGaitFlips} (gallop switches {mGallopFlips}), teleports {Teleports - mTeleports0}, state changes {mStateChanges} (sits {mSits}), " +
                          $"max distance {mLag:0.00} m, cape max point step {mCapeStep * 1000f:0.0} mm/frame (mean max {(mCapeFrames > 0 ? mCapeStepSum / mCapeFrames * 1000f : 0f):0.0}), " +
                          $"cape max point jerk {mCapeJerk * 1000f:0.0} mm, cape max penetration {mPen * 1000f:0.0} mm, heading max rate {mHeadRate:0} deg/s, perf {(frames > 0 ? (PerfMs - mPerfStart) / frames : 0):0.000} ms/frame (cape {(frames > 0 ? FrecklesCape.DebugMs / frames : 0):0.000})";
            Debug.Log($"[TidyHero] Freckles drive {driveTag}: {DriveReport}");
        }
#endif
    }
}
#endif
