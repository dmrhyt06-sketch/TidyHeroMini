using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Upgrades.Dog
{
    /// <summary>
    /// Freckles' body: builds the rigid parts from <see cref="FrecklesModelData"/> and poses them procedurally every
    /// frame from a few high-level values (speed, sit, jaw, wag, fly, look target...). No Animator, no clips, no garbage.
    /// Legs are two-bone IK on planned foot paths: in stance a foot moves back at exactly the ground speed, so it stays
    /// planted. Trot = diagonal pairs, run = a bounding gallop. Axes: dog faces +Z; +X rotation tips a part's front down
    /// and swings a hanging leg backward.
    /// </summary>
    public sealed class FrecklesRig
    {
        // ---- Driven by the behaviour ----
        public float Speed;          // ground speed, m/s
        public float SitTarget, BowTarget, JawTarget, WagTarget = 0.2f, HappyTarget, LeanTarget, PantTarget;
        public float FlyTarget, CrouchTarget;
        /// <summary>Lying down (nap): 0..1. Shake: a wet-dog shake of the whole body, 0..1. Tilt: head tilt, -1..1 (sign = side).</summary>
        public float LieTarget, ShakeTarget, TiltTarget;
        /// <summary>Asleep: the lids stay down.</summary>
        public bool EyesShut;
        public float Hop;            // height above the ground, m
        public float SpinDegrees;    // extra yaw (spin of joy)
        public bool HasLook, CapeLowRate;
        /// <summary>Something is in his mouth: no tongue.</summary>
        public bool MouthFull;
        public Vector3 LookAt;

        public Transform Root { get; }
        public Transform Body { get; }
        public Transform Head { get; }
        public Transform Jaw { get; }
        public FrecklesCape Cape { get; }
        public int Triangles { get; }
        /// <summary>Current gaze on the eye surface (tests).</summary>
        public Vector2 GazeL => gazeL;
        public float JawOpen => jawNow;
        public bool TongueVisible => tongue.Visible;
        public FrecklesTongue Tongue => tongue;
        /// <summary>The lower jaw's angle now (tests).</summary>
        public float JawDegrees => jawDegrees;

        readonly Transform earL, earR, eyeL, eyeR, lidL, lidR, tag, t0, t1, t2, mouthOpen;
        readonly Transform[] legs = new Transform[4], paws = new Transform[4];
        readonly Vector3[] legBind = new Vector3[4], footRest = new Vector3[4];
        readonly float[] upperLen = new float[4], lowerLen = new float[4];
        readonly Vector3 bodyBind, jawBind;
        readonly FrecklesTongue tongue;
        readonly Renderer eyeRendererL, eyeRendererR;
        readonly MaterialPropertyBlock eyeBlock = new();
        static readonly int GazeId = Shader.PropertyToID("_Gaze");

        // Smoothed state
        float sit, bow, jaw, wag, happy, lean, pant, fly, crouch, moveAmount, phase, runBlend, lie, shake, tiltNow, sleep;
        float time, blinkAt = 2f, blinkT = 1f, twitchAt = 3f, twitchL, twitchR, sniffAt = 6f, sniff;
        float headYaw, headPitch, earSwing, earVel, tagSwing, tagVel, lastSpeed, accelSmooth, yawRate, lastYaw;
        float tailYaw, tailVel, tailPitch, tailPitchVel, jawNow, jawDegrees, lickAt = 9f, lick;
        float dartAt = 3f;
        Vector2 gazeL, gazeR, gazeDart;
        Vector3 lastRootPos;
        bool hasLast, eyesClosed, mouthWide, galloping;
        /// <summary>Tests: the gait he is in (gallop or trot).</summary>
        public bool Galloping => galloping;
        float capeSkip;

        // Lying pose (nap). Tuned by eye on the model.
        const float LieDrop = 0.2f, LiePitch = 2f, LieFrontUpper = -80f, LieFrontLower = -6f, LieHeadPitch = 14f;
        // Hind legs folded flat beside the belly (thigh forward, hock back along the cushion): the old -62 / 140 pointed the
        // hind paws 12 cm below the belly, through the cushion and the floor (now ~1 cm above the belly line). Tail: laid
        // down behind him and curled to one side, only a slow sway while asleep (it stood straight up before).
        const float LieHindUpper = -100f, LieHindLower = 205f, LieTailDrop = -105f, LieTailCurl = 70f;

        // Leg order: FL, FR, BL, BR.
        static readonly float[] TrotOffset = { 0f, 0.5f, 0.5f, 0f };
        static readonly float[] RunOffset = { 0f, 0.10f, 0.54f, 0.64f };

        public FrecklesRig(FrecklesModelData data, Transform parent)
        {
            var map = new Dictionary<string, Transform>(data.parts.Length);
            var all = new Transform[data.parts.Length];
            int tris = 0;
            for (int i = 0; i < data.parts.Length; i++)
            {
                FrecklesModelData.Part p = data.parts[i];
                var go = new GameObject(p.name);
                Transform t = go.transform;
                t.SetParent(p.parent >= 0 ? all[p.parent] : parent, false);
                t.localPosition = p.parent >= 0 ? p.localPosition : Vector3.zero;
                t.localRotation = p.localRotation;
                all[i] = t;
                map[p.name] = t;
                foreach (FrecklesModelData.Piece piece in p.pieces)
                {
                    var m = new GameObject(piece.mesh.name);
                    m.transform.SetParent(t, false);
                    m.AddComponent<MeshFilter>().sharedMesh = piece.mesh;
                    var r = m.AddComponent<MeshRenderer>();
                    r.sharedMaterial = data.materials[piece.material];
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    bool coat = piece.material <= FrecklesModelData.Spot || piece.material == FrecklesModelData.Collar;
                    r.shadowCastingMode = coat ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    tris += piece.mesh.triangles.Length / 3;
                }
            }
            Root = map["Root"];
            Body = map["Body"];
            Head = map["Head"];
            Jaw = map["Jaw"];
            mouthOpen = map["MouthOpen"];
            mouthOpen.gameObject.SetActive(false);
            jawBind = Jaw.localPosition;
            tag = map["Tag"];
            earL = map["EarL"]; earR = map["EarR"];
            eyeL = map["EyeL"]; eyeR = map["EyeR"];
            eyeRendererL = eyeL.GetComponentInChildren<MeshRenderer>();
            eyeRendererR = eyeR.GetComponentInChildren<MeshRenderer>();
            lidL = map["LidL"]; lidR = map["LidR"];
            lidL.gameObject.SetActive(false);
            lidR.gameObject.SetActive(false);
            t0 = map["Tail0"]; t1 = map["Tail1"]; t2 = map["Tail2"];
            legs[0] = map["LegFL"]; legs[1] = map["LegFR"]; legs[2] = map["LegBL"]; legs[3] = map["LegBR"];
            paws[0] = map["PawFL"]; paws[1] = map["PawFR"]; paws[2] = map["PawBL"]; paws[3] = map["PawBR"];
            bodyBind = Body.localPosition;
            tongue = new FrecklesTongue(map["Tongue"], data);
            for (int i = 0; i < 4; i++)
            {
                legBind[i] = legs[i].localPosition;
                upperLen[i] = paws[i].localPosition.magnitude;
                // The paw's pivot is the wrist/hock; the sole is on the floor right below it in the bind pose.
                Vector3 wrist = bodyBind + legBind[i] + paws[i].localPosition;
                lowerLen[i] = wrist.y;
                footRest[i] = new Vector3(wrist.x, 0f, wrist.z);
            }

            Cape = new FrecklesCape(Body, parent, data);
            Triangles = tris + Cape.Triangles + tongue.Triangles;
        }

        /// <summary>World point between the jaws, where a carried item is gripped.</summary>
        public Vector3 MouthPoint => Vector3.Lerp(LipPoint, Jaw.TransformPoint(new Vector3(0f, 0.013f, 0.115f)), 0.5f);
        /// <summary>The underside of the upper lip: carried items are gripped just below it.</summary>
        public Vector3 LipPoint => Head.TransformPoint(new Vector3(0f, 0.005f, 0.278f));
        /// <summary>Halfway between the upper and the lower jaw.</summary>
        public Quaternion MouthRotation => Quaternion.Slerp(Head.rotation, Jaw.rotation, 0.35f);
        public Vector3 HeadCenter => Head.TransformPoint(new Vector3(0f, 0.115f, 0.085f));
        public Vector3 BackPoint => Body.TransformPoint(new Vector3(0f, 0.20f, -0.09f));
        public Vector3 EyePoint(int side) => (side == 0 ? eyeL : eyeR).TransformPoint(new Vector3(0f, 0f, 0.022f));

        public void SnapCape() => Cape.Reset();

        static float Approach(float v, float target, float rate, float dt) => Mathf.Lerp(v, target, 1f - Mathf.Exp(-rate * dt));

        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        static bool Finite(Vector3 v) => Finite(v.x + v.y + v.z);

        /// <summary>Times the springs went non-finite and were reset to the rest pose (tests).</summary>
        public int NonFiniteResets { get; private set; }

        /// <summary>
        /// One sum over every spring and input: a NaN/Infinity anywhere makes it non-finite. Assigning a NaN rotation is refused by
        /// Unity with an error every frame and a NaN spring never recovers by itself, so one bad frame used to spam errors for good.
        /// </summary>
        bool StateFinite() =>
            Finite(sit + bow + jaw + wag + happy + lean + pant + fly + crouch + moveAmount + phase + runBlend + lie + shake + tiltNow + sleep
                   + time + headYaw + headPitch + earSwing + earVel + tagSwing + tagVel + lastSpeed + accelSmooth + yawRate + lastYaw
                   + tailYaw + tailVel + tailPitch + tailPitchVel + jawNow + jawDegrees + lick + gazeL.x + gazeL.y + gazeR.x + gazeR.y
                   + gazeDart.x + gazeDart.y + Speed + Hop + SpinDegrees + SitTarget + BowTarget + JawTarget + WagTarget + HappyTarget
                   + LeanTarget + PantTarget + FlyTarget + CrouchTarget + LieTarget + ShakeTarget + TiltTarget)
            && Finite(Root.position) && Finite(lastRootPos);

        /// <summary>Back to the rest pose: every spring and input at rest, no history (velocity, yaw rate), cape snapped.</summary>
        public void ResetPose()
        {
            sit = bow = jaw = wag = happy = lean = pant = fly = crouch = moveAmount = phase = runBlend = lie = shake = tiltNow = sleep = 0f;
            headYaw = headPitch = earSwing = earVel = tagSwing = tagVel = lastSpeed = accelSmooth = yawRate = lastYaw = 0f;
            tailYaw = tailVel = tailPitch = tailPitchVel = jawNow = jawDegrees = lick = 0f;
            gazeL = gazeR = gazeDart = Vector2.zero;
            if (!Finite(time)) time = 0f;
            Speed = Hop = SpinDegrees = 0f;
            SitTarget = BowTarget = JawTarget = WagTarget = HappyTarget = LeanTarget = PantTarget = FlyTarget = CrouchTarget = 0f;
            LieTarget = ShakeTarget = TiltTarget = 0f;
            HasLook = false;
            hasLast = false;
            galloping = false;
            lastRootPos = Root.position;
            Cape.Reset();
        }

        public void Tick(float dt)
        {
            if (dt <= 0f || !Finite(dt)) return;
            if (HasLook && !Finite(LookAt)) HasLook = false; // a bad look point only drops the look
            if (!StateFinite())
            {
                NonFiniteResets++;
                if (NonFiniteResets == 1) // one warning, never a spam
                    Debug.LogWarning($"[TidyHero] Freckles rig: non-finite pose state, springs reset to the rest pose (#{NonFiniteResets})");
                ResetPose();
                if (!Finite(Root.position)) return; // the dog snaps his position back first (FrecklesDog.GuardFinite)
            }
            time += dt;
            sit = Approach(sit, SitTarget, 9f, dt);
            bow = Approach(bow, BowTarget, 11f, dt);
            jaw = Approach(jaw, JawTarget, 11f, dt); // a short ease on pickup and release
            wag = Approach(wag, WagTarget, 7f, dt);
            happy = Approach(happy, HappyTarget, 8f, dt);
            lean = Approach(lean, LeanTarget, 6f, dt);
            pant = Approach(pant, PantTarget, 4f, dt);
            fly = Approach(fly, FlyTarget, 8f, dt);
            crouch = Approach(crouch, CrouchTarget, 18f, dt);
            lie = Approach(lie, LieTarget, 3.2f, dt);        // settles down slowly, like a real flop
            shake = Approach(shake, ShakeTarget, 14f, dt);
            tiltNow = Approach(tiltNow, TiltTarget, 7f, dt);
            sleep = Approach(sleep, EyesShut ? 1f : 0f, 2.5f, dt);
            moveAmount = Approach(moveAmount, Mathf.Clamp01(Speed / 0.6f), 12f, dt);
            // Gait with hysteresis: trot below 3.0 m/s, gallop above 3.7, and in between whichever he is in. The old
            // InverseLerp(2.9, 4.0) left him half trot / half gallop (mixed leg phases) at a walking player's 3.2 m/s.
            if (Speed > 3.7f) galloping = true;
            else if (Speed < 3.0f) galloping = false;
            runBlend = Approach(runBlend, galloping ? 1f : 0f, 5f, dt);

            float accel = Mathf.Clamp((Speed - lastSpeed) / Mathf.Max(dt, 0.008f), -25f, 25f);
            lastSpeed = Speed;
            accelSmooth = Approach(accelSmooth, accel, 9f, dt);
            float yawNow = Root.eulerAngles.y;
            float yawDelta = hasLast ? Mathf.DeltaAngle(lastYaw, yawNow) : 0f;
            lastYaw = yawNow;
            yawRate = Approach(yawRate, Mathf.Clamp(yawDelta / Mathf.Max(dt, 0.008f), -420f, 420f), 10f, dt);

            // Cadence from the ground speed so that stance feet don't slide (speed = stride x frequency / duty).
            float duty = Mathf.Lerp(0.56f, 0.34f, runBlend);
            float stride = Mathf.Lerp(Mathf.Lerp(0.26f, 0.46f, Mathf.InverseLerp(0.8f, 3.7f, Speed)), 0.74f, runBlend);
            float freq = Speed * duty / Mathf.Max(0.05f, stride);
            phase = Mathf.Repeat(phase + freq * dt, 1f);
            float tau = phase * Mathf.PI * 2f;

            PoseBody(tau);
            PoseLegs(duty, stride);
            PoseHead(dt, tau);
            PoseFace(dt);
            PoseTail(dt, tau, accel);
            PoseDangly(dt, accel);

            lastRootPos = Root.position;
            hasLast = true;
            capeSkip += dt;
            if (!CapeLowRate || capeSkip >= 0.05f) // far from the player the cloth runs at 20 Hz
            {
                Cape.Tick(capeSkip, moveAmount * (1f - fly), runBlend, fly);
                capeSkip = 0f;
            }
        }

        float bodyPitchWalk;

        void PoseBody(float tau)
        {
            float walk = moveAmount * (1f - fly);
            float breathe = Mathf.Sin(time * (2.1f + pant * 7f)) * (0.0035f + pant * 0.003f);
            // Trot: two small bounces per cycle. Gallop: one big rock over the shoulders and hips.
            float trotBob = Mathf.Sin(tau * 2f + 0.6f) * 0.012f;
            float runBob = Mathf.Sin(tau - 0.5f) * 0.030f;
            float bob = Mathf.Lerp(trotBob, runBob, runBlend) * walk;
            bodyPitchWalk = (Mathf.Sin(tau + 0.9f) * 10f * runBlend + Mathf.Sin(tau * 2f) * 1.3f * (1f - runBlend)) * walk;

            float lean0 = Mathf.Clamp(accelSmooth * 1.5f, -9f, 9f) * (1f - fly);     // leans into a start, sits back into a stop
            float bank = Mathf.Clamp(-yawRate * 0.028f, -9f, 9f);
            float roll = Mathf.Sin(tau) * 2.4f * walk * (1f - runBlend) + bank;
            float flyPitch = -7f + Mathf.Sin(time * 2.6f) * 2f;
            float pitch = Mathf.Lerp(bodyPitchWalk + lean0 - 30f * sit + 13f * bow + Mathf.Sin(time * 2.1f) * 0.5f, flyPitch, fly);
            float y = bob + breathe - 0.062f * sit - 0.05f * bow - 0.012f * walk - 0.075f * crouch + Mathf.Sin(time * 3.1f) * 0.018f * fly;
            // Lying down: level and low, with a slow sleepy breath; shaking: a quick roll back and forth.
            pitch = Mathf.Lerp(pitch, LiePitch, lie);
            y = Mathf.Lerp(y, -LieDrop + Mathf.Sin(time * 1.6f) * 0.006f, lie);
            roll += Mathf.Sin(time * 34f) * 17f * shake;
            Body.localPosition = bodyBind + new Vector3(0f, y, 0.012f * sit - 0.022f * lean);
            Body.localRotation = Quaternion.Euler(pitch, Mathf.Clamp(yawRate * 0.02f, -6f, 6f), roll + 3f * lean);
        }

        void PoseLegs(float duty, float stride)
        {
            float ikWeight = 1f - Mathf.Max(Mathf.Max(sit, bow), Mathf.Max(fly, lie));
            float walk = moveAmount;
            float lift = Mathf.Lerp(0.052f, 0.10f, runBlend);
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float lp = Mathf.Repeat(phase + Mathf.Lerp(TrotOffset[i], RunOffset[i], runBlend), 1f);
                float z, y = 0f;
                if (lp < duty)
                {
                    z = stride * 0.5f * (1f - 2f * lp / duty); // planted: back at exactly the ground speed
                }
                else
                {
                    float s = (lp - duty) / (1f - duty);
                    float e = s * s * (3f - 2f * s);
                    z = stride * (e - 0.5f);
                    y = lift * Mathf.Sin(s * Mathf.PI);
                }
                // Shoulders and hips swing with the leg.
                float shoulder = Mathf.Clamp(z / Mathf.Max(0.1f, stride), -0.5f, 0.5f) * (front ? 0.035f : 0.028f) * walk * (1f - fly);
                legs[i].localPosition = legBind[i] + new Vector3(0f, -Mathf.Abs(shoulder) * 0.2f, shoulder);

                // Foot target in Root space, then into the leg's parent (the body) space.
                Vector3 foot = footRest[i] + new Vector3(0f, y * walk, z * walk);
                Vector3 inBody = Body.InverseTransformPoint(Root.TransformPoint(foot)) - legs[i].localPosition;
                float dy = inBody.y, dz = inBody.z;
                float l1 = upperLen[i], l2 = lowerLen[i];
                float a = Mathf.Clamp(Mathf.Sqrt(dy * dy + dz * dz), Mathf.Abs(l1 - l2) + 0.015f, l1 + l2 - 0.002f);
                float aim = Mathf.Atan2(-dz, -dy) * Mathf.Rad2Deg;
                float alpha = Mathf.Acos(Mathf.Clamp((l1 * l1 + a * a - l2 * l2) / (2f * l1 * a), -1f, 1f)) * Mathf.Rad2Deg;
                float gamma = Mathf.Acos(Mathf.Clamp((l2 * l2 + a * a - l1 * l1) / (2f * l2 * a), -1f, 1f)) * Mathf.Rad2Deg;
                // Front: the elbow stays behind and the wrist folds back. Hind: the knee forward, the hock back.
                float ikUpper = aim - alpha, ikLower = alpha + gamma;

                float poseUpper, poseLower;
                if (front)
                {
                    poseUpper = 26f * sit - 13f * bow;
                    poseLower = -4f * bow;
                    poseUpper = Mathf.Lerp(poseUpper, -72f + Mathf.Sin(time * 3.1f + i) * 3f, fly); // reaching forward
                    poseLower = Mathf.Lerp(poseLower, -8f, fly);
                }
                else
                {
                    poseUpper = -34f * sit - 13f * bow;
                    poseLower = 96f * sit;
                    poseUpper = Mathf.Lerp(poseUpper, 66f + Mathf.Sin(time * 3.1f + i) * 3f, fly);    // streaming back
                    poseLower = Mathf.Lerp(poseLower, 14f, fly);
                }
                // Lying like a sphinx: forelegs out in front, hind legs tucked under.
                poseUpper = Mathf.Lerp(poseUpper, front ? LieFrontUpper : LieHindUpper, lie);
                poseLower = Mathf.Lerp(poseLower, front ? LieFrontLower : LieHindLower, lie);
                float upper = Mathf.LerpAngle(poseUpper, ikUpper, ikWeight);
                float lower = Mathf.LerpAngle(poseLower, ikLower, ikWeight);
                float splay = (i % 2 == 0 ? -1f : 1f) * (front ? 1.5f : 5f) * sit;
                legs[i].localRotation = Quaternion.Euler(upper, 0f, splay);
                paws[i].localRotation = Quaternion.Euler(lower, 0f, 0f);
            }
        }

        void PoseHead(float dt, float tau)
        {
            float yaw = 0f, look = 0f;
            if (HasLook)
            {
                Vector3 to = Body.InverseTransformPoint(LookAt) - Head.localPosition - new Vector3(0f, 0.11f, 0.08f);
                yaw = Mathf.Clamp(Mathf.Atan2(to.x, Mathf.Max(0.02f, to.z)) * Mathf.Rad2Deg * 0.7f, -40f, 40f); // the eyes do the rest
                if (to.z < 0f && Mathf.Abs(to.x) < Mathf.Abs(to.z) * 0.35f) yaw = 0f; // right behind him: don't snap
                look = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg * 0.65f, -16f, 22f);
            }
            headYaw = Approach(headYaw, yaw + Mathf.Clamp(yawRate * 0.075f, -20f, 20f), 5f, dt); // the head leads a turn
            headPitch = Approach(headPitch, look, 5f, dt);
            // Counter-bob: the head stays level while the body rocks.
            float counter = -bodyPitchWalk * 0.75f + moveAmount * Mathf.Sin(phase * Mathf.PI * 4f) * 1.2f * (1f - runBlend);
            float sniffNod = sniff > 0f ? Mathf.Sin(time * 26f) * 2.4f * sniff : 0f;
            float pitch = headPitch + 25f * sit - 2f + 34f * bow + counter + sniffNod - 4f * fly + LieHeadPitch * lie * sleep;
            float tilt = 13f * lean + Mathf.Sin(time * 1.1f) * 1.4f * (1f - moveAmount) + 5f * happy * Mathf.Sin(time * 5f)
                         + 24f * tiltNow + Mathf.Sin(time * 34f + 0.7f) * 24f * shake;
            Head.localRotation = Quaternion.Euler(pitch, headYaw * (1f - 0.6f * sleep), tilt);
        }

        void PoseFace(float dt)
        {
            if (time >= blinkAt)
            {
                blinkT = 0f;
                blinkAt = time + Random.Range(2.2f, 5.5f);
                if (Random.value < 0.18f) blinkAt = time + 0.26f; // sometimes a double blink
            }
            blinkT += dt / 0.15f;
            float blink = blinkT < 1f ? Mathf.Sin(blinkT * Mathf.PI) : 0f;
            // Closed = a lid with a happy upward arc ("^ ^"), never a half-shut eye.
            bool closed = blink > 0.45f || happy > 0.5f || EyesShut;
            if (closed != eyesClosed)
            {
                eyesClosed = closed;
                eyeL.gameObject.SetActive(!closed);
                eyeR.gameObject.SetActive(!closed);
                lidL.gameObject.SetActive(closed);
                lidR.gameObject.SetActive(closed);
            }
            UpdateGaze(dt);

            // Mouth: closed by default. Open to carry, to pant, or for a quick lick now and then.
            if (time >= lickAt)
            {
                lick = 1f;
                lickAt = time + Random.Range(9f, 20f);
            }
            lick = Mathf.MoveTowards(lick, 0f, dt / 0.75f);
            float lickShape = lick > 0f ? Mathf.Sin((1f - lick) * Mathf.PI) : 0f;
            if (MouthFull) lickShape = 0f;
            float pantJaw = pant > 0.04f && !MouthFull ? pant * (0.62f + 0.16f * Mathf.Sin(time * 11f)) : 0f;
            float smileJaw = MouthFull ? 0f : 0.6f * happy; // a happy face opens into a smile
            float idleOpen = Mathf.Max(Mathf.Max(pantJaw, smileJaw), lickShape * 0.62f);
            jawNow = Mathf.Max(jaw, idleOpen);
            // Carrying and barking drop the whole jaw; a pant, a smile or a lick only opens it part of the way.
            jawDegrees = Mathf.Max(44f * jaw, 30f * idleOpen);
            Jaw.localRotation = Quaternion.Euler(jawDegrees, 0f, 0f);
            Jaw.localPosition = jawBind + new Vector3(0f, -0.020f * jaw, 0.004f * jaw);
            bool wide = jawDegrees > 2.5f;
            if (wide != mouthWide)
            {
                mouthWide = wide;
                mouthOpen.gameObject.SetActive(wide);
            }
            if (wide) mouthOpen.localScale = new Vector3(1f, Mathf.Lerp(0.35f, 1.25f, Mathf.InverseLerp(0f, 44f, jawDegrees)), 1f);
            tongue.Tick(dt, jawDegrees, Mathf.Clamp01(pant * 1.5f), lickShape, pant, fly, yawRate, MouthFull);

            if (time >= sniffAt)
            {
                sniff = 1f;
                sniffAt = time + Random.Range(5f, 11f);
            }
            sniff = Mathf.MoveTowards(sniff, 0f, dt * 2.6f);
        }

        void UpdateGaze(float dt)
        {
            // Pupils look at the target within what the eye allows; little idle darts when nothing holds his attention.
            Vector2 wantL, wantR;
            if (HasLook)
            {
                wantL = GazeFor(eyeL);
                wantR = GazeFor(eyeR);
            }
            else
            {
                if (time >= dartAt)
                {
                    dartAt = time + Random.Range(0.8f, 2.6f);
                    gazeDart = new Vector2(Random.Range(-0.14f, 0.14f), Random.Range(-0.06f, 0.08f));
                }
                wantL = wantR = gazeDart;
            }
            gazeL = Vector2.Lerp(gazeL, wantL, 1f - Mathf.Exp(-22f * dt)); // eyes are quicker than the head
            gazeR = Vector2.Lerp(gazeR, wantR, 1f - Mathf.Exp(-22f * dt));
            if (eyesClosed) return;
            eyeBlock.SetVector(GazeId, gazeL);
            eyeRendererL.SetPropertyBlock(eyeBlock);
            eyeBlock.SetVector(GazeId, gazeR);
            eyeRendererR.SetPropertyBlock(eyeBlock);
        }

        Vector2 GazeFor(Transform eye)
        {
            Vector3 d = eye.InverseTransformPoint(LookAt);
            if (d.z < 0.02f) d.z = 0.02f;
            float x = Mathf.Atan2(d.x, d.z) / (38f * Mathf.Deg2Rad);
            float y = Mathf.Atan2(d.y, d.z) / (38f * Mathf.Deg2Rad);
            var g = new Vector2(x, y) * 0.30f;
            return g.sqrMagnitude > 0.1024f ? g.normalized * 0.32f : g;
        }

        void PoseTail(float dt, float tau, float accel)
        {
            // A spring lagging behind turns and starts, on top of the wag.
            float kick = -yawRate * 0.42f;
            float pitchKick = accel * 3f + Mathf.Sin(tau * 2f) * 34f * moveAmount;
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.012f), 1, 8);
            float h = Mathf.Min(dt, 0.1f) / steps;
            for (int i = 0; i < steps; i++)
            {
                tailVel += (kick - tailYaw * 70f - tailVel * 9f) * h;
                tailYaw += tailVel * h;
                tailPitchVel += (pitchKick - tailPitch * 80f - tailPitchVel * 10f) * h;
                tailPitch += tailPitchVel * h;
            }
            tailYaw = Mathf.Clamp(tailYaw, -40f, 40f);
            tailPitch = Mathf.Clamp(tailPitch, -25f, 25f);

            float speedWag = Mathf.Lerp(7f, 15f, wag);
            float calm = (1f - fly * 0.8f) * (1f - 0.75f * lie * sleep); // asleep: a slow sway, no wagging
            float w = Mathf.Sin(time * speedWag) * (8f + 42f * wag) * calm;
            float w2 = Mathf.Sin(time * speedWag - 0.8f) * (6f + 36f * wag) * calm;
            float w3 = Mathf.Sin(time * speedWag - 1.6f) * (5f + 30f * wag) * calm;
            float lift = -6f * wag + 35f * sit + 20f * moveAmount * runBlend + tailPitch + 52f * fly + LieTailDrop * lie;
            float curl = LieTailCurl * lie; // lying: the tail wraps round beside him on the cushion
            t0.localRotation = Quaternion.Euler(lift, w * 0.65f + tailYaw * 0.5f + curl * 0.4f, 0f);
            t1.localRotation = Quaternion.Euler(lift * 0.3f + tailPitch * 0.3f, w2 * 0.7f + tailYaw * 0.7f + curl, 0f);
            t2.localRotation = Quaternion.Euler(lift * 0.2f + tailPitch * 0.5f, w3 * 0.8f + tailYaw + curl, 0f);
        }

        void PoseDangly(float dt, float accel)
        {
            // Ears: a loose spring pushed by bounce and acceleration; they lift a bit when he's excited.
            // Springs are stepped at a fixed small dt: a long frame (load, hitch) can never blow them up.
            float cadence = Mathf.Lerp(Mathf.Sin(phase * Mathf.PI * 4f), Mathf.Sin(phase * Mathf.PI * 2f), runBlend);
            float push = cadence * Mathf.Lerp(260f, 420f, runBlend) * moveAmount + accel * 16f + yawRate * 0.25f;
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.012f), 1, 8);
            float h = Mathf.Min(dt, 0.1f) / steps;
            for (int i = 0; i < steps; i++)
            {
                earVel += (push - earSwing * 130f - earVel * 13f) * h;
                earSwing += earVel * h;
                tagVel += (-accel * 12f - tagSwing * 90f - tagVel * 7f) * h;
                tagSwing += tagVel * h;
            }
            earSwing = Mathf.Clamp(earSwing, -60f, 60f);
            tagSwing = Mathf.Clamp(tagSwing, -60f, 60f);
            if (time >= twitchAt)
            {
                if (Random.value < 0.5f) twitchL = 1f; else twitchR = 1f;
                twitchAt = time + Random.Range(2.4f, 7f);
            }
            twitchL = Mathf.MoveTowards(twitchL, 0f, dt * 4.5f);
            twitchR = Mathf.MoveTowards(twitchR, 0f, dt * 4.5f);

            float lift = 5f * moveAmount + 16f * runBlend * moveAmount + 7f * happy - 6f * lean + 34f * fly;
            float flapL = Mathf.Clamp(lift + earSwing + Mathf.Sin(twitchL * Mathf.PI * 3f) * 13f * twitchL, -14f, 78f);
            float flapR = Mathf.Clamp(lift - earSwing * 0.85f + Mathf.Sin(twitchR * Mathf.PI * 3f) * 13f * twitchR, -14f, 78f);
            float back = moveAmount * 14f + 46f * fly;
            earL.localRotation = Quaternion.Euler(back, 0f, flapL);
            earR.localRotation = Quaternion.Euler(back, 0f, -flapR);

            // The tag swings on its ring.
            tag.localRotation = Quaternion.Euler(Mathf.Clamp(tagSwing, -38f, 38f) + 28f * sit - 12f * bow, 0f, 0f);
        }
    }
}
