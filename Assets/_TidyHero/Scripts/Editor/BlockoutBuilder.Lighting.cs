using System.Collections.Generic;
using System.IO;
using TidyHero.Tidy;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Lights and shadows. Rules (see CLAUDE.md "Lighting"):
    /// - Every lamp model is a real light and every interior light has a visible source: ceiling lamps / pendants are
    ///   soft-shadowed spot lights pointing down (pool of light + item shadows) with a small unshadowed glow light that
    ///   lights the ceiling around the fixture; soffit downlights are small unshadowed spots that wash the walls; the
    ///   hall is lit by the sky through the dome (one big soft-shadowed spot from the crown) plus its gold ring LED.
    /// - Emissive lamp faces use the same color as their light (<see cref="LampMat"/>).
    /// - Shadows of lamps are budgeted at runtime by LampShadows (only the nearest lamps of the camera's room).
    /// - Ambient is a dim, hue-shifted (plum / lavender) fill: it IS the shadow color, so keep it below the lamps.
    /// </summary>
    public static partial class BlockoutBuilder
    {
        /// <summary>Light color per open room (matches its identity: warm rooms warm, steel / lab rooms cool).</summary>
        static readonly Dictionary<string, Color> LampColors = new()
        {
            ["reception"] = new Color(1f, 0.80f, 0.58f),
            ["hall"] = new Color(1f, 0.82f, 0.54f),
            ["armory"] = new Color(0.86f, 0.92f, 1f),
            ["training"] = new Color(1f, 0.88f, 0.72f),   // warm but light: a deeper amber turned the brick floor muddy
            ["lab"] = new Color(0.80f, 1f, 0.93f),
        };

        static readonly Color SkyLightColor = new(0.80f, 0.83f, 1f);

        // Tuning (URP intensities; mid-value comic materials, bloom threshold 1.35).
        // Lamps +20 % (owner: "a bit more light"; was 10 / 2 / 2.5).
        const float LampIntensity = 12f, LampRange = 8.5f, LampAngle = 128f;
        const float GlowIntensity = 2.4f, GlowRange = 3.6f, GlowDrop = 1f, GlowAngle = 160f;
        const float DownlightIntensity = 2.9f, DownlightRange = 4.2f, DownlightAngle = 84f, DownlightSpacing = 3.4f; // spacing keeps the scene under Forward+'s 256 visible lights
        const float SkyIntensity = 170f, SkyAngle = 104f, RingIntensity = 22f, SouthRingIntensity = 40f;

        /// <summary>Per-room brightness of lamps, glows and downlights (training: its brick floor and plum ceiling ate the light).</summary>
        static float LampBoost(string roomId) => roomId switch { "training" => 1.4f, "lab" => 0.7f, _ => 1f }; // lab: the sun and the lamp pools must read on its pale floor

        /// <summary>Drum / dome pendants hang 0.25 m higher than before (face 2.95-3.0 m): x1.2 keeps the floor pool a bit
        /// brighter than it was from 2.7 m (inverse square ~0.83) on top of the +20 %.</summary>
        const float PendantIntensity = LampIntensity * 1.2f;

        static bool HasLamps(string roomId) => roomId != null && LampColors.ContainsKey(roomId);

        /// <summary>Emissive material for lamp faces in a room, in the color of its lights.</summary>
        static Material LampMat(string roomId)
        {
            Color c = LampColors.TryGetValue(roomId ?? "", out Color lc) ? lc : new Color(1f, 0.86f, 0.66f);
            string key = "lamp:" + roomId;
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            Material mat = EmissiveMat($"Lamp_{roomId}", Color.Lerp(c, Color.white, 0.4f), c * 2.6f);
            M.gear[key] = mat;
            return mat;
        }

        static Light NewLight(string name, Transform parent, Vector3 pos, Quaternion rot, LightType type, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            return l;
        }

        /// <summary>Soft shadows on a spot light: atlas tier (0 low 256, 1 medium 512, 2 high 1024), pipeline biases.</summary>
        static void ShadowedSpot(Light l, int tier, bool softHigh = false)
        {
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 1f;
            l.shadowNearPlane = 0.2f;
            UniversalAdditionalLightData data = l.GetUniversalAdditionalLightData();
            var so = new SerializedObject(data);
            so.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = tier;
            so.FindProperty("m_UsePipelineSettings").boolValue = true;
            so.FindProperty("m_SoftShadowQuality").intValue = softHigh ? 3 : 0; // High / pipeline setting
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// The light of one ceiling lamp: a soft-shadowed spot from its face straight down (the pool of light under
        /// it, every item below casts a shadow) and a small glow light under the ceiling (the halo on the ceiling
        /// around the fixture, so the lamp visibly lights its surroundings).
        /// </summary>
        static Light LampLight(Transform parent, string roomId, Vector3 face, float ceilingY,
                               float intensity = LampIntensity, float range = LampRange, float angle = LampAngle, bool shadows = true)
        {
            Color c = LampColors[roomId];
            float boost = LampBoost(roomId);
            Light spot = NewLight("Lamba Işığı", parent, face + Vector3.down * 0.03f, Quaternion.Euler(90f, 0f, 0f), LightType.Spot, c, intensity * boost, range);
            spot.spotAngle = angle;
            spot.innerSpotAngle = angle * 0.4f;
            if (shadows) ShadowedSpot(spot, 1);
            // Glow: a wide spot pointing UP from under the lamp, so it lights only the ceiling around the fixture
            // (a point light there made hot spots on the rack tops).
            Light glow = NewLight("Tavan Parıltısı", parent, new Vector3(face.x, ceilingY - GlowDrop, face.z), Quaternion.Euler(-90f, 0f, 0f),
                                  LightType.Spot, c, GlowIntensity * boost, GlowRange);
            glow.spotAngle = GlowAngle;
            glow.innerSpotAngle = 40f;
            return spot;
        }

        /// <summary>Lamp shade paint per room (part "cream" of the lamp_* models): training orange, lab mint, reception cream.</summary>
        static readonly Dictionary<string, string> ShadeColors = new()
        {
            ["reception"] = "F0E0C0",
            ["training"] = "E8863E",
            ["lab"] = "74C7B2",
        };

        /// <summary>Minimum on-screen width of thin hung hardware (px) and the radius the widening starts from (m).</summary>
        const float ThinMinPx = 1.8f, ThinRadius = 0.012f;

        /// <summary>
        /// A copy of `baseMat` on Shaders/ThinLit: same paint, but the part never gets thinner than ThinMinPx on
        /// screen. Lamp rods / cages and the rack-light rods are 2.2-2.6 cm: from ~10 m they were 1-2 px, broke into
        /// dashes while walking (no MSAA) and the ink pass turned every dash into a navy blot (owner: "the gym lamps
        /// break up when I walk away"). Meshes need smooth sides (>= 12-sided rounds).
        /// </summary>
        static Material ThinMat(Material baseMat)
        {
            string key = "thin:" + baseMat.name;
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            Material mat = Mat($"Thin_{baseMat.name}", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/ThinLit.shader"));
            mat.CopyPropertiesFromMaterial(baseMat);
            mat.shaderKeywords = baseMat.shaderKeywords;
            mat.SetFloat("_ThinRadius", ThinRadius);
            mat.SetFloat("_ThinMinPx", ThinMinPx);
            M.gear[key] = mat;
            return mat;
        }

        /// <summary>ThinMat for Unity cube boxes (rack-light rails, rail lips, drop brackets): each axis grows on its own.</summary>
        static Material ThinBoxMat(Material baseMat)
        {
            string key = "thinbox:" + baseMat.name;
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            Material mat = Mat($"ThinBox_{baseMat.name}", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/ThinLit.shader"));
            mat.CopyPropertiesFromMaterial(baseMat);
            mat.shaderKeywords = baseMat.shaderKeywords;
            mat.SetFloat("_ThinRadius", ThinRadius);
            mat.SetFloat("_ThinMinPx", ThinMinPx);
            mat.SetFloat("_ThinBox", 1f);
            M.gear[key] = mat;
            return mat;
        }

        static Material ShadeMat(string roomId)
        {
            string key = "shade:" + roomId;
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            Material mat = LitMat($"Lamp_Shade_{roomId}", Hex(ShadeColors.TryGetValue(roomId ?? "", out string hex) ? hex : "F0E0C0"), 0.35f);
            M.gear[key] = mat;
            return mat;
        }

        /// <summary>
        /// Lamp model parts: glowing faces in the room's lamp color, the dark housing in the room's fixture paint, the
        /// shade ("cream") in the room's shade color. Rods and cages ("metal") cast no shadows (thin lines that crawl).
        /// </summary>
        /// <summary>
        /// Glowing parts of a pendant whose bright spot is drawn by an AA lens (<see cref="BulbLens"/>): the same color but
        /// under the bloom threshold (1.35). As an HDR mesh, the dome's 17 cm bulb is a few pixels far away, half hidden by
        /// the shade rim and the cage: every pixel that appeared or vanished switched a whole bloom halo on and off, so a far
        /// pendant looked lit in one frame and dark in the next (owner playtest, round 25).
        /// </summary>
        static Material LampFaceMat(string roomId)
        {
            Color c = LampColors.TryGetValue(roomId ?? "", out Color lc) ? lc : new Color(1f, 0.86f, 0.66f);
            string key = "lampface:" + roomId;
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            Material mat = EmissiveMat($"LampFace_{roomId}", Color.Lerp(c, Color.white, 0.4f), c * 0.8f);
            // Matte: a light right under a lamp face (the down spot 3 cm below it, the up-spot at the drum's face) left a
            // point-sized specular hot spot on the 0.4-smooth face that bloomed in some frames and not in others.
            mat.SetFloat("_Smoothness", 0f);
            M.gear[key] = mat;
            return mat;
        }

        /// <summary>
        /// The bulb's glow as an LampLenses disc ("Ampul", lens color = LampMat): exact area coverage at any distance, never
        /// thinner than ~1.4 px, no HDR gain while tiny, drawn after the ink pass and pulled a little toward the camera so the
        /// cage bars in front of the bulb never hide it. y = bulb centre above the lamp origin, `thick` = its height
        /// (a sphere: thick = radius, so it stays round when seen from the side).
        /// </summary>
        static void BulbLens(GameObject lamp, string roomId, float y, float radius, float thick, string name = "Ampul")
        {
            GameObject lens = Cyl(name, lamp.transform, new Vector3(0f, y, 0f), radius * 2f, thick * 2f, LampMat(roomId), collider: false);
            NoShadows(lens);
        }

        static void PaintLamp(GameObject lamp, string roomId, bool lensBulb = false)
        {
            if (!lamp) return;
            foreach (MeshRenderer mr in lamp.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] mats = mr.sharedMaterials;
                if (mr.name is "ledWhite" or "ledWarm" or "lamp")
                {
                    mats[0] = lensBulb ? LampFaceMat(roomId) : LampMat(roomId);
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (mr.name == "suitDark" && M.fixtureBody.TryGetValue(roomId, out Material body)) mats[0] = body;
                else if (mr.name == "cream") mats[0] = ShadeMat(roomId);
                else if (mr.name == "metal") { mr.shadowCastingMode = ShadowCastingMode.Off; continue; }
                else if (mr.name == "rod")
                {
                    // Thin wires (rods, cage): ThinLit keeps them >= ThinMinPx wide on screen, no hatch overlay.
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.sharedMaterials = new[] { ThinMat(lamp.name == "lamp_drum" ? GearMaterial("gold") : M.metal) };
                    continue;
                }
                else continue;
                mr.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// A pendant hung from the ceiling at (x, z): one of the lamp_* models (origin = its lowest point = the light
        /// face, its rods and ceiling canopy reach exactly `drop` up to the ceiling), with its light. Rods are 2.2-2.6 cm:
        /// thinner ones broke into dashes under the ink pass and the lamps looked like they floated.
        /// `intensity` compensates the height: the lab's panels used to sit flush 0.18 m under the ceiling.
        /// </summary>
        static void HungLamp(Room r, string model, float drop, float x, float z, float intensity = LampIntensity)
        {
            float faceY = r.height - drop;
            GameObject p = Furn(model, r.furniture, new Vector3(x, faceY, z), 0f, collider: false);
            // The dome's bulb is small and sits behind the cage under the shade rim, and the drum's bottom diffuser is seen
            // as a thin ellipse from across the reception (owner video round 29: its glow bloomed in one frame, not the next):
            // both glow through an AA lens, the meshes stay under the bloom threshold. The hex diffuser (lab) keeps its mesh:
            // a hexagon under steel spokes that a round lens would cover.
            bool lensBulb = model is "lamp_dome" or "lamp_drum";
            PaintLamp(p, r.id, lensBulb);
            if (model == "lamp_dome") BulbLens(p, r.id, 0.16f, 0.085f, 0.085f);
            if (model == "lamp_drum") BulbLens(p, r.id, 0.016f, 0.404f, 0.004f, "Panel Ampul");   // bottom diffuser (lamp_drum.scad)
            RegisterCeilingLamp(r, p, new Vector3(x, faceY, z));   // rack-rail rods keep out of it (RodClear)
            LampLight(r.furniture, r.id, new Vector3(x, faceY, z), r.height, intensity);
        }

        /// <summary>Armory-style ceiling panel lamp (arm_ceiling_light, face 0.18 under the ceiling) with its light.</summary>
        static void PanelLamp(Room r, Transform parent, float x, float z, bool armoryPaint)
        {
            float faceY = r.height - 0.18f;
            GameObject lamp = armoryPaint ? ArmFurn("arm_ceiling_light", parent, new Vector3(x, faceY, z), 0f, collider: false)
                                          : Furn("arm_ceiling_light", parent, new Vector3(x, faceY, z), 0f, collider: false);
            PaintLamp(lamp, r.id);
            RegisterCeilingLamp(r, lamp, new Vector3(x, faceY, z));
            LampLight(parent, r.id, new Vector3(x, faceY, z), r.height);
        }

        /// <summary>A small round soffit downlight; in an open room it is a real light that washes the wall next to it.</summary>
        static void Downlight(Transform parent, string roomId, Vector3 p)
        {
            bool lit = HasLamps(roomId);
            // A visible can: a metal trim ring with the glowing lens inside, so the wall wash below has a source.
            NoShadows(Cyl("Spot Çerçeve", parent, p + Vector3.down * 0.012f, 0.24f, 0.018f, M.metal, collider: false));
            NoShadows(Cyl("Spot", parent, p + Vector3.down * 0.016f, 0.16f, 0.008f, lit ? LampMat(roomId) : M.lamp, collider: false));
            if (!lit) return;
            Light l = NewLight("Spot Işığı", parent, p + Vector3.down * 0.04f, Quaternion.Euler(90f, 0f, 0f), LightType.Spot,
                               LampColors[roomId], DownlightIntensity * LampBoost(roomId), DownlightRange);
            l.spotAngle = DownlightAngle;
            l.innerSpotAngle = DownlightAngle * 0.35f;
        }

        /// <summary>
        /// The display light of one fixture ("Raf Işığı"): a visible LED bar on the fixture with a soft-shadowed spot
        /// at its face, aimed down and back at the items (shop-shelf lighting). Fixtures with a canopy get the bar under
        /// the canopy's front lip (found by a ray up from above the highest slot); open fixtures get a bar hung in front of
        /// their top. The bar's LED face is the light's color (LampMat). A cookie evens the light over the whole fixture
        /// (RackCoverFor) and only the items cast its shadows, onto the back plate and the shelf below. The light always
        /// shines; LampShadows gives the nearest visible ones their shadows (cross-faded, fading out at 10-15 m on High).
        /// Never put a light here without the bar: a light with no visible source made the racks look "just brightened".
        /// </summary>
        static void RackLight(Room r, Transform fixture, FixtureInfo info)
        {
            if (!HasLamps(r.id) || info.p == null || info.p.Length == 0) return;
            Vector3 size = info.size;
            float w = size.x, h = size.y, d = size.z, frontZ = -d * 0.5f;
            float topSlot = float.MinValue;
            foreach (Vector3 p in info.p) topSlot = Mathf.Max(topSlot, p.y);

            Physics.SyncTransforms();
            float barW = Mathf.Min(w * 0.82f, 2f);
            float barY = 0f;
            // Canopy = the lowest downward-facing surface of the fixture in its upper third, seen from a ray going up
            // just inside the front edge (from mid height: a ray starting inside the canopy would miss it).
            bool canopy = false;
            float minY = Mathf.Max(topSlot + 0.1f, h * 0.65f), bestY = float.MaxValue, barZ = frontZ + 0.09f;
            // Some canopies are set back from the front: step in from the front edge until one is found.
            for (float z = frontZ + 0.05f; z < 0.1f && !canopy; z += 0.05f)
            {
                Vector3 probe = fixture.TransformPoint(new Vector3(0f, h * 0.5f, z));
                foreach (RaycastHit hit in Physics.RaycastAll(probe, Vector3.up, h))
                {
                    if (!hit.collider.transform.IsChildOf(fixture) || hit.normal.y > -0.5f) continue;
                    float y = fixture.InverseTransformPoint(hit.point).y;
                    if (y < minY || y > h + 0.05f || y >= bestY) continue;
                    bestY = y;
                    barZ = z + 0.04f;
                    canopy = true;
                }
            }
            // How far in front the cone starts. Under a canopy: 0.3 m in front of the lens (closer, the top items burn
            // white), stepping out to 0.6 m until the cone that holds the whole fixture is at most RackMaxAngle wide (wider,
            // the cookie gets too coarse in the middle). An open fixture's hung bar: 0.3 m in front of its front edge
            // (right above it, the upper items' shadows covered the lower ones: plate stacks, ball rows).
            // A hung bar never hangs into the player's head: its LED face stays RackBarMinY above the floor (eye 1.65 m,
            // capsule 1.8 m; at h + 0.42 the low racks' bars hung at 1.57-2.4 m in the aisle and the camera went through
            // them). Raised bars also move out (RackRaiseOut per meter), so the light still comes from the front.
            // In front of wall art (a wall run, Run -> runArtClearY) the bar hangs above the art's top: hung at 2.6 m it ran
            // across the murals, the scoreboard and the posters seen from the aisle (BlockoutBuilder.HangChecks.cs).
            float minLed = Mathf.Max(RackBarMinY, runArtClearY);
            float raise = Mathf.Max(0f, minLed + 0.015f - fixture.position.y - (h + 0.42f));
            float hungY = h + 0.42f + raise, lead = RackHungLead, setback = RackHungLead - 0.3f + raise * RackRaiseOut;
            if (canopy)
                foreach (float s in RackLeads)
                {
                    lead = s;
                    if (RackCoverFor(info, new Vector3(0f, bestY - 0.065f, barZ - s), angleOnly: true).angle <= RackMaxAngle) break;
                }

            Transform bar = new GameObject("Raf Lambası").transform;
            bar.SetParent(fixture, false);
            Material housing = M.fixtureBody.TryGetValue(r.id, out Material body) ? body : M.mullion;
            float bz = frontZ + 0.05f - setback;
            if (canopy)
            {
                barY = bestY - 0.035f;
                NoShadows(Box("Lamba Gövdesi", bar, new Vector3(0f, barY + 0.012f, barZ), new Vector3(barW, 0.045f, 0.07f), housing, collider: false, isStatic: false));
                NoShadows(Box("Lamba LED", bar, new Vector3(0f, barY - 0.012f, barZ), new Vector3(barW - 0.04f, 0.008f, 0.04f), LampMat(r.id), collider: false, isStatic: false));
            }
            else
            {
                // A lamp bar 0.42 m above the top, hung from the ceiling (or the soffit) on two rods with ceiling plates.
                // It used to stand on two thin uprights at the front corners, which floated in the air wherever the
                // fixture's front edge is lower than its top (sloped racks, stepped plinths).
                barY = hungY;
                float barTop = barY + 0.0475f;
                // Rail (RailDrop + its 5 cm channel) and a few cm of rod must still fit under the ceiling or soffit.
                float roof = CeilingAbove(r, fixture.TransformPoint(new Vector3(0f, barTop, bz)));
                if (barTop + RailDrop + 0.05f > roof - 0.06f)
                    Debug.LogWarning($"[TidyHero] {fixture.name}: rack bar at {barY:F2} m leaves no room for its rail under the ceiling ({roof:F2} m)");
                NoShadows(Box("Lamba Gövdesi", bar, new Vector3(0f, barY + 0.02f, bz), new Vector3(barW + 0.08f, 0.055f, 0.09f), housing, collider: false, isStatic: false));
                NoShadows(Box("Lamba LED", bar, new Vector3(0f, barY - 0.011f, bz), new Vector3(barW, 0.008f, 0.05f), LampMat(r.id), collider: false, isStatic: false));
                // The hangers come later (HangRackBars, once the room is furnished): bars of side-by-side fixtures share
                // one ceiling rail on a few rods; a lone bar gets its own two rods.
                pendingBars.Add(new RackBar
                {
                    room = r, fixture = fixture, bar = bar, housing = housing,
                    a = fixture.TransformPoint(new Vector3(-(barW * 0.5f + 0.04f), barTop, bz)),
                    b = fixture.TransformPoint(new Vector3(barW * 0.5f + 0.04f, barTop, bz)),
                    barW = barW,
                });
            }

            // Under a canopy the top items sit right below the bar: the cone starts just in front of the bar's lens. Aim,
            // angle, range, intensity and the evening-out cookie come from the fixture's slots (RackCoverFor).
            var local = new Vector3(0f, barY - 0.03f, canopy ? barZ - lead : bz);
            RackCover cover = RackCoverFor(info, local);
            Vector3 pos = fixture.TransformPoint(local);
            Light l = NewLight(RackLightName, bar, pos, fixture.rotation * cover.rot, LightType.Spot, LampColors[r.id], cover.intensity, cover.range);
            l.spotAngle = cover.angle;
            l.innerSpotAngle = cover.angle - 2f;   // flat: the cookie shapes the light
            l.cookie = cover.cookie;
            ShadowedSpot(l, 1);
            l.shadowNearPlane = 0.05f;
            // Only the items cast this light's shadows (LampShadows puts every item on RackShadowLayer). The fixture's own
            // shelves, cradles, cubby roofs and canopy don't: they hid every row under the top one (stacked cradles, deep
            // cubbies, overhanging dumbbell shelves can't be lit from one lamp above), and light through the 1.5 cm gaps
            // between the cell dock's cradles drew bright streaks on its back plate. The items' shadows still fall on the
            // back plate and the shelf below.
            UniversalAdditionalLightData data = l.GetUniversalAdditionalLightData();
            data.customShadowLayers = true;
            data.shadowRenderingLayers = TidyHero.Environment.LampShadows.RackShadowLayer;
        }

        const string RackLightName = "Raf Işığı";
        /// <summary>Distances (m) tried for the cone's start in front of a canopy bar's lens.</summary>
        static readonly float[] RackLeads = { 0.3f, 0.4f, 0.5f, 0.6f };
        /// <summary>A hung bar sits RackHungLead - 0.3 m in front of the fixture's front edge.</summary>
        const float RackHungLead = 0.6f;
        /// <summary>Lowest LED face of a hung rack bar above the floor (clears the camera even on a 1.8 m capsule), and
        /// how far a raised bar moves out per meter of raise.</summary>
        const float RackBarMinY = 2.6f, RackRaiseOut = 0.3f;
        const float RackMaxAngle = 150f;

        // ---------------- Rack light coverage (cookie) ----------------
        //
        // A rack light is one point source a few dm from the top items and 1.5-2 m from the bottom ones: by inverse square
        // the top-middle item got ~13x the light of the bottom row and ~2x its own neighbours (owner playtest: "the light hits
        // one model"). Every rack light now carries a cookie computed from its fixture: per direction, the light that
        // reaches the items' plane is scaled by distance² / (facing x range falloff), so every slot gets the same direct light,
        // and the cookie fades to black 0.15 m past the outer slots (no spill onto neighbours, floor or wall). The spot is
        // aimed at the middle of that area, wide enough to hold it, with a flat angular falloff (the cookie does the shaping).

        struct RackCover { public Quaternion rot; public float angle, range, intensity; public Texture2D cookie; }
        static readonly Dictionary<string, RackCover> rackCovers = new();
        const string RackCookieDir = GenDir + "/Textures/RackCookies";
        const int RackCookieSize = 256;   // up to ~170° cones: 128 left ~9° texels in the middle
        /// <summary>Direct light every slot gets from its rack light (URP units; sun 2.1). The old bar gave ~5 on the top
        /// middle item and ~0.3 on the bottom row.</summary>
        const float RackLightTarget = 1.15f;   // +15 % (owner: "a bit more light"); 1.25 washed the lab's mint back plates out
        const float RackCoverMargin = 0.03f, RackCoverFade = 0.14f;   // inset from the fixture's outline, soft edge outside it

        /// <summary>Where an item's middle roughly is for a slot point (fixtures.json anchor: 0 bottom, 1 top, 2 back, 3 center).</summary>
        static Vector3 SlotMiddle(Vector3 p, int anchor) => anchor switch
        {
            0 => p + Vector3.up * 0.07f,    // the smallest items (cells, dumbbells) are ~0.13 m tall
            1 => p + Vector3.down * 0.12f,
            2 => p + Vector3.back * 0.03f,
            _ => p,
        };

        /// <summary>Solves the 3x3 system m·x = b (Cramer); false when singular.</summary>
        static bool Solve3(float[,] m, Vector3 b, out Vector3 x)
        {
            float Det(float[,] a) => a[0, 0] * (a[1, 1] * a[2, 2] - a[1, 2] * a[2, 1]) - a[0, 1] * (a[1, 0] * a[2, 2] - a[1, 2] * a[2, 0])
                                   + a[0, 2] * (a[1, 0] * a[2, 1] - a[1, 1] * a[2, 0]);
            float d = Det(m);
            x = Vector3.zero;
            if (Mathf.Abs(d) < 1e-7f) return false;
            for (int c = 0; c < 3; c++)
            {
                var a = (float[,])m.Clone();
                for (int r = 0; r < 3; r++) a[r, c] = b[r];
                x[c] = Det(a) / d;
            }
            return true;
        }

        /// <summary>
        /// The spot aim, angle, range, intensity and cookie that light all of a fixture's slots evenly from `light`
        /// (fixture-local). The items are taken as a plane fitted through the slots' middles (upright racks: z = f(x, y);
        /// trays and floor racks: y = f(x, z)). Cached per fixture model + light position; the cookie is a generated PNG,
        /// rewritten only when its pixels change.
        /// </summary>
        static RackCover RackCoverFor(FixtureInfo info, Vector3 light, bool angleOnly = false)
        {
            string key = $"{info.id}|{light.x:0.000}|{light.y:0.000}|{light.z:0.000}";
            if (!angleOnly && rackCovers.TryGetValue(key, out RackCover cached) && cached.cookie) return cached;

            int n = info.p.Length;
            var pts = new Vector3[n];
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity, mean = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                pts[i] = SlotMiddle(info.p[i], info.anchor);
                lo = Vector3.Min(lo, pts[i]); hi = Vector3.Max(hi, pts[i]); mean += pts[i] / n;
            }
            // Plane through the slot middles: upright fixtures z = a x + b y + c, flat ones y = a x + b z + c.
            // Tall boxes are upright even when their slots are one low row (polearms stand in a floor rack: a flat plane at
            // their feet left their heads unlit).
            bool upright = hi.y - lo.y >= hi.z - lo.z || info.size.y > 3f * info.size.z;
            float spread = upright ? hi.y - lo.y : hi.z - lo.z;
            var m = new float[3, 3];
            Vector3 rhs = Vector3.zero;
            foreach (Vector3 q in pts)
            {
                float s = q.x, t = upright ? q.y : q.z, f = upright ? q.z : q.y;
                float[] row = { s, t, 1f };
                for (int a = 0; a < 3; a++)
                {
                    for (int b = 0; b < 3; b++) m[a, b] += row[a] * row[b];
                    rhs[a] += row[a] * f;
                }
            }
            if (spread < 0.2f || !Solve3(m, rhs, out Vector3 k)) k = new Vector3(0f, 0f, upright ? mean.z : mean.y);   // one row: no tilt
            Vector3 normal = upright ? new Vector3(-k.x, -k.y, 1f).normalized : new Vector3(-k.x, 1f, -k.y).normalized;
            Vector3 p0 = upright ? new Vector3(0f, mean.y, k.y * mean.y + k.z) : new Vector3(0f, k.y * mean.z + k.z, mean.z);
            if (Vector3.Dot(normal, light - p0) < 0f) normal = -normal;
            Vector3 u = Vector3.ProjectOnPlane(Vector3.right, normal).normalized;
            Vector3 v = Vector3.Cross(normal, u).normalized;
            // Lit area: the fixture's whole box seen on that plane (long items - bows, hammers, staffs, blades - reach far
            // past their slot points), a little inside its outline.
            float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            Vector3 box = info.size;
            for (int c = 0; c < 8; c++)
            {
                var q = new Vector3((c & 1) == 0 ? -box.x * 0.5f : box.x * 0.5f, (c & 2) == 0 ? 0f : box.y, (c & 4) == 0 ? -box.z * 0.5f : box.z * 0.5f);
                Vector3 o = Vector3.ProjectOnPlane(q - p0, normal);
                u0 = Mathf.Min(u0, Vector3.Dot(o, u)); u1 = Mathf.Max(u1, Vector3.Dot(o, u));
                v0 = Mathf.Min(v0, Vector3.Dot(o, v)); v1 = Mathf.Max(v1, Vector3.Dot(o, v));
            }
            u0 += RackCoverMargin; u1 -= RackCoverMargin; v0 += RackCoverMargin; v1 -= RackCoverMargin;

            // Aim at the middle of the lit area (with its fade), wide enough to hold all of it.
            Vector3 axis = Vector3.zero;
            float far = 0f;
            var corners = new Vector3[4];
            for (int c = 0; c < 4; c++)
            {
                float cu = (c & 1) == 0 ? u0 - RackCoverFade : u1 + RackCoverFade, cv = (c & 2) == 0 ? v0 - RackCoverFade : v1 + RackCoverFade;
                corners[c] = p0 + u * cu + v * cv;
                axis += (corners[c] - light).normalized;
                far = Mathf.Max(far, Vector3.Distance(corners[c], light));
            }
            axis.Normalize();
            float half = 0f;
            foreach (Vector3 c in corners) half = Mathf.Max(half, Vector3.Angle(axis, c - light));
            float angle = Mathf.Min(170f, 2f * half + 4f);
            float range = Mathf.Max(2.5f, far * 1.6f);
            Quaternion rot = Quaternion.LookRotation(axis, Mathf.Abs(axis.y) > 0.95f ? Vector3.forward : Vector3.up);
            if (angleOnly) return new RackCover { rot = rot, angle = angle, range = range };

            // Per cookie texel: the direction, where it meets the plane, and the gain that evens it out.
            int S = RackCookieSize;
            float tanHalf = Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad);
            var gain = new float[S * S];
            float best = 0f;
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                int i = y * S + x;
                if (x == 0 || y == 0 || x == S - 1 || y == S - 1) continue; // clamped edge texels stay black
                Vector3 dir = (rot * new Vector3(((x + 0.5f) / S * 2f - 1f) * tanHalf, ((y + 0.5f) / S * 2f - 1f) * tanHalf, 1f)).normalized;
                float facing = -Vector3.Dot(dir, normal);
                if (facing <= 0.01f) continue;
                float dist = Vector3.Dot(p0 - light, normal) / -facing;
                if (dist <= 0f) continue;
                Vector3 o = light + dir * dist - p0;
                float hu = Vector3.Dot(o, u), hv = Vector3.Dot(o, v);
                float outU = Mathf.Max(0f, u0 - hu, hu - u1), outV = Mathf.Max(0f, v0 - hv, hv - v1);
                float w = (1f - Mathf.SmoothStep(0f, 1f, outU / RackCoverFade)) * (1f - Mathf.SmoothStep(0f, 1f, outV / RackCoverFade));
                if (w <= 0f) continue;
                // Items show their front and their top: light them by the mean of the two facings.
                float lit = Mathf.Max(0.3f, 0.5f * (facing + Mathf.Max(0f, -dir.y)));
                float r4 = Mathf.Pow(dist / range, 4f);
                float falloff = Mathf.Max(0.05f, (1f - r4) * (1f - r4));    // URP's range window
                float g = dist * dist / (lit * falloff);
                gain[i] = g * w;
                if (w >= 0.999f) best = Mathf.Max(best, g);
            }
            if (best <= 0f) best = 1f;
            var px = new Color32[S * S];
            for (int i = 0; i < px.Length; i++)
            {
                // sRGB PNG: 8 bits keep ~3 % steps down to the dimmest (nearest) directions.
                float lin = Mathf.Clamp01(gain[i] / best);
                byte b = (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(lin) * 255f);
                px[i] = new Color32(b, b, b, b);
            }

            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false, true);
            tex.SetPixels32(px);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            Directory.CreateDirectory(RackCookieDir);
            string id = info.id;
            int suffix = 0;
            foreach (string other in rackCovers.Keys) if (other.StartsWith(info.id + "|")) suffix++;
            string path = $"{RackCookieDir}/{id}{(suffix > 0 ? "_" + suffix : "")}.png";
            if (!File.Exists(path) || !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(path), png))
            {
                File.WriteAllBytes(path, png);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp && (imp.textureType != TextureImporterType.Default || !imp.sRGBTexture || imp.mipmapEnabled || imp.wrapMode != TextureWrapMode.Clamp ||
                        imp.textureCompression != TextureImporterCompression.Uncompressed || imp.alphaSource != TextureImporterAlphaSource.FromInput))
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            var cover = new RackCover
            {
                rot = rot, angle = angle, range = range, intensity = RackLightTarget * best,
                cookie = AssetDatabase.LoadAssetAtPath<Texture2D>(path),
            };
            rackCovers[key] = cover;
            return cover;
        }

        /// <summary>
        /// The fixture's "full" reward light: one small, self-contained LED strip on the front of its header (found by a
        /// ray from the aisle), wired as the DisplayFixture glow. The model's own `glow` parts (rings under balls, rings
        /// around plates, discs behind jars, bars) are painted trim instead: as emissive surfaces around items they read
        /// as light that lights nothing and casts no shadow.
        /// </summary>
        static Renderer StatusLed(Transform fixture, FixtureInfo info)
        {
            float h = info.size.y, frontZ = -info.size.z * 0.5f;
            Physics.SyncTransforms();
            for (float y = h - 0.07f; y > h * 0.5f; y -= 0.06f)
            {
                Vector3 from = fixture.TransformPoint(new Vector3(0f, y, frontZ - 0.6f));
                Vector3 dir = fixture.TransformDirection(Vector3.forward);
                float best = float.MaxValue;
                RaycastHit first = default;
                foreach (RaycastHit hit in Physics.RaycastAll(from, dir, 1f + info.size.z))
                    if (hit.collider.transform.IsChildOf(fixture) && hit.distance < best) { best = hit.distance; first = hit; }
                if (best == float.MaxValue) continue;
                float z = fixture.InverseTransformPoint(first.point).z - 0.007f;
                float w = Mathf.Min(0.5f, info.size.x * 0.3f);
                GameObject led = Box("Durum LED", fixture, new Vector3(0f, y, z), new Vector3(w, 0.045f, 0.012f), GearMaterial("glow"), collider: false, isStatic: false);
                led.transform.localRotation = Quaternion.identity;
                led.transform.localPosition = new Vector3(0f, y, z);
                return NoShadows(led).GetComponent<Renderer>();
            }
            return null;
        }

        static Material TrimMat(HeroId owner)
        {
            string key = "trim:" + owner;
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            Material mat = LitMat($"Fixture_Trim_{owner}", Color.Lerp(HeroInfo.Color(owner), Color.white, 0.4f), 0.4f);
            M.gear[key] = mat;
            return mat;
        }

        /// <summary>The lamps of each open room (the armory's ceiling lamps come with its kit, see ArmoryKit).</summary>
        static void RoomLamps(Room r)
        {
            switch (r.id)
            {
                case "hall": HallLights(r); break;
                case "reception":
                    // Warm walnut-and-cream drum pendants, either side of the arrival axis (the view from the elevator
                    // into the hall stays free).
                    foreach (Vector2 p in new Vector2[] { new(-3.6f, -6.2f), new(3.6f, -6.2f), new(-3.6f, -2.0f), new(3.6f, -2.0f) })
                        HungLamp(r, "lamp_drum", 1.0f, p.x, p.y, PendantIntensity);   // face 3.0 m (was 2.75: hung into the view)
                    break;
                case "training":
                    // Gym dome pendants over the aisle between the two islands, the open strip by the plate trees and the
                    // gym corner.
                    foreach (Vector2 p in new Vector2[] { new(-28.3f, 20.5f), new(-22.3f, 20.5f), new(-15.2f, 19.2f),
                                                          new(-27.6f, 28.2f), new(-21.4f, 28.2f), new(-15.2f, 28.2f) })
                        HungLamp(r, "lamp_dome", 1.05f, p.x, p.y, PendantIntensity);   // face 2.95 m (was 2.7)
                    break;
                case "lab":
                    // Hex panels on rods (face 3.2 m; x0.7 keeps the old pools from the flush 3.82 m panels).
                    // The two over the island aisle sit north of the capsule trays' lamp rail (z 4.61; at z 4.68 the rail ran right
                    // under the hex and a rod went through it): CheckHangingClashes.
                    foreach (Vector2 p in new Vector2[] { new(21.2f, 5.35f), new(27.4f, 5.35f), new(15.2f, 4.4f),   // aisle between the islands
                                                          new(16.2f, 12.6f), new(22.4f, 12.6f), new(28.4f, 12.6f) })
                        HungLamp(r, "lamp_hex", 0.8f, p.x, p.y, LampIntensity * 0.7f);
                    break;
            }
        }

        /// <summary>
        /// The Great Hall has no lamps: it is lit by the sky through the glass dome (one big soft-shadowed spot from
        /// the crown, cool), the sun (main light) through the same glass, and the gold ring LED at the dome base
        /// (twelve unshadowed spots that wash the walls and the edge of the heap).
        /// </summary>
        static void HallLights(Room r)
        {
            Vector3 c = r.Center;
            // Named as LampShadows' key light: it always keeps its shadow (it is the whole heap's shadow).
            Light sky = NewLight(TidyHero.Environment.LampShadows.KeyLightName, r.root, new Vector3(c.x, r.height + 4.4f, c.z), Quaternion.Euler(90f, 0f, 0f),
                                 LightType.Spot, SkyLightColor, SkyIntensity, 22f);
            sky.spotAngle = SkyAngle;
            sky.innerSpotAngle = 60f;
            ShadowedSpot(sky, 2, softHigh: true);   // the only "high" tier light: 2048 px over the whole heap

            const int n = 12;
            const float ringR = 10.45f;
            for (int i = 0; i < n; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / n;
                var p = new Vector3(c.x + Mathf.Cos(a) * ringR, r.height - 0.38f, c.z + Mathf.Sin(a) * ringR);
                // Tilted a little outward, toward the wall it washes.
                Quaternion rot = Quaternion.LookRotation(Vector3.down * 3f + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
                bool south = Mathf.Sin(a) < -0.6f;
                if (south)
                {
                    // The south strip under the soffit never gets the sun patch: the two south ring spots aim into the
                    // hall (down and north) with soft shadows, so the heap right in front of the entrance has shadows too.
                    rot = Quaternion.LookRotation(Vector3.down * 2.2f + Vector3.forward);
                }
                // Its visible fixture: a downlight can hanging under the ring beam, lens glowing in the light's color.
                NoShadows(Cyl("Halka Spot Gövdesi", r.root, p + Vector3.down * 0.17f, 0.36f, 0.18f, M.mullion, collider: false));
                NoShadows(Cyl("Halka Spot", r.root, p + Vector3.down * 0.178f, 0.26f, 0.01f, LampMat("hall"), collider: false));
                p += Vector3.down * 0.18f;
                Light l = NewLight("Halka Işığı", r.root, p, rot, LightType.Spot, LampColors["hall"], south ? SouthRingIntensity : RingIntensity, south ? 14f : 11f);
                l.spotAngle = south ? 84f : 72f;
                l.innerSpotAngle = 30f;
                // Only the two inner ones cast shadows, and always (LampShadows): all four shared a budget of two and swapped
                // their shadows over the heap while the player walked.
                if (south && Mathf.Abs(Mathf.Cos(a)) < 0.4f) ShadowedSpot(l, 1);
            }
        }

        // =====================================================================
        // Pipeline: URP asset shadows, renderer, SSAO (volume override)
        // =====================================================================

        /// <summary>
        /// Shadow settings of the project's URP assets (the "High" level; LampShadows scales them down at runtime in
        /// memory) and Forward+ on the renderers (many small lights per tile).
        /// </summary>
        static void EnsureShadowPipeline()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Contains("PC_")) continue; // the PC asset is the Standalone quality level
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                var so = new SerializedObject(asset);
                so.FindProperty("m_MainLightShadowsSupported").boolValue = true;
                so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
                so.FindProperty("m_AdditionalLightsRenderingMode").intValue = 1;     // per pixel
                so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
                so.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 4096;
                so.FindProperty("m_AdditionalLightsShadowResolutionTierLow").intValue = 256;
                so.FindProperty("m_AdditionalLightsShadowResolutionTierMedium").intValue = 512;
                so.FindProperty("m_AdditionalLightsShadowResolutionTierHigh").intValue = 2048;   // only the hall's sky light
                // 80 m: the longest view inside the tower (past it the sun floods the rooms; LampShadows keeps it on
                // every level). Near cascades stay 2.8 / 8 / 22 m.
                float dist = TidyHero.Environment.LampShadows.SunShadowDistance;
                so.FindProperty("m_ShadowDistance").floatValue = dist;
                so.FindProperty("m_ShadowCascadeCount").intValue = 4;
                so.FindProperty("m_Cascade4Split").vector3Value = new Vector3(2.8f, 8f, 22f) / dist;
                so.FindProperty("m_CascadeBorder").floatValue = 0.1f;
                so.FindProperty("m_ShadowDepthBias").floatValue = 0.6f;
                so.FindProperty("m_ShadowNormalBias").floatValue = 0.35f;
                so.FindProperty("m_SoftShadowsSupported").boolValue = true;
                so.FindProperty("m_SoftShadowQuality").intValue = 2;                 // medium
                so.FindProperty("m_SupportsLightLayers").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Contains("PC_")) continue;
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                var so = new SerializedObject(data);
                so.FindProperty("m_RenderingMode").intValue = 2;                      // Forward+
                so.ApplyModifiedPropertiesWithoutUndo();
                EnsureAmbientOcclusion(data);
                EditorUtility.SetDirty(data);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Contact shading (the renderer's SSAO feature; URP's volume override needs MODERN_SSAO, which this project
        /// doesn't define). Short radius, more samples, and almost no effect on directly lit surfaces: dark contact
        /// under and between items, clean flat lit plates (the old 0.3 m blue-noise AO with 25 % on direct light
        /// left grey smudges on the white back plates of the racks).
        /// </summary>
        static void EnsureAmbientOcclusion(UniversalRendererData data)
        {
            foreach (ScriptableRendererFeature feature in data.rendererFeatures)
            {
                if (!feature || feature.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                var so = new SerializedObject(feature);
                void F(string n, float v) { SerializedProperty p = so.FindProperty("m_Settings." + n); if (p != null) p.floatValue = v; else Debug.LogWarning($"[TidyHero] SSAO setting {n} not found"); }
                void I(string n, int v) { SerializedProperty p = so.FindProperty("m_Settings." + n); if (p == null) { Debug.LogWarning($"[TidyHero] SSAO setting {n} not found"); return; } if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = v; else p.intValue = v; }
                void B(string n, bool v) { SerializedProperty p = so.FindProperty("m_Settings." + n); if (p != null) p.boolValue = v; else Debug.LogWarning($"[TidyHero] SSAO setting {n} not found"); }
                I("AOMethod", 1);          // interleaved gradient: even grain, no blotches after the blur
                B("Downsample", false);
                B("AfterOpaque", false);
                I("Source", 1);            // depth normals
                I("NormalSamples", 1);
                F("Intensity", 0.9f);
                F("DirectLightingStrength", 0.08f);
                F("Radius", 0.16f);
                I("Samples", 0);           // high (12)
                I("BlurQuality", 0);       // bilateral
                F("Falloff", 28f);
                so.ApplyModifiedPropertiesWithoutUndo();
                feature.SetActive(true);
                EditorUtility.SetDirty(feature);
            }
        }
    }
}