using System.Collections;
using System.Collections.Generic;
using System.IO;
using TidyHero.Environment;
using TidyHero.Feedback;
using TidyHero.Intro;
using TidyHero.Player;
using TidyHero.Tidy;
using TidyHero.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Generates the whole top-floor blockout scene from code:
    /// architecture, rooms, furniture, items + slots, elevator intro, lighting, sky and city.
    /// Menu: TidyHero > Build Blockout Scene. Safe to re-run; it rebuilds Main.unity from scratch.
    /// </summary>
    public static partial class BlockoutBuilder
    {
        const string Root = "Assets/_TidyHero";
        const string GenDir = Root + "/Generated";
        const string MatDir = GenDir + "/Materials";
        const string MeshDir = GenDir + "/Meshes";
        const string ItemDir = Root + "/Data/Items";
        const string SceneDir = Root + "/Scenes";
        const string ScenePath = SceneDir + "/Main.unity";
        const string SkyShaderPath = Root + "/Shaders/CozySky.shader";

        const float RoomHeight = 4f;
        const float HallHeight = 8f;
        const float WallThickness = 0.2f;
        const float DoorHeight = 2.6f;

        enum Shape { Box, Sphere, Cylinder, Capsule, Model }

        class ItemSpec
        {
            public readonly string id, name;
            public readonly HeroId hero;
            public readonly Shape shape;
            public readonly Vector3 size; // Box: xyz. Sphere: d. Cylinder/Capsule: (diameter, height, diameter). Model: bounds size
            public readonly Bounds local; // item-space bounds; primitives are centered on the pivot, models sit on it (bottom-center)
            public readonly Mesh[] meshes;          // model items: one mesh per material part
            public readonly Material[] materials;
            public readonly TidyItemDefinition catalogDef; // set for generated catalog items

            public ItemSpec(string id, string name, HeroId hero, Shape shape, Vector3 size)
            {
                this.id = id; this.name = name; this.hero = hero; this.shape = shape; this.size = size;
                local = new Bounds(Vector3.zero, size);
            }

            /// <summary>A hand-made OpenSCAD item model: Models/Items/&lt;id&gt;__&lt;part&gt;.stl</summary>
            public ItemSpec(string id, string name, HeroId hero)
            {
                this.id = id; this.name = name; this.hero = hero; shape = Shape.Model;
                var ms = new List<Mesh>();
                var mats = new List<Material>();
                foreach (var (part, mesh) in ItemMeshes(id)) { ms.Add(mesh); mats.Add(PartMaterial(part)); }
                meshes = ms.ToArray();
                materials = mats.ToArray();
                local = MeshBounds(meshes);
                if (meshes.Length == 0) Debug.LogError($"[TidyHero] Missing item model '{id}' in {ItemModelDir}");
                size = local.size;
            }

            /// <summary>A model item from ready-made meshes (one per material part), sitting on its pivot.</summary>
            public ItemSpec(string id, string name, HeroId hero, Mesh[] meshes, Material[] materials)
            {
                this.id = id; this.name = name; this.hero = hero; shape = Shape.Model;
                this.meshes = meshes; this.materials = materials;
                local = MeshBounds(meshes);
                size = local.size;
            }

            /// <summary>A generated catalog item.</summary>
            public ItemSpec(TidyItemDefinition def)
            {
                id = def.itemId; name = def.displayName; hero = def.owner; shape = Shape.Model;
                meshes = def.meshes; materials = def.materials; local = def.bounds; size = local.size;
                catalogDef = def;
            }
        }

        static Bounds MeshBounds(IList<Mesh> meshes)
        {
            if (meshes.Count == 0) return new Bounds(Vector3.up * 0.1f, Vector3.one * 0.2f);
            Bounds b = meshes[0].bounds;
            for (int i = 1; i < meshes.Count; i++) b.Encapsulate(meshes[i].bounds);
            return b;
        }

        const string ItemModelDir = Root + "/Models/Items";

        static Dictionary<string, Mesh> ItemMeshes(string id)
        {
            var result = new Dictionary<string, Mesh>();
            if (!Directory.Exists(ItemModelDir)) return result;
            foreach (string file in Directory.GetFiles(ItemModelDir, id + "__*.stl"))
            {
                string path = file.Replace('\\', '/');
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh) result[Path.GetFileNameWithoutExtension(path).Substring(id.Length + 2)] = mesh;
            }
            return result;
        }

        class Room
        {
            public string id, name;
            public float xMin, xMax, zMin, zMax, height;
            public Transform root, furniture, slots;
            public readonly List<(ItemSpec spec, TidyItemDefinition def)> items = new();
            public float Width => xMax - xMin;
            public float Depth => zMax - zMin;
            public Vector3 Center => new((xMin + xMax) * 0.5f, 0f, (zMin + zMax) * 0.5f);
        }

        class Mats
        {
            public Material floorWood, floorStone, floorRubber, floorCarpetBlue, floorCarpetBeige, floorTile, floorWarm;
            public Material floorLab, floorReception, archWall, archAccent; // textured, world-UV surfaces (BlockoutBuilder.Surfaces.cs)
            // Room identity: textured walls (archWall = neutral for closed rooms), ceiling fields, display-fixture bodies.
            public readonly Dictionary<string, Material> roomWall = new(), roomCeiling = new(), fixtureBody = new();
            public Material domeGlass, roundGlass;
            public Material wall, accentWall, ceiling, wood, lightWood, fabric, fabricTeal, metal, mullion;
            public Material plant, pot, white, elevatorMetal, elevatorPanel, rug, screen, lamp;
            public Material glass, ghost, particles, sky;
            public Material[] facades;
            public Material roof, road, treeTrunk, treeCanopy, traffic, glow, bird, suit, skin;
            public Material led, ledCyan, ledWarm, ceilingWood, displayGlass, gallery, holo, holoBeam, hatch;
            public Material rainGlass, rainDome; // rain overlays on exterior glass (RainGlass.shader, RainOnGlass)
            public readonly Dictionary<HeroId, Material> hero = new();
            public readonly Dictionary<string, Material> gear = new(); // hero-gear part materials, made on demand
        }

        static Mats M;
        static Transform itemsRoot;
        static List<Vector3> incidentSpots = new();
        static List<Bounds> cityBoxes = new(); // every city building mass (the sky creature flies around them)
        static readonly List<(Vector2 a, Vector2 b, float height)> glassSegments = new();
        static readonly List<Renderer> rainSurfaces = new();
        static Light sunLight;

        // =====================================================================
        // Entry points
        // =====================================================================

        [MenuItem("TidyHero/Build Audio Mixer")]
        public static void BuildAudioMixer()
        {
            System.IO.Directory.CreateDirectory("Assets/_TidyHero/Resources/Audio");
            AssetDatabase.Refresh();
            MixerMaker.Ensure("Assets/_TidyHero/Resources/Audio/" + "TidyHeroMixer.mixer");
        }

        [MenuItem("TidyHero/Build Blockout Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        /// <summary>For command line: -executeMethod TidyHero.EditorTools.BlockoutBuilder.BuildBatch</summary>
        public static void BuildBatch() => Build();

        static void Build()
        {
            foreach (string dir in new[] { MatDir, MeshDir, ItemDir, SceneDir }) EnsureFolder(dir);
            BuildAudioMixer(); // course build: Music / SFX / Ambience groups (Resources/Audio/TidyHeroMixer.mixer)
            CityTextures.GenerateAll();
            M = CreateMaterials();
            BeginSurfaceMeshes();
            glassSegments.Clear();
            rainSurfaces.Clear();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Transform env = new GameObject("Environment").transform;
            BuildLighting(env);
            BuildCity(env);

            Transform arch = new GameObject("Architecture").transform;
            BuildArchitecture(arch);

            itemsRoot = new GameObject("Items").transform;
            usedItemIds.Clear();
            fixturesPlaced = 0;
            EnsureFolder(CatalogDefDir);
            BuildCatalog();
            fixtureInfo = LoadFixtures();
            List<RoomZone> zones = BuildRooms(new GameObject("Rooms").transform);
            CloseDoorways(arch);
            RoomNameSigns(arch);   // room names on the outside of the doors (BlockoutBuilder.Signs.cs)
            // BuildBlastDoor(arch); // Course build: the armory - training doorway is closed (CloseDoorways), no blast door.
            DeleteUnusedItemDefinitions();

            var elevator = BuildElevator(arch);
            var (controller, interactor) = BuildPlayer(elevator.playerStart);
            BuildSystems(zones, controller, interactor, elevator);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();

            int slots = 0;
            foreach (RoomZone z in zones) slots += z.GetComponentsInChildren<PlacementSlot>().Length;
            Debug.Log($"[TidyHero] Blockout built: {zones.Count} rooms, {fixturesPlaced} display fixtures, {slots} exact slots -> {ScenePath}");
        }

        // =====================================================================
        // Materials
        // =====================================================================

        static Mats CreateMaterials()
        {
            var m = new Mats
            {
                // Comic hero-tower palette (Saturday-morning cartoon look): flat, mid-value colors; dark
                // surfaces are hue-shifted (plum, navy, teal) instead of grey/black, black is only ink.
                // One shared lavender-grey neutral family + one identity color per room (its HUD card).
                floorWood = LitMat("Floor_Wood", Hex("575372"), 0.55f),                 // hall: slate-violet stone slabs
                floorReception = LitMat("Floor_Reception", Hex("C7AA7C"), 0.5f),        // reception: cream stone slabs
                floorStone = LitMat("Floor_Stone", Hex("5A6E9A"), 0.45f),               // armory: steel plates
                floorRubber = LitMat("Floor_Rubber", Hex("7C4C4A"), 0.22f),             // training: brick-red rubber mat
                floorCarpetBlue = LitMat("Floor_CarpetBlue", Hex("3E5288"), 0.05f),
                floorCarpetBeige = LitMat("Floor_CarpetBeige", Hex("4E4A68"), 0.5f),    // lounge (closed)
                floorTile = LitMat("Floor_Tile", Hex("D9D6E4"), 0.5f),
                floorWarm = LitMat("Floor_Warm", Hex("8A5A3C"), 0.4f),                  // walnut boards
                wall = LitMat("Wall", Hex("9A94B2"), 0.25f),                            // lavender grey (OpenSCAD parts)
                accentWall = LitMat("Wall_Accent", Hex("8A5A3C"), 0.3f),                // walnut
                // Architecture surfaces get generated textures + world UVs (SetupSurfaceMaterials). The plain
                // wall / accentWall above stay untextured: OpenSCAD parts use them and have no UVs.
                floorLab = LitMat("Floor_Lab", Hex("8FB7B1"), 0.5f),                    // lab: light teal tiles
                archWall = LitMat("Arch_Wall", Hex("9A94B2"), 0.25f),                   // neutral wall (closed rooms)
                archAccent = LitMat("Arch_WallAccent", Hex("8A5A3C"), 0.35f),
                ceiling = LitMat("Ceiling", Hex("DCD6E4"), 0.15f),                      // light soffits
                ceilingWood = LitMat("Ceiling_Wood", Hex("4B4566"), 0.25f),             // ceiling field (closed rooms)
                led = EmissiveMat("LED_White", new Color(0.95f, 0.97f, 1f), new Color(0.92f, 0.96f, 1f) * 1.7f),
                ledCyan = EmissiveMat("LED_Cyan", new Color(0.5f, 0.92f, 1f), new Color(0.3f, 0.85f, 1f) * 2f),
                ledWarm = EmissiveMat("LED_Warm", new Color(1f, 0.75f, 0.45f), new Color(1f, 0.62f, 0.3f) * 0.9f),
                gallery = LitMat("Gallery_Panel", Hex("44507A"), 0.35f, 0.15f),        // deep navy backing panels
                wood = LitMat("Wood", Hex("8A5A3C"), 0.4f),                             // walnut
                lightWood = LitMat("Wood_Light", Hex("C4925F"), 0.4f),                  // honey oak (shelves)
                fabric = LitMat("Fabric", Hex("A99DBB"), 0.05f),                        // lavender-grey upholstery
                fabricTeal = LitMat("Fabric_Teal", Hex("A8434A"), 0.35f),               // red leather
                metal = LitMat("Metal", Hex("AEB4C8"), 0.38f, 0.4f),
                mullion = LitMat("Mullion", Hex("5A5578"), 0.4f, 0.4f),                 // "dark" parts: plum slate
                plant = LitMat("Plant", Hex("5BA04A"), 0.2f),
                pot = LitMat("Pot", Hex("C8703F"), 0.2f),
                white = LitMat("White", Hex("F1ECF4"), 0.5f),
                elevatorMetal = LitMat("Elevator_Metal", Hex("CDB98A"), 0.55f, 0.8f),   // brass
                elevatorPanel = LitMat("Elevator_Panel", Hex("A86E48"), 0.3f),
                rug = LitMat("Rug", Hex("6E5C8E"), 0.02f),
                screen = EmissiveMat("Screen", new Color(0.15f, 0.3f, 0.45f), new Color(0.35f, 0.7f, 1f) * 0.35f),
                lamp = EmissiveMat("Lamp", new Color(1f, 0.9f, 0.75f), new Color(1f, 0.85f, 0.6f) * 2f),
                roof = TexturedMat("City_Roof", CityTextures.RoofPath, null, 0.2f),
                road = TexturedMat("City_Road", CityTextures.RoadPath, null, 0.15f),
                treeTrunk = LitMat("City_TreeTrunk", new Color(0.42f, 0.32f, 0.24f), 0.1f),
                treeCanopy = LitMat("City_TreeCanopy", new Color(0.36f, 0.56f, 0.3f), 0.15f),
                bird = LitMat("Bird", Hex("4A4458"), 0.2f),
                suit = LitMat("HeroSuit", Color.white, 0.45f), // tinted per hero at runtime
                skin = LitMat("HeroSkin", new Color(0.93f, 0.76f, 0.62f), 0.3f),
            };
            m.traffic = Mat("Traffic", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/Traffic.shader"));
            m.traffic.SetFloat("_WrapHalfLength", MetropolisGenerator.Settings.Default.carRadius);
            m.glow = Mat("Glow", Shader.Find("Universal Render Pipeline/Unlit"));
            m.glow.SetColor("_BaseColor", Color.white);
            m.facades = new Material[CityTextures.FacadeStyles.Length];
            for (int i = 0; i < m.facades.Length; i++)
            {
                string style = CityTextures.FacadeStyles[i].name;
                m.facades[i] = TexturedMat($"City_{style}", CityTextures.AlbedoPath(style), CityTextures.MaskPath(style), 1f);
            }

            // Comic glass (TidyHero/ComicGlass): light flat tint, white diagonal glints, tinted rim.
            // Facade / shaft panes use pane UVs (ApplyPaneUv); display glass and the dome work without UVs.
            Shader comicGlass = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/ComicGlass.shader");
            m.glass = Mat("Glass", comicGlass);
            m.glass.SetColor("_BaseColor", new Color(0.72f, 0.87f, 0.95f, 0.07f));
            m.glass.SetFloat("_Mode", 1f);
            m.glass.SetFloat("_PaneWidth", 3f);
            m.glass.SetFloat("_GlintWidth", 0.13f);
            m.glass.SetFloat("_GlintAlpha", 0.2f);
            m.glass.SetFloat("_RimAlpha", 0.12f);

            m.displayGlass = Mat("Display_Glass", comicGlass);
            m.displayGlass.SetColor("_BaseColor", new Color(0.78f, 0.92f, 0.98f, 0.06f));
            m.displayGlass.SetFloat("_Mode", 0f);
            m.displayGlass.SetFloat("_GlintPeriod", 1.1f);
            m.displayGlass.SetFloat("_GlintWidth", 0.07f);
            m.displayGlass.SetFloat("_GlintAlpha", 0.3f);
            m.displayGlass.SetFloat("_BandAlpha", 0.3f);
            m.displayGlass.SetFloat("_RimAlpha", 0.28f);

            // Round glass (capsules, elevator cab and doors, rest pods, bar column): cartoon tube glints.
            m.roundGlass = Mat("Round_Glass", comicGlass);
            m.roundGlass.SetColor("_BaseColor", new Color(0.78f, 0.92f, 0.98f, 0.06f));
            m.roundGlass.SetFloat("_Mode", 2f);
            m.roundGlass.SetFloat("_BandAlpha", 0.26f);
            m.roundGlass.SetFloat("_RimAlpha", 0.2f);

            m.domeGlass = Mat("Dome_Glass", comicGlass);
            m.domeGlass.SetColor("_BaseColor", new Color(0.74f, 0.88f, 0.96f, 0.06f));
            m.domeGlass.SetFloat("_Mode", 2f);
            m.domeGlass.SetFloat("_GlintPeriod", 2.6f);
            m.domeGlass.SetFloat("_GlintWidth", 0.25f);
            m.domeGlass.SetFloat("_GlintAlpha", 0.22f);
            m.domeGlass.SetFloat("_BandAlpha", 0.16f);
            m.domeGlass.SetFloat("_RimAlpha", 0.08f);

            // Room identities (see RoomCards): wall texture styles are in BlockoutBuilder.Surfaces.cs.
            foreach (string id in new[] { "hall", "reception", "armory", "training", "lab" })
                m.roomWall[id] = LitMat($"Arch_Wall_{id}", Color.white, 0.25f);
            foreach (var (id, hex) in new[] { ("reception", "6A5546"), ("armory", "5C6C99"), ("training", "8F6675"), ("lab", "3E6668") })
                m.roomCeiling[id] = LitMat($"Ceiling_{id}", Hex(hex), 0.25f);
            foreach (var (id, hex) in new[] { ("armory", "4A6CB4"), ("training", "8A5E72"), ("lab", "4C8A86") })
                m.fixtureBody[id] = LitMat($"Fixture_Body_{id}", Hex(hex), 0.4f, 0.2f);

            // Rain on the OUTSIDE glass only (facades, elevator shaft, hall dome): overlay renderers that
            // RainOnGlass switches on while it rains. Display cases / capsules keep plain displayGlass.
            Shader rain = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/RainGlass.shader");
            m.rainGlass = Mat("Rain_Glass", rain);
            m.rainGlass.SetFloat("_Dome", 0f);
            m.rainGlass.DisableKeyword("_RAIN_DOME");
            m.rainDome = Mat("Rain_Dome", rain);
            m.rainDome.SetFloat("_Dome", 1f);
            m.rainDome.EnableKeyword("_RAIN_DOME");
            m.rainDome.SetFloat("_DropScale", 3.4f);  // seen from 6-11 m below: bigger drops to read
            m.rainDome.SetFloat("_Refraction", 0.022f);

            m.hatch = Mat("Comic_Hatch", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/ComicHatch.shader"));
            // Tinted, semi-transparent hatching (the old near-black, dense lines turned the racks black).
            m.hatch.SetColor("_InkColor", new Color(0.34f, 0.28f, 0.46f));
            // Lines are anchored to the object (no screen-space "shower door"), keep ~9 px apart on screen at
            // any distance and soften up close (a held item is shaded, not striped).
            m.hatch.SetFloat("_InkOpacity", 0.5f);
            m.hatch.SetFloat("_Strength", 0.8f);
            m.hatch.SetFloat("_Threshold", 0.45f);
            m.hatch.SetFloat("_Rim", 0.25f);
            m.hatch.SetFloat("_Spacing", 9f);
            m.hatch.SetFloat("_LineWidth", 0.75f);
            m.hatch.SetFloat("_BaseSpacing", 0.004f);
            m.hatch.SetFloat("_NearFadeEnd", 0.4f);
            m.hatch.SetFloat("_NearFadeStart", 1.2f);
            m.hatch.SetFloat("_NearAmount", 0.35f);
            m.hatch.SetFloat("_FadeStart", 7f);
            m.hatch.SetFloat("_FadeEnd", 18f);

            m.holo = Mat("Hologram", Shader.Find("Universal Render Pipeline/Unlit"));
            m.holo.SetColor("_BaseColor", new Color(0.4f, 0.9f, 1f, 0.16f));
            MakeTransparent(m.holo);

            // Faint cone of light under a neon emitter (rest pods).
            m.holoBeam = Mat("Light_Beam", Shader.Find("Universal Render Pipeline/Unlit"));
            m.holoBeam.SetColor("_BaseColor", new Color(0.45f, 0.9f, 1f, 0.07f));
            MakeTransparent(m.holoBeam);

            m.ghost = Mat("Ghost", Shader.Find("Universal Render Pipeline/Unlit"));
            m.ghost.SetColor("_BaseColor", new Color(0.6f, 0.95f, 1f, 0.25f));
            MakeTransparent(m.ghost);

            m.particles = Mat("Sparkle", Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.particles.SetColor("_BaseColor", Color.white);
            MakeTransparent(m.particles);

            m.sky = Mat("CozySky", AssetDatabase.LoadAssetAtPath<Shader>(SkyShaderPath));
            m.sky.SetTexture("_CloudNoise", AssetDatabase.LoadAssetAtPath<Texture2D>(CityTextures.CloudNoisePath));
            // Slow, calm billowing: shapes evolve over tens of seconds, edges stay clean.
            m.sky.SetFloat("_WarpStrength", 0.45f);
            m.sky.SetFloat("_WarpScale", 0.28f);
            m.sky.SetFloat("_WarpSpeed", 0.005f);
            m.sky.SetFloat("_BillowStrength", 0.3f);
            m.sky.SetFloat("_DetailStrength", 0.12f);
            m.sky.SetFloat("_DetailScale", 1.6f);

            foreach (HeroId hero in System.Enum.GetValues(typeof(HeroId)))
                m.hero[hero] = LitMat($"Hero_{hero}", HeroInfo.Color(hero), 0.45f);

            SetupSurfaceMaterials(m);
            return m;
        }

        static Material Mat(string name, Shader shader)
        {
            if (!shader) Debug.LogError($"[TidyHero] Shader missing for material {name}");
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader) mat.shader = shader;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material LitMat(string name, Color color, float smoothness, float metallic = 0f)
        {
            Material mat = Mat(name, Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            return mat;
        }

        static Material TexturedMat(string name, string albedoPath, string maskPath, float smoothness)
        {
            Material mat = LitMat(name, Color.white, smoothness);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath));
            if (maskPath != null)
            {
                mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath));
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Metallic", 1f);
            }
            return mat;
        }

        static Material EmissiveMat(string name, Color color, Color emission)
        {
            Material mat = LitMat(name, color, 0.4f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return mat;
        }

        static void MakeTransparent(Material mat)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.SetShaderPassEnabled("DepthOnly", false);
        }

        // =====================================================================
        // Lighting, sky, post
        // =====================================================================

        static void BuildLighting(Transform env)
        {
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(env, false);
            // Warm afternoon sun from the south-west, low enough to be the key light of every room with windows: long
            // patches with mullion shadows across the armory, lab, training and reception floors and onto their racks.
            sunGo.transform.rotation = Quaternion.Euler(45f, 50f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sunLight = sun;
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.87f, 0.68f);
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            sunGo.AddComponent<SkySunSync>();

            RenderSettings.sun = sun;
            RenderSettings.skybox = M.sky;
            // Ambient is the color of every shadow: a dim, hue-shifted fill (lavender above, plum below), never grey
            // or near-black. Kept well under the lamps so shadows and light pools read (BlockoutBuilder.Lighting.cs).
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.54f, 0.70f);    // cool: warm sun / cool shade
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.50f, 0.59f);
            RenderSettings.ambientGroundColor = new Color(0.60f, 0.54f, 0.66f); // ceilings stay mid-value (lamp glows do the rest)
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0009f;
            RenderSettings.fogColor = new Color(0.78f, 0.86f, 0.93f);

            var volumeGo = new GameObject("Post Processing");
            volumeGo.transform.SetParent(env, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = BuildVolumeProfile();
            EnsureShadowPipeline();
        }

        static VolumeProfile BuildVolumeProfile()
        {
            string path = GenDir + "/CozyPost.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.32f);
            bloom.threshold.Override(1.35f); // small glowing item parts must not flare up
            bloom.scatter.Override(0.65f);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0f);
            color.saturation.Override(6f);
            color.colorFilter.Override(new Color(1f, 0.97f, 0.92f));

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.5f);

            foreach (VolumeComponent c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        static void BuildCity(Transform env)
        {
            Transform root = new GameObject("Metropolis").transform;
            root.SetParent(env, false);

            // Old single-color skyline meshes from the first blockout.
            // Leftovers from earlier city versions (single-color skyline, per-color static cars).
            foreach (string guid in AssetDatabase.FindAssets("CitySkyline_ t:Mesh", new[] { MeshDir }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));
            foreach (string guid in AssetDatabase.FindAssets("City_Cars_ t:Mesh", new[] { MeshDir }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));
            foreach (string guid in AssetDatabase.FindAssets("Car_ t:Material", new[] { MatDir }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));

            MetropolisGenerator.Settings settings = MetropolisGenerator.Settings.Default;
            settings.facadeTileWidth = CityTextures.FacadeTileWidth;
            settings.facadeTileHeight = CityTextures.FacadeTileHeight;
            settings.cellSize = CityTextures.CellSize;
            settings.roadHalfWidth = CityTextures.RoadHalfWidth;
            settings.sidewalkOuter = CityTextures.SidewalkOuter;
            settings.facadeStyles = M.facades.Length;
            // Sky creature flyby lanes in front of the north, east and west facades: the few towers right behind the open
            // ring there are squashed below our floor (-55 m), so the creature can pass at window eye level (south needs none).
            settings.flightLanes = new[] { Rect.MinMaxRect(-200f, 70f, 200f, 196f), Rect.MinMaxRect(70f, -170f, 196f, 196f), Rect.MinMaxRect(-196f, -170f, -70f, 196f) };
            settings.laneMaxTop = -55f;

            MetropolisGenerator.Result city = MetropolisGenerator.Generate(settings);
            for (int i = 0; i < city.facades.Length; i++) CityPiece(root, city.facades[i], M.facades[i], false);
            CityPiece(root, city.roofs, M.roof, false);
            CityPiece(root, city.ground, M.road, true);
            CityPiece(root, city.traffic, M.traffic, false);

            // Incident spots: rooftops the player can actually see from the HQ windows (clear line of sight).
            incidentSpots = new List<Vector3>();
            foreach (Vector3 a in city.explosionAnchors)
            {
                float dist = new Vector2(a.x, a.z - 12f).magnitude;
                if (dist < 220f || dist > 1000f) continue;
                if (IsVisibleFromHq(a + Vector3.up * 10f, city.buildingBoxes)) incidentSpots.Add(a);
            }
            Debug.Log($"[TidyHero] Incident spots visible from the HQ: {incidentSpots.Count} of {city.explosionAnchors.Count} rooftops");
            cityBoxes = new List<Bounds>(city.buildingBoxes);
            CityPiece(root, city.treeTrunks, M.treeTrunk, true);
            CityPiece(root, city.treeCanopies, M.treeCanopy, true);

            // The HQ tower itself, under the playable top floor.
            var footprint = new List<Rect>
            {
                Rect.MinMaxRect(-33f, 1f, 33f, 33f),
                // Ends at the reception's elevator wall: the glass elevator runs up OUTSIDE the facade.
                Rect.MinMaxRect(-7f, -9.2f, 7f, 1f),
            };
            Mesh hq = MetropolisGenerator.BuildingMass("HQ_Tower", footprint, settings.groundY, -0.2f, settings);
            CityPiece(root, hq, M.facades[0], false);

            // Realtime probe so the glass reflects the sky and the city.
            var probeGo = new GameObject("City Reflection Probe");
            probeGo.transform.SetParent(env, false);
            probeGo.transform.position = new Vector3(0f, 60f, 10f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(4000f, 1200f, 4000f);
            probe.resolution = 256;
            probe.nearClipPlane = 1f;
            probe.farClipPlane = 3000f;
            probe.importance = 0;
        }

        /// <summary>
        /// Adds (or updates) the "Comic Ink" full-screen pass on every URP renderer in the project.
        /// Injected before post-processing so bloom, tonemapping and vignette still apply on top.
        /// </summary>
        static void EnsureComicFeature()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/ComicFullscreen.shader");
            Material mat = Mat("ComicFullscreen", shader);
            // Near ink: silhouettes (far side of depth jumps) everywhere; creases only sharp, lighter and
            // only close by, so bevels/rivets/grip wraps of small items don't become a crawling line mesh.
            mat.SetFloat("_InkOpacity", 0.85f);
            mat.SetFloat("_LineWidthNear", 2.6f);   // within 1 m
            mat.SetFloat("_LineWidth", 1.8f);       // from 6 m
            mat.SetFloat("_DepthThreshold", 0.02f);
            mat.SetFloat("_CreaseOpacity", 0.45f);
            mat.SetFloat("_NormalThreshold", 0.75f);
            mat.SetFloat("_CreaseFadeStart", 2.5f);
            mat.SetFloat("_CreaseFadeEnd", 7f);
            // Cel bands are cut in perceptual space; kept gentle.
            mat.SetFloat("_Bands", 4f);
            mat.SetFloat("_CelStrength", 0.3f);
            mat.SetFloat("_HalftoneStrength", 0f);
            const string featureName = "Comic Ink";

            // Only the project's own renderers (never the read-only defaults inside the URP package).
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
                if (!data) continue;

                var feature = data.rendererFeatures.Find(f => f && f.name == featureName) as FullScreenPassRendererFeature;
                if (!feature)
                {
                    feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                    feature.name = featureName;
                    AssetDatabase.AddObjectToAsset(feature, data);
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

                    var so = new SerializedObject(data);
                    SerializedProperty list = so.FindProperty("m_RendererFeatures");
                    SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                    map.arraySize++;
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                feature.passMaterial = mat;
                feature.passIndex = 0;
                // Before transparents: world-space pop-ups (comic bursts) draw over the ink, not under it.
                feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
                feature.fetchColorBuffer = true;
                feature.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal;
                feature.SetActive(true);
                EditorUtility.SetDirty(feature);
                data.SetDirty();
                EditorUtility.SetDirty(data);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Line of sight from the HQ window facing the target to the target, against all building boxes.</summary>
        static bool IsVisibleFromHq(Vector3 target, List<Bounds> boxes)
        {
            Vector3 flat = new Vector3(target.x, 0f, target.z - 12f).normalized;
            var eye = new Vector3(Mathf.Clamp(flat.x * 60f, -32f, 32f), 1.6f, Mathf.Clamp(12f + flat.z * 60f, -8f, 32f));
            Vector3 toTarget = target - eye;
            float length = toTarget.magnitude;
            var ray = new Ray(eye, toTarget / length);
            foreach (Bounds b in boxes)
            {
                // Ignore the burning tower itself.
                if (target.x > b.min.x && target.x < b.max.x && target.z > b.min.z && target.z < b.max.z) continue;
                if (b.IntersectRay(ray, out float hit) && hit < length) return false;
            }
            return true;
        }

        static void CityPiece(Transform parent, Mesh mesh, Material mat, bool receiveShadows)
        {
            string path = $"{MeshDir}/{mesh.name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);

            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = receiveShadows;
            // Already merged; no static batching (these meshes exceed its 64k vertex limit anyway).
        }

        // =====================================================================
        // Architecture: walls, glass facade
        // Layout (x = east, z = north), floor top at y = 0:
        //   Reception -7..7 / -9..1      Hall -11..11 / 1..23 (8 m ceiling)
        //   Armory -33..-11 / 1..15      Training -33..-11 / 15..33
        //   Lab 11..33 / 1..17           Briefing 11..33 / 17..33 (closed)
        //   Lounge -11..5 / 23..33       WC 5..11 / 23..33 (both closed)
        //   Elevator shaft behind reception at z -12..-9
        // =====================================================================

        static void BuildArchitecture(Transform arch)
        {
            Transform walls = Child(arch, "Walls");
            Transform glass = Child(arch, "Glass Facade");

            // Hall perimeter (tall) with doors to the side rooms.
            Wall(walls, new Vector2(-11, 1), new Vector2(-11, 23), HallHeight, M.archWall,DoorHeight, new Vector2(6, 9), new Vector2(18, 21));
            Wall(walls, new Vector2(11, 1), new Vector2(11, 23), HallHeight, M.archWall,DoorHeight, new Vector2(6, 9), new Vector2(19, 22));
            Wall(walls, new Vector2(-11, 23), new Vector2(11, 23), HallHeight, M.archWall,DoorHeight, new Vector2(-5, -2), new Vector2(7, 8.5f));
            Wall(walls, new Vector2(-7, 1), new Vector2(7, 1), HallHeight, M.archWall,3.6f, new Vector2(-4, 4));

            // Room dividers.
            Wall(walls, new Vector2(-11, 23), new Vector2(-11, 33), RoomHeight, M.archWall,DoorHeight);
            Wall(walls, new Vector2(11, 23), new Vector2(11, 33), RoomHeight, M.archWall,DoorHeight);
            Wall(walls, new Vector2(-33, 15), new Vector2(-11, 15), RoomHeight, M.archWall,DoorHeight, new Vector2(-26, -20));
            Wall(walls, new Vector2(11, 17), new Vector2(33, 17), RoomHeight, M.archWall,DoorHeight, new Vector2(19, 23));
            Wall(walls, new Vector2(5, 23), new Vector2(5, 33), RoomHeight, M.archWall,DoorHeight);

            // Elevator wall behind reception (wood accent) with the elevator door.
            Wall(walls, new Vector2(-7, -9), new Vector2(7, -9), RoomHeight, M.archAccent, 2.2f, new Vector2(-0.8f, 0.8f));

            // Exterior glass facade.
            GlassWall(glass, new Vector2(-33, 33), new Vector2(33, 33), RoomHeight);
            GlassWall(glass, new Vector2(-33, 1), new Vector2(-33, 33), RoomHeight);
            GlassWall(glass, new Vector2(33, 1), new Vector2(33, 33), RoomHeight);
            GlassWall(glass, new Vector2(-33, 1), new Vector2(-11, 1), RoomHeight);
            GlassWall(glass, new Vector2(-11, 1), new Vector2(-7, 1), HallHeight);
            GlassWall(glass, new Vector2(7, 1), new Vector2(11, 1), HallHeight);
            GlassWall(glass, new Vector2(11, 1), new Vector2(33, 1), RoomHeight);
            GlassWall(glass, new Vector2(-7, -9), new Vector2(-7, 1), RoomHeight);
            GlassWall(glass, new Vector2(7, -9), new Vector2(7, 1), RoomHeight);
        }

        /// <summary>Axis-aligned wall from a to b (x,z) with door openings given as ranges along the wall.</summary>
        static void Wall(Transform parent, Vector2 a, Vector2 b, float height, Material mat, float doorHeight, params Vector2[] openings)
        {
            bool alongZ = Mathf.Approximately(a.x, b.x);
            float fixedCoord = alongZ ? a.x : a.y;
            float start = alongZ ? Mathf.Min(a.y, b.y) : Mathf.Min(a.x, b.x);
            float end = alongZ ? Mathf.Max(a.y, b.y) : Mathf.Max(a.x, b.x);
            float t = WallThickness * 0.5f;

            void Segment(float s, float e, float y0, float y1)
            {
                if (e - s < 0.01f || y1 - y0 < 0.01f) return;
                // Two half-thickness skins, so each face can wear the wall style of the room it faces
                // (split again where a room boundary meets the wall). Non-default walls keep their material.
                foreach (float side in new[] { -1f, 1f })
                {
                    var cuts = new List<float> { s, e };
                    foreach (float bnd in alongZ ? RoomBoundsZ : RoomBoundsX) if (bnd > s + 0.01f && bnd < e - 0.01f) cuts.Add(bnd);
                    cuts.Sort();
                    for (int k = 0; k + 1 < cuts.Count; k++)
                    {
                        float a0 = cuts[k], a1 = cuts[k + 1], mid = (a0 + a1) * 0.5f, probe = fixedCoord + side * (t + 0.05f);
                        Material skin = mat == M.archWall ? WallFor(alongZ ? RoomAt(probe, mid) : RoomAt(mid, probe)) : mat;
                        float c0 = side < 0f ? fixedCoord - t : fixedCoord, c1 = side < 0f ? fixedCoord : fixedCoord + t;
                        Vector3 min = alongZ ? new Vector3(c0, y0, a0) : new Vector3(a0, y0, c0);
                        Vector3 max = alongZ ? new Vector3(c1, y1, a1) : new Vector3(a1, y1, c1);
                        MinMax("Duvar", parent, min, max, skin);
                    }
                }
                // Glowing LED baseboard on both faces (skipped on door lintels).
                if (y0 <= 0f && M.led)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float face = fixedCoord + side * (t + 0.006f);
                        Vector3 c = alongZ ? new Vector3(face, 0.045f, (s + e) * 0.5f) : new Vector3((s + e) * 0.5f, 0.045f, face);
                        Vector3 size = alongZ ? new Vector3(0.012f, 0.03f, e - s) : new Vector3(e - s, 0.03f, 0.012f);
                        NoShadows(Box("LED Süpürgelik", parent, c, size, M.led, collider: false));
                    }
            }

            var sorted = new List<Vector2>(openings);
            sorted.Sort((p, q) => p.x.CompareTo(q.x));
            float cursor = start;
            foreach (Vector2 o in sorted)
            {
                Segment(cursor, o.x, 0f, height);
                Segment(o.x, o.y, doorHeight, height); // lintel
                cursor = o.y;
            }
            Segment(cursor, end, 0f, height);
        }

        /// <summary>Room footprints (same as BuildRooms) for picking the wall style a wall face looks into.</summary>
        static readonly (string id, float x0, float x1, float z0, float z1)[] RoomRects =
        {
            ("reception", -7, 7, -9, 1), ("hall", -11, 11, 1, 23), ("armory", -33, -11, 1, 15), ("training", -33, -11, 15, 33),
            ("briefing", 11, 33, 17, 33), ("lab", 11, 33, 1, 17), ("lounge", -11, 5, 23, 33), ("wc", 5, 11, 23, 33),
        };
        static readonly float[] RoomBoundsX = { -33, -11, -7, 5, 7, 11, 33 };
        static readonly float[] RoomBoundsZ = { -9, 1, 15, 17, 23, 33 };

        static string RoomAt(float x, float z)
        {
            foreach (var r in RoomRects) if (x > r.x0 && x < r.x1 && z > r.z0 && z < r.z1) return r.id;
            return null;
        }

        static GameObject PaneGlass(GameObject go)
        {
            if (go) ApplyPaneUv(go);
            return go;
        }

        static Material WallFor(string roomId) => roomId != null && M.roomWall.TryGetValue(roomId, out Material m) ? m : M.archWall;

        static void GlassWall(Transform parent, Vector2 a, Vector2 b, float height)
        {
            glassSegments.Add((a, b, height));
            bool alongZ = Mathf.Approximately(a.x, b.x);
            float start = alongZ ? Mathf.Min(a.y, b.y) : Mathf.Min(a.x, b.x);
            float end = alongZ ? Mathf.Max(a.y, b.y) : Mathf.Max(a.x, b.x);
            float fixedCoord = alongZ ? a.x : a.y;
            float len = end - start, mid = (start + end) * 0.5f;

            Vector3 At(float along, float y) => alongZ ? new Vector3(fixedCoord, y, along) : new Vector3(along, y, fixedCoord);
            Vector3 Size(float along, float y, float across) => alongZ ? new Vector3(across, y, along) : new Vector3(along, y, across);

            RainOverlay(PaneGlass(NoShadows(Box("Cam", parent, At(mid, height * 0.5f), Size(len, height, 0.04f), M.glass))), M.rainGlass);

            int panels = Mathf.Max(1, Mathf.RoundToInt(len / 3f));
            for (int i = 0; i <= panels; i++)
                Box("Kayıt", parent, At(start + len * i / panels, height * 0.5f), Size(0.1f, height, 0.12f), M.mullion, collider: false);
            Box("Alt Kayıt", parent, At(mid, 0.06f), Size(len, 0.12f, 0.14f), M.mullion, collider: false);
            Box("Üst Kayıt", parent, At(mid, height - 0.06f), Size(len, 0.12f, 0.14f), M.mullion, collider: false);
        }

        // =====================================================================
        // Rooms
        // =====================================================================

        static List<RoomZone> BuildRooms(Transform parent)
        {
            var defs = new (string id, string name, float x0, float x1, float z0, float z1, float h, Material floor, System.Action<Room> furnish)[]
            {
                ("reception", "Reception", -7, 7, -9, 1, RoomHeight, M.floorReception, FurnishReception),
                ("hall", "Great Hall", -11, 11, 1, 23, HallHeight, M.floorWood, FurnishHall),
                ("armory", "Armor Gallery", -33, -11, 1, 15, RoomHeight, M.floorStone, FurnishArmory),
                ("training", "Training Hall", -33, -11, 15, 33, RoomHeight, M.floorRubber, FurnishTraining),
                ("briefing", "Command Center", 11, 33, 17, 33, RoomHeight, M.floorCarpetBlue, FurnishBriefing),
                ("lab", "Laboratory", 11, 33, 1, 17, RoomHeight, M.floorLab, FurnishLab),
                ("lounge", "Lounge", -11, 5, 23, 33, RoomHeight, M.floorCarpetBeige, FurnishLounge),
                ("wc", "Restroom", 5, 11, 23, 33, RoomHeight, M.floorTile, FurnishWc),
            };

            var rng = new System.Random(42);
            var zones = new List<RoomZone>();

            foreach (var d in defs)
            {
                var r = new Room { id = d.id, name = d.name, xMin = d.x0, xMax = d.x1, zMin = d.z0, zMax = d.z1, height = d.h };
                r.root = new GameObject($"Room_{d.id}").transform;
                r.root.SetParent(parent, false);
                r.furniture = Child(r.root, "Mobilya");
                r.slots = Child(r.root, "Slotlar");

                Vector3 c = r.Center;
                Box("Zemin", r.root, new Vector3(c.x, -0.1f, c.z), new Vector3(r.Width, 0.2f, r.Depth), d.floor);
                if (d.id == "hall") HallCeiling(r);
                else LuxuryCeiling(r);
                RoomLamps(r);

                d.furnish(r);
                ValidateFixtures(r);

                var zone = r.root.gameObject.AddComponent<RoomZone>();
                Wire(zone,
                    ("roomId", d.id),
                    ("displayName", d.name),
                    ("bounds", new Bounds(new Vector3(c.x, r.height * 0.5f, c.z), new Vector3(r.Width, r.height + 2f, r.Depth))));
                zones.Add(zone);

                SpawnItems(r, rng);
            }
            return zones;
        }

        static void HallCeiling(Room r)
        {
            // The whole hall ceiling: a stone slab with a ring beam and a tall glass dome on a white
            // triangulated steel frame (OpenSCAD skylight_dome).
            GameObject dome = Furn("skylight_dome", r.root, new Vector3(r.Center.x, r.height, r.Center.z), collider: false);

            // The thin steel frame casts no sun shadow: its line pattern on the hall walls switched between
            // sharp (near shadow cascade) and blurry (far cascade) as the player walked, which strains the eye.
            // The ring beam and soffit still cast the broad light patch through the dome.
            Transform frame = dome ? dome.transform.Find("white") : null;
            if (frame) frame.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // The ring LED at the dome base is a real light (HallLights): gold, like its spots.
            Transform ring = dome ? dome.transform.Find("ledWhite") : null;
            if (ring) ring.GetComponent<MeshRenderer>().sharedMaterial = LampMat("hall");

            // Rain on the dome glass (its own material: glassClear is shared with indoor display cases).
            // Sphere of skylight_dome.scad: base radius 10.6, cap height 4.5, base 0.3 above the ceiling line.
            Transform glass = dome ? dome.transform.Find("glassClear") : null;
            if (!glass) return;
            glass.GetComponent<MeshRenderer>().sharedMaterial = M.domeGlass;
            const float baseR = 10.6f, capH = 4.5f, z0 = 0.3f;
            float sphereR = (baseR * baseR + capH * capH) / (2f * capH);
            Vector3 center = dome.transform.position + Vector3.up * (z0 + capH - sphereR);
            M.rainDome.SetVector("_DomeCenter", center);
            M.rainDome.SetFloat("_DomeRadius", sphereR);
            M.rainDome.SetFloat("_DomeRibs", 16f);
            RainOverlay(glass.gameObject, M.rainDome);
        }

        /// <summary>A second renderer on the same glass mesh with a rain material; off until it rains.</summary>
        static void RainOverlay(GameObject glass, Material rainMat)
        {
            if (!glass || !rainMat) return;
            var go = new GameObject("Yağmur");
            go.transform.SetParent(glass.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = glass.GetComponent<MeshFilter>().sharedMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rainMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.enabled = false;
            rainSurfaces.Add(mr);
        }

        /// <summary>
        /// Wood-paneled ceiling framed by a lowered white soffit: a cove LED line on the soffit's inner edge
        /// and a row of small glowing downlights in it (the "rich tower apartment" look).
        /// </summary>
        static void LuxuryCeiling(Room r)
        {
            Vector3 c = r.Center;
            float h = r.height;
            float band = Mathf.Clamp(Mathf.Min(r.Width, r.Depth) * 0.12f, 0.6f, 1.1f);
            const float drop = 0.35f;
            Transform root = Child(r.root, "Tavan");

            Box("Ahşap Tavan", root, new Vector3(c.x, h + 0.1f, c.z), new Vector3(r.Width, 0.2f, r.Depth), M.roomCeiling.TryGetValue(r.id, out Material field) ? field : M.ceilingWood);

            // Soffit ring (four slabs), its bottom at h - drop.
            MinMax("Asma Tavan", root, new Vector3(r.xMin, h - drop, r.zMin), new Vector3(r.xMax, h, r.zMin + band), M.ceiling);
            MinMax("Asma Tavan", root, new Vector3(r.xMin, h - drop, r.zMax - band), new Vector3(r.xMax, h, r.zMax), M.ceiling);
            MinMax("Asma Tavan", root, new Vector3(r.xMin, h - drop, r.zMin + band), new Vector3(r.xMin + band, h, r.zMax - band), M.ceiling);
            MinMax("Asma Tavan", root, new Vector3(r.xMax - band, h - drop, r.zMin + band), new Vector3(r.xMax, h, r.zMax - band), M.ceiling);

            // Cove LED along the inner edge, just under the soffit lip.
            float ix0 = r.xMin + band, ix1 = r.xMax - band, iz0 = r.zMin + band, iz1 = r.zMax - band;
            float ly = h - drop + 0.03f;
            void Line(Vector3 a, Vector3 b)
            {
                Vector3 size = new(Mathf.Max(Mathf.Abs(b.x - a.x), 0.02f), 0.025f, Mathf.Max(Mathf.Abs(b.z - a.z), 0.02f));
                NoShadows(Box("Gizli LED", root, (a + b) * 0.5f, size, M.led, collider: false));
            }
            Line(new Vector3(ix0, ly, iz0 - 0.012f), new Vector3(ix1, ly, iz0 - 0.012f));
            Line(new Vector3(ix0, ly, iz1 + 0.012f), new Vector3(ix1, ly, iz1 + 0.012f));
            Line(new Vector3(ix0 - 0.012f, ly, iz0), new Vector3(ix0 - 0.012f, ly, iz1));
            Line(new Vector3(ix1 + 0.012f, ly, iz0), new Vector3(ix1 + 0.012f, ly, iz1));

            // Downlights along the middle of the soffit band: real (unshadowed) spots in the open rooms that wash
            // the walls (Downlight). No light lines across the ceiling field any more: the room's lamps
            // (RoomLamps / ArmoryKit) are the visible light sources there.
            float mx0 = r.xMin + band * 0.5f, mx1 = r.xMax - band * 0.5f, mz0 = r.zMin + band * 0.5f, mz1 = r.zMax - band * 0.5f;
            void Spots(Vector3 a, Vector3 b)
            {
                float len = Vector3.Distance(a, b);
                int n = Mathf.Max(1, Mathf.RoundToInt(len / DownlightSpacing));
                for (int i = 0; i <= n; i++)
                {
                    Vector3 p = Vector3.Lerp(a, b, i / (float)n);
                    Downlight(root, r.id, new Vector3(p.x, h - drop - 0.006f, p.z));
                }
            }
            Spots(new Vector3(mx0, 0, mz0), new Vector3(mx1, 0, mz0));
            Spots(new Vector3(mx0, 0, mz1), new Vector3(mx1, 0, mz1));
            float step = DownlightSpacing;
            Spots(new Vector3(mx0, 0, mz0 + step), new Vector3(mx0, 0, mz1 - step));
            Spots(new Vector3(mx1, 0, mz0 + step), new Vector3(mx1, 0, mz1 - step));
        }
        // Rooms hold no hand-made item slots any more: the hall and reception get only the mess, the open
        // rooms display fixtures (BlockoutBuilder.Fixtures.cs), the closed rooms are decor only.

        // ---------------- Reception ----------------
        /// <summary>Floor centre of Freckles' bed (reception, west wall; 1.20 x 1.44 m, long axis out from the wall).</summary>
        static readonly Vector3 DogBedPos = new(-5.95f, 0f, -2.0f);

        static void FurnishReception(Room r)
        {
            Transform f = r.furniture;
            // Desk, elevator wall cladding, benches, planter trees, floor medallion: the rc_* kit (BlockoutBuilder.Reception.cs;
            // the elevator portal is placed by BuildElevator).
            ReceptionKit(r);
            // Freckles' bed against the west wall between the bench and the plant, dipped front toward the room. No
            // collider: the floor navmesh runs under it (he walks in and lies on the cushion); the heap keeps off it
            // (keep-out added in FurnishHall, which clears the list).
            GameObject dogBed = Furn("dog_bed", f, DogBedPos, -90f, collider: false);
            if (dogBed)
            {
                dogBed.AddComponent<TidyHero.Upgrades.Dog.FrecklesBed>();
                // "fabricTeal" is the shared red leather (benches, sofas): the bolster gets its own teal fabric, the colour of
                // Freckles' cape (CapeOuter #2BA8A0 in FrecklesModelBuilder).
                if (!M.gear.TryGetValue("dogbed:fabric", out Material bedFabric))
                    M.gear["dogbed:fabric"] = bedFabric = LitMat("Fabric_DogBed_Teal", Hex("2BA8A0"), 0.3f);
                foreach (MeshRenderer mr in dogBed.GetComponentsInChildren<MeshRenderer>())
                    if (mr.name == "fabricTeal") { Material[] mats = mr.sharedMaterials; mats[0] = bedFabric; mr.sharedMaterials = mats; }
            }
        }

        // ---------------- Great Hall ----------------
        static void FurnishHall(Room r)
        {
            Transform f = r.furniture;
            // Raised round lounge under the skylight (round 30, hb_kit): two travertine steps with brass nosing, a 220°
            // violet sectional (ten seat + back cushions, piping, tufting, rolled arms, hero throw cushions) on a walnut
            // plinth open toward the entrance, a hexagonal travertine table with the Team inlay in the middle.
            // (The old lounge_dais / curved_sofa / round_table models are unused.)
            var lounge = new Vector3(0f, 0f, 12f);
            const float daisTop = 0.3f;
            HallDecorPart("hb_dais", f, lounge, 0f, solid: true, wall: false);
            HallDecorPart("hb_sofa", f, lounge + Vector3.up * daisTop, 0f, solid: true, wall: false);
            HallDecorPart("hb_table", f, lounge + Vector3.up * daisTop, 0f, solid: true, wall: false);
            hallKeepOut.Clear();
            hallKeepOut.Add(new Vector3(DogBedPos.x, DogBedPos.z, 1.0f)); // Freckles' bed (reception): no items in it

            // Layout (owner: "tidy, intentional"): the lounge stays on the dome axis, everything else stands along the
            // walls in mirrored pairs, the floor in between stays open for the heap and the routes to the doors.
            //   Axis: arch -> floor medallion -> lounge dais (dome centre) -> Team-emblem topiary between two gold sculptures.
            //   Side anchors: display case (west) / juice bar (east) at z 13.75, between the door bays, hero banners above.
            //   Four corner anchors (round 27, owner: "too many pots"): hero monument seat islands by the south glass bays,
            //   one pair of round trees in the north corners. Door bays and the walls between stay open.
            const float bayZ = 13.75f;
            Furn("console", f, new Vector3(-10.4f, 0, bayZ), -90f);

            // The "HERO FUEL" juice bar (BlockoutBuilder.HallBar.cs): a back-bar drum under a canopy with a curved counter
            // wrapping it and four stools, against the middle of the east wall between the lab door (z 6..9) and the
            // closed briefing door (z 19..22), its open back to the wall, facing the lounge, mirroring the display case on
            // the west wall. It stands under the dome opening, so the canopy cannot reach a ceiling. Nobody needs to walk
            // along this side: the routes from the reception to the three open doors stay free.
            var bar = new Vector3(9.2f, 0f, bayZ);
            hallKeepOut.Add(new Vector3(bar.x, bar.z, 1.65f));   // nothing lands on the canopy or behind the counter
            HallBar(f, bar, 90f);

            // Big HQ screen over the entrance from the reception (south wall, above the opening).
            HallScreen(f, new Vector3(0f, 5.7f, 1.1f), 6.4f, 3.3f);

            // Lobby decor (BlockoutBuilder.HallDecor.cs; owner: "the hall looks empty"): two hero monument seat islands
            // replace the old river stones, hero banners high on the walls, a floor medallion at the entrance.
            HallDecor(f);

            // North wall, end of the entrance-dome axis: the Team-emblem topiary between two gold sculptures (the lounge
            // door's sign at x -2.8 stays clear).
            HallTree("hall_tree_topiary", f, new Vector3(0f, 0, 22.5f), 0f, 0.85f);
            foreach (float sx in new[] { -1.25f, 1.25f })
            {
                Furn("sculpture", f, new Vector3(sx, 0, 22.5f), 0f);
                hallKeepOut.Add(new Vector3(sx, 22.5f, 0.55f));
            }

            // Indoor trees (owner, round 27: "too many plant pots in the hall"; was 10 + the topiary): one mirrored pair of
            // round trees in the north corners, answering the two hero monuments in the south corners. The entrance, the
            // door bays and the walls between them stay open (sight lines from the arch to the doors, floor for the heap).
            foreach (float s in new[] { -1f, 1f })
                HallTree("hall_tree_round", f, new Vector3(s * 9.4f, 0, 21.75f), 0f, 0.95f);
        }

        /// <summary>
        /// Floor circles (x, z, radius) of the hall decor where the mess is never dropped (MessGenerator.keepOut): tree
        /// planters under their canopies, sculptures, the bar's column and canopy. Filled by FurnishHall.
        /// </summary>
        static readonly List<Vector3> hallKeepOut = new();

        /// <summary>Parts of the hall trees that get colliders (planter, plinth, soil); trunks and leaves stay open.</summary>
        static readonly HashSet<string> TreeSolidParts = new() { "stoneLight", "stoneDark", "stoneGrey", "gold", "paintTeam" };

        /// <summary>
        /// Places a hall tree. Only the planter/plinth parts are solid (the heap and the player bump into the pot,
        /// not into an invisible canopy). yaw = null picks a stable pseudo-random turn from the position.
        /// keepOut > 0: the mess is never dropped within that radius (items under the leaves looked stuck in the pot).
        /// </summary>
        static void HallTree(string id, Transform parent, Vector3 pos, float? yaw = null, float keepOut = 0f)
        {
            float y = yaw ?? Mathf.Repeat(pos.x * 37f + pos.z * 53f, 360f);
            if (keepOut > 0f) hallKeepOut.Add(new Vector3(pos.x, pos.z, keepOut));
            GameObject tree = Furn(id, parent, pos, y, collider: false);
            if (!tree) return;
            foreach (Transform part in tree.transform)
                if (TreeSolidParts.Contains(part.name))
                    part.gameObject.AddComponent<MeshCollider>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
        }

        static readonly (string key, string name, HeroId hero)[] GallerySuits =
        {
            ("ember", "Ember", HeroId.Ember), ("tide", "Tide", HeroId.Tide), ("grove", "Grove", HeroId.Grove),
            ("spark", "Spark", HeroId.Spark), ("team", "Team", HeroId.Team), ("proto", "Prototype", HeroId.Team),
        };

        static readonly (string key, string label)[] SuitPieces =
        {
            ("legs", "Leg Armor"), ("torso", "Chest Armor"), ("armL", "Left Arm Armor"), ("armR", "Right Arm Armor"), ("helmet", "Helmet"),
        };

        const string SuitPartMeshDir = MeshDir + "/SuitParts";

        /// <summary>
        /// One piece of a gallery suit as a tidy item. The OpenSCAD pieces are exported in assembled-suit
        /// coordinates; here each is re-centered on its own bottom-center (saved as mesh assets) and the
        /// offset is returned, which is exactly where the piece hangs inside its capsule.
        /// </summary>
        static (ItemSpec spec, Vector3 offset) SuitPiece(string suit, string piece, string displayName, HeroId hero)
        {
            string id = $"suitpart_{suit}_{piece}";
            Dictionary<string, Mesh> parts = ItemMeshes(id);
            if (parts.Count == 0) Debug.LogError($"[TidyHero] Missing suit piece '{id}' in {ItemModelDir}");
            Bounds b = MeshBounds(new List<Mesh>(parts.Values));
            Vector3 offset = new(b.center.x, b.min.y, b.center.z);

            EnsureFolder(SuitPartMeshDir);
            var meshes = new List<Mesh>();
            var mats = new List<Material>();
            foreach (var (part, src) in parts)
            {
                string path = $"{SuitPartMeshDir}/{id}__{part}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!mesh)
                {
                    mesh = new Mesh();
                    AssetDatabase.CreateAsset(mesh, path);
                }
                mesh.Clear();
                mesh.name = $"{id}__{part}";
                Vector3[] v = src.vertices;
                for (int i = 0; i < v.Length; i++) v[i] -= offset;
                mesh.indexFormat = src.indexFormat;
                mesh.vertices = v;
                mesh.normals = src.normals;
                mesh.triangles = src.triangles;
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                meshes.Add(mesh);
                mats.Add(PartMaterial(part));
            }
            return (new ItemSpec(id, displayName, hero, meshes.ToArray(), mats.ToArray()), offset);
        }

        /// <summary>
        /// The armor gallery: six glass capsules with the heroes' suits in a dark, glowing alcove on the
        /// north wall (30 exact slots, one per suit piece).
        /// </summary>
        static void ArmorGallery(Room r)
        {
            Transform f = r.furniture;
            Transform g = Child(f, "Zırh Galerisi");

            // One wall bay behind each capsule (front at z 14.6), closed by an end post at the hall wall.
            ArmFurn("arm_gallery_end", g, new Vector3(-11.2f, 0f, 14.74f));

            for (int i = 0; i < GallerySuits.Length; i++)
            {
                float x = -19f + i * 1.4f;
                const float z = 13.9f;
                ArmFurn("arm_gallery_bay", g, new Vector3(x, 0f, 14.74f));
                GameObject capsule = ArmFurn("arm_capsule", g, new Vector3(x, 0f, z));
                // The suit lies scattered with the mess; each piece goes back onto the rig in its capsule.
                var (key, heroName, hero) = GallerySuits[i];
                foreach (var (piece, label) in SuitPieces)
                {
                    string name = $"{heroName} {label}";
                    var (spec, offset) = SuitPiece(key, piece, name, hero);
                    Slot(r, spec, new Vector3(x, 0.17f, z) + offset, Vector3.zero, radius: 0.6f, owner: capsule.transform);
                }
                var lightGo = new GameObject("Kapsül Işığı");
                lightGo.transform.SetParent(g, false);
                lightGo.transform.position = new Vector3(x, 2.25f, z - 0.2f);
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.7f, 0.92f, 1f);
                l.intensity = 1.1f;
                l.range = 2.6f;
                l.shadows = LightShadows.None;
            }
        }

        /// <summary>
        /// Backlit walnut slat screen on a wall facing +Z (wall face at z): a warm glowing panel with
        /// vertical walnut fins in front and rails top and bottom. Kept above shelf height.
        /// </summary>
        static void SlatScreen(Transform parent, float x0, float x1, float z, float y0, float y1)
        {
            Transform s = Child(parent, "Ahşap Paravan");
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f, w = x1 - x0, h = y1 - y0;
            NoShadows(Box("Arka Işık", s, new Vector3(cx, cy, z + 0.004f), new Vector3(w, h, 0.006f), M.ledWarm, collider: false));
            Box("Ray", s, new Vector3(cx, y0 + 0.03f, z + 0.04f), new Vector3(w, 0.06f, 0.08f), M.archAccent, collider: false);
            Box("Ray", s, new Vector3(cx, y1 - 0.03f, z + 0.04f), new Vector3(w, 0.06f, 0.08f), M.archAccent, collider: false);
            int n = Mathf.FloorToInt(w / 0.11f);
            for (int i = 0; i <= n; i++)
                Box("Lata", s, new Vector3(x0 + 0.02f + i * (w - 0.04f) / n, cy, z + 0.04f), new Vector3(0.035f, h, 0.06f), M.archAccent, collider: false);
        }

        /// <summary>Glowing LED frame around a mirror hung on a wall running along Z (center = frame center).</summary>
        static void LedFrame(Transform parent, Vector3 center, float width, float height)
        {
            Transform t = Child(parent, "LED Çerçeve");
            const float b = 0.025f;
            NoShadows(Box("LED", t, center + new Vector3(0, height * 0.5f, 0), new Vector3(0.01f, b, width + b), M.led, collider: false));
            NoShadows(Box("LED", t, center - new Vector3(0, height * 0.5f, 0), new Vector3(0.01f, b, width + b), M.led, collider: false));
            NoShadows(Box("LED", t, center + new Vector3(0, 0, width * 0.5f), new Vector3(0.01f, height, b), M.led, collider: false));
            NoShadows(Box("LED", t, center - new Vector3(0, 0, width * 0.5f), new Vector3(0.01f, height, b), M.led, collider: false));
        }

        /// <summary>Hologram over the command table: a faint cyan light beam and a slowly glowing globe.</summary>
        static void Hologram(Transform parent, Vector3 lens)
        {
            Transform h = Child(parent, "Hologram");
            NoShadows(Cyl("Işın", h, lens, 0.8f, 1.15f, M.holo, collider: false));
            NoShadows(Sphere("Küre", h, lens + Vector3.up * 1.55f, 0.85f, M.holo, collider: false));
            NoShadows(Sphere("Küre", h, lens + Vector3.up * 1.55f, 0.55f, M.holo, collider: false));
            var go = new GameObject("Hologram Işığı");
            go.transform.SetParent(h, false);
            go.transform.position = lens + Vector3.up * 1.2f;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.45f, 0.9f, 1f);
            l.intensity = 1.6f;
            l.range = 4.5f;
            l.shadows = LightShadows.None;
        }

        // ---------------- Briefing (closed: decor only) ----------------
        static void FurnishBriefing(Room r)
        {
            Transform f = r.furniture;
            // Command center: round mission table with a hologram, eight chairs, a ring of screens behind.
            var c = new Vector3(22f, 0f, 25f);
            Furn("command_table", f, c);
            Furn("screen_ring", f, c);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f + 22.5f;
                Vector3 p = c + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad)) * 2.4f;
                Furn("chair", f, p, 90f - a);
            }
            Hologram(f, c + Vector3.up * 0.785f);
            Furn("display_screen", f, new Vector3(32.6f, 0.6f, 25), 90f);
            Plant(f, new Vector3(13, 0, 31.5f));
            Plant(f, new Vector3(31.5f, 0, 31.5f));
        }

        // ---------------- Lounge (closed: decor only) ----------------
        const float PodZ = 31.95f;   // pod centers, backs (with cables) just clear of the north glass

        static void FurnishLounge(Room r)
        {
            Transform f = r.furniture;
            foreach (float x in new[] { -8.5f, -5f, -1.5f })
            {
                // Upright recovery pod (cryo-tube style) lit by a neon emitter under its top.
                Furn("rest_pod", f, new Vector3(x, 0, PodZ));

                var lightGo = new GameObject("Kapsül Işığı");
                lightGo.transform.SetParent(f, false);
                lightGo.transform.position = new Vector3(x, 2.15f, PodZ);
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.55f, 0.9f, 1f);
                l.intensity = 0.9f;
                l.range = 2.2f;
                l.shadows = LightShadows.None;
            }
            Furn("bookshelf", f, new Vector3(4.6f, 0, 27), 90f);

            // Kitchen: walnut island with a stone top and stools under a big ring pendant;
            // a round glass dining table with four chairs under a smaller ring.
            Furn("kitchen_island", f, new Vector3(-4.5f, 0, 27.2f));
            foreach (float x in new[] { -5.6f, -4.5f, -3.4f }) Furn("bar_stool", f, new Vector3(x, 0, 26.25f));
            Furn("pendant_ring", f, new Vector3(-4.5f, 2.25f, 27.2f), collider: false);
            var dining = new Vector3(0.8f, 0, 27f);
            Furn("rug", f, dining, 0f, new Vector3(3.2f, 1, 3.2f), collider: false);
            Furn("dining_table", f, dining);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                Furn("chair", f, dining + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad)) * 0.95f, 90f - a);
            }
            Furn("pendant_ring", f, dining + Vector3.up * 2.4f, 0f, new Vector3(0.55f, 0.94f, 0.55f), collider: false);
        }

        // ---------------- WC (closed: decor only) ----------------
        static void FurnishWc(Room r)
        {
            Transform f = r.furniture;
            Furn("sink_counter", f, new Vector3(10.5f, 0, 27), 90f);
            Furn("mirror", f, new Vector3(10.87f, 1.2f, 27), 90f, new Vector3(1.6f, 0.5f, 1f), collider: false);
            LedFrame(f, new Vector3(10.83f, 1.65f, 27f), 1.66f, 0.96f);
            Furn("towel_rack", f, new Vector3(8, 1.1f, 32.7f));
            Furn("toilet", f, new Vector3(6, 0, 32.4f));
            Furn("partition", f, new Vector3(7, 0, 31.5f), 90f);
            Plant(f, new Vector3(6, 0, 24.2f), 0.8f);
        }

        // =====================================================================
        // Items & slots
        // =====================================================================

        /// <summary>
        /// Adds a slot. surface = point the item's lowest point rests on (or its pivot when hang = true).
        /// parent/container: put the slot inside a drawer so it moves with it and only works while it is open.
        /// The matching loose item is spawned later somewhere in the same room.
        /// </summary>
        static void Slot(Room r, ItemSpec spec, Vector3 surface, Vector3 euler, bool hang = false, float radius = 0.55f,
                         Transform parent = null, Drawer container = null, Transform owner = null)
        {
            TidyItemDefinition def = GetOrCreateDefinition(spec);
            Quaternion rot = Quaternion.Euler(euler);
            Vector3 pos = hang ? surface : surface + Vector3.up * (PivotLift(spec, rot) + 0.003f);

            var slotGo = new GameObject($"Slot_{spec.id}");
            slotGo.transform.SetParent(parent ? parent : r.slots, false);
            slotGo.transform.SetPositionAndRotation(pos, rot);

            var ghosts = new List<Renderer>();
            GameObject ghost = CreateShape(spec, "Ghost", slotGo.transform);
            foreach (Collider c in ghost.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (Renderer g in ghost.GetComponentsInChildren<Renderer>())
            {
                g.sharedMaterial = M.ghost;
                g.shadowCastingMode = ShadowCastingMode.Off;
                g.receiveShadows = false;
                ghosts.Add(g);
            }

            var slot = slotGo.AddComponent<PlacementSlot>();
            Wire(slot, ("accepts", def), ("ghost", ghosts), ("snapRadius", radius));
            if (container) Wire(slot, ("container", container));
            if (owner) Wire(slot, ("owner", owner));

            r.items.Add((spec, def));
        }

        static void SpawnItems(Room r, System.Random rng)
        {
            float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            const float inset = 1.2f;

            foreach (var (spec, def) in r.items)
            {
                Physics.SyncTransforms();
                Vector3 s = spec.local.size;
                bool tall = spec.shape != Shape.Sphere && s.y > 1.5f * Mathf.Max(s.x, s.z);

                Vector3 pos = r.Center + Vector3.up * 1.5f; // fallback: drop it in the middle
                Quaternion rot = Quaternion.identity;
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    Quaternion candidateRot = Quaternion.Euler(0f, Rand(0f, 360f), 0f) * (tall ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity);
                    float lift = PivotLift(spec, candidateRot);
                    var candidate = new Vector3(Rand(r.xMin + inset, r.xMax - inset), lift + 0.02f, Rand(r.zMin + inset, r.zMax - inset));

                    WorldAabb(spec, candidateRot, out Vector3 center, out Vector3 half);
                    Vector3 check = half + new Vector3(0.12f, 0f, 0.12f);
                    if (!Physics.CheckBox(candidate + center + Vector3.up * 0.08f, check, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    {
                        pos = candidate;
                        rot = candidateRot;
                        break;
                    }
                }
                CreateItem(spec, def, pos, rot);
            }
            Physics.SyncTransforms();
        }

        static void CreateItem(ItemSpec spec, TidyItemDefinition def, Vector3 pos, Quaternion rot)
        {
            GameObject go = CreateShape(spec, $"Item_{spec.id}", itemsRoot);
            go.transform.SetPositionAndRotation(pos, rot);

            if (spec.shape == Shape.Model)
            {
                // No collider here: TidyItem adds one convex collider per part at runtime (ItemPhysics),
                // as for catalog items, so things rest on the visible shape.
            }
            else
            {
                go.GetComponent<MeshRenderer>().sharedMaterial = M.hero[spec.hero];
                if (spec.shape == Shape.Cylinder)
                {
                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    go.AddComponent<MeshCollider>().convex = true;
                }
            }

            var body = go.AddComponent<Rigidbody>();
            Vector3 s = spec.size;
            body.mass = Mathf.Clamp(s.x * s.y * s.z * (spec.shape == Shape.Model ? 250f : 400f), 0.3f, 4f);
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.linearDamping = 0.2f;
            body.angularDamping = 0.6f;

            var item = go.AddComponent<TidyItem>();
            Wire(item, ("definition", def));
        }

        static TidyItemDefinition GetOrCreateDefinition(ItemSpec spec)
        {
            if (spec.catalogDef) return spec.catalogDef;
            string path = $"{ItemDir}/{spec.id}.asset";
            var def = AssetDatabase.LoadAssetAtPath<TidyItemDefinition>(path);
            if (!def)
            {
                def = ScriptableObject.CreateInstance<TidyItemDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }
            def.itemId = spec.id;
            def.displayName = spec.name;
            def.owner = spec.hero;
            if (spec.shape == Shape.Model)
            {
                def.meshes = spec.meshes;
                def.materials = spec.materials;
                def.bounds = spec.local;
                def.heroGear = true;
            }
            EditorUtility.SetDirty(def);
            usedItemIds.Add(spec.id);
            return def;
        }

        static readonly HashSet<string> usedItemIds = new();

        /// <summary>Removes item definitions that no slot uses any more (renamed or replaced items).</summary>
        static void DeleteUnusedItemDefinitions()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:TidyItemDefinition", new[] { ItemDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!usedItemIds.Contains(Path.GetFileNameWithoutExtension(path))) AssetDatabase.DeleteAsset(path);
            }
        }

        static GameObject CreateShape(ItemSpec spec, string name, Transform parent)
        {
            if (spec.shape == Shape.Model)
            {
                var root = new GameObject(name);
                root.transform.SetParent(parent, false);
                for (int i = 0; i < spec.meshes.Length; i++)
                {
                    var go = new GameObject(spec.meshes[i].name);
                    go.transform.SetParent(root.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = spec.meshes[i];
                    go.AddComponent<MeshRenderer>().sharedMaterial = spec.materials[i];
                }
                return root;
            }

            PrimitiveType type = spec.shape switch
            {
                Shape.Sphere => PrimitiveType.Sphere,
                Shape.Cylinder => PrimitiveType.Cylinder,
                Shape.Capsule => PrimitiveType.Capsule,
                _ => PrimitiveType.Cube,
            };
            GameObject prim = GameObject.CreatePrimitive(type);
            prim.name = name;
            prim.transform.SetParent(parent, false);
            prim.transform.localPosition = Vector3.zero;
            prim.transform.localRotation = Quaternion.identity;
            prim.transform.localScale = spec.shape is Shape.Cylinder or Shape.Capsule
                ? new Vector3(spec.size.x, spec.size.y * 0.5f, spec.size.z)
                : spec.size;
            return prim;
        }

        /// <summary>How far above a surface the pivot must be so the item's lowest point touches it.</summary>
        static float PivotLift(ItemSpec spec, Quaternion rot)
        {
            if (spec.shape == Shape.Sphere) return spec.size.x * 0.5f;
            WorldAabb(spec, rot, out Vector3 center, out Vector3 half);
            return half.y - center.y;
        }

        /// <summary>World-axis box around the rotated item: center offset from the pivot and half extents.</summary>
        static void WorldAabb(ItemSpec spec, Quaternion rot, out Vector3 center, out Vector3 half)
        {
            Vector3 e = spec.local.extents;
            Vector3 ax = rot * Vector3.right * e.x;
            Vector3 ay = rot * Vector3.up * e.y;
            Vector3 az = rot * Vector3.forward * e.z;
            center = rot * spec.local.center;
            half = new Vector3(
                Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
                Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
        }

        // =====================================================================
        // Elevator
        // =====================================================================

        struct ElevatorParts
        {
            public Transform cab, doorLeft, doorRight, landingDoorLeft, landingDoorRight;
            public TextMesh display;
            public Vector3 playerStart;
            public ElevatorLandings landings;
            public ButtonPanel panel;
        }

        static ElevatorParts BuildElevator(Transform arch)
        {
            // A round glass capsule elevator running up the OUTSIDE of the tower, so the ride shows the city.
            Material steel = LitMat("Elevator_Steel", Hex("A4ABC2"), 0.5f, 0.5f);

            // Top-floor shaft: glass walls with steel corner posts and a steel roof; guide rails run down
            // the tower facade the whole way.
            Transform shaft = Child(arch, "Asansör Kuyusu");
            RainOverlay(PaneGlass(NoShadows(MinMax("Kuyu Camı", shaft, new Vector3(-1.5f, 0, -12.05f), new Vector3(1.5f, 4, -12.0f), M.glass))), M.rainGlass);
            RainOverlay(PaneGlass(NoShadows(MinMax("Kuyu Camı", shaft, new Vector3(-1.55f, 0, -12.0f), new Vector3(-1.5f, 4, -9.1f), M.glass))), M.rainGlass);
            RainOverlay(PaneGlass(NoShadows(MinMax("Kuyu Camı", shaft, new Vector3(1.5f, 0, -12.0f), new Vector3(1.55f, 4, -9.1f), M.glass))), M.rainGlass);
            foreach (float x in new[] { -1.55f, 1.55f })
            foreach (float z in new[] { -12.05f, -9.15f })
                MinMax("Kuyu Dikmesi", shaft, new Vector3(x - 0.06f, 0, z - 0.06f), new Vector3(x + 0.06f, 4, z + 0.06f), steel);
            MinMax("Kuyu Tavanı", shaft, new Vector3(-1.62f, 3.85f, -12.12f), new Vector3(1.62f, 4.05f, -9.1f), steel);
            foreach (float x in new[] { -1.42f, 1.42f })
                MinMax("Ray", shaft, new Vector3(x - 0.05f, -64f, -10.56f), new Vector3(x + 0.05f, 3.85f, -10.44f), steel);
            MinMax("Eşik", shaft, new Vector3(-0.8f, -0.2f, -9.25f), new Vector3(0.8f, 0, -9f), steel);

            // Round portal around the doorway on the reception side: walnut ring, brass reveal, travertine plinths (rc_kit,
            // reception paints; the "88" plate sits on its inner panel, front z -8.87).
            ReceptionPart("rc_portal", shaft, new Vector3(0f, 0f, -8.9f), 180f, "*");
            // The top floor's own landing doors in the wall opening, coupled to the cab doors (BlockoutBuilder.Elevator.cs).
            var (landingDoorL, landingDoorR) = BuildLandingDoors(shaft, steel);

            // Moving cab. Local +z faces the doors / reception.
            var cab = new GameObject("Asansör Kabini").transform;
            cab.SetParent(arch, false);
            cab.position = new Vector3(0, 0, -10.5f);
            Furn("elevator_cab", cab, cab.position, 0f, isStatic: false);

            // Two curved glass door leaves that swing around the capsule (pivots at the cab center).
            Transform doorL = new GameObject("Kapı Sol").transform;
            doorL.SetParent(cab, false);
            Furn("elevator_door", doorL, cab.position, 0f, new Vector3(-1f, 1f, 1f), isStatic: false);
            Transform doorR = new GameObject("Kapı Sağ").transform;
            doorR.SetParent(cab, false);
            Furn("elevator_door", doorR, cab.position, 0f, isStatic: false);

            var lightGo = new GameObject("Kabin Işığı");
            lightGo.transform.SetParent(cab, false);
            lightGo.transform.localPosition = new Vector3(0, 2.2f, 0);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.75f, 0.92f, 1f);
            light.intensity = 1.4f;
            light.range = 4f;

            Box("Gösterge Paneli", cab, new Vector3(0, 2.28f, 1.06f), new Vector3(0.5f, 0.2f, 0.02f), M.gallery, collider: false, isStatic: false);
            var displayGo = new GameObject("Kat Göstergesi");
            displayGo.transform.SetParent(cab, false);
            displayGo.transform.localPosition = new Vector3(0, 2.28f, 1.045f);
            var text = displayGo.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            text.fontSize = 96;
            text.characterSize = 0.02f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(1f, 0.75f, 0.35f);
            text.text = "88";
            // The font's default material draws on top of everything (ZTest Always), so the "88" showed
            // through walls from all over the floor. TidyHero/WorldText is depth-tested.
            Material textMat = Mat("Elevator_Display_Text", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/WorldText.shader"));
            textMat.mainTexture = font.material.mainTexture;
            displayGo.GetComponent<MeshRenderer>().sharedMaterial = textMat;

            // Passing landing doors on the tower side and the decorative button panel
            // (BlockoutBuilder.Elevator.cs).
            ElevatorLandings landings = BuildLandings(arch, cab.position.y);
            ButtonPanel panel = BuildButtonPanel(cab);

            return new ElevatorParts
            {
                cab = cab,
                doorLeft = doorL,
                doorRight = doorR,
                landingDoorLeft = landingDoorL,
                landingDoorRight = landingDoorR,
                display = text,
                playerStart = cab.TransformPoint(new Vector3(0, 0, -0.4f)),
                landings = landings,
                panel = panel,
            };
        }

        // =====================================================================
        // Player & systems
        // =====================================================================

        static (FirstPersonController, PlayerInteractor) BuildPlayer(Vector3 position)
        {
            var go = new GameObject("Player");
            go.transform.SetPositionAndRotation(position, Quaternion.identity);

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.35f;
            cc.skinWidth = 0.04f;

            var pivot = new GameObject("CameraPivot").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0, 1.65f, 0);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(pivot, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 2500f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var controller = go.AddComponent<FirstPersonController>();
            Wire(controller, ("cameraPivot", pivot), ("cameraTransform", camGo.transform));
            go.AddComponent<TidyHero.Player.Footsteps>(); // course build: footsteps (own recordings in Resources/Audio/Own/Footsteps)

            var interactor = go.AddComponent<PlayerInteractor>();
            Wire(interactor, ("controller", controller), ("viewCamera", cam));

            var inputDebug = go.AddComponent<InputDebugOverlay>();
            Wire(inputDebug, ("player", controller), ("interactor", interactor));

            return (controller, interactor);
        }

        static void BuildSystems(List<RoomZone> zones, FirstPersonController controller, PlayerInteractor interactor, ElevatorParts elevator)
        {
            var systems = new GameObject("Systems");

            var tracker = systems.AddComponent<TidyProgressTracker>();
            Wire(tracker, ("rooms", zones));

            var hudGo = new GameObject("HUD");
            hudGo.transform.SetParent(systems.transform, false);
            var hud = hudGo.AddComponent<HudController>();
            Wire(hud, ("interactor", interactor), ("player", controller), ("tracker", tracker),
                ("comicFont", AssetDatabase.LoadAssetAtPath<Font>(Root + "/Fonts/Bangers-Regular.ttf")),
                ("popShader", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/UIOnTop.shader")),
                ("popTextShader", Shader.Find("TextMeshPro/Distance Field Overlay")));

            var feedbackGo = new GameObject("Feedback");
            feedbackGo.transform.SetParent(systems.transform, false);
            var feedback = feedbackGo.AddComponent<FeedbackService>();
            Wire(feedback, ("tracker", tracker), ("interactor", interactor), ("hud", hud), ("particleMaterial", M.particles), ("catalog", catalog));

            var beacon = feedbackGo.AddComponent<TargetBeacon>();
            Wire(beacon, ("interactor", interactor), ("particleMaterial", M.particles));

            // Core loop: a fresh mess every run, the collection album and the end-of-shift screen.
            var mess = systems.AddComponent<MessGenerator>();
            Wire(mess, ("catalog", catalog), ("ghostMaterial", M.ghost), ("keepOut", hallKeepOut.ToArray()));
            var albumGo = new GameObject("Collection Album");
            albumGo.transform.SetParent(systems.transform, false);
            var album = albumGo.AddComponent<CollectionAlbum>();
            Wire(album, ("catalog", catalog), ("player", controller));
            var runGo = new GameObject("Run Session");
            runGo.transform.SetParent(systems.transform, false);
            var run = runGo.AddComponent<RunSession>();
            Wire(run, ("tracker", tracker), ("player", controller), ("interactor", interactor), ("album", album), ("catalog", catalog));

            // Super-power upgrades: Hero Credits for tidying, the shop (U), and the powers' effects.
            var upgradesGo = new GameObject("Upgrades");
            upgradesGo.transform.SetParent(systems.transform, false);
            Wire(upgradesGo.AddComponent<TidyHero.Upgrades.UpgradeSystem>(), ("player", controller), ("interactor", interactor), ("hud", hud),
                ("tracker", tracker), ("beacon", beacon));

            var intro = elevator.cab.gameObject.AddComponent<ElevatorIntroSequence>();
            Wire(intro,
                ("cab", elevator.cab),
                ("doorLeft", elevator.doorLeft),
                ("doorRight", elevator.doorRight),
                ("doorSwingDegrees", 84f),
                ("landingDoorLeft", elevator.landingDoorLeft),
                ("landingDoorRight", elevator.landingDoorRight),
                ("floorDisplay", elevator.display),
                ("panelDisplay", elevator.panel.display),
                ("topButton", elevator.panel.topButton),
                ("buttonLit", elevator.panel.lit),
                ("buttonUnlit", elevator.panel.unlit),
                ("landings", elevator.landings),
                ("player", controller),
                ("interactor", interactor),
                ("hud", hud));

            // Random visual world events outside the windows.
            Vehicles vehicles = BuildVehicles(new GameObject("Event Vehicles").transform);
            var worldGo = new GameObject("World Events");
            worldGo.transform.SetParent(systems.transform, false);
            var director = worldGo.AddComponent<TidyHero.World.WorldEventDirector>();
            Wire(director,
                ("listener", controller.CameraTransform),
                ("streetLevel", MetropolisGenerator.Settings.Default.groundY),
                ("incidentSpots", incidentSpots.ToArray()),
                ("cityBoxMin", cityBoxes.ConvertAll(b => b.min).ToArray()),
                ("cityBoxMax", cityBoxes.ConvertAll(b => b.max).ToArray()),
                ("particleMaterial", M.particles),
                ("glowMaterial", M.glow),
                ("birdMaterial", M.bird),
                ("helicopter", vehicles.helicopter),
                ("helicopterRotor", vehicles.rotor),
                ("helicopterTailRotor", vehicles.tailRotor),
                ("skyBase", vehicles.skyBase),
                ("skyBaseFans", vehicles.fans),
                ("glassStart", glassSegments.ConvertAll(g => new Vector3(g.a.x, g.height, g.a.y)).ToArray()),
                ("glassEnd", glassSegments.ConvertAll(g => new Vector3(g.b.x, g.height, g.b.y)).ToArray()),
                ("sun", sunLight));

            // The shared rain value (weather event / F9) and the rain overlays on the exterior glass.
            Wire(worldGo.AddComponent<TidyHero.Environment.RainOnGlass>(), ("surfaces", rainSurfaces));

            // Gentle comic-book look (full-screen pass on the URP renderers + its on/off driver).
            EnsureComicFeature();
            var comicGo = new GameObject("Comic Look");
            comicGo.transform.SetParent(systems.transform, false);
            comicGo.AddComponent<ComicLook>();
            Wire(comicGo.AddComponent<ComicHatching>(), ("hatchMaterial", M.hatch));

            // Lamp shadow budget + the SHADOWS setting (only the lamps of the camera's room cast shadows).
            var lampShadowsGo = new GameObject("Lamp Shadows");
            lampShadowsGo.transform.SetParent(systems.transform, false);
            lampShadowsGo.AddComponent<LampShadows>();

            // Cozy dust motes in the open rooms (one particle system per room, built at runtime; lit by the sun and lamps).
            var dustGo = new GameObject("Dust Motes") { layer = 2 };
            dustGo.transform.SetParent(systems.transform, false);
            Wire(dustGo.AddComponent<TidyHero.Environment.DustMotes>(),
                ("shader", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/DustMote.shader")));

            // F9 developer menu (Editor / Development builds only).
            var devMenu = worldGo.AddComponent<TidyHero.World.WorldEventDevMenu>();
            Wire(devMenu, ("director", director), ("player", controller));

            // Title screen (holds the elevator intro until PLAY), pause menu and settings.
            var menusGo = new GameObject("Menus");
            menusGo.transform.SetParent(systems.transform, false);
            Wire(menusGo.AddComponent<GameMenus>(), ("player", controller), ("interactor", interactor), ("intro", intro), ("hud", hud),
                ("comicFont", AssetDatabase.LoadAssetAtPath<Font>(Root + "/Fonts/Bangers-Regular.ttf")));
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static GameObject Box(string name, Transform parent, Vector3 localCenter, Vector3 size, Material mat, bool collider = true, bool isStatic = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            if (mat && worldUvMats.Contains(mat)) ApplyWorldUv(go);
            return go;
        }

        static GameObject BoxBottom(string name, Transform parent, Vector3 bottomCenter, Vector3 size, Material mat, bool collider = true) =>
            Box(name, parent, bottomCenter + Vector3.up * (size.y * 0.5f), size, mat, collider);

        static GameObject MinMax(string name, Transform parent, Vector3 min, Vector3 max, Material mat) =>
            Box(name, parent, (min + max) * 0.5f, max - min, mat);

        static GameObject Cyl(string name, Transform parent, Vector3 bottomCenter, float diameter, float height, Material mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = bottomCenter + Vector3.up * (height * 0.5f);
            go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static GameObject Sphere(string name, Transform parent, Vector3 center, float diameter, Material mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = Vector3.one * diameter;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static void Plant(Transform parent, Vector3 pos, float s = 1f)
        {
            float yaw = Mathf.Repeat(pos.x * 37f + pos.z * 53f, 360f); // stable variety
            Furn("plant", parent, pos, yaw, Vector3.one * s);
        }

        // ---------------- OpenSCAD furniture ----------------

        const string FurnitureDir = Root + "/Models/Furniture";

        /// <summary>
        /// Places an OpenSCAD model: every "<id>__<material>.stl" part under Models/Furniture becomes a child
        /// with the matching material. Origin is the model's bottom-center; it faces -Z at yaw 0.
        /// </summary>
        static GameObject Furn(string id, Transform parent, Vector3 pos, float yaw = 0f, Vector3? scale = null, bool collider = true,
                               string dir = FurnitureDir, bool isStatic = true)
        {
            string[] files = Directory.Exists(dir) ? Directory.GetFiles(dir, id + "__*.stl") : new string[0];
            if (files.Length == 0)
            {
                Debug.LogError($"[TidyHero] Missing OpenSCAD model '{id}' in {dir}");
                return null;
            }

            var root = new GameObject(id);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            root.transform.localScale = scale ?? Vector3.one;

            foreach (string file in files)
            {
                string path = file.Replace('\\', '/');
                string part = Path.GetFileNameWithoutExtension(path).Substring(id.Length + 2);
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!mesh)
                {
                    Debug.LogError($"[TidyHero] {path} did not import as a mesh");
                    continue;
                }

                var go = new GameObject(part);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = part == "glassClear" && RoundGlassModels.Contains(id) ? M.roundGlass : PartMaterial(part);
                // Comic ink lines on furniture (not on the architecture-like hall dome).
                if (M.hatch && dir == FurnitureDir && id != "skylight_dome") ComicHatching.AddOverlay(mr, M.hatch);
                if (part is "lamp" or "screen" or "mirror" or "ledCyan" or "ledWhite" or "ledWarm" or "glassClear" or "holoBeam" or "glowCyan" or "glowYellow" or "glowGreen" or "glowRed" or "glow")
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                if (collider && part != "holoBeam") go.AddComponent<MeshCollider>().sharedMesh = mesh;   // light cones are not solid
                if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            }
            return root;
        }

        // ---------------- OpenSCAD vehicles (world events) ----------------

        const string VehicleDir = Root + "/Models/Vehicles";
        const string VehicleManifest = "Modeling/OpenSCAD/vehicles.json";

        struct Vehicles
        {
            public Transform helicopter, rotor, tailRotor, skyBase;
            public Transform[] fans;
        }

        /// <summary>Anchors from vehicles.json, converted from OpenSCAD (x, y, z) to Unity (x, z, y).</summary>
        static Dictionary<string, Vector3> ReadVehicleAnchors()
        {
            var result = new Dictionary<string, Vector3>();
            if (!File.Exists(VehicleManifest))
            {
                Debug.LogError($"[TidyHero] {VehicleManifest} not found");
                return result;
            }
            string json = File.ReadAllText(VehicleManifest);
            const string num = @"(-?[\d.]+(?:[eE][-+]?\d+)?)";
            var rx = new System.Text.RegularExpressions.Regex($"\"([A-Za-z]+\\d*)\"\\s*:\\s*\\[\\s*{num}\\s*,\\s*{num}\\s*,\\s*{num}\\s*\\]");
            foreach (System.Text.RegularExpressions.Match m in rx.Matches(json))
            {
                if (m.Groups[1].Value == "size") continue;
                float F(int g) => float.Parse(m.Groups[g].Value, System.Globalization.CultureInfo.InvariantCulture);
                result[m.Groups[1].Value] = new Vector3(F(2), F(4), F(3));
            }
            return result;
        }

        static Vehicles BuildVehicles(Transform parent)
        {
            Dictionary<string, Vector3> anchors = ReadVehicleAnchors();
            Vector3 A(string name)
            {
                if (anchors.TryGetValue(name, out Vector3 found)) return found;
                Debug.LogError($"[TidyHero] Vehicle anchor '{name}' missing");
                return Vector3.zero;
            }

            var v = new Vehicles();
            v.helicopter = new GameObject("News Helicopter").transform;
            v.helicopter.SetParent(parent, false);
            Furn("news_helicopter", v.helicopter, Vector3.zero, collider: false, dir: VehicleDir, isStatic: false);
            v.rotor = Furn("news_helicopter_rotor", v.helicopter, A("mainRotor"), collider: false, dir: VehicleDir, isStatic: false)?.transform;
            v.tailRotor = Furn("news_helicopter_tail_rotor", v.helicopter, A("tailRotor"), collider: false, dir: VehicleDir, isStatic: false)?.transform;

            v.skyBase = new GameObject("Sky Bastion").transform;
            v.skyBase.SetParent(parent, false);
            Furn("sky_bastion", v.skyBase, Vector3.zero, collider: false, dir: VehicleDir, isStatic: false);
            var fans = new List<Transform>();
            for (int i = 0; anchors.ContainsKey("fan" + i); i++)
            {
                GameObject fan = Furn("sky_bastion_fan", v.skyBase, A("fan" + i), collider: false, dir: VehicleDir, isStatic: false);
                if (fan) fans.Add(fan.transform);
            }
            v.fans = fans.ToArray();

            // The waving hero is no longer an OpenSCAD figure: WorldEventDirector builds it at runtime from
            // Resources/HeroFigures (menu TidyHero → Build Hero Figures).

            // Far-away giants should not cast shadows into the HQ.
            foreach (var r in v.skyBase.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            return v;
        }

        /// <summary>Models whose glass is round about their vertical pivot axis (ComicGlass mode 2).</summary>
        static readonly HashSet<string> RoundGlassModels = new() { "suit_capsule", "arm_capsule", "elevator_cab", "elevator_door", "rest_pod", "bar_column" };

        static Material PartMaterial(string part) => part switch
        {
            "wood" => M.wood,
            "lightWood" => M.lightWood,
            "fabric" => M.fabric,
            "fabricTeal" => M.fabricTeal,
            "metal" => M.metal,
            "rod" => ThinMat(M.metal),   // thin lamp wires (PaintLamp repaints the drum's in gold)
            "dark" => M.mullion,
            "white" => M.white,
            "plant" => M.plant,
            "pot" => M.pot,
            "rug" => M.rug,
            "screen" => M.screen,
            "lamp" => M.lamp,
            "mirror" => M.elevatorMetal,
            "accentWall" => M.accentWall,
            "suit" => M.suit,
            "skin" => M.skin,
            "ledCyan" => M.ledCyan,
            "ledWhite" => M.led,
            "soffit" => M.ceiling,
            "ledWarm" => M.ledWarm,
            "glassClear" => M.displayGlass,
            "holoBeam" => M.holoBeam,
            _ => GearMaterial(part),
        };

        /// <summary>Materials for hero gear parts (metals, leather, gems, glowing bits, hero colors).</summary>
        static Material GearMaterial(string part)
        {
            if (M.gear.TryGetValue(part, out Material cached)) return cached;
            Material mat = part switch
            {
                "gold" => LitMat("Gear_Gold", Hex("E2AA48"), 0.38f, 0.4f),
                "steel" => LitMat("Gear_Steel", Hex("B9BFD3"), 0.36f, 0.4f),
                "leather" => LitMat("Gear_Leather", Hex("9A5B3A"), 0.32f),
                "cream" => LitMat("Gear_Cream", Hex("F3E6C4"), 0.45f),
                "gemRed" => EmissiveMat("Gear_GemRed", new Color(0.9f, 0.18f, 0.2f), new Color(0.9f, 0.1f, 0.1f) * 0.15f),
                "gemBlue" => EmissiveMat("Gear_GemBlue", new Color(0.2f, 0.45f, 0.95f), new Color(0.1f, 0.3f, 1f) * 0.15f),
                "gemGreen" => EmissiveMat("Gear_GemGreen", new Color(0.25f, 0.85f, 0.4f), new Color(0.1f, 0.9f, 0.3f) * 0.15f),
                "gemYellow" => EmissiveMat("Gear_GemYellow", new Color(1f, 0.85f, 0.2f), new Color(1f, 0.75f, 0.1f) * 0.15f),
                "glowCyan" => EmissiveMat("Gear_GlowCyan", new Color(0.6f, 0.95f, 1f), new Color(0.45f, 0.9f, 1f) * 0.35f),
                "glowYellow" => EmissiveMat("Gear_GlowYellow", new Color(1f, 0.92f, 0.45f), new Color(1f, 0.85f, 0.3f) * 0.3f),
                "glowGold" => EmissiveMat("Gear_GlowGold", new Color(1f, 0.8f, 0.4f), new Color(1f, 0.7f, 0.25f) * 0.18f),
                "glass" => LitMat("Gear_Glass", Hex("9FD3E6"), 0.4f, 0f),
                "paper" => LitMat("Gear_Paper", Hex("F4EEDC"), 0.15f),
                "rubber" => LitMat("Gear_Rubber", Hex("4A4260"), 0.2f),
                "glowGreen" => EmissiveMat("Gear_GlowGreen", new Color(0.5f, 1f, 0.6f), new Color(0.3f, 1f, 0.45f) * 0.3f),
                "glowRed" => EmissiveMat("Gear_GlowRed", new Color(1f, 0.45f, 0.4f), new Color(1f, 0.3f, 0.25f) * 0.3f),
                // hall trees: shaded and sunny leaf values around the mid "plant" green (#5BA04A)
                "leafDark" => LitMat("Plant_LeafDark", Hex("3F8C59"), 0.2f),
                "leafLight" => LitMat("Plant_LeafLight", Hex("93C65A"), 0.2f),
                "heroEmber" => M.hero[HeroId.Ember],
                "heroTide" => M.hero[HeroId.Tide],
                "heroGrove" => M.hero[HeroId.Grove],
                "heroSpark" => M.hero[HeroId.Spark],
                // armor gallery suits + workshop (satin paint, kept matte enough not to flare)
                "paintEmber" => LitMat("Suit_Ember", HeroInfo.Color(HeroId.Ember), 0.5f, 0.2f),
                "paintTide" => LitMat("Suit_Tide", HeroInfo.Color(HeroId.Tide), 0.5f, 0.2f),
                "paintGrove" => LitMat("Suit_Grove", HeroInfo.Color(HeroId.Grove), 0.48f, 0.2f),
                "paintSpark" => LitMat("Suit_Spark", HeroInfo.Color(HeroId.Spark), 0.5f, 0.2f),
                "paintTeam" => LitMat("Suit_Team", HeroInfo.Color(HeroId.Team), 0.5f, 0.2f),
                "paintSteel" => LitMat("Suit_Steel", Hex("B4BBD0"), 0.45f, 0.35f),
                "suitDark" => LitMat("Suit_Dark", Hex("4E4A6E"), 0.4f, 0.2f),
                "red" => LitMat("Workshop_Red", Hex("C0402F"), 0.45f, 0.1f),
                "stoneLight" => LitMat("Stone_Travertine", Hex("D8CCB0"), 0.4f),
                "stoneDark" => LitMat("Stone_Dark", Hex("5A5070"), 0.3f),
                // cool lavender-grey item stone (mystic gear): sets the glowing crystals apart from the beige dais
                "stoneGrey" => LitMat("Stone_ItemGrey", Hex("958FA8"), 0.3f),
                // lab item category colour "Bio" (microscopes, creature jars): matte mint-teal, a fixed part next to the hero body
                "bioMint" => LitMat("Gear_BioMint", Hex("63BFA6"), 0.3f),
                // lab item category colour "Hazard" (hazmat canisters): matte stripe / warning-plate yellow, below Spark's #F0C63E
                "hazardYellow" => LitMat("Gear_HazardYellow", Hex("E0B13A"), 0.3f),
                // display fixtures: the accent band is recolored per owner (PlaceFixture); glow lines are
                // emissive (no comic hatch) and driven dim/lit per fixture by DisplayFixture at runtime
                "accent" => M.hero[HeroId.Team],
                "glow" => EmissiveMat("Fixture_Glow", new Color(0.2f, 0.2f, 0.22f), new Color(0.76f, 0.66f, 0.86f) * 0.12f),
                _ => LogUnknownPart(part),
            };
            M.gear[part] = mat;
            return mat;
        }

        static Material LogUnknownPart(string part)
        {
            Debug.LogWarning($"[TidyHero] Unknown furniture part material '{part}', using wall material");
            return M.wall;
        }

        static GameObject NoShadows(GameObject go)
        {
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Sets private [SerializeField] fields by name.</summary>
        static void Wire(Object target, params (string name, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (name, value) in values)
            {
                SerializedProperty p = so.FindProperty(name);
                if (p == null)
                {
                    Debug.LogError($"[TidyHero] {target.GetType().Name}.{name} not found");
                    continue;
                }
                switch (value)
                {
                    case null: p.objectReferenceValue = null; break;
                    case Object o: p.objectReferenceValue = o; break;
                    case float f: p.floatValue = f; break;
                    case int i: p.intValue = i; break;
                    case bool b: p.boolValue = b; break;
                    case string s: p.stringValue = s; break;
                    case System.Enum e: p.intValue = System.Convert.ToInt32(e); break;
                    case Bounds bounds: p.boundsValue = bounds; break;
                    case Vector3 vec: p.vector3Value = vec; break;
                    case Vector3[] vectors:
                        p.arraySize = vectors.Length;
                        for (int i = 0; i < vectors.Length; i++) p.GetArrayElementAtIndex(i).vector3Value = vectors[i];
                        break;
                    case IList list:
                        p.arraySize = list.Count;
                        for (int i = 0; i < list.Count; i++)
                            p.GetArrayElementAtIndex(i).objectReferenceValue = (Object)list[i];
                        break;
                    default:
                        Debug.LogError($"[TidyHero] Unsupported value type for {name}: {value.GetType()}");
                        break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
