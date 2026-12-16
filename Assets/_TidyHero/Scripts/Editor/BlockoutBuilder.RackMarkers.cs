using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TidyHero.Tidy;
using TidyHero.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Rack markers of the lab's 35 display fixtures, so a player holding an item can match it to its rack at a glance:
    ///   1. a category-pattern band along the header's top edge, above the status LED (one tileable texture per category:
    ///      tech steel + cyan traces, bio mint + cells, chem cream + bubbles, hazard yellow + ink-navy chevrons);
    ///   2. shadow slots: a painted flat silhouette of each slot's own variant on the back plate / riser behind it
    ///      (RackShadowSlots; one shared atlas ShadowSlots.png + one material; hidden while an item has settled there).
    /// (The family plaques with icon + hero emblem that stood on the headers were removed: owner, "başlıklar gerek yok".)
    /// Everything is quads on thin boards with no colliders and no lights: rack lights, cookies, the status LED and
    /// HangRackBars are untouched (markers are added after RackLight). PNGs are rewritten only when their pixels change.
    /// </summary>
    public static partial class BlockoutBuilder
    {
        const string RackMarkerDir = GenDir + "/Textures/RackMarkers";
        enum MarkCat { Tech, Bio, Chem, Hazard }

        static MarkCat CategoryOf(string family) => family switch
        {
            "energy_crystal" or "power_core" => MarkCat.Tech,
            "power_cell" or "specimen_jar" => MarkCat.Bio,
            "serum_vial" or "gadget_capsule" => MarkCat.Chem,
            _ => MarkCat.Hazard,
        };

        /// <summary>The lab families (shadow-atlas order).</summary>
        static readonly string[] MarkFamilies = { "energy_crystal", "power_core", "power_cell", "specimen_jar", "serum_vial", "gadget_capsule", "data_disc" };

        // Category band ground colour (sRGB).
        static Color CatGround(MarkCat c) => c switch
        {
            MarkCat.Tech => Hex("8EA5C4"), MarkCat.Bio => Hex("7ACFAE"), MarkCat.Chem => Hex("EAD7A6"), _ => Hex("E8BE3C"),
        };
        static readonly Color MarkCyan = Hex("3FC3D6"), MarkNavy = Hex("4E4A6E");
        static readonly Color MarkInk = ComicTheme.Ink;

        static object markerKey;                       // the fixtureInfo of the build the textures were made for
        static Texture2D shadowAtlas;
        static readonly Dictionary<MarkCat, Texture2D> bandTex = new();
        static readonly Dictionary<string, Vector4> shadowCells = new();   // "family|group" -> (relMinX, relMinY, side, cellIndex)

        const int ShadowCell = 256, ShadowCols = 8, ShadowRows = 5;

        /// <summary>Category band and shadow slots on one lab fixture (called by PlaceFixture after RackLight).</summary>
        static void RackMarkers(Room r, GameObject go, FixtureInfo info, Renderer led, DisplayFixture fixture)
        {
            if (r.id != "lab" || !led || System.Array.IndexOf(MarkFamilies, info.family) < 0) return;
            EnsureMarkerTextures();
            Transform fx = go.transform;
            Physics.SyncTransforms();
            Material board = M.fixtureBody.TryGetValue(r.id, out Material body) ? body : M.mullion;
            MarkCat cat = CategoryOf(info.family);

            // ---- the header face the status LED sits on, and its top edge ----
            Vector3 ledPos = led.transform.localPosition;
            float frontZ = -info.size.z * 0.5f;
            float zF = ledPos.z + 0.007f;
            float yTop = ledPos.y;
            for (float y = ledPos.y; y < info.size.y + 0.3f; y += 0.005f)
            {
                if (!FrontHit(fx, info, 0f, y, frontZ, out float z) || Mathf.Abs(z - zF) > 0.02f) break;
                yTop = y;
            }
            float xe = 0f;
            for (float x = 0f; x < info.size.x * 0.5f; x += 0.01f)
            {
                if (!FrontHit(fx, info, x, yTop - 0.012f, frontZ, out float z) || Mathf.Abs(z - zF) > 0.02f) break;
                xe = x;
            }
            if (xe < 0.2f) { Debug.LogWarning($"[TidyHero] {go.name}: header too narrow for the category band ({xe:F2} m)"); return; }

            Transform root = Child(fx, "Raf İşaretleri");
            // 1. category band: an 8 mm board along the header's top edge, rising 3 cm above it.
            const float bandH = 0.055f;
            float bandW = Mathf.Min(2f * xe - 0.03f, info.size.x - 0.06f);
            float bandY = yTop - 0.025f + bandH * 0.5f;
            NoShadows(Box("Kategori Şeridi", root, new Vector3(0f, bandY, zF - 0.005f), new Vector3(bandW, bandH, 0.008f), board, collider: false));
            Face("Kategori Deseni", root, new Vector3(0f, bandY, zF - 0.0095f), new Vector2(bandW - 0.006f, bandH - 0.006f),
                 BandMaterial(cat, (bandW - 0.006f) / (bandH - 0.006f) / 4f));

            // 2. shadow slots
            ShadowSlots(fx, info, fixture);
        }

        /// <summary>First hit of a ray from the aisle straight at the fixture (local +Z) on one of its own parts.</summary>
        static bool FrontHit(Transform fx, FixtureInfo info, float x, float y, float frontZ, out float z)
        {
            z = 0f;
            Vector3 from = fx.TransformPoint(new Vector3(x, y, frontZ - 0.6f));
            float best = float.MaxValue;
            foreach (RaycastHit hit in Physics.RaycastAll(from, fx.forward, 0.6f + info.size.z))
                if (hit.collider.transform.IsChildOf(fx) && hit.distance < best) { best = hit.distance; z = fx.InverseTransformPoint(hit.point).z; }
            return best < float.MaxValue;
        }

        static void Face(string name, Transform parent, Vector3 localCenter, Vector2 size, Material mat)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);   // faces -Z (the aisle), UV 0..1
            q.name = name;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = localCenter;
            q.transform.localRotation = Quaternion.identity;
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            q.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(q, StaticEditorFlags.BatchingStatic);
            NoShadows(q);
        }

        static Material BandMaterial(MarkCat cat, float repeats)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(repeats));
            string key = $"band:{cat}:{n}";
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            Material mat = LitMat($"RackMarker_Band_{cat}_{n}", Color.white, 0.2f);
            mat.SetTexture("_BaseMap", bandTex[cat]);
            mat.SetTextureScale("_BaseMap", new Vector2(n, 1f));
            M.gear[key] = mat;
            return mat;
        }

        static Material ShadowSlotMaterial()
        {
            const string key = "rack:shadowslots";
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            // Ink-navy paint, alpha from the atlas (fill ~42 %, edge line ~90 %): darkens any back plate the same way,
            // never black, lit like the plate (transparent, so the ink pass never outlines it).
            Material mat = LitMat("RackMarker_ShadowSlots", Hex("2A2650"), 0f);
            mat.SetTexture("_BaseMap", shadowAtlas);
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            MakeTransparent(mat);
            M.gear[key] = mat;
            return mat;
        }

        // =====================================================================
        // Shadow slots
        // =====================================================================

        /// <summary>
        /// One quad per slot on the surface right behind the item: rays go back (+Z) over the item's front outline from its
        /// middle; the bottom row's surface is the plate, rows up to where it stops (a step riser, a shelf) are free. The
        /// quad sits 1.5 mm in front of the frontmost bit of that surface; where the surface is shorter than the item
        /// (crystal-grandstand and test-tube-rack risers) the silhouette is scaled down to fit, standing on the tread.
        /// </summary>
        static void ShadowSlots(Transform fx, FixtureInfo info, DisplayFixture fixture)
        {
            int n = info.p.Length;
            var corners = new Vector3[n * 4];
            var uvs = new Vector4[n];
            int made = 0, scaled = 0;
            for (int i = 0; i < n; i++)
            {
                int g = info.g[i];
                if (g < 0 || g >= info.groups.Length || !SlotSilhouette(info, g, out Vector2 relMin, out Vector2 relMax, out Vector4 cell, out float zc)) continue;
                Vector3 p = info.p[i];
                float x0 = p.x + relMin.x, x1 = p.x + relMax.x, y0 = p.y + relMin.y, y1 = p.y + relMax.y, zMid = p.z + zc;
                const int nx = 7, ny = 9;
                var hz = new float[ny, nx];
                for (int j = 0; j < ny; j++)
                for (int k = 0; k < nx; k++)
                {
                    float x = Mathf.Lerp(x0, x1, (k + 0.5f) / nx), y = Mathf.Lerp(y0, y1, (j + 0.5f) / ny);
                    hz[j, k] = BackHit(fx, info, new Vector3(x, y, zMid), out float z) ? z : float.NaN;
                }
                // The plate: bottom row with hits, its median depth.
                int j0 = -1;
                float zs = 0f;
                var row = new List<float>(nx);
                for (int j = 0; j < ny && j0 < 0; j++)
                {
                    row.Clear();
                    for (int k = 0; k < nx; k++) if (!float.IsNaN(hz[j, k])) row.Add(hz[j, k]);
                    if (row.Count * 2 < nx) continue;
                    row.Sort();
                    zs = row[row.Count / 2];
                    j0 = j;
                }
                if (j0 < 0) { Debug.LogWarning($"[TidyHero] {fx.name}: no back surface behind slot {i}"); continue; }
                int jTop = j0;
                float zFront = zs;
                for (int j = j0; j < ny; j++)
                {
                    int ok = 0;
                    float rowFront = float.MaxValue;
                    for (int k = 0; k < nx; k++)
                        if (!float.IsNaN(hz[j, k]) && Mathf.Abs(hz[j, k] - zs) < 0.02f) { ok++; rowFront = Mathf.Min(rowFront, hz[j, k]); }
                    if (ok * 2 < nx) break;
                    jTop = j;
                    zFront = Mathf.Min(zFront, rowFront);
                }
                float h = y1 - y0, s = 1f;
                if (jTop < ny - 1)
                {
                    float avail = (jTop + 1f) / ny * h;
                    s = Mathf.Clamp((avail - 0.03f) / h, 0.15f, 1f);
                    scaled++;
                }
                float cx = (x0 + x1) * 0.5f, hw = (x1 - x0) * 0.5f * s, qy0 = y0 + (s < 1f ? 0.006f : 0f), qy1 = qy0 + h * s, qz = zFront - 0.0015f;
                corners[i * 4] = new Vector3(cx - hw, qy0, qz);
                corners[i * 4 + 1] = new Vector3(cx + hw, qy0, qz);
                corners[i * 4 + 2] = new Vector3(cx + hw, qy1, qz);
                corners[i * 4 + 3] = new Vector3(cx - hw, qy1, qz);
                uvs[i] = cell;
                made++;
            }
            if (made == 0) return;

            var go = new GameObject("Raf Gölgeleri");
            go.transform.SetParent(fx, false);
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ShadowSlotMaterial();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var slots = go.AddComponent<RackShadowSlots>();
            var so = new SerializedObject(slots);
            so.FindProperty("fixture").objectReferenceValue = fixture;
            SerializedProperty c = so.FindProperty("corners"), u = so.FindProperty("uvRects");
            c.arraySize = corners.Length;
            for (int i = 0; i < corners.Length; i++) c.GetArrayElementAtIndex(i).vector3Value = corners[i];
            u.arraySize = uvs.Length;
            for (int i = 0; i < uvs.Length; i++) u.GetArrayElementAtIndex(i).vector4Value = uvs[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            if (made < n) Debug.LogWarning($"[TidyHero] {fx.name}: shadow slots for {made} of {n} slots");
            if (fixture.Owner == HeroId.Ember) Debug.Log($"[TidyHero] {info.id}: shadow slots {made}/{n}, {scaled} scaled to fit a riser");
        }

        /// <summary>First hit going back (+Z) from a fixture-local point, on the fixture's own parts.</summary>
        static bool BackHit(Transform fx, FixtureInfo info, Vector3 local, out float z)
        {
            z = 0f;
            float best = float.MaxValue;
            foreach (RaycastHit hit in Physics.RaycastAll(fx.TransformPoint(local), fx.forward, info.size.z + 0.1f))
                if (hit.collider.transform.IsChildOf(fx) && hit.distance < best) { best = hit.distance; z = fx.InverseTransformPoint(hit.point).z; }
            return best < float.MaxValue;
        }

        /// <summary>The cell of group g's silhouette and its outline relative to the slot point (fixture-local x/y; zc = the
        /// item's middle depth).</summary>
        static bool SlotSilhouette(FixtureInfo info, int g, out Vector2 relMin, out Vector2 relMax, out Vector4 uv, out float zc)
        {
            relMin = relMax = Vector2.zero; uv = Vector4.zero; zc = 0f;
            if (!shadowCells.TryGetValue($"{info.family}|{g}", out Vector4 cell)) return false;
            var tri = SlotProjection(info, g, out Bounds rect);
            if (tri == null) return false;
            relMin = new Vector2(rect.min.x, rect.min.y);
            relMax = new Vector2(rect.max.x, rect.max.y);
            zc = rect.center.z;
            float side = cell.z;
            int idx = (int)cell.w, col = idx % ShadowCols, rowI = idx / ShadowCols;
            float W = ShadowCols * ShadowCell, H = ShadowRows * ShadowCell;
            float u0 = (relMin.x - cell.x) / side, u1 = (relMax.x - cell.x) / side, v0 = (relMin.y - cell.y) / side, v1 = (relMax.y - cell.y) / side;
            uv = new Vector4((col + u0) * ShadowCell / W, (rowI + v0) * ShadowCell / H, (col + u1) * ShadowCell / W, (rowI + v1) * ShadowCell / H);
            return true;
        }

        /// <summary>
        /// The item of group g posed in its slot exactly like DisplayFixture.PoseFor (anchor point of the rotated bounds on
        /// the slot point), as 2D triangles in fixture-local x/y relative to the slot point; rect = their 3D bounds.
        /// </summary>
        static List<Vector2> SlotProjection(FixtureInfo info, int g, out Bounds rect)
        {
            rect = default;
            var def = AssetDatabase.LoadAssetAtPath<TidyItemDefinition>($"{CatalogDefDir}/{info.family}_{info.groups[g]}_ember.asset");
            if (!def || def.meshes == null || def.meshes.Length == 0) return null;
            int first = System.Array.IndexOf(info.g, g);
            Quaternion rot = Quaternion.Euler(first >= 0 ? info.r[first] : Vector3.zero) * Quaternion.Euler(info.itemEuler);
            Bounds b = def.bounds;
            Vector3 c = rot * b.center;
            Vector3 e = b.extents, ax = rot * new Vector3(e.x, 0, 0), ay = rot * new Vector3(0, e.y, 0), az = rot * new Vector3(0, 0, e.z);
            var hh = new Vector3(Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x), Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                                 Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
            Vector3 anchor = info.anchor switch { 1 => c + new Vector3(0f, hh.y, 0f), 2 => c + new Vector3(0f, 0f, hh.z), 3 => c, _ => c - new Vector3(0f, hh.y, 0f) };
            var tris = new List<Vector2>();
            bool any = false;
            foreach (Mesh m in def.meshes)
            {
                if (!m) continue;
                Vector3[] v = m.vertices;
                int[] t = m.triangles;
                var q = new Vector3[v.Length];
                for (int k = 0; k < v.Length; k++)
                {
                    q[k] = rot * v[k] - anchor;
                    if (!any) { rect = new Bounds(q[k], Vector3.zero); any = true; } else rect.Encapsulate(q[k]);
                }
                for (int k = 0; k < t.Length; k++) tris.Add(new Vector2(q[t[k]].x, q[t[k]].y));
            }
            return any ? tris : null;
        }

        // =====================================================================
        // Textures
        // =====================================================================

        static void EnsureMarkerTextures()
        {
            if (ReferenceEquals(markerKey, fixtureInfo) && shadowAtlas && bandTex.Count == 4) return;
            markerKey = fixtureInfo;
            Directory.CreateDirectory(RackMarkerDir);
            foreach (MarkCat c in System.Enum.GetValues(typeof(MarkCat))) bandTex[c] = BuildBand(c);
            BuildShadowAtlas();
        }

        /// <summary>Writes a PNG only when its bytes change, then (re)applies the import settings.</summary>
        static Texture2D SaveMarkerPng(string file, Color32[] px, int w, int h, bool repeat)
        {
            string path = $"{RackMarkerDir}/{file}";
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            if (!File.Exists(path) || !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(path), png))
            {
                File.WriteAllBytes(path, png);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            TextureWrapMode wrap = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (imp && (!imp.sRGBTexture || !imp.mipmapEnabled || imp.wrapMode != wrap || imp.npotScale != TextureImporterNPOTScale.None ||
                        imp.alphaSource != TextureImporterAlphaSource.FromInput || imp.anisoLevel != 4 || !imp.alphaIsTransparency))
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.mipmapEnabled = true;
                imp.wrapMode = wrap;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 4;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static string Fm(float n) => n.ToString("0.##", CultureInfo.InvariantCulture);

        // ---------------- category bands ----------------

        /// <summary>A seamless 256 x 64 tile per category (top and bottom ink rims), repeated along the band.</summary>
        static Texture2D BuildBand(MarkCat cat)
        {
            const int S = 256, Hh = 64;
            var v = new VectorCanvas(S, new Vector2(0f, -96f), 256f);
            v.RoundRect(128f, 32f, 260f, 64f, 0f).Fill(CatGround(cat));
            for (int rep = -1; rep <= 1; rep++)
            {
                float o = rep * 256f;
                switch (cat)
                {
                    case MarkCat.Tech:
                        foreach (string d in new[] { $"M {Fm(o)} 22 L {Fm(o + 60)} 22 L {Fm(o + 76)} 38 L {Fm(o + 150)} 38 L {Fm(o + 166)} 22 L {Fm(o + 256)} 22",
                                                     $"M {Fm(o)} 48 L {Fm(o + 100)} 48 L {Fm(o + 112)} 54 L {Fm(o + 200)} 54 L {Fm(o + 212)} 48 L {Fm(o + 256)} 48" })
                            v.Path(d).Stroke(Hex("6E86A8"), 8f).Path(d).Stroke(MarkCyan, 4.5f);
                        foreach (Vector2 c in new Vector2[] { new(o + 60, 22), new(o + 150, 38), new(o + 112, 54), new(o + 212, 48) })
                            v.Circle(c.x, c.y, 6f).Fill(MarkCyan).Stroke(MarkInk, 2.5f);
                        break;
                    case MarkCat.Bio:
                        foreach (Vector3 c in new Vector3[] { new(o + 24, 30, 13), new(o + 76, 38, 10), new(o + 126, 28, 14), new(o + 178, 36, 11), new(o + 226, 30, 12) })
                        {
                            v.Circle(c.x, c.y, c.z).Fill(Hex("A9E6CE")).Stroke(Hex("2E9480"), 3f);
                            v.Circle(c.x + c.z * 0.2f, c.y - c.z * 0.15f, c.z * 0.38f).Fill(Hex("2E9480"));
                        }
                        break;
                    case MarkCat.Chem:
                        foreach (Vector3 c in new Vector3[] { new(o + 20, 36, 10), new(o + 50, 22, 6), new(o + 82, 40, 12), new(o + 122, 24, 7), new(o + 158, 38, 11), new(o + 196, 26, 8), new(o + 230, 40, 9) })
                        {
                            v.Circle(c.x, c.y, c.z).Fill(Hex("F6EEDA")).Stroke(Hex("5B93B8"), 3f);
                            v.Circle(c.x - c.z * 0.35f, c.y - c.z * 0.35f, c.z * 0.25f).Fill(Color.white);
                        }
                        break;
                    default:
                        for (float x = 0f; x < 256f; x += 64f)
                            v.Path($"M {Fm(o + x)} 0 L {Fm(o + x + 26)} 0 L {Fm(o + x + 58)} 32 L {Fm(o + x + 26)} 64 L {Fm(o + x)} 64 L {Fm(o + x + 32)} 32 Z").Fill(MarkNavy);
                        break;
                }
            }
            v.Path("M -10 3 L 266 3").Stroke(MarkInk, 6f);
            v.Path("M -10 61 L 266 61").Stroke(MarkInk, 6f);
            Color32[] px = v.ToPixels();
            var tile = new Color32[S * Hh];
            for (int y = 0; y < Hh; y++) System.Array.Copy(px, (96 + y) * S, tile, y * S, S);
            for (int i = 0; i < tile.Length; i++) tile[i].a = 255;
            return SaveMarkerPng($"Band_{cat}.png", tile, S, Hh, true);
        }

        // ---------------- shadow-slot silhouettes ----------------

        /// <summary>
        /// One 256 px cell per lab family x variant group: the item exactly as it sits in its slot, seen from the aisle
        /// (orthographic, fixture-local x/y), rasterised at 512 and box-filtered down. White, alpha = paint: ~42 % fill with
        /// a ~5 mm ~90 % edge line (the material tints it ink-navy).
        /// </summary>
        static void BuildShadowAtlas()
        {
            shadowCells.Clear();
            int W = ShadowCols * ShadowCell, H = ShadowRows * ShadowCell;
            var atlas = new Color32[W * H];
            for (int i = 0; i < atlas.Length; i++) atlas[i] = new Color32(255, 255, 255, 0);
            int cellIndex = 0;
            foreach (string family in MarkFamilies)
            {
                DemoEntry entry = System.Array.Find(demo, e => e.family == family);
                if (entry == null || !fixtureInfo.TryGetValue(entry.fixture, out FixtureInfo info)) continue;
                for (int g = 0; g < info.groups.Length && cellIndex < ShadowCols * ShadowRows; g++)
                {
                    List<Vector2> tris = SlotProjection(info, g, out Bounds rect);
                    if (tris == null) { Debug.LogWarning($"[TidyHero] Shadow slots: no model for {family} group {g}"); continue; }
                    float side = Mathf.Max(rect.size.x, rect.size.y) * 1.08f;
                    Vector2 min = new Vector2(rect.center.x, rect.center.y) - Vector2.one * side * 0.5f;
                    Color32[] cell = SilhouetteCell(tris, min, side);
                    int col = cellIndex % ShadowCols, row = cellIndex / ShadowCols;
                    for (int y = 0; y < ShadowCell; y++) System.Array.Copy(cell, y * ShadowCell, atlas, (row * ShadowCell + y) * W + col * ShadowCell, ShadowCell);
                    shadowCells[$"{family}|{g}"] = new Vector4(min.x, min.y, side, cellIndex);
                    cellIndex++;
                }
            }
            shadowAtlas = SaveMarkerPng("ShadowSlots.png", atlas, W, H, false);
        }

        static Color32[] SilhouetteCell(List<Vector2> tris, Vector2 min, float side)
        {
            const int S = ShadowCell * 2;
            float scale = S / side;
            var mask = new bool[S * S];
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                Vector2 a = (tris[t] - min) * scale, b = (tris[t + 1] - min) * scale, c = (tris[t + 2] - min) * scale;
                float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                if (Mathf.Abs(area) < 1e-6f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), x1 = Mathf.Min(S - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), y1 = Mathf.Min(S - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                float sgn = Mathf.Sign(area);
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float w0 = ((b.x - a.x) * (py - a.y) - (b.y - a.y) * (px - a.x)) * sgn;
                    float w1 = ((c.x - b.x) * (py - b.y) - (c.y - b.y) * (px - b.x)) * sgn;
                    float w2 = ((a.x - c.x) * (py - c.y) - (a.y - c.y) * (px - c.x)) * sgn;
                    if (w0 >= 0f && w1 >= 0f && w2 >= 0f) mask[y * S + x] = true;
                }
            }
            // Distance (px) from every inside pixel to the outside: two-pass 3-4 chamfer.
            var d = new float[S * S];
            const float Big = 1e6f;
            for (int i = 0; i < d.Length; i++) d[i] = mask[i] ? Big : 0f;
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                int i = y * S + x;
                if (d[i] == 0f) continue;
                float m = d[i];
                if (x == 0 || y == 0) m = 3f;
                else
                {
                    m = Mathf.Min(m, d[i - 1] + 3f);
                    m = Mathf.Min(m, d[i - S] + 3f);
                    m = Mathf.Min(m, d[i - S - 1] + 4f);
                    if (x < S - 1) m = Mathf.Min(m, d[i - S + 1] + 4f);
                }
                d[i] = m;
            }
            for (int y = S - 1; y >= 0; y--)
            for (int x = S - 1; x >= 0; x--)
            {
                int i = y * S + x;
                if (d[i] == 0f) continue;
                float m = d[i];
                if (x == S - 1 || y == S - 1) m = 3f;
                else
                {
                    m = Mathf.Min(m, d[i + 1] + 3f);
                    m = Mathf.Min(m, d[i + S] + 3f);
                    m = Mathf.Min(m, d[i + S + 1] + 4f);
                    if (x > 0) m = Mathf.Min(m, d[i + S - 1] + 4f);
                }
                d[i] = m;
            }
            float line = Mathf.Max(2.5f, 0.005f * scale) * 3f;   // ~5 mm edge line, never under ~1.3 px at 256
            var outPx = new Color32[ShadowCell * ShadowCell];
            for (int y = 0; y < ShadowCell; y++)
            for (int x = 0; x < ShadowCell; x++)
            {
                float a = 0f;
                for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                {
                    float dv = d[(y * 2 + sy) * S + x * 2 + sx];
                    if (dv > 0f) a += dv <= line ? 0.9f : 0.42f;
                }
                outPx[y * ShadowCell + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 0.25f * 255f));
            }
            return outPx;
        }
    }
}
