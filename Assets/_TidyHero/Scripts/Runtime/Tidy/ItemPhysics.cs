using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// Physics setup shared by every loose item (runtime catalog items and the builder's hand-made ones):
    /// the "Item" / "Player" layers, colliders that follow the visible shape, and waking the bodies that
    /// rest on an item when it is taken away.
    ///
    /// Layers (named in ProjectSettings/TagManager, the pair is ignored here in code so it survives any
    /// scene rebuild): the player's CharacterController walks straight through loose items, while items
    /// still collide with the floor, furniture, fixtures and each other, and raycasts still hit them.
    /// </summary>
    public static class ItemPhysics
    {
        public const int ItemLayer = 8;
        public const int PlayerLayer = 9;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init() => Physics.IgnoreLayerCollision(ItemLayer, PlayerLayer, true);

        // Point clouds for parts too detailed for a convex hull (PhysX caps hulls at 256 polygons), one per
        // source mesh so all copies share one cooked hull. Runtime-only; dropped on every Play (no domain reload).
        static readonly Dictionary<Mesh, Mesh> Hulls = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (Mesh m in Hulls.Values) if (m) Object.DestroyImmediate(m);
            Hulls.Clear();
            foreach (Mesh[] pieces in ArcPieces.Values)
                if (pieces != null) foreach (Mesh m in pieces) if (m) Object.DestroyImmediate(m);
            ArcPieces.Clear();
        }

        // Bows and wrist-launcher cuffs are arcs: one hull would fill the inside of the curve with invisible
        // collider, and things rested on air there. Their big parts get a few hulls around the local Y axis.
        const int ArcPieceCount = 3;
        const float ArcMinSpan = 0.06f;
        static readonly Dictionary<Mesh, Mesh[]> ArcPieces = new();

        static bool IsArcFamily(string family) => family == "energy_bow" || family == "wrist_launcher";

        /// <summary>
        /// One convex collider per drawn part (the parts of a hammer, a bow's limb and string...), so things
        /// rest on the item itself instead of on an invisible box around it. Parts too thin to make a hull
        /// are skipped; an item with no usable part gets one box around <paramref name="fallback"/>.
        /// Arc-shaped families (<see cref="IsArcFamily"/>) split their large parts into a few hulls.
        /// </summary>
        public static void AddPartColliders(GameObject root, Bounds fallback, string family = null)
        {
            int added = 0;
            bool arc = IsArcFamily(family);
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = mf.sharedMesh;
                if (!mesh) continue;
                Vector3 s = mesh.bounds.size;
                if (Mathf.Min(s.x, Mathf.Min(s.y, s.z)) < 0.002f) continue; // flat decal: no hull
                Mesh[] pieces = arc ? ArcPiecesOf(mesh) : null;
                if (pieces != null)
                {
                    foreach (Mesh piece in pieces)
                    {
                        var pc = mf.gameObject.AddComponent<MeshCollider>();
                        pc.sharedMesh = HullSource(piece);
                        pc.convex = true;
                        added++;
                    }
                    continue;
                }
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = HullSource(mesh);
                mc.convex = true;
                added++;
            }
            if (added > 0) return;
            var box = root.AddComponent<BoxCollider>();
            box.center = fallback.center;
            box.size = Vector3.Max(fallback.size, Vector3.one * 0.03f);
        }

        /// <summary>
        /// Splits a curved part into <see cref="ArcPieceCount"/> point clouds by angle around its center in the
        /// XZ plane (items are modeled with the bow flat and the cuff upright, so Y is the arc's axis). The cut
        /// starts at the largest empty angle, so an open arc is divided evenly. Null: keep the single hull.
        /// One set per source mesh, so all copies share the cooked hulls.
        /// </summary>
        static Mesh[] ArcPiecesOf(Mesh mesh)
        {
            if (ArcPieces.TryGetValue(mesh, out Mesh[] known)) return known;
            Mesh[] result = null;
            Vector3 size = mesh.bounds.size;
            if (mesh.isReadable && size.x >= ArcMinSpan && size.z >= ArcMinSpan)
            {
                Vector3[] v = mesh.vertices;
                Vector3 c = mesh.bounds.center;
                var angles = new float[v.Length];
                for (int i = 0; i < v.Length; i++) angles[i] = Mathf.Repeat(Mathf.Atan2(v[i].z - c.z, v[i].x - c.x) * Mathf.Rad2Deg, 360f);
                var sorted = (float[])angles.Clone();
                System.Array.Sort(sorted);
                float start = 0f, gap = -1f;
                for (int i = 0; i < sorted.Length; i++)
                {
                    float next = i + 1 < sorted.Length ? sorted[i + 1] : sorted[0] + 360f;
                    if (next - sorted[i] > gap) { gap = next - sorted[i]; start = next; }
                }
                float range = Mathf.Max(1f, 360f - gap), width = range / ArcPieceCount, overlap = width * 0.08f;
                var pieces = new List<Mesh>(ArcPieceCount);
                for (int p = 0; p < ArcPieceCount; p++)
                {
                    var pts = new List<Vector3>();
                    for (int i = 0; i < v.Length; i++)
                    {
                        float a = Mathf.Repeat(angles[i] - start, 360f);
                        if (a >= p * width - overlap && a <= (p + 1) * width + overlap) pts.Add(v[i]);
                    }
                    if (pts.Count < 8) continue;
                    var b = new Bounds(pts[0], Vector3.zero);
                    foreach (Vector3 q in pts) b.Encapsulate(q);
                    if (Mathf.Min(b.size.x, Mathf.Min(b.size.y, b.size.z)) < 0.002f) continue;
                    var tris = new int[(pts.Count - 2) * 3];
                    for (int i = 0; i < pts.Count - 2; i++) { tris[i * 3] = 0; tris[i * 3 + 1] = i + 1; tris[i * 3 + 2] = i + 2; }
                    pieces.Add(new Mesh { name = $"{mesh.name} (arc {p})", hideFlags = HideFlags.HideAndDontSave, vertices = pts.ToArray(), triangles = tris });
                }
                if (pieces.Count >= 2) result = pieces.ToArray();
                else foreach (Mesh m in pieces) Object.DestroyImmediate(m);
            }
            ArcPieces[mesh] = result;
            return result;
        }

        const int MaxHullSourceVertices = 255;

        /// <summary>
        /// The mesh itself when it is small; otherwise its extreme points along ~110 directions (a slightly
        /// rounded-off hull that stays under the polygon cap instead of PhysX's partial hull and its warning).
        /// </summary>
        static Mesh HullSource(Mesh mesh)
        {
            if (mesh.vertexCount <= MaxHullSourceVertices || !mesh.isReadable) return mesh;
            if (Hulls.TryGetValue(mesh, out Mesh cached) && cached) return cached;

            Vector3[] v = mesh.vertices;
            var dirs = new List<Vector3>(110);
            for (int i = 0; i < 3; i++) { Vector3 a = Vector3.zero; a[i] = 1f; dirs.Add(a); dirs.Add(-a); }
            for (int i = 0; i < 8; i++) dirs.Add(new Vector3((i & 1) == 0 ? 1 : -1, (i & 2) == 0 ? 1 : -1, (i & 4) == 0 ? 1 : -1).normalized);
            const int fib = 96;
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int i = 0; i < fib; i++)
            {
                float y = 1f - (i + 0.5f) / fib * 2f, r = Mathf.Sqrt(1f - y * y), a = golden * i;
                dirs.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
            }
            Vector3 c = mesh.bounds.center;
            var picked = new HashSet<int>();
            foreach (Vector3 d in dirs)
            {
                int best = 0;
                float bestDot = float.MinValue;
                for (int i = 0; i < v.Length; i++)
                {
                    float dot = Vector3.Dot(v[i] - c, d);
                    if (dot > bestDot) { bestDot = dot; best = i; }
                }
                picked.Add(best);
            }
            var pts = new Vector3[picked.Count];
            int n = 0;
            foreach (int i in picked) pts[n++] = v[i];
            // Convex cooking only reads the points; the triangles just make it a valid mesh.
            var tris = new int[(n - 2) * 3];
            for (int i = 0; i < n - 2; i++) { tris[i * 3] = 0; tris[i * 3 + 1] = i + 1; tris[i * 3 + 2] = i + 2; }
            var hull = new Mesh { name = mesh.name + " (hull points)", hideFlags = HideFlags.HideAndDontSave, vertices = pts, triangles = tris };
            Hulls[mesh] = hull;
            return hull;
        }

        /// <summary>Puts the item and all its parts on the Item layer.</summary>
        public static void SetItemLayer(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ItemLayer;
        }

        static readonly Collider[] Near = new Collider[256];

        /// <summary>
        /// Wakes loose bodies touching <paramref name="worldBounds"/> (grown a little, mostly upward), so items
        /// that rested on something the player just took fall down instead of hanging in the air.
        /// </summary>
        public static void WakeAround(Bounds worldBounds, Rigidbody except)
        {
            Vector3 half = worldBounds.extents + new Vector3(0.05f, 0.08f, 0.05f);
            Vector3 center = worldBounds.center + Vector3.up * 0.04f;
            int n = Physics.OverlapBoxNonAlloc(center, half, Near, Quaternion.identity, 1 << ItemLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Rigidbody b = Near[i].attachedRigidbody;
                if (b && b != except && !b.isKinematic && b.IsSleeping()) b.WakeUp();
            }
        }
    }
}
