using System;
using System.Collections;
using TidyHero.Audio;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace TidyHero.World
{
    public partial class WorldEventDirector
    {
        // =====================================================================
        // Giant creatures: one of three of our own sky creatures makes a close flyby past the HQ (random, never the same
        // one twice in a row):
        //   0 Hexfin Leviathan  - winged sky wyvern: S-wave swim, 3-bone wings alternating slow beats with long glides.
        //   1 Sickleclaw        - the red mecha serpent (replaced the Marrowhelm, the Scorchmaw and the Gearjaw): angular
        //                          stepped armour, two pairs of scythe arms (3 bones each) that open / close slowly, flex with each servo sound
        //                          and spread wide on the roar; a robotic roar that is still an animal.
        //   2 Glimmerwhip Eel   - smaller and faster: a quick sinuous ribbon with a corkscrew roll, a weaving path and
        //                          four trailing streamers (own bone chains) that follow the body's motion with a delay;
        //                          a rising shimmer shriek and silky swishes.
        // Baked by TidyHero → Build Sky Creature (SkyCreatureBuilder) into Resources/SkyCreature; each is one skinned mesh
        // with spine bones following a smooth flight path every frame as a length-rigid chain (banking, the head leading) and a jaw
        // that opens with each roar. Route: it crosses in from far off to the side (fading in from the haze), swoops down
        // into the low ring of blocks around the HQ for a pass at window eye level in front of the facade the player
        // faces, then climbs away to the other side and fades out. On tight facades it flies smaller.
        // =====================================================================

        const float CreatureBaseScale = 0.5f;   // Hexfin: 205 m model → ~105 m long, ~120 m wingspan
        const float CreatureBeatSeconds = 3.4f;
        const float CreatureLiftStep = 10f;
        const float CreatureMaxPassY = 32f;     // above this the ceiling hides it from the windows
        const float CreatureFadeMeters = 300f;  // fade in / out over this much path at both ends
        public const int CreatureKinds = 3;

        /// <summary>Per-creature character: sizes, speeds, how the body moves, its voices.</summary>
        sealed class CreatureProfile
        {
            public float[] scales;                       // tried per facade, biggest first
            public float passSpeed, cruiseSpeed, accel;  // m/s, m/s, m/s²
            public float swimAmp, swimTail, swimFreq, swimWave;     // lateral S-wave: model m (+ tail·k²), rad/s, rad per model m
            public float heaveAmp, heaveTail, heaveFreq, heaveWave; // vertical wave: model m (+ tail·k)
            public float bankGain, bankMax, rollAmp, rollFreq;      // banking into turns, a corkscrew roll (deg)
            public float showBack;                                  // roll the back toward the HQ at the pass (wings' faces)
            public float weaveAmp, weaveFreq, riseAmp, riseFreq;    // path weave away from the pass
            public float jawDeg, jawOpenAt, jawCloseAt;             // jaw angle; seconds into the roar clip it opens / closes
            public float roarMinDist, moveMinDist, roarFarCutoff, moveFarCutoff;
            public float moveRange, movePeriodMin, movePeriodMax;   // movement sound (wingless creatures)
            public float flutterAmp, flutterFreq;                   // streamers (model m, rad/s)
            public float beatSeconds, beatAmp, beatAmpPass, midAmp, tipAmp, bobAmp; // wing beats (deg; bob in model m)
            public float inspectSpeed;                              // m/s during the F9 inspect parade
            public float headTrack;                                 // 0..1: the head turns toward the HQ as it passes (up to 35 deg)
            public float needExtra;                                 // m added to the roof clearance (hanging legs, deep wing beats)
            public float bendMax = 14f;
            public int headBones = 2;                               // spine bones inside the rigid skull (bone 0 and the ones up to the mouth corner)                             // deg the body may bend per spine joint (a machine: small)
        }

        static readonly CreatureProfile[] CreatureProfiles =
        {
            new() // Hexfin Leviathan (unchanged numbers)
            {
                scales = new[] { 0.5f, 0.4f, 0.32f }, passSpeed = 17f, cruiseSpeed = 46f, accel = 8f,
                swimAmp = 1.2f, swimTail = 9f, swimFreq = 0.9f, swimWave = 0.042f,
                heaveAmp = 2f, heaveTail = 4f, heaveFreq = 0.55f, heaveWave = 0.03f,
                bankGain = 1.3f, bankMax = 22f, showBack = 0.85f,
                weaveAmp = 40f, weaveFreq = 0.0121f, riseAmp = 12f, riseFreq = 0.009f,
                jawDeg = 22f, jawOpenAt = 0.55f, jawCloseAt = 5f,
                roarMinDist = 70f, moveMinDist = 45f, roarFarCutoff = 450f, moveFarCutoff = 300f, inspectSpeed = 14f,
                beatSeconds = CreatureBeatSeconds, beatAmp = 32f, beatAmpPass = 26f, midAmp = 22f, tipAmp = 26f, bobAmp = 2.6f,
            },
            new() // Sickleclaw: the red mecha serpent - a segmented, slightly stiff S-wave, scythe arms, the head turns to the HQ
            {
                scales = new[] { 0.5f, 0.44f, 0.38f, 0.33f }, passSpeed = 15f, cruiseSpeed = 42f, accel = 7f, inspectSpeed = 13f,
                swimAmp = 1.0f, swimTail = 4f, swimFreq = 1.1f, swimWave = 0.05f, // tail wave ~8 deg per joint (at 6 it sat on the 11 deg clamp)
                heaveAmp = 1.5f, heaveTail = 3f, heaveFreq = 0.6f, heaveWave = 0.04f,
                bankGain = 1.4f, bankMax = 24f, showBack = 0.35f, bendMax = 13f,
                weaveAmp = 40f, weaveFreq = 0.012f, riseAmp = 14f, riseFreq = 0.01f,
                jawDeg = 26f, jawOpenAt = 0.6f, jawCloseAt = 6.1f, headTrack = 0.8f, needExtra = 12f,
                roarMinDist = 80f, moveMinDist = 50f, roarFarCutoff = 600f, moveFarCutoff = 700f,
                moveRange = 380f, movePeriodMin = 3.4f, movePeriodMax = 5.6f, headBones = 3,
            },
            new() // Glimmerwhip Eel: smaller, faster, agile, a corkscrew roll, streamers
            {
                scales = new[] { 0.5f, 0.42f, 0.35f }, passSpeed = 24f, cruiseSpeed = 62f, accel = 12f,
                swimAmp = 2f, swimTail = 4.5f, swimFreq = 2.2f, swimWave = 0.08f, // ~17 deg per joint at the tail (the old wave asked ~60 and sat on the clamp)
                heaveAmp = 1.5f, heaveTail = 3f, heaveFreq = 1.3f, heaveWave = 0.06f,
                bankGain = 2f, bankMax = 40f, rollAmp = 18f, rollFreq = 0.7f, showBack = 0.3f,
                weaveAmp = 60f, weaveFreq = 0.02f, riseAmp = 22f, riseFreq = 0.016f,
                jawDeg = 32f, jawOpenAt = 0.4f, jawCloseAt = 3.9f,
                roarMinDist = 50f, moveMinDist = 35f, roarFarCutoff = 1100f, moveFarCutoff = 1200f,
                moveRange = 320f, movePeriodMin = 1.6f, movePeriodMax = 2.6f,
                flutterAmp = 3.5f, flutterFreq = 2.6f, inspectSpeed = 16f, bendMax = 24f,
            },
        };

        static readonly int CreatureGlowId = Shader.PropertyToID("_GlowPulse");
        static readonly int CreatureRoarId = Shader.PropertyToID("_Roar");
        static readonly int CreatureFadeId = Shader.PropertyToID("_Fade");
        static readonly int CreatureThrustId = Shader.PropertyToID("_Thrust");

        [Header("City masses (from the builder; the creature flies around them)")]
        [SerializeField] Vector3[] cityBoxMin = Array.Empty<Vector3>();
        [SerializeField] Vector3[] cityBoxMax = Array.Empty<Vector3>();

        readonly AudioClip[] roarClips = new AudioClip[CreatureKinds], moveClips = new AudioClip[CreatureKinds];
        readonly SkyCreatureData[] creatureData = new SkyCreatureData[CreatureKinds];
        float crScale = CreatureBaseScale;
        float crPlanSpan = 236f;                 // model-space width the planner keeps clear (from the data asset)
        float CrSpan => crPlanSpan * crScale;
        float crNeedExtra;                       // per creature, see CreatureProfile.needExtra
        int lastCreatureKind = -1;

        SkyCreatureData CreatureData(int kind)
        {
            if (kind < 0 || kind >= CreatureKinds) return null;
            if (!creatureData[kind]) creatureData[kind] = Resources.Load<SkyCreatureData>(SkyCreatureData.ResourcePaths[kind]);
            SkyCreatureData d = creatureData[kind];
            return d && d.mesh && d.material && d.boneRest != null && d.spineCount >= 4 ? d : null;
        }

        /// <summary>The creature while it flies (test hook; null otherwise).</summary>
        public Transform CreatureRoot { get; private set; }
        /// <summary>Average CPU cost of the creature's per-frame update in ms (test hook).</summary>
        public float CreatureCpuMs { get; private set; }
        /// <summary>Wing flap weight 0 = gliding, 1 = beating (test hook; always 0 for the wingless creatures).</summary>
        public float CreatureFlap { get; private set; }
        /// <summary>Jaw opening 0..1 (test hook).</summary>
        public float CreatureJaw { get; private set; }
        /// <summary>Chest distance to the listener in m (test hook).</summary>
        public float CreatureDistance { get; private set; }
        /// <summary>Path meters of the head still to go until the closest pass (negative after it; test hook).</summary>
        public float CreatureToPass { get; private set; }
        /// <summary>The planned closest-pass point (test hook).</summary>
        public Vector3 CreaturePassPoint { get; private set; }
        /// <summary>Scale of the current / last flight (test hook).</summary>
        public float CreatureScaleUsed { get; private set; }
        /// <summary>Current fade 0..1 (test hook).</summary>
        public float CreatureFade { get; private set; }
        /// <summary>Test hook: start the next wing beats now.</summary>
        public bool CreatureForceFlap { get; set; }
        /// <summary>Test hook: playback speed of the event (1 = normal; slow motion for captures).</summary>
        public float CreatureTimeScale { get; set; } = 1f;
        /// <summary>Test hook: force the next flight onto this facade (0 N, 1 E, 2 S, 3 W; -1 = normal choice).</summary>
        public int CreatureForceSide { get; set; } = -1;
        /// <summary>Test hook / F9: force the next creature (0 Hexfin, 1 Sickleclaw, 2 Glimmerwhip; -1 = random).</summary>
        public int CreatureForceKind { get; set; } = -1;
        /// <summary>Sickleclaw: how far its scythe arms are swung open, degrees (test hook).</summary>
        public float CreatureArmOpen { get; private set; }

        /// <summary>One arm flex (silent; every 3.4-5.6 s): open 0-0.75 s, locked,
        /// fold 1.15-1.85 s.</summary>
        const float ArmFlexSeconds = 2.4f;
        const float HeadTurnMax = 16f; // deg the skull may turn off the neck line (look-ahead + head tracking)
        static float ArmFlex(float x) => x < 0f || x > ArmFlexSeconds ? 0f : Smooth01(0f, 0.75f, x) * (1f - Smooth01(1.15f, 1.85f, x));

        /// <summary>Poses one pair of scythe arms (shoulder yaw = open, roll = lift, elbow and blade pitch); returns the opening.</summary>
        static float PoseArms(Transform[] bones, int l, int r, float t, float flex, float roar, float amp, float phase)
        {
            float tt = t * 0.45f + phase;
            // The arms swing OUT (yaw) and up (roll); the blades only curl down / back (positive pitch). Unfolding them forward /
            // up swept the front blades through the jaw and the head (owner: "body parts break").
            float open = (5f + 4f * Mathf.Sin(tt) + 18f * flex + 26f * roar) * amp;
            float lift = (2f * Mathf.Sin(tt + 0.5f) + 8f * flex + 18f * roar) * amp;
            float elbow = (3f * Mathf.Sin(tt + 0.8f) - 6f * flex - 8f * roar) * amp;
            float blade = (4f + 5f * Mathf.Sin(tt + 1.4f) + 12f * flex + 20f * roar + 3f * roar * Mathf.Sin(t * 8.5f + phase)) * amp;
            bones[l].localRotation = Quaternion.Euler(0f, -open, -lift);
            bones[r].localRotation = Quaternion.Euler(0f, open, lift);
            bones[l + 1].localRotation = Quaternion.Euler(elbow, -0.3f * open, 0f);
            bones[r + 1].localRotation = Quaternion.Euler(elbow, 0.3f * open, 0f);
            bones[l + 2].localRotation = Quaternion.Euler(blade, 0f, 0f);
            bones[r + 2].localRotation = Quaternion.Euler(blade, 0f, 0f);
            return open;
        }
        /// <summary>Kind of the current / last flight (test hook).</summary>
        public int CreatureKindUsed { get; private set; } = -1;

        /// <summary>Our tower's envelope (walls, overhangs, dome, glass elevator) for the creature's keep-out.</summary>
        static readonly Vector3 HqMin = new(-40f, -175f, -14f), HqMax = new(40f, 30f, 37f);

        /// <summary>Test hooks: planned head point, the roar source and whether the mesh is drawn this frame.</summary>
        public Vector3 CreatureHeadPlanned { get; private set; }
        public Vector3 CreatureVoicePos { get; private set; }
        /// <summary>Middle of the front half of the body (head .. spine bone 6), world space: what the hall TV's news cam films.</summary>
        public Vector3 CreatureBodyPos { get; private set; }
        public bool CreatureVisible { get; private set; }

        /// <summary>Test hook: measure the baked mesh's clearance (every vertex, wing tips included) while it flies.</summary>
        public bool CreatureMeasure { get; set; }
        /// <summary>Smallest distance from any creature vertex to our tower's envelope / any city building box (m).</summary>
        public float CreatureMinHq { get; set; } = float.MaxValue;
        public float CreatureMinCity { get; set; } = float.MaxValue;
        public Vector3 CreatureMinCityAt { get; private set; }
        public int CreatureMeasureSamples { get; private set; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Skinned on the CPU here (linear blend, as the GPU does): SkinnedMeshRenderer.BakeMesh returned an empty mesh
        // in Unity 6.6, so the clearance hooks silently stayed at float.MaxValue.
        Mesh measureFor;
        Vector3[] measureRest;
        BoneWeight[] measureWeights;
        Matrix4x4[] measureBind, measureSkin;
        readonly System.Collections.Generic.List<int> measureBoxes = new();

        void MeasureCreatureClearance(SkinnedMeshRenderer smr)
        {
            Mesh mesh = smr.sharedMesh;
            if (!ReferenceEquals(measureFor, mesh) || measureRest == null || measureRest.Length != mesh.vertexCount || measureSkin.Length != mesh.bindposeCount)
            {
                measureFor = mesh;
                measureRest = mesh.vertices;
                measureWeights = mesh.boneWeights;
                measureBind = mesh.bindposes;
                measureSkin = new Matrix4x4[measureBind.Length];
            }
            Transform[] bones = smr.bones;
            for (int i = 0; i < measureSkin.Length && i < bones.Length; i++) measureSkin[i] = bones[i].localToWorldMatrix * measureBind[i];
            Bounds wb = smr.bounds;
            wb.Expand(40f);
            measureBoxes.Clear();
            for (int i = 0; i < cityBoxMin.Length; i++)
            {
                var b = new Bounds();
                b.SetMinMax(cityBoxMin[i], cityBoxMax[i]);
                if (b.Intersects(wb)) measureBoxes.Add(i);
            }
            for (int v = 0; v < measureRest.Length; v += 2)
            {
                BoneWeight bw = measureWeights[v];
                Vector3 r = measureRest[v];
                Vector3 p = measureSkin[bw.boneIndex0].MultiplyPoint3x4(r) * bw.weight0 + measureSkin[bw.boneIndex1].MultiplyPoint3x4(r) * bw.weight1
                          + measureSkin[bw.boneIndex2].MultiplyPoint3x4(r) * bw.weight2 + measureSkin[bw.boneIndex3].MultiplyPoint3x4(r) * bw.weight3;
                float dh = BoxDistance(p, HqMin, HqMax);
                if (dh < CreatureMinHq) CreatureMinHq = dh;
                foreach (int i in measureBoxes)
                {
                    float dc = BoxDistance(p, cityBoxMin[i], cityBoxMax[i]);
                    if (dc < CreatureMinCity) { CreatureMinCity = dc; CreatureMinCityAt = p; }
                }
            }
            CreatureMeasureSamples++;
        }

        /// <summary>Distance from a point to a box; negative inside.</summary>
        static float BoxDistance(Vector3 p, Vector3 mn, Vector3 mx)
        {
            Vector3 c = (mn + mx) * 0.5f, h = (mx - mn) * 0.5f;
            Vector3 q = new(Mathf.Abs(p.x - c.x) - h.x, Mathf.Abs(p.y - c.y) - h.y, Mathf.Abs(p.z - c.z) - h.z);
            Vector3 o = new(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f), Mathf.Max(q.z, 0f));
            return o.magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f);
        }
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Test hook: saves <paramref name="count"/> screenshots <paramref name="interval"/> s apart (normal speed).</summary>
        public void CreatureBurst(string pathPrefix, int count, float interval) => StartCoroutine(BurstShots(pathPrefix, count, interval));

        IEnumerator BurstShots(string pathPrefix, int count, float interval)
        {
            for (int i = 0; i < count; i++)
            {
                ScreenCapture.CaptureScreenshot($"{pathPrefix}_{i}.png");
                float until = Time.unscaledTime + interval;
                while (Time.unscaledTime < until) yield return null;
            }
        }

        /// <summary>Test hooks: largest chest-bone turn rate (deg/s) and its largest frame-to-frame change (deg/s per frame).</summary>
        public float CreatureMaxTurnRate { get; set; }
        public float CreatureMaxTurnJump { get; set; }
        /// <summary>Test hooks: the same for the tip bone of the first streamer (Glimmerwhip only).</summary>
        public float CreatureTipMaxTurnRate { get; set; }
        public float CreatureTipMaxTurnJump { get; set; }
#endif
        /// <summary>Test hooks: smallest / largest spine segment length over its rest length since reset (1 = rigid).</summary>
        public float CreatureStretchMin { get; set; } = float.MaxValue;
        public float CreatureStretchMax { get; set; }
        /// <summary>Test hook: false = the old path-sampled spine (to measure the stretch it had).</summary>
        public bool CreatureRigidSpine { get; set; } = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public float CreatureTipMaxAt { get; private set; }
        public float CreatureTipMaxDt { get; private set; }
        public float CreatureTipMaxAngle { get; private set; }
        Quaternion lastChestRot, lastTipRot;
        float lastTurnRate, lastTipRate;
        bool haveChest, haveTip;

        void TrackSmoothness(Quaternion chest, float dt)
        {
            if (haveChest && dt > 1e-4f)
            {
                float rate = Quaternion.Angle(lastChestRot, chest) / dt;
                CreatureMaxTurnRate = Mathf.Max(CreatureMaxTurnRate, rate);
                CreatureMaxTurnJump = Mathf.Max(CreatureMaxTurnJump, Mathf.Abs(rate - lastTurnRate));
                lastTurnRate = rate;
            }
            lastChestRot = chest;
            haveChest = true;
        }

        void TrackTip(Quaternion tip, float dt)
        {
            if (haveTip && dt > 1e-4f)
            {
                float rate = Quaternion.Angle(lastTipRot, tip) / dt;
                if (rate > 400f && rate > CreatureTipMaxTurnRate)
                    Debug.Log($"[TidyHero] Sky creature tip spike: {rate:0} deg/s, dt {dt:0.0000}, unscaled {Time.unscaledDeltaTime:0.0000}, toPass {CreatureToPass:0}, jaw {CreatureJaw:0.00}, angle {Quaternion.Angle(lastTipRot, tip):0.0}, frame {Time.frameCount}");
                if (rate > CreatureTipMaxTurnRate) { CreatureTipMaxAt = CreatureToPass; CreatureTipMaxDt = dt; CreatureTipMaxAngle = Quaternion.Angle(lastTipRot, tip); }
                CreatureTipMaxTurnRate = Mathf.Max(CreatureTipMaxTurnRate, rate);
                CreatureTipMaxTurnJump = Mathf.Max(CreatureTipMaxTurnJump, Mathf.Abs(rate - lastTipRate));
                lastTipRate = rate;
            }
            lastTipRot = tip;
            haveTip = true;
        }
#endif

        // ---- Facades: plan each creature on each facade once (spread over frames) and keep the biggest scale whose pass
        // stays at eye level. North/west/east have towers ~85-150 m above us right behind the open ring; at full size the
        // pass got lifted over them, above the window view. Smaller there, it fits. ----
        readonly bool[] creatureSideOk = new bool[CreatureKinds * 4];
        readonly float[] creatureSideScale = new float[CreatureKinds * 4];
        readonly float[] creatureSidePassY = new float[CreatureKinds * 4];
        bool creatureSidesReady;

        bool CreatureSideOk(int sideIndex)
        {
            if (!creatureSidesReady) return true;
            for (int k = 0; k < CreatureKinds; k++)
                if (creatureSideOk[k * 4 + sideIndex]) return true;
            return false;
        }

        readonly bool[] creatureSidePlanned = new bool[CreatureKinds * 4];
        readonly bool[] creatureSidePlanning = new bool[CreatureKinds * 4];
        const float CreaturePlanBudgetMs = 0.8f;

        /// <summary>Test hook: largest main-thread cost of one frame of the facade survey (ms).</summary>
        public float CreaturePlanMaxFrameMs { get; private set; }

        /// <summary>
        /// Surveys every creature on every facade once and keeps the biggest scale whose pass stays at eye level. Waits until
        /// gameplay has begun (never on the title screen: it made the title run at 11-24 fps), then runs time-sliced
        /// (<see cref="CreaturePlanBudgetMs"/> per frame).
        /// </summary>
        IEnumerator PrecomputeCreatureSides()
        {
            var intro = FindAnyObjectByType<TidyHero.Intro.ElevatorIntroSequence>();
            bool open = intro == null;
            if (intro) intro.DoorsOpening += () => open = true;
            while (!open && !(intro && !intro.HoldAtStart && !intro.IsRunning && Time.timeSinceLevelLoad > 2f)) yield return null;
            yield return null;
            for (int k = 0; k < CreatureKinds; k++)
            {
                for (int i = 0; i < Sides.Length; i++)
                {
                    IEnumerator it = PlanSideIter(k, i);
                    while (it.MoveNext()) yield return null;
                }
                SkyCreatureData data = CreatureData(k);
                if (!data) continue;
                int ok = 0;
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < Sides.Length; i++)
                {
                    int slot = k * 4 + i;
                    if (creatureSideOk[slot]) ok++;
                    sb.Append($" {SideName(i)} {(creatureSideOk[slot] ? "" : "NO ")}scale {creatureSideScale[slot]:0.00} pass {creatureSidePassY[slot]:0} m;");
                }
                if (ok == 0) for (int i = 0; i < Sides.Length; i++) creatureSideOk[k * 4 + i] = true; // a city with no gap: fly anyway
                Debug.Log($"[TidyHero] Sky creature {SkyCreatureData.KindNames[k]}: low pass on {ok} of 4 facades:{sb} (survey max {CreaturePlanMaxFrameMs:0.0} ms/frame)");
            }
            creatureSidesReady = true;
        }

        /// <summary>Plans one creature on one facade (biggest scale first), sliced; also used on demand by an early event.</summary>
        IEnumerator PlanSideIter(int kind, int sideIndex)
        {
            int slot = kind * 4 + sideIndex;
            while (creatureSidePlanning[slot]) yield return null; // the survey and an event may ask at the same time
            if (creatureSidePlanned[slot]) yield break;
            creatureSidePlanning[slot] = true;
            try
            {
                SkyCreatureData data = CreatureData(kind);
                creatureSideOk[slot] = false;
                if (!data) yield break;
                CreatureProfile prof = CreatureProfiles[kind];
                var result = new CreatureRoute[1];
                foreach (float s in prof.scales)
                {
                    IEnumerator it = PlanRouteIter(Sides[sideIndex], 1f, 150f, data.bodyLength * s, prof, s, data.planSpan, result, CreaturePlanBudgetMs);
                    var frame = System.Diagnostics.Stopwatch.StartNew();
                    while (it.MoveNext())
                    {
                        CreaturePlanMaxFrameMs = Mathf.Max(CreaturePlanMaxFrameMs, (float)frame.Elapsed.TotalMilliseconds);
                        yield return null;
                        frame.Restart();
                    }
                    CreaturePlanMaxFrameMs = Mathf.Max(CreaturePlanMaxFrameMs, (float)frame.Elapsed.TotalMilliseconds);
                    float y = MaxPassY(result[0]);
                    creatureSidePassY[slot] = y;
                    creatureSideScale[slot] = s;
                    yield return null;
                    if (y <= CreatureMaxPassY) { creatureSideOk[slot] = true; break; }
                }
            }
            finally
            {
                creatureSidePlanned[slot] = true;
                creatureSidePlanning[slot] = false;
            }
        }

        static float MaxPassY(CreatureRoute r)
        {
            float y = float.MinValue;
            for (float o = -40f; o <= 40f; o += 20f) y = Mathf.Max(y, CreaturePoint(r, r.passD + o).y);
            return y;
        }

        sealed class CreatureRoute
        {
            public PathCurve path;
            public Vector3 pass;
            public float passD, weavePhase, risePhase, liftStart, keep;
            public float weaveAmp, weaveFreq, riseAmp, riseFreq;
            public Vector3 paradeCenter;
            public float[] lift;
        }

        /// <summary>Which creature flies now: forced (F9 / test), else random among those that fit this facade, never the
        /// same one twice in a row.</summary>
        int PickCreatureKind(int sideIndex)
        {
            if (CreatureForceKind >= 0)
            {
                int forced = CreatureForceKind;
                CreatureForceKind = -1;
                if (CreatureData(forced)) return forced;
            }
            Span<int> options = stackalloc int[CreatureKinds];
            int n = 0;
            for (int pass = 0; pass < 2 && n == 0; pass++)
                for (int k = 0; k < CreatureKinds; k++)
                {
                    if (!CreatureData(k)) continue;
                    if (pass == 0 && k == lastCreatureKind) continue;
                    if (sideIndex >= 0 && creatureSidesReady && !creatureSideOk[k * 4 + sideIndex]) continue;
                    options[n++] = k;
                }
            if (n == 0) return CreatureData(0) ? 0 : -1;
            return options[Random.Range(0, n)];
        }

        // Perf: the roars and movement sounds took ~180 ms and 6 MB on the main thread at the first creature event;
        // their samples are rendered on a worker thread from Awake and only turned into clips here.
        System.Threading.Tasks.Task<float[][]> creatureAudioPrep;

        void PrepareCreatureAudio() => creatureAudioPrep = System.Threading.Tasks.Task.Run(() => new[]
        {
            CityAudio.LeviathanRoarSamples(), CityAudio.WingWhooshSamples(),
            CityAudio.SickleRoarSamples(), null, // Sickleclaw: roar only (owner removed its movement sound)
            CityAudio.GlimmerShriekSamples(), CityAudio.SilkSwishSamples(),
        });

        float[][] CreatureAudioSamples()
        {
            try { return creatureAudioPrep?.Result; } // long done by now; otherwise waits for it
            catch (System.Exception e) { Debug.LogWarning($"[TidyHero] Sky creature: audio prep failed ({e.Message}); rendering it now"); }
            return null;
        }

        void EnsureCreatureClips(int kind)
        {
            if (roarClips[kind] && (moveClips[kind] || kind == 1)) return; // Sickleclaw has no movement clip
            float[][] s = CreatureAudioSamples();
            switch (kind)
            {
                case 1:
                    roarClips[1] = CityAudio.SickleRoarClip(s != null ? s[2] : CityAudio.SickleRoarSamples());
                    break;
                case 2:
                    roarClips[2] = CityAudio.GlimmerShriekClip(s != null ? s[4] : CityAudio.GlimmerShriekSamples());
                    moveClips[2] = CityAudio.SilkSwishClip(s != null ? s[5] : CityAudio.SilkSwishSamples());
                    break;
                default:
                    roarClips[0] = s != null ? CityAudio.LeviathanRoarClip(s[0]) : CityAudio.LeviathanRoar();
                    moveClips[0] = s != null ? CityAudio.WingWhooshClip(s[1]) : CityAudio.WingWhoosh();
                    break;
            }
        }

        IEnumerator CreatureEvent(EventContext ctx)
        {
            bool inspect = creatureInspectNext;
            creatureInspectNext = false;
            CreatureInspecting = inspect;
            int sideIndex = ctx.sideIndex;
            if (CreatureForceSide >= 0 && CreatureForceSide < Sides.Length) { sideIndex = CreatureForceSide; CreatureForceSide = -1; }
            int kind = PickCreatureKind(sideIndex);
            SkyCreatureData data = CreatureData(kind);
            if (!data)
            {
                yield return CreatureBlobEvent(ctx);
                yield break;
            }
            lastCreatureKind = kind;
            CreatureKindUsed = kind;
            CreatureProfile prof = CreatureProfiles[kind];
            EnsureCreatureClips(kind);
            AudioClip roarClip = roarClips[kind], moveClip = moveClips[kind];
            bool winged = data.wingLeftRoot >= 0 && data.wingRightRoot >= 0;
            float chestIdx = winged ? data.boneParents[data.wingLeftRoot] + 0.5f : 3.5f; // the body bobs around the shoulders

            Vector3 side = sideIndex >= 0 ? Sides[sideIndex] : ctx.side;
            crPlanSpan = data.planSpan;
            crNeedExtra = prof.needExtra;
            if (sideIndex >= 0 && !creatureSidePlanned[kind * 4 + sideIndex])
            {
                // Came before the survey reached this creature / facade: plan it now (sliced, a few frames).
                IEnumerator ps = PlanSideIter(kind, sideIndex);
                while (ps.MoveNext()) yield return null;
            }
            crPlanSpan = data.planSpan;
            crNeedExtra = prof.needExtra;
            crScale = sideIndex >= 0 && creatureSidePlanned[kind * 4 + sideIndex] ? creatureSideScale[kind * 4 + sideIndex] : prof.scales[0];
            float scale = crScale;
            CreatureScaleUsed = scale;
            float bodyLen = data.bodyLength * scale;
            const float lead = 150f;
            float routeDir = Random.value < 0.5f ? -1f : 1f;
            CreatureRoute route;
            if (inspect) route = PlanInspectRoute(side, routeDir, lead, bodyLen);
            else
            {
                var planned = new CreatureRoute[1];
                IEnumerator pr = PlanRouteIter(side, routeDir, lead, bodyLen, prof, scale, data.planSpan, planned, CreaturePlanBudgetMs);
                while (pr.MoveNext()) yield return null;
                route = planned[0];
                crScale = scale; crPlanSpan = data.planSpan; crNeedExtra = prof.needExtra;
            }
            CreaturePassPoint = route.pass;

            // ---- Rig (allocated once per event; nothing per frame) ----
            int nb = data.boneRest.Length, ns = data.spineCount;
            var root = new GameObject(SkyCreatureData.KindNames[kind]).transform;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            haveChest = false;
            haveTip = false;
#endif
            var guard = root.gameObject.AddComponent<SkyCreatureGuard>();
            guard.Beat();
            var bones = new Transform[nb];
            for (int i = 0; i < nb; i++)
            {
                var bone = new GameObject(data.boneNames[i]).transform;
                int parent = data.boneParents[i];
                bone.SetParent(parent < 0 ? root : bones[parent], false);
                bone.localPosition = parent < 0 ? data.boneRest[i] : data.boneRest[i] - data.boneRest[parent];
                if (parent < 0) bone.localScale = Vector3.one * scale;
                bones[i] = bone;
            }
            var meshGo = new GameObject("Creature Mesh");
            meshGo.transform.SetParent(root, false);
            var smr = meshGo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = data.mesh;
            smr.bones = bones;
            smr.rootBone = bones[Mathf.Clamp(data.boundsBone, 0, ns - 1)];
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * Mathf.Max(420f, data.bodyLength * 1.3f + data.planSpan));
            smr.updateWhenOffscreen = false;
            smr.quality = SkinQuality.Bone4;
            smr.skinnedMotionVectors = false;
            smr.sharedMaterial = data.material;
            smr.shadowCastingMode = ShadowCastingMode.Off;
            smr.receiveShadows = false;
            smr.lightProbeUsage = LightProbeUsage.Off;
            smr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            smr.enabled = false; // posed before its first frame is drawn
            var block = new MaterialPropertyBlock();
            CreatureRoot = root;

            // Its own voices: the roar from the head, the movement sound (wings / plates / swish) from the chest.
            AudioSource roarVoice = CreatureVoice(root, "Roar Voice", prof.roarMinDist, out AudioLowPassFilter roarFilter);
            AudioSource moveVoice = CreatureVoice(root, winged ? "Wing Voice" : "Body Voice", prof.moveMinDist, out AudioLowPassFilter moveFilter);

            var pos = new Vector3[ns];
            var basePos = new Vector3[ns];
            var turns = new float[ns];
            var rots = new Quaternion[ns];
            float[] restDist = data.spineRestDistance;
            int jaw = data.jawBone, wingL = data.wingLeftRoot, wingR = data.wingRightRoot;
            int armL = data.armLeftRoot, armR = data.armRightRoot;
            bool armed = armL >= 0 && armR >= 0 && armL + 2 < nb && armR + 2 < nb;
            int arm2L = data.arm2LeftRoot, arm2R = data.arm2RightRoot;
            bool armed2 = armed && arm2L >= 0 && arm2R >= 0 && arm2L + 2 < nb && arm2R + 2 < nb;
            float armFlexAt = -99f;

            // Streamers: each bone rides on the body point it hangs from at rest (blended between two spine bones exactly
            // like the skinning), plus a flutter; its offset from the unswayed flight line eases toward that target, slower
            // toward the tip, so the streamers follow every sway and turn of the body with a delay.
            int[] stFirst = data.streamerFirst ?? Array.Empty<int>();
            int stN = data.streamerBones, stCount = stN >= 2 ? stFirst.Length : 0, stTotal = stCount * stN;
            var stI0 = new int[stTotal];
            var stU = new float[stTotal];
            var stLocal0 = new Vector3[stTotal];
            var stLocal1 = new Vector3[stTotal];
            var stOff = new Vector3[stTotal];
            var stPos = new Vector3[stTotal];
            var stRot = new Quaternion[stTotal];
            var stUp = new Vector3[stTotal];
            var stLine = new Vector3[stTotal];
            var stSeg = new float[stTotal]; // rest length of the segment to the previous bone (m)
            for (int k = 0; k < stCount; k++)
            for (int j = 0; j < stN; j++)
            {
                int q = k * stN + j;
                Vector3 r = data.boneRest[stFirst[k] + j];
                float sr = -r.z;
                int i0 = 0;
                while (i0 < ns - 2 && restDist[i0 + 1] < sr) i0++;
                float u = Mathf.Clamp01((sr - restDist[i0]) / (restDist[i0 + 1] - restDist[i0]));
                stI0[q] = i0;
                stU[q] = u * u * (3f - 2f * u); // the builder's spine weights blend with the same smoothstep
                stLocal0[q] = (r - new Vector3(0f, 0f, -restDist[i0])) * scale;
                stLocal1[q] = (r - new Vector3(0f, 0f, -restDist[i0 + 1])) * scale;
                stSeg[q] = j > 0 ? Vector3.Distance(r, data.boneRest[stFirst[k] + j - 1]) * scale : 0f;
            }

            var watch = new System.Diagnostics.Stopwatch();
            double cpuTotal = 0;
            int cpuFrames = 0;

            float baseSun = sunNominal;
            bool farRoar = false, passRoar = false, passBeats = false, shadowDone = false, first = true;
            float flap = 0f, phase = 0f, glideUntil = Random.Range(2.5f, 4.5f), moveAt = Random.Range(1f, 3f);
            int beatsLeft = 0;
            bool flapping = false;
            float roarStart = -99f, roarEnd = -99f, snapAt = Random.Range(9f, 15f), snapEnd = -99f;
            float headD = -lead, t = 0f, speed = prof.cruiseSpeed;
            float endD = route.path.Length + bodyLen;
            // One smooth 3D flight line for the whole flight; the bones follow the head along it by arc length.
            CreatureTrail trail = CreatureSmoothRoute ? CreatureTrail.Build(route, -lead - bodyLen - 120f, endD + 120f, TrailStep) : null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            CreatureTrace.Clear();
#endif

            try
            {
                while (headD < endD)
                {
                    watch.Restart();
                    guard.Beat();
                    // Smooth time base: one long frame (hitch, alt-tab) must not throw the body forward in a jump.
                    float dt = Mathf.Min(Time.deltaTime, 0.05f) * CreatureTimeScale;
                    t += dt;
                    float chestToPass = first ? 9999f : Vector3.Distance(pos[3], route.pass);
                    // Inspect parade: slow over the whole loop in front of the glass (its middle), cruise outside it.
                    float targetSpeed = inspect
                        ? Mathf.Lerp(prof.inspectSpeed, prof.cruiseSpeed, Smooth01(260f, 750f, first ? 9999f : Vector3.Distance(pos[3], route.paradeCenter)))
                        : Mathf.Lerp(prof.passSpeed, prof.cruiseSpeed, Smooth01(180f, 750f, chestToPass));
                    speed = Mathf.MoveTowards(speed, targetSpeed, prof.accel * dt); // no sudden speed changes either
                    // True 3D speed: in a dive the line is longer than its path parameter.
                    headD += speed * dt / (trail != null ? Mathf.Max(0.35f, trail.RateAt(headD)) : 1f);
                    float headArc = trail != null ? trail.ArcAt(headD) : 0f;
                    CreatureToPass = route.passD - headD;

                    float ph = 0f, bob = 0f;
                    if (winged)
                    {
                        // ---- Wings: long glides, then 2-3 slow, powerful beats; a beat bout as it passes the windows ----
                        if (CreatureForceFlap) { CreatureForceFlap = false; glideUntil = t; }
                        if (!passBeats && headD > route.passD - 140f) { passBeats = true; flapping = true; beatsLeft = 3; }
                        if (!flapping && t >= glideUntil) { flapping = true; beatsLeft = Random.Range(2, 4); }
                        flap = Mathf.MoveTowards(flap, flapping ? 1f : 0f, dt / 0.9f);
                        if (flapping || flap > 0f)
                        {
                            float prev = phase;
                            phase += dt / prof.beatSeconds;
                            if (Mathf.Floor(phase) > Mathf.Floor(prev))
                            {
                                if (flap > 0.5f && CreatureDistance < 400f) PlayCreatureVoice(ctx, moveVoice, moveClip, 0.9f, 0f, 1.6f);
                                if (flapping && --beatsLeft <= 0) { flapping = false; glideUntil = t + Random.Range(6f, 10f); }
                            }
                        }
                        ph = phase * Mathf.PI * 2f;
                        bob = flap * prof.bobAmp * scale * Mathf.Sin(ph); // the body rises on each downstroke
                    }
                    else if (t >= moveAt)
                    {
                        // ---- Wingless: plates clatter / the ribbon swishes now and then while it is near ----
                        moveAt = t + Random.Range(prof.movePeriodMin, prof.movePeriodMax);
                        float heardIn = CreatureDistance < prof.moveRange ? PlayCreatureVoice(ctx, moveVoice, moveClip, 0.8f, 0f, 1.2f, Random.Range(0.96f, 1.04f)) : -1f;
                        // Arms flex with the servo sound: the motion starts when the sound leaves the body (it reaches the
                        // player one travel time later).
                        if (armed && t > armFlexAt + ArmFlexSeconds) armFlexAt = t + Mathf.Max(0f, heardIn - CreatureDistance / 343f);
                    }

                    // ---- Spine along the flight path, with the creature's own travelling waves ----
                    for (int i = 0; i < ns; i++)
                    {
                        float r = restDist[i];
                        float d = headD - r * scale, s = headArc - r * scale;
                        Vector3 p = trail != null ? trail.At(s) : CreaturePoint(route, d);
                        Vector3 back = trail != null ? trail.At(s - 30f) : CreaturePoint(route, d - 30f);
                        Vector3 ahead = trail != null ? trail.At(s + 30f) : CreaturePoint(route, d + 30f);
                        Vector3 tangent = ahead - back;
                        tangent.y = 0f;
                        Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
                        // Horizontal turn only: in a dive the 3D angle is the pitch change and its sign flipped at random, which
                        // flipped the bank +-38 deg from one frame to the next (owner: "the animation breaks the mesh").
                        Vector3 h0 = p - back, h1 = ahead - p;
                        h0.y = 0f;
                        h1.y = 0f;
                        turns[i] = h0.sqrMagnitude > 1f && h1.sqrMagnitude > 1f ? Vector3.SignedAngle(h0, h1, Vector3.up) : 0f;

                        float k = r / data.bodyLength;
                        float swim = (prof.swimAmp + prof.swimTail * k * k) * scale * Mathf.Sin(t * prof.swimFreq - r * prof.swimWave);
                        float heave = (prof.heaveAmp + prof.heaveTail * k) * scale * Mathf.Sin(t * prof.heaveFreq - r * prof.heaveWave + 1.3f);
                        float chest = Mathf.Exp(-(i - chestIdx) * (i - chestIdx) / 10f);
                        basePos[i] = p;
                        pos[i] = p + right * swim + Vector3.up * (heave + bob * chest);
                    }

                    // Rigid in length (owner: "it stretches like rubber as it climbs away"): the path samples above are where each part
                    // WANTS to be, but the lift over towers, the keep-out push and the weave are added per point (not along the arc), so in
                    // a climb neighbouring samples drifted apart (a tail drawn out into a rope). The head stays on the path; every following
                    // bone sits at exactly its rest distance behind the previous one, toward its sample, bent at most bendMax per joint.
                    int clampsNow = 0;
                    if (CreatureRigidSpine)
                    {
                        for (int i = 1; i < ns; i++)
                        {
                            float seg = (restDist[i] - restDist[i - 1]) * scale;
                            Vector3 dirSeg = pos[i] - pos[i - 1];
                            if (dirSeg.sqrMagnitude < 1e-6f) dirSeg = i >= 2 ? pos[i - 1] - pos[i - 2] : Vector3.back;
                            dirSeg.Normalize();
                            if (i >= 2)
                            {
                                Vector3 prevDir = (pos[i - 1] - pos[i - 2]).normalized;
                                if (Vector3.Angle(prevDir, dirSeg) > prof.bendMax) clampsNow++;
                                dirSeg = Vector3.RotateTowards(prevDir, dirSeg, prof.bendMax * Mathf.Deg2Rad, 0f);
                            }
                            pos[i] = pos[i - 1] + dirSeg * seg;
                        }
                    }
                    if (!first)
                        for (int i = 1; i < ns; i++)
                        {
                            float ratio = Vector3.Distance(pos[i], pos[i - 1]) / Mathf.Max(1e-4f, (restDist[i] - restDist[i - 1]) * scale);
                            if (ratio > CreatureStretchMax) CreatureStretchMax = ratio;
                            if (ratio < CreatureStretchMin) CreatureStretchMin = ratio;
                        }
                    CreatureDistance = Vector3.Distance(pos[3], ListenerPos);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    if (!first)
                    {
                        // Flight-line measuring (outside the hot path's cost only in dev builds): joint angles, pitch, clamps.
                        float maxJoint = 0f, maxPitch = 0f;
                        for (int i = 1; i < ns; i++)
                        {
                            Vector3 sgm = pos[i - 1] - pos[i];
                            maxPitch = Mathf.Max(maxPitch, Mathf.Abs(Mathf.Atan2(sgm.y, new Vector2(sgm.x, sgm.z).magnitude) * Mathf.Rad2Deg));
                            if (i >= 2) maxJoint = Mathf.Max(maxJoint, Vector3.Angle(pos[i - 2] - pos[i - 1], sgm));
                        }
                        CreatureBendClamps += clampsNow;
                        CreatureMaxJointDeg = Mathf.Max(CreatureMaxJointDeg, maxJoint);
                        CreatureMaxPitchDeg = Mathf.Max(CreatureMaxPitchDeg, maxPitch);
                        if (CreatureTraceOn)
                        {
                            CreatureTrace.Add(t); CreatureTrace.Add(pos[0].x); CreatureTrace.Add(pos[0].y); CreatureTrace.Add(pos[0].z);
                            CreatureTrace.Add(maxPitch); CreatureTrace.Add(maxJoint); CreatureTrace.Add(clampsNow); CreatureTrace.Add(CreatureJaw);
                        }
                    }
#endif

                    // ---- Jaw: wide open with each roar, a short snap now and then ----
                    float roar = Smooth01(roarStart, roarStart + 0.6f, t) * (1f - Smooth01(roarEnd, roarEnd + 0.9f, t));
                    if (t > snapAt) { snapEnd = t + 1.3f; snapAt = t + Random.Range(12f, 20f); }
                    float snap = t < snapEnd ? Mathf.Sin(Mathf.Clamp01(1f - (snapEnd - t) / 1.3f) * Mathf.PI) * 0.35f : 0f;
                    float jawOpen = Mathf.Max(roar, snap);
                    CreatureJaw = jawOpen;
                    CreatureFlap = flap;

                    // Near the windows the Hexfin rolls its back toward the HQ, so the player sees the wings' faces, not
                    // their edges (the serpent stays upright: its sails read from the side).
                    float passW = 1f - Smooth01(150f, 520f, chestToPass);
                    Vector3 toHq = hqCenter - pos[3];
                    toHq.y = 0f;
                    toHq = toHq.sqrMagnitude > 1f ? toHq.normalized : Vector3.zero;

                    // Bone rotations are eased (critically damped toward the target), so tiny path wiggles never jitter.
                    float ease = 1f - Mathf.Exp(-dt * 9f);
                    for (int i = 0; i < ns; i++)
                    {
                        Vector3 fwd;
                        if (i == 0)
                        {
                            // The head looks along the path ahead and leads into turns.
                            Vector3 look = trail != null ? trail.At(headArc - restDist[0] * scale + 45f) : CreaturePoint(route, headD - restDist[0] * scale + 45f);
                            fwd = Vector3.Lerp(look - pos[0], pos[0] - pos[1], 0.35f);
                            fwd = Quaternion.AngleAxis(Mathf.Clamp(turns[0], -30f, 30f) * 0.6f, Vector3.up) * fwd;
                            if (prof.headTrack > 0f && fwd.sqrMagnitude > 1e-6f)
                            {
                                Vector3 toL = ListenerPos - pos[0];
                                if (toL.sqrMagnitude > 1f) fwd = Vector3.RotateTowards(fwd.normalized, toL.normalized, prof.headTrack * passW * 22f * Mathf.Deg2Rad, 0f); // <= ~18 deg: the neck takes it smoothly
                            }
                            // The skull turns at most HeadTurnMax off the neck line (more stretched the neck between two bones).
                            Vector3 neck = pos[0] - pos[Mathf.Clamp(prof.headBones, 1, ns - 1)];
                            if (neck.sqrMagnitude > 1e-6f && fwd.sqrMagnitude > 1e-6f) fwd = Vector3.RotateTowards(neck.normalized, fwd.normalized, HeadTurnMax * Mathf.Deg2Rad, 0f);
                        }
                        else if (i < ns - 1) fwd = pos[i - 1] - pos[i + 1];
                        else fwd = pos[i - 1] - pos[i];
                        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
                        fwd.Normalize();
                        float bank = Mathf.Clamp(-turns[i] * prof.bankGain, -prof.bankMax, prof.bankMax); // Hexfin: with a 32° beat the wing tip drops ≤ sin(54°)·half span
                        if (prof.rollAmp > 0f) bank += prof.rollAmp * Mathf.Sin(t * prof.rollFreq - restDist[i] * 0.02f);
                        Vector3 up = Quaternion.AngleAxis(bank, fwd) * Vector3.up;
                        up = (up + toHq * (prof.showBack * passW)).normalized;
                        Quaternion target = Quaternion.LookRotation(fwd, up);
                        if (i == 0) target *= Quaternion.Euler(-9f * roar, 0f, 0f); // head tips up to roar
                        rots[i] = first ? target : Quaternion.Slerp(rots[i], target, ease);
                    }
                    // Rigid skull: the spine bones inside the head ride with bone 0 (the jaw is a child of bone 0). A head bent
                    // across bones 0..2 while the jaw followed bone 0 alone tore the mouth corner open (owner: "the mouth breaks").
                    int hb = Mathf.Clamp(prof.headBones, 1, ns - 1);
                    for (int i = 1; i < hb; i++)
                    {
                        rots[i] = rots[0];
                        pos[i] = pos[0] + rots[0] * new Vector3(0f, 0f, -(restDist[i] - restDist[0]) * scale);
                    }
                    if (hb > 1 && CreatureRigidSpine)
                        for (int i = hb; i < ns; i++)
                        {
                            Vector3 dirSeg = pos[i] - pos[i - 1];
                            float seg = (restDist[i] - restDist[i - 1]) * scale;
                            pos[i] = pos[i - 1] + (dirSeg.sqrMagnitude > 1e-6f ? dirSeg.normalized : rots[i] * Vector3.back) * seg;
                        }
                    for (int i = 0; i < ns; i++) bones[i].SetPositionAndRotation(pos[i], rots[i]);
                    if (jaw >= 0) bones[jaw].localRotation = Quaternion.Euler(prof.jawDeg * jawOpen, 0f, 0f);

                    if (armed)
                    {
                        // ---- Scythe arms: a slow open / close, a flex with each servo sound, spread and raised on the roar.
                        // The rear pair follows 0.35 s later with smaller swings. ----
                        CreatureArmOpen = PoseArms(bones, armL, armR, t, ArmFlex(t - armFlexAt), roar, 1f, 0f);
                        if (armed2) PoseArms(bones, arm2L, arm2R, t, ArmFlex(t - armFlexAt - 0.35f), roar, 0.7f, 1.1f);
                    }

                    if (winged)
                    {
                        float beatAmp = Mathf.Lerp(prof.beatAmp, prof.beatAmpPass, passW); // shallower beats near buildings (clearance budget)
                        float rootA = Mathf.Lerp(9f + 2.5f * Mathf.Sin(t * 0.7f), beatAmp * Mathf.Cos(ph), flap);
                        float midA = Mathf.Lerp(-5f + 1.5f * Mathf.Sin(t * 0.9f + 0.6f), prof.midAmp * Mathf.Cos(ph - 0.6f), flap);
                        float tipA = Mathf.Lerp(5f + 3f * Mathf.Sin(t * 1.3f + 1f), prof.tipAmp * Mathf.Cos(ph - 1.1f), flap);
                        float sweep = Mathf.Lerp(-3f, 4f * Mathf.Sin(ph), flap); // small: the membrane is tied to the flank
                        bones[wingL].localRotation = Quaternion.Euler(0f, sweep, -rootA);
                        bones[wingL + 1].localRotation = Quaternion.Euler(0f, 0f, -midA);
                        bones[wingL + 2].localRotation = Quaternion.Euler(0f, 0f, -tipA);
                        bones[wingR].localRotation = Quaternion.Euler(0f, -sweep, rootA);
                        bones[wingR + 1].localRotation = Quaternion.Euler(0f, 0f, midA);
                        bones[wingR + 2].localRotation = Quaternion.Euler(0f, 0f, tipA);
                    }

                    // ---- Streamers ----
                    if (stCount > 0)
                    {
                        float flutter = prof.flutterAmp * scale;
                        for (int k = 0; k < stCount; k++)
                        {
                            float sideSign = (k & 1) == 0 ? 1f : -1f;
                            for (int j = 0; j < stN; j++)
                            {
                                int q = k * stN + j;
                                int i0 = stI0[q];
                                float u = stU[q];
                                Vector3 onBody = Vector3.Lerp(pos[i0] + rots[i0] * stLocal0[q], pos[i0 + 1] + rots[i0 + 1] * stLocal1[q], u);
                                Vector3 line = Vector3.Lerp(basePos[i0], basePos[i0 + 1], u);
                                Quaternion frame = Quaternion.Slerp(rots[i0], rots[i0 + 1], u);
                                Vector3 fUp = frame * Vector3.up, fRight = frame * Vector3.right;
                                float tj = j / (float)(stN - 1);
                                float amp = flutter * Mathf.Pow(tj, 1.5f);
                                Vector3 target = onBody - line
                                    + fRight * (sideSign * amp * Mathf.Sin(t * prof.flutterFreq - j * 0.8f + k * 1.7f))
                                    + fUp * (0.6f * amp * Mathf.Sin(t * prof.flutterFreq * 0.7f - j * 0.6f + k * 2.3f));
                                if (first || j == 0) stOff[q] = target;
                                else
                                {
                                    float rate = Mathf.Lerp(30f, 2.2f, Mathf.Pow(tj, 0.7f));
                                    stOff[q] = target + (stOff[q] - target) * Mathf.Exp(-dt * rate);
                                }
                                stPos[q] = line + stOff[q];
                                stLine[q] = line;
                                stUp[q] = fUp;
                            }
                            // Keep every segment at its rest length (a rope, not a spring): the eased offsets lag in world space,
                            // which stretched a segment to 2x and squeezed it to 1/4 in turns, so the tip whipped round (~1000 deg/s).
                            for (int j = 1; j < stN; j++)
                            {
                                int q = k * stN + j;
                                Vector3 seg = stPos[q] - stPos[q - 1];
                                float m = seg.magnitude;
                                Vector3 back = rots[stI0[q]] * Vector3.back;
                                Vector3 dirSeg = m > 1e-3f ? seg / m : back;
                                float along = Vector3.Dot(dirSeg, back);
                                if (along < 0.3f) dirSeg = (dirSeg + back * ((0.3f - along) * 2f)).normalized; // never folds forward
                                stPos[q] = stPos[q - 1] + dirSeg * stSeg[q];
                                stOff[q] = stPos[q] - stLine[q];
                            }
                            for (int j = 0; j < stN; j++)
                            {
                                int q = k * stN + j;
                                Vector3 fwd = j == 0 ? stPos[q] - stPos[q + 1] : j == stN - 1 ? stPos[q - 1] - stPos[q] : stPos[q - 1] - stPos[q + 1];
                                if (fwd.sqrMagnitude < 1e-6f) fwd = rots[0] * Vector3.forward;
                                Quaternion target = Quaternion.LookRotation(fwd, stUp[q]);
                                stRot[q] = first ? target : Quaternion.Slerp(stRot[q], target, 1f - Mathf.Exp(-dt * 14f));
                                bones[stFirst[k] + j].SetPositionAndRotation(stPos[q], stRot[q]);
                            }
                        }
                    }

                    // Fade in out of the haze at the start, out at the end: never a parked silhouette.
                    float fade = Smooth01(-lead, -lead + CreatureFadeMeters, headD) * (1f - Smooth01(endD - CreatureFadeMeters, endD, headD));
                    CreatureFade = fade;
                    smr.enabled = fade > 0.01f;
                    block.SetFloat(CreatureFadeId, fade);
                    // Veins / spots breathe; they flare while it roars.
                    block.SetFloat(CreatureGlowId, 0.88f + 0.12f * Mathf.Sin(t * 1.7f) + 0.5f * roar);
                    block.SetFloat(CreatureRoarId, roar);
                    block.SetFloat(CreatureThrustId, winged ? 0.35f + 0.65f * flap * Mathf.Max(0f, Mathf.Cos(ph)) : armed ? ArmFlex(t - armFlexAt) : 0f); // Sickleclaw: blade edges flare as the arms flex
                    smr.SetPropertyBlock(block);
                    first = false;

                    // ---- Voices follow the body; far away they are quieter (rolloff) and muffled (low-pass) ----
                    roarVoice.transform.position = pos[0];
                    moveVoice.transform.position = pos[3];
                    // Far away it must sound far (owner: a loud, bright call while it was a speck in the sky read as "it is right here").
                    float muffle = Smooth01(120f, 600f, CreatureDistance);
                    roarFilter.cutoffFrequency = Mathf.Lerp(16000f, prof.roarFarCutoff, Mathf.Sqrt(muffle));
                    moveFilter.cutoffFrequency = Mathf.Lerp(winged ? 4000f : 12000f, prof.moveFarCutoff, muffle);

                    // A distant call on the approach, then the big roar right at the closest pass (jaw in sync with the
                    // moment the sound reaches the player).
                    if (!farRoar && headD > route.passD - 700f)
                    {
                        farRoar = true;
                        float pitch = Random.Range(0.9f, 1f);
                        float travel = PlayCreatureVoice(ctx, roarVoice, roarClip, 0.5f, 0f, 5f, pitch);
                        if (travel >= 0f) { roarStart = t + travel + prof.jawOpenAt / pitch; roarEnd = t + travel + prof.jawCloseAt / pitch; }
                    }
                    if (!passRoar && headD > route.passD - 60f)
                    {
                        passRoar = true;
                        float travel = PlayCreatureVoice(ctx, roarVoice, roarClip, 1f, 0f, 1.5f, 1f, true);
                        if (travel >= 0f) { roarStart = t + travel + prof.jawOpenAt; roarEnd = t + travel + prof.jawCloseAt; }
                    }

                    // Its shadow crosses the HQ as it passes: the sunlight dims for a few seconds.
                    // (Skipped during a storm: the weather owns the sunlight then.)
                    if (sun && !shadowDone && headD > route.passD - 20f) { shadowDone = true; if (!IsRunning(EventKind.Weather)) StartCoroutine(SunDip(baseSun)); }

                    CreatureHeadPlanned = CreaturePoint(route, headD - restDist[0] * scale);
                    CreatureVoicePos = roarVoice.transform.position;
                    CreatureBodyPos = (pos[0] + pos[Mathf.Min(pos.Length - 1, 6)]) * 0.5f; // the news cam's aim (the root stays at the origin)
                    CreatureVisible = smr.isVisible;
                    watch.Stop();
                    cpuTotal += watch.Elapsed.TotalMilliseconds;
                    cpuFrames++;
                    CreatureCpuMs = (float)(cpuTotal / cpuFrames);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    // Test-only work, outside the measured CPU time.
                    if (CreatureMeasure && (cpuFrames % 3) == 0) MeasureCreatureClearance(smr);
                    if (dt > 0f)
                    {
                        TrackSmoothness(rots[3], dt);
                        if (stCount > 0) TrackTip(stRot[stN - 1], dt);
                    }
#endif
                    yield return null;
                }
            }
            finally
            {
                // Also on an exception: never leave it hanging in the sky (SkyCreatureGuard covers a killed coroutine).
                CreatureRoot = null;
                CreatureInspecting = false;
                CreatureFlap = 0f;
                CreatureJaw = 0f;
                CreatureFade = 0f;
                if (root) Destroy(root.gameObject);
            }
        }

        AudioSource CreatureVoice(Transform parent, string name, float minDistance, out AudioLowPassFilter filter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(src, TidyHero.Audio.GameAudio.Bus.Ambience);
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDistance;
            src.maxDistance = 9000f;
            src.dopplerLevel = 0f;
            filter = go.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 4000f;
            return src;
        }

        /// <summary>
        /// Plays on one of the creature's own voices after the speed-of-sound delay, through the foreground lane
        /// (<paramref name="force"/> plays it even if another event holds the lane). Returns the delay, or -1 if skipped.
        /// </summary>
        float PlayCreatureVoice(EventContext ctx, AudioSource voice, AudioClip clip, float vol, float extraDelay, float maxWait,
                                float pitch = 1f, bool force = false)
        {
            if (!clip) return -1f;
            float travel = Vector3.Distance(voice.transform.position, ListenerPos) / 343f + extraDelay;
            float start = BookLane(ctx?.id ?? 0, Time.time + travel, clip.length / pitch * 0.85f, maxWait);
            if (start < 0f)
            {
                if (!force) return -1f;
                start = Time.time + travel;
            }
            voice.Stop();
            voice.clip = clip;
            voice.pitch = pitch;
            voice.volume = vol * Vol; // Vol includes the player's Effects setting
            voice.PlayDelayed(Mathf.Max(0f, start - Time.time));
            return start - Time.time;
        }


        // =====================================================================
        // Route planning
        // =====================================================================

        /// <summary>
        /// Plans the flyby for <paramref name="side"/> at the current <see cref="crScale"/> / <see cref="crPlanSpan"/>. Around
        /// the HQ the first ring of city blocks is low and the towers behind it rise ~85-150 m above us, so the creature
        /// crosses in from far off to the side, swoops down into that open ring for the pass in front of the glass and climbs
        /// out again. Candidate passes (distance from the glass, shift along the facade, height) are scored by how much the
        /// path around the pass would have to be lifted over towers and by a clear view from inside; then the lift for the
        /// whole path is precomputed. Runs once per event (~10-30 ms).
        /// </summary>
        CreatureRoute PlanCreatureRoute(Vector3 side, float dir, float lead, float bodyLen, CreatureProfile prof)
        {
            var result = new CreatureRoute[1];
            IEnumerator it = PlanRouteIter(side, dir, lead, bodyLen, prof, crScale, crPlanSpan, result, 0f);
            while (it.MoveNext()) { }
            return result[0];
        }

        /// <summary>
        /// The planner as a coroutine with a per-frame budget (<paramref name="budgetMs"/> > 0: it yields whenever a frame's
        /// share is used up; 0 = runs to the end at once). It sets the shared planning state (scale, span, roof margin) again
        /// after every yield, so several sliced plans (the facade survey, an event) can interleave safely.
        /// (Perf: the old survey planned a whole facade per frame, 50-125 ms frames on the title screen.)
        /// </summary>
        IEnumerator PlanRouteIter(Vector3 side, float dir, float lead, float bodyLen, CreatureProfile prof, float scale, float planSpan,
                                  CreatureRoute[] result, float budgetMs)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            float needExtra = prof.needExtra;
            void Ctx() { crScale = scale; crPlanSpan = planSpan; crNeedExtra = needExtra; }
            Ctx();
            Vector3 o = FacadePoint(side);
            Vector3 a = Across(side) * dir;
            Vector3 eye = o - side * 6f + Vector3.up * 1.7f;
            float keep = CrSpan * 0.5f + 21f;
            // From the glass: the HQ envelope sticks out ~4 m past the facade, the keep-out pushes anything closer out.
            float d0 = keep + 8f;
            float[] dists = { d0, d0 + 12f, d0 + 26f, d0 + 42f, d0 + 62f };
            float[] shifts = { 0f, -45f, 45f, -90f, 90f };
            float[] heights = { 3f, 9f, 16f }; // our eye is at 1.7 m: through the glass the view up ends at the ceiling
            var route = new CreatureRoute
            {
                weavePhase = Random.value * 6.283f,
                risePhase = Random.value * 6.283f,
                liftStart = -lead - 60f,
                keep = keep,
                weaveAmp = prof.weaveAmp,
                weaveFreq = prof.weaveFreq,
                riseAmp = prof.riseAmp,
                riseFreq = prof.riseFreq,
            };

            float bestScore = float.MaxValue;
            PathCurve bestPath = null;
            Vector3 bestPass = o + side * (d0 + 20f) + Vector3.up * 20f;
            float bestPassD = 0f;
            foreach (float dd in dists)
            foreach (float sh in shifts)
            foreach (float y in heights)
            {
                if (budgetMs > 0f && sw.Elapsed.TotalMilliseconds > budgetMs) { yield return null; sw.Restart(); Ctx(); }
                Vector3 pass = o + side * dd + a * sh + Vector3.up * y;
                float score = Mathf.Abs(dd - d0) * 0.12f + Mathf.Abs(sh) * 0.05f + (y - 4f) * 0.6f;
                if (Occluded(eye, pass)) score += 1000f;
                if (WallsBetween(ListenerPos, pass)) score += 400f; // e.g. from the hall only the reception glass looks out
                if (score >= bestScore) continue;
                if (budgetMs > 0f && sw.Elapsed.TotalMilliseconds > budgetMs) { yield return null; sw.Restart(); Ctx(); }
                PathCurve path = CreaturePathFor(o, side, a, pass, bodyLen);
                float passD = ClosestOnPath(path, pass);
                float worst = 0f;
                for (float s = -bodyLen * 0.6f - 30f; s <= bodyLen * 0.6f + 30f; s += 12f)
                {
                    if (budgetMs > 0f && sw.Elapsed.TotalMilliseconds > budgetMs) { yield return null; sw.Restart(); Ctx(); }
                    Vector3 p = path.At(passD + s);
                    worst = Mathf.Max(worst, NeedY(p) - p.y);
                }
                score += Mathf.Max(0f, worst) * 4f;
                if (CreatureSmoothRoute)
                {
                    // The slope-limited lift ramps reach the pass from towers up to a few hundred m away: score the height
                    // they would add there (otherwise the "best" pass ended up 30-70 m above the windows).
                    float passLift = 0f;
                    for (float s = -480f; s <= 480f; s += 16f)
                    {
                        if (budgetMs > 0f && sw.Elapsed.TotalMilliseconds > budgetMs) { yield return null; sw.Restart(); Ctx(); }
                        passLift = Mathf.Max(passLift, PassLiftSample(path, passD, s));
                    }
                    score += passLift * 2f;
                }
                if (score < bestScore) { bestScore = score; bestPath = path; bestPass = pass; bestPassD = passD; }
            }
            route.path = bestPath ?? CreaturePathFor(o, side, a, bestPass, bodyLen);
            route.pass = bestPass;
            route.passD = bestPath != null ? bestPassD : ClosestOnPath(route.path, bestPass);

            IEnumerator lift = LiftIter(route, bodyLen, lead, sw, budgetMs, Ctx);
            while (lift.MoveNext()) yield return null;
            result[0] = route;
        }

        void BuildCreatureLift(CreatureRoute route, float bodyLen, float lead)
        {
            IEnumerator it = LiftIter(route, bodyLen, lead, System.Diagnostics.Stopwatch.StartNew(), 0f, null);
            while (it.MoveNext()) { }
        }

        /// <summary>Lift where towers are in the way (each body part samples its own point): dilate a little, then blur, so the
        /// dives and climbs stay smooth (read back with a cubic, see CreaturePoint). Sliced like <see cref="PlanRouteIter"/>.</summary>
        IEnumerator LiftIter(CreatureRoute route, float bodyLen, float lead, System.Diagnostics.Stopwatch sw, float budgetMs, Action ctx)
        {
            int n = Mathf.CeilToInt((route.path.Length + bodyLen + lead + 120f) / CreatureLiftStep) + 1;
            var raw = new float[n];
            var lift = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (budgetMs > 0f && sw.Elapsed.TotalMilliseconds > budgetMs) { yield return null; sw.Restart(); ctx?.Invoke(); }
                Vector3 p = CreaturePoint(route, route.liftStart + i * CreatureLiftStep);
                raw[i] = Mathf.Max(0f, NeedY(p) - p.y);
            }
            if (CreatureSmoothRoute) { route.lift = SmoothLift(raw); yield break; } // slope-limited, see CreatureTrail
            const int reach = 3, blur = 5; // (old profile, kept for measuring) dilate +-30 m, then blur +-50 m: the climb eases in over a body length (no pull-up
                                           // that a 100+ m animal can't follow), without lifting the pass itself
            var dil = new float[n];
            for (int i = 0; i < n; i++)
            {
                float m = 0f;
                for (int j = Mathf.Max(0, i - reach); j <= Mathf.Min(n - 1, i + reach); j++) m = Mathf.Max(m, raw[j]);
                dil[i] = m;
            }
            for (int i = 0; i < n; i++)
            {
                float sum = 0f;
                int c = 0;
                for (int j = Mathf.Max(0, i - blur); j <= Mathf.Min(n - 1, i + blur); j++) { sum += dil[j]; c++; }
                lift[i] = Mathf.Max(raw[i], sum / c);
            }
            route.lift = lift; // set at the end: CreaturePoint reads route.lift while it is being built
        }

        // ---- F9 inspect parade: a slow, close loop in front of the glass the player looks through, so the model can be
        // looked at (side on the way in, back and top in the banked U-turn, the head coming round, then away). ----
        bool creatureInspectNext;

        /// <summary>True while the current flight is an inspect parade (test hook).</summary>
        public bool CreatureInspecting { get; private set; }

        /// <summary>F9 / tests: this creature (0 Hexfin, 1 Sickleclaw, 2 Glimmerwhip) flies now, on the facade the player
        /// faces (queued if a creature is already in the sky). <paramref name="inspect"/> = the slow close parade.</summary>
        public void TriggerCreature(int kind, bool inspect = false)
        {
            CreatureForceKind = kind;
            creatureInspectNext = inspect;
            Trigger(EventKind.Creature);
        }

        CreatureRoute PlanInspectRoute(Vector3 side, float dir, float lead, float bodyLen)
        {
            Vector3 o = FacadePoint(side);
            Vector3 a = Across(side) * dir;
            float keep = CrSpan * 0.5f + 21f;
            float d = Mathf.Max(62f, keep + 8f);       // 60-90 m for the Hexfin and the eel, just outside the keep-out for the big one
            float rad = Mathf.Max(95f, CrSpan * 0.5f); // U-turn radius (at 70 m the 100+ m bodies bent at their joint limit)
            float yb = crNeedExtra * 0.6f; // the big one glides a little higher (legs and deep wing beats)
            Vector3 P(float along, float outward, float y) => o + a * along + side * (d + outward) + Vector3.up * (y + yb);
            // A few variants (further out, shifted along the facade): the one the smooth lift ramps raise least at the pass.
            float bestOut = 0f, bestShift = 0f, bestScore = float.MaxValue;
            if (CreatureSmoothRoute)
                foreach (float outAdd in new[] { 0f, 25f, 55f })
                foreach (float shift in new[] { 0f, -70f, 70f })
                {
                    PathCurve cand = InspectPath(P, rad, outAdd, shift);
                    float cd = ClosestOnPath(cand, P(shift, outAdd, 6f));
                    float lift = 0f;
                    for (float s = -480f; s <= 480f; s += 16f) lift = Mathf.Max(lift, PassLiftSample(cand, cd, s));
                    float score = lift * 2f + outAdd * 0.15f + Mathf.Abs(shift) * 0.05f;
                    if (score < bestScore) { bestScore = score; bestOut = outAdd; bestShift = shift; }
                }
            var route = new CreatureRoute
            {
                liftStart = -lead - 60f,
                keep = keep,
                path = InspectPath(P, rad, bestOut, bestShift),
            };
            route.pass = P(bestShift, bestOut, 6f);
            route.passD = ClosestOnPath(route.path, route.pass);
            route.paradeCenter = P(30f + bestShift, rad * 0.8f + bestOut, 12f);
            BuildCreatureLift(route, bodyLen, lead);
            return route;
        }

        static PathCurve InspectPath(Func<float, float, float, Vector3> P, float rad, float o, float a) => new(
            P(-1000f + a, 380f + o, 150f), P(-430f + a, 130f + o, 55f), P(-150f + a, 12f + o, 10f), P(a, o, 6f), P(90f + a, 18f + o, 8f),
            P(90f + rad + a, 30f + rad * 0.9f + o, 16f), P(70f + a, 40f + rad * 1.9f + o, 26f), P(-60f + a, 30f + rad * 1.7f + o, 26f),
            P(-170f + a, 40f + rad * 1.4f + o, 30f), P(-520f + a, 200f + rad + o, 90f), P(-1100f + a, 420f + rad + o, 170f));

        /// <summary>Height the slope-limited lift ramp of a tower at path distance passD + s would leave at the pass (0 if none).</summary>
        float PassLiftSample(PathCurve path, float passD, float s)
        {
            Vector3 p = PathExtended(path, passD + s);
            float need = NeedY(p) - p.y;
            return need > 0f ? Mathf.Max(0f, need + LiftMargin - LiftSlope * Mathf.Abs(s)) : 0f;
        }

        /// <summary>
        /// In from far off to one side (it crosses the view instead of hanging in it), down into the open ring for the pass,
        /// out to the other side and away. The ends lie ~1 km along the facade, well outside the window's view.
        /// </summary>
        static PathCurve CreaturePathFor(Vector3 o, Vector3 side, Vector3 a, Vector3 pass, float bodyLen)
        {
            float passOut = Vector3.Dot(pass - o, side);
            float passY = pass.y;
            Vector3 along = a * Vector3.Dot(pass - o, a);
            float flat = Mathf.Max(90f, bodyLen * 1.1f);
            return new PathCurve(
                o + side * (passOut + 280f) + along - a * 1050f + Vector3.up * (passY + 160f),
                o + side * (passOut + 140f) + along - a * 450f + Vector3.up * (passY + 110f),
                o + side * (passOut + 8f) + along - a * flat + Vector3.up * (passY + 6f),
                pass,
                o + side * (passOut + 8f) + along + a * flat + Vector3.up * (passY + 8f),
                o + side * (passOut + 150f) + along + a * 460f + Vector3.up * (passY + 120f),
                o + side * (passOut + 300f) + along + a * 1100f + Vector3.up * (passY + 175f));
        }

        static float ClosestOnPath(PathCurve path, Vector3 point)
        {
            float bestD = 0f, bestDist = float.MaxValue;
            for (float d = 0f; d <= path.Length; d += 16f) // coarse, then refined around the best (4x cheaper than every 4 m)
            {
                float dist = (path.At(d) - point).sqrMagnitude;
                if (dist < bestDist) { bestDist = dist; bestD = d; }
            }
            float c0 = bestD;
            for (float d = Mathf.Max(0f, c0 - 16f); d <= Mathf.Min(path.Length, c0 + 16f); d += 2f)
            {
                float dist = (path.At(d) - point).sqrMagnitude;
                if (dist < bestDist) { bestDist = dist; bestD = d; }
            }
            return bestD;
        }

        /// <summary>Lowest safe height for the creature's center at this point: body and inner wings clear the roofs
        /// within 0.3 span, the wing tips (also at the bottom of a pass-damped downstroke) within 0.6 span.</summary>
        float NeedY(Vector3 p)
        {
            float need = float.MinValue;
            float span = CrSpan;
            int n = Mathf.Min(cityBoxMin.Length, cityBoxMax.Length);
            for (int i = 0; i < n; i++)
            {
                Vector3 mn = cityBoxMin[i], mx = cityBoxMax[i];
                if (mx.y < p.y - 40f) continue;
                float dx = Mathf.Max(0f, Mathf.Max(mn.x - p.x, p.x - mx.x));
                float dz = Mathf.Max(0f, Mathf.Max(mn.z - p.z, p.z - mx.z));
                float h = Mathf.Sqrt(dx * dx + dz * dz);
                if (h < span * 0.3f + 8f) need = Mathf.Max(need, mx.y + 38f);
                else if (h < span * 0.6f + 8f) need = Mathf.Max(need, mx.y + 24f + span * 0.25f);
            }
            return need > float.MinValue ? need + crNeedExtra : need;
        }

        /// <summary>True if an HQ wall (not glass) stands between the player and the point.</summary>
        static bool WallsBetween(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            int n = Physics.RaycastNonAlloc(from, dir.normalized, wallHits, Mathf.Min(dir.magnitude, 60f), ~((1 << 8) | (1 << 9) | (1 << 2)), QueryTriggerInteraction.Ignore); // not items, player, ignore-raycast
            for (int i = 0; i < n; i++)
            {
                string name = wallHits[i].collider.name;
                if (name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) < 0 && name.IndexOf("cam", StringComparison.OrdinalIgnoreCase) < 0)
                    return true;
            }
            return false;
        }

        static readonly RaycastHit[] wallHits = new RaycastHit[16];

        bool Occluded(Vector3 from, Vector3 to)
        {
            var ray = new Ray(from, (to - from).normalized);
            float len = Vector3.Distance(from, to);
            Vector3 lo = Vector3.Min(from, to), hi = Vector3.Max(from, to);
            int n = Mathf.Min(cityBoxMin.Length, cityBoxMax.Length);
            for (int i = 0; i < n; i++)
            {
                Vector3 mn = cityBoxMin[i], mx = cityBoxMax[i]; // cheap reject: boxes off the segment's bounds (most of the city)
                if (mx.x < lo.x || mn.x > hi.x || mx.y < lo.y || mn.y > hi.y || mx.z < lo.z || mn.z > hi.z) continue;
                var b = new Bounds();
                b.SetMinMax(cityBoxMin[i], cityBoxMax[i]);
                if (b.IntersectRay(ray, out float hit) && hit < len) return true;
            }
            return false;
        }

        static float Smooth01(float a, float b, float x)
        {
            float k = Mathf.Clamp01((x - a) / (b - a));
            return k * k * (3f - 2f * k);
        }

        /// <summary>The path (extended straight past both ends), a slow weave and swell away from the pass, a smooth
        /// keep-out around our tower and the precomputed lift over towers. Everything here is at least C1 in d, so the
        /// body never kinks or steps.</summary>
        static Vector3 CreaturePoint(CreatureRoute route, float d)
        {
            PathCurve path = route.path;
            Vector3 p = PathExtended(path, d);
            Vector3 tangent = PathExtended(path, d + 8f) - PathExtended(path, d - 8f);
            tangent.y = 0f;
            Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
            float free = Smooth01(250f, 700f, Mathf.Abs(d - route.passD)); // steady line past the windows
            p += (right * (route.weaveAmp * Mathf.Sin(d * route.weaveFreq + route.weavePhase))
                + Vector3.up * (route.riseAmp * Mathf.Sin(d * route.riseFreq + route.risePhase))) * free;

            // Keep-out around our own tower (overhangs and dome included): half the span + 21 m, horizontally, with a
            // soft knee (no kink when the path starts to be pushed).
            {
                float keep = route.keep;
                const float knee = 25f;
                float cx = Mathf.Clamp(p.x, HqMin.x, HqMax.x), cz = Mathf.Clamp(p.z, HqMin.z, HqMax.z);
                var off = new Vector2(p.x - cx, p.z - cz);
                float dist = off.magnitude;
                if (dist < 1e-3f) { off = new Vector2(p.x - (HqMin.x + HqMax.x) * 0.5f, p.z - (HqMin.z + HqMax.z) * 0.5f); dist = 0f; }
                float x = keep - dist;
                float push = x >= knee ? x : x > -knee ? (x + knee) * (x + knee) / (4f * knee) : 0f;
                float above = Smooth01(HqMax.y + 15f, HqMax.y + keep + 10f, p.y);
                push *= 1f - above;
                if (push > 0f && off.sqrMagnitude > 1e-6f)
                {
                    Vector2 nrm = off.normalized;
                    p.x += nrm.x * push;
                    p.z += nrm.y * push;
                }
            }

            if (route.lift != null && route.lift.Length > 1)
            {
                float[] L = route.lift;
                float f = Mathf.Clamp((d - route.liftStart) / CreatureLiftStep, 0f, L.Length - 1.001f);
                int i1 = Mathf.FloorToInt(f);
                float u = f - i1;
                float p0 = L[Mathf.Max(0, i1 - 1)], p1 = L[i1], p2 = L[Mathf.Min(L.Length - 1, i1 + 1)], p3 = L[Mathf.Min(L.Length - 1, i1 + 2)];
                float cub = 0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u + (-p0 + 3f * p1 - 3f * p2 + p3) * u * u * u);
                p.y += Mathf.Max(0f, cub);
            }
            return p;
        }

        static Vector3 PathExtended(PathCurve path, float d)
        {
            if (d < 0f)
            {
                Vector3 a = path.At(0f), b = path.At(10f);
                return a + (a - b).normalized * -d;
            }
            if (d > path.Length)
            {
                Vector3 a = path.At(path.Length), b = path.At(path.Length - 10f);
                return a + (a - b).normalized * (d - path.Length);
            }
            return path.At(d);
        }
    }
}
