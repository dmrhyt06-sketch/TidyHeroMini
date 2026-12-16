using System.Collections.Generic;
using System.IO;
using TidyHero.Tidy;
using UnityEditor;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// The demo item catalog: the 20 families of Modeling/OpenSCAD/catalog/demo.json, 5 variants each,
    /// in the 5 hero colors = 500 TidyItemDefinitions. The mess generator spawns 5 copies of each
    /// (one per display-fixture slot) at runtime.
    /// </summary>
    public static partial class BlockoutBuilder
    {
        const string FamilyDir = "Modeling/OpenSCAD/catalog/families";
        const string DemoManifest = "Modeling/OpenSCAD/catalog/demo.json";
        const string CatalogModelDir = Root + "/Models/Catalog";
        const string CatalogDefDir = Root + "/Data/Catalog";
        const string CatalogAssetPath = Root + "/Data/ItemCatalog.asset";

        [System.Serializable] class FamilyJson { public string family, category; public string[] rooms; public bool heroGear; public VariantJson[] variants; }
        [System.Serializable] class VariantJson { public int v; public string name; public string[] parts; }
        /// <summary>
        /// One demo family. Optional second mesh set: the owners in altOwners take variant v's meshes, parts, name and category
        /// from catalog family altFamily (its own .scad/.json, STLs altFamily_v__part) and their fixture is altFixture (name
        /// altName); item ids stay family_v_owner. Used by polearm: Ember / Spark / Team = swords ("blade"), Tide / Grove = spears.
        /// </summary>
        [System.Serializable] class DemoEntry { public string family, name, room, fixture, altFamily, altFixture, altName; public int[] variants; public string[] altOwners; }
        [System.Serializable] class DemoList { public DemoEntry[] items; }

        /// <summary>Fixed hero order: a family's five fixtures always stand in this order.</summary>
        static readonly HeroId[] HeroOrder = { HeroId.Ember, HeroId.Tide, HeroId.Grove, HeroId.Spark, HeroId.Team };

        static Color HeroTrim(HeroId h) => h switch
        {
            HeroId.Ember => Hex("FBE3B4"),   // cream on flame
            HeroId.Tide => Hex("DDF0F7"),    // ice white on blue
            HeroId.Grove => Hex("D7E89A"),   // pale lime on green
            HeroId.Spark => Hex("3A3F7A"),   // indigo on yellow
            _ => Hex("EFD27E"),              // Team: gold on violet
        };

        static ItemCatalog catalog;
        static DemoEntry[] demo;

        [MenuItem("TidyHero/Rebuild Item Catalog")]
        public static void RebuildCatalogMenu()
        {
            foreach (string dir in new[] { MatDir, CatalogDefDir }) EnsureFolder(dir);
            M = CreateMaterials();
            BuildCatalog();
            AssetDatabase.SaveAssets();
        }

        static DemoEntry[] LoadDemo()
        {
            if (!File.Exists(DemoManifest)) { Debug.LogError($"[TidyHero] {DemoManifest} not found"); return new DemoEntry[0]; }
            string json = File.ReadAllText(DemoManifest, System.Text.Encoding.UTF8);
            return JsonUtility.FromJson<DemoList>("{\"items\":" + json + "}").items ?? new DemoEntry[0];
        }

        static Material CatalogColor(string kind, string key, Color c)
        {
            string name = $"Cat_{kind}_{key}";
            if (M.gear.TryGetValue(name, out Material m)) return m;
            m = LitMat(name, c, 0.42f);
            M.gear[name] = m;
            return m;
        }

        /// <summary>
        /// Part "bodyGlow" (crystals of the mystic gear): a self-lit owner color. Base = owner color x 0.75, emission =
        /// the owner color in LINEAR space x a per-owner strength (the HDR emission value is used as given: passing
        /// a gamma color here lifts the small channels and washes the hue out to pastel under the Neutral tonemapper).
        /// In the bright hall the crystals sit a little brighter than the painted body parts and keep their hue; in
        /// the dim racks they clearly glow. Spark yellow gets the least (its red channel is already near 1), Team
        /// violet the most. No bloom in normal light (threshold 1.35). Emissive, so the comic hatch overlay skips it
        /// (ComicHatching.Eligible).
        /// </summary>
        static Material CatalogGlow(HeroId owner)
        {
            string name = $"Cat_Glow_hero{owner}";
            if (M.gear.TryGetValue(name, out Material m)) return m;
            Color c = HeroInfo.Color(owner);
            Color lin = c.linear;
            float k = GlowStrength(owner);
            m = EmissiveMat(name, new Color(c.r * GlowBase, c.g * GlowBase, c.b * GlowBase), new Color(lin.r * k, lin.g * k, lin.b * k));
            m.SetFloat("_Smoothness", 0.45f);
            M.gear[name] = m;
            return m;
        }

        const float GlowBase = 0.75f;

        /// <summary>
        /// Part "bodyCore" (the floating core orb of war_hammer v3): the one catalog part allowed a soft bloom halo,
        /// like an LED. Emission = the owner hue normalised to a max channel of <see cref="CoreEmission"/> (so Team
        /// violet and Spark yellow glow alike), which with its lit base ends just over the 1.35 bloom threshold.
        /// Cracks and gems stay on <see cref="CatalogGlow"/> (below the threshold).
        /// </summary>
        static Material CatalogCore(HeroId owner)
        {
            string name = $"Cat_Core_hero{owner}";
            if (M.gear.TryGetValue(name, out Material m)) return m;
            Color c = HeroInfo.Color(owner);
            Color lin = c.linear;
            float k = CoreEmission / Mathf.Max(0.01f, Mathf.Max(lin.r, Mathf.Max(lin.g, lin.b)));
            m = EmissiveMat(name, new Color(c.r * 0.85f, c.g * 0.85f, c.b * 0.85f), new Color(lin.r * k, lin.g * k, lin.b * k));
            m.SetFloat("_Smoothness", 0.45f);
            M.gear[name] = m;
            return m;
        }

        const float CoreEmission = 1.1f;

        /// <summary>Part "stoneMoss": teal-grey item stone with a faint moss tint (HSV ~161°, 30 %, 50 %), matte: stays mid-dark right under the rack lights.</summary>
        static Material CatalogStoneMoss()
        {
            const string name = "Stone_ItemMoss";
            if (M.gear.TryGetValue(name, out Material m)) return m;
            m = LitMat(name, Hex("5A8074"), 0.15f);
            M.gear[name] = m;
            return m;
        }

        /// <summary>
        /// Part "glassClear" of a catalog item (lab glass: creature jars incl. the Gloop jar specimen_jar v4, bubbling flasks,
        /// test tubes): clear round comic glass, so what is inside stays visible. Round mode (stripes across the silhouette),
        /// a light tint and a clear rim. ItemFactory adds a shadow-only copy (GloopCritter.AddGlassShadow).
        /// </summary>
        static Material CatalogVialGlass()
        {
            const string name = "Cat_Glass_Vial";
            if (M.gear.TryGetValue(name, out Material m)) return m;
            m = Mat(name, AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/ComicGlass.shader"));
            m.SetColor("_BaseColor", new Color(0.80f, 0.93f, 0.99f, 0.07f));
            m.SetFloat("_Mode", 2f);
            m.SetFloat("_BandAlpha", 0.34f);
            m.SetFloat("_RimAlpha", 0.34f);
            M.gear[name] = m;
            return m;
        }

        /// <summary>
        /// "stoneGrey_3" -> "stoneGrey": a numbered part is one separately drawn piece of a shared material (the floating
        /// chunks of war_hammer v3, animated at runtime by FloatingChunks).
        /// </summary>
        static string MaterialPart(string part)
        {
            int us = part.LastIndexOf('_');
            return us > 0 && us < part.Length - 1 && int.TryParse(part.Substring(us + 1), out _) ? part.Substring(0, us) : part;
        }

        static float GlowStrength(HeroId owner) => owner switch
        {
            HeroId.Ember => 0.75f,
            HeroId.Tide => 0.85f,
            HeroId.Grove => 0.75f,
            HeroId.Spark => 0.55f,
            _ => 0.95f,   // Team violet is the darkest hue
        };

        /// <summary>Generates (or refreshes) the 500 demo item definitions and the ItemCatalog asset.</summary>
        static void BuildCatalog()
        {
            EnsureFolder(CatalogDefDir);
            demo = LoadDemo();
            var defs = new List<TidyItemDefinition>();
            int models = 0;

            foreach (DemoEntry e in demo)
            {
                FamilyJson f = LoadFamily(e.family);
                if (f == null) continue;
                FamilyJson alt = string.IsNullOrEmpty(e.altFamily) ? null : LoadFamily(e.altFamily);
                foreach (int vId in e.variants)
                {
                    CatalogModel main = LoadModel(f, vId), second = alt != null ? LoadModel(alt, vId) : null;
                    if (main != null) models++;
                    if (second != null) models++;

                    foreach (HeroId owner in HeroOrder)
                    {
                        string key = owner.ToString().ToLowerInvariant();
                        bool useAlt = alt != null && e.altOwners != null && System.Array.IndexOf(e.altOwners, key) >= 0;
                        CatalogModel mdl = useAlt ? second : main;
                        if (mdl == null) continue;
                        VariantJson v = mdl.v;
                        List<Mesh> meshes = mdl.meshes;
                        Bounds bounds = mdl.bounds;
                        Material body = M.hero[owner];
                        Material trim = CatalogColor("Trim", "hero" + owner, HeroTrim(owner));
                        var mats = new Material[v.parts.Length];
                        for (int p = 0; p < v.parts.Length; p++)
                            mats[p] = MaterialPart(v.parts[p]) switch
                            {
                                "body" => body, "trim" => trim, "bodyGlow" => CatalogGlow(owner), "bodyCore" => CatalogCore(owner),
                                "stoneMoss" => CatalogStoneMoss(), "glassClear" => CatalogVialGlass(), string m => PartMaterial(m),
                            };

                        string id = $"{f.family}_{v.v}_{key}";
                        string path = $"{CatalogDefDir}/{id}.asset";
                        var def = AssetDatabase.LoadAssetAtPath<TidyItemDefinition>(path);
                        if (!def) { def = ScriptableObject.CreateInstance<TidyItemDefinition>(); AssetDatabase.CreateAsset(def, path); }
                        def.itemId = id;
                        def.displayName = v.name;
                        def.owner = owner;
                        def.category = string.IsNullOrEmpty(mdl.f.category) ? e.name : mdl.f.category;
                        def.family = f.family;
                        def.rooms = new[] { e.room };
                        def.heroGear = f.heroGear;
                        def.meshes = meshes.ToArray();
                        def.materials = mats;
                        def.bounds = bounds;
                        EditorUtility.SetDirty(def);
                        defs.Add(def);
                    }
                }
            }

            // Drop definitions that are not in the demo (e.g. the old 760-item catalog).
            var keep = new HashSet<string>();
            foreach (var d in defs) keep.Add(d.itemId);
            var stale = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:TidyItemDefinition", new[] { CatalogDefDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!keep.Contains(Path.GetFileNameWithoutExtension(path))) stale.Add(path);
            }
            if (stale.Count > 0)
            {
                var failed = new List<string>();
                AssetDatabase.DeleteAssets(stale.ToArray(), failed);
                Debug.Log($"[TidyHero] Item catalog: removed {stale.Count - failed.Count} old definitions");
            }

            catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(CatalogAssetPath);
            if (!catalog) { catalog = ScriptableObject.CreateInstance<ItemCatalog>(); AssetDatabase.CreateAsset(catalog, CatalogAssetPath); }
            catalog.items = defs;
            EditorUtility.SetDirty(catalog);
            Debug.Log($"[TidyHero] Item catalog: {defs.Count} items from {models} models in {demo.Length} demo families");
        }

        class CatalogModel { public FamilyJson f; public VariantJson v; public List<Mesh> meshes; public Bounds bounds; }

        static FamilyJson LoadFamily(string family)
        {
            string familyPath = $"{FamilyDir}/{family}.json";
            if (!File.Exists(familyPath)) { Debug.LogError($"[TidyHero] Catalog: {familyPath} missing"); return null; }
            return JsonUtility.FromJson<FamilyJson>(File.ReadAllText(familyPath, System.Text.Encoding.UTF8));
        }

        /// <summary>Variant vId of a catalog family with its part meshes (Models/Catalog/{family}_{v}__{part}.stl); null if incomplete.</summary>
        static CatalogModel LoadModel(FamilyJson f, int vId)
        {
            VariantJson v = System.Array.Find(f.variants, x => x.v == vId);
            if (v == null) { Debug.LogError($"[TidyHero] Catalog: {f.family} has no variant {vId}"); return null; }
            var meshes = new List<Mesh>();
            foreach (string part in v.parts)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{CatalogModelDir}/{f.family}_{v.v}__{part}.stl");
                if (mesh) meshes.Add(mesh);
            }
            if (meshes.Count != v.parts.Length) { Debug.LogError($"[TidyHero] Catalog: {f.family}_{v.v} has missing parts, skipped"); return null; }
            return new CatalogModel { f = f, v = v, meshes = meshes, bounds = MeshBounds(meshes) };
        }

        static Bounds RendererBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            foreach (Renderer x in rs) b.Encapsulate(x.bounds);
            return b;
        }
    }
}
