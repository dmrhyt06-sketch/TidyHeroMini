using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Decor that fills the training hall and the laboratory (models tr_* / lb_*, OpenSCAD kits tr_kit / lb_kit).
    /// Everything stands in zones away from the fixtures' 1.5 m aisles and the doors' sight lines:
    ///   Training: sparring ring (focal point) under a truss rig with hero banners; free weights west, cardio row at the north
    ///   glass, gymnastics island by the entrance, bags / ropes / dummies east; end caps (water station, lockers) on the
    ///   rack islands; murals, scoreboard and posters above the wall racks; floor markings.
    ///   Lab: growth reactor (focal point) up to the ceiling between the holo table and a bench island with the robot cell;
    ///   fume hoods + second bench + sample fridge in the SW corner; server bank and cryo tanks as island end caps;
    ///   hydroponics at the east glass; hero periodic table, monitor wall and pipes above the racks; ducts and trays above.
    /// Solid = standing pieces (mesh colliders); wall, ceiling and floor pieces have none and cast no shadows.
    /// </summary>
    public static partial class BlockoutBuilder
    {
        enum DecoKind { Solid, Wall, Ceiling, Floor }

        static GameObject Deco(Room r, Transform parent, string id, float x, float y, float z, float yaw = 0f, DecoKind kind = DecoKind.Solid, float scale = 1f)
        {
            GameObject go = Furn(id, parent, new Vector3(x, y, z), yaw, Vector3.one * scale, collider: kind == DecoKind.Solid);
            if (!go) return null;
            if (kind == DecoKind.Ceiling) RegisterCeilingDecor(r, go);   // CheckHangingClashes
            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                Material paint = mr.name == "glassClear" ? (id == "lb_reactor" ? M.roundGlass : null) : RoomDecorMaterial(r.id, mr.name);
                Material[] mats = mr.sharedMaterials;
                if (paint) mats[0] = paint;
                // Flat graphics need no hatching (and the second draw): floor paint, wall boards, ceiling pieces.
                if (kind != DecoKind.Solid && mats.Length > 1) mats = new[] { mats[0] };
                mr.sharedMaterials = mats;
                if (kind != DecoKind.Solid) mr.shadowCastingMode = ShadowCastingMode.Off;
                if (kind == DecoKind.Solid && mr.name == "glassClear")
                {
                    // Glass panes stop the player but never throw a solid shadow.
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            return go;
        }

        /// <summary>The rooms' own matte decor paints: a step less saturated than the hero-colored items and fixtures.</summary>
        static Material RoomDecorMaterial(string roomId, string part)
        {
            if (part == "suitDark") return M.fixtureBody.TryGetValue(roomId, out Material body) ? body : null;
            string key = $"decor:{roomId}:{part}";
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            (string name, string hex, float s) = (roomId, part) switch
            {
                ("training", "paintSteel") => ("Train_Plate", "EBCBA4", 0.3f),
                ("training", "rubber") => ("Train_Recess", "5E4864", 0.2f),
                ("training", "gold") => ("Train_Yellow", "E4B255", 0.35f),
                ("training", "red") => ("Train_Orange", "DB7F49", 0.35f),
                ("training", "metal") => ("Train_Steel", "C9BDC6", 0.38f),
                ("training", "fabricTeal") => ("Train_Leather", "B85B4C", 0.32f),
                ("lab", "paintSteel") => ("Lab_Plate", "D2EBE2", 0.35f),
                ("lab", "rubber") => ("Lab_Recess", "3B6A70", 0.25f),
                ("lab", "gold") => ("Lab_Green", "7DC35F", 0.4f),
                ("lab", "red") => ("Lab_Coral", "DB8A70", 0.35f),
                ("lab", "metal") => ("Lab_Steel", "B4CFD2", 0.38f),
                _ => (null, null, 0f),
            };
            if (name == null) return null;
            Material mat = LitMat(name, Hex(hex), s);
            M.gear[key] = mat;
            return mat;
        }

        // =====================================================================
        // Training hall (x -33..-11, z 15..33; glass west + north, walls south + east)
        // =====================================================================

        static void TrainingDecor(Room r)
        {
            Transform d = Child(r.furniture, "Salon Dekoru");
            GameObject S(string id, float x, float z, float yaw = 0f) => Deco(r, d, id, x, 0f, z, yaw);
            GameObject C(string id, float x, float y, float z, float yaw = 0f) => Deco(r, d, id, x, y, z, yaw, DecoKind.Ceiling);
            GameObject F(string id, float x, float z, float yaw = 0f) => Deco(r, d, id, x, 0f, z, yaw, DecoKind.Floor);
            const float east = -11.098f;

            // --- sparring ring (focal point) ---
            F("tr_floor_court", -20.6f, 28f);
            S("tr_ring", -20.6f, 28f);
            S("tr_bench", -22.2f, 32.25f);
            S("tr_bench", -19f, 32.25f);
            S("tr_cones", -24.3f, 32.2f);
            S("tr_rollers", -17.3f, 32.3f);

            // --- free weights (west) ---
            F("tr_floor_tiles", -29.6f, 25.9f);
            S("tr_power_rack", -30.8f, 26.2f);
            S("tr_cable", -27.9f, 27.15f);
            S("tr_plyo", -27.5f, 24.95f);
            S("tr_mats", -31.6f, 22.4f, 90f);

            // --- cardio: rowers at the west glass, treadmills and bikes at the north glass ---
            S("tr_rower", -31.35f, 28.45f, 90f);
            S("tr_rower", -31.35f, 29.45f, 90f);
            foreach (float x in new[] { -31.9f, -30.7f, -29.5f }) S("tr_treadmill", x, 31.6f, 180f);
            foreach (float x in new[] { -28.2f, -27.2f, -26.2f }) S("tr_bike", x, 31.8f, 180f);

            // --- bags, ropes, dummies (east; the ball racks' aisle ends at x -13.3) ---
            S("tr_bag_frame", -15.4f, 30.9f);
            S("tr_ropes", -15.6f, 27.6f);
            S("tr_dummy", -14.2f, 24.9f);
            S("tr_dummy", -15.5f, 25.3f);
            S("tr_dummy", -16.8f, 24.9f);

            // --- gymnastics island by the entrance ---
            S("tr_rings", -15.7f, 22.5f);
            S("tr_beam", -18.9f, 21.9f);
            S("tr_pommel", -19.2f, 23.2f);

            // --- island end caps ---
            S("tr_water", -18.96f, 18.9f, -90f);
            S("tr_locker", -21.42f, 22.05f, -90f);
            S("tr_locker", -29.22f, 22.05f, 90f);
            S("tr_climb", east, 16.9f, 90f);

            // --- floor ---
            F("tr_floor_emblem", -15.0f, 19.4f, -90f);
            F("tr_floor_lane", -25.3f, 20.35f);
            F("tr_floor_lane", -25.3f, 16.95f);

            // --- walls: TrainingWallArt (placed before the fixtures) ---

            // --- ceiling: truss rig over the gym, banners, bunting, a duct over the first island ---
            const float trussY = 3.52f;
            for (int i = 0; i < 9; i++)
            {
                C("tr_truss", -30f + i * 2f, trussY, 24.6f);
                C("tr_truss", -30f + i * 2f, trussY, 31.2f);
            }
            for (int i = 0; i < 3; i++)
            {
                C("tr_truss", -25f, trussY, 25.9f + i * 2f, 90f);
                C("tr_truss", -16.2f, trussY, 25.9f + i * 2f, 90f);
            }
            for (int i = 0; i < 4; i++) C("tr_truss", -16.2f, trussY, 23.5f - i * 2f, 90f);   // out over the entrance plaza
            string[] heroes = { "ember", "tide", "grove", "spark", "team" };
            for (int i = 0; i < 5; i++) C("tr_banner_" + heroes[i], -23.6f + i * 1.5f, trussY - 0.01f, 24.6f);
            foreach (float x in new[] { -29.2f, -13.9f }) C("tr_bunting", x, trussY - 0.02f, 27.9f, 90f);
            S("tr_bench", -17.1f, 17.7f, 180f);
            for (int i = 0; i < 6; i++) C("tr_duct", -30.8f + i * 2f, 3.64f, 18.9f);
            C("tr_duct_end", -19.8f, 3.64f, 18.9f);
            C("tr_duct_end", -31.8f, 3.64f, 18.9f, 180f);

            CheckClear(r, "hall doorway", new Vector3(-13f, 0.1f, 18.1f), new Vector3(-11.2f, 2f, 20.9f));
            CheckClear(r, "armory doorway", new Vector3(-25.9f, 0.1f, 15.2f), new Vector3(-20.1f, 2f, 17.4f));
        }

        // =====================================================================
        // Laboratory (x 11..33, z 1..17; glass south + east, walls north + west)
        // =====================================================================

        static void LabDecor(Room r)
        {
            Transform d = Child(r.furniture, "Lab Dekoru");
            GameObject S(string id, float x, float z, float yaw = 0f) => Deco(r, d, id, x, 0f, z, yaw);
            GameObject W(string id, float x, float y, float z, float yaw) => Deco(r, d, id, x, y, z, yaw, DecoKind.Wall);
            GameObject C(string id, float x, float y, float z, float yaw = 0f) => Deco(r, d, id, x, y, z, yaw, DecoKind.Ceiling);
            GameObject F(string id, float x, float z, float yaw = 0f) => Deco(r, d, id, x, 0f, z, yaw, DecoKind.Floor);
            const float west = 11.102f;

            // --- growth reactor (focal point); its light sits over the glowing base plate ---
            F("lb_floor_ring", 22.3f, 10.7f);
            S("lb_reactor", 22.3f, 10.7f);
            NewLight("Reaktör Işığı", d, new Vector3(22.3f, 1.15f, 10.7f), Quaternion.identity, LightType.Point, new Color(0.55f, 1f, 0.8f), 1.6f, 4.2f);

            // --- bench island + robot cell + printer (east), hydroponics at the glass ---
            F("lb_floor_mat", 27.4f, 11.6f);
            S("lb_bench", 27.4f, 11.6f);
            S("lb_stool", 26.5f, 10.5f);
            S("lb_stool", 28.3f, 10.45f);
            S("lb_stool", 27.1f, 12.75f);
            S("lb_robot", 31f, 11.7f, 90f);
            S("lb_hydro", 32.5f, 9.4f, 90f);
            S("lb_hydro", 32.5f, 14f, 90f);
            S("lb_printer", 25.3f, 14.15f);
            S("lb_bin", 24.3f, 14.3f);
            S("lb_cart", 30f, 14.2f, 180f);
            S("lb_cart", 14.5f, 10.2f, 20f);
            S("lb_stool", 15.6f, 10f);
            S("lb_whiteboard", 20.9f, 14.2f);
            S("lb_helix", 14.2f, 13.6f);
            S("lb_lowbench", 17.3f, 14.2f);
            S("lb_stool", 16.8f, 13.2f);

            // --- SW corner: fume hoods, second bench, fridge, low bench at the glass ---
            S("lb_hood", west + 0.425f, 2.25f, -90f);
            S("lb_hood", west + 0.425f, 3.95f, -90f);
            S("lb_eyewash", west, 5.35f, -90f);
            S("lb_bench", 15.3f, 3.85f);
            S("lb_stool", 14.6f, 5f);
            S("lb_stool", 16.1f, 4.95f);
            S("lb_fridge", 17.4f, 3.85f, -90f);
            S("lb_lowbench", 14.9f, 1.62f, 180f);
            S("lb_bin", 13.2f, 5.35f);
            Plant(r.furniture, new Vector3(17f, 0, 1.75f));
            Plant(r.furniture, new Vector3(12.7f, 0, 1.75f));

            // --- island end caps ---
            S("lb_server", 19.85f, 3.45f, 90f);
            S("lb_cryo", 20.32f, 6.4f, 90f);

            // --- floor ---
            F("lb_floor_path", 14.6f, 7.5f);
            F("lb_floor_path", 18.8f, 7.5f);

            // --- walls (the boards and posters: LabWallArt; the room's name is outside, on the hall wall: RoomNameSigns) ---
            for (int i = 0; i < 3; i++) W("lb_wallpipe", west, 2.6f, 10.6f + i * 2f, -90f);

            // --- ceiling: duct north, cable tray over the middle, pipes to the reactor ---
            for (int i = 0; i < 9; i++)
            {
                C("lb_duct", 13.6f + i * 2f, 3.64f, 14.7f);
                C("lb_tray", 13.6f + i * 2f, 3.5f, 8.8f);
            }
            C("lb_duct_end", 30.6f, 3.64f, 14.7f);
            C("lb_duct_end", 12.6f, 3.64f, 14.7f, 180f);
            for (int i = 0; i < 6; i++) C("lb_cpipes", 19.3f, 3.6f, 3.3f + i * 2f, 90f);
            for (int i = 0; i < 4; i++) C("lb_cpipes", 24.3f + i * 2f, 3.6f, 10.7f);

            foreach (Vector2 p in new Vector2[] { new(12.55f, 8.8f), new(30.65f, 8.8f), new(31.35f, 10.7f), new(19.3f, 14.2f), new(19.3f, 2.45f) })
                C("lb_jbox", p.x, 3.46f, p.y, Mathf.Abs(p.x - 19.3f) < 0.1f ? 90f : 0f);

            CheckClear(r, "hall doorway", new Vector3(11.2f, 0.1f, 6.1f), new Vector3(13f, 2f, 8.9f));
        }

        // =====================================================================
        // Wall art (murals, boards, posters, clocks). Placed BEFORE the fixtures and registered (WallArt): a wall run
        // hangs its rack bars above the art behind it (Run -> ArtClearY -> RackLight), CheckWallArt tests the sight lines.
        // Owner playtest: the hung rack bars ran right across the murals, the scoreboard and the posters. A bar never
        // covers wall below its own bottom (the eye, 1.65 m, is under it), but covers the wall band above it from 1.5-4 m
        // in front: so the art sits right above its racks and the bars of those runs hang above the art's top.
        // =====================================================================

        static void TrainingWallArt(Room r)
        {
            Transform d = Child(r.furniture, "Duvar Süsleri");
            GameObject W(string id, float x, float y, float z, float yaw, float s = 1f) => WallArt(r, Deco(r, d, id, x, y, z, yaw, DecoKind.Wall, s));
            const float south = 15.098f, east = -11.098f;
            // South wall: the mural sits on the plate trees (top 1.42 m), the water mural on the bottle cubbies (top 2.0 m).
            W("tr_mural_lift", -15.75f, 1.5f, south, 180f);
            W("tr_mural_water", -29.45f, 2.06f, south, 180f);
            // The blast door: this side names the room behind it (sign_kit, the armory's colours).
            WallArt(r, NameSign(d, "sign_armory", "armory", new Vector3(-23f, 2.84f, south), 180f));
            // East wall over the ball racks (top 2.3 m, the soffit starts at 3.65 m): boards at 3/4 size, so the racks'
            // bars fit between their tops and the soffit.
            WallArt(r, LiveClock(r, d, "tr_clock", east, 2.72f, 19.5f, 90f));   // over the hall door
            W("tr_schedule", east, 2.42f, 22.6f, 90f, 0.75f);
            W("tr_poster_b", east, 2.42f, 24.2f, 90f, 0.75f);
            W("tr_score", east, 2.42f, 27f, 90f, 0.75f);
            W("tr_poster_a", east, 2.42f, 29.8f, 90f, 0.75f);
            W("tr_wall_fan", east, 2.42f, 31.2f, 90f, 0.85f);
        }

        static void LabWallArt(Room r)
        {
            Transform d = Child(r.furniture, "Duvar Süsleri");
            GameObject W(string id, float x, float y, float z, float yaw) => WallArt(r, Deco(r, d, id, x, y, z, yaw, DecoKind.Wall));
            const float north = 16.898f;
            // The north wall's racks (vials, power cores) carry their lamp bars under their own canopies: nothing hangs in front.
            W("lb_periodic", 15.3f, 2.02f, north, 0f);
            W("lb_sign_safety", 21f, 2.82f, north, 0f);
            W("lb_monitors", 26.6f, 2.02f, north, 0f);
            W("lb_poster_a", 30f, 2.15f, north, 0f);
            WallArt(r, LiveClock(r, d, "lb_clock", 31.3f, 2.4f, north, 0f));
        }
    }
}
