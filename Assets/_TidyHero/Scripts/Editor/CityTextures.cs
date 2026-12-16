using System.IO;
using UnityEditor;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Generates the city's tiling textures as PNG assets:
    /// curtain-wall facades (albedo + metallic/smoothness), roof concrete and an 80 m road-grid cell.
    /// </summary>
    public static class CityTextures
    {
        public const string Dir = "Assets/_TidyHero/Generated/Textures";

        // Facade tile = 4 panels x 4 floors.
        public const float PanelWidth = 3f;
        public const float FloorHeight = 4f;
        public const float FacadeTileWidth = PanelWidth * 4f;   // 12 m
        public const float FacadeTileHeight = FloorHeight * 4f; // 16 m

        // Road tile = one city cell: road centerlines on the tile edges.
        public const float CellSize = 80f;
        public const float RoadHalfWidth = 10f;
        public const float SidewalkOuter = 14f;

        public struct FacadeStyle
        {
            public string name;
            public Color glass, spandrel, mullion;
            public int mullionPx;   // vertical fin thickness
            public bool punched;    // stone/concrete wall with punched windows instead of full glass
            public float glassMetallic, glassSmoothness;
        }

        public static readonly FacadeStyle[] FacadeStyles =
        {
            new() { name = "Facade_GlassBlue", glass = new Color(0.30f, 0.46f, 0.62f), spandrel = new Color(0.20f, 0.28f, 0.38f), mullion = new Color(0.62f, 0.65f, 0.7f), mullionPx = 5, glassMetallic = 0.55f, glassSmoothness = 0.94f },
            new() { name = "Facade_GlassTeal", glass = new Color(0.30f, 0.55f, 0.56f), spandrel = new Color(0.86f, 0.87f, 0.86f), mullion = new Color(0.82f, 0.84f, 0.85f), mullionPx = 4, glassMetallic = 0.5f, glassSmoothness = 0.93f },
            new() { name = "Facade_GlassBronze", glass = new Color(0.46f, 0.37f, 0.27f), spandrel = new Color(0.25f, 0.2f, 0.16f), mullion = new Color(0.3f, 0.24f, 0.18f), mullionPx = 10, glassMetallic = 0.6f, glassSmoothness = 0.92f },
            new() { name = "Facade_Stone", glass = new Color(0.22f, 0.27f, 0.32f), spandrel = new Color(0.78f, 0.74f, 0.67f), mullion = new Color(0.7f, 0.66f, 0.6f), mullionPx = 22, punched = true, glassMetallic = 0.3f, glassSmoothness = 0.9f },
        };

        public static string AlbedoPath(string name) => $"{Dir}/{name}.png";
        public static string MaskPath(string name) => $"{Dir}/{name}_MS.png";
        public const string RoofPath = Dir + "/Roof.png";
        public const string RoadPath = Dir + "/RoadCell.png";
        public const string CloudNoisePath = Dir + "/CloudNoise.png";

        public static void GenerateAll()
        {
            Directory.CreateDirectory(Dir);
            foreach (FacadeStyle style in FacadeStyles) Facade(style);
            Roof();
            Road();
            CloudNoise();
            AssetDatabase.Refresh();
            Configure(CloudNoisePath, false, 1);

            foreach (FacadeStyle style in FacadeStyles)
            {
                Configure(AlbedoPath(style.name), true, 8);
                Configure(MaskPath(style.name), false, 8);
            }
            Configure(RoofPath, true, 4);
            Configure(RoadPath, true, 16);
        }

        // ---------------- Facades ----------------

        static void Facade(FacadeStyle s)
        {
            const int size = 512, cell = size / 4; // 128 px per panel and per floor
            var albedo = new Color32[size * size];
            var mask = new Color32[size * size];

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int col = x / cell, row = y / cell;
                int lx = x % cell, ly = y % cell;
                float rnd = Hash(col * 7 + 3, row * 13 + 5);
                Color c;
                float metallic, smooth;

                bool spandrelBand = ly < 20;               // slab edge at each floor
                bool fin = lx < s.mullionPx / 2 || lx >= cell - s.mullionPx / 2;
                bool transom = ly is >= 20 and < 23 || ly >= cell - 2;

                if (s.punched)
                {
                    bool window = lx >= s.mullionPx && lx < cell - s.mullionPx && ly >= 26 && ly < cell - 14;
                    if (window)
                    {
                        float v = (ly - 26f) / (cell - 40f);
                        c = Color.Lerp(s.glass * 0.85f, s.glass * 1.35f, v);
                        if (rnd > 0.7f) c = Color.Lerp(c, new Color(0.85f, 0.75f, 0.55f), 0.35f); // warm lit room
                        metallic = s.glassMetallic; smooth = s.glassSmoothness;
                    }
                    else
                    {
                        c = s.spandrel * (0.93f + 0.07f * Noise(x, y));
                        if (ly is >= 22 and < 26) c *= 0.82f; // sill shadow
                        metallic = 0f; smooth = 0.2f;
                    }
                }
                else if (fin || transom)
                {
                    c = s.mullion * (0.95f + 0.05f * Noise(x, y));
                    metallic = 0.8f; smooth = 0.6f;
                }
                else if (spandrelBand)
                {
                    c = s.spandrel * (0.96f + 0.04f * Noise(x, y));
                    metallic = 0.5f; smooth = 0.75f;
                }
                else
                {
                    // Glass: sky reflection gradient + per-pane variation + a few lit interiors.
                    float v = (ly - 23f) / (cell - 25f);
                    c = Color.Lerp(s.glass * 0.8f, s.glass * 1.3f + new Color(0.06f, 0.07f, 0.08f), v);
                    c *= 0.92f + 0.16f * rnd;
                    if (rnd > 0.82f) c = Color.Lerp(c, new Color(0.9f, 0.82f, 0.62f), 0.25f);
                    // Faint diagonal streak, like a reflection.
                    if (Mathf.Repeat(lx + ly * 0.6f + rnd * 60f, 90f) < 10f) c *= 1.08f;
                    metallic = s.glassMetallic; smooth = s.glassSmoothness;
                }

                int i = y * size + x;
                albedo[i] = c;
                mask[i] = new Color(metallic, 0f, 0f, smooth);
            }

            Save(AlbedoPath(s.name), size, albedo);
            Save(MaskPath(s.name), size, mask);
        }

        // ---------------- Roof ----------------

        static void Roof()
        {
            const int size = 256;
            var px = new Color32[size * size];
            var baseColor = new Color(0.55f, 0.55f, 0.54f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = 0.88f + 0.12f * Noise(x, y) + 0.05f * Noise(x / 8, y / 8);
                Color c = baseColor * n;
                if (x % 64 < 2 || y % 64 < 2) c *= 0.85f; // panel seams
                px[y * size + x] = c;
            }
            Save(RoofPath, size, px);
        }

        // ---------------- Road cell ----------------

        static void Road()
        {
            const int size = 1024;
            float m = CellSize / size; // meters per pixel
            var px = new Color32[size * size];

            var asphalt = new Color(0.2f, 0.2f, 0.21f);
            var paint = new Color(0.92f, 0.92f, 0.88f);
            var yellow = new Color(0.93f, 0.76f, 0.25f);
            var sidewalk = new Color(0.7f, 0.68f, 0.64f);
            var curb = new Color(0.82f, 0.8f, 0.76f);
            var plaza = new Color(0.74f, 0.69f, 0.6f);

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float wx = (x + 0.5f) * m, wz = (y + 0.5f) * m;
                float dx = Mathf.Min(wx, CellSize - wx); // distance to the road running along z
                float dz = Mathf.Min(wz, CellSize - wz); // distance to the road running along x
                bool roadAlongX = dz < RoadHalfWidth;
                bool roadAlongZ = dx < RoadHalfWidth;
                float grain = 0.9f + 0.1f * Noise(x, y);
                Color c;

                if (roadAlongX && roadAlongZ)
                {
                    c = asphalt * grain;
                }
                else if (roadAlongX || roadAlongZ)
                {
                    float across = roadAlongX ? dz : dx;      // distance from road centerline
                    float along = roadAlongX ? wx : wz;        // position along the road
                    float toCross = roadAlongX ? dx : dz;      // distance to the crossing road's centerline
                    c = asphalt * grain;

                    bool crosswalk = toCross > RoadHalfWidth + 0.5f && toCross < SidewalkOuter - 0.3f && across < RoadHalfWidth - 0.6f
                                     && Mathf.Repeat(across, 1f) < 0.5f;
                    bool centerLine = across > 0.1f && across < 0.25f;
                    bool laneDash = Mathf.Abs(across - 3.5f) < 0.08f && Mathf.Repeat(along, 9f) < 3f && toCross > SidewalkOuter;
                    bool edgeLine = Mathf.Abs(across - (RoadHalfWidth - 0.6f)) < 0.08f && toCross > SidewalkOuter;
                    // Gentle tire wear down each lane.
                    if (Mathf.Abs(across - 1.75f) < 0.6f || Mathf.Abs(across - 5.25f) < 0.6f) c *= 0.94f;

                    if (crosswalk) c = paint * grain;
                    else if (centerLine && toCross > SidewalkOuter) c = yellow * grain;
                    else if (laneDash || edgeLine) c = paint * grain;
                }
                else if (dx < SidewalkOuter || dz < SidewalkOuter)
                {
                    float d = Mathf.Min(dx, dz);
                    c = d < RoadHalfWidth + 0.3f ? curb : sidewalk * grain;
                    float ax = Mathf.Repeat(wx, 1f), az = Mathf.Repeat(wz, 1f);
                    if (ax < 0.04f || az < 0.04f) c *= 0.88f; // paver joints
                }
                else
                {
                    c = plaza * grain;
                    float ax = Mathf.Repeat(wx, 2f), az = Mathf.Repeat(wz, 2f);
                    if (ax < 0.05f || az < 0.05f) c *= 0.9f;
                }

                px[y * size + x] = c;
            }
            Save(RoadPath, size, px);
        }

        // ---------------- Cloud noise (sky) ----------------

        /// <summary>
        /// Seamlessly tiling noise for the sky (linear, not color):
        /// R, G = two independent soft fbm fields (used as a 2D warp vector),
        /// B = billowy fbm (puffy shapes), A = fine detail for cloud edges.
        /// </summary>
        static void CloudNoise()
        {
            const int size = 256;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float r = TiledFbm(u, v, 4, 4, 11);
                float g = TiledFbm(u, v, 4, 4, 37);
                float b = 1f - Mathf.Abs(TiledFbm(u, v, 6, 4, 73) * 2f - 1f); // billows
                float a = TiledFbm(u, v, 16, 3, 101);
                px[y * size + x] = new Color(r, g, b, a);
            }
            Save(CloudNoisePath, size, px);
        }

        /// <summary>Value-noise fbm that wraps every whole texture (period cells at the base octave).</summary>
        static float TiledFbm(float u, float v, int period, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += TiledValueNoise(u * period, v * period, period, seed + o * 17) * amp;
                norm += amp;
                period *= 2;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        static float TiledValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int X0 = Mod(x0, period), X1 = Mod(x0 + 1, period), Y0 = Mod(y0, period), Y1 = Mod(y0 + 1, period);
            float a = Hash(X0 + seed * 131, Y0 - seed * 71), b = Hash(X1 + seed * 131, Y0 - seed * 71);
            float c = Hash(X0 + seed * 131, Y1 - seed * 71), d = Hash(X1 + seed * 131, Y1 - seed * 71);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static int Mod(int a, int m) => ((a % m) + m) % m;

        // ---------------- Helpers ----------------

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / (float)uint.MaxValue;
            }
        }

        static float Noise(int x, int y) => Hash(x, y);

        static void Save(string path, int size, Color32[] pixels)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static void Configure(string path, bool sRGB, int aniso)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) return;
            importer.sRGBTexture = sRGB;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = aniso;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }
    }
}
