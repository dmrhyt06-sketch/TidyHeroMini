using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.World
{
    public partial class WorldEventDirector
    {
        // =====================================================================
        // Birds: a city flock of cartoon pigeons or gulls
        // =====================================================================
        //
        // One shared mesh (CityBirdMesh), one material (Resources/Shaders/CityBird.shader, GPU instanced); every bird is a
        // MeshRenderer whose property block carries its wing joint angles, head bob, tail spread and variant palette. The
        // CPU only moves 20-48 transforms and writes 3 vectors per bird per frame (no allocations).

        sealed class BirdLook
        {
            public string name;
            public Color body, belly, head, wing, tip, accent, beak, eye;
            public Vector4 shape;   // span scale, tip start, tail band, neck band
            public Vector4 pattern; // wing bars, checker, mirror spot, bill spot
            public Vector2 beakTail; // beak length, tail length
            public float scale, radius, flapHz, amp, dihedral, foldElbow, foldWrist;
            public Vector2 flapTime, glideTime;
            public float glideShoulder, glideElbow, glideWrist, glideSweepS, glideSweepE, glideSweepW;
        }

        static Color Hx(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        // Lavender-grey / cream bodies, mid values; the only accents are an iridescent neck band and the gull's
        // yellow bill with a red spot. No near-black: the darkest feather (gull tip) is a plum at V ~50 %.
        static readonly BirdLook[] BirdLooks =
        {
            new BirdLook
            {
                name = "Slate pigeon",
                body = Hx("#8F8BB0"), belly = Hx("#BDB8D4"), head = Hx("#6F6A96"), wing = Hx("#A9A5C9"), tip = Hx("#615B88"),
                accent = Hx("#4FA39C"), beak = Hx("#E6C2A8"), eye = Hx("#EE8E40"),
                shape = new Vector4(1f, 0.72f, 0.24f, 0.9f), pattern = new Vector4(1f, 0f, 0f, 0f), beakTail = new Vector2(0.9f, 1f),
                scale = 1.35f, radius = 0.43f, flapHz = 5.2f, amp = 50f, dihedral = 10f, foldElbow = 26f, foldWrist = 62f,
                flapTime = new Vector2(1.4f, 3.2f), glideTime = new Vector2(0.6f, 1.4f),
                glideShoulder = 24f, glideElbow = -4f, glideWrist = -8f, glideSweepS = 4f, glideSweepE = -6f, glideSweepW = 14f,
            },
            new BirdLook
            {
                name = "Cinnamon pigeon",
                body = Hx("#D8CCB4"), belly = Hx("#EEE5D2"), head = Hx("#A99DBB"), wing = Hx("#C69C7E"), tip = Hx("#7E5C66"),
                accent = Hx("#8C6BB5"), beak = Hx("#E6C2A8"), eye = Hx("#EE8E40"),
                shape = new Vector4(1f, 0.74f, 0.2f, 0.75f), pattern = new Vector4(0f, 1f, 0f, 0f), beakTail = new Vector2(0.9f, 1f),
                scale = 1.3f, radius = 0.43f, flapHz = 5.6f, amp = 52f, dihedral = 10f, foldElbow = 26f, foldWrist = 62f,
                flapTime = new Vector2(1.2f, 3f), glideTime = new Vector2(0.6f, 1.3f),
                glideShoulder = 24f, glideElbow = -4f, glideWrist = -8f, glideSweepS = 4f, glideSweepE = -6f, glideSweepW = 14f,
            },
            new BirdLook
            {
                name = "Pale pigeon",
                body = Hx("#ADA8C8"), belly = Hx("#D2CEE2"), head = Hx("#817BA6"), wing = Hx("#C4C0DA"), tip = Hx("#6A6492"),
                accent = Hx("#9A70B8"), beak = Hx("#E6C2A8"), eye = Hx("#EE8E40"),
                shape = new Vector4(1.05f, 0.73f, 0.24f, 0.8f), pattern = new Vector4(1f, 0f, 0f, 0f), beakTail = new Vector2(0.9f, 1.05f),
                scale = 1.3f, radius = 0.44f, flapHz = 5f, amp = 50f, dihedral = 10f, foldElbow = 26f, foldWrist = 62f,
                flapTime = new Vector2(1.4f, 3.2f), glideTime = new Vector2(0.6f, 1.5f),
                glideShoulder = 22f, glideElbow = -4f, glideWrist = -8f, glideSweepS = 4f, glideSweepE = -6f, glideSweepW = 14f,
            },
            new BirdLook
            {
                name = "Gull",
                body = Hx("#F0EBE0"), belly = Hx("#F6F2E9"), head = Hx("#F2EEE5"), wing = Hx("#A7A5C7"), tip = Hx("#5B5381"),
                accent = Hx("#F0EBE0"), beak = Hx("#F0C63E"), eye = Hx("#F2D86B"),
                shape = new Vector4(1.55f, 0.8f, 0f, 0f), pattern = new Vector4(0f, 0f, 1f, 1f), beakTail = new Vector2(1.5f, 1.1f),
                scale = 1.5f, radius = 0.62f, flapHz = 2.9f, amp = 36f, dihedral = 6f, foldElbow = 20f, foldWrist = 48f,
                flapTime = new Vector2(0.9f, 1.8f), glideTime = new Vector2(1.6f, 3.6f),
                glideShoulder = 12f, glideElbow = -2f, glideWrist = -16f, glideSweepS = 2f, glideSweepE = -12f, glideSweepW = 28f,
            },
        };

        sealed class Bird
        {
            public Transform root;
            public MeshRenderer renderer;
            public MaterialPropertyBlock block;
            public BirdLook look;
            public Vector3 offset;
            public float lag, seed, flapPhase, flapHz, glide, glideTarget, timer, bank, swayAmp, scale, radius;
        }

        const int FlockPool = 48;
        readonly List<Bird> flock = new();
        Transform flockRoot;
        Material birdRuntimeMaterial;
        readonly Vector3[] birdPos = new Vector3[FlockPool];
        readonly Quaternion[] birdRot = new Quaternion[FlockPool];
        readonly float[] birdSize = new float[FlockPool];
        int flockActive;
        static readonly System.Diagnostics.Stopwatch BirdWatch = new();

        static readonly int IdWingA = Shader.PropertyToID("_WingA"), IdWingB = Shader.PropertyToID("_WingB"),
            IdShape = Shader.PropertyToID("_Shape"), IdPat = Shader.PropertyToID("_Pat"), IdLook = Shader.PropertyToID("_Look"),
            IdBody = Shader.PropertyToID("_ColBody"), IdBelly = Shader.PropertyToID("_ColBelly"), IdHead = Shader.PropertyToID("_ColHead"),
            IdWing = Shader.PropertyToID("_ColWing"), IdTip = Shader.PropertyToID("_ColTip"), IdAccent = Shader.PropertyToID("_ColAccent"),
            IdBeak = Shader.PropertyToID("_ColBeak"), IdEye = Shader.PropertyToID("_ColEye");

        // ---- test hooks ----
        /// <summary>Birds flying in the current flock (0 when no flock is out).</summary>
        public int BirdCount => flockRoot && flockRoot.gameObject.activeSelf ? flockActive : 0;
        public Transform FlockRoot => flockRoot;
        /// <summary>CPU time of the last flock update (all birds, ms).</summary>
        public float BirdCpuMs { get; private set; }
        /// <summary>Smallest gap between two birds' wing circles in the last frame (m, negative = overlapping).</summary>
        public float BirdMinGap { get; private set; }
        /// <summary>-1 = random, 0 = force a pigeon flock, 1 = force gulls (tests).</summary>
        public int BirdForceKind { get; set; } = -1;

        void BuildFlock()
        {
            flockRoot = new GameObject("Flock").transform;
            flockRoot.SetParent(transform, false);
            birdRuntimeMaterial = BirdMaterial();
            Mesh mesh = CityBirdMesh.Get();

            for (int i = 0; i < FlockPool; i++)
            {
                var go = new GameObject("Bird");
                go.transform.SetParent(flockRoot, false);
                var b = new Bird { root = go.transform, block = new MaterialPropertyBlock() };
                b.renderer = BirdRenderer(go, mesh);
                flock.Add(b);
            }
            flockRoot.gameObject.SetActive(false);
        }

        Material BirdMaterial()
        {
            Shader sh = Resources.Load<Shader>("Shaders/CityBird");
            if (sh && sh.isSupported) return new Material(sh) { name = "CityBird", enableInstancing = true };
            Debug.LogWarning("Birds: CityBird shader missing, using the plain bird material.");
            return birdMaterial;
        }

        MeshRenderer BirdRenderer(GameObject go, Mesh mesh)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = birdRuntimeMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.allowOcclusionWhenDynamic = false;
            return r;
        }

        static void ApplyLook(MaterialPropertyBlock block, BirdLook l)
        {
            block.SetColor(IdBody, l.body);
            block.SetColor(IdBelly, l.belly);
            block.SetColor(IdHead, l.head);
            block.SetColor(IdWing, l.wing);
            block.SetColor(IdTip, l.tip);
            block.SetColor(IdAccent, l.accent);
            block.SetColor(IdBeak, l.beak);
            block.SetColor(IdEye, l.eye);
            block.SetVector(IdShape, l.shape);
            block.SetVector(IdPat, l.pattern);
            block.SetVector(IdLook, new Vector4(l.beakTail.x, l.beakTail.y, 0f, 0f));
        }

        /// <summary>Picks pigeons (3 looks mixed) or gulls, a count and non-overlapping offsets for this run.</summary>
        void SetupFlock()
        {
            bool gulls = BirdForceKind >= 0 ? BirdForceKind == 1 : Random.value < 0.35f;
            flockActive = gulls ? Random.Range(16, 23) : Random.Range(34, FlockPool + 1);
            Vector3 box = gulls ? new Vector3(12f, 4.5f, 14f) : new Vector3(9f, 3.5f, 14f); // x, y half sizes; z = lag range

            for (int i = 0; i < FlockPool; i++)
            {
                Bird b = flock[i];
                bool on = i < flockActive;
                b.root.gameObject.SetActive(on);
                if (!on) continue;

                float roll = Random.value;
                b.look = gulls ? BirdLooks[3] : BirdLooks[roll < 0.5f ? 0 : roll < 0.75f ? 1 : 2];
                b.scale = b.look.scale * Random.Range(0.92f, 1.08f);
                b.radius = b.look.radius * b.scale;
                b.flapHz = b.look.flapHz * Random.Range(0.9f, 1.1f);
                b.flapPhase = Random.Range(0f, Mathf.PI * 2f);
                b.seed = Random.Range(0f, 50f);
                b.glideTarget = Random.value < 0.3f ? 1f : 0f;
                b.glide = b.glideTarget;
                b.timer = Random.Range(0.2f, 2f);
                b.bank = 0f;
                b.swayAmp = Random.Range(0.25f, 0.6f);

                // Poisson-style rejection: offsets (x, y, lag) never closer than two wing spans (+ margin).
                Vector3 best = Vector3.zero;
                float bestGap = float.MinValue;
                for (int tries = 0; tries < 40; tries++)
                {
                    var c = new Vector3(Random.Range(-box.x, box.x), Random.Range(-box.y, box.y), Random.Range(0f, box.z));
                    float gap = float.MaxValue;
                    for (int j = 0; j < i; j++)
                    {
                        Bird o = flock[j];
                        var oc = new Vector3(o.offset.x, o.offset.y, o.lag);
                        gap = Mathf.Min(gap, Vector3.Distance(c, oc) - (b.radius + o.radius) * 2.2f);
                    }
                    if (gap > bestGap) { bestGap = gap; best = c; }
                    if (gap > 0f) break;
                }
                b.offset = new Vector3(best.x, best.y, 0f);
                b.lag = best.z;

                ApplyLook(b.block, b.look);
            }
        }

        IEnumerator BirdsEvent(EventContext ctx)
        {
            if (birdsBusy) yield break;
            birdsBusy = true;

            // The whole flight stays inside this event's facade sector, at least 20 m from the glass.
            Vector3 side = ctx.side;
            float dir = Random.value < 0.5f ? -1f : 1f;
            float pass = Random.Range(20f, 34f), alt = Random.Range(-4f, 8f);
            var path = new PathCurve(
                SectorPoint(side, 150f, -0.95f * dir, alt + 15f),
                SectorPoint(side, pass + 18f, -0.45f * dir, alt),
                SectorPoint(side, pass, 0.35f * dir, alt + Random.Range(-3f, 5f)),
                SectorPoint(side, 240f, 0.95f * dir, alt + 35f));
            const float speed = 13f;

            SetupFlock();
            flockRoot.gameObject.SetActive(true);
            LoopSound sound = StartLoop(ctx, flockRoot.gameObject, flockClip, 0.55f, 8f, 160f, 0.3f, 1);

            float t = 0f, total = path.Length / speed + 16f / speed + 1f;
            while (t < total)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.05f);
                t += Time.deltaTime;
                float lead = t * speed;
                flockRoot.position = path.At(lead - 7f);
                UpdateFlock(path, lead, speed, t, dt);
                sound.fade = Mathf.Clamp01((total - t) / 3f) * Mathf.Clamp01(t / 2f);
                yield return null;
            }

            StopLoop(sound);
            flockRoot.gameObject.SetActive(false);
            birdsBusy = false;
        }

        void UpdateFlock(PathCurve path, float lead, float speed, float t, float dt)
        {
            BirdWatch.Restart();
            Vector3 cam = ListenerPos;
            float ease = 1f - Mathf.Exp(-5f * dt), bankEase = 1f - Mathf.Exp(-3f * dt);

            for (int i = 0; i < flockActive; i++)
            {
                Bird b = flock[i];
                BirdLook l = b.look;
                float d = lead - b.lag;
                Vector3 tan = path.Tangent(d), ahead = path.Tangent(d + 5f);
                Quaternion frame = Quaternion.LookRotation(tan);

                // Banking into the turn (+ a slow personal wobble).
                float turn = -Vector2.SignedAngle(new Vector2(tan.x, tan.z), new Vector2(ahead.x, ahead.z)) / 5f * speed; // deg/s, + = right
                float bankTarget = Mathf.Clamp(-turn * 0.8f, -40f, 40f) + Mathf.Sin(t * 0.9f + b.seed) * 6f;
                b.bank = Mathf.Lerp(b.bank, bankTarget, bankEase);

                // Flap bursts and glides; flap while climbing, glide on the way down.
                b.timer -= dt;
                if (b.timer <= 0f)
                {
                    bool toGlide = b.glideTarget < 0.5f;
                    b.glideTarget = toGlide ? 1f : 0f;
                    b.timer = toGlide ? Random.Range(l.glideTime.x, l.glideTime.y) : Random.Range(l.flapTime.x, l.flapTime.y);
                }
                float want = b.glideTarget;
                if (tan.y > 0.1f) want = 0f;
                else if (tan.y < -0.08f) want = Mathf.Max(want, 0.8f);
                b.glide = Mathf.Lerp(b.glide, want, ease);
                float flapW = 1f - b.glide;
                b.flapPhase = Mathf.Repeat(b.flapPhase + dt * b.flapHz * Mathf.PI * 2f * Mathf.Lerp(1f, 0.5f, b.glide), Mathf.PI * 2f);

                float s = Mathf.Sin(b.flapPhase), c = Mathf.Cos(b.flapPhase);
                Vector3 sway = new(Mathf.Sin(t * 0.7f + b.seed) * b.swayAmp, Mathf.Sin(t * 1.1f + b.seed * 2f) * b.swayAmp * 0.5f, 0f);
                Vector3 pos = path.At(d) + frame * (b.offset + sway);
                pos += Vector3.up * (-s * 0.035f * b.scale * flapW); // the body lifts on the downstroke

                float distScale = Mathf.Clamp(Mathf.Sqrt(Vector3.Distance(pos, cam) / 45f), 1f, 1.8f); // stays readable far out
                birdPos[i] = pos;
                birdRot[i] = frame * Quaternion.Euler(0f, 0f, b.bank);
                birdSize[i] = b.scale * distScale;

                // Wing: shoulder leads, elbow and wrist follow; on the upstroke the forearm and hand fold back (the "M").
                float up = Mathf.Max(0f, c);
                up = up * up * (3f - 2f * up);
                float sh = Mathf.Lerp(l.dihedral + l.amp * s, l.glideShoulder, b.glide);
                float el = Mathf.Lerp(l.amp * 0.35f * Mathf.Sin(b.flapPhase - 0.7f), l.glideElbow, b.glide);
                float wr = Mathf.Lerp(l.amp * 0.5f * Mathf.Sin(b.flapPhase - 1.3f), l.glideWrist, b.glide);
                float sS = Mathf.Lerp(4f + up * 6f, l.glideSweepS, b.glide);
                float sE = Mathf.Lerp(-up * l.foldElbow, l.glideSweepE, b.glide);
                float sW = Mathf.Lerp(up * l.foldWrist, l.glideSweepW, b.glide);
                float headBob = 0.009f * Mathf.Sin(b.flapPhase + 1.2f) * flapW + 0.004f * Mathf.Sin(t * 2.3f + b.seed) * b.glide;
                float tail = 1f + 0.3f * b.glide + Mathf.Abs(b.bank) / 40f * 0.25f;

                const float r = Mathf.Deg2Rad;
                b.block.SetVector(IdWingA, new Vector4(sh * r, el * r, wr * r, sS * r));
                b.block.SetVector(IdWingB, new Vector4(sE * r, sW * r, headBob, tail));
            }

            // Separation: no two birds' wing circles overlap, whatever the curve, offsets and sway do.
            float minGap = float.MaxValue;
            for (int i = 0; i < flockActive; i++)
                for (int j = i + 1; j < flockActive; j++)
                {
                    float ri = flock[i].radius / flock[i].scale * birdSize[i], rj = flock[j].radius / flock[j].scale * birdSize[j];
                    float need = (ri + rj) * 1.15f;
                    Vector3 delta = birdPos[j] - birdPos[i];
                    float dist = delta.magnitude;
                    if (dist < need)
                    {
                        Vector3 push = (dist > 1e-4f ? delta / dist : Vector3.right) * ((need - dist) * 0.5f);
                        birdPos[i] -= push;
                        birdPos[j] += push;
                    }
                }
            for (int i = 0; i < flockActive; i++)
            {
                Bird b = flock[i];
                Vector3 p = KeepOutsideHq(birdPos[i], 3f); // never inside the building
                birdPos[i] = p;
                b.root.SetPositionAndRotation(p, birdRot[i]);
                b.root.localScale = new Vector3(birdSize[i], birdSize[i], birdSize[i]);
                b.renderer.SetPropertyBlock(b.block);
            }
            for (int i = 0; i < flockActive; i++)
                for (int j = i + 1; j < flockActive; j++)
                {
                    float ri = flock[i].radius / flock[i].scale * birdSize[i], rj = flock[j].radius / flock[j].scale * birdSize[j];
                    minGap = Mathf.Min(minGap, Vector3.Distance(birdPos[i], birdPos[j]) - ri - rj);
                }
            BirdMinGap = flockActive > 1 ? minGap : 0f;
            BirdWatch.Stop();
            BirdCpuMs = (float)BirdWatch.Elapsed.TotalMilliseconds;
        }

        /// <summary>
        /// Test hook: a standalone bird of look <paramref name="look"/> (0 slate, 1 cinnamon, 2 pale pigeon, 3 gull) frozen
        /// at a flap phase (radians) or glide (1), for close inspection renders. The caller destroys it.
        /// </summary>
        public GameObject CreateInspectionBird(Vector3 pos, Quaternion rot, int look, float flapPhase, float glide, float scale = -1f)
        {
            if (!birdRuntimeMaterial) birdRuntimeMaterial = BirdMaterial();
            BirdLook l = BirdLooks[Mathf.Clamp(look, 0, BirdLooks.Length - 1)];
            var go = new GameObject("Bird (inspection)");
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = Vector3.one * (scale > 0f ? scale : l.scale);
            MeshRenderer rend = BirdRenderer(go, CityBirdMesh.Get());
            var block = new MaterialPropertyBlock();
            ApplyLook(block, l);
            float s = Mathf.Sin(flapPhase), c = Mathf.Max(0f, Mathf.Cos(flapPhase));
            float up = c * c * (3f - 2f * c);
            const float r = Mathf.Deg2Rad;
            float sh = Mathf.Lerp(l.dihedral + l.amp * s, l.glideShoulder, glide);
            float el = Mathf.Lerp(l.amp * 0.35f * Mathf.Sin(flapPhase - 0.7f), l.glideElbow, glide);
            float wr = Mathf.Lerp(l.amp * 0.5f * Mathf.Sin(flapPhase - 1.3f), l.glideWrist, glide);
            float sS = Mathf.Lerp(4f + up * 6f, l.glideSweepS, glide);
            float sE = Mathf.Lerp(-up * l.foldElbow, l.glideSweepE, glide);
            float sW = Mathf.Lerp(up * l.foldWrist, l.glideSweepW, glide);
            block.SetVector(IdWingA, new Vector4(sh * r, el * r, wr * r, sS * r));
            block.SetVector(IdWingB, new Vector4(sE * r, sW * r, 0f, 1f + 0.3f * glide));
            rend.SetPropertyBlock(block);
            return go;
        }
    }
}
