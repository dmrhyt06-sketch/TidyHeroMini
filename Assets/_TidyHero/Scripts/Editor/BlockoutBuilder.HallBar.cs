using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// The Great Hall's walk-in juice bar (east wall, middle of the bay): models hb_counter / hb_backbar / hb_holo /
    /// hb_clutter / hb_stool from Modeling/OpenSCAD/models/hb_kit.scad (gen_rooms.ps1 + export_armory.ps1). A 170-degree
    /// counter (worktop r 1.95-2.5 at 1.085 m, a free flat surface the heap can land on) round a slim back bar that stays
    /// inside r 0.93 below 1.8 m, so a 1.02 m aisle runs behind the counter, open at both ends and round the back: anything
    /// that falls in can be walked to and picked up (owner). Above it a floating halo ring on six fins with one warm light
    /// band, and hologram icons (no lettering) turning round the column. Four stools at r 2.85. Hall paints (violet + gold,
    /// walnut + cream) come from HallBarMaterial; the juice colours are the bar's own, never the hero item paints.
    /// </summary>
    public static partial class BlockoutBuilder
    {
        static void HallBar(Transform parent, Vector3 pos, float yaw)
        {
            Transform root = new GameObject("Hero Fuel Bar").transform;
            root.SetParent(parent, false);
            BarPart("hb_counter", root, pos, yaw, clutter: false);
            BarPart("hb_backbar", root, pos, yaw, clutter: false);
            BarPart("hb_clutter", root, pos, yaw, clutter: true);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            foreach (float a in new[] { -45f, -15f, 15f, 45f })
            {
                Vector3 dir = rot * new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, -Mathf.Cos(a * Mathf.Deg2Rad));
                BarPart("hb_stool", root, pos + dir * 2.85f, yaw - a, clutter: false);
            }

            // Hologram icons over the projector collar (its warm lens ring is their source): no collider, no shadow, a slow turn.
            GameObject holo = Furn("hb_holo", root, pos, yaw, collider: false, isStatic: false);
            if (holo)
            {
                Material hm = HallHoloMat();
                foreach (MeshRenderer mr in holo.GetComponentsInChildren<MeshRenderer>())
                {
                    mr.sharedMaterials = new[] { hm };
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
                var spin = holo.AddComponent<TidyHero.Environment.HoloSpin>();
                Wire(spin, ("degreesPerSecond", 9f), ("bobHeight", 0.02f));
            }

            // The bar's one light sits in the halo's warm light band at the front (r 1.41, 3.21 m) and lights the worktop
            // and the stools. No shadows.
            Vector3 lens = pos + rot * new Vector3(0f, 3.2f, -1.41f);
            Vector3 aim = pos + rot * new Vector3(0f, 1.0f, -2.2f);
            var go = new GameObject("Bar Işığı");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(lens, Quaternion.LookRotation(aim - lens));
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.8f, 0.55f);
            l.intensity = 3f;
            l.range = 5.5f;
            l.spotAngle = 115f;
            l.innerSpotAngle = 70f;
            l.shadows = LightShadows.None;
        }

        /// <summary>Places one bar model with the hall paints; clutter (bottles, cups, fruit) gets no comic hatching.</summary>
        static void BarPart(string id, Transform parent, Vector3 pos, float yaw, bool clutter)
        {
            GameObject go = Furn(id, parent, pos, yaw);
            if (!go) return;
            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] mats = mr.sharedMaterials;
                Material paint = HallBarMaterial(mr.name);
                if (paint) mats[0] = paint;
                if ((clutter || mr.name is "ledWhite" or "glassClear") && mats.Length > 1) mats = new[] { mats[0] };
                mr.sharedMaterials = mats;
            }
        }

        /// <summary>Warm gold hologram tint for the bar's icons (unlit, transparent; below the bloom threshold).</summary>
        static Material HallHoloMat()
        {
            const string key = "holo:hall";
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            Material mat = Mat("Hologram_HallBar", Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", new Color(1f, 0.86f, 0.55f, 0.55f));
            MakeTransparent(mat);
            M.gear[key] = mat;
            return mat;
        }

        static Material HallBarMaterial(string part)
        {
            switch (part)
            {
                case "suitDark": return M.wood;                      // walnut body
                case "metal": return M.metal;
                case "plant": return M.plant;
                case "ledWhite": return M.ledWarm;                   // halo light band, projector lens
                case "glassClear": return M.displayGlass;
                case "gold": return GearMaterial("gold");
                case "accent": return GearMaterial("stoneLight");    // travertine worktop and ledge
            }
            string key = "hallbar:" + part;
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            (string name, string hex, float s) = part switch
            {
                "paintSteel" => ("HallBar_Violet", "9A7BC0", 0.35f),      // soft violet panels, column, halo
                "rubber" => ("HallBar_Plum", "4F3B63", 0.25f),            // kick, plinth, collar
                "cream" => ("HallBar_Cream", "F1E4C8", 0.35f),
                "paintTeam" => ("HallBar_DeepViolet", "6A4590", 0.3f),   // fins, hub, medallion emblems
                "fabricTeal" => ("HallBar_Seat", "7D4FA8", 0.3f),        // stool leather
                "fabric" => ("HallBar_Sofa", "9A82E0", 0.3f),            // lounge sofa: light blue-violet (owner: bluer; #AE7FDE read pink in the sun)
                "heroEmber" => ("HallBar_Orange", "E8843C", 0.35f),      // juices and fruit
                "heroTide" => ("HallBar_Berry", "6F6CC8", 0.35f),
                "heroGrove" => ("HallBar_Lime", "79BE4C", 0.35f),
                "heroSpark" => ("HallBar_Lemon", "EDCD52", 0.35f),
                "red" => ("HallBar_Strawberry", "D2504A", 0.35f),
                _ => (null, null, 0f),
            };
            if (name == null) return null;
            Material mat = LitMat(name, Hex(hex), s);
            M.gear[key] = mat;
            return mat;
        }
    }
}
