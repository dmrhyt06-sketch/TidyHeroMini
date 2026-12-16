using System.Collections.Generic;
using TidyHero.Tidy;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Keeps the hung things of a room out of each other's way and out of the wall art (owner playtests: "the lamps cover
    /// the posters", "one lamp's end goes through the other lamp").
    ///  - Wall art (murals, boards, posters, clocks, armory wall pieces) is registered (WallArt) and, in the fixture rooms,
    ///    placed BEFORE the fixtures: a run whose back is against art hangs its rack bars above the art's top (Run ->
    ///    runArtClearY -> RackLight). Geometry: the eye (1.65 m) is below every hung bar (LED >= 2.6 m), so a bar never
    ///    covers wall below its own bottom, from anywhere; art above a bar line is covered from 1.5-4 m in front of it.
    ///  - Ceiling lamps are registered (HungLamp / PanelLamp): rack-rail rods slide along their rail out of a lamp's
    ///    footprint (RodClear).
    ///  - Build-time checks (end of each fixture room's Furnish): CheckWallArt casts sight lines from the aisle (eye 1.65 m,
    ///    1.5 / 2.5 / 4 m in front, left / middle / right, and from across the room) to a grid on each art piece and warns
    ///    when a rack bar / rail / rod, a ceiling lamp or ceiling decor is in the way; CheckHangingClashes warns when a
    ///    ceiling lamp (incl. rods and canopy), the rack-light hardware and the ceiling decor (ducts, trays, pipes, truss)
    ///    intersect, or a rack rail / bar runs less than 0.6 m under a lamp's face inside its footprint.
    /// </summary>
    public static partial class BlockoutBuilder
    {
        class WallArtPiece { public Room room; public string id; public GameObject go; }
        static readonly List<WallArtPiece> wallArt = new();
        static readonly List<(Room room, Vector3 pos, float radius)> ceilingLamps = new();
        static readonly List<(Room room, GameObject go)> ceilingDecor = new();

        /// <summary>Set by Run while it places a run: the lowest LED height that clears the wall art behind the run (0 = none).</summary>
        static float runArtClearY;

        const float ArtSideGap = 0.6f, ArtBarClear = 0.03f, LampRodClear = 0.35f, ArtNearZone = 2f, LampUnderGap = 0.6f;

        static GameObject WallArt(Room r, GameObject go)
        {
            wallArt.RemoveAll(a => !a.go);
            if (go) wallArt.Add(new WallArtPiece { room = r, id = go.name, go = go });
            return go;
        }

        static void RegisterCeilingLamp(Room r, GameObject lamp, Vector3 pos)
        {
            ceilingLamps.RemoveAll(l => l.room == null || l.room.root == null);
            float radius = 0.4f;
            if (lamp)
            {
                Bounds b = WorldBounds(lamp);
                radius = Mathf.Max(b.extents.x, b.extents.z);
            }
            ceilingLamps.Add((r, pos, radius));
        }

        static void RegisterCeilingDecor(Room r, GameObject go)
        {
            ceilingDecor.RemoveAll(d => !d.go);
            if (go) ceilingDecor.Add((r, go));
        }

        static Bounds WorldBounds(GameObject go)
        {
            bool any = false;
            Bounds b = new(go.transform.position, Vector3.zero);
            foreach (Renderer mr in go.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = mr.bounds; any = true; }
                else b.Encapsulate(mr.bounds);
            }
            return b;
        }

        static Vector3 ArtNormal(GameObject go) => go.transform.rotation * Vector3.back;

        /// <summary>
        /// Lowest rack-bar LED height that clears the wall art behind a run (back line a -> b, fronts toward `front`):
        /// art on the wall right behind the back line, overlapping the run (plus ArtSideGap either side), facing the same way.
        /// </summary>
        static float ArtClearY(Room r, Vector2 a, Vector2 b, Vector2 front)
        {
            float clear = 0f;
            Vector2 dir = (b - a).normalized;
            float len = Vector2.Distance(a, b);
            foreach (WallArtPiece art in wallArt)
            {
                if (art.room != r || !art.go) continue;
                Vector3 n3 = ArtNormal(art.go);
                if (Vector2.Dot(new Vector2(n3.x, n3.z), front) < 0.9f) continue;
                Bounds bb = WorldBounds(art.go);
                Vector2 c = new(bb.center.x, bb.center.z);
                if (Mathf.Abs(Vector2.Dot(c - a, front)) > 0.35f) continue;   // not on the wall behind this run
                float t = Vector2.Dot(c - a, dir), hw = Mathf.Abs(dir.x) * bb.extents.x + Mathf.Abs(dir.y) * bb.extents.z;
                if (t + hw < -ArtSideGap || t - hw > len + ArtSideGap) continue;
                clear = Mathf.Max(clear, bb.max.y + ArtBarClear);
            }
            return clear;
        }

        /// <summary>A rail rod at p slides along `dir` (within lo..hi, as offsets from `origin`) out of any ceiling lamp's footprint.</summary>
        static Vector3 RodClear(Room r, Vector3 p, Vector3 origin, Vector3 dir, float lo, float hi)
        {
            bool Blocked(Vector3 q)
            {
                foreach (var l in ceilingLamps)
                    if (l.room == r && new Vector2(q.x - l.pos.x, q.z - l.pos.z).magnitude < l.radius + LampRodClear) return true;
                return false;
            }
            if (!Blocked(p)) return p;
            float t0 = Vector3.Dot(p - origin, dir);
            for (int k = 1; k <= 60; k++)
                foreach (float s in new[] { 1f, -1f })
                {
                    float t = t0 + s * k * 0.05f;
                    if (t < lo || t > hi) continue;
                    Vector3 q = p + dir * (t - t0);
                    if (!Blocked(q)) return q;
                }
            Debug.LogWarning($"[TidyHero] {r.id}: no room for a rack-rail rod near {p:F2} outside the ceiling lamps");
            return p;
        }

        // ---------------- build-time checks ----------------

        /// <summary>Renderers of everything hung in a room, by owner: ceiling lamps, rack-light hardware, ceiling decor.</summary>
        static List<(string what, GameObject owner, Renderer mr)> HungParts(Room r, bool lamps = true, bool rack = true, bool decor = true)
        {
            var list = new List<(string, GameObject, Renderer)>();
            foreach (Transform t in r.root.GetComponentsInChildren<Transform>())
            {
                string n = t.name;
                bool lamp = lamps && n is "lamp_hex" or "lamp_dome" or "lamp_drum" or "arm_ceiling_light";
                bool hw = rack && (n == "Raf Lambası Rayı" || n == "Raf Lambası");
                if (!lamp && !hw) continue;
                foreach (Renderer mr in t.GetComponentsInChildren<Renderer>())
                    list.Add((lamp ? "lamp" : "rack light", t.gameObject, mr));
            }
            if (decor)
                foreach (var d in ceilingDecor)
                    if (d.room == r && d.go)
                        foreach (Renderer mr in d.go.GetComponentsInChildren<Renderer>()) list.Add(("ceiling decor", d.go, mr));
            return list;
        }

        static string Where(GameObject go) => $"{go.name} {go.transform.position:F2}";

        /// <summary>Warns for every pair of hung objects of different kinds (lamp / rack light / ceiling decor) that intersect.</summary>
        static void CheckHangingClashes(Room r)
        {
            var parts = HungParts(r);
            var seen = new HashSet<(GameObject, GameObject)>();
            int clashes = 0;
            for (int i = 0; i < parts.Count; i++)
                for (int j = i + 1; j < parts.Count; j++)
                {
                    var (wa, ga, ra) = parts[i];
                    var (wb, gb, rb) = parts[j];
                    if (wa == wb || ga == gb) continue;
                    Bounds A = ra.bounds, B = rb.bounds;
                    A.Expand(-0.01f);
                    B.Expand(-0.01f);
                    bool hit = A.Intersects(B);
                    // A rack rail / bar running right under a ceiling lamp (less than LampUnderGap below its face, overlapping
                    // its footprint) reads as passing through it from the aisle below (owner playtest, lab hex lamps).
                    bool under = false;
                    if (!hit && (wa == "lamp") != (wb == "lamp") && (wa == "rack light" || wb == "rack light"))
                    {
                        Bounds L = wa == "lamp" ? A : B, H = wa == "lamp" ? B : A;
                        under = L.min.x < H.max.x && L.max.x > H.min.x && L.min.z < H.max.z && L.max.z > H.min.z &&
                                H.max.y < L.min.y && L.min.y - H.max.y < LampUnderGap;
                    }
                    if (!(hit || under) || !seen.Add((ga, gb))) continue;
                    clashes++;
                    Debug.LogWarning($"[TidyHero] {r.id}: hanging clash: {wa} {Where(ga)} ({ra.name}) {(hit ? "intersects" : "runs right under")} {wb} {Where(gb)} ({rb.name})");
                }
            if (clashes == 0) Debug.Log($"[TidyHero] {r.id}: hanging hardware OK (lamps, rack lights and ceiling decor clear of each other)");
        }

        /// <summary>
        /// Sight lines from the aisle to each wall art piece of the room: eye 1.65 m, 1.5 / 2.5 / 4 m in front of the wall and
        /// from across the room, left / middle / right of the piece, to a 7 x 5 grid on its face. Warns when a rack bar, rail,
        /// rod, ceiling lamp or ceiling decor within ArtNearZone (2 m) in front of the art is in the way (viewpoints inside
        /// furniture or outside the room are skipped; farther hardware is parallax across the room, like the islands).
        /// </summary>
        static void CheckWallArt(Room r)
        {
            Physics.SyncTransforms();
            var blockers = HungParts(r);
            int bad = 0, pieces = 0;
            foreach (WallArtPiece art in wallArt)
            {
                if (art.room != r || !art.go) continue;
                pieces++;
                Bounds bb = WorldBounds(art.go);
                Vector3 n = ArtNormal(art.go), t = Vector3.Cross(Vector3.up, n).normalized;
                float hw = Mathf.Abs(t.x) * bb.extents.x + Mathf.Abs(t.z) * bb.extents.z;
                float front = Vector3.Dot(bb.center, n) + Mathf.Abs(n.x) * bb.extents.x + Mathf.Abs(n.z) * bb.extents.z;
                Vector3 face = bb.center + n * (front - Vector3.Dot(bb.center, n));
                float across = Mathf.Abs(n.x) > 0.5f ? r.xMax - r.xMin : r.zMax - r.zMin;
                int blocked = 0, total = 0;
                string worst = null;
                foreach (float dist in new[] { 1.5f, 2.5f, 4f, across - 1.2f })
                    foreach (float side in new[] { -1f, 0f, 1f })
                    {
                        Vector3 eye = face + n * dist + t * (side * hw);
                        eye.y = 1.65f;
                        if (eye.x < r.xMin + 0.4f || eye.x > r.xMax - 0.4f || eye.z < r.zMin + 0.4f || eye.z > r.zMax - 0.4f) continue;
                        if (Physics.CheckSphere(eye, 0.25f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        for (int i = 0; i < 7; i++)
                            for (int k = 0; k < 5; k++)
                            {
                                Vector3 target = face + t * (hw * Mathf.Lerp(-0.9f, 0.9f, i / 6f)) + n * 0.005f;
                                target.y = Mathf.Lerp(bb.min.y + 0.06f * bb.size.y, bb.max.y - 0.06f * bb.size.y, k / 4f);
                                Vector3 d = target - eye;
                                var ray = new Ray(eye, d.normalized);
                                float len = d.magnitude - 0.02f;
                                total++;
                                foreach (var (what, owner, mr) in blockers)
                                {
                                    if (!mr.bounds.IntersectRay(ray, out float hit) || hit > len) continue;
                                    // Only what hangs in front of the art counts: from across the room the bars of the islands in
                                    // between cover a strip of any wall, like the islands themselves (parallax, not a lamp on the art).
                                    if (Vector3.Dot(ray.GetPoint(hit) - face, n) > ArtNearZone) continue;
                                    blocked++;
                                    worst ??= $"{what} {Where(owner)} ({mr.name}) from {eye:F1}";
                                    break;
                                }
                            }
                    }
                if (blocked == 0) continue;
                bad++;
                Debug.LogWarning($"[TidyHero] {r.id}: wall art {art.id} {art.go.transform.position:F2} hidden on {blocked}/{total} sight lines from the aisle, e.g. by {worst}");
            }
            if (pieces > 0 && bad == 0) Debug.Log($"[TidyHero] {r.id}: wall art OK ({pieces} pieces, no lamp in front)");
        }
    }
}
