using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Environment
{
    /// <summary>
    /// Draws the small lamp lenses (soffit downlights "Spot", hall ring spots "Halka Spot", rack bars "Lamba LED") as
    /// anti-aliased quads with a constant amount of light (Shaders/LampLens) instead of their thin HDR boxes, which are
    /// 1-2 px high a few meters away and blinked on and off while the player walked (owner playtest). One mesh per lamp
    /// material (room); the box renderers are switched off at startup, the housings stay. Bigger lamp faces (panels,
    /// pendants) are many pixels and keep their models. Built by <see cref="LampShadows"/>, no scene objects.
    /// </summary>
    public static class LampLenses
    {
        /// <summary>Lenses drawn (test hook).</summary>
        public static int Count { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Count = 0;

        /// <summary>Extra pull toward the camera of a pendant bulb (m): past the dome cage (bars up to ~0.33 m out).</summary>
        const float BulbPull = 0.3f;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), LensId = Shader.PropertyToID("_LensColor");

        class Batch
        {
            public readonly List<Vector3> pos = new(), axis = new();
            public readonly List<Vector4> data = new(), cross = new();
            public readonly List<int> tris = new();
        }

        public static void Build(Transform parent)
        {
            var shader = Resources.Load<Shader>("Shaders/LampLens");
            if (!shader || !shader.isSupported) return; // the plain lens boxes stay
            Count = 0;
            var batches = new Dictionary<Material, Batch>();
            foreach (MeshRenderer mr in Object.FindObjectsByType<MeshRenderer>())
            {
                // "Ampul" = a pendant bulb (lamp_dome): a disc as tall as it is wide, so it reads as a round glow from any side.
                bool disc = mr.name is "Spot" or "Halka Spot" or "Ampul" or "Panel Ampul", bar = mr.name == "Lamba LED";
                if (!disc && !bar) continue;
                Material m = mr.sharedMaterial;
                if (!m || !m.name.StartsWith("Lamp_")) continue;
                if (!batches.TryGetValue(m, out Batch b)) batches[m] = b = new Batch();
                // World axes from the transform and the mesh (static batching replaces the renderer's mesh and bounds).
                Transform t = mr.transform;
                if (disc)
                {
                    // Unity cylinder: diameter 1, height 2. The lens is its bottom face.
                    Vector3 s = t.lossyScale;
                    Vector3 c = t.position + Vector3.down * s.y;
                    // A bulb sits inside its cage: pulled a further 0.3 m toward the camera so the bars never cover it.
                    // A flat panel ("Panel Ampul", the drum's diffuser) sits just above its rim: only a 3 cm pull, not radius-sized.
                    float pull = mr.name == "Ampul" ? BulbPull : mr.name == "Panel Ampul" ? -s.x * 0.5f * 1.1f : 0f;
                    Add(b, c, c, Vector3.zero, s.x * 0.5f, s.y, Vector3.zero, pull);
                }
                else
                {
                    Vector3 size = t.lossyScale; // unit cube
                    Vector3 ax = t.right, ez = t.forward;
                    float len = size.x;
                    Vector3 c = t.position;
                    Add(b, c - ax * (len * 0.5f), c + ax * (len * 0.5f), ax, size.z * 0.5f, size.y * 0.5f, ez, len);
                }
                mr.enabled = false;
                Count++;
            }
            foreach (KeyValuePair<Material, Batch> kv in batches)
            {
                Batch b = kv.Value;
                var mesh = new Mesh { name = kv.Key.name + " lenses" };
                mesh.indexFormat = IndexFormat.UInt16;
                mesh.SetVertices(b.pos);
                mesh.SetNormals(b.axis);
                mesh.SetUVs(0, b.data);
                mesh.SetUVs(1, b.cross);
                mesh.SetTriangles(b.tris, 0);
                mesh.RecalculateBounds();
                Bounds bounds = mesh.bounds;
                bounds.Expand(0.6f);
                mesh.bounds = bounds;
                var mat = new Material(shader) { name = kv.Key.name + " lens" };
                mat.SetColor(LensId, kv.Key.GetColor(EmissionId));
                var go = new GameObject("Lamba Mercekleri " + kv.Key.name) { layer = 2 };
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        static void Add(Batch b, Vector3 a, Vector3 z, Vector3 axis, float half, float thick, Vector3 cross, float length)
        {
            int i = b.pos.Count;
            for (int k = 0; k < 4; k++)
            {
                float cx = (k & 1) == 0 ? -1f : 1f, cy = (k & 2) == 0 ? -1f : 1f;
                b.pos.Add(cx < 0f ? a : z);
                b.axis.Add(axis);
                b.data.Add(new Vector4(cx, cy, half, thick));
                b.cross.Add(new Vector4(cross.x, cross.y, cross.z, length));
            }
            b.tris.Add(i); b.tris.Add(i + 2); b.tris.Add(i + 1);
            b.tris.Add(i + 1); b.tris.Add(i + 2); b.tris.Add(i + 3);
        }
    }
}
