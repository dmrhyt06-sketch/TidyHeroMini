using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // His ball, a glowing teal/violet Hero Orb with our hexagon + chevron. B takes it in the hand (a view model that
    // sits inside the player's capsule, like held items). Only with empty hands: carried items always win.
    // LMB (hold to throw harder) or B throws it where you aim; G puts it away.
    // Its flight is a small custom simulation (sphere casts): it bounces on walls and rests on the heap without pushing
    // a single item, and it can't tunnel. If it ends up somewhere he can't reach, it comes back with a poof.
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        public enum BallPhase { Stashed, InHand, Flying, Resting, InMouth, AtFeet }

        const float BallRadius = 0.085f, HandRadius = 0.021f, HandDist = 0.21f, ThrowMin = 7.5f, ThrowMax = 15f, ChargeTime = 0.7f;
        static readonly Vector2 BallViewport = new(0.76f, 0.27f);

        GameObject ballGo;
        Transform ballT;
        TrailRenderer ballTrail;
        Material ballTrailMat;
        BallPhase ballPhase = BallPhase.Stashed;
        Vector3 ballVelocity, ballGoal;
        bool ballHasGoal, charging;
        float ballAir, chargeT, ballGoalAt, nextSparkAt, ballOutside, ballRoomCheckAt;

        public BallPhase CurrentBall => ballPhase;
        public Vector3 BallPosition => ballT ? ballT.position : Vector3.zero;
        public int BallBounces { get; private set; }
        public int BallReturns { get; private set; }
        public int BallLeaks { get; private set; }

        // Layer 2 stays in: the closed doors' blockers live there.
        static int BallMask => ~((1 << ItemPhysics.PlayerLayer) | (1 << 31));
        /// <summary>The hall's dome has no collider: an invisible lid under the top of its walls keeps the orb indoors.</summary>
        const float BallLid = 6.8f;

        void EnsureBall()
        {
            if (ballGo) return;
            ballGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ballGo.name = "Hero Orb";
            Destroy(ballGo.GetComponent<Collider>());
            ballT = ballGo.transform;
            FrecklesModelData data = Resources.Load<FrecklesModelData>(FrecklesModelData.ResourcePath);
            var r = ballGo.GetComponent<MeshRenderer>();
            r.sharedMaterial = data.materials[FrecklesModelData.Orb];
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;

            ballTrailMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Freckles_OrbTrail" };
            ballTrailMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            ballTrailMat.SetFloat("_Surface", 1f);
            ballTrailMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            ballTrailMat.SetFloat("_DstBlend", (float)BlendMode.One);
            ballTrailMat.SetFloat("_ZWrite", 0f);
            ballTrailMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ballTrailMat.renderQueue = 3050;
            ballTrail = ballGo.AddComponent<TrailRenderer>();
            ballTrail.sharedMaterial = ballTrailMat;
            ballTrail.time = 0.32f;
            ballTrail.minVertexDistance = 0.06f;
            ballTrail.widthMultiplier = 0.11f;
            ballTrail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.4f, 1f, 0.95f), 0f), new GradientColorKey(new Color(0.55f, 0.3f, 0.95f), 1f) },
                      new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
            ballTrail.colorGradient = g;
            ballTrail.shadowCastingMode = ShadowCastingMode.Off;
            ballTrail.receiveShadows = false;
            ballTrail.emitting = false;
            ballGo.SetActive(false);
        }

        void SetWorldBall(Vector3 at)
        {
            ballT.SetParent(transform, true);
            ballT.position = at;
            ballT.localScale = Vector3.one * (BallRadius * 2f);
            ballGo.SetActive(true);
        }

        // ---------------- Hand ----------------

        /// <summary>B: the orb comes to the hand. Carried items always win: then it just says so.</summary>
        public bool EquipBall()
        {
            if (!spawned || ballPhase == BallPhase.InHand) return false;
            if (interactor.Held || interactor.CarriedCount > 0)
            {
                if (hud) hud.Toast("Hands full! Put your items away to play ball", 2f, HudController.MessageStyle.Caption);
                return false;
            }
            EnsureBall();
            bool wasOut = ballPhase != BallPhase.Stashed && ballGo.activeSelf;
            if (wasOut) Puff(ballT.position, 8);
            ballTrail.emitting = false;
            ballTrail.Clear();
            ballT.SetParent(cam.transform, false);
            ballT.localScale = Vector3.one * (HandRadius * 2f);
            PoseHandBall();
            ballGo.SetActive(true);
            bool dogHadIt = ballInMouth;
            ballInMouth = false;
            rig.MouthFull = carried.Count > 0;
            ballPhase = BallPhase.InHand;
            charging = false;
            if (dogHadIt || state == State.ChaseBall || state == State.BringBall || state == State.DropBall) EndFetch();
            PlayVoice(squeakClip, 0.3f, 1.3f);
            return true;
        }

        void PoseHandBall()
        {
            float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 dir = new Vector3((BallViewport.x * 2f - 1f) * tanV * cam.aspect, (BallViewport.y * 2f - 1f) * tanV, 1f).normalized;
            float pull = charging ? Mathf.Clamp01(chargeT / ChargeTime) : 0f;
            float bob = Mathf.Sin(Time.unscaledTime * 2.2f) * 0.0022f * TidyHero.Player.Comfort.SwayScale;
            ballT.localPosition = dir * (HandDist - 0.02f * pull) + new Vector3(0.012f * pull, bob - 0.012f * pull, 0f);
            ballT.localRotation = Quaternion.Euler(-12f, Time.unscaledTime * 40f, 0f);
            ballT.localScale = Vector3.one * (HandRadius * 2f * (1f + 0.12f * pull));
        }

        public void PutBallAway()
        {
            if (ballPhase != BallPhase.InHand) return;
            ballPhase = BallPhase.Stashed;
            charging = false;
            ballGo.SetActive(false);
        }

        /// <summary>Throws the orb from the hand along the view; strength 0..1. Tests can call it too.</summary>
        public bool ThrowOrb(float strength = 0.45f)
        {
            if (ballPhase != BallPhase.InHand) return false;
            Transform t = cam.transform;
            Vector3 from = t.position + t.forward * 0.25f - t.up * 0.06f;
            // Starting inside a wall can't happen: pull back to the eye if there's no room.
            if (Physics.SphereCast(t.position, BallRadius, t.forward, out RaycastHit _, 0.3f, BallMask & ~(1 << ItemPhysics.ItemLayer), QueryTriggerInteraction.Ignore))
                from = t.position;
            ballVelocity = (t.forward + Vector3.up * 0.12f).normalized * Mathf.Lerp(ThrowMin, ThrowMax, Mathf.Clamp01(strength));
            SetWorldBall(from);
            ballTrail.Clear();
            ballTrail.emitting = true;
            ballPhase = BallPhase.Flying;
            ballAir = 0f;
            ballOutside = 0f;
            ballWasInside = false;
            charging = false;
            ballHasGoal = false;
            BallBounces = 0;
            ballActive = true;
            modeBeforeFetch = mode;
            DropCarried();
            ClearPath();
            Land();
            Enter(State.ChaseBall);
            PlayVoice(squeakClip, 0.5f, Random.Range(1f, 1.15f));
            Word("ARF!");
            Bark(1f, true);
            Debug.Log($"[TidyHero] Freckles: orb thrown ({ballVelocity.magnitude:0.0} m/s) from {from} eye {t.position}");
            return true;
        }

        // ---------------- Flight of the ball ----------------

        void UpdateBall(float dt)
        {
            if (ballPhase == BallPhase.InHand)
            {
                if (charging) chargeT += Time.unscaledDeltaTime;
                bool control = player.HasControl;
                if (ballGo.activeSelf != control) ballGo.SetActive(control);
                return;
            }
            if (ballPhase != BallPhase.Flying) return;

            ballAir += dt;
            // Sub-steps with a sphere cast against everything solid; loose items are something to land on, never pushed.
            int steps = Mathf.Clamp(Mathf.CeilToInt(ballVelocity.magnitude * dt / (BallRadius * 0.8f)), 1, 8);
            float h = dt / steps;
            for (int s = 0; s < steps; s++)
            {
                ballVelocity += Physics.gravity * h;
                ballVelocity *= 1f - 0.08f * h;
                Vector3 p = ballT.position, before = p;
                float left = ballVelocity.magnitude * h;
                for (int it = 0; it < 3 && left > 1e-4f; it++)
                {
                    Vector3 dir = ballVelocity.normalized;
                    if (!Physics.SphereCast(p, BallRadius * 0.94f, dir, out RaycastHit hit, left + 0.002f, BallMask, QueryTriggerInteraction.Ignore))
                    {
                        p += dir * left;
                        break;
                    }
                    float go = Mathf.Max(0f, hit.distance - 0.002f);
                    p += dir * go;
                    left -= go;
                    bool onItem = hit.collider.gameObject.layer == ItemPhysics.ItemLayer;
                    float into = Vector3.Dot(ballVelocity, hit.normal);
                    if (into < 0f)
                    {
                        Vector3 normal = ballVelocity - hit.normal * into;
                        float bounce = onItem ? 0.34f : 0.62f;
                        if (-into < 1f) bounce = 0f;
                        ballVelocity = normal * (onItem ? 0.8f : 0.9f) - hit.normal * (into * bounce);
                        if (-into > 1.4f)
                        {
                            BallBounces++;
                            PlayVoice(squeakClip, Mathf.Clamp01(-into * 0.05f), Random.Range(1.2f, 1.45f));
                        }
                    }
                    if (hit.normal.y > 0.55f) ballVelocity -= new Vector3(ballVelocity.x, 0f, ballVelocity.z) * Mathf.Min(1f, 2.2f * h);
                    p += hit.normal * 0.006f;
                }
                if (p.y > BallLid)
                {
                    p.y = BallLid;
                    if (ballVelocity.y > 0f) ballVelocity.y *= -0.5f;
                }
                if (p.y < BallRadius)
                {
                    p.y = BallRadius;
                    if (ballVelocity.y < 0f) ballVelocity.y *= -0.45f;
                }
                // A sphere cast misses what it already touches at its start: the center line can never pass through a surface.
                if (Physics.Linecast(before, p, out RaycastHit through, BallMask, QueryTriggerInteraction.Ignore))
                {
                    p = through.point + through.normal * (BallRadius + 0.01f);
                    float back = Vector3.Dot(ballVelocity, through.normal);
                    if (back < 0f) ballVelocity -= through.normal * (back * 1.45f);
                }
                KeepInOpenRooms(ref p);
                // Editor proof: the ball's center never crosses anything solid in one step.
#if UNITY_EDITOR
                if ((p - before).sqrMagnitude > 1e-8f && Physics.Linecast(before, p, out RaycastHit leak, BallMask & ~(1 << ItemPhysics.ItemLayer), QueryTriggerInteraction.Ignore))
                {
                    BallLeaks++;
                    if (BallLeaks <= 6) Debug.LogWarning($"[TidyHero] orb crossed {leak.collider.name} ({leak.collider.GetType().Name}) {before} -> {p}");
                }
#endif
                ballT.position = p;
            }
            float speed = ballVelocity.magnitude;
            ballT.Rotate(Vector3.Cross(Vector3.up, ballVelocity).normalized, speed * dt / BallRadius * Mathf.Rad2Deg, Space.World);

            if (Time.time >= nextSparkAt)
            {
                nextSparkAt = Time.time + 0.045f;
                var ep = new ParticleSystem.EmitParams { position = ballT.position, applyShapeToPosition = true, startColor = Random.value < 0.6f ? new Color(0.45f, 1f, 0.93f) : new Color(0.72f, 0.5f, 1f) };
                puffs.Emit(ep, 1);
            }

            // Left the rooms, fell, or took too long: it comes back by itself.
            if (Time.time >= ballRoomCheckAt)
            {
                ballRoomCheckAt = Time.time + 0.2f;
                Vector3 b = ballT.position;
                bool near = NavMesh.SamplePosition(new Vector3(b.x, Mathf.Min(b.y, floorPos.y + 1f), b.z), out NavMeshHit _, 3f, NavMesh.AllAreas);
                ballOutside = near ? 0f : ballOutside + 0.2f;
            }
            if (ballT.position.y < -1f || ballT.position.y > 12f || ballOutside > 1.5f || ballAir > 11f)
            {
                ReturnBall("lost");
                return;
            }
            // Into a closed room (or anywhere that isn't part of the shift): straight back.
            RoomZone over = tracker ? tracker.RoomAt(ballT.position) : null;
            if (over && (over.RoomId == "briefing" || over.RoomId == "lounge" || over.RoomId == "wc"))
            {
                ReturnBall("closed room");
                return;
            }
            bool slowEnough = speed < 0.32f || (ballAir > 5f && speed < 1.1f);
            if (slowEnough && GroundUnderBall())
            {
                ballVelocity = Vector3.zero;
                ballTrail.emitting = false;
                ballPhase = BallPhase.Resting;
                ballHasGoal = false;
            }
        }

        readonly System.Collections.Generic.List<Bounds> openRooms = new();

        bool InOpenRoom(Vector3 p)
        {
            if (openRooms.Count == 0 && tracker)
                foreach (RoomZone r in tracker.Rooms)
                    if (r && r.RoomId != "briefing" && r.RoomId != "lounge" && r.RoomId != "wc") openRooms.Add(r.Bounds);
            for (int i = 0; i < openRooms.Count; i++)
            {
                Bounds b = openRooms[i];
                const float wall = 0.4f; // room bounds end at the wall's middle: touching a wall is still inside
                if (p.x >= b.min.x - wall && p.x <= b.max.x + wall && p.z >= b.min.z - wall && p.z <= b.max.z + wall) return true;
            }
            return false;
        }

        Vector3 ballLastInside;
        bool ballWasInside;
        public int BallEdgeBounces { get; private set; }

        /// <summary>
        /// The open rooms are the ball's world: whatever else happened in this step, a position outside them is refused
        /// and it bounces back from the last good one (facade gaps, closed doors, the open dome).
        /// </summary>
        void KeepInOpenRooms(ref Vector3 p)
        {
            if (InOpenRoom(p))
            {
                ballLastInside = p;
                ballWasInside = true;
                return;
            }
            if (!ballWasInside) return; // thrown from the elevator: free until it first enters a room
            BallEdgeBounces++;
            Vector3 q = new(ballLastInside.x, p.y, p.z);
            if (InOpenRoom(q)) { p = q; ballVelocity.x *= -0.6f; return; }
            q = new Vector3(p.x, p.y, ballLastInside.z);
            if (InOpenRoom(q)) { p = q; ballVelocity.z *= -0.6f; return; }
            p = ballLastInside;
            ballVelocity.x *= -0.6f;
            ballVelocity.z *= -0.6f;
        }

        bool GroundUnderBall() => ballT.position.y <= BallRadius + 0.03f ||
            Physics.SphereCast(ballT.position + Vector3.up * 0.02f, BallRadius * 0.9f, Vector3.down, out RaycastHit _, 0.06f, BallMask, QueryTriggerInteraction.Ignore);

        /// <summary>Back to the hand (or the pocket, with items in the hands) with a poof.</summary>
        void ReturnBall(string why)
        {
            BallReturns++;
            Debug.Log($"[TidyHero] Freckles: orb came back ({why}) from {(ballT ? ballT.position : Vector3.zero)}");
            if (ballGo && ballGo.activeSelf) Puff(ballT.position, 10);
            if (ballTrail) { ballTrail.emitting = false; ballTrail.Clear(); }
            ballInMouth = false;
            rig.MouthFull = carried.Count > 0;
            ballPhase = BallPhase.Stashed;
            if (ballGo) ballGo.SetActive(false);
            EndFetch();
            if (!interactor.Held && interactor.CarriedCount == 0) EquipBall();
        }

        void EndFetch()
        {
            ballActive = false;
            ClearPath();
            if (state == State.ChaseBall || state == State.BringBall || state == State.DropBall)
            {
                mode = modeBeforeFetch;
                Enter(mode == Mode.Stay ? State.Sitting : mode == Mode.Follow ? State.ToPlayer : State.Waiting);
            }
            SetChip();
        }

        // ---------------- Fetching ----------------

        void UpdateChaseBall(float dt)
        {
            if (!ballActive || !ballGo) { EndFetch(); return; }
            rig.SitTarget = 0f;
            rig.WagTarget = 0.9f;
            rig.PantTarget = 0.25f;
            lookOn = true;
            lookPoint = ballT.position;

            // A floor point he can really walk to, near the ball. Refreshed a few times a second.
            if (Time.time >= ballGoalAt)
            {
                ballGoalAt = Time.time + (ballPhase == BallPhase.Flying ? 0.35f : 0.8f);
                bool settled = ballPhase == BallPhase.Resting;
                if (FloorNear(ballT.position, settled ? 2.4f : 1.2f, out Vector3 floor)) { ballGoal = floor; ballHasGoal = true; }
                else if (settled && FloorNear(ballT.position, 6f, out floor)) { ballGoal = floor; ballHasGoal = true; }
                else if (settled) { ReturnBall("unreachable"); return; }
            }
            if (!ballHasGoal) return;
            if (!MoveTo(ballGoal, UpgradeCatalog.DogRunSpeed, 0.3f, dt)) return;
            if (ballPhase != BallPhase.Resting) return; // there first: waits for it to land

            // Near enough to snap it up; if it's up on something or across a rail it pops over to him.
            Vector3 mouth = rig.MouthPoint;
            if ((ballT.position - mouth).sqrMagnitude > 0.8f * 0.8f)
            {
                Puff(ballT.position, 10);
                Puff(mouth, 8);
                PlayVoice(poofClip, 0.32f, 1.25f);
            }
            ballT.SetParent(transform, true);
            ballT.localScale = Vector3.one * (BallRadius * 2f * 0.44f);
            ballPhase = BallPhase.InMouth;
            ballInMouth = true;
            rig.MouthFull = true;
            rig.JawTarget = 0.92f;
            PlayVoice(squeakClip, 0.5f, Random.Range(1.05f, 1.2f));
            ClearPath();
            Enter(State.BringBall);
        }

        void UpdateBringBall(float dt)
        {
            rig.WagTarget = 1f;
            rig.JawTarget = 0.92f;
            rig.PantTarget = 0f;
            lookOn = true;
            lookPoint = cam.transform.position;
            if (MoveTo(PlayerSpot(), UpgradeCatalog.DogRunSpeed, 0.42f, dt)) Enter(State.DropBall);
        }

        void UpdateDropBall()
        {
            float dt = Time.deltaTime;
            FacePlayer(dt);
            lookOn = true;
            lookPoint = cam.transform.position;
            rig.SitTarget = 1f;
            rig.WagTarget = 1f;
            rig.HappyTarget = stateTime > 0.5f ? 0.8f : 0f;
            rig.JawTarget = stateTime < 0.35f ? 0.92f : 0f;
            if (ballInMouth && stateTime >= 0.35f)
            {
                ballInMouth = false;
                rig.MouthFull = false;
                Vector3 toPlayer = PlayerFloor - floorPos;
                toPlayer.y = 0f;
                Vector3 at = floorPos + toPlayer.normalized * Mathf.Min(0.42f, toPlayer.magnitude * 0.5f) + Vector3.up * BallRadius;
                ballT.localScale = Vector3.one * (BallRadius * 2f);
                ballT.position = at;
                ballPhase = BallPhase.AtFeet;
                PlayVoice(squeakClip, 0.4f, 0.92f);
                Fetches++;
                SpendEnergy(1f);
                Hearts(6);
                Word("ARF!");
                Bark(0.9f, true);
                Debug.Log($"[TidyHero] Freckles: fetch #{Fetches} done");
            }
            if (stateTime is > 0.6f and < 1.2f)
            {
                float k = (stateTime - 0.6f) / 0.6f;
                rig.SitTarget = 0f;
                rig.Hop = Mathf.Sin(k * Mathf.PI) * 0.18f;
                rig.SpinDegrees = k * 360f;
            }
            else { rig.Hop = 0f; rig.SpinDegrees = 0f; }
            if (stateTime < 1.75f) return;

            ballActive = false;
            mode = modeBeforeFetch;
            Enter(mode == Mode.Stay ? State.Sitting : mode == Mode.Follow ? State.Sitting : State.Waiting);
            // Ready for the next throw.
            ballPhase = BallPhase.Stashed;
            Puff(ballT.position, 6);
            ballGo.SetActive(false);
            if (!interactor.Held && interactor.CarriedCount == 0) EquipBall();
        }

        void PoseBall()
        {
            if (!ballGo) return;
            if (ballPhase == BallPhase.InHand) PoseHandBall();
            else if (ballPhase == BallPhase.InMouth) ballT.position = rig.MouthPoint;
        }

        void DestroyBall()
        {
            if (ballGo) Destroy(ballGo);
            if (ballTrailMat) Destroy(ballTrailMat);
        }

        /// <summary>LMB + B + G while the orb is in the hand. True when the input was used.</summary>
        void UpdateBallInput()
        {
            var c = player.Controls;
            if (c.DogBall.WasPressedThisFrame())
            {
                if (ballPhase == BallPhase.InHand) { ThrowOrb(); return; }
                if (ballPhase == BallPhase.Stashed || ballPhase == BallPhase.AtFeet || ballPhase == BallPhase.Resting || ballPhase == BallPhase.Flying) EquipBall();
                return;
            }
            if (ballPhase != BallPhase.InHand) return;
            if (player.CursorLockedFrame == Time.frameCount) return;
            if (c.DropItem.WasPressedThisFrame()) { PutBallAway(); return; }
            // Charge + throw on the grab action's mouse button / trigger (its keyboard key pets him instead).
            bool key = c.Grab.activeControl is UnityEngine.InputSystem.Controls.KeyControl;
            if (c.Grab.WasPressedThisFrame() && !key) { charging = true; chargeT = 0f; }
            if (charging && c.Grab.WasReleasedThisFrame() && !key) ThrowOrb(Mathf.Clamp01(chargeT / ChargeTime));
        }
    }
}
