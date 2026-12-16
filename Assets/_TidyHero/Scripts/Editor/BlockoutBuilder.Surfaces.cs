using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Floor and wall surfaces: generated tileable textures (no imported art) and world-anchored UVs.
    ///
    /// The surfaces are drawn like a printed comic page: flat color fields, one hard shadow tone laid as
    /// Ben-Day halftone dots, hand-inked joints with a slightly uneven line weight, a lighter "bevel" line,
    /// a few hatch strokes for shadow and wear and some ink speckles. Each open room has its own pattern
    /// and colors (its identity, matching its HUD room card); closed rooms share a neutral wall.
    /// Dots and lines are at least ~1.5 texels wide and every pattern is periodic in the tile, so mips
    /// average them into a flat tone at distance instead of shimmering.
    ///
    /// Floors and walls are scaled cubes, so the default cube UVs would stretch a texture differently on
    /// every box. Every Box() with a "world UV" material instead gets its own small cube mesh whose UVs are
    /// the world position in meters, projected along the face's dominant axis (floor: x/z, walls: x/y or
    /// z/y). The material's tiling (1 / tile size) and offset (the grid origin) then give one texel
    /// density everywhere and seams that line up across neighboring boxes of the same material. The meshes
    /// are sub-assets of Generated/Meshes/ArchSurfaces.asset; the materials stay plain URP Lit (SRP
    /// Batcher, shadows, depth-normals for the comic ink pass all unchanged). No normal maps: they would
    /// feed the ink pass's normal edges. Smoothness varies through the albedo alpha (joints are matte).
    /// Glass panes get pane UVs instead (ApplyPaneUv) for the ComicGlass glints.
    ///
    /// The textures are only regenerated when SurfaceTexVersion changes (or a file is missing).
    /// </summary>
    public static partial class BlockoutBuilder
    {
        const string SurfaceTexDir = GenDir + "/Textures/Surfaces";
        const string SurfaceMeshPath = MeshDir + "/ArchSurfaces.asset";
        const int SurfaceTexVersion = 5;
        const int SurfaceAniso = 4;      // floors are seen at glancing angles; 4 keeps them crisp at a lower GPU cost than 8

        static readonly HashSet<Material> worldUvMats = new();
        static Mesh surfaceMeshRoot;
        static int surfaceMeshCount;
        static bool regenSurfaces;

        // Files of earlier texture versions that are no longer generated.
        static readonly string[] ObsoleteSurfaceTextures = { "Floor_HallStone", "Floor_ArmoryPlate", "Floor_GymRubber", "Floor_LabEpoxy", "Wall_Panels" };

        /// <summary>Gives the floor and architecture-wall materials their textures, tiling and grid origin.</summary>
        static void SetupSurfaceMaterials(Mats m)
        {
            worldUvMats.Clear();
            string stamp = SurfaceTexDir + "/version.txt";
            regenSurfaces = !File.Exists(stamp) || File.ReadAllText(stamp).Trim() != SurfaceTexVersion.ToString();
            EnsureFolder(SurfaceTexDir);
            if (regenSurfaces)
                foreach (string old in ObsoleteSurfaceTextures)
                    AssetDatabase.DeleteAsset($"{SurfaceTexDir}/{old}.png");

            // name, px w, px h, tile meters w, h, pixel function
            Texture2D hall = SurfaceTexture("Floor_HallSlabs", 2048, 2048, HallTile, HallTile, (u, v, px) => SlabPixel(u, v, px, HallFloor));
            Texture2D recep = SurfaceTexture("Floor_ReceptionSlabs", 2048, 2048, HallTile, HallTile, (u, v, px) => SlabPixel(u, v, px, ReceptionFloor));
            Texture2D armory = SurfaceTexture("Floor_ArmoryPlates", 2048, 2048, 8f, 8f, ArmoryPlatePixel);
            Texture2D rubber = SurfaceTexture("Floor_GymMat", 2048, 2048, 8f, 8f, GymMatPixel);
            Texture2D lab = SurfaceTexture("Floor_LabTiles", 2048, 2048, 8f, 8f, LabTilePixel);
            Texture2D carpet = SurfaceTexture("Floor_Carpet", 1024, 1024, 2f, 2f, CarpetPixel);
            Texture2D bath = SurfaceTexture("Floor_BathTile", 1024, 1024, 2.4f, 2.4f, BathTilePixel);
            Texture2D walnut = SurfaceTexture("Wall_WalnutPlanks", 1024, 2048, 2.4f, 4.8f, WalnutPlankPixel);
            var walls = new Dictionary<string, Texture2D>();
            foreach (WallStyle s in WallStyles)
                walls[s.id] = SurfaceTexture($"Wall_{s.id}", 2048, 2048, 8f, 8f, (u, v, px) => WallPixel(u, v, px, s));

            if (regenSurfaces) File.WriteAllText(stamp, SurfaceTexVersion.ToString());

            // Grid origins: the hall's slabs start at its west wall (x = -11) and south wall (z = 1), so x = 0
            // and z = 12 (the lounge dais center) are joints. Armory, lab and walls: 2 m grids on odd meters.
            // Lifted a little: item shadows must read on the hall floor (the heap lies on it).
            Surface(m.floorWood, hall, HallTile, HallTile, new Vector2(-11f, 1f), new Color(1.25f, 1.25f, 1.25f), 0.55f);
            Surface(m.floorReception, recep, HallTile, HallTile, new Vector2(-11f, 1f), Color.white, 0.5f);
            Surface(m.floorCarpetBeige, hall, HallTile, HallTile, new Vector2(-11f, 1f), new Color(0.92f, 0.88f, 0.86f), 0.5f);
            Surface(m.floorStone, armory, 8f, 8f, new Vector2(1f, 1f), Color.white, 0.45f);
            Surface(m.floorRubber, rubber, 8f, 8f, Vector2.zero, new Color(1.2f, 1.2f, 1.2f), 0.22f);   // lifted: the gym read muddy
            Surface(m.floorLab, lab, 8f, 8f, new Vector2(1f, 1f), new Color(0.85f, 0.85f, 0.85f), 0.5f);   // a touch darker: contrast for the sun patches
            Surface(m.floorCarpetBlue, carpet, 2f, 2f, Vector2.zero, Color.white, 0.06f);
            Surface(m.floorTile, bath, 2.4f, 2.4f, new Vector2(5f, 23f), Color.white, 0.5f);
            Surface(m.archAccent, walnut, 2.4f, 4.8f, new Vector2(0f, 0f), Color.white, 0.35f);
            foreach (WallStyle s in WallStyles)
                Surface(s.id == "neutral" ? m.archWall : m.roomWall[s.id], walls[s.id], 8f, 8f, new Vector2(1f, 0f), Color.white, 0.25f);
        }

        static void Surface(Material mat, Texture2D tex, float tileU, float tileV, Vector2 origin, Color tint, float smoothness)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", tint);
            mat.SetTextureScale("_BaseMap", new Vector2(1f / tileU, 1f / tileV));
            mat.SetTextureOffset("_BaseMap", new Vector2(-origin.x / tileU, -origin.y / tileV));
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_SmoothnessTextureChannel", 1f); // albedo alpha
            mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(mat);
            worldUvMats.Add(mat);
        }

        /// <summary>Starts a fresh mesh container for this build's world-UV boxes.</summary>
        static void BeginSurfaceMeshes()
        {
            AssetDatabase.DeleteAsset(SurfaceMeshPath);
            surfaceMeshRoot = null;
            surfaceMeshCount = 0;
        }

        // ---------------------------------------------------------------------
        // World-UV cube
        // ---------------------------------------------------------------------

        static readonly Vector3[] CubeNormals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        /// <summary>Replaces the box's cube mesh with a copy whose UVs are world meters (see class summary).</summary>
        static void ApplyWorldUv(GameObject go) => ApplyBoxUv(go, (w, wn) =>
        {
            float ax = Mathf.Abs(wn.x), ay = Mathf.Abs(wn.y), az = Mathf.Abs(wn.z);
            return ay >= ax && ay >= az ? new Vector2(w.x, w.z)
                 : ax >= az ? new Vector2(w.z, w.y)
                 : new Vector2(w.x, w.y);
        });

        /// <summary>
        /// Glass pane UVs for TidyHero/ComicGlass: u = pane coordinate along the box's long horizontal side
        /// (integer part = pane index, panes about 3 m like the mullions of GlassWall), v = height in meters.
        /// </summary>
        static void ApplyPaneUv(GameObject go)
        {
            Bounds b = go.GetComponent<Renderer>().bounds;
            bool alongZ = b.size.z > b.size.x;
            float start = alongZ ? b.min.z : b.min.x, len = alongZ ? b.size.z : b.size.x;
            int panes = Mathf.Max(1, Mathf.RoundToInt(len / 3f));
            float pane = len / panes;
            ApplyBoxUv(go, (w, wn) => new Vector2(((alongZ ? w.z : w.x) - start) / pane, w.y));
        }

        static void ApplyBoxUv(GameObject go, System.Func<Vector3, Vector3, Vector2> uvOf)
        {
            Matrix4x4 l2w = go.transform.localToWorldMatrix;
            var verts = new Vector3[24];
            var normals = new Vector3[24];
            var uvs = new Vector2[24];
            var tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = CubeNormals[f];
                Vector3 a = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;
                Vector3 b = Vector3.Cross(n, a);          // Cross(a, b) = n: clockwise seen from outside
                Vector3 c = n * 0.5f;
                Vector3[] corners = { c - a * 0.5f - b * 0.5f, c + a * 0.5f - b * 0.5f, c + a * 0.5f + b * 0.5f, c - a * 0.5f + b * 0.5f };
                Vector3 wn = l2w.MultiplyVector(n);
                for (int k = 0; k < 4; k++)
                {
                    int i = f * 4 + k;
                    verts[i] = corners[k];
                    normals[i] = n;
                    uvs[i] = uvOf(l2w.MultiplyPoint3x4(corners[k]), wn);
                }
                int t = f * 6, v0 = f * 4;
                tris[t] = v0; tris[t + 1] = v0 + 1; tris[t + 2] = v0 + 2;
                tris[t + 3] = v0; tris[t + 4] = v0 + 2; tris[t + 5] = v0 + 3;
            }

            var mesh = new Mesh { name = $"{go.name}_{surfaceMeshCount++}" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (!surfaceMeshRoot)
            {
                AssetDatabase.CreateAsset(mesh, SurfaceMeshPath);
                surfaceMeshRoot = mesh;
            }
            else AssetDatabase.AddObjectToAsset(mesh, surfaceMeshRoot);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        // ---------------------------------------------------------------------
        // Texture generation
        // ---------------------------------------------------------------------

        /// <summary>u, v: position inside the tile in meters; px: one pixel in meters. Returns sRGB color, alpha = smoothness factor.</summary>
        delegate Color SurfacePixel(float u, float v, float px);

        static Texture2D SurfaceTexture(string name, int w, int h, float tileW, float tileH, SurfacePixel fn)
        {
            string path = $"{SurfaceTexDir}/{name}.png";
            if (regenSurfaces || !File.Exists(path))
            {
                var pixels = new Color32[w * h];
                float px = tileW / w;
                Parallel.For(0, h, y =>
                {
                    for (int x = 0; x < w; x++)
                    {
                        Color c = fn((x + 0.5f) / w * tileW, (y + 0.5f) / h * tileH, px);
                        pixels[y * w + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(c.a));
                    }
                });
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.SetPixels32(pixels);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp)
            {
                bool dirty = imp.textureType != TextureImporterType.Default || !imp.sRGBTexture || !imp.mipmapEnabled ||
                             imp.wrapMode != TextureWrapMode.Repeat || imp.filterMode != FilterMode.Trilinear || imp.anisoLevel != SurfaceAniso ||
                             imp.alphaIsTransparency || imp.alphaSource != TextureImporterAlphaSource.FromInput ||
                             imp.textureCompression != TextureImporterCompression.CompressedHQ || imp.maxTextureSize != 2048;
                if (dirty)
                {
                    imp.textureType = TextureImporterType.Default;
                    imp.sRGBTexture = true;
                    imp.alphaSource = TextureImporterAlphaSource.FromInput;
                    imp.alphaIsTransparency = false;
                    imp.mipmapEnabled = true;
                    imp.mipmapFilter = TextureImporterMipFilter.BoxFilter;
                    imp.wrapMode = TextureWrapMode.Repeat;
                    imp.filterMode = FilterMode.Trilinear;
                    imp.anisoLevel = SurfaceAniso;
                    imp.maxTextureSize = 2048;
                    imp.textureCompression = TextureImporterCompression.CompressedHQ;
                    imp.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------- noise helpers (thread-safe, pure) ----------------

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static int Wrap(int i, int period) => period > 0 ? ((i % period) + period) % period : i;

        /// <summary>Value noise in [0, 1]; periodic with integer periods px, py when they are > 0.</summary>
        static float VNoise(float x, float y, int seed, int px = 0, int py = 0)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = Wrap(x0, px), xb = Wrap(x0 + 1, px), ya = Wrap(y0, py), yb = Wrap(y0 + 1, py);
            float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed), c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float x, float y, int octaves, int seed, int px = 0, int py = 0)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += VNoise(x, y, seed + o * 17, px, py) * amp;
                norm += amp;
                amp *= 0.5f;
                x *= 2f; y *= 2f; px *= 2; py *= 2;
            }
            return sum / norm;
        }

        /// <summary>Periodic fBm over a tile of tw x th meters with about `cellsPerMeter` lattice cells per meter.</summary>
        static float TileFbm(float u, float v, float tw, float th, float cellsPerMeter, int octaves, int seed)
        {
            int cx = Mathf.Max(1, Mathf.RoundToInt(tw * cellsPerMeter)), cy = Mathf.Max(1, Mathf.RoundToInt(th * cellsPerMeter));
            return Fbm(u / tw * cx, v / th * cy, octaves, seed, cx, cy);
        }

        /// <summary>Antialiased coverage of a line of half width halfW at distance d.</summary>
        static float Cov(float d, float halfW, float px) => Mathf.Clamp01((halfW - d) / px + 0.5f);

        /// <summary>Distance to the nearest grid line of a grid with the given spacing.</summary>
        static float GridDist(float u, float spacing)
        {
            float t = u / spacing;
            return Mathf.Abs(t - Mathf.Round(t)) * spacing;
        }

        static Color Gray(float v, float a = 1f) => new(v, v, v, a);
        static Color Mix(Color a, Color b, float t) => a + (b - a) * Mathf.Clamp01(t);
        static Color Hex(string hex, float a = 1f)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            c.a = a;
            return c;
        }
        static Color WithA(Color c, float a) { c.a = a; return c; }

        // ---------------- comic print helpers ----------------

        /// <summary>Comic ink: a deep plum, never pure black (the full-screen ink pass uses a warm brown).</summary>
        static readonly Color Ink = Hex("2A2140", 0.3f);

        /// <summary>
        /// Ben-Day dots on a 45 degree screen. `step` = tile size / an integer (keeps the screen periodic in the
        /// tile); dot spacing = step / sqrt 2. amount = ink area fraction 0..0.7. Returns the dot coverage.
        /// </summary>
        static float Dots(float u, float v, float step, float amount, float px)
        {
            if (amount <= 0.01f) return 0f;
            float a = (u + v) / step, b = (v - u) / step;
            float fa = a - Mathf.Round(a), fb = b - Mathf.Round(b);
            float spacing = step * 0.70710678f;
            float d = Mathf.Sqrt(fa * fa + fb * fb) * spacing;
            float r = Mathf.Sqrt(Mathf.Min(amount, 0.7f) / Mathf.PI) * spacing;
            return Cov(d, r, px);
        }

        /// <summary>Dot screen step for a tile: about `spacing` meters between dots, periodic in `tile`.</summary>
        static float DotStep(float tile, float spacing) => tile / Mathf.Max(1, Mathf.RoundToInt(tile / (spacing * 1.41421356f)));

        /// <summary>Hand-inked line weight: 0.7..1.3 along the line, periodic over the tile (tile * freq integer).</summary>
        static float Wobble(float along, float tile, float freq, int line, int seed)
        {
            int period = Mathf.Max(1, Mathf.RoundToInt(tile * freq));
            return 0.7f + 0.6f * VNoise(along / tile * period, line * 7.31f, seed, period, 0);
        }

        /// <summary>
        /// Sparse short hatch strokes along 45 degree lines (dir = +1 or -1) where `mask` > 0. k = lines per tile
        /// (integer, spacing tile/k/sqrt2), dashesPerTile cuts the lines into strokes, chance = share drawn.
        /// </summary>
        static float Hatch(float u, float v, float tile, int k, int dashesPerTile, float chance, float halfW, float px, int seed)
        {
            float s = (u + v) * k / tile;
            int line = Mathf.FloorToInt(s + 0.5f);
            float dist = Mathf.Abs(s - line) * tile / k * 0.70710678f;
            float t = (u - v) * dashesPerTile / tile;
            int dash = Mathf.FloorToInt(t);
            float lt = t - dash;
            int wl = Wrap(line, k), wd = Wrap(dash, dashesPerTile);
            if (Hash(wl, wd, seed) > chance) return 0f;
            float a = 0.08f + Hash(wl, wd, seed + 1) * 0.25f, b = 0.55f + Hash(wl, wd, seed + 2) * 0.37f;
            float ends = Mathf.Clamp01((lt - a) * 12f) * Mathf.Clamp01((b - lt) * 12f); // tapered stroke ends
            return Cov(dist, halfW * (0.5f + 0.5f * ends), px) * (ends > 0f ? 1f : 0f);
        }

        /// <summary>Random ink speckles: about `perSqm` per square meter, radius ~ r. Cell size must divide the tile.</summary>
        static float Speckle(float u, float v, float cell, float chance, float r, float px, int seed)
        {
            int cx = Mathf.FloorToInt(u / cell), cy = Mathf.FloorToInt(v / cell);
            if (Hash(cx, cy, seed) > chance) return 0f;
            float ox = (0.25f + 0.5f * Hash(cx, cy, seed + 1)) * cell, oy = (0.25f + 0.5f * Hash(cx, cy, seed + 2)) * cell;
            float du = u - cx * cell - ox, dv = v - cy * cell - oy;
            return Cov(Mathf.Sqrt(du * du + dv * dv), r * (0.5f + Hash(cx, cy, seed + 3)), px);
        }

        // =====================================================================
        // Floors
        // =====================================================================

        const float HallSlab = 1.375f;            // 16 slabs across the 22 m hall
        const float HallTile = HallSlab * 4f;

        struct SlabPalette { public Color a, b, shade, light, inlay, inlayInk; public bool shine; }

        // Great Hall: deep slate-violet stone, gold diamonds at the joints (the hall's purple + yellow), a
        // little desaturated so the colorful heap reads on top.
        static readonly SlabPalette HallFloor = new()
        {
            a = Hex("575372", 0.85f), b = Hex("4E4A68", 0.85f), shade = Hex("3D3956", 0.6f), light = Hex("77719A", 0.9f),
            inlay = Hex("D9AE48", 0.7f), inlayInk = Hex("2A2140", 0.3f), shine = true,
        };

        // Reception: warm cream stone with walnut diamonds.
        static readonly SlabPalette ReceptionFloor = new()
        {
            a = Hex("C7AA7C", 0.8f), b = Hex("BDA073", 0.8f), shade = Hex("9C7F55", 0.55f), light = Hex("E0C99F", 0.85f),
            inlay = Hex("8A5638", 0.6f), inlayInk = Hex("3A2330", 0.3f), shine = true,
        };

        static Color SlabPixel(float u, float v, float px, SlabPalette p)
        {
            const float S = HallSlab, T = HallTile;
            int ix = Mathf.FloorToInt(u / S), iy = Mathf.FloorToInt(v / S);
            float lu = u - ix * S, lv = v - iy * S;
            Color c = ((ix + iy) & 1) == 0 ? p.a : p.b;

            // Hard-edged shadow tone in dots along the south and east edges (a comic bevel).
            float edgeS = lv, edgeE = S - lu;
            float bevel = Mathf.Clamp01(1f - Mathf.Min(edgeS, edgeE) / 0.22f);
            float step = DotStep(T, 0.024f);
            // Big soft "shadow shapes" of dots wandering across the floor (breaks the tile repetition).
            float blot = Mathf.Clamp01((TileFbm(u, v, T, T, 0.9f, 3, 101) - 0.56f) * 3.2f);
            float dotAmount = Mathf.Max(bevel * bevel * 0.5f, blot * 0.32f);
            c = Mix(c, p.shade, Dots(u, v, step, dotAmount, px));

            // Polished-floor shine: two light diagonal streaks on some slabs.
            if (p.shine && Hash(ix, iy, 12) < 0.3f)
            {
                float q = lu + lv;
                float c0 = 0.6f + Hash(ix, iy, 13) * 0.9f;
                float shine = Mathf.Max(Cov(Mathf.Abs(q - c0), 0.05f, px), Cov(Mathf.Abs(q - c0 - 0.16f), 0.014f, px) * 0.8f);
                shine *= Mathf.Clamp01(Mathf.Min(lu, lv, S - lu, S - lv) / 0.12f);
                c = Mix(c, p.light, shine * 0.75f);
            }

            // Wear: a few hatch strokes near one corner of some slabs.
            if (Hash(ix, iy, 14) < 0.22f)
            {
                float cu = Hash(ix, iy, 15) < 0.5f ? lu : S - lu, cv = Hash(ix, iy, 16) < 0.5f ? lv : S - lv;
                float corner = Mathf.Clamp01(1f - Mathf.Sqrt(cu * cu + cv * cv) / 0.45f);
                if (corner > 0f) c = Mix(c, p.shade, Hatch(u, v, T, 180, 60, 0.75f, 0.0035f, px, 17) * Mathf.Clamp01(corner * 2.5f));
            }

            // Ink speckles.
            c = Mix(c, Ink, Speckle(u, v, T / 64f, 0.07f, 0.004f, px, 18) * 0.8f);

            // Light bevel line inside the north and west edges.
            float dl = Mathf.Min(S - lv, lu);
            c = Mix(c, p.light, Cov(Mathf.Abs(dl - 0.016f), 0.0045f, px) * 0.85f);

            // Hand-inked joints.
            float dh = Mathf.Min(lv, S - lv), dvv = Mathf.Min(lu, S - lu);
            float wh = Wobble(u, T, 3f, Wrap(Mathf.RoundToInt(v / S), 4), 19), wv = Wobble(v, T, 3f, Wrap(Mathf.RoundToInt(u / S), 4), 20);
            float joint = Mathf.Max(Cov(dh, 0.0055f * wh, px), Cov(dvv, 0.0055f * wv, px));
            c = Mix(c, Ink, joint * 0.92f);

            // Diamond inlay where four slabs meet.
            float gu = GridDist(u, S), gv = GridDist(v, S);
            float dd = gu + gv;
            c = Mix(c, p.inlayInk, Cov(Mathf.Abs(dd - 0.052f), 0.006f, px));
            c = Mix(c, p.inlay, Cov(dd, 0.047f, px));
            c = Mix(c, p.light, Cov(dd, 0.014f, px) * 0.6f);
            return c;
        }

        // ---------------- Armor Gallery: steel plates with rivets ----------------

        static Color ArmoryPlatePixel(float u, float v, float px)
        {
            const float P = 2f, T = 8f;
            int ix = Mathf.FloorToInt(u / P), iy = Mathf.FloorToInt(v / P);
            float lu = u - ix * P, lv = v - iy * P;
            Color fill = Hex("5A6E9A", 0.7f), alt = Hex("55688F", 0.7f), shade = Hex("44557A", 0.5f), light = Hex("7A8EBA", 0.8f);
            Color c = Hash(ix, iy, 21) < 0.5f ? fill : alt;

            float step = DotStep(T, 0.026f);
            float bevel = Mathf.Clamp01(1f - Mathf.Min(lv, P - lu) / 0.3f);
            float blot = Mathf.Clamp01((TileFbm(u, v, T, T, 0.8f, 3, 401) - 0.55f) * 3f);
            c = Mix(c, shade, Dots(u, v, step, Mathf.Max(bevel * bevel * 0.5f, blot * 0.3f), px));

            // Brushed steel: sparse long strokes in the plate direction.
            float brush = Hatch(u, v, T, 90, 24, 0.18f, 0.003f, px, 402);
            c = Mix(c, light, brush * 0.6f);

            // Scuff hatching in some plate corners.
            if (Hash(ix, iy, 23) < 0.3f)
            {
                float corner = Mathf.Clamp01(1f - Mathf.Sqrt(lu * lu + (P - lv) * (P - lv)) / 0.6f);
                c = Mix(c, shade, Hatch(u, v, T, 260, 80, 0.7f, 0.0035f, px, 403) * Mathf.Clamp01(corner * 2.2f));
            }
            c = Mix(c, Ink, Speckle(u, v, T / 96f, 0.06f, 0.004f, px, 404) * 0.8f);

            // Rivets: four in the corners and one in the middle of each edge.
            const float inset = 0.09f, r = 0.022f;
            float bu = Mathf.Min(Mathf.Abs(lu - inset), Mathf.Abs(lu - (P - inset)), Mathf.Abs(lu - P * 0.5f));
            float bv = Mathf.Min(Mathf.Abs(lv - inset), Mathf.Abs(lv - (P - inset)), Mathf.Abs(lv - P * 0.5f));
            bool onEdge = Mathf.Abs(lu - P * 0.5f) > 0.2f || Mathf.Abs(lv - P * 0.5f) > 0.2f; // no rivet in the plate center
            if (onEdge && (Mathf.Abs(lu - inset) < 0.05f || Mathf.Abs(lu - (P - inset)) < 0.05f || Mathf.Abs(lv - inset) < 0.05f || Mathf.Abs(lv - (P - inset)) < 0.05f))
            {
                float bd = Mathf.Sqrt(bu * bu + bv * bv);
                c = Mix(c, Hex("9AA3B9", 0.8f), Cov(bd, r, px));
                c = Mix(c, Ink, Cov(Mathf.Abs(bd - r), 0.004f, px));
            }

            // Inked seams with a light chamfer line on the north/west side.
            c = Mix(c, light, Cov(Mathf.Abs(Mathf.Min(P - lv, lu) - 0.02f), 0.005f, px) * 0.8f);
            float dh = Mathf.Min(lv, P - lv), dvv = Mathf.Min(lu, P - lu);
            float wh = Wobble(u, T, 3f, Wrap(Mathf.RoundToInt(v / P), 4), 405), wv = Wobble(v, T, 3f, Wrap(Mathf.RoundToInt(u / P), 4), 406);
            c = Mix(c, Ink, Mathf.Max(Cov(dh, 0.0065f * wh, px), Cov(dvv, 0.0065f * wv, px)) * 0.92f);

            // Red inlay lines along every second joint (every 4 m), inked edges: the armory's red accent.
            float ad = Mathf.Min(GridDist(u, 4f), GridDist(v, 4f));
            c = Mix(c, Ink, Cov(ad, 0.024f, px) * 0.9f);
            return Mix(c, Hex("C4453A", 0.6f), Cov(ad, 0.017f, px));
        }

        // ---------------- Training Hall: 1 m rubber mat tiles, printed in color dots ----------------

        static Color GymMatPixel(float u, float v, float px)
        {
            const float P = 1f, T = 8f;
            int ix = Mathf.FloorToInt(u / P), iy = Mathf.FloorToInt(v / P);
            float lu = u - ix * P, lv = v - iy * P;
            Color fill = Hex("7C4C4A", 0.85f), alt = Hex("744645", 0.85f), shade = Hex("583436", 0.6f), fleck = Hex("A16A5E", 0.8f);
            Color c = ((ix + iy) & 1) == 0 ? fill : alt;

            // Rubber granules as a light dot screen, broken up by large noise.
            float step = DotStep(T, 0.03f);
            float g = TileFbm(u, v, T, T, 1.2f, 3, 501);
            c = Mix(c, fleck, Dots(u + step * 0.25f, v, step, 0.12f + 0.12f * g, px) * 0.85f);

            // Shadow tone along the south/east bevel and in blotches.
            float bevel = Mathf.Clamp01(1f - Mathf.Min(lv, P - lu) / 0.14f);
            float blot = Mathf.Clamp01((TileFbm(u, v, T, T, 0.7f, 3, 502) - 0.58f) * 3f);
            c = Mix(c, shade, Dots(u, v, step, Mathf.Max(bevel * bevel * 0.55f, blot * 0.28f), px));

            // Scuffs: hatch clusters.
            float scuff = Mathf.Clamp01((TileFbm(u, v, T, T, 1.5f, 2, 503) - 0.66f) * 5f);
            c = Mix(c, shade, Hatch(u, v, T, 300, 90, 0.6f, 0.0035f, px, 504) * scuff);
            c = Mix(c, Ink, Speckle(u, v, T / 128f, 0.05f, 0.0035f, px, 505) * 0.7f);

            // Seams.
            c = Mix(c, Hex("9A6460", 0.8f), Cov(Mathf.Abs(Mathf.Min(P - lv, lu) - 0.012f), 0.004f, px) * 0.7f);
            float dh = Mathf.Min(lv, P - lv), dvv = Mathf.Min(lu, P - lu);
            float wh = Wobble(u, T, 4f, Wrap(Mathf.RoundToInt(v / P), 8), 506), wv = Wobble(v, T, 4f, Wrap(Mathf.RoundToInt(u / P), 8), 507);
            return Mix(c, Ink, Mathf.Max(Cov(dh, 0.005f * wh, px), Cov(dvv, 0.005f * wv, px)) * 0.9f);
        }

        // ---------------- Laboratory: light teal tiles, technical grid, hex cells, cyan lines ----------------

        static Color LabTilePixel(float u, float v, float px)
        {
            const float P = 2f, T = 8f;
            int ix = Mathf.FloorToInt(u / P), iy = Mathf.FloorToInt(v / P);
            float lu = u - ix * P, lv = v - iy * P;
            Color fill = Hex("8FB7B1", 0.9f), alt = Hex("88B0AA", 0.9f), grid = Hex("6E9C96", 0.7f), shade = Hex("6B948E", 0.6f), light = Hex("B5D6D0", 0.9f);
            Color c = Hash(ix, iy, 41) < 0.5f ? fill : alt;

            // Hex cells on some tiles (the lab's hexagon motif): thin lines of a 0.25 m hex grid.
            if (Hash(ix, iy, 42) < 0.35f)
            {
                float hd = HexEdgeDist(lu - P * 0.5f, lv - P * 0.5f, 0.125f);
                float inner = Mathf.Clamp01(1f - Mathf.Max(Mathf.Abs(lu - P * 0.5f), Mathf.Abs(lv - P * 0.5f)) / 0.85f);
                c = Mix(c, grid, Cov(hd, 0.003f, px) * Mathf.Clamp01(inner * 4f) * 0.8f);
            }

            // Fine technical grid every 0.5 m with small cross marks at the nodes.
            float gd = Mathf.Min(GridDist(u, 0.5f), GridDist(v, 0.5f));
            c = Mix(c, grid, Cov(gd, 0.0025f, px) * 0.6f);
            float nu = GridDist(u, 0.5f), nv = GridDist(v, 0.5f);
            float cross = Mathf.Max(Cov(nu, 0.004f, px) * Cov(nv, 0.035f, px), Cov(nv, 0.004f, px) * Cov(nu, 0.035f, px));
            c = Mix(c, Ink, cross * 0.6f);

            float step = DotStep(T, 0.024f);
            float bevel = Mathf.Clamp01(1f - Mathf.Min(lv, P - lu) / 0.22f);
            float blot = Mathf.Clamp01((TileFbm(u, v, T, T, 0.8f, 3, 601) - 0.6f) * 3f);
            c = Mix(c, shade, Dots(u, v, step, Mathf.Max(bevel * bevel * 0.45f, blot * 0.25f), px));
            c = Mix(c, Ink, Speckle(u, v, T / 96f, 0.04f, 0.0035f, px, 602) * 0.6f);

            // Tile joints.
            c = Mix(c, light, Cov(Mathf.Abs(Mathf.Min(P - lv, lu) - 0.016f), 0.0045f, px) * 0.85f);
            float dh = Mathf.Min(lv, P - lv), dvv = Mathf.Min(lu, P - lu);
            float wh = Wobble(u, T, 3f, Wrap(Mathf.RoundToInt(v / P), 4), 603), wv = Wobble(v, T, 3f, Wrap(Mathf.RoundToInt(u / P), 4), 604);
            c = Mix(c, Ink, Mathf.Max(Cov(dh, 0.0055f * wh, px), Cov(dvv, 0.0055f * wv, px)) * 0.88f);

            // Cyan accent lines along every second joint (every 4 m), inked edges.
            float ad = Mathf.Min(GridDist(u, 4f), GridDist(v, 4f));
            c = Mix(c, Ink, Cov(ad, 0.02f, px) * 0.9f);
            return Mix(c, Hex("3FB6C2", 1f), Cov(ad, 0.013f, px));
        }

        /// <summary>Distance to the edges of a pointy-top hexagon grid with the given cell radius.</summary>
        static float HexEdgeDist(float x, float y, float r)
        {
            // Axial hex grid: cell size r (center to corner). Find nearest center, then distance to its edge.
            float w = Mathf.Sqrt(3f) * r, h = 1.5f * r;
            int row = Mathf.FloorToInt(y / h);
            float best = float.MaxValue, second = float.MaxValue;
            for (int dr = -1; dr <= 1; dr++)
            {
                int rr = row + dr;
                float offset = (rr & 1) == 0 ? 0f : w * 0.5f;
                int col = Mathf.FloorToInt((x - offset) / w);
                for (int dc = -1; dc <= 1; dc++)
                {
                    float cx = (col + dc) * w + offset + w * 0.5f, cy = rr * h + r * 0.5f;
                    float d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (d < best) { second = best; best = d; }
                    else if (d < second) second = d;
                }
            }
            // Half the difference of the two nearest center distances ~ distance to the shared edge.
            return (Mathf.Sqrt(second) - Mathf.Sqrt(best)) * 0.5f;
        }

        // ---------------- Command Center (closed): blue loop carpet ----------------

        static Color CarpetPixel(float u, float v, float px)
        {
            const float T = 2f;
            Color c = Hex("3E5288", 0.6f);
            float step = DotStep(T, 0.02f);
            float n = TileFbm(u, v, T, T, 4f, 3, 701);
            c = Mix(c, Hex("2E3E6C", 0.6f), Dots(u, v, step, 0.15f + n * 0.25f, px));
            float stripe = Cov(GridDist(v, 0.25f), 0.006f, px);
            return Mix(c, Hex("5A6CA2", 0.6f), stripe * 0.5f);
        }

        // ---------------- Restroom (closed): 60 cm light tiles ----------------

        static Color BathTilePixel(float u, float v, float px)
        {
            const float P = 0.6f, T = 2.4f;
            int ix = Mathf.FloorToInt(u / P), iy = Mathf.FloorToInt(v / P);
            float lu = u - ix * P, lv = v - iy * P;
            Color c = Hash(ix, iy, 61) < 0.5f ? Hex("D9D6E4") : Hex("D2CFDE");
            float bevel = Mathf.Clamp01(1f - Mathf.Min(lv, P - lu) / 0.08f);
            c = Mix(c, Hex("AFAAC4", 0.7f), Dots(u, v, DotStep(T, 0.02f), bevel * bevel * 0.5f, px));
            float d = Mathf.Min(Mathf.Min(lu, P - lu), Mathf.Min(lv, P - lv));
            return Mix(c, Ink, Cov(d, 0.004f, px) * 0.85f);
        }

        // =====================================================================
        // Walls: 2 m x 4 m panels per room style (v = height above the floor in meters)
        // =====================================================================

        class WallStyle
        {
            public string id;
            public Color fill, light, shade;
            public (float y0, float y1, Color color)[] bands = new (float, float, Color)[0];
            public bool rivets, techGrid;
        }

        /// <summary>One wall style per open room (ids = room ids) + "neutral" for everything else.</summary>
        static readonly WallStyle[] WallStyles =
        {
            // Great Hall: muted royal violet with a gold rail.
            new() { id = "hall", fill = Hex("7666A0"), light = Hex("9A8CC2"), shade = Hex("554879"),
                    bands = new[] { (1.02f, 1.1f, Hex("DDB04A")), (1.16f, 1.185f, Hex("DDB04A")) } },
            // Reception: warm cream with a walnut dado rail and a gold line.
            new() { id = "reception", fill = Hex("E2CC9C"), light = Hex("F3E4C2"), shade = Hex("B7996A"),
                    bands = new[] { (0.98f, 1.12f, Hex("8A5A3C")), (1.17f, 1.195f, Hex("D9A840")) } },
            // Armor Gallery: steel blue plates, rivets along the joints, a red stripe.
            new() { id = "armory", fill = Hex("6F8CC0"), light = Hex("97B0DA"), shade = Hex("4F6B9E"), rivets = true,
                    bands = new[] { (0f, 0.14f, Hex("C4453A")), (0.92f, 1.24f, Hex("C4453A")), (1.3f, 1.34f, Hex("E7B04A")) } },
            // Training Hall: warm peach with an orange + yellow sports stripe.
            new() { id = "training", fill = Hex("D9A57C"), light = Hex("EEC6A3"), shade = Hex("AD7655"),
                    bands = new[] { (0.95f, 1.13f, Hex("E07A3A")), (1.13f, 1.24f, Hex("EBBE4A")) } },
            // Laboratory: pale mint with a technical grid, a teal and a green line.
            new() { id = "lab", fill = Hex("A4CFC6"), light = Hex("C7E7E0"), shade = Hex("76A59D"), techGrid = true,
                    bands = new[] { (1.05f, 1.15f, Hex("2F9C9B")), (1.19f, 1.215f, Hex("6BBA5C")) } },
            // Closed rooms, elevator shaft side: lavender grey.
            new() { id = "neutral", fill = Hex("9A94B2"), light = Hex("BAB5CD"), shade = Hex("726C8F") },
        };

        static Color WallPixel(float u, float v, float px, WallStyle s)
        {
            const float PW = 2f, PH = 4f, T = 8f;   // tall panels: rooms (4 m) show only vertical joints, the hall one row joint
            int ix = Mathf.FloorToInt(u / PW), iy = Mathf.FloorToInt(v / PH);
            float lu = u - ix * PW, lv = v - iy * PH;
            float tone = 1f + (Hash(ix, iy, 71) - 0.5f) * 0.05f;
            Color c = s.fill * tone;
            c.a = 1f;

            if (s.techGrid)
            {
                float gd = Mathf.Min(GridDist(lu, 0.5f), GridDist(v, 0.5f));
                c = Mix(c, s.shade, Cov(gd, 0.0025f, px) * 0.45f);
            }

            float step = DotStep(T, 0.028f);
            // Shadow tone in dots: contact shadow over the floor, under the ceiling line, right of each joint,
            // plus large soft blotches so the 8 m tile doesn't repeat visibly.
            float floorShade = Mathf.Clamp01(1f - v / 0.85f);
            float ceilShade = Mathf.Clamp01((v - 3.55f) / 0.45f) * (v < 4f ? 1f : 0f);
            float jointShade = Mathf.Clamp01(1f - lu / 0.12f);
            float blot = Mathf.Clamp01((TileFbm(u, v, T, T, 0.6f, 3, 901) - 0.6f) * 3f);
            float amount = Mathf.Max(Mathf.Max(floorShade * floorShade * 0.55f, ceilShade * 0.3f), Mathf.Max(jointShade * jointShade * 0.4f, blot * 0.22f));
            c = Mix(c, s.shade, Dots(u, v, step, amount, px));

            // Hatching in the lower corners of some panels.
            if (Hash(ix, iy, 72) < 0.45f && v < 1.6f)
            {
                float k = Mathf.Clamp01(1f - Mathf.Sqrt(lu * lu * 0.6f + v * v) / 1.1f);
                c = Mix(c, s.shade, Hatch(u, v, T, 200, 50, 0.8f, 0.0035f, px, 73) * Mathf.Clamp01(k * 2f));
            }
            c = Mix(c, Ink, Speckle(u, v, T / 80f, 0.05f, 0.0045f, px, 74) * 0.7f);

            // Color bands (rails / stripes) with inked edges and a light top line.
            foreach (var (y0, y1, col) in s.bands)
            {
                float inBand = Cov(Mathf.Abs(v - (y0 + y1) * 0.5f), (y1 - y0) * 0.5f, px);
                c = Mix(c, col, inBand);
                c = Mix(c, Color.Lerp(col, Color.white, 0.35f), Cov(Mathf.Abs(v - (y1 - 0.012f)), 0.0035f, px) * inBand * 0.8f);
                float edge = Mathf.Min(Mathf.Abs(v - y0), Mathf.Abs(v - y1));
                c = Mix(c, Ink, Cov(edge, 0.0045f * Wobble(u, T, 2f, Mathf.RoundToInt(y0 * 10f), 75), px) * 0.9f);
            }

            // Rivets along the vertical joints.
            if (s.rivets)
            {
                float ru = Mathf.Min(Mathf.Abs(lu - 0.07f), Mathf.Abs(lu - (PW - 0.07f)));
                float rv = GridDist(v - 0.2f, 0.4f);
                float rd = Mathf.Sqrt(ru * ru + rv * rv);
                c = Mix(c, s.light, Cov(rd, 0.016f, px));
                c = Mix(c, Ink, Cov(Mathf.Abs(rd - 0.016f), 0.0035f, px) * 0.9f);
            }

            // Lit top edge of each panel, light line left of each joint, then the inked groove.
            c = Mix(c, s.light, Cov(Mathf.Abs(PH - lv - 0.014f), 0.0045f, px) * 0.9f);
            c = Mix(c, s.light, Cov(Mathf.Abs(PW - lu - 0.014f), 0.0045f, px) * 0.8f);
            float dVert = Mathf.Min(lu, PW - lu), dHorz = Mathf.Min(lv, PH - lv);
            float w = dVert < dHorz ? Wobble(v, T, 3f, Wrap(Mathf.RoundToInt(u / PW), 4), 76) : Wobble(u, T, 3f, Wrap(Mathf.RoundToInt(v / PH), 2), 77);
            return Mix(c, Ink, Cov(Mathf.Min(dVert, dHorz), 0.0065f * w, px) * 0.92f);
        }

        // ---------------- Accent wall: vertical walnut planks, drawn ----------------

        static Color WalnutPlankPixel(float u, float v, float px)
        {
            const float PW = 0.2f, TileH = 4.8f, TileW = 2.4f;
            int ip = Mathf.FloorToInt(u / PW);
            float lu = u - ip * PW;
            int vp = 12;                                   // periodic lattice along v (the planks run across the tile edge)
            float t = v / TileH;

            Color fill = Hash(ip, 0, 81) < 0.5f ? Hex("8A5A3C", 0.8f) : Hex("82543A", 0.8f);
            Color grainCol = Hex("6A4029", 0.7f), light = Hex("A8754F", 0.85f);
            // Drawn grain: contour lines of a warped field (like an inker's wood grain).
            float warp = Fbm(lu * 8f + ip * 3.3f, t * vp, 3, 1001 + ip, 0, vp);
            float field = lu * 22f + warp * 3.2f + ip * 1.7f;
            float g = Mathf.Abs(field - Mathf.Round(field)) / 22f;      // meters to the nearest grain line
            float grainW = 0.0028f * (0.6f + 0.8f * Fbm(lu * 4f, t * vp * 2f, 2, 1003 + ip, 0, vp * 2));
            Color c = Mix(fill, grainCol, Cov(g, grainW, px) * 0.8f);

            // Shadow dots on the right side of each plank.
            c = Mix(c, grainCol, Dots(u, v, DotStep(TileW, 0.022f), Mathf.Clamp01(1f - (PW - lu) / 0.05f) * 0.4f, px));
            c = Mix(c, light, Cov(Mathf.Abs(lu - 0.012f), 0.003f, px) * 0.7f);

            // One end joint per plank per tile at a random height.
            float joint = Hash(ip, 1, 82) * TileH;
            float jd = Mathf.Abs(v - joint);
            jd = Mathf.Min(jd, TileH - jd);
            c = Mix(c, Ink, Cov(jd, 0.004f, px) * 0.85f);
            // Gaps between planks.
            float d = Mathf.Min(lu, PW - lu);
            return Mix(c, Ink, Cov(d, 0.0045f, px) * 0.9f);
        }
    }
}
