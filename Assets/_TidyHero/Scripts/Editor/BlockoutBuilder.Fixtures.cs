using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TidyHero.Tidy;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Hero display fixtures (one fixture = 25 items of one family in one hero color) and the three open
    /// rooms built from them: armory, training, lab. Also the closed "UNDER MAINTENANCE" doorways.
    /// Fixture models: Models/Furniture/fx_*; slot data: Modeling/OpenSCAD/models/fixtures.json.
    /// </summary>
    public static partial class BlockoutBuilder
    {
        const string FixtureManifest = "Modeling/OpenSCAD/models/fixtures.json";
        const float RunGap = 0.04f;   // between neighbors in a run
        const float BackGap = 0.03f;  // between back-to-back fixtures (half on each side)

        class FixtureInfo
        {
            public string id, family;
            public Vector3 size;      // W x H x D
            public int anchor;
            public Vector3 itemEuler;
            public Vector3[] p, r;
            public int[] g;           // variant group per slot (0 = biggest), -1 = none
            public int[] groups;      // variant id per group
        }

        static Dictionary<string, FixtureInfo> fixtureInfo;
        static int fixturesPlaced;

        // =====================================================================
        // Data
        // =====================================================================

        static Dictionary<string, FixtureInfo> LoadFixtures()
        {
            var result = new Dictionary<string, FixtureInfo>();
            if (!File.Exists(FixtureManifest)) { Debug.LogError($"[TidyHero] {FixtureManifest} not found"); return result; }
            var root = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(FixtureManifest, System.Text.Encoding.UTF8));
            foreach (var (id, value) in root)
            {
                var o = (Dictionary<string, object>)value;
                var slots = (List<object>)o["slots"];
                var info = new FixtureInfo
                {
                    id = id,
                    family = (string)o["family"],
                    size = Vec(o["size"]),
                    anchor = (string)o["anchor"] switch { "top" => 1, "back" => 2, "center" => 3, _ => 0 },
                    itemEuler = Vec(o["itemEuler"]),
                    p = new Vector3[slots.Count],
                    r = new Vector3[slots.Count],
                    g = new int[slots.Count],
                    groups = o.TryGetValue("groups", out object gl) ? ((List<object>)gl).ConvertAll(x => (int)(double)x).ToArray() : new int[0],
                };
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = (Dictionary<string, object>)slots[i];
                    info.p[i] = Vec(s["p"]);
                    info.r[i] = s.TryGetValue("r", out object r) ? Vec(r) : Vector3.zero;
                    info.g[i] = s.TryGetValue("g", out object g) ? (int)(double)g : -1;
                }
                if (slots.Count != 25) Debug.LogWarning($"[TidyHero] {id}: {slots.Count} slots (expected 25)");
                result[id] = info;
            }
            return result;
        }

        static Vector3 Vec(object o)
        {
            var l = (List<object>)o;
            return new Vector3((float)(double)l[0], (float)(double)l[1], (float)(double)l[2]);
        }

        // Armory fixtures (fx_arm_*) are restyled copies of the demo's fx_* entries: same family, size and slots.
        static DemoEntry DemoFor(string fixtureId)
        {
            string id = fixtureId.Replace("fx_arm_", "fx_");
            return System.Array.Find(demo, e => e.fixture == id || (!string.IsNullOrEmpty(e.altFixture) && e.altFixture == id));
        }

        /// <summary>The owner's fixture of a family: its demo entry's altFixture for the owners in altOwners (polearm: the sword racks).</summary>
        static string FixtureFor(string fixtureId, HeroId owner)
        {
            DemoEntry e = DemoFor(fixtureId);
            if (e == null || string.IsNullOrEmpty(e.altFixture) || e.altOwners == null ||
                System.Array.IndexOf(e.altOwners, owner.ToString().ToLowerInvariant()) < 0) return fixtureId;
            string alt = fixtureId.StartsWith("fx_arm_") ? "fx_arm_" + e.altFixture.Substring(3) : e.altFixture;
            return fixtureInfo.ContainsKey(alt) ? alt : fixtureId;
        }

        /// <summary>An armory model (arm_*): its suitDark part takes the room's steel-blue body color, like the fixtures.</summary>
        static GameObject ArmFurn(string id, Transform parent, Vector3 pos, float yaw = 0f, bool collider = true)
        {
            GameObject go = Furn(id, parent, pos, yaw, collider: collider);
            if (go) ArmoryPaint(go);
            return go;
        }

        /// <summary>
        /// The armory's own matte paints (the shared gear materials are metallic and read grey under the room's
        /// light): lavender plate, steel, plum recess, red and brass. Other rooms keep the shared materials.
        /// </summary>
        static void ArmoryPaint(GameObject go)
        {
            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                Material paint = ArmoryMaterial(mr.name);
                if (!paint) continue;
                Material[] mats = mr.sharedMaterials;
                mats[0] = paint;
                mr.sharedMaterials = mats;
            }
        }

        static Material ArmoryMaterial(string part)
        {
            if (part == "suitDark") return M.fixtureBody.TryGetValue("armory", out Material body) ? body : null;
            string key = "armory:" + part;
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            Material mat = part switch
            {
                "paintSteel" => LitMat("Armory_Plate", Hex("A4B7F0"), 0.35f),
                "metal" => LitMat("Armory_Steel", Hex("CBD3EA"), 0.38f, 0.05f),
                "rubber" => LitMat("Armory_Recess", Hex("4A4775"), 0.25f),
                "red" => LitMat("Armory_Red", Hex("D4432F"), 0.4f),
                "gold" => LitMat("Armory_Brass", Hex("EDB63F"), 0.4f, 0.05f),
                _ => null,
            };
            if (mat) M.gear[key] = mat;
            return mat;
        }

        // =====================================================================
        // Placing fixtures
        // =====================================================================

        /// <summary>
        /// Places one display fixture (unscaled) under the room's furniture: accent part in the owner's
        /// color, glow part emissive (the runtime drives dim/lit), DisplayFixture wired from fixtures.json.
        /// </summary>
        static GameObject PlaceFixture(Room r, string fixtureId, HeroId owner, Vector3 pos, float yaw)
        {
            fixtureId = FixtureFor(fixtureId, owner);
            if (!fixtureInfo.TryGetValue(fixtureId, out FixtureInfo info)) { Debug.LogError($"[TidyHero] No slot data for {fixtureId}"); return null; }
            DemoEntry entry = DemoFor(fixtureId);
            bool altRack = entry != null && !string.IsNullOrEmpty(entry.altFixture) && fixtureId.Replace("fx_arm_", "fx_") == entry.altFixture;
            GameObject go = Furn(fixtureId, r.furniture, pos, yaw);
            if (!go) return null;
            go.name = $"{fixtureId}_{owner}";

            var glow = new List<Renderer>();
            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                if (mr.name == "accent")
                {
                    Material[] mats = mr.sharedMaterials;
                    mats[0] = M.hero[owner];
                    mr.sharedMaterials = mats;
                }
                else if (mr.name == "suitDark" && M.fixtureBody.TryGetValue(r.id, out Material body))
                {
                    // Fixture body in the room's deep identity tone (armory navy, training plum, lab teal).
                    Material[] mats = mr.sharedMaterials;
                    mats[0] = body;
                    mr.sharedMaterials = mats;
                }
                else if (mr.name == "glow")
                {
                    // Painted trim, not light: emissive rings / discs around the items lit nothing and cast nothing.
                    Material[] mats = mr.sharedMaterials;
                    mats[0] = TrimMat(owner);
                    mr.sharedMaterials = mats;
                }
            }
            if (r.id == "armory") ArmoryPaint(go);
            // The "full" reward: one status LED strip on the header (DisplayFixture lights it when the fixture is full).
            Renderer led = StatusLed(go.transform, info);
            if (led) glow.Add(led);
            else Debug.LogWarning($"[TidyHero] {go.name}: no header found for the status LED");

            var fixture = go.AddComponent<DisplayFixture>();
            Wire(fixture,
                ("family", info.family),
                ("owner", owner),
                ("displayName", entry != null ? (altRack && !string.IsNullOrEmpty(entry.altName) ? entry.altName : entry.name) : info.family),
                ("anchor", info.anchor),
                ("itemEuler", info.itemEuler),
                ("slotPositions", info.p),
                ("slotEulers", info.r),
                ("glowRenderers", glow));
            WireGroups(fixture, info, entry);
            RackLight(r, go.transform, info);
            // Lab: category band above the LED and painted shadow slots (BlockoutBuilder.RackMarkers.cs).
            RackMarkers(r, go, info, led, fixture);
            fixturesPlaced++;
            return go;
        }

        /// <summary>
        /// Variant groups (fixtures.json "g" per slot, "groups" = variant id per group, biggest first): every
        /// variant gets its own 5 slots. Checked against demo.json: 5 groups of 5 holding exactly its 5 variants.
        /// </summary>
        static void WireGroups(DisplayFixture fixture, FixtureInfo info, DemoEntry entry)
        {
            int n = info.g.Length, groups = info.groups.Length;
            var count = new int[Mathf.Max(groups, 1)];
            bool ok = groups > 0 && entry != null && entry.variants != null && entry.variants.Length == groups;
            for (int i = 0; ok && i < n; i++)
            {
                if (info.g[i] < 0 || info.g[i] >= groups) ok = false;
                else count[info.g[i]]++;
            }
            for (int k = 0; ok && k < groups; k++)
                ok = count[k] * groups == n && System.Array.IndexOf(entry.variants, info.groups[k]) >= 0
                     && System.Array.IndexOf(info.groups, info.groups[k]) == k;
            if (!ok)
            {
                Debug.LogError($"[TidyHero] {info.id}: bad variant groups in {FixtureManifest} (need {groups} groups of {n / Mathf.Max(groups, 1)} slots " +
                               $"for the variants of {entry?.family}); any slot takes any variant");
                return;
            }
            var so = new SerializedObject(fixture);
            SerializedProperty g = so.FindProperty("slotGroups"), v = so.FindProperty("groupVariants");
            g.arraySize = n;
            for (int i = 0; i < n; i++) g.GetArrayElementAtIndex(i).intValue = info.g[i];
            v.arraySize = groups;
            for (int k = 0; k < groups; k++) v.GetArrayElementAtIndex(k).intValue = info.groups[k];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// A run of a family's fixtures side by side, in hero order, read left to right by a player facing
        /// their fronts. backStart = the run's left end on its back line (x, z); fronts face away from the
        /// back line (yaw 0 = front toward -Z). Returns the run's right end on the back line.
        /// </summary>
        static Vector2 Run(Room r, string fixtureId, float yaw, Vector2 backStart, int first = 0, int count = 5)
        {
            FixtureInfo info = fixtureInfo[fixtureId];
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right3 = rot * Vector3.right, front3 = rot * Vector3.back;
            Vector2 right = new(right3.x, right3.z), front = new(front3.x, front3.z);
            float w = info.size.x, d = info.size.z;
            Vector2 end = backStart + right * (count * (w + RunGap) - RunGap);
            // Wall art on the wall behind the run: its hung rack bars clear the art's top (BlockoutBuilder.HangChecks.cs).
            runArtClearY = ArtClearY(r, backStart, end, front);
            HeroId[] order = RackOrder(fixtureId);
            for (int i = 0; i < count; i++)
            {
                Vector2 c = backStart + right * (i * (w + RunGap) + w * 0.5f) + front * (d * 0.5f + BackGap * 0.5f);
                PlaceFixture(r, fixtureId, order[first + i], new Vector3(c.x, 0f, c.y), yaw);
            }
            runArtClearY = 0f;
            return end;
        }

        /// <summary>
        /// Hero order of a family's fixtures: <see cref="HeroOrder"/>, except for a family with a second rack kind (demo.json
        /// altOwners): its plain racks first, then the alt racks, each in hero order, so racks of one kind stand together
        /// (polearm: Tide, Grove spear racks | Ember, Spark, Team sword racks).
        /// </summary>
        static HeroId[] RackOrder(string fixtureId)
        {
            DemoEntry e = DemoFor(fixtureId);
            if (e == null || e.altOwners == null || e.altOwners.Length == 0) return HeroOrder;
            bool Alt(HeroId h) => System.Array.IndexOf(e.altOwners, h.ToString().ToLowerInvariant()) >= 0;
            var list = new List<HeroId>();
            foreach (HeroId h in HeroOrder) if (!Alt(h)) list.Add(h);
            foreach (HeroId h in HeroOrder) if (Alt(h)) list.Add(h);
            return list.ToArray();
        }

        static float RunLength(string fixtureId, int count = 5) => count * (fixtureInfo[fixtureId].size.x + RunGap) - RunGap;

        /// <summary>
        /// A family's 5 fixtures on the columns of a wider family's run (gridId, run from runStartX along +X on its back
        /// line): each one centered on its column, so a narrower row lines up with the wide row (same center lines,
        /// same gaps, both ends equally inset). Hero order as in Run: read left to right by a player facing the fronts.
        /// </summary>
        static void Columns(Room r, string fixtureId, float yaw, string gridId, float runStartX, float backZ)
        {
            float pitch = fixtureInfo[gridId].size.x + RunGap, d = fixtureInfo[fixtureId].size.z;
            bool north = Mathf.Abs(Mathf.DeltaAngle(yaw, 180f)) < 1f;   // fronts toward +Z: left = east
            HeroId[] order = RackOrder(fixtureId);
            for (int i = 0; i < 5; i++)
            {
                int column = north ? 4 - i : i;
                float x = runStartX + column * pitch + fixtureInfo[gridId].size.x * 0.5f;
                float z = backZ + (north ? 1f : -1f) * (d * 0.5f + BackGap * 0.5f);
                PlaceFixture(r, fixtureId, order[i], new Vector3(x, 0f, z), yaw);
            }
        }

        /// <summary>
        /// A back-to-back island of one family along X: the first three colors face south (-Z), the last
        /// two face north, both halves centered on centerX. backZ = the shared back line.
        /// </summary>
        static void SplitIsland(Room r, string fixtureId, float centerX, float backZ)
        {
            float a = RunLength(fixtureId, 3), b = RunLength(fixtureId, 2);
            Run(r, fixtureId, 0f, new Vector2(centerX - a * 0.5f, backZ), 0, 3);
            Run(r, fixtureId, 180f, new Vector2(centerX + b * 0.5f, backZ), 3, 2);
        }

        /// <summary>
        /// Build-time sanity check of a furnished room: every fixture must not intersect anything but
        /// its own parts, and the 1.5 m in front of it must be free (aisle). Logs every problem.
        /// </summary>
        static void ValidateFixtures(Room r)
        {
            Physics.SyncTransforms();
            int problems = 0;
            foreach (DisplayFixture df in r.root.GetComponentsInChildren<DisplayFixture>())
            {
                Transform t = df.transform;
                string id = t.name.Substring(0, t.name.LastIndexOf('_'));
                Vector3 s = fixtureInfo[id].size;
                var boxes = new (string what, Vector3 center, Vector3 half)[]
                {
                    ("overlaps", new Vector3(0f, s.y * 0.5f + 0.03f, 0f), new Vector3(s.x * 0.5f - 0.02f, s.y * 0.5f - 0.05f, s.z * 0.5f - 0.02f)),
                    ("aisle blocked by", new Vector3(0f, 0.65f, -s.z * 0.5f - 0.77f), new Vector3(s.x * 0.5f - 0.05f, 0.5f, 0.75f)),
                };
                foreach (var (what, c, half) in boxes)
                {
                    var hits = Physics.OverlapBox(t.TransformPoint(c), half, t.rotation, ~0, QueryTriggerInteraction.Ignore);
                    foreach (Collider hit in hits)
                    {
                        if (hit.transform.IsChildOf(t)) continue;
                        problems++;
                        Debug.LogWarning($"[TidyHero] {r.id}: {t.name} at {t.position:F2} {what} {hit.transform.parent?.name}/{hit.name}");
                    }
                }
            }
            if (problems == 0 && r.root.GetComponentInChildren<DisplayFixture>())
                Debug.Log($"[TidyHero] {r.id}: fixture layout OK (no overlaps, aisles clear)");
        }

        /// <summary>Logs anything solid inside a zone that must stay walkable (doorways, paths).</summary>
        static void CheckClear(Room r, string label, Vector3 min, Vector3 max)
        {
            Physics.SyncTransforms();
            var hits = Physics.OverlapBox((min + max) * 0.5f, (max - min) * 0.5f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider hit in hits)
                Debug.LogWarning($"[TidyHero] {r.id}: {label} blocked by {hit.transform.parent?.name}/{hit.name}");
        }

        // =====================================================================
        // Armory "Zırh Galerisi" (x -33..-11, z 1..15): 7 families x 5 = 35 fixtures + the suit capsules
        //
        //   z 15 |wall......|door -26..-20|== suit capsules (gallery) ==|
        //        |                                                      |
        //   z~10 |  [blade 3 / 2 island]          (suit-up pad)         |
        //        |  hammers (N) ===========|                            |  door
        //   z 6.3|  polearms (S) ===========|                           |  z 6..9
        //        |  bows (N) ===============| x |launchers (N)==========|
        //   z 3.3|  shields (S) ============| x |gauntlets (S)==========|
        //   z 1  ~~~~~~~~~~~~~~~~~~~~~~~ glass ~~~~~~~~~~~~~~~~~~~~~~~~~~
        // =====================================================================

        static void FurnishArmory(Room r)
        {
            Transform f = r.furniture;
            ArmorGallery(r);

            // Island A (back line z 3.3): shields face the glass, bows face north; east of the cross aisle
            // gauntlets (south) and launchers (north) reach the hall wall.
            const float west = -31.4f, eastWall = -11.15f;
            float shieldEnd = west + RunLength("fx_arm_shield_rack");          // -19.24
            float eastStart = eastWall - RunLength("fx_arm_gauntlet_stand");  // -17.31
            // Course build: only island B (polearms + hammers, 10 fixtures = 250 items) is kept.
            // Run(r, "fx_arm_shield_rack", 0f, new Vector2(west, 3.3f));
            // Run(r, "fx_arm_bow_rail", 180f, new Vector2(shieldEnd, 3.3f));
            // Run(r, "fx_arm_gauntlet_stand", 0f, new Vector2(eastStart, 3.3f));
            // Run(r, "fx_arm_launcher_tray", 180f, new Vector2(eastWall, 3.3f));

            // Island B (back line z 6.33): polearms face south, hammers north (aligned to the east end).
            Run(r, "fx_arm_polearm_rack", 0f, new Vector2(west, 6.33f));
            Run(r, "fx_arm_hammer_rack", 180f, new Vector2(shieldEnd, 6.33f));

            // Island C: throwing-blade boards, three facing south and two facing north.
            // SplitIsland(r, "fx_arm_blade_board", (west + shieldEnd) * 0.5f, 9.55f);

            ArmoryKit(r, f);

            // Suit-up pad between the hall door and the capsules.
            var pad = new Vector3(-15.5f, 0f, 9.9f);
            ArmFurn("arm_suit_platform", f, pad);
            var padLight = new GameObject("Platform Işığı");
            padLight.transform.SetParent(f, false);
            padLight.transform.position = pad + Vector3.up * 0.6f;
            var pl = padLight.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(0.45f, 0.88f, 1f);
            pl.intensity = 1.4f;
            pl.range = 3.5f;
            pl.shadows = LightShadows.None;

            CheckClear(r, "hall doorway", new Vector3(-13f, 0.1f, 6.1f), new Vector3(-11.2f, 2f, 8.9f));
            CheckClear(r, "training doorway", new Vector3(-25.9f, 0.1f, 12.5f), new Vector3(-20.1f, 2f, 14.85f));
            HangRackBars(r);
            CheckClear(r, "cross aisle", new Vector3(-19.15f, 0.1f, 1.2f), new Vector3(-17.4f, 2f, 5.6f));
            CheckHangingClashes(r);
            CheckWallArt(r);
        }

        /// <summary>
        /// The armory's modular kit (models arm_*). The west and south walls are glass, so wall pieces only go on
        /// the north wall (z 15) and the hall wall (x -11, yaw 90 = front toward -X); backs sit on the wall face.
        /// Ceiling lamps hang over the aisles and are real lights (PanelLamp; the ceiling field is at y 4, the soffit underside at 3.65).
        /// </summary>
        static void ArmoryKit(Room r, Transform f)
        {
            Transform k = Child(f, "Zırh Kiti");
            Vector3 P(float x, float y, float z) => new(x, y, z);

            WallArt(r, ArmFurn("arm_roster_wall", k, P(-29.5f, 0f, 14.79f)));
            // The blast door's armory side names the room behind it (sign_kit, training colours), over arm_door_trim_6 (3.1 m).
            WallArt(r, NameSign(k, "sign_training_low", "training", P(-23f, 3.115f, 14.898f), 0f));
            ArmFurn("arm_door_trim_6", k, P(-23f, 0f, 14.83f));
            ArmFurn("arm_door_trim_3", k, P(-11.17f, 0f, 7.5f), 90f);
            ArmFurn("arm_pilaster", k, P(-11.21f, 0f, 9.55f), 90f);
            ArmFurn("arm_wall_panel", k, P(-11.16f, 0f, 10.8f), 90f);
            ArmFurn("arm_wall_console", k, P(-11.40f, 0f, 10.8f), 90f);
            ArmFurn("arm_wall_pipes", k, P(-11.2f, 0f, 12.8f), 90f);
            ArmFurn("arm_pilaster", k, P(-11.21f, 0f, 14.05f), 90f);
            WallArt(r, ArmFurn("arm_wall_fan", k, P(-11.19f, 1.7f, 4.7f), 90f));
            WallArt(r, ArmFurn("arm_wall_screen", k, P(-11.16f, 1.5f, 1.95f), 90f));

            foreach (float x in new[] { -31f, -28f })
            {
                ArmFurn("arm_pipe_run", k, P(x, 3.28f, 14.8f), 0f, collider: false);
                PaintLamp(ArmFurn("arm_wall_light", k, P(x, 2.95f, 14.835f), 0f, collider: false), r.id);
                // Its light washes the wall below it (and the roster wall next to it).
                Light wash = NewLight("Duvar Lambası Işığı", k, P(x, 3.05f, 14.62f), Quaternion.LookRotation(new Vector3(0f, -1f, 0.18f)),
                                      LightType.Spot, LampColors[r.id], 1.6f, 4f);
                wash.spotAngle = 110f;
                wash.innerSpotAngle = 40f;
            }
            ArmFurn("arm_pipe_run", k, P(-11.2f, 3.28f, 11.3f), 90f, collider: false);

            // Ceiling lamps over the AISLES (not over the islands: the rack canopies would block them and the items'
            // shadows would fall straight down behind them). Each is a soft-shadowed spot + ceiling glow
            // (BlockoutBuilder.Lighting.cs), so the hung gear throws shadows down onto the back plates.
            foreach (Vector2 c in new Vector2[] { new(-28.4f, 4.83f), new(-22.4f, 4.83f), new(-15.6f, 4.83f),
                                                   new(-28.4f, 7.95f), new(-22.4f, 7.95f), new(-15.6f, 7.95f),
                                                   new(-27f, 11.4f), new(-20.6f, 11.4f), new(-14.2f, 11.6f) })
                PanelLamp(r, k, c.x, c.y, true);

            foreach (Vector2 c in new Vector2[] { new(-28f, 4.75f), new(-22.5f, 4.75f), new(-27f, 7.95f) })
                ArmFurn("arm_floor_grate", k, P(c.x, 0f, c.y), 0f, collider: false);
            ArmFurn("arm_floor_hatch", k, P(-19f, 0f, 12.2f), 0f, collider: false);

            ArmFurn("arm_cart", k, P(-32.25f, 0f, 8.2f), -90f);
            ArmFurn("arm_crate_a", k, P(-32.3f, 0f, 11.2f), -90f);
            ArmFurn("arm_crate_b", k, P(-32.35f, 0f, 12.05f), -90f);
            ArmFurn("arm_crate_a", k, P(-32.3f, 0f, 13.75f), -90f);   // keeps the strip along the west glass walkable

            // Towers on the open ends of the back-to-back islands.
            ArmFurn("arm_run_end_a", k, P(-31.572f, 0f, 3.2f), 90f);
            ArmFurn("arm_run_end_b", k, P(-31.572f, 0f, 6.33f), 90f);
            ArmFurn("arm_run_end_b", k, P(-28.532f, 0f, 9.55f), 90f);
            ArmFurn("arm_run_end_a", k, P(-22.108f, 0f, 9.55f), -90f);
        }

        // =====================================================================
        // Training "Antrenman Alanı" (x -33..-11, z 15..33): 6 families x 5 = 30 fixtures + gym decor
        //
        //   z 33 ~~~~~~~~~~~~~~~~~~~~~~~ glass ~~~~~~~~~~~~~~~~~~~~~~~~~~~~
        //        | treadmills        training zone (bag, mat)           |b|
        //   z 22 |  [staff 3 / 2 island]                                |a|
        //   z~19 |  kettlebells (N) ========|                           |l|
        //        |  dumbbells (S) ==========|                         door
        //   z 15 |bottles (N)==|door -26..-20| plate trees (N) =======|
        // =====================================================================

        static void FurnishTraining(Room r)
        {
            Transform f = r.furniture;
            TrainingWallArt(r);   // first: the wall runs' rack bars clear it
            const float west = -31.4f;
            float runEnd = west + RunLength("fx_dumbbell_rack"); // -19.24

            // Against the south wall, either side of the armory door.
            // Course build (room closed): Run(r, "fx_bottle_cubby", 180f, new Vector2(-26.6f, 15.1f));
            // Course build (room closed): Run(r, "fx_plate_tree", 180f, new Vector2(-11.85f, 15.1f));
            // Against the east wall (lounge side), north of the hall door.
            // Course build (room closed): Run(r, "fx_ball_rack", 90f, new Vector2(-11.1f, 32.6f));

            // Island T1 (back line z 18.9): dumbbells face south, kettlebells north.
            // Course build (room closed): Run(r, "fx_dumbbell_rack", 0f, new Vector2(west, 18.9f));
            // Course build (room closed): Run(r, "fx_kettlebell_rack", 180f, new Vector2(runEnd, 18.9f));
            // Island T2: training staffs, three south / two north.
            // Course build (room closed): SplitIsland(r, "fx_staff_rack", (west + runEnd) * 0.5f, 22.05f);

            HangRackBars(r);
            // Sparring ring, gym stations, murals, truss rig ... (BlockoutBuilder.RoomDecor.cs), after the bars: nothing of it is hung from.
            TrainingDecor(r);
            CheckHangingClashes(r);
            CheckWallArt(r);
        }

        // =====================================================================
        // Laboratory "Laboratuvar" (x 11..33, z 1..17): 7 families x 5 = 35 fixtures
        //
        //   z 17 |vials (S) =========|closed door|power cores (S) ========|
        //        |c                                                      |
        //        |e        analysis table (hologram)    workbenches      |
        //   door |l                                                      |
        //   z 6..9   bench       jars (S) / discs (N) island             |
        //        |               crystals (S) ======= / capsules (N) ====|
        //   z 1  ~~~~~~~~~~~~~~~~~~~~~~~ glass ~~~~~~~~~~~~~~~~~~~~~~~~~~~
        // =====================================================================

        static void FurnishLab(Room r)
        {
            Transform f = r.furniture;
            LabWallArt(r);   // first: the wall runs' rack bars clear it
            // Wall runs: vial racks and power-core panels on the north wall (either side of the closed
            // briefing door), cell docks on the west wall north of the hall door.
            // Course build (room closed): Run(r, "fx_vial_rack", 0f, new Vector2(11.6f, 16.9f)); // clear of the cell docks' corner, ends at the door frame
            // Course build (room closed): Run(r, "fx_core_panel", 0f, new Vector2(23.5f, 16.9f));
            // Course build (room closed): Run(r, "fx_cell_dock", -90f, new Vector2(11.1f, 9.45f));

            // Island L1 (back line z 3.65): energy crystal grandstands (1.0 m deep) face the glass, capsule trays face north.
            // Island L2 (back line z 6.4): specimen jars south, data discs north. Both moved 0.35 m north when the crystal
            // steps became the 1.0 m grandstand (was 0.66 m): glass -> stands stays 1.52 m (ValidateFixtures' aisle), capsules -> jars 1.70 m.
            // The crystal steps are 2.2 m wide, the others 1.2-1.35 m: every other fixture stands centered on its crystal
            // fixture's column (Columns), so both islands line up with the crystal row. As two runs of different lengths
            // (capsules from the east end, jars / discs centered) they started and ended at different places.
            const float east = 31.4f; // course build: IslandL1 = 3.65, IslandL2 = 6.4 unused (lab closed)
            float crystalStart = east - RunLength("fx_crystal_steps");
            // Course build (room closed): Run(r, "fx_crystal_steps", 0f, new Vector2(crystalStart, IslandL1));
            // Course build (room closed): Columns(r, "fx_capsule_tray", 180f, "fx_crystal_steps", crystalStart, IslandL1);
            // Course build (room closed): Columns(r, "fx_jar_shelf", 0f, "fx_crystal_steps", crystalStart, IslandL2);
            // Course build (room closed): Columns(r, "fx_disc_rack", 180f, "fx_crystal_steps", crystalStart, IslandL2);

            // An analysis table with a hologram between the hall door and the reactor (LabDecor).
            LabHoloTable(r, new Vector3(17.6f, 0f, 11.4f));

            HangRackBars(r);
            LabDecor(r);   // reactor, benches, hoods, wall and ceiling pieces (BlockoutBuilder.RoomDecor.cs)
            CheckHangingClashes(r);
            CheckWallArt(r);
        }

        // =====================================================================
        // Closed doorways: door panel + crossed hazard tape + "UNDER MAINTENANCE" A-frame sign
        // =====================================================================

        const string HazardTexturePath = GenDir + "/Textures/Hazard_Stripes.png";

        static void CloseDoorways(Transform arch)
        {
            Transform root = Child(arch, "Kapalı Kapılar");
            ClosedDoor(root, "Komuta Merkezi", new Vector2(11, 19), new Vector2(11, 22), Vector2.left);
            ClosedDoor(root, "Dinlenme Odası", new Vector2(-5, 23), new Vector2(-2, 23), Vector2.down);
            ClosedDoor(root, "Tuvalet", new Vector2(7, 23), new Vector2(8.5f, 23), Vector2.down);
            ClosedDoor(root, "Laboratuvar-Komuta", new Vector2(19, 17), new Vector2(23, 17), Vector2.down);
            // Course build: only the hall and the armory are open.
            ClosedDoor(root, "Antrenman Salonu", new Vector2(-11, 18), new Vector2(-11, 21), Vector2.right);
            ClosedDoor(root, "Cephanelik-Antrenman", new Vector2(-26, 15), new Vector2(-20, 15), Vector2.down);
            ClosedDoor(root, "Laboratuvar", new Vector2(11, 6), new Vector2(11, 9), Vector2.left);
        }

        /// <summary>a, b: the opening's ends on the wall's center line (x, z); open: toward the side the player is on.</summary>
        static void ClosedDoor(Transform parent, string label, Vector2 a, Vector2 b, Vector2 open)
        {
            float w = Vector2.Distance(a, b);
            Vector2 mid = (a + b) * 0.5f;
            var holder = new GameObject($"Kapalı Kapı ({label})").transform;
            holder.SetParent(parent, false);
            holder.SetPositionAndRotation(new Vector3(mid.x, 0f, mid.y), Quaternion.LookRotation(new Vector3(-open.x, 0f, -open.y)));
            // Local frame: front (toward the player) = -Z, x along the wall.

            Material door = LitMat("Door_Closed", Hex("3B3552"), 0.45f, 0.2f);
            Box("Kapı Paneli", holder, new Vector3(0f, DoorHeight * 0.5f, 0f), new Vector3(w + 0.02f, DoorHeight, 0.12f), door);
            // Seam down the middle and a hazard kick strip at the bottom.
            Box("Kapı Arası", holder, new Vector3(0f, DoorHeight * 0.5f, -0.062f), new Vector3(0.012f, DoorHeight - 0.05f, 0.004f), M.mullion, collider: false);
            Box("Uyarı Şeridi", holder, new Vector3(0f, 0.11f, -0.063f), new Vector3(w, 0.16f, 0.004f), HazardMaterial(w / 0.16f), collider: false);

            // Two crossed tapes, stuck onto the frame a bit beyond the opening.
            float x0 = -w * 0.5f - 0.12f, x1 = w * 0.5f + 0.12f, y0 = 0.35f, y1 = DoorHeight - 0.15f;
            for (int k = 0; k < 2; k++)
            {
                Vector2 p = new(x0, k == 0 ? y0 : y1), q = new(x1, k == 0 ? y1 : y0);
                float len = Vector2.Distance(p, q);
                const float tapeW = 0.11f;
                GameObject tape = Box("Bant", holder, new Vector3((p.x + q.x) * 0.5f, (p.y + q.y) * 0.5f, -0.13f - k * 0.012f),
                    new Vector3(len, tapeW, 0.006f), HazardMaterial(len / tapeW * 0.5f), collider: false);
                tape.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(q.y - p.y, q.x - p.x) * Mathf.Rad2Deg);
                NoShadows(tape);
            }

            MaintenanceSign(holder, new Vector3(w > 2f ? w * 0.22f : 0f, 0f, -0.95f));
        }

        /// <summary>Yellow A-frame floor sign reading "UNDER MAINTENANCE / NO ENTRY", local -Z = its front.</summary>
        static void MaintenanceSign(Transform parent, Vector3 localPos)
        {
            var sign = new GameObject("Bakımda Tabelası").transform;
            sign.SetParent(parent, false);
            sign.localPosition = localPos;
            sign.localRotation = Quaternion.identity;

            Material yellow = LitMat("Sign_Yellow", new Color(0.96f, 0.74f, 0.1f), 0.4f);
            const float h = 0.95f, spread = 0.2f;
            float tilt = Mathf.Atan2(spread, h) * Mathf.Rad2Deg;
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject board = Box("Pano", sign, new Vector3(0f, h * 0.5f, side * spread * 0.5f), new Vector3(0.64f, h / Mathf.Cos(tilt * Mathf.Deg2Rad), 0.022f), yellow);
                board.transform.localRotation = Quaternion.Euler(-side * tilt, 0f, 0f);
                Vector3 stripPos = board.transform.localPosition + board.transform.localRotation * new Vector3(0f, -0.3f, side * 0.0125f);
                GameObject strip = Box("Şerit", sign, stripPos, new Vector3(0.64f, 0.12f, 0.004f), HazardMaterial(0.64f / 0.12f), collider: false);
                strip.transform.localRotation = board.transform.localRotation;
            }

            // Text on the front board (local -Z face).
            Quaternion frontRot = Quaternion.Euler(tilt, 0f, 0f);
            Vector3 frontCenter = new(0f, h * 0.5f, -spread * 0.5f);
            SignText(sign, "UNDER", frontCenter + frontRot * new Vector3(0f, 0.235f, -0.013f), frontRot, 0.0086f);
            SignText(sign, "MAINTENANCE", frontCenter + frontRot * new Vector3(0f, 0.135f, -0.013f), frontRot, 0.0086f);
            SignText(sign, "NO ENTRY", frontCenter + frontRot * new Vector3(0f, 0.0f, -0.013f), frontRot, 0.0075f);
        }

        static void SignText(Transform parent, string text, Vector3 localPos, Quaternion localRot, float charSize)
        {
            var go = new GameObject("Yazı");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var tm = go.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            tm.fontSize = 96;
            tm.fontStyle = FontStyle.Bold;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.08f, 0.07f, 0.06f);
            tm.text = text;
            // Depth-tested text (the font's default material draws through walls).
            Material mat = Mat("Sign_Text", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/WorldText.shader"));
            mat.mainTexture = font.material.mainTexture;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Yellow/black 45° stripes; repeats = how many stripe pairs fit along the box's length.</summary>
        static Material HazardMaterial(float repeats)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(repeats));
            string name = $"Hazard_Tape_{n}";
            if (M.gear.TryGetValue(name, out Material cached)) return cached;
            Material mat = LitMat(name, Color.white, 0.35f);
            mat.SetTexture("_BaseMap", HazardTexture());
            mat.SetTextureScale("_BaseMap", new Vector2(n, 1f));
            M.gear[name] = mat;
            return mat;
        }

        static Texture2D hazardTex;

        static Texture2D HazardTexture()
        {
            if (hazardTex) return hazardTex;
            const int S = 64;
            var px = new Color32[S * S];
            var yellow = new Color32(245, 190, 25, 255);
            var black = new Color32(42, 33, 64, 255);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
                px[y * S + x] = ((x + y) % S) < S / 2 ? yellow : black;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true);
            tex.SetPixels32(px);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(HazardTexturePath));
            File.WriteAllBytes(HazardTexturePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(HazardTexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(HazardTexturePath);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            hazardTex = AssetDatabase.LoadAssetAtPath<Texture2D>(HazardTexturePath);
            return hazardTex;
        }

        // =====================================================================
        // Minimal JSON reader (objects, arrays, strings, numbers, true/false/null)
        // =====================================================================

        static class MiniJson
        {
            public static object Parse(string s) { int i = 0; return Value(s, ref i); }

            static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

            static object Value(string s, ref int i)
            {
                Ws(s, ref i);
                char c = s[i];
                if (c == '{')
                {
                    var d = new Dictionary<string, object>();
                    i++; Ws(s, ref i);
                    if (s[i] == '}') { i++; return d; }
                    while (true)
                    {
                        Ws(s, ref i);
                        string key = Str(s, ref i);
                        Ws(s, ref i); i++; // ':'
                        d[key] = Value(s, ref i);
                        Ws(s, ref i);
                        if (s[i++] == '}') return d;
                    }
                }
                if (c == '[')
                {
                    var l = new List<object>();
                    i++; Ws(s, ref i);
                    if (s[i] == ']') { i++; return l; }
                    while (true)
                    {
                        l.Add(Value(s, ref i));
                        Ws(s, ref i);
                        if (s[i++] == ']') return l;
                    }
                }
                if (c == '"') return Str(s, ref i);
                if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
                if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
                if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
                int start = i;
                while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                return double.Parse(s.Substring(start, i - start), CultureInfo.InvariantCulture);
            }

            static string Str(string s, ref int i)
            {
                var sb = new System.Text.StringBuilder();
                i++; // opening quote
                while (s[i] != '"')
                {
                    if (s[i] == '\\')
                    {
                        i++;
                        char e = s[i];
                        if (e == 'u') { sb.Append((char)System.Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
                        else sb.Append(e switch { 'n' => '\n', 't' => '\t', 'r' => '\r', _ => e });
                    }
                    else sb.Append(s[i]);
                    i++;
                }
                i++;
                return sb.ToString();
            }
        }
    }
}
