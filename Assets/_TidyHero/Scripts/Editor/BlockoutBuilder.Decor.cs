using TidyHero.Tidy;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Room decor pieces with their own paint: the laboratory's analysis table with its hologram (models
    /// lab_holo_table / lab_holo_beam / lab_holo_emblem) and small lamp hardware.
    /// </summary>
    public static partial class BlockoutBuilder
    {
        const float HoloLensY = 0.94f;   // lab_holo_table: top of the projector lens

        /// <summary>
        /// The lab's analysis table (armory-kit style: chunky hexagonal layers, louvered and plated side panels, three
        /// console pods with screens and buttons, a projector ring) and its hologram: a faint hexagonal beam and the Team
        /// emblem (hexagon + upward chevron) turning slowly in it. Its light sits in the emblem (the glowing source).
        /// </summary>
        static void LabHoloTable(Room r, Vector3 pos)
        {
            Transform f = r.furniture;
            LabPaint(Furn("lab_holo_table", f, pos), r.id);

            Transform h = Child(f, "Hologram");
            Vector3 lens = pos + Vector3.up * HoloLensY;
            GameObject beam = Furn("lab_holo_beam", h, lens, collider: false, isStatic: false);
            GameObject emblem = Furn("lab_holo_emblem", h, lens, collider: false, isStatic: false);
            Material holo = LabHoloMat();
            if (emblem)
            {
                foreach (MeshRenderer mr in emblem.GetComponentsInChildren<MeshRenderer>()) { mr.sharedMaterial = holo; mr.receiveShadows = false; }
                emblem.AddComponent<TidyHero.Environment.HoloSpin>();
            }
            if (beam) foreach (MeshRenderer mr in beam.GetComponentsInChildren<MeshRenderer>()) mr.receiveShadows = false;

            Light l = NewLight("Hologram Işığı", h, lens + Vector3.up * 0.95f, Quaternion.identity, LightType.Point,
                               new Color(0.55f, 0.95f, 0.92f), 1.6f, 4.5f);
            l.renderMode = LightRenderMode.Auto;
        }

        /// <summary>Light mint hologram tint, a bit stronger than the shared M.holo so the emblem reads in the bright lab.</summary>
        static Material LabHoloMat()
        {
            const string key = "holo:lab";
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            Material mat = Mat("Hologram_Lab", Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", new Color(0.55f, 0.97f, 0.92f, 0.3f));
            MakeTransparent(mat);
            M.gear[key] = mat;
            return mat;
        }

        /// <summary>Lab paints for kit-style models: teal body (the fixtures' lab body), light mint plate, deep teal recess, green accent.</summary>
        static void LabPaint(GameObject go, string roomId)
        {
            if (!go) return;
            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                Material paint = mr.name switch
                {
                    "suitDark" => M.fixtureBody.TryGetValue(roomId, out Material body) ? body : null,
                    "paintSteel" => LabMat("Lab_Plate", "D2EBE2", 0.35f),
                    "rubber" => LabMat("Lab_Recess", "3B6A70", 0.25f),
                    "gold" => LabMat("Lab_Green", "7DC35F", 0.4f),
                    _ => null,
                };
                if (!paint) continue;
                Material[] mats = mr.sharedMaterials;
                mats[0] = paint;
                mr.sharedMaterials = mats;
            }
        }

        /// <summary>An open fixture's lamp bar waiting for its hangers (RackLight records it, HangRackBars hangs it).</summary>
        class RackBar
        {
            public Room room;
            public Transform fixture, bar;
            public Material housing;
            public Vector3 a, b;     // world ends of the bar housing, on its top face
            public float barW;
        }

        static readonly System.Collections.Generic.List<RackBar> pendingBars = new();

        const float RailDrop = 0.12f, RailRodSpacing = 2.8f, RailJoinGap = 1.3f;

        /// <summary>
        /// Hangs the open fixtures' lamp bars of a room. Bars on one line (same direction, same height, ends at most
        /// RailJoinGap apart: the fixtures of one run, or the columns of the lab islands) clip under ONE ceiling rail on
        /// short drop brackets; the rail hangs on rods every ~2.8 m plus one at each end. A lone bar gets two rods.
        /// The bars, their lenses and their lights stay exactly where RackLight put them. Hardware casts no shadows.
        /// </summary>
        static void HangRackBars(Room r)
        {
            var bars = pendingBars.FindAll(p => p.room == r);
            pendingBars.RemoveAll(p => p.room == r);
            Physics.SyncTransforms();
            var used = new System.Collections.Generic.HashSet<RackBar>();
            foreach (RackBar seed in bars)
            {
                if (used.Contains(seed)) continue;
                Vector3 dir = (seed.b - seed.a).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                // Everything on the seed's line, sorted along it.
                var line = bars.FindAll(o => !used.Contains(o) && Mathf.Abs(Vector3.Dot((o.b - o.a).normalized, dir)) > 0.99f &&
                                             Mathf.Abs(Vector3.Dot(o.a - seed.a, side)) < 0.05f && Mathf.Abs(o.a.y - seed.a.y) < 0.02f);
                foreach (RackBar o in line) if (Vector3.Dot(o.b - o.a, dir) < 0f) { (o.a, o.b) = (o.b, o.a); }
                line.Sort((p, q) => Vector3.Dot(p.a, dir).CompareTo(Vector3.Dot(q.a, dir)));
                // Split into chains whose neighbors are close enough; keep the chain that holds the seed... all chains.
                var chain = new System.Collections.Generic.List<RackBar>();
                void Flush()
                {
                    if (chain.Count == 1) HangAlone(r, chain[0]);
                    else if (chain.Count > 1) HangRail(r, chain, dir);
                    foreach (RackBar c in chain) used.Add(c);
                    chain.Clear();
                }
                foreach (RackBar o in line)
                {
                    if (chain.Count > 0 && Vector3.Dot(o.a - chain[chain.Count - 1].b, dir) > RailJoinGap) Flush();
                    chain.Add(o);
                }
                Flush();
            }
        }

        /// <summary>Lowest ceiling surface (ceiling field or soffit) above a point, ignoring the fixtures.</summary>
        static float CeilingAbove(Room r, Vector3 p)
        {
            float ceiling = r.height;
            foreach (RaycastHit hit in Physics.RaycastAll(p, Vector3.up, r.height))
                if (!hit.collider.GetComponentInParent<DisplayFixture>() && hit.point.y < ceiling) ceiling = hit.point.y;
            return ceiling;
        }

        static void Rod(Room r, Transform parent, Vector3 bottom, Material mat)
        {
            float ceiling = CeilingAbove(r, bottom);
            // ThinMat: never under ThinMinPx wide on screen (a 2.6 cm rod broke into dashes from ~10 m).
            NoShadows(CylLocal("Lamba Askısı", parent, parent.InverseTransformPoint(bottom), 0.026f, ceiling - bottom.y, ThinMat(mat)));
            NoShadows(CylLocal("Tavan Göbeği", parent, parent.InverseTransformPoint(new Vector3(bottom.x, ceiling - 0.03f, bottom.z)), 0.12f, 0.03f, mat));
        }

        static void HangAlone(Room r, RackBar rb)
        {
            Vector3 dir = (rb.b - rb.a).normalized;
            float len = Vector3.Distance(rb.a, rb.b);
            foreach (float t in new[] { 0.19f, -0.19f })
            {
                // Out of a ceiling lamp's footprint: a rod through a hung lamp (owner playtest, lab).
                Vector3 p = RodClear(r, t > 0 ? rb.a + dir * t : rb.b + dir * t, rb.a, dir, 0.06f, len - 0.06f);
                NoShadows(Box("Lamba Kelepçesi", rb.bar, rb.bar.InverseTransformPoint(p + Vector3.up * 0.02f), new Vector3(0.06f, 0.04f, 0.07f), ThinBoxMat(rb.housing), collider: false, isStatic: false));
                Rod(r, rb.bar, p, rb.housing);
            }
        }

        static void HangRail(Room r, System.Collections.Generic.List<RackBar> chain, Vector3 dir)
        {
            Material mat = chain[0].housing;
            Vector3 start = chain[0].a - dir * 0.05f + Vector3.up * RailDrop, end = chain[chain.Count - 1].b + dir * 0.05f + Vector3.up * RailDrop;
            float len = Vector3.Distance(start, end);
            var rail = new GameObject("Raf Lambası Rayı").transform;
            rail.SetParent(r.furniture, false);
            rail.SetPositionAndRotation((start + end) * 0.5f, Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up));
            // Steel channel: body + a lip on each side (local x = along the rail).
            NoShadows(Box("Ray", rail, new Vector3(0f, 0.025f, 0f), new Vector3(len, 0.05f, 0.07f), ThinBoxMat(mat), collider: false, isStatic: false));
            NoShadows(Box("Ray Kenarı", rail, new Vector3(0f, 0.0f, 0f), new Vector3(len + 0.02f, 0.012f, 0.09f), ThinBoxMat(mat), collider: false, isStatic: false));   // ThinBoxMat: >= ThinMinPx on screen
            // Drop brackets: two per bar, from its housing up to the rail.
            foreach (RackBar rb in chain)
                foreach (float t in new[] { 0.19f, -0.19f })
                {
                    Vector3 p = t > 0 ? rb.a + dir * t : rb.b + dir * t;
                    NoShadows(Box("Lamba Kelepçesi", rail, rail.InverseTransformPoint(p + Vector3.up * (RailDrop * 0.5f)), new Vector3(0.03f, RailDrop, 0.04f), ThinBoxMat(mat), collider: false, isStatic: false));
                }
            // Rods: one at each end and about every RailRodSpacing between, slid along the rail out of a ceiling lamp's
            // footprint (one went straight through a lab hex lamp).
            int n = Mathf.Max(1, Mathf.CeilToInt((len - 0.2f) / RailRodSpacing));
            for (int i = 0; i <= n; i++)
            {
                Vector3 p = Vector3.Lerp(start + dir * 0.1f, end - dir * 0.1f, i / (float)n) + Vector3.up * 0.05f;
                Rod(r, rail, RodClear(r, p, start, dir, 0.1f, len - 0.1f), mat);
            }
        }

        /// <summary>A round rod or plate (bottom center in the parent's local space), not static, no collider (lamp hardware).</summary>
        static GameObject CylLocal(string name, Transform parent, Vector3 localBottom, float diameter, float height, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localBottom + Vector3.up * (height * 0.5f);
            go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static Material LabMat(string name, string hex, float smoothness)
        {
            string key = "lab:" + name;
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            Material mat = LitMat(name, Hex(hex), smoothness);
            M.gear[key] = mat;
            return mat;
        }
    }
}
