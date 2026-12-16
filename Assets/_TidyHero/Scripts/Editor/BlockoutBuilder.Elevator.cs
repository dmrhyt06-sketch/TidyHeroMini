using TidyHero.Intro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Elevator ride extras: the landing doors that pass by on the tower side of the shaft (a recycled
    /// pool driven by <see cref="ElevatorLandings"/>) and the decorative floor button panel in the cab.
    /// </summary>
    public static partial class BlockoutBuilder
    {
        const float LandingHeight = 4f;     // floor-to-floor of the passing landings
        const int LandingPool = 6;          // units recycled around the cab (covers everything seen through the glass)
        // Wall face, just in front of the tower facade (z -9.2). The cab's round platform and top cap reach
        // z -9.17 in a 0.6 m strip at x = 0, so they graze the door and sign while passing (out of sight
        // from inside the cab: under the floor / above the glass).
        const float LandingFaceZ = -9.215f;
        const float LandingWidth = 14f;     // the tower wing behind the shaft spans x -7..7

        // Door color variants (background value: a little calmer than the hero colors). Variants 1 and 3
        // have lit portholes (a glimpse of the corridor behind).
        static readonly (string id, string fill, string shade, string light, bool window)[] LandingDoors =
        {
            ("Teal", "4E9C98", "357571", "7DC0BB", false),
            ("Coral", "D07560", "A2523F", "EBA08C", true),
            ("Mustard", "D3A645", "A57D2C", "EBCB78", false),
            ("Periwinkle", "6F7FC2", "505E99", "9AA8DD", true),
        };

        static Font comicTextFont;
        static Material comicTextMat;

        /// <summary>Depth-tested 3D text in the comic font (Bangers), see TidyHero/WorldText.</summary>
        static TextMesh ComicText(string name, Transform parent, Vector3 localPos, string text, float height, Color color,
                                  TextAnchor anchor = TextAnchor.MiddleCenter, int order = 1)
        {
            if (!comicTextFont)
            {
                comicTextFont = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Fonts/Bangers-Regular.ttf");
                comicTextMat = Mat("Comic_World_Text", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/WorldText.shader"));
                comicTextMat.mainTexture = comicTextFont.material.mainTexture;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = comicTextFont;
            tm.fontSize = 128;
            tm.characterSize = height / 9f;   // ~cap height in meters for Bangers at fontSize 128
            tm.anchor = anchor;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.text = text;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = comicTextMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sortingOrder = order;   // block shadows (0) always draw under their text (1)
            return tm;
        }

        /// <summary>Flat disc facing -z (a cylinder turned on its side), no collider.</summary>
        static GameObject Disc(string name, Transform parent, Vector3 center, float diameter, float thickness, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(diameter, thickness * 0.5f, diameter);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // =====================================================================
        // Landings
        // =====================================================================

        static ElevatorLandings BuildLandings(Transform arch, float topY)
        {
            Texture2D wallTex = SurfaceTexture("Landing_Wall", 2048, 1024, 8f, 4f, LandingWallPixel);
            Material wall = LitMat("Landing_Wall", Color.white, 0.25f);
            wall.SetTexture("_BaseMap", wallTex);
            wall.SetTextureScale("_BaseMap", new Vector2(1f / 8f, 1f / 4f));
            wall.SetTextureOffset("_BaseMap", Vector2.zero);

            var doors = new Material[LandingDoors.Length];
            for (int i = 0; i < doors.Length; i++)
            {
                var d = LandingDoors[i];
                Color fill = Hex(d.fill), shade = Hex(d.shade), light = Hex(d.light);
                bool window = d.window;
                Texture2D tex = SurfaceTexture($"Landing_Door_{d.id}", 1024, 1280, 2f, 2.5f,
                    (u, v, px) => LandingDoorPixel(u, v, px, fill, shade, light, window));
                doors[i] = LitMat($"Landing_Door_{d.id}", Color.white, 0.3f);
                doors[i].SetTexture("_BaseMap", tex);
                doors[i].SetTextureScale("_BaseMap", Vector2.one);
                doors[i].SetTextureOffset("_BaseMap", Vector2.zero);
            }

            Material discInk = LitMat("Landing_Plate_Ink", Hex("2A2140"), 0.2f);
            Material discFill = LitMat("Landing_Plate", Hex("F3E4C2"), 0.3f);
            Material signInk = discInk;
            Material signFill = LitMat("Landing_Sign", Hex("2F8F8C"), 0.3f);
            Color numberInk = Hex("33295A"), numberShadow = Hex("E59A3A"), signText = Hex("F6EBCF");

            Transform root = Child(arch, "Asansör Katları");
            var unitData = new ElevatorLandings.Unit[LandingPool];
            for (int k = 0; k < LandingPool; k++)
            {
                Transform u = Child(root, $"Kat {k}");
                u.position = new Vector3(0f, topY - LandingHeight * (k + 1), LandingFaceZ);
                Vector3 origin = u.position;

                // Shifted down 3 mm (still one full storey, so the stacked units stay gap-free and the texture lines up):
                // at rest the floor-87 unit's top face sat at y 0 under the top floor's steel sill ("Eşik") = z-fight.
                GameObject w = Box("Duvar", u, new Vector3(0f, LandingHeight * 0.5f - 0.003f, 0.02f),new Vector3(LandingWidth, LandingHeight, 0.04f), wall, collider: false, isStatic: false);
                ApplyBoxUv(w, (p, n) => new Vector2(p.x - origin.x, p.y - origin.y));
                GameObject door = Box("Kapı", u, new Vector3(0f, 1.25f, -0.004f), new Vector3(2f, 2.5f, 0.008f), doors[0], collider: false, isStatic: false);
                ApplyBoxUv(door, (p, n) => new Vector2((p.x - origin.x + 1f) / 2f, (p.y - origin.y) / 2.5f));

                // Floor number on a round plate left of the door (the button panel covers the right side).
                var plate = new Vector3(-1.62f, 1.42f, 0f);
                Disc("Plaka Çerçeve", u, plate + new Vector3(0f, 0f, -0.004f), 0.9f, 0.008f, discInk);
                Disc("Plaka", u, plate + new Vector3(0f, 0f, -0.009f), 0.8f, 0.006f, discFill);
                var numbers = new System.Collections.Generic.List<TextMesh>
                {
                    ComicText("Kat No Gölge", u, plate + new Vector3(0.028f, -0.03f, -0.0135f), "88", 0.42f, numberShadow, order: 0),
                    ComicText("Kat No", u, plate + new Vector3(0f, 0f, -0.0155f), "88", 0.42f, numberInk),
                };
                // Painted on both door leaves too (like real hoistway doors), so the floor level with the cab
                // always shows its number straight ahead, clear of the cab's center door post.
                foreach (float lx in new[] { -0.42f, 0.42f })
                {
                    numbers.Add(ComicText("Kapı No Gölge", u, new Vector3(lx + 0.022f, 1.2f - 0.024f, -0.0095f), "88", 0.34f, Hex("2A2140"), order: 0));
                    numbers.Add(ComicText("Kapı No", u, new Vector3(lx, 1.2f, -0.0115f), "88", 0.34f, Hex("F6EBCF")));
                }

                // Level sign above the door (only on named floors).
                Transform sign = Child(u, "Tabela");
                Box("Tabela Çerçeve", sign, new Vector3(0f, 2.78f, -0.004f), new Vector3(1.96f, 0.38f, 0.008f), signInk, collider: false, isStatic: false);
                Box("Tabela", sign, new Vector3(0f, 2.78f, -0.009f), new Vector3(1.88f, 0.3f, 0.006f), signFill, collider: false, isStatic: false);
                TextMesh label = ComicText("Tabela Yazı", sign, new Vector3(0f, 2.78f, -0.0135f), "LOBBY", 0.17f, signText);

                foreach (Renderer r in u.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.lightProbeUsage = LightProbeUsage.Off;
                }
                unitData[k] = new ElevatorLandings.Unit
                {
                    root = u, numbers = numbers.ToArray(), label = label, sign = sign.gameObject,
                    door = door.GetComponent<Renderer>(),
                };
            }

            var landings = root.gameObject.AddComponent<ElevatorLandings>();
            landings.Configure(unitData, doors, LandingHeight, 88, topY);
            landings.Show(88, topY);   // save the scene in the resting state (floors 86, 87 under the top floor)
            EditorUtility.SetDirty(landings);
            return landings;
        }

        // Landing wall: the tower's service face behind the shaft, one 4 m floor per tile row. The slab
        // edge of the floor above sits at the top of each tile (v 3.72..4), so every landing's floor
        // edge lines up with the cab floor when the floor numbers match.
        static readonly WallStyle LandingWallStyle = new()
        {
            id = "landing", fill = Hex("A39DBB"), light = Hex("C3BED6"), shade = Hex("7A7398"),
            bands = new[] { (0.98f, 1.06f, Hex("5FA3A0")), (1.1f, 1.125f, Hex("DDB04A")) },
        };

        static Color LandingWallPixel(float u, float v, float px)
        {
            const float SlabBottom = 3.72f;
            if (v < SlabBottom - 0.01f) return WallPixel(u, v, px, LandingWallStyle);

            // Slab edge: plum concrete band with a gold nosing, dotted shade underneath, inked edges.
            Color c = Hex("5E4E80");
            float lv = v - SlabBottom;
            c = Mix(c, Hex("47396A"), Dots(u, v, DotStep(8f, 0.024f), Mathf.Clamp01(1f - lv / 0.18f) * 0.55f, px));
            c = Mix(c, Hex("DDB04A"), Cov(Mathf.Abs(v - 3.965f), 0.016f, px));
            c = Mix(c, Hex("F2D58A"), Cov(Mathf.Abs(v - 3.976f), 0.003f, px) * 0.8f);
            c = Mix(c, Ink, Speckle(u, v, 8f / 160f, 0.08f, 0.004f, px, 91) * 0.6f);
            float edge = Mathf.Min(Mathf.Abs(v - SlabBottom), Mathf.Abs(v - 3.948f));
            c = Mix(c, Ink, Cov(edge, 0.006f * Wobble(u, 8f, 2f, 3, 92), px) * 0.92f);
            c = Mix(c, Ink, Cov(Mathf.Abs(4f - v), 0.004f, px) * 0.9f);
            // Expansion joints every 2 m.
            c = Mix(c, Ink, Cov(GridDist(u, 2f), 0.004f, px) * 0.8f);
            c.a = 1f;
            return c;
        }

        /// <summary>Landing door, 2 m x 2.5 m: steel frame and header, two colored leaves, kick plates, optional lit portholes.</summary>
        static Color LandingDoorPixel(float u, float v, float px, Color fill, Color shade, Color light, bool window)
        {
            const float Half = 0.8f, Top = 2.3f;
            Color steel = Hex("B9B4CE"), steelShade = Hex("8E88AA"), steelLight = Hex("DCD8EA");
            float x = u - 1f, ax = Mathf.Abs(x);
            Color c;

            if (ax > Half || v > Top)
            {
                // Frame: lit inner edge, dotted shade toward the outside, inked outline.
                c = steel;
                float inner = Mathf.Min(ax > Half ? ax - Half : 9f, v > Top ? v - Top : 9f);
                c = Mix(c, steelShade, Dots(u, v, DotStep(2f, 0.022f), Mathf.Clamp01((inner - 0.08f) / 0.12f) * 0.45f, px));
                c = Mix(c, steelLight, Cov(Mathf.Abs(inner - 0.02f), 0.006f, px) * 0.9f);
                // Header: a little arrow lamp (up = this cab only goes up) in the middle.
                if (v > Top + 0.04f && v < 2.46f && ax < 0.2f)
                {
                    float ty = (v - (Top + 0.05f)) / 0.12f;        // 0..1 bottom to top of the triangle
                    float tri = ty >= 0f && ty <= 1f ? 0.11f * (1f - ty) - ax : -1f;
                    c = Mix(c, Hex("3A3460"), Cov(Mathf.Abs(ax), 0.19f, px) * Cov(Mathf.Abs(v - 2.37f), 0.075f, px));
                    c = Mix(c, Hex("F2C64E"), Mathf.Clamp01(tri / px + 0.5f));
                }
                float outer = Mathf.Min(Mathf.Min(u, 2f - u), 2.5f - v);
                c = Mix(c, Ink, Cov(outer, 0.009f, px) * 0.95f);
                c = Mix(c, Ink, Cov(inner, 0.007f, px) * 0.95f);
                c.a = 1f;
                return c;
            }

            // Leaf (lu = distance from the seam).
            float lu = ax;
            c = fill;
            float seamShade = Mathf.Clamp01(1f - lu / 0.18f);
            float floorShade = Mathf.Clamp01(1f - v / 0.9f);
            float topShade = Mathf.Clamp01((v - 2.05f) / 0.25f);
            float amount = Mathf.Max(Mathf.Max(seamShade * seamShade * 0.5f, floorShade * floorShade * 0.5f), topShade * 0.35f);
            c = Mix(c, shade, Dots(u, v, DotStep(2f, 0.024f), amount, px));
            // Hatching in the lower outer corners.
            float hk = Mathf.Clamp01(1f - Mathf.Sqrt((Half - lu) * (Half - lu) + v * v) / 0.7f);
            c = Mix(c, shade, Hatch(u, v, 2f, 60, 16, 0.8f, 0.004f, px, 93) * Mathf.Clamp01(hk * 2f));
            // Highlight stripe near the outer edge, kick plate at the bottom.
            c = Mix(c, light, Cov(Mathf.Abs(lu - (Half - 0.09f)), 0.012f, px) * 0.9f);
            if (v < 0.18f)
            {
                c = Mix(steel, steelShade, Dots(u, v, DotStep(2f, 0.02f), 0.3f, px));
                c = Mix(c, Ink, Cov(Mathf.Abs(v - 0.18f), 0.005f, px) * 0.9f);
            }
            if (window)
            {
                // Porthole on each leaf: warm corridor light, a floor line, a white glint, ink ring.
                float cx = lu - 0.42f, cy = v - 1.92f;
                float r = Mathf.Sqrt(cx * cx + cy * cy);
                if (r < 0.15f)
                {
                    Color glow = Mix(Hex("F6D98A"), Hex("E7A957"), Mathf.Clamp01((0.06f - cy) / 0.2f));
                    glow = Mix(glow, Hex("C98447"), Cov(Mathf.Abs(cy + 0.05f), 0.004f, px) * 0.7f);
                    float g = Mathf.Abs((cx * (x < 0 ? -1f : 1f) + cy) * 0.7071f - 0.04f);
                    c = Mix(glow, Color.white, Cov(g, 0.012f, px) * Cov(r, 0.12f, px) * 0.8f);
                }
                c = Mix(c, steelLight, Cov(Mathf.Abs(r - 0.165f), 0.014f, px));
                c = Mix(c, Ink, Cov(Mathf.Abs(r - 0.15f), 0.006f, px) * 0.95f);
                c = Mix(c, Ink, Cov(Mathf.Abs(r - 0.18f), 0.005f, px) * 0.9f);
            }
            c = Mix(c, Ink, Speckle(u, v, 2f / 50f, 0.05f, 0.004f, px, 94) * 0.6f);
            // Seam and the opening's edges.
            c = Mix(c, Ink, Cov(lu, 0.007f, px) * 0.95f);
            c = Mix(c, Ink, Cov(Mathf.Min(Half - lu, Top - v), 0.007f, px) * 0.95f);
            c.a = 1f;
            return c;
        }

        // =====================================================================
        // Top-floor landing doors (hoistway doors in the reception wall)
        // =====================================================================

        const float TopDoorZ = -9.0f;        // middle of the reception's elevator wall (skins -9.1..-8.9)
        const float TopDoorHalf = 0.8f;      // the wall opening is x -0.8..0.8, 2.2 m high
        const float TopDoorThick = 0.03f;    // leaf thickness; the jamb liners leave a 4 cm slot for it

        /// <summary>
        /// The top floor's own landing doors: two flat walnut leaves in the reception wall's opening, coupled to
        /// the cab doors by <see cref="ElevatorIntroSequence"/> (they slide 0.84 m into the wall, out of sight).
        /// Steel jamb/head liners with a slot for the leaves, "88" painted on the cab side like the passing
        /// landings, an "88" plate above the door on the portal's reception face. No colliders (the player is
        /// locked in the cab while they are shut).
        /// </summary>
        static (Transform left, Transform right) BuildLandingDoors(Transform shaft, Material steel)
        {
            // Reception walnut variant of the passing landing doors (same pixel function, no portholes).
            Color fill = Hex("B57A52"), shade = Hex("8A5636"), light = Hex("DDA57A");
            Texture2D tex = SurfaceTexture("Landing_Door_Top", 1024, 1280, 2f, 2.5f,
                (u, v, px) => LandingDoorPixel(u, v, px, fill, shade, light, false));
            Material leafMat = LitMat("Landing_Door_Top", Color.white, 0.3f);
            leafMat.SetTexture("_BaseMap", tex);
            leafMat.SetTextureScale("_BaseMap", Vector2.one);
            leafMat.SetTextureOffset("_BaseMap", Vector2.zero);

            Transform root = Child(shaft, "Kat Kapısı");
            root.position = new Vector3(0f, 0f, TopDoorZ);

            // Jamb and head liners (steel), split front/back so the leaves run in a slot between them. They reach
            // 1.5 cm into the wall/portal and stop short of the wall's back face and the portal's front face (no
            // coplanar faces).
            // Local z (root at the wall middle): back -9.095, slot -9.02..-8.98, front -8.875.
            const float back = -0.095f, slot0 = -0.02f, slot1 = 0.02f, front = 0.125f;
            foreach (float s in new[] { -1f, 1f })
            {
                float x0 = s * (TopDoorHalf - 0.03f), x1 = s * (TopDoorHalf + 0.015f);
                MinMax("Kapı Pervazı", root, new Vector3(Mathf.Min(x0, x1), 0f, back), new Vector3(Mathf.Max(x0, x1), 2.2f, slot0), steel);
                MinMax("Kapı Pervazı", root, new Vector3(Mathf.Min(x0, x1), 0f, slot1), new Vector3(Mathf.Max(x0, x1), 2.2f, front), steel);
            }
            MinMax("Kapı Başlığı", root, new Vector3(-TopDoorHalf, 2.17f, back), new Vector3(TopDoorHalf, 2.215f, slot0), steel);
            MinMax("Kapı Başlığı", root, new Vector3(-TopDoorHalf, 2.17f, slot1), new Vector3(TopDoorHalf, 2.215f, front), steel);
            foreach (Transform t in root) DestroyCollider(t.gameObject);

            Transform Leaf(string name, float side)
            {
                // Unscaled pivot (the texts must not inherit the box's scale); the box overlaps 2 cm into the jamb
                // when shut, runs from 5 mm over the sill up into the lintel (hidden), and fits the slot.
                Transform pivot = Child(root, name);
                GameObject box = Box("Kanat", pivot, new Vector3(side * 0.41f, 1.1275f, 0f), new Vector3(0.82f, 2.245f, TopDoorThick), leafMat, collider: false, isStatic: false);
                ApplyBoxUv(box, (p, n) => new Vector2((p.x + 1f) / 2f, p.y / 2.5f));   // the 2 x 2.5 m door texture, seam at x 0
                // Floor number painted on the cab side, like the passing landings (slides into the wall with the leaf).
                float lx = side * 0.42f, z = -TopDoorThick * 0.5f;
                ComicText("Kapı No Gölge", pivot, new Vector3(lx + 0.022f, 1.2f - 0.024f, z - 0.0015f), "88", 0.34f, Hex("2A2140"), order: 0);
                ComicText("Kapı No", pivot, new Vector3(lx, 1.2f, z - 0.0035f), "88", 0.34f, Hex("F6EBCF"));
                foreach (Renderer r in pivot.GetComponentsInChildren<Renderer>())
                {
                    r.lightProbeUsage = LightProbeUsage.Off;
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
                }
                return pivot;
            }
            Transform left = Leaf("Kat Kapısı Sol", -1f);
            Transform right = Leaf("Kat Kapısı Sağ", 1f);

            // "88" plate above the door on the portal's dark inner panel (front face z -8.87), facing the reception.
            Material plateInk = LitMat("Landing_Plate_Ink", Hex("2A2140"), 0.2f);
            Material plateFill = LitMat("Landing_Plate", Hex("F3E4C2"), 0.3f);
            Transform sign = Child(root, "Kat Tabelası");
            sign.SetPositionAndRotation(new Vector3(0f, 2.44f, -8.869f), Quaternion.Euler(0f, 180f, 0f));
            Box("Tabela Çerçeve", sign, new Vector3(0f, 0f, -0.004f), new Vector3(0.5f, 0.3f, 0.008f), plateInk, collider: false);
            Box("Tabela", sign, new Vector3(0f, 0f, -0.009f), new Vector3(0.44f, 0.24f, 0.006f), plateFill, collider: false);
            ComicText("Tabela No Gölge", sign, new Vector3(0.018f, -0.02f, -0.0135f), "88", 0.19f, Hex("E59A3A"), order: 0);
            ComicText("Tabela No", sign, new Vector3(0f, 0f, -0.0155f), "88", 0.19f, Hex("33295A"));
            foreach (Renderer r in sign.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;

            return (left, right);
        }

        static void DestroyCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c) Object.DestroyImmediate(c);
        }

        // =====================================================================
        // Cab button panel (decoration only: no colliders, nothing to aim at)
        // =====================================================================

        struct ButtonPanel
        {
            public TextMesh display;
            public Renderer topButton;
            public Material lit, unlit;
        }

        static ButtonPanel BuildButtonPanel(Transform cab)
        {
            Material plate = LitMat("Elevator_ButtonPlate", Hex("5A5F8E"), 0.4f, 0.2f);
            Material ink = LitMat("Landing_Plate_Ink", Hex("2A2140"), 0.2f);
            Material button = LitMat("Elevator_Button", Hex("ECE2C8"), 0.45f);
            Material alarm = LitMat("Elevator_Button_Alarm", Hex("D45A42"), 0.45f);
            Material screen = LitMat("Elevator_Panel_Screen", Hex("2C4660"), 0.6f);
            Material lit = Mat("Elevator_Button_Lit", Shader.Find("Universal Render Pipeline/Lit"));
            lit.SetColor("_BaseColor", Hex("F6D27A"));
            lit.SetFloat("_Smoothness", 0.5f);
            lit.EnableKeyword("_EMISSION");
            lit.SetColor("_EmissionColor", Hex("F2B64A") * 1.2f);
            lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            // On the glass right of the door opening (34 deg off the cab's +x axis), above the handrail,
            // facing the cab center. Local frame: front = -z (toward the player), like every other model.
            const float angle = 34f * Mathf.Deg2Rad, radius = 1.12f;
            var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Transform p = Child(cab, "Kat Paneli");
            p.localPosition = dir * radius;
            p.localRotation = Quaternion.LookRotation(dir, Vector3.up);

            Box("Panel Çerçeve", p, new Vector3(0f, 1.46f, 0.004f), new Vector3(0.33f, 0.86f, 0.02f), ink, collider: false, isStatic: false);
            Box("Panel", p, new Vector3(0f, 1.46f, -0.004f), new Vector3(0.3f, 0.83f, 0.012f), plate, collider: false, isStatic: false);
            Box("Ekran", p, new Vector3(0f, 1.79f, -0.011f), new Vector3(0.2f, 0.1f, 0.004f), screen, collider: false, isStatic: false);
            TextMesh display = ComicText("Ekran Yazı", p, new Vector3(0f, 1.79f, -0.0135f), "88", 0.06f, Hex("F6C35A"));

            Color labelInk = Hex("33295A");
            Renderer top = null;
            void Button(string text, float x, float y, float d, Material m, Color textColor)
            {
                Disc("Düğme Çerçeve", p, new Vector3(x, y, -0.012f), d + 0.014f, 0.006f, ink);
                GameObject b = Disc("Düğme " + text, p, new Vector3(x, y, -0.017f), d, 0.008f, m);
                ComicText("Düğme Yazı", p, new Vector3(x, y, -0.0215f), text, d * 0.42f, textColor);
                if (text == "88") top = b.GetComponent<Renderer>();
            }

            Button("88", 0f, 1.67f, 0.075f, lit, labelInk);
            string[,] rows =
            {
                { "85", "86", "87" },
                { "70", "75", "80" },
                { "40", "50", "60" },
                { "10", "20", "30" },
                { "L", "2", "5" },
            };
            for (int r = 0; r < rows.GetLength(0); r++)
                for (int c = 0; c < 3; c++)
                    Button(rows[r, c], (c - 1) * 0.085f, 1.57f - r * 0.085f, 0.058f, button, labelInk);
            // Door open / door close / alarm (our own symbols).
            Button("<|>", -0.085f, 1.12f, 0.058f, button, labelInk);
            Button(">|<", 0f, 1.12f, 0.058f, button, labelInk);
            Button("!", 0.085f, 1.12f, 0.058f, alarm, Hex("FFF1D6"));

            foreach (Renderer r in p.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
            }
            return new ButtonPanel { display = display, topButton = top, lit = lit, unlit = button };
        }
    }
}
