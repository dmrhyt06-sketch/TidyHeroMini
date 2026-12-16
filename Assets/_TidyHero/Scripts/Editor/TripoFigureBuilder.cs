using System.Collections.Generic;
using System.Text;
using TidyHero.World;
using UnityEditor;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// TidyHero → Build Tripo Figures: bakes the owner's two Tripo AI models (rigged FBX + painted albedo, copied to
    /// <c>Models/Characters/Tripo*/</c>) into <c>Resources/HeroFigures/TripoFigures.asset</c> (<see cref="TripoFigureData"/>):
    /// the transform hierarchy, a copy of the skinned mesh with smoothed outline normals in its tangents, and a
    /// <c>TidyHero/TripoFigure</c> material with the per-figure grade (villain: charcoal lifted to plum, magenta runes glow).
    /// Also fixes the import settings (no materials / animation, texture 1024 sRGB + mipmaps). No scene rebuild needed.
    /// </summary>
    public static partial class TripoFigureBuilder
    {
        const string AssetPath = "Assets/_TidyHero/Resources/HeroFigures/TripoFigures.asset";

        sealed class Spec
        {
            public TripoKind kind;
            public string name, fbx, tex, glb;
            public float height;
            public Color lift;
            public Vector4 grade, glowHue;
            public bool glow;
            public bool authored;   // our Blender hero: palette texture (alpha = glow), clean weights, own hands / cape
        }

        const string HeroesDir = "Assets/_TidyHero/Models/Characters/Heroes/";

        /// <summary>One of our Blender-made heroes (<c>Modeling/Blender/heroes/build_heroes.py</c> writes the glb + palette).</summary>
        static Spec Authored(TripoKind kind, string name, float height) => new Spec
        {
            kind = kind, name = name, height = height, authored = true,
            glb = HeroesDir + name + ".glb.bytes", tex = HeroesDir + name + "_Palette.png",
            lift = new Color(0.10f, 0.08f, 0.16f),
            grade = new Vector4(1f, 1f, 0.92f, 0f),
            glow = true,
        };

        static readonly Spec[] Specs =
        {
            Authored(TripoKind.Team, "Team", 1.9f),
            Authored(TripoKind.Ember, "Ember", 1.84f),
            Authored(TripoKind.Tide, "Tide", 1.8f),
            Authored(TripoKind.Grove, "Grove", 2.02f),
            Authored(TripoKind.Spark, "Spark", 1.7f),
            Authored(TripoKind.Hero, "Brightbolt", 1.86f),
            Authored(TripoKind.Caped, "Solvane", 1.95f),
            new Spec
            {
                kind = TripoKind.Villain, name = "Dreadcrown", height = 2.0f,
                fbx = "Assets/_TidyHero/Models/Characters/TripoVillain/TripoVillain.fbx",
                tex = "Assets/_TidyHero/Models/Characters/TripoVillain/TripoVillain_Albedo.jpg",
                lift = new Color(0.30f, 0.20f, 0.36f),               // charcoal armour -> plum mid-tones
                grade = new Vector4(1.12f, 1.08f, 0.9f, -0.5f),
                glow = true, glowHue = new Vector4(0.875f, 0.075f, 0.42f, 0.62f), // the magenta runes / sparks
            },
        };

        [MenuItem("TidyHero/Build Tripo Figures")]
        public static void BuildMenu() => Debug.Log(Build());

        public static string Build()
        {
            var log = new StringBuilder("Tripo figures:");
            var data = AssetDatabase.LoadAssetAtPath<TripoFigureData>(AssetPath);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<TripoFigureData>();
                AssetDatabase.CreateAsset(data, AssetPath);
            }
            foreach (Object sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(AssetPath)) Object.DestroyImmediate(sub, true);

            var entries = new List<TripoFigureData.Entry>();
            foreach (Spec s in Specs)
            {
                if (s.glb != null)
                {
                    var bytes = AssetDatabase.LoadAssetAtPath<TextAsset>(s.glb);
                    if (!bytes) { log.Append($"\n  {s.name}: missing {s.glb}"); continue; }
                    Texture2D palette = s.authored ? FixPaletteImport(s.tex) : null;
                    if (s.authored && !palette) { log.Append($"\n  {s.name}: missing {s.tex}"); continue; }
                    GlbReader.Result g = GlbReader.Load(bytes.bytes);
                    try
                    {
                        TripoFigureData.Entry e = Bake(g.root, s, s.authored ? palette : g.baseColor, data, log);
                        if (e != null) entries.Add(e);
                    }
                    finally
                    {
                        var sm = g.root.GetComponentInChildren<SkinnedMeshRenderer>();
                        if (sm) Object.DestroyImmediate(sm.sharedMesh);
                        Object.DestroyImmediate(g.root);
                        if (g.baseColor) Object.DestroyImmediate(g.baseColor);
                    }
                    continue;
                }
                if (!FixImport(s)) { log.Append($"\n  {s.name}: missing {s.fbx} / {s.tex}"); continue; }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(s.fbx);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(s.tex);
                GameObject go = Object.Instantiate(prefab);
                try
                {
                    TripoFigureData.Entry e = Bake(go, s, tex, data, log);
                    if (e != null) entries.Add(e);
                }
                finally { Object.DestroyImmediate(go); }
            }
            data.figures = entries.ToArray();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        /// <summary>The palette of a Blender hero: flat 8 px swatches looked up at their centres (point, no mipmaps, no
        /// compression: neighbouring swatches must never bleed), alpha = 1 - glow.</summary>
        static Texture2D FixPaletteImport(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return null;
            bool dirty = false;
            void Set<T>(T now, T want, System.Action<T> set) { if (!EqualityComparer<T>.Default.Equals(now, want)) { set(want); dirty = true; } }
            Set(ti.textureType, TextureImporterType.Default, v => ti.textureType = v);
            Set(ti.sRGBTexture, true, v => ti.sRGBTexture = v);
            Set(ti.mipmapEnabled, false, v => ti.mipmapEnabled = v);
            Set(ti.textureCompression, TextureImporterCompression.Uncompressed, v => ti.textureCompression = v);
            Set(ti.wrapMode, TextureWrapMode.Clamp, v => ti.wrapMode = v);
            Set(ti.filterMode, FilterMode.Point, v => ti.filterMode = v);
            Set(ti.alphaSource, TextureImporterAlphaSource.FromInput, v => ti.alphaSource = v);
            Set(ti.alphaIsTransparency, false, v => ti.alphaIsTransparency = v);
            Set(ti.npotScale, TextureImporterNPOTScale.None, v => ti.npotScale = v);
            if (dirty) ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static bool FixImport(Spec s)
        {
            if (AssetImporter.GetAtPath(s.fbx) is not ModelImporter mi || AssetImporter.GetAtPath(s.tex) is not TextureImporter ti) return false;
            bool dirty = false;
            void Set<T>(T now, T want, System.Action<T> set) { if (!EqualityComparer<T>.Default.Equals(now, want)) { set(want); dirty = true; } }
            Set(mi.materialImportMode, ModelImporterMaterialImportMode.None, v => mi.materialImportMode = v);
            Set(mi.importAnimation, false, v => mi.importAnimation = v);
            Set(mi.animationType, ModelImporterAnimationType.Generic, v => mi.animationType = v);
            Set(mi.avatarSetup, ModelImporterAvatarSetup.NoAvatar, v => mi.avatarSetup = v);
            Set(mi.importCameras, false, v => mi.importCameras = v);
            Set(mi.importLights, false, v => mi.importLights = v);
            Set(mi.isReadable, true, v => mi.isReadable = v);           // the builder copies the mesh; the FBX itself never ships
            Set(mi.importBlendShapes, false, v => mi.importBlendShapes = v);
            if (dirty) mi.SaveAndReimport();

            dirty = false;
            Set(ti.textureType, TextureImporterType.Default, v => ti.textureType = v);
            Set(ti.sRGBTexture, true, v => ti.sRGBTexture = v);
            Set(ti.mipmapEnabled, true, v => ti.mipmapEnabled = v);
            Set(ti.maxTextureSize, 1024, v => ti.maxTextureSize = v);     // the figures are small on screen; the villain's source is 4096
            Set(ti.textureCompression, TextureImporterCompression.Compressed, v => ti.textureCompression = v);
            Set(ti.wrapMode, TextureWrapMode.Clamp, v => ti.wrapMode = v);
            Set(ti.filterMode, FilterMode.Bilinear, v => ti.filterMode = v);
            Set(ti.anisoLevel, 1, v => ti.anisoLevel = v);
            Set(ti.alphaSource, TextureImporterAlphaSource.None, v => ti.alphaSource = v);
            if (dirty) ti.SaveAndReimport();
            return true;
        }

        /// <summary>
        /// Tripo's auto-rig weights a long cape / skirt partly to the arms (it hangs beside the hands at rest), so every arm
        /// pose dragged the cloth up like wings. Below the hips line, an arm-chain weight on a vertex that is not close to the
        /// arm / hand / finger bones themselves moves to the nearest hip / leg bone (weights stay normalised); up to 0.2 above
        /// it, a vertex that also carries >= 15 % leg / hips weight loses all of its arm weight.
        /// </summary>
        static int FreeCapeFromArms(Mesh mesh, SkinnedMeshRenderer smr, Transform root)
        {
            Transform[] bones = smr.bones;
            Matrix4x4[] bind = mesh.bindposes;
            Matrix4x4 toRoot = root.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            int nb = bones.Length;
            var pos = new Vector3[nb];
            for (int i = 0; i < nb; i++) pos[i] = toRoot.MultiplyPoint3x4(bind[i].inverse.MultiplyPoint3x4(Vector3.zero));
            int IndexOf(Transform t) { for (int i = 0; i < nb; i++) if (bones[i] == t) return i; return -1; }
            var child = new int[nb];
            var arm = new bool[nb];
            var lower = new List<int>();
            for (int i = 0; i < nb; i++)
            {
                child[i] = bones[i].childCount > 0 ? IndexOf(bones[i].GetChild(0)) : -1;
                string n = bones[i].name;
                arm[i] = n.Contains("Arm") || n.Contains("Hand") || n.Contains("Shoulder") || n.StartsWith("TH_");
                if (n.EndsWith(":Hips") || n.EndsWith("UpLeg") || n.EndsWith("LeftLeg") || n.EndsWith("RightLeg")) lower.Add(i);
            }
            float SegDist(Vector3 p, int b)
            {
                Vector3 a = pos[b], c = child[b] >= 0 ? pos[child[b]] : pos[b];
                Vector3 ab = c - a;
                float t = ab.sqrMagnitude > 1e-10f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                return Vector3.Distance(p, a + ab * t);
            }
            int hips = IndexOf(smr.rootBone);
            float hipsY = hips >= 0 ? pos[hips].y : 0.5f;
            Vector3[] v = mesh.vertices;
            BoneWeight[] w = mesh.boneWeights;
            int moved = 0;

            // Small loose islands (the villain's energy sparks round the claws) ride rigidly on the nearest hand: split
            // between hand and hips they stretched into long streaks.
            int[] island = Islands(mesh, v);
            var count = new Dictionary<int, int>();
            var centre = new Dictionary<int, Vector3>();
            for (int i = 0; i < v.Length; i++)
            {
                count[island[i]] = (count.TryGetValue(island[i], out int c) ? c : 0) + 1;
                centre[island[i]] = (centre.TryGetValue(island[i], out Vector3 s) ? s : Vector3.zero) + toRoot.MultiplyPoint3x4(v[i]);
            }
            int handR = -1, handL = -1;
            for (int b = 0; b < nb; b++) { if (bones[b].name.EndsWith("RightHand")) handR = b; if (bones[b].name.EndsWith("LeftHand")) handL = b; }
            var rigid = new Dictionary<int, int>();
            foreach (var kv in count)
            {
                if (kv.Value > v.Length / 50 || handR < 0 || handL < 0) continue;
                Vector3 cc = centre[kv.Key] / kv.Value;
                float dr = SegDist(cc, handR), dl = SegDist(cc, handL);
                if (Mathf.Min(dr, dl) < 0.16f) rigid[kv.Key] = dr < dl ? handR : handL;
            }

            // Round 33 (owner: "the skirt plates beside his hips"): the villain's arms are their own mesh islands (gauntlet + claws,
            // ~99 % arm weight). Where a forearm hangs by the hip, some of its vertices also carried hip / thigh weight (and the
            // graded rule below added more, the thick gauntlet is > 9 cm from the bone), so with the arms out those vertices stayed
            // at the thigh and drew dark stretched "plates". An arm island keeps arm weights only.
            var armSum = new Dictionary<int, float>();
            for (int i = 0; i < v.Length; i++)
            {
                BoneWeight q = w[i];
                float a = (arm[q.boneIndex0] ? q.weight0 : 0f) + (arm[q.boneIndex1] ? q.weight1 : 0f) + (arm[q.boneIndex2] ? q.weight2 : 0f) + (arm[q.boneIndex3] ? q.weight3 : 0f);
                armSum[island[i]] = (armSum.TryGetValue(island[i], out float f) ? f : 0f) + a;
            }
            bool ArmIsland(int id) => count[id] >= 30 && armSum[id] / count[id] > 0.8f;
            var orphan = new List<int>(); // arm-island vertices with no arm weight at all (gauntlet flaps left on the thigh)

            for (int i = 0; i < v.Length; i++)
            {
                if (rigid.TryGetValue(island[i], out int hb))
                {
                    w[i] = new BoneWeight { boneIndex0 = hb, weight0 = 1f };
                    moved++;
                    continue;
                }
                if (ArmIsland(island[i]))
                {
                    BoneWeight q = w[i];
                    int[] ai = { q.boneIndex0, q.boneIndex1, q.boneIndex2, q.boneIndex3 };
                    float[] aw = { q.weight0, q.weight1, q.weight2, q.weight3 };
                    float keep = 0f;
                    for (int k = 0; k < 4; k++) { if (!arm[ai[k]]) aw[k] = 0f; keep += aw[k]; }
                    if (keep <= 0f) { orphan.Add(i); continue; }
                    if (keep > 0.999f) continue;
                    for (int k = 0; k < 4; k++) aw[k] /= keep;
                    for (int a = 0; a < 4; a++) for (int c = a + 1; c < 4; c++) if (aw[c] > aw[a]) { (aw[a], aw[c]) = (aw[c], aw[a]); (ai[a], ai[c]) = (ai[c], ai[a]); }
                    w[i] = new BoneWeight { boneIndex0 = ai[0], weight0 = aw[0], boneIndex1 = ai[1], weight1 = aw[1], boneIndex2 = ai[2], weight2 = aw[2], boneIndex3 = ai[3], weight3 = aw[3] };
                    moved++;
                    continue;
                }
                Vector3 p = toRoot.MultiplyPoint3x4(v[i]);
                if (p.y > hipsY + 0.2f) continue;
                BoneWeight bw = w[i];
                int[] idx = { bw.boneIndex0, bw.boneIndex1, bw.boneIndex2, bw.boneIndex3 };
                float[] wt = { bw.weight0, bw.weight1, bw.weight2, bw.weight3 };
                float freed = 0f, nearArm = float.MaxValue, lowerW = 0f;
                for (int k = 0; k < 4; k++) if (wt[k] > 0f && lower.Contains(idx[k])) lowerW += wt[k];
                for (int b = 0; b < nb; b++) if (arm[b]) nearArm = Mathf.Min(nearArm, SegDist(p, b));
                // graded: the hand / claws keep their weights, the cloth further out goes to the hips / legs
                float share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.035f, 0.09f, nearArm)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hipsY + 0.08f, hipsY - 0.02f, p.y));
                // round 32 (owner: "something like a weapon under his arms"): cloth weighted to a leg / the hips AND a hand
                // stretched into a blade-like sheet from the hip to the hand in every arms-out pose: such a vertex is cloth,
                // all of its arm weight goes to the lower body (fingers and claws never carry leg weights).
                if (lowerW >= 0.15f) share = 1f;
                if (share <= 0.001f) continue;
                for (int k = 0; k < 4; k++) if (wt[k] > 0f && arm[idx[k]]) { float d = wt[k] * share; freed += d; wt[k] -= d; }
                if (freed <= 0f) continue;
                int best = hips; float bd = float.MaxValue;
                foreach (int b in lower) { float d = SegDist(p, b); if (d < bd) { bd = d; best = b; } }
                // add to an existing slot of that bone, else to the emptied slot
                int slot = -1;
                for (int k = 0; k < 4; k++) if (wt[k] > 0f && idx[k] == best) slot = k;
                if (slot < 0) for (int k = 0; k < 4; k++) if (wt[k] <= 0f) { slot = k; break; }
                if (slot < 0)
                {
                    // no free slot: the smallest one gives up its rest too
                    slot = 0;
                    for (int k = 1; k < 4; k++) if (wt[k] < wt[slot]) slot = k;
                    freed += wt[slot];
                    wt[slot] = 0f;
                }
                idx[slot] = best; wt[slot] += freed;
                // sort by weight (Unity expects descending)
                for (int a = 0; a < 4; a++) for (int c = a + 1; c < 4; c++) if (wt[c] > wt[a]) { (wt[a], wt[c]) = (wt[c], wt[a]); (idx[a], idx[c]) = (idx[c], idx[a]); }
                w[i] = new BoneWeight { boneIndex0 = idx[0], weight0 = wt[0], boneIndex1 = idx[1], weight1 = wt[1], boneIndex2 = idx[2], weight2 = wt[2], boneIndex3 = idx[3], weight3 = wt[3] };
                moved++;
            }
            // An arm-island vertex with no arm weight takes the weights of the nearest arm-weighted vertex of its island.
            foreach (int i in orphan)
            {
                int bestJ = -1; float bd = float.MaxValue;
                for (int j = 0; j < v.Length; j++)
                {
                    if (island[j] != island[i]) continue;
                    BoneWeight q = w[j];
                    if (!arm[q.boneIndex0] || q.weight0 < 0.5f) continue;
                    float d = (v[j] - v[i]).sqrMagnitude;
                    if (d < bd) { bd = d; bestJ = j; }
                }
                if (bestJ >= 0) { w[i] = w[bestJ]; moved++; }
            }
            if (orphan.Count > 0) Debug.Log($"Tripo builder: {orphan.Count} arm-island vertices without arm weight re-weighted to the arm");
            mesh.boneWeights = w;
            return moved;
        }

        /// <summary>Connected mesh islands (triangles + vertices welded by position): island id per vertex.</summary>
        static int[] Islands(Mesh mesh, Vector3[] v)
        {
            var parent = new int[v.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[a] = b; }
            var first = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 1e4f), Mathf.RoundToInt(v[i].y * 1e4f), Mathf.RoundToInt(v[i].z * 1e4f));
                if (first.TryGetValue(k, out int j)) Union(i, j); else first[k] = i;
            }
            int[] t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3) { Union(t[i], t[i + 1]); Union(t[i], t[i + 2]); }
            var id = new int[v.Length];
            for (int i = 0; i < v.Length; i++) id[i] = Find(i);
            return id;
        }

        static TripoFigureData.Entry Bake(GameObject go, Spec s, Texture2D tex, TripoFigureData data, StringBuilder log)
        {
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!smr || !smr.sharedMesh) { log.Append($"\n  {s.name}: no skinned mesh"); return null; }


            // hierarchy (depth first, parents before children), root itself excluded
            var nodes = new List<Transform>();
            void Walk(Transform t) { foreach (Transform c in t) { nodes.Add(c); Walk(c); } }
            Walk(go.transform);
            var index = new Dictionary<Transform, int>();
            for (int i = 0; i < nodes.Count; i++) index[nodes[i]] = i;

            var e = new TripoFigureData.Entry
            {
                kind = s.kind, displayName = s.name, height = s.height,
                names = new string[nodes.Count], parents = new int[nodes.Count],
                localPos = new Vector3[nodes.Count], localRot = new Quaternion[nodes.Count], localScale = new Vector3[nodes.Count],
            };
            for (int i = 0; i < nodes.Count; i++)
            {
                Transform t = nodes[i];
                e.names[i] = t.name;
                e.parents[i] = t.parent == go.transform ? -1 : index[t.parent];
                e.localPos[i] = t.localPosition;
                e.localRot[i] = t.localRotation;
                e.localScale[i] = t.localScale;
            }
            e.rendererNode = index[smr.transform];
            e.bones = new int[smr.bones.Length];
            for (int i = 0; i < smr.bones.Length; i++) e.bones[i] = index[smr.bones[i]];
            e.rootBone = index[smr.rootBone];

            // mesh copy + smoothed normals (welded by position) in the tangents for the outline
            Mesh src = smr.sharedMesh;
            Mesh mesh = Object.Instantiate(src);
            mesh.name = $"Tripo_{s.name}";
            if (s.kind == TripoKind.Villain) log.Append($"\n  {s.name}: spark / lightning triangles removed from the hands: {RemoveHandSparks(mesh, smr, go.transform)}");
            Vector3[] v = mesh.vertices, n = mesh.normals;
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => new(Mathf.RoundToInt(p.x * 1e4f), Mathf.RoundToInt(p.y * 1e4f), Mathf.RoundToInt(p.z * 1e4f));
            for (int i = 0; i < v.Length; i++) { var k = Key(v[i]); sum[k] = (sum.TryGetValue(k, out Vector3 a) ? a : Vector3.zero) + n[i]; }
            var tan = new Vector4[v.Length];
            for (int i = 0; i < v.Length; i++) { Vector3 sn = sum[Key(v[i])].normalized; if (sn.sqrMagnitude < 0.5f) sn = n[i]; tan[i] = new Vector4(sn.x, sn.y, sn.z, 1f); }
            mesh.tangents = tan;
            int moved = s.authored ? 0 : FreeCapeFromArms(mesh, smr, go.transform);   // Blender heroes: clean weights already
            if (s.kind == TripoKind.Villain) log.Append($"\n  {s.name}: skirt: {ReweightSkirt(mesh, smr, go.transform)}");
            if (s.kind == TripoKind.Villain) log.Append($"\n  {s.name}: hip-to-hand bridge triangles cut: {CutArmBridges(mesh, smr, go.transform)}");
            mesh.colors = null;
            mesh.uv2 = null;
            mesh.UploadMeshData(true);
            AssetDatabase.AddObjectToAsset(mesh, data);
            e.mesh = mesh;

            var mat = new Material(Shader.Find("TidyHero/TripoFigure")) { name = $"Tripo_{s.name}" };
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_Lift", s.lift);
            mat.SetVector("_Grade", s.grade);
            mat.SetVector("_GlowHue", s.glowHue);
            mat.SetFloat("_GlowOn", s.authored ? 2f : s.glow ? 1f : 0f);   // 2 = glow from the palette's alpha
            mat.SetVector("_Misc", new Vector4(1.25f, 0.8f, 2.0f, s.height));
            AssetDatabase.AddObjectToAsset(mat, data);
            e.material = mat;

            // rest bounds in model-root space (rest pose = bind pose)
            Matrix4x4 m = go.transform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (Vector3 p in v) { float y = m.MultiplyPoint3x4(p).y; minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
            e.restMinY = minY;
            e.restHeight = maxY - minY;
            if (s.authored) e.height = e.restHeight;   // modelled at real size in Blender: shown 1:1
            Transform hips = smr.rootBone;
            e.restHips = go.transform.InverseTransformPoint(hips.position);

            Transform rh = null;
            foreach (Transform t in nodes) if (t.name.EndsWith("RightHand")) rh = t;
            float rhx = rh ? go.transform.InverseTransformPoint(rh.position).x : 0f;
            log.Append($"\n  {s.name}: cape / skirt vertices freed from the arms: {moved}");
            log.Append($"\n  {s.name}: {mesh.triangles.Length / 3} tris, {mesh.vertexCount} verts, {smr.bones.Length} bones, 1 material, " +
                       $"rest height {e.restHeight:0.000} m (min y {minY:0.000}), hips {e.restHips:F3}, RightHand x {rhx:0.000} -> shown {s.height} m");
            return e;
        }
    }
}
