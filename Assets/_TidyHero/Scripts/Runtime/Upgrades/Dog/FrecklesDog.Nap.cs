using TidyHero.Tidy;
using UnityEngine;
using UnityEngine.AI;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // Naps happen only in his bed (owner: "he sleeps in his bed and nowhere else"): out of energy he walks there
    // (Energy.cs starts it), turns once on the cushion, flops down and sleeps with comic "Z"s rising until he is full.
    // Then he wakes, stretches and shakes off the dust in a puff. Calling, petting or a thrown orb wake him early.
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        enum NapPhase { Walk, Circle, Settle, Sleep, Stretch, Shake, StepOut }

        /// <summary>Root shift back from the bed centre when lying, so nose-to-tail is centred (his lying body reaches ~0.08 m further forward than back).</summary>
        const float LieCentreOffset = 0.08f;

        int bedLeg;              // walk to the bed: 0 = round the front corner, 1 = to the doorstep, 2 = stepping in
        Vector3 bedCorner, bedDoor, lieFrom;

        /// <summary>
        /// A slow straight step (in or out of the bed) on the navmesh under it: no path search (the bed has no collider and its
        /// navmesh is one flat piece), turning toward the goal first. True on arrival.
        /// </summary>
        bool StepInto(Vector3 goal, float dt)
        {
            Vector3 to = goal - floorPos;
            to.y = 0f;
            float d = to.magnitude;
            if (d < 0.03f) return true;
            float wanted = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float diff = Mathf.DeltaAngle(heading, wanted);
            heading = Mathf.MoveTowardsAngle(heading, wanted, 300f * dt);
            float v = BreakWalk * Mathf.Lerp(1f, 0.15f, Mathf.InverseLerp(20f, 90f, Mathf.Abs(diff))) * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(d / 0.4f));
            floorPos += to / d * Mathf.Min(d, v * dt);
            rig.Speed = v;
            moving = true;
            StepSound(v, dt);
            return false;
        }

        public int Naps { get; private set; }
        /// <summary>Tests (Editor): frames of a bed rest in which his feet were over the bolster ring.</summary>
        public int BedRimFrames { get; private set; }
        public int Shakes { get; private set; }
        public string NapPhaseName => state == State.Nap ? napPhase.ToString() : "-";

        NapPhase napPhase;
        Vector3 napSpot;
        float napPhaseT, napSleepFor, nextZAt, napCircleFrom, napCircleSpan = 360f;

        ParticleSystem zs;
        Material zMat;
        Texture2D zTex;

        /// <summary>Tests / F9: send him to bed now (empties his energy first, so he sleeps a full rest).</summary>
        public bool ForceNap()
        {
            if (!CanStartFun) return false;
            energy = 0f;
            return StartBedRest();
        }

        // ---------------- The nap ----------------

        void UpdateNap(float dt)
        {
            if (funReturn == State.Break) breakLeft -= dt;
            // Called away from a break, or the player he dozed beside walked off: up he gets.
            bool leave = funReturn == State.Break ? mode != Mode.Work : mode == Mode.Follow && !NearPlayer(3.5f);
            if (leave && napPhase < NapPhase.Stretch)
            {
                WakeUp();
                if (state != State.Nap) return;
            }
            napPhaseT += dt;
#if UNITY_EDITOR
            // Test proof: his legs (root and 0.3 m ahead / behind) never stand on the bolster on the way in, turning or out.
            if (bedRest && FrecklesBed.Instance)
            {
                Vector3 f = Quaternion.Euler(0f, heading, 0f) * Vector3.forward * 0.3f;
                FrecklesBed b = FrecklesBed.Instance;
                if (b.OverRim(floorPos) || b.OverRim(floorPos + f) || b.OverRim(floorPos - f)) BedRimFrames++;
            }
#endif
            switch (napPhase)
            {
                case NapPhase.Walk:
                {
                    rig.SitTarget = 0f;
                    rig.WagTarget = 0.35f;
                    lookOn = false;
                    FrecklesBed bed = FrecklesBed.Instance;
                    bool timeout = napPhaseT > (bedRest ? 60f : 12f);
                    if (bedRest && bed && !timeout && bedLeg < 2)
                    {
                        // To his bed (out of energy) at a tired trot: round the front corner if he comes from the side,
                        // lined up in front of the dip, then he steps in (never over the bolster).
                        Vector3 leg = bedLeg == 0 ? bedCorner : bedDoor;
                        if (MoveTo(leg, BreakTrot, 0.22f, dt)) { bedLeg++; ClearPath(); }
                        break;
                    }
                    // In until his body's middle (not his root, which sits LieCentreOffset behind it) is over the cushion's middle.
                    bool arrived = bedRest && bed ? StepInto(bed.RestPoint + bed.OutDir * LieCentreOffset, dt) : MoveTo(napSpot, BreakWalk, 0.25f, dt);
                    if (arrived || timeout)
                    {
                        napPhase = NapPhase.Circle;
                        napPhaseT = 0f;
                        napCircleFrom = heading;
                        // In his bed he ends the turn looking out over the dipped front.
                        napCircleSpan = bedRest && bed ? 360f + Mathf.DeltaAngle(heading, bed.FacingOut) : 360f;
                        rig.BowTarget = 0.3f; // nose down, the way dogs check their spot
                    }
                    break;
                }

                case NapPhase.Circle:
                {
                    // One turn on the spot (the middle of the cushion: the turn stays inside the bolster), then he flops down.
                    rig.Speed = 0.9f;
                    moving = true;
                    float turnTime = Mathf.Clamp(1.3f * Mathf.Abs(napCircleSpan) / 360f, 1.3f, 2f);
                    heading = napCircleFrom + Mathf.SmoothStep(0f, napCircleSpan, napPhaseT / turnTime);
                    if (napPhaseT >= turnTime) heading = napCircleFrom + napCircleSpan;
                    if (bedRest && FrecklesBed.Instance)
                    {
                        // He turns about the middle of his body, held over the middle of the cushion: nose and tail sweep the
                        // smallest circle, his feet stay well inside the bolster. Ends exactly on the lying spot.
                        Vector3 c = FrecklesBed.Instance.RestPoint - Quaternion.Euler(0f, heading, 0f) * Vector3.forward * LieCentreOffset;
                        floorPos = Vector3.Lerp(floorPos, new Vector3(c.x, floorPos.y, c.z), napPhaseT >= turnTime ? 1f : 1f - Mathf.Exp(-14f * dt));
                    }
                    if (napPhaseT < turnTime) break;
                    lieFrom = floorPos;
                    rig.BowTarget = 0f;
                    rig.LieTarget = 1f;
                    napPhase = NapPhase.Settle;
                    napPhaseT = 0f;
                    PlayVoice(pantClip, 0.22f, 0.8f); // a big sigh
                    break;
                }

                case NapPhase.Settle:
                    // In the bed: as he flops he shifts back a little, so his whole lying body (nose to tail) is centred.
                    if (bedRest && FrecklesBed.Instance)
                    {
                        FrecklesBed b = FrecklesBed.Instance;
                        Vector3 lie = b.RestPoint - b.OutDir * LieCentreOffset;
                        floorPos = Vector3.Lerp(lieFrom, new Vector3(lie.x, lieFrom.y, lie.z), Mathf.SmoothStep(0f, 1f, napPhaseT / 0.9f));
                    }
                    rig.LieTarget = 1f;
                    rig.WagTarget = 0.15f;
                    lookOn = NearPlayer(6f);
                    if (lookOn) lookPoint = cam.transform.position;
                    if (napPhaseT < 1.4f) break;
                    rig.EyesShut = true;
                    lookOn = false;
                    napPhase = NapPhase.Sleep;
                    napPhaseT = 0f;
                    nextZAt = 0.6f;
                    SetChip();
                    break;

                case NapPhase.Sleep:
                    RefillWhileSleeping(dt);
                    if (state != State.Nap || napPhase != NapPhase.Sleep) break;
                    rig.LieTarget = 1f;
                    rig.EyesShut = true;
                    rig.WagTarget = 0f;
                    lookOn = false;
                    if (napPhaseT >= nextZAt)
                    {
                        nextZAt = napPhaseT + Random.Range(1.1f, 1.6f);
                        EmitZ();
                    }
                    if (napPhaseT > napSleepFor || (funReturn == State.Break && breakLeft <= 3f && napPhaseT > 6f)) WakeUp();
                    break;

                case NapPhase.Stretch:
                    // Up, a long play-bow stretch with a yawn.
                    rig.LieTarget = 0f;
                    rig.EyesShut = false;
                    rig.BowTarget = napPhaseT > 0.4f && napPhaseT < 1.5f ? 1f : 0f;
                    rig.JawTarget = napPhaseT > 0.55f && napPhaseT < 1.3f ? 0.9f : 0f;
                    if (napPhaseT < 1.7f) break;
                    rig.BowTarget = 0f;
                    rig.JawTarget = 0f;
                    napPhase = NapPhase.Shake;
                    napPhaseT = 0f;
                    Shakes++;
                    Word("SHAKE-SHAKE!");
                    PlayVoice(whooshClip, 0.25f, 1.6f);
                    break;

                case NapPhase.Shake:
                    rig.ShakeTarget = napPhaseT < 0.85f ? 1f : 0f;
                    if (napPhaseT < 0.85f && Mathf.Repeat(napPhaseT, 0.16f) < dt) ShakeDust();
                    if (napPhaseT < 1.15f) break;
                    rig.ShakeTarget = 0f;
                    // Out of his bed the way he came in, over the dip (not through the bolster), then back to it.
                    if (bedRest && FrecklesBed.Instance && FrecklesBed.Instance.Contains(floorPos))
                    {
                        napPhase = NapPhase.StepOut;
                        napPhaseT = 0f;
                        ClearPath();
                        break;
                    }
                    BackFromFun();
                    break;

                case NapPhase.StepOut:
                    rig.WagTarget = 0.6f;
                    if (!FrecklesBed.Instance || StepInto(FrecklesBed.Instance.Doorstep, dt) || napPhaseT > 3f) BackFromFun();
                    break;
            }
        }

        /// <summary>Wakes him from the nap: stretch, then the shake.</summary>
        void WakeUp()
        {
            if (state != State.Nap) return;
            if (napPhase == NapPhase.Walk || napPhase == NapPhase.Circle || napPhase == NapPhase.StepOut) { rig.BowTarget = 0f; BackFromFun(); return; }
            if (napPhase >= NapPhase.Stretch) return;
            rig.EyesShut = false;
            napPhase = NapPhase.Stretch;
            napPhaseT = 0f;
            Bark(0.35f);
        }

        /// <summary>Tests: wake him now.</summary>
        public void ForceWake() => WakeUp();

        /// <summary>A puff of dust off his coat (the color of the dust motes in the air).</summary>
        void ShakeDust()
        {
            if (!puffs) return;
            Vector3 c = rig.Body.position + Vector3.up * 0.05f;
            var p = new ParticleSystem.EmitParams { position = c, applyShapeToPosition = true, startColor = new Color(0.93f, 0.86f, 0.72f, 0.75f), startSize = 0.11f };
            puffs.Emit(p, 5);
        }

        // ---------------- Z bubbles ----------------

        void BuildZs()
        {
            if (!heartMat) return;
            zTex = ZTexture();
            zMat = new Material(heartMat) { name = "Freckles_Zs" };
            zMat.SetTexture("_BaseMap", zTex);
            zs = MakeSystem("Zs", zMat, 2.2f, 2.6f, 0f, 0f, 0.13f, 0.19f, -0.015f);
            ParticleSystem.MainModule main = zs.main;
            main.maxParticles = 12;
        }

        void DestroyZs()
        {
            if (zMat) Destroy(zMat);
            if (zTex) Destroy(zTex);
        }

        void EmitZ()
        {
            if (!zs || !NearPlayer(18f)) return;
            Vector3 side = Quaternion.Euler(0f, heading, 0f) * Vector3.right;
            var p = new ParticleSystem.EmitParams
            {
                position = rig.HeadCenter + Vector3.up * 0.16f,
                velocity = Vector3.up * 0.2f + side * Random.Range(0.04f, 0.09f),
                startColor = Color.white,
                startSize = Random.Range(0.12f, 0.2f),
                rotation = Random.Range(-14f, 14f),
            };
            zs.Emit(p, 1);
        }

        /// <summary>A comic "Z": cream letter with an ink rim (distance to three strokes).</summary>
        static Texture2D ZTexture()
        {
            const int n = 48;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "FrecklesZ", wrapMode = TextureWrapMode.Clamp };
            Color ink = new(0.2f, 0.1f, 0.25f), fill = new(0.98f, 0.95f, 0.86f);
            Vector2 a = new(0.24f, 0.78f), b = new(0.76f, 0.78f), c = new(0.24f, 0.22f), d = new(0.76f, 0.22f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 q = new((x + 0.5f) / n, (y + 0.5f) / n);
                float dist = Mathf.Min(Seg(q, a, b), Mathf.Min(Seg(q, b, c), Seg(q, c, d)));
                const float stroke = 0.075f, rim = 0.055f;
                float aa = 1.5f / n;
                Color col = Color.Lerp(fill, ink, Mathf.Clamp01((dist - stroke) / aa + 0.5f));
                col.a = Mathf.Clamp01((stroke + rim - dist) / aa + 0.5f);
                tex.SetPixel(x, y, col);
            }
            tex.Apply(true);
            return tex;
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (a + ab * t - p).magnitude;
        }
    }
}
