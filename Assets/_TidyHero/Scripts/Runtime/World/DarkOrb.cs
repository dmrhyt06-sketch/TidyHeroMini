using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.World
{
    /// <summary>
    /// Dreadcrown's spinning dark-energy orb (owner round 32: replaces the sculpted lightning "weapon" under his arms): a plum /
    /// violet comic ball with a dark heart, two precessing rings and motes spiralling into it, held between his hands. One shared
    /// generated mesh, everything animated in <c>Resources/Shaders/DarkOrb.shader</c> from this component's clock; this component
    /// only follows the hands, eases its size / flare from the figure's pose (Blast / Punch flare up and grow, Menace glows,
    /// Recoil / Tumble shrink it away) and writes one property block. Driven from <see cref="HeroFigure.Step"/> (also in edit-mode
    /// previews). No lights, no shadows, nothing allocated per frame.
    /// </summary>
    public sealed class DarkOrb : MonoBehaviour
    {
        /// <summary>Radius of the orb at size 1, metres before the figure's scale.</summary>
        public const float BaseRadius = 0.17f;

        static Mesh mesh;
        static Material material;
        static readonly int StateId = Shader.PropertyToID("_OrbState");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { mesh = null; material = null; }

        MeshRenderer mr;
        MaterialPropertyBlock block;
        float clock, size = 1f, flare;
        float figureScale = 1f;

        /// <summary>Current size factor (1 = held, ~1.45 attacking, ~0.25 knocked out).</summary>
        public float Size => size;
        public float Flare => flare;
        /// <summary>World radius right now.</summary>
        public float WorldRadius => BaseRadius * size * figureScale;
        public Vector3 Center => transform.position;
        public bool Shown => mr && mr.enabled && size > 0.3f;

        public static DarkOrb Create(Transform figureRoot, float figureScale)
        {
            Shader sh = Resources.Load<Shader>("Shaders/DarkOrb");
            if (!sh) return null;
            if (!material) material = new Material(sh) { name = "Dark Orb", enableInstancing = false };
            if (!mesh) mesh = BuildMesh();
            var go = new GameObject("Dark Orb");
            go.transform.SetParent(figureRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var orb = go.AddComponent<DarkOrb>();
            orb.mr = go.AddComponent<MeshRenderer>();
            orb.mr.sharedMaterial = material;
            orb.mr.shadowCastingMode = ShadowCastingMode.Off;
            orb.mr.receiveShadows = false;
            orb.mr.lightProbeUsage = LightProbeUsage.Off;
            orb.mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            orb.mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            orb.block = new MaterialPropertyBlock();
            orb.figureScale = figureScale;
            orb.clock = Random.Range(0f, 20f);
            return orb;
        }

        /// <summary>One step: follow <paramref name="center"/> (world), ease size / flare toward the pose's.</summary>
        public void Tick(float dt, HeroPose pose, Vector3 center, float figScale)
        {
            figureScale = figScale;
            clock += dt;
            float sTarget, fTarget;
            switch (pose)
            {
                case HeroPose.Blast:
                case HeroPose.Punch: sTarget = 1.45f; fTarget = 1f; break;
                case HeroPose.Menace: sTarget = 1.25f; fTarget = 0.55f; break;
                case HeroPose.Victory: sTarget = 1.3f; fTarget = 0.4f; break;
                case HeroPose.Recoil: sTarget = 0.6f; fTarget = 0f; break;
                case HeroPose.Tumble: sTarget = 0.22f; fTarget = 0f; break;
                default: sTarget = 1f; fTarget = 0.12f; break;
            }
            float k = 1f - Mathf.Exp(-(sTarget > size ? 10f : 5f) * dt);
            size = Mathf.Lerp(size, sTarget, k);
            flare = Mathf.Lerp(flare, fTarget, 1f - Mathf.Exp(-8f * dt));
            float wobble = 1f + 0.04f * Mathf.Sin(clock * 7.1f) * (0.4f + flare);
            transform.position = center;
            transform.localScale = Vector3.one * (BaseRadius * size * wobble);
            bool show = size > 0.08f;
            if (mr.enabled != show) mr.enabled = show;
            block.SetVector(StateId, new Vector4(clock, flare, 1.6f, WorldRadius));
            mr.SetPropertyBlock(block);
        }

        /// <summary>Snap size / flare to the pose (first frame of an event).</summary>
        public void Snap(HeroPose pose, Vector3 center, float figScale)
        {
            size = pose == HeroPose.Tumble ? 0.22f : 1f;
            flare = 0f;
            Tick(0f, pose, center, figScale);
        }

        // ---------------- Mesh: core sphere, two rings, motes (uv1 = part, speed, phase, orbit radius; uv2 = tilt, height, rate) ----------------

        static Mesh BuildMesh()
        {
            var pos = new System.Collections.Generic.List<Vector3>();
            var nrm = new System.Collections.Generic.List<Vector3>();
            var uv1 = new System.Collections.Generic.List<Vector4>();
            var uv2 = new System.Collections.Generic.List<Vector4>();
            var tri = new System.Collections.Generic.List<int>();

            // core
            const int lat = 12, lon = 20;
            int b = pos.Count;
            for (int i = 0; i <= lat; i++)
            {
                float th = Mathf.PI * i / lat;
                for (int j = 0; j <= lon; j++)
                {
                    float ph = 2f * Mathf.PI * j / lon;
                    Vector3 n = new(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    pos.Add(n); nrm.Add(n); uv1.Add(Vector4.zero); uv2.Add(Vector4.zero);
                }
            }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    int a = b + i * (lon + 1) + j, c = a + lon + 1;
                    tri.Add(a); tri.Add(a + 1); tri.Add(c);
                    tri.Add(a + 1); tri.Add(c + 1); tri.Add(c);
                }

            // rings (thin tori, tilted; the shader turns them round the orb's Y)
            void Ring(Quaternion tilt, float major, float minor, float speed, float phase)
            {
                const int seg = 36, side = 6;
                int rb = pos.Count;
                for (int i = 0; i <= seg; i++)
                {
                    float u = 2f * Mathf.PI * i / seg;
                    Vector3 dir = new(Mathf.Cos(u), 0f, Mathf.Sin(u));
                    for (int j = 0; j <= side; j++)
                    {
                        float v = 2f * Mathf.PI * j / side;
                        Vector3 n = dir * Mathf.Cos(v) + Vector3.up * Mathf.Sin(v);
                        pos.Add(tilt * (dir * major + n * minor)); nrm.Add(tilt * n);
                        uv1.Add(new Vector4(1f, speed, phase, 0f)); uv2.Add(Vector4.zero);
                    }
                }
                for (int i = 0; i < seg; i++)
                    for (int j = 0; j < side; j++)
                    {
                        int a = rb + i * (side + 1) + j, c = a + side + 1;
                        tri.Add(a); tri.Add(a + 1); tri.Add(c);
                        tri.Add(a + 1); tri.Add(c + 1); tri.Add(c);
                    }
            }
            Ring(Quaternion.Euler(24f, 0f, 8f), 1.42f, 0.055f, 1.7f, 0f);
            Ring(Quaternion.Euler(-12f, 0f, -52f), 1.62f, 0.045f, -1.15f, 1.3f);

            // motes: small octahedra, their offsets round the centre; the orbit lives in the uvs
            var rnd = new System.Random(32);
            float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);
            Vector3[] oct = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[] octTri = { 0, 2, 4, 0, 5, 2, 0, 4, 3, 0, 3, 5, 1, 4, 2, 1, 2, 5, 1, 3, 4, 1, 5, 3 };
            const int motes = 14;
            for (int m = 0; m < motes; m++)
            {
                int mb = pos.Count;
                float s = R(0.07f, 0.12f);
                Vector4 a1 = new(2f, R(1.2f, 2.3f) * (m % 3 == 0 ? -1f : 1f), m / (float)motes, R(1.45f, 2.1f));
                Vector4 a2 = new(R(-0.7f, 0.7f), R(-0.55f, 0.55f), R(0.32f, 0.6f), 0f);
                foreach (Vector3 o in oct) { pos.Add(o * s); nrm.Add(o); uv1.Add(a1); uv2.Add(a2); }
                foreach (int t in octTri) tri.Add(mb + t);
            }

            var mesh = new Mesh { name = "Dark Orb" };
            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            mesh.SetUVs(1, uv1);
            mesh.SetUVs(2, uv2);
            mesh.SetTriangles(tri, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4.6f); // rings + motes, flare breathing
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
