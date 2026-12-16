using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Great Hall lobby decor (owner: "the hall looks empty: seating, the things a hero HQ lobby has; the stones may become
    /// something more decorative that suits the architecture"). Models hb_monument_a/b, hb_banner_*, hb_inlay from
    /// Modeling/OpenSCAD/models/hb_kit.scad (gen_rooms.ps1 + export_armory.ps1), placed by FurnishHall:
    ///  - Two hero monuments replace the river stones, mirrored in the south corners by the glass bays (x ±8.4, z 3.3,
    ///    facing the axis; round 27, were x ±6.2, z 5.6): a hexagonal seat island (six violet leather pads at 0.47 m round a travertine back wall and a
    ///    planter) with a tapered soft-violet column carrying hero medallions, Ember / Grove toward the entrance, Tide / Spark
    ///    toward the lounge. They stay out of the title shot's NW corner, where the title camera and Freckles' flight are.
    ///  - Big hero banners high on the side walls (3.6-6.9 m, over the palms, the display case and the bar), two Team banners
    ///    either side of the HQ screen over the entrance. Wall pieces: no colliders, no shadows, no hatching.
    ///  - A flat floor medallion in front of the entrance arch (7 mm, no collider), Team emblem pointing into the hall.
    /// Paints = the bar's (HallBarMaterial); the hero parts get the hero colours a step less saturated (HallDecorMaterial).
    /// </summary>
    public static partial class BlockoutBuilder
    {
        static void HallDecor(Transform parent)
        {
            Transform root = Child(parent, "Lobi Dekoru");

            // Hero monuments (seat islands): solid except the shrubs; nothing is dropped on the column and planter.
            // Round 27 (owner: "re-arrange the hall"): moved from (±6.2, 5.6) into the south corners by the glass bays and
            // turned to face the axis. At 5.6 m they stood in the line from the entrance arch to the armory / lab doors; here
            // they are the south pair of the four corner anchors (the north pair are the round trees).
            foreach ((string id, float x, float yaw) in new[] { ("hb_monument_a", -8.4f, -90f), ("hb_monument_b", 8.4f, 90f) })
            {
                var pos = new Vector3(x, 0f, 3.3f);
                HallDecorPart(id, root, pos, yaw, solid: true, wall: false);
                hallKeepOut.Add(new Vector3(pos.x, pos.z, 1.1f));
            }

            // Side-wall banners (wall faces at x ±10.9), two per wall either side of the display case / bar (z 13.75).
            const float top = 6.9f, wallX = 10.895f;
            HallDecorPart("hb_banner_ember", root, new Vector3(-wallX, top, 11.9f), -90f, solid: false, wall: true);
            HallDecorPart("hb_banner_tide", root, new Vector3(-wallX, top, 15.6f), -90f, solid: false, wall: true);
            HallDecorPart("hb_banner_grove", root, new Vector3(wallX, top, 15.6f), 90f, solid: false, wall: true);
            HallDecorPart("hb_banner_spark", root, new Vector3(wallX, top, 11.9f), 90f, solid: false, wall: true);
            // Team banners on the south wall (face z 1.1) either side of the HQ screen (x ±3.4).
            foreach (float x in new[] { -5.4f, 5.4f })
                HallDecorPart("hb_banner_team", root, new Vector3(x, top, 1.105f), 180f, solid: false, wall: true);

            // Floor medallion between the entrance arch (z 1) and the lounge dais (z 7.4).
            HallDecorPart("hb_inlay", root, new Vector3(0f, 0f, 4.35f), 0f, solid: false, wall: true);
        }

        static GameObject HallDecorPart(string id, Transform parent, Vector3 pos, float yaw, bool solid, bool wall)
        {
            GameObject go = Furn(id, parent, pos, yaw, collider: false);
            if (!go) return null;
            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] mats = mr.sharedMaterials;
                Material paint = HallDecorMaterial(mr.name);
                if (paint) mats[0] = paint;
                if (wall)
                {
                    mats = new[] { mats[0] };                       // flat wall / floor pieces: no comic hatching
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                mr.sharedMaterials = mats;
                if (solid && mr.name != "plant")
                    mr.gameObject.AddComponent<MeshCollider>().sharedMesh = mr.GetComponent<MeshFilter>().sharedMesh;
            }
            return go;
        }

        /// <summary>Hall decor paints: the hero parts in the hero colours (a step less saturated than the items), else the bar's.</summary>
        static Material HallDecorMaterial(string part)
        {
            TidyHero.Tidy.HeroId? hero = part switch
            {
                "heroEmber" => TidyHero.Tidy.HeroId.Ember,
                "heroTide" => TidyHero.Tidy.HeroId.Tide,
                "heroGrove" => TidyHero.Tidy.HeroId.Grove,
                "heroSpark" => TidyHero.Tidy.HeroId.Spark,
                _ => null,
            };
            if (hero == null) return HallBarMaterial(part);
            string key = "halldecor:" + part;
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            Color.RGBToHSV(TidyHero.Tidy.HeroInfo.Color(hero.Value), out float h, out float s, out float v);
            Material mat = LitMat("HallDecor_" + hero.Value, Color.HSVToRGB(h, s * 0.88f, v * 0.96f), 0.3f);
            M.gear[key] = mat;
            return mat;
        }
    }
}
