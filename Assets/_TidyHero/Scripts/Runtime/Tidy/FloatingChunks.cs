using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// Stylised idle animation of items whose head is loose stone pieces around a glowing core (war_hammer v3
    /// "Shardstone Hammer"): the pieces ("…__stoneMoss_{n}" / "…__stoneGrey_{n}") breathe apart from the core and
    /// back, each also bobbing and wobbling on its own phase; the core ("…__bodyCore") bobs and swells; every glowing
    /// part ("…__bodyGlow*", core) breathes its emission.
    ///
    /// Rendering only. <see cref="Attach"/> runs in <see cref="ItemFactory.Create"/> after the colliders are built.
    /// The stone pieces are merged into ONE skinned mesh (one bone per piece, mesh shared by all copies of the item),
    /// so the whole head is one draw call instead of one per piece; each piece's MeshCollider stays on its part at the
    /// rest pose (one hull per part) and physics never sees the motion. The core gets its own child renderer.
    /// Full motion while held / carried / on its rack; on the heap the pieces rest exactly on their colliders and only
    /// a faint glow pulse remains. Faded out between <see cref="FadeNear"/> and <see cref="FadeFar"/> m from the camera
    /// (never toggled in view) and skipped while not visible. No allocations per frame.
    /// </summary>
    public class FloatingChunks : MonoBehaviour
    {
        const string MossTag = "__stoneMoss_", GreyTag = "__stoneGrey_";
        const string CoreTag = "__bodyCore";
        const string GlowTag = "__bodyGlow";

        const float FadeNear = 5f, FadeFar = 12f;     // distance fade of the whole effect (meters)
        const float RampPerSecond = 0.8f;             // heap <-> held/rack blend speed
        const float DriftOut = 0.010f;                // pieces breathe away from the core (0..DriftOut, cracks open ~2x)
        const float BreathSpeed = 0.75f;              // rad/s: one slow breath of the whole head every ~8 s
        const float Bob = 0.002f;                     // plus a small own bob (±Bob)
        const float WobbleBig = 2.5f, WobbleChip = 12f; // degrees
        const float CoreSwell = 0.07f, CoreBob = 0.002f;
        const float GlowPulse = 0.25f, GlowHeap = 0.35f; // emission ±25 %; heap keeps 35 % of that
        const float PulseSpeed = 2.2f;                // rad/s (~2.9 s per pulse)

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly Dictionary<Mesh, Mesh> Merged = new();   // first piece mesh -> merged skinned mesh
        static Transform cam;
        static int built;   // only spreads the phases

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (Mesh m in Merged.Values) if (m) DestroyImmediate(m);
            Merged.Clear();
            cam = null;
            built = 0;
        }

        struct Piece
        {
            public Transform t;
            public Vector3 center, dir;
            public float phase, speed, wobble;
            public bool core;
        }

        Piece[] pieces;
        Renderer[] glows;
        Color[] glowBase;
        Renderer probe;
        TidyItem item;
        MaterialPropertyBlock block;
        float motion, glow, seed;
        bool posed, glowSet;

        static bool IsStone(string n) => n.Contains(MossTag) || n.Contains(GreyTag);

        /// <summary>Whether this definition has floating stone pieces.</summary>
        public static bool Wants(TidyItemDefinition def)
        {
            if (def == null || def.meshes == null) return false;
            foreach (Mesh m in def.meshes)
                if (m && IsStone(m.name)) return true;
            return false;
        }

        /// <summary>Adds the animator to a freshly built item (after its colliders and layer are set).</summary>
        public static void Attach(GameObject root, TidyItemDefinition def)
        {
            if (Wants(def)) root.AddComponent<FloatingChunks>().Build();
        }

        void Build()
        {
            block = new MaterialPropertyBlock();
            seed = Mathf.Repeat(++built * 0.6180339f, 1f) * 50f;   // copies of one item never move in step
            MeshFilter[] filters = GetComponentsInChildren<MeshFilter>();
            int layer = gameObject.layer;

            var stone = new List<MeshFilter>();
            MeshFilter coreFilter = null;
            int glowing = 0;
            foreach (MeshFilter mf in filters)
            {
                string n = mf.sharedMesh ? mf.sharedMesh.name : "";
                if (IsStone(n)) stone.Add(mf);
                else if (n.Contains(CoreTag)) coreFilter = mf;
                if (n.Contains(GlowTag) || n.Contains(CoreTag)) glowing++;
            }
            Vector3 core = coreFilter ? coreFilter.sharedMesh.bounds.center : Vector3.zero;
            pieces = new Piece[stone.Count + (coreFilter ? 1 : 0)];
            glows = new Renderer[glowing];
            glowBase = new Color[glowing];

            // stone: one skinned renderer, one bone per piece (bones at identity = rest pose)
            var stoneGo = new GameObject("Stone");
            stoneGo.layer = layer;
            stoneGo.transform.SetParent(transform, false);
            var bones = new Transform[stone.Count];
            var src = stone[0].GetComponent<MeshRenderer>();
            for (int i = 0; i < stone.Count; i++)
            {
                var bone = new GameObject("Piece");
                bone.layer = layer;
                bone.transform.SetParent(stoneGo.transform, false);
                bones[i] = bone.transform;
                Mesh m = stone[i].sharedMesh;
                Vector3 d = m.bounds.center - core;
                float golden = (i + 1) * 2.39996f;
                pieces[i] = new Piece
                {
                    t = bone.transform,
                    center = m.bounds.center,
                    dir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.up,
                    phase = golden + seed,
                    speed = 1.0f + 0.4f * Mathf.Repeat(golden * 0.37f, 1f),
                    wobble = m.bounds.size.magnitude < 0.06f ? WobbleChip : WobbleBig,   // the chips part spans the head: small wobble
                };
            }
            var skin = stoneGo.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = MergedMesh(stone);
            skin.bones = bones;
            skin.sharedMaterials = src.sharedMaterials;
            skin.shadowCastingMode = src.shadowCastingMode;
            skin.receiveShadows = src.receiveShadows;
            skin.quality = SkinQuality.Bone1;
            skin.updateWhenOffscreen = false;
            Bounds lb = skin.sharedMesh.bounds;
            lb.Expand(0.03f);   // room for the drift
            skin.localBounds = lb;
            probe = skin;
            foreach (MeshFilter mf in stone)
            {
                DestroyImmediate(mf.GetComponent<MeshRenderer>());
                DestroyImmediate(mf);   // the part keeps only its MeshCollider (rest pose)
            }

            // core: own child renderer (it swells)
            int g = 0;
            if (coreFilter)
            {
                var cr = coreFilter.GetComponent<MeshRenderer>();
                var go = new GameObject("Float");
                go.layer = layer;
                go.transform.SetParent(coreFilter.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = coreFilter.sharedMesh;
                var dst = go.AddComponent<MeshRenderer>();
                dst.sharedMaterials = cr.sharedMaterials;
                dst.shadowCastingMode = cr.shadowCastingMode;
                dst.receiveShadows = cr.receiveShadows;
                pieces[stone.Count] = new Piece { t = go.transform, center = coreFilter.sharedMesh.bounds.center, core = true };
                DestroyImmediate(cr);
                DestroyImmediate(coreFilter);
                AddGlow(dst, ref g);
            }
            foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh && mf.sharedMesh.name.Contains(GlowTag)) AddGlow(mf.GetComponent<Renderer>(), ref g);
            posed = true;
        }

        void AddGlow(Renderer r, ref int g)
        {
            if (!r || g >= glows.Length) return;
            glows[g] = r;
            Material m = r.sharedMaterial;
            glowBase[g++] = m && m.HasProperty(EmissionId) ? m.GetColor(EmissionId) : Color.black;
        }

        /// <summary>The stone pieces as one mesh with one bone per piece, shared by every copy of the item.</summary>
        static Mesh MergedMesh(List<MeshFilter> stone)
        {
            Mesh key = stone[0].sharedMesh;
            if (Merged.TryGetValue(key, out Mesh known) && known) return known;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            var weights = new List<BoneWeight>();
            var tmpUv = new List<Vector2>();
            for (int i = 0; i < stone.Count; i++)
            {
                Mesh m = stone[i].sharedMesh;
                int b = v.Count;
                v.AddRange(m.vertices);
                n.AddRange(m.normals);
                m.GetUVs(0, tmpUv);
                if (tmpUv.Count == m.vertexCount) uv.AddRange(tmpUv);
                else for (int k = 0; k < m.vertexCount; k++) uv.Add(Vector2.zero);
                foreach (int t in m.triangles) tris.Add(t + b);
                for (int k = 0; k < m.vertexCount; k++) weights.Add(new BoneWeight { boneIndex0 = i, weight0 = 1f });
            }
            var bind = new Matrix4x4[stone.Count];
            for (int i = 0; i < bind.Length; i++) bind[i] = Matrix4x4.identity;
            var mesh = new Mesh { name = key.name + " (merged)", hideFlags = HideFlags.HideAndDontSave };
            if (v.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            Merged[key] = mesh;
            return mesh;
        }

        void Start()
        {
            item = GetComponent<TidyItem>();
            // ComicHatching only adds its overlay to MeshRenderers: give the skinned stone the same hatching.
            var hatch = FindAnyObjectByType<UI.ComicHatching>();
            if (hatch && hatch.HatchMaterial && probe) UI.ComicHatching.AddOverlay(probe, hatch.HatchMaterial);
        }

        void Update()
        {
            if (pieces == null || !probe) return;
            float dt = Time.deltaTime;
            bool active = item && (item.IsHeld || item.IsPlaced);
            motion = Mathf.MoveTowards(motion, active ? 1f : 0f, dt * RampPerSecond);
            glow = Mathf.MoveTowards(glow, active ? 1f : GlowHeap, dt * RampPerSecond);

            if (!cam)
            {
                Camera c = Camera.main;
                if (c) cam = c.transform;
            }
            float fade = 1f;
            if (cam)
            {
                float d = Vector3.Distance(cam.position, transform.position);
                fade = 1f - Mathf.SmoothStep(0f, 1f, (d - FadeNear) / (FadeFar - FadeNear));
            }
            if (!probe.isVisible) return;   // keeps its pose; nobody sees the phase jump when it comes back

            float a = motion * fade, gl = glow * fade, t = Time.time + seed;
            if (a > 0.0005f)
            {
                // one slow breath for the whole head, each piece a little ahead or behind
                for (int i = 0; i < pieces.Length; i++)
                {
                    ref Piece pc = ref pieces[i];
                    if (pc.core)
                    {
                        float s = 1f + CoreSwell * a * Mathf.Sin(t * PulseSpeed);
                        pc.t.localScale = new Vector3(s, s, s);
                        pc.t.localPosition = pc.center * (1f - s) + Vector3.up * (CoreBob * a * Mathf.Sin(t * 1.3f));
                        continue;
                    }
                    float w = pc.speed, ph = pc.phase;
                    float breath = 0.5f - 0.5f * Mathf.Cos(t * BreathSpeed + ph * 0.15f);
                    Vector3 offset = pc.dir * (DriftOut * a * breath) + Vector3.up * (Bob * a * Mathf.Sin(t * w * 0.8f + ph * 1.7f));
                    float k = pc.wobble * a;
                    Quaternion q = Quaternion.Euler(k * Mathf.Sin(t * w * 0.9f + ph * 2.3f),
                                                    k * 0.7f * Mathf.Sin(t * w * 0.7f + ph * 3.1f),
                                                    k * Mathf.Sin(t * w * 1.1f + ph * 0.6f));
                    pc.t.localRotation = q;
                    pc.t.localPosition = pc.center + offset - q * pc.center;   // wobble about the piece's own center
                }
                posed = false;
            }
            else if (!posed)
            {
                for (int i = 0; i < pieces.Length; i++)
                {
                    pieces[i].t.localPosition = Vector3.zero;
                    pieces[i].t.localRotation = Quaternion.identity;
                    pieces[i].t.localScale = Vector3.one;
                }
                posed = true;
            }

            if (gl > 0.0005f || glowSet)
            {
                float f = 1f + GlowPulse * gl * Mathf.Sin(t * PulseSpeed);
                for (int i = 0; i < glows.Length; i++)
                {
                    if (!glows[i]) continue;
                    glows[i].GetPropertyBlock(block);   // keeps TidyItem's highlight / dim tint
                    block.SetColor(EmissionId, glowBase[i] * f);
                    glows[i].SetPropertyBlock(block);
                }
                glowSet = gl > 0.0005f;
            }
        }
    }
}
