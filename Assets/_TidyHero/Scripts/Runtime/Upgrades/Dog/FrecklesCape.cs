using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Upgrades.Dog
{
    /// <summary>
    /// The teal cape: a Verlet cloth pinned around the collar, eased toward a draped rest shape over the shoulders and back,
    /// streaming back when he moves. Kept off the body by a capsule and a few spheres.
    /// Simulated in the body's own space: the collar row is exactly on him every rendered frame (the old world-space cloth
    /// stepped at 60 Hz without interpolation, so at 90+ fps the pinned row and the body slid apart and snapped back while he
    /// ran). His world motion reaches the cloth only as limited inertia (part of each frame's move and turn, capped
    /// speed/turn rate), so a start, a stop, a turn or a teleport swings it but can never fling it.
    /// Fixed 60 Hz steps with render interpolation, capped point speed, two relaxation passes, collision last (nothing
    /// pokes through). On top: a gentle "float" animation of the rest targets: a slow wave rolling down the cape while he
    /// stands, a sway while he trots, streaming and a quick hem flutter while he gallops.
    /// Arrays allocated once, one dynamic mesh: teal outside, cream lining and cream edge piping.
    /// </summary>
    public sealed class FrecklesCape
    {
        const int Cols = 17, Rows = 15, Count = Cols * Rows;
        const float Step = 1f / 60f;
        const int MaxSteps = 5;
        /// <summary>Share of the body's world motion the cloth keeps (0 = glued to him, 1 = pure world cloth).</summary>
        const float Inertia = 0.55f;
        /// <summary>Caps on the motion fed in as inertia: faster moves/turns only swing it this much.</summary>
        const float InertiaMaxSpeed = 3.2f, InertiaMaxTurn = 240f;
        /// <summary>Per-step cap of a point's own velocity (m per step), keeps the Verlet step stable.</summary>
        const float MaxPointStep = 0.033f;
        /// <summary>Velocity kept per step.</summary>
        const float Damping = 0.955f;
        readonly float[] pullRow = new float[Rows];
        // Float animation: per point, cos/sin of each wave's phase offset (collar-to-hem roll), so a step needs no Sin per point.
        const int Waves = 4;
        static readonly float[] WaveSpeed = { 1.7f, 3.4f, 0.8f, 12f };
        readonly float[] waveCos = new float[Count * Waves], waveSin = new float[Count * Waves];

        readonly Transform body, space;
        readonly Mesh mesh;
        readonly Vector3[] pos = new Vector3[Count], prev = new Vector3[Count], snap = new Vector3[Count], draw = new Vector3[Count];
        readonly Vector3[] normals = new Vector3[Count], rest = new Vector3[Count];
        readonly float[] rowT = new float[Count], colU = new float[Count];
        Vector3 lastBodyPos;
        Quaternion lastBodyRot = Quaternion.identity;
        bool hasLastBody;
        readonly float[] linkX = new float[Count], linkY = new float[Count], linkY2 = new float[Count];
        readonly Vector3[] verts = new Vector3[Count * 2], vertNormals = new Vector3[Count * 2];

        // Body space. Capsule along the spine + shoulders, haunches and tail root.
        static readonly Vector3 SpineA = new(0f, 0.025f, 0.11f), SpineB = new(0f, 0.015f, -0.155f);
        static readonly Vector3 NeckA = new(0f, 0.09f, 0.14f), NeckB = new(0f, 0.22f, 0.23f);
        const float SpineRadius = 0.180f, NeckRadius = 0.095f;
        static readonly Vector4[] Spheres =
        {
            new(0.102f, -0.025f, 0.135f, 0.092f), new(-0.102f, -0.025f, 0.135f, 0.092f),
            new(0.118f, -0.030f, -0.168f, 0.100f), new(-0.118f, -0.030f, -0.168f, 0.100f),
            new(0f, 0.085f, -0.300f, 0.050f),
        };

        float accumulator, time;
        bool ready;

        /// <summary>Title screen: no floor under him (he banks and rolls in the air).</summary>
        public bool FreeAir;
        /// <summary>Title screen: 0..1, flying he streams a longer cape straight back off his back, rippling (0 in the game:
        /// no effect on the gameplay dog).</summary>
        public float Stream;
        /// <summary>Streaming targets, built on first use.</summary>
        Vector3[] streamRest;
        const float StreamLength = 1.35f;

        public int Triangles { get; }
        /// <summary>Tests: cloth points (outer face).</summary>
        public int DebugPointCount => Count;
        /// <summary>Tests: a rendered cloth point in the body's space (what the eye sees move against the dog).</summary>
        public Vector3 DebugPointInBody(int i) => body.InverseTransformPoint(space.TransformPoint(verts[i]));
        /// <summary>Tests: how deep the deepest rendered point is inside the body capsules/spheres (m, 0 = none).</summary>
        public float DebugMaxPenetration()
        {
            float worst = 0f;
            for (int i = Cols; i < Count; i++)
            {
                Vector3 l = draw[i];
                worst = Mathf.Max(worst, SpineRadius - DistToSegment(l, SpineA, SpineB), NeckRadius - DistToSegment(l, NeckA, NeckB));
                for (int s = 0; s < Spheres.Length; s++)
                {
                    Vector4 c = Spheres[s];
                    worst = Mathf.Max(worst, c.w - (l - new Vector3(c.x, c.y, c.z)).magnitude);
                }
            }
            return worst;
        }

        static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float h = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * h)).magnitude;
        }

        public FrecklesCape(Transform body, Transform parent, FrecklesModelData data)
        {
            this.body = body;
            var go = new GameObject("Cape");
            go.transform.SetParent(parent, false);
            space = go.transform;
            mesh = new Mesh { name = "FrecklesCape" };
            mesh.MarkDynamic();

            BuildRestShape();

            int cells = (Cols - 1) * (Rows - 1), edge = 0;
            for (int y = 0; y < Rows - 1; y++)
            for (int x = 0; x < Cols - 1; x++)
                if (IsEdge(x, y)) edge++;
            var outer = new int[(cells - edge) * 6];
            var piping = new int[edge * 12];            // the cream edge, on both faces
            var inner = new int[(cells - edge) * 6];
            int oi = 0, pi = 0, ii = 0;
            for (int y = 0; y < Rows - 1; y++)
            for (int x = 0; x < Cols - 1; x++)
            {
                int a = y * Cols + x, b = a + 1, c = a + Cols, d = c + 1;
                if (IsEdge(x, y))
                {
                    piping[pi++] = a; piping[pi++] = d; piping[pi++] = b; piping[pi++] = a; piping[pi++] = c; piping[pi++] = d;
                    piping[pi++] = a + Count; piping[pi++] = b + Count; piping[pi++] = d + Count;
                    piping[pi++] = a + Count; piping[pi++] = d + Count; piping[pi++] = c + Count;
                }
                else
                {
                    outer[oi++] = a; outer[oi++] = d; outer[oi++] = b; outer[oi++] = a; outer[oi++] = c; outer[oi++] = d;
                    inner[ii++] = a + Count; inner[ii++] = b + Count; inner[ii++] = d + Count;
                    inner[ii++] = a + Count; inner[ii++] = d + Count; inner[ii++] = c + Count;
                }
            }
            Reset();
            WriteMesh();
            mesh.subMeshCount = 3;
            mesh.SetTriangles(outer, 0, false);
            mesh.SetTriangles(piping, 1, false);
            mesh.SetTriangles(inner, 2, false);
            mesh.bounds = new Bounds(new Vector3(0f, 0.4f, -0.1f), Vector3.one * 2.4f);
            Triangles = (outer.Length + piping.Length + inner.Length) / 3;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[]
            {
                data.materials[FrecklesModelData.CapeOuter],
                data.materials[FrecklesModelData.CapeInner], // cream edge
                data.materials[FrecklesModelData.CapeTrim],  // deeper teal underside: he reads as caped from the front too
            };
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.shadowCastingMode = ShadowCastingMode.On;
        }

        static bool IsEdge(int x, int y) => x == 0 || x == Cols - 2 || y == Rows - 2;

        void BuildRestShape()
        {
            // Pinned around the collar, from the front of one shoulder over the nape to the other.
            Vector3 center = new Vector3(0f, 0.458f, 0.190f) - new Vector3(0f, 0.31f, 0f);
            Vector3 axis = new Vector3(0f, 0.82f, 0.57f).normalized, v = Vector3.Cross(axis, Vector3.right).normalized;
            for (int x = 0; x < Cols; x++)
            {
                // The outermost strip is narrow: it is the cream edge.
                float u = x == 0 ? 0f : x == Cols - 1 ? 1f : Mathf.Lerp(0.022f, 0.978f, (x - 1f) / (Cols - 3f));
                float s = 1f - 2f * u;
                float a = Mathf.Lerp(-16f, 196f, u) * Mathf.Deg2Rad;
                Vector3 anchor = center + (Vector3.right * Mathf.Cos(a) + v * Mathf.Sin(a)) * 0.121f - axis * 0.004f;
                // Scalloped hem, with a notch in the middle for the tail.
                float hem = 0.93f + 0.07f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 5f)) - 0.17f * Mathf.Exp(-(s / 0.22f) * (s / 0.22f));
                for (int y = 0; y < Rows; y++)
                {
                    float t = (y == Rows - 1 ? 1f : y / (Rows - 2f) * 0.955f) * hem;
                    float theta = s * Mathf.Lerp(80f, 112f, t) * Mathf.Deg2Rad;
                    float radius = Mathf.Lerp(0.198f, 0.258f, t);
                    Vector3 draped = new(radius * Mathf.Sin(theta), 0.030f + radius * Mathf.Cos(theta), Mathf.Lerp(anchor.z, Mathf.Lerp(-0.31f, -0.06f, s * s), t)); // the sides hang down over the ribs
                    float k = Mathf.Clamp01(t / 0.3f);
                    rest[y * Cols + x] = Vector3.Lerp(anchor, draped, k * k * (3f - 2f * k));
                    rowT[y * Cols + x] = y / (Rows - 1f);
                    colU[y * Cols + x] = u;
                }
            }
            // Pull toward the rest shape per step: strong at the collar, loose at the hem.
            for (int y = 0; y < Rows; y++) pullRow[y] = Mathf.Lerp(0.16f, 0.045f, y / (Rows - 1f));
            for (int i = 0; i < Count; i++)
            {
                float t = rowT[i], u = colU[i], s = 1f - 2f * u;
                float p0 = -t * 2.6f + s * 0.6f, p1 = -t * 2.2f, p2 = -t * 1.4f, p3 = -t * 6f + u * 7f;
                waveCos[i * Waves] = Mathf.Cos(p0); waveSin[i * Waves] = Mathf.Sin(p0);
                waveCos[i * Waves + 1] = Mathf.Cos(p1); waveSin[i * Waves + 1] = Mathf.Sin(p1);
                waveCos[i * Waves + 2] = Mathf.Cos(p2); waveSin[i * Waves + 2] = Mathf.Sin(p2);
                waveCos[i * Waves + 3] = Mathf.Cos(p3); waveSin[i * Waves + 3] = Mathf.Sin(p3);
            }
            for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Cols; x++)
            {
                int i = y * Cols + x;
                if (x < Cols - 1) linkX[i] = (rest[i + 1] - rest[i]).magnitude;
                if (y < Rows - 1) linkY[i] = (rest[i + Cols] - rest[i]).magnitude;
                if (y < Rows - 2) linkY2[i] = (rest[i + Cols * 2] - rest[i]).magnitude;
            }
        }

        /// <summary>The cape blown straight back: over the shoulders as at rest, then off the back in a rising, flaring arch.</summary>
        void BuildStream()
        {
            streamRest = new Vector3[Count];
            const int hold = 3; // the rows over the shoulders keep their place
            for (int x = 0; x < Cols; x++)
            {
                float s = 1f - 2f * colU[x], along = 0f;
                Vector3 dir = new Vector3(s * 0.42f, 0.42f - 0.30f * s * s, -1f).normalized;
                for (int y = 0; y < Rows; y++)
                {
                    int i = y * Cols + x;
                    if (y <= hold) { streamRest[i] = rest[i]; continue; }
                    along += linkY[i - Cols] * StreamLength;
                    streamRest[i] = rest[hold * Cols + x] + dir * along;
                }
            }
        }

        public void Destroy()
        {
            if (mesh) Object.Destroy(mesh);
        }

        /// <summary>Lays the cloth on its rest shape (spawn, teleport).</summary>
        public void Reset()
        {
            for (int i = 0; i < Count; i++) pos[i] = prev[i] = snap[i] = draw[i] = rest[i];
            accumulator = 0f;
            hasLastBody = false;
            ready = true;
        }

        /// <param name="moving">0..1: how much he walks or runs (0 while flying).</param>
        /// <param name="run">0..1: gallop blend.</param>
        /// <param name="fly">0..1: flying.</param>
#if UNITY_EDITOR
        /// <summary>Tests: CPU time of all capes' ticks (ms) and tick count since the last reset.</summary>
        public static double DebugMs;
        public static int DebugTicks;
        static readonly System.Diagnostics.Stopwatch watch = new();
#endif

        public void Tick(float dt, float moving, float run, float fly)
        {
#if UNITY_EDITOR
            watch.Restart();
            TickInner(dt, moving, run, fly);
            watch.Stop();
            DebugMs += watch.Elapsed.TotalMilliseconds;
            DebugTicks++;
        }

        void TickInner(float dt, float moving, float run, float fly)
        {
#endif
            if (!ready || dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            moving = Mathf.Clamp01(moving);
            run = Mathf.Clamp01(run);
            fly = Mathf.Clamp01(fly);
            ApplyInertia(dt);

            accumulator = Mathf.Min(accumulator + dt, Step * MaxSteps);
            Quaternion inv = Quaternion.Inverse(body.rotation);
            Vector3 up = inv * Vector3.up;
            Vector3 floorPt = body.InverseTransformPoint(space.position + Vector3.up * 0.012f);
            while (accumulator >= Step)
            {
                accumulator -= Step;
                time += Step;
                Simulate(moving, run, fly, up, floorPt);
            }
            // A non-finite point spreads through the constraints and never recovers: lay the cloth back on its rest shape.
            Vector3 probe = pos[Cols] + pos[Count / 2] + pos[Count - 1];
            float ps = probe.x + probe.y + probe.z;
            if (float.IsNaN(ps) || float.IsInfinity(ps)) Reset();

            float a = accumulator / Step; // render between the last two steps: smooth at any frame rate
            // The drawn points get the collision too: a frame with no step still carries this frame's inertia swing.
            for (int i = 0; i < Cols; i++) draw[i] = rest[i];
            for (int i = Cols; i < Count; i++) draw[i] = Collide(Vector3.LerpUnclamped(snap[i], pos[i], a), i, up, floorPt);
            WriteMesh();
        }

        /// <summary>
        /// Feeds part of the body's world move and turn since the last frame into the cloth (both the points and their
        /// previous positions, so it is a swing, not a kick), with the move and turn capped. More than 1 m in one frame is a
        /// teleport: nothing to swing.
        /// </summary>
        void ApplyInertia(float dt)
        {
            Vector3 bp = body.position;
            Quaternion br = body.rotation;
            if (hasLastBody)
            {
                Vector3 move = bp - lastBodyPos;
                if (move.sqrMagnitude < 1f)
                {
                    move = Vector3.ClampMagnitude(move, InertiaMaxSpeed * dt);
                    Quaternion turn = Quaternion.RotateTowards(Quaternion.identity, br * Quaternion.Inverse(lastBodyRot), InertiaMaxTurn * dt);
                    Quaternion inv = Quaternion.Inverse(br);
                    // Where a point left in place in the world (from last frame's pose, capped) is now, in body space.
                    Quaternion r = inv * Quaternion.Inverse(turn) * br;
                    Vector3 t = inv * -move;
                    for (int i = Cols; i < Count; i++)
                    {
                        pos[i] += (r * pos[i] + t - pos[i]) * Inertia;
                        prev[i] += (r * prev[i] + t - prev[i]) * Inertia;
                        snap[i] += (r * snap[i] + t - snap[i]) * Inertia;
                    }
                }
            }
            lastBodyPos = bp;
            lastBodyRot = br;
            hasLastBody = true;
        }

        void Simulate(float moving, float run, float fly, Vector3 up, Vector3 floorPt)
        {
            System.Array.Copy(pos, snap, Count);
            float g = -3f * Step * Step, gx = up.x * g, gy = up.y * g, gz = up.z * g;
            float idle = (1f - moving) * (1f - fly);
            float trot = moving * (1f - run);
            float gallop = moving * run;
            // The float ("süzülme"): small target offsets, every wave rolling from the collar down to the hem.
            // Standing: a slow lift and settle with a faint side drift. Trotting: a sway with his steps and a little stream.
            // Galloping: streams back and up, the hem flutters. Flying: lifted and streaming. sin(wt + phase) per point from
            // the precomputed phase cos/sin: no Sin call per point.
            float s0 = Mathf.Sin(time * WaveSpeed[0]), c0 = Mathf.Cos(time * WaveSpeed[0]);
            float s1 = Mathf.Sin(time * WaveSpeed[1]), c1 = Mathf.Cos(time * WaveSpeed[1]);
            float s2 = Mathf.Sin(time * WaveSpeed[2]), c2 = Mathf.Cos(time * WaveSpeed[2]);
            float s3 = Mathf.Sin(time * WaveSpeed[3]), c3 = Mathf.Cos(time * WaveSpeed[3]);
            float liftBase = 0.009f * idle + 0.016f * trot + 0.032f * gallop + 0.030f * fly;
            float streamBase = -0.040f * trot - 0.075f * gallop - 0.08f * fly;
            float stream = Stream * fly, lenK = 1f + (StreamLength - 1f) * stream;
            if (stream > 0f && streamRest == null) BuildStream();
            float maxStepSq = MaxPointStep * MaxPointStep;
            for (int i = Cols; i < Count; i++)
            {
                int w = i * Waves;
                float t = rowT[i], t2 = t * t;
                float u = colU[i], back = 1f - 0.65f * (1f - 2f * u) * (1f - 2f * u); // lift mostly the middle of the back, not the side flaps
                float roll = s0 * waveCos[w] + c0 * waveSin[w];
                float sway = s1 * waveCos[w + 1] + c1 * waveSin[w + 1];
                float drift = s2 * waveCos[w + 2] + c2 * waveSin[w + 2];
                float flutter = (s3 * waveCos[w + 3] + c3 * waveSin[w + 3]) * 0.011f * gallop;
                float ox = (sway * 0.013f * trot + drift * 0.005f * idle) * t2;
                float oy = ((liftBase + flutter) * back + 0.011f * roll * idle) * t2;
                float oz = (streamBase + flutter * 0.4f) * t2;

                Vector3 p = pos[i], q = prev[i], r = rest[i];
                float vx = (p.x - q.x) * Damping, vy = (p.y - q.y) * Damping, vz = (p.z - q.z) * Damping;
                float vv = vx * vx + vy * vy + vz * vz;
                if (vv > maxStepSq) { float k = MaxPointStep / Mathf.Sqrt(vv); vx *= k; vy *= k; vz *= k; }
                prev[i] = p;
                float px = p.x + vx + gx, py = p.y + vy + gy, pz = p.z + vz + gz;
                float pull = pullRow[i / Cols];
                if (stream > 0f)
                {
                    Vector3 sr = streamRest[i];
                    float wave = s3 * waveCos[w + 3] + c3 * waveSin[w + 3];
                    r.x += (sr.x - r.x) * stream; r.y += (sr.y - r.y) * stream; r.z += (sr.z - r.z) * stream;
                    oy += (wave * 0.055f + roll * 0.02f) * t * stream;
                    ox += sway * 0.03f * t2 * stream;
                    pull += (0.13f - pull) * stream;
                }
                pos[i] = new Vector3(px + (r.x + ox - px) * pull, py + (r.y + oy - py) * pull, pz + (r.z + oz - pz) * pull);
            }
            // Two relaxation passes; the collision pass runs last, so nothing is left inside him.
            for (int it = 0; it < 2; it++)
                for (int y = 0; y < Rows; y++)
                {
                    float wa = y > 0 ? 0.5f : 0f, wb = y > 0 ? 0.5f : 1f;
                    for (int x = 0; x < Cols; x++)
                    {
                        int i = y * Cols + x;
                        if (x < Cols - 1 && y > 0) Link(i, i + 1, linkX[i], 0.5f, 0.5f);
                        if (y < Rows - 1) Link(i, i + Cols, linkY[i] * lenK, wa, wb);
                        if (y < Rows - 2) Link(i, i + Cols * 2, linkY2[i] * lenK, wa * 0.35f, wb * 0.35f);
                    }
                }
            for (int i = Cols; i < Count; i++) pos[i] = Collide(pos[i], i, up, floorPt);
        }

        /// <summary>Out of the body capsules and spheres, never forward around the neck, above the floor.</summary>
        Vector3 Collide(Vector3 l, int i, Vector3 up, Vector3 floorPt)
        {
            {
                float x = l.x, y = l.y, z = l.z;
                PushOutCapsule(ref x, ref y, ref z, SpineA, SpineB, SpineRadius);
                PushOutCapsule(ref x, ref y, ref z, NeckA, NeckB, NeckRadius);
                for (int s = 0; s < Spheres.Length; s++)
                {
                    Vector4 c = Spheres[s];
                    float dx = x - c.x, dy = y - c.y, dz = z - c.z, sq = dx * dx + dy * dy + dz * dz;
                    if (sq < c.w * c.w && sq > 1e-8f)
                    {
                        float k = c.w / Mathf.Sqrt(sq);
                        x = c.x + dx * k; y = c.y + dy * k; z = c.z + dz * k;
                    }
                }
                // Never forward around the neck.
                float zMax = rest[i].z + 0.045f;
                if (z > zMax) z = zMax;
                float h = (x - floorPt.x) * up.x + (y - floorPt.y) * up.y + (z - floorPt.z) * up.z;
                if (h < 0f && !FreeAir) { x -= up.x * h; y -= up.y * h; z -= up.z * h; }
                return new Vector3(x, y, z);
            }
        }

        static void PushOutCapsule(ref float x, ref float y, ref float z, Vector3 a, Vector3 b, float radius)
        {
            float abx = b.x - a.x, aby = b.y - a.y, abz = b.z - a.z;
            float h = ((x - a.x) * abx + (y - a.y) * aby + (z - a.z) * abz) / (abx * abx + aby * aby + abz * abz);
            h = h < 0f ? 0f : h > 1f ? 1f : h;
            float cx = a.x + abx * h, cy = a.y + aby * h, cz = a.z + abz * h;
            float dx = x - cx, dy = y - cy, dz = z - cz, sq = dx * dx + dy * dy + dz * dz;
            if (sq >= radius * radius || sq <= 1e-8f) return;
            float k = radius / Mathf.Sqrt(sq);
            x = cx + dx * k; y = cy + dy * k; z = cz + dz * k;
        }

        /// <summary>Distance constraint; wa / wb = share of the correction each end takes (0 = pinned).</summary>
        void Link(int a, int b, float length, float wa, float wb)
        {
            Vector3 pa = pos[a], pb = pos[b];
            float dx = pb.x - pa.x, dy = pb.y - pa.y, dz = pb.z - pa.z;
            float sq = dx * dx + dy * dy + dz * dz;
            if (sq < 1e-12f) return;
            float len = Mathf.Sqrt(sq);
            float k = (len - length) / len;
            dx *= k; dy *= k; dz *= k;
            if (wa > 0f) pos[a] = new Vector3(pa.x + dx * wa, pa.y + dy * wa, pa.z + dz * wa);
            if (wb > 0f) pos[b] = new Vector3(pb.x - dx * wb, pb.y - dy * wb, pb.z - dz * wb);
        }

        void WriteMesh()
        {
            for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Cols; x++)
            {
                int l = y * Cols + Mathf.Max(x - 1, 0), r = y * Cols + Mathf.Min(x + 1, Cols - 1);
                int u = Mathf.Max(y - 1, 0) * Cols + x, d = Mathf.Min(y + 1, Rows - 1) * Cols + x;
                Vector3 n = Vector3.Cross(draw[d] - draw[u], draw[r] - draw[l]);
                float m = n.magnitude;
                normals[y * Cols + x] = m > 1e-7f ? n / m : Vector3.up;
            }
            Matrix4x4 toMesh = space.worldToLocalMatrix * body.localToWorldMatrix;
            for (int i = 0; i < Count; i++)
            {
                Vector3 n = toMesh.MultiplyVector(normals[i]);
                Vector3 p = toMesh.MultiplyPoint3x4(draw[i]);
                verts[i] = p + n * 0.0015f;
                verts[i + Count] = p - n * 0.0015f;
                vertNormals[i] = n;
                vertNormals[i + Count] = -n;
            }
            mesh.SetVertices(verts);
            mesh.SetNormals(vertNormals);
        }
    }
}
