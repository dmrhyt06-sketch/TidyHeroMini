using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Imports .stl files (binary or ASCII), e.g. OpenSCAD exports, as a Mesh asset.
    /// Converts OpenSCAD's Z-up right-handed space to Unity's Y-up left-handed space,
    /// smooths normals below an angle threshold and adds box-projected UVs in meters.
    /// </summary>
    // v3: robust normals for tiny parts; v4: per-part push-out against z-fighting; v5: catalog mesh LODs;
    // v6: NO mesh LODs (see below). Soft shading (SoftShaded list) is synced per file, without a version bump.
    [ScriptedImporter(6, "stl")]
    public class StlImporter : ScriptedImporter
    {
        // No Unity mesh LODs (MeshLodUtility.GenerateMeshLods), for any model. v5 gave the catalog items 4 LODs picked by
        // screen size: our items are many small separate parts (one mesh per material part), and the simplifier
        // collapsed thin parts (jar bodies, grips, trims) into slivers or nothing, so racks and the heap lost parts and
        // their shadows a few meters away and they "grew back" when the player walked up (owner playtest). Full detail
        // costs ~25 % more triangles, which the GPU handles easily; the frame cost is draw calls, not triangles.

        // ---------------- Soft shading ("Shade Smooth / Auto Smooth") ----------------
        // THE LIST: STL files whose name starts with one of these prefixes are shaded soft, like Blender's Shade Auto
        // Smooth + Weighted Normal (face area): faces meeting at less than the angle share one normal, and every flat
        // region (coplanar triangles) weighs by its area, so big flat plates stay flat and only small facets and
        // chamfers between them blend (no blobs). Edges sharper than the angle stay hard. Everything else keeps the
        // meta's smoothingAngle (40) and the plain behaviour, unchanged.
        // To soften another model: add its file-name prefix ("<model>__" for one furniture/item model, "<family>_<v>__"
        // for one catalog variant, which covers all 5 owners). Saving the script reimports only the files that
        // entered or left the list (StlSoftShadingSync below), no version bump needed.
        // Empty for now (owner: smooth shading off again after the test on the Team/proto suits and round_shield 1/4).
        // Kept for later use, e.g. ("suitpart_team_", 55f) or ("round_shield_1__", 55f).
        public static readonly (string prefix, float angle)[] SoftShaded = { };

        /// <summary>Soft-shading angle for this file name, or -1 when it is not in <see cref="SoftShaded"/>.</summary>
        public static float SoftAngleFor(string fileName)
        {
            foreach (var (prefix, angle) in SoftShaded)
                if (fileName.StartsWith(prefix, System.StringComparison.Ordinal)) return angle;
            return -1f;
        }

        [Tooltip("Uniform scale applied to the file's units (OpenSCAD models here are in meters).")]
        public float scale = 1f;

        [Tooltip("Treat the file as Z-up (OpenSCAD, most CAD tools) and convert to Unity's Y-up.")]
        public bool zUp = true;

        [Range(0f, 180f), Tooltip("Faces meeting at less than this angle share smooth normals.")]
        public float smoothingAngle = 40f;

        public override void OnImportAsset(AssetImportContext ctx)
        {
            byte[] bytes = File.ReadAllBytes(ctx.assetPath);
            List<Vector3> corners = IsBinary(bytes) ? ReadBinary(bytes) : ReadAscii(bytes);

            // Axis conversion. Swapping Y/Z mirrors the space, so triangle winding is flipped too.
            for (int i = 0; i < corners.Count; i += 3)
            {
                Vector3 a = Convert(corners[i]), b = Convert(corners[i + 1]), c = Convert(corners[i + 2]);
                corners[i] = a;
                if (zUp) { corners[i + 1] = c; corners[i + 2] = b; }
                else { corners[i + 1] = b; corners[i + 2] = c; }
            }

            float soft = SoftAngleFor(Path.GetFileName(ctx.assetPath));
            Mesh mesh = BuildMesh(corners, soft >= 0f ? soft : smoothingAngle, PartOffset(ctx.assetPath), soft >= 0f);
            mesh.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            ctx.AddObjectToAsset("mesh", mesh);
            ctx.SetMainObject(mesh);
        }

        /// <summary>
        /// Multi-material models are split into one file per part ("model__part.stl"). Parts that touch on
        /// the same surface flicker (z-fighting), so every part except the main "body" is pushed out along
        /// its normals by a fraction of a millimetre, a slightly different amount per part name.
        /// </summary>
        static float PartOffset(string assetPath)
        {
            string name = Path.GetFileNameWithoutExtension(assetPath);
            int split = name.LastIndexOf("__", System.StringComparison.Ordinal);
            if (split < 0) return 0f;
            string part = name.Substring(split + 2);
            if (part == "body") return 0f;
            int h = 0;
            foreach (char c in part) h = (h * 31 + c) & 0x7fffffff;
            return 0.0003f + (h % 4) * 0.00015f;
        }

        Vector3 Convert(Vector3 p) => (zUp ? new Vector3(p.x, p.z, p.y) : p) * scale;

        // ---------------- Parsing ----------------

        static bool IsBinary(byte[] bytes)
        {
            if (bytes.Length < 84) return false;
            uint count = System.BitConverter.ToUInt32(bytes, 80);
            return 84L + count * 50L == bytes.Length;
        }

        static List<Vector3> ReadBinary(byte[] bytes)
        {
            uint count = System.BitConverter.ToUInt32(bytes, 80);
            var list = new List<Vector3>((int)count * 3);
            int offset = 84;
            for (uint t = 0; t < count; t++)
            {
                offset += 12; // facet normal (recomputed)
                for (int k = 0; k < 3; k++)
                {
                    list.Add(new Vector3(
                        System.BitConverter.ToSingle(bytes, offset),
                        System.BitConverter.ToSingle(bytes, offset + 4),
                        System.BitConverter.ToSingle(bytes, offset + 8)));
                    offset += 12;
                }
                offset += 2; // attribute byte count
            }
            return list;
        }

        static List<Vector3> ReadAscii(byte[] bytes)
        {
            var list = new List<Vector3>();
            string text = Encoding.ASCII.GetString(bytes);
            using var reader = new StringReader(text);
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (!line.StartsWith("vertex")) continue;
                string[] p = line.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
                list.Add(new Vector3(
                    float.Parse(p[1], CultureInfo.InvariantCulture),
                    float.Parse(p[2], CultureInfo.InvariantCulture),
                    float.Parse(p[3], CultureInfo.InvariantCulture)));
            }
            return list;
        }

        // ---------------- Mesh building ----------------

        static Vector3Int Key(Vector3 p, float q) =>
            new(Mathf.RoundToInt(p.x / q), Mathf.RoundToInt(p.y / q), Mathf.RoundToInt(p.z / q));

        static Mesh BuildMesh(List<Vector3> corners, float smoothingAngle, float pushOut, bool areaWeighted = false)
        {
            int triCount = corners.Count / 3;
            var faceNormals = new Vector3[triCount];
            var faceWeighted = new Vector3[triCount];
            var valid = new bool[triCount];

            for (int t = 0; t < triCount; t++)
            {
                Vector3 a = corners[t * 3], b = corners[t * 3 + 1], c = corners[t * 3 + 2];
                Vector3 n = Vector3.Cross(b - a, c - a);
                float len = n.magnitude;
                valid[t] = len > 1e-12f;
                faceWeighted[t] = n;
                faceNormals[t] = valid[t] ? n / len : Vector3.up;
            }

            // Group triangle corners that share a position.
            const float weldTolerance = 1e-5f;
            var groups = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < corners.Count; i++)
            {
                if (!valid[i / 3]) continue;
                Vector3Int key = Key(corners[i], weldTolerance);
                if (!groups.TryGetValue(key, out List<int> g)) groups[key] = g = new List<int>();
                g.Add(i);
            }

            // Soft shading: flat regions (edge-connected coplanar triangles) and their areas.
            int[] region = null;
            float[] regionArea = null;
            if (areaWeighted) (region, regionArea) = FlatRegions(corners, faceNormals, faceWeighted, valid, weldTolerance);
            var seenRegions = new List<int>(16);

            float cosLimit = Mathf.Cos(smoothingAngle * Mathf.Deg2Rad);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var indices = new List<int>(corners.Count);
            var lookup = new Dictionary<(Vector3Int, Vector3Int), int>();

            for (int t = 0; t < triCount; t++)
            {
                if (!valid[t]) continue;
                for (int k = 0; k < 3; k++)
                {
                    int i = t * 3 + k;
                    Vector3 p = corners[i];
                    Vector3Int pk = Key(p, weldTolerance);

                    Vector3 sum = Vector3.zero;
                    if (areaWeighted)
                    {
                        // Each flat region around the corner counts once, weighted by its whole area.
                        seenRegions.Clear();
                        foreach (int j in groups[pk])
                        {
                            int tj = j / 3, r = region[tj];
                            if (seenRegions.Contains(r) || Vector3.Dot(faceNormals[tj], faceNormals[t]) < cosLimit) continue;
                            seenRegions.Add(r);
                            sum += faceNormals[tj] * regionArea[r];
                        }
                    }
                    else
                        foreach (int j in groups[pk])
                        {
                            int tj = j / 3;
                            if (Vector3.Dot(faceNormals[tj], faceNormals[t]) >= cosLimit) sum += faceWeighted[tj];
                        }
                    // Normalize by hand: Vector3.normalized returns zero below 1e-5, which happens for
                    // millimetre-sized parts (the sum is area-weighted). Zero normals break lighting
                    // and bloom turns the bad pixels into big white flares.
                    float sumLen = sum.magnitude;
                    Vector3 n = sumLen > 1e-12f ? sum / sumLen : faceNormals[t];

                    var key = (pk, Key(n, 1e-3f));
                    if (!lookup.TryGetValue(key, out int index))
                    {
                        index = vertices.Count;
                        lookup[key] = index;
                        vertices.Add(p + n * pushOut);
                        normals.Add(n);
                        uvs.Add(BoxUv(p, n));
                    }
                    indices.Add(index);
                }
            }

            var mesh = new Mesh();
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>
        /// Groups triangles into flat regions (sharing a welded edge, normals within ~0.5°) and returns each
        /// triangle's region and every region's area, for the face-area weighted soft normals.
        /// </summary>
        static (int[] region, float[] area) FlatRegions(List<Vector3> corners, Vector3[] faceNormals, Vector3[] faceWeighted,
            bool[] valid, float weld)
        {
            int triCount = faceNormals.Length;
            var parent = new int[triCount];
            for (int t = 0; t < triCount; t++) parent[t] = t;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }

            const float coplanar = 0.99996f;
            var edges = new Dictionary<(Vector3Int, Vector3Int), int>();
            for (int t = 0; t < triCount; t++)
            {
                if (!valid[t]) continue;
                for (int k = 0; k < 3; k++)
                {
                    Vector3Int a = Key(corners[t * 3 + k], weld), b = Key(corners[t * 3 + (k + 1) % 3], weld);
                    bool aFirst = a.x != b.x ? a.x < b.x : a.y != b.y ? a.y < b.y : a.z < b.z;
                    var e = aFirst ? (a, b) : (b, a);
                    if (!edges.TryGetValue(e, out int other)) { edges[e] = t; continue; }
                    if (Vector3.Dot(faceNormals[t], faceNormals[other]) >= coplanar)
                    {
                        int ra = Find(t), rb = Find(other);
                        if (ra != rb) parent[ra] = rb;
                    }
                }
            }

            var region = new int[triCount];
            var index = new Dictionary<int, int>();
            var areas = new List<float>();
            for (int t = 0; t < triCount; t++)
            {
                int root = Find(t);
                if (!index.TryGetValue(root, out int r)) { r = areas.Count; index[root] = r; areas.Add(0f); }
                region[t] = r;
                if (valid[t]) areas[r] += faceWeighted[t].magnitude * 0.5f;
            }
            return (region, areas.ToArray());
        }

        /// <summary>Box projection in meters so tiling textures can be used later.</summary>
        static Vector2 BoxUv(Vector3 p, Vector3 n)
        {
            Vector3 a = new(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            if (a.y >= a.x && a.y >= a.z) return new Vector2(p.x, p.z);
            if (a.x >= a.z) return new Vector2(p.z, p.y);
            return new Vector2(p.x, p.y);
        }
    }

    /// <summary>
    /// Keeps imports in step with <see cref="StlImporter.SoftShaded"/> without an importer version bump (which would
    /// reimport all ~2,000 STLs): after each script load it compares the list with the one this Library last applied
    /// (Library/TidyHero/StlSoftShading.txt) and reimports only the STLs that entered or left it, or whose angle changed.
    /// </summary>
    [UnityEditor.InitializeOnLoad]
    static class StlSoftShadingSync
    {
        const string StampPath = "Library/TidyHero/StlSoftShading.txt";
        const string Algorithm = "area-weighted-v1"; // change when the soft normal code changes

        static StlSoftShadingSync() => UnityEditor.EditorApplication.delayCall += Sync;

        static void Sync()
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
            var lines = new List<string> { Algorithm };
            foreach (var (prefix, angle) in StlImporter.SoftShaded)
                lines.Add(prefix + "|" + angle.ToString(CultureInfo.InvariantCulture));

            string[] old = File.Exists(StampPath) ? File.ReadAllLines(StampPath) : new string[0];
            if (old.Length == lines.Count && System.Linq.Enumerable.SequenceEqual(old, lines)) return;

            // Old entries reimport too (removed from the list, or angle/algorithm changed).
            var prefixes = new HashSet<string>();
            bool algorithmChanged = old.Length == 0 || old[0] != Algorithm;
            var oldSet = new HashSet<string>(old);
            for (int i = 1; i < old.Length; i++) if (!lines.Contains(old[i])) prefixes.Add(old[i].Split('|')[0]);
            for (int i = 1; i < lines.Count; i++) if (algorithmChanged || !oldSet.Contains(lines[i])) prefixes.Add(lines[i].Split('|')[0]);

            var paths = new List<string>();
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Mesh", new[] { "Assets" }))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".stl", System.StringComparison.OrdinalIgnoreCase)) continue;
                string file = Path.GetFileName(path);
                foreach (string p in prefixes) if (file.StartsWith(p, System.StringComparison.Ordinal)) { paths.Add(path); break; }
            }

            UnityEditor.AssetDatabase.StartAssetEditing();
            try { foreach (string path in paths) UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceUpdate); }
            finally { UnityEditor.AssetDatabase.StopAssetEditing(); }

            Directory.CreateDirectory(Path.GetDirectoryName(StampPath));
            File.WriteAllLines(StampPath, lines);
            Debug.Log($"[TidyHero] STL soft shading: reimported {paths.Count} files ({string.Join(", ", prefixes)}).");
        }
    }
}
