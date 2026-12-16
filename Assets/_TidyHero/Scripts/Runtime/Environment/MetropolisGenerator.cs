using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Environment
{
    /// <summary>
    /// Procedural metropolis around the HQ tower: a road grid of 80 m cells, glass towers on every
    /// block (podiums, setbacks, twins, clusters), cars in the lanes and trees on the sidewalks.
    /// Everything is merged into a handful of meshes, one per material.
    /// </summary>
    public static class MetropolisGenerator
    {
        public struct Settings
        {
            public int seed;
            public float groundY;          // street level (the HQ floor is at y = 0)
            public float cellSize;         // block + road pitch
            public Vector2 gridOrigin;     // world x/z of one road centerline intersection
            public float roadHalfWidth;
            public float sidewalkOuter;    // distance from road centerline to block edge
            public int cellRadius;         // cells generated in each direction
            public Rect reserved;          // world x/z area kept free for the HQ tower
            public int facadeStyles;
            public float facadeTileWidth, facadeTileHeight, roofTile;
            public Color[] carPalette;
            public float carRadius, treeRadius;
            public Rect[] flightLanes;     // world x/z areas whose buildings stay below laneMaxTop (sky creature flyby lanes)
            public float laneMaxTop;

            public static Settings Default => new()
            {
                seed = 2026,
                groundY = -170f,
                cellSize = 80f,
                gridOrigin = new Vector2(40f, 50f),
                roadHalfWidth = 10f,
                sidewalkOuter = 14f,
                cellRadius = 18,
                reserved = Rect.MinMaxRect(-40f, -30f, 40f, 50f),
                facadeStyles = 4,
                facadeTileWidth = 12f,
                facadeTileHeight = 16f,
                roofTile = 20f,
                carPalette = new[]
                {
                    new Color(0.95f, 0.78f, 0.22f), new Color(0.95f, 0.78f, 0.22f), // taxis
                    new Color(0.92f, 0.92f, 0.9f), new Color(0.12f, 0.12f, 0.13f), new Color(0.75f, 0.2f, 0.18f),
                    new Color(0.22f, 0.38f, 0.65f), new Color(0.66f, 0.68f, 0.7f), new Color(0.3f, 0.45f, 0.35f),
                },
                carRadius = 720f,
                treeRadius = 700f,
            };
        }

        public class Result
        {
            public Mesh[] facades;   // one per facade style
            public Mesh roofs;
            public Mesh ground;
            public Mesh traffic;      // all cars, animated by the Traffic shader (color in vertex color, lane data in UV1)
            public readonly List<Vector3> explosionAnchors = new(); // points on tall facades, for world events
            public readonly List<Vector3> explosionNormals = new();
            public readonly List<Bounds> buildingBoxes = new();     // every building mass, for line-of-sight checks
            public Mesh treeTrunks, treeCanopies;
        }

        class Builder
        {
            public readonly List<Vector3> v = new(), n = new();
            public readonly List<Vector2> uv = new();
            public readonly List<int> t = new();
            public readonly List<Color32> colors = new();
            public readonly List<Vector4> lane = new();

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetUVs(0, uv);
                if (colors.Count == v.Count) mesh.SetColors(colors);
                if (lane.Count == v.Count) mesh.SetUVs(1, lane);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                if (uv.Count > 0) mesh.RecalculateTangents();
                return mesh;
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                // a-b-c-d clockwise as seen from the front.
                int s = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                for (int i = 0; i < 4; i++) n.Add(normal);
                uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
                t.Add(s); t.Add(s + 1); t.Add(s + 2);
                t.Add(s); t.Add(s + 2); t.Add(s + 3);
            }
        }

        // ================================================================
        // Public API
        // ================================================================

        public static Result Generate(Settings s)
        {
            var rng = new System.Random(s.seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            var facades = new Builder[s.facadeStyles];
            for (int i = 0; i < facades.Length; i++) facades[i] = new Builder();
            var roofs = new Builder();

            float blockHalf = s.cellSize * 0.5f - s.sidewalkOuter; // 26 m
            var anchors = new List<Vector3>(); // rooftop centers of towers
            var boxes = new List<Bounds>();
            boxSink = boxes;

            for (int cx = -s.cellRadius; cx <= s.cellRadius; cx++)
            for (int cz = -s.cellRadius; cz <= s.cellRadius; cz++)
            {
                // Block center sits halfway between road centerlines.
                var center = new Vector2(
                    s.gridOrigin.x + (cx + 0.5f) * s.cellSize,
                    s.gridOrigin.y + (cz + 0.5f) * s.cellSize);
                float dist = center.magnitude;
                if (dist > s.cellRadius * s.cellSize) continue;
                if (s.reserved.Overlaps(Rect.MinMaxRect(center.x - blockHalf, center.y - blockHalf, center.x + blockHalf, center.y + blockHalf)))
                    continue;

                // Height profile: lower right next to the HQ (keeps the street view open), a dense core, a softer edge.
                float minH, maxH;
                if (dist < 170f) { minH = 30f; maxH = 120f; }
                else if (dist < 600f) { minH = 70f; maxH = 260f; }
                else { minH = 40f; maxH = 170f; }

                int style = rng.Next(s.facadeStyles);
                double layout = rng.NextDouble();
                float baseY = s.groundY;
                // Flight lanes: buildings here are squashed (never re-rolled), so the rest of the city stays identical.
                bool inLane = InLane(s, Rect.MinMaxRect(center.x - blockHalf, center.y - blockHalf, center.x + blockHalf, center.y + blockHalf));
                float LaneSquash(float top) => inLane && top > s.laneMaxTop ? (s.laneMaxTop - baseY) / (top - baseY) : 1f;

                if (layout < 0.4)
                {
                    // Single tower, sometimes on a podium, sometimes with setbacks.
                    float w = R(30f, 2f * blockHalf - 2f), d = R(30f, 2f * blockHalf - 2f);
                    float h = R(minH, maxH);
                    if (dist > 170f && rng.NextDouble() < 0.12) h += R(60f, 140f); // landmark towers
                    squash = LaneSquash(baseY + h + 6f);
                    Tower(facades[style], roofs, s, new Vector2(center.x, center.y), w, d, baseY, h, rng, R);
                    anchors.Add(new Vector3(center.x, baseY + h * squash, center.y));
                    squash = 1f;
                }
                else if (layout < 0.75)
                {
                    // Two towers side by side.
                    bool alongX = rng.NextDouble() < 0.5;
                    for (int k = 0; k < 2; k++)
                    {
                        float off = (k == 0 ? -1f : 1f) * blockHalf * 0.5f;
                        var c = alongX ? new Vector2(center.x + off, center.y) : new Vector2(center.x, center.y + off);
                        float w = alongX ? R(18f, blockHalf - 2f) : R(30f, 2f * blockHalf - 4f);
                        float d = alongX ? R(30f, 2f * blockHalf - 4f) : R(18f, blockHalf - 2f);
                        int st = rng.NextDouble() < 0.6 ? style : rng.Next(s.facadeStyles);
                        float h = R(minH, maxH);
                        squash = LaneSquash(baseY + h + 6f);
                        Tower(facades[st], roofs, s, c, w, d, baseY, h, rng, R);
                        anchors.Add(new Vector3(c.x, baseY + h * squash, c.y));
                        squash = 1f;
                    }
                }
                else
                {
                    // Four mid-rise buildings.
                    for (int k = 0; k < 4; k++)
                    {
                        var c = new Vector2(
                            center.x + ((k & 1) == 0 ? -1f : 1f) * blockHalf * 0.5f,
                            center.y + ((k & 2) == 0 ? -1f : 1f) * blockHalf * 0.5f);
                        float w = R(16f, blockHalf - 3f), d = R(16f, blockHalf - 3f);
                        int st = rng.Next(s.facadeStyles);
                        float top = baseY + R(minH * 0.5f, maxH * 0.55f);
                        float uo = R(0f, 50f);
                        squash = LaneSquash(top);
                        Box(facades[st], roofs, s, c, w * 0.5f, d * 0.5f, baseY, top, uo);
                        squash = 1f;
                    }
                }
            }

            var result = new Result
            {
                facades = new Mesh[facades.Length],
                roofs = roofs.ToMesh("City_Roofs"),
                ground = Ground(s),
            };
            for (int i = 0; i < facades.Length; i++) result.facades[i] = facades[i].ToMesh($"City_Facade_{i}");

            boxSink = null;
            result.buildingBoxes.AddRange(boxes);
            foreach (Vector3 a in anchors)
            {
                result.explosionAnchors.Add(a);
                result.explosionNormals.Add(Vector3.up);
            }

            result.traffic = Traffic(s, rng);
            Trees(s, rng, out result.treeTrunks, out result.treeCanopies);
            return result;
        }

        /// <summary>A plain building mass with facade UVs, e.g. the HQ tower body under the playable floor.</summary>
        public static Mesh BuildingMass(string name, IList<Rect> footprints, float bottomY, float topY, Settings s)
        {
            var facade = new Builder();
            foreach (Rect r in footprints)
                FittedBox(facade, s, r, bottomY, topY);
            return facade.ToMesh(name);
        }

        /// <summary>
        /// Facade UVs fitted to one specific building: every side starts and ends on a mullion
        /// (a whole number of panels, stretched by a few cm at most), and the top edge lands
        /// exactly on a floor-slab band, so the texture sits on the building instead of being cut.
        /// </summary>
        static void FittedBox(Builder facade, Settings s, Rect r, float y0, float y1)
        {
            const int panelsPerTile = 4;
            const float slabBand = 20f / 512f; // spandrel height inside the 512 px facade tile
            float panelWidth = s.facadeTileWidth / panelsPerTile;

            var corners = new[]
            {
                new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin),
                new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax),
            };
            float V(float y) => (y - y1) / s.facadeTileHeight + slabBand;

            for (int i = 0; i < 4; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % 4];
                Vector2 dir = (b - a).normalized;
                var normal = new Vector3(dir.y, 0f, -dir.x);
                int panels = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / panelWidth));
                float u1 = panels / (float)panelsPerTile;

                facade.Quad(
                    new Vector3(a.x, y0, a.y), new Vector3(a.x, y1, a.y), new Vector3(b.x, y1, b.y), new Vector3(b.x, y0, b.y),
                    normal,
                    new Vector2(0f, V(y0)), new Vector2(0f, V(y1)), new Vector2(u1, V(y1)), new Vector2(u1, V(y0)));
            }
        }

        // ================================================================
        // Buildings
        // ================================================================

        static void Tower(Builder facade, Builder roof, Settings s, Vector2 c, float w, float d, float baseY, float h,
                          System.Random rng, System.Func<float, float, float> R)
        {
            float uOff = Mathf.Round(R(0f, 8f)) * s.facadeTileWidth / 4f;
            double kind = rng.NextDouble();

            if (kind < 0.3 && h > 80f)
            {
                // Podium + slimmer tower.
                float podiumH = Mathf.Round(R(3f, 6f)) * 4f;
                Box(facade, roof, s, c, w * 0.5f, d * 0.5f, baseY, baseY + podiumH, uOff);
                Box(facade, roof, s, c, w * 0.34f, d * 0.34f, baseY + podiumH, baseY + h, uOff);
            }
            else if (kind < 0.6 && h > 100f)
            {
                // Two setbacks.
                float h1 = Snap(h * R(0.45f, 0.6f)), h2 = Snap(h * R(0.75f, 0.88f));
                Box(facade, roof, s, c, w * 0.5f, d * 0.5f, baseY, baseY + h1, uOff);
                Box(facade, roof, s, c, w * 0.4f, d * 0.4f, baseY + h1, baseY + h2, uOff);
                Box(facade, roof, s, c, w * 0.3f, d * 0.3f, baseY + h2, baseY + h, uOff);
            }
            else
            {
                Box(facade, roof, s, c, w * 0.5f, d * 0.5f, baseY, baseY + Snap(h), uOff);
            }

            // Rooftop plant room.
            if (rng.NextDouble() < 0.6)
            {
                float top = baseY + Snap(h);
                Box(roof, roof, s, c + new Vector2(R(-3f, 3f), R(-3f, 3f)), R(3f, 7f), R(3f, 7f), top, top + R(3f, 6f), 0f);
            }
        }

        static float Snap(float h) => Mathf.Max(8f, Mathf.Round(h / 4f) * 4f);

        /// <summary>Axis-aligned box: four facade sides (UVs wrap continuously around the building) and a roof.</summary>
        static List<Bounds> boxSink; // collects building masses while Generate runs

        static float squash = 1f; // < 1 while a building in a flight lane is generated (heights scaled from street level)

        static bool InLane(Settings s, Rect block)
        {
            if (s.flightLanes == null) return false;
            foreach (Rect r in s.flightLanes) if (r.Overlaps(block)) return true;
            return false;
        }

        static void Box(Builder facade, Builder roof, Settings s, Vector2 c, float hx, float hz, float y0, float y1, float uOffset, bool includeRoof = true)
        {
            if (squash < 1f)
            {
                y0 = s.groundY + (y0 - s.groundY) * squash;
                y1 = s.groundY + (y1 - s.groundY) * squash;
            }
            boxSink?.Add(new Bounds(new Vector3(c.x, (y0 + y1) * 0.5f, c.y), new Vector3(hx * 2f, y1 - y0, hz * 2f)));
            // Corners counter-clockwise seen from above (x right, z up).
            var corners = new[]
            {
                new Vector2(c.x - hx, c.y - hz), new Vector2(c.x + hx, c.y - hz),
                new Vector2(c.x + hx, c.y + hz), new Vector2(c.x - hx, c.y + hz),
            };
            float v0 = (y0 - s.groundY) / s.facadeTileHeight;
            float v1 = (y1 - s.groundY) / s.facadeTileHeight;
            float u = uOffset / s.facadeTileWidth;

            for (int i = 0; i < 4; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % 4];
                Vector2 dir = (b - a).normalized;
                var normal = new Vector3(dir.y, 0f, -dir.x); // right-hand side = outside
                float len = Vector2.Distance(a, b) / s.facadeTileWidth;

                facade.Quad(
                    new Vector3(a.x, y0, a.y), new Vector3(a.x, y1, a.y), new Vector3(b.x, y1, b.y), new Vector3(b.x, y0, b.y),
                    normal,
                    new Vector2(u, v0), new Vector2(u, v1), new Vector2(u + len, v1), new Vector2(u + len, v0));
                u += len;
            }

            if (!includeRoof) return;
            Vector2 Ruv(Vector2 p) => p / s.roofTile;
            roof.Quad(
                new Vector3(corners[0].x, y1, corners[0].y), new Vector3(corners[3].x, y1, corners[3].y),
                new Vector3(corners[2].x, y1, corners[2].y), new Vector3(corners[1].x, y1, corners[1].y),
                Vector3.up, Ruv(corners[0]), Ruv(corners[3]), Ruv(corners[2]), Ruv(corners[1]));
        }

        // ================================================================
        // Streets
        // ================================================================

        static Mesh Ground(Settings s)
        {
            var b = new Builder();
            float half = (s.cellRadius + 2) * s.cellSize;
            Vector2 UV(float x, float z) => new((x - s.gridOrigin.x) / s.cellSize, (z - s.gridOrigin.y) / s.cellSize);
            float y = s.groundY;
            b.Quad(new Vector3(-half, y, -half), new Vector3(-half, y, half), new Vector3(half, y, half), new Vector3(half, y, -half),
                Vector3.up, UV(-half, -half), UV(-half, half), UV(half, half), UV(half, -half));
            return b.ToMesh("City_Ground");
        }

        /// <summary>
        /// Every car in the city in one mesh. Each vertex stores its car's lane data in UV1
        /// (direction x/z, start offset along the direction, lane speed) for the Traffic shader to animate.
        /// Right-hand traffic: two lanes each way, the inner lanes a bit faster.
        /// </summary>
        static Mesh Traffic(Settings s, System.Random rng)
        {
            var b = new Builder();
            int lines = Mathf.CeilToInt(s.carRadius / s.cellSize);
            float[] lanes = { -5.25f, -1.75f, 1.75f, 5.25f };
            var cabinColor = new Color32(38, 46, 56, 255);

            for (int axis = 0; axis < 2; axis++)
            for (int k = -lines; k <= lines; k++)
            {
                float roadCenter = (axis == 0 ? s.gridOrigin.y : s.gridOrigin.x) + k * s.cellSize;

                foreach (float lane in lanes)
                {
                    // Road along x: south side drives east. Road along z: east side drives north.
                    Vector2 dir = axis == 0 ? new Vector2(lane < 0f ? 1f : -1f, 0f) : new Vector2(0f, lane > 0f ? 1f : -1f);
                    bool inner = Mathf.Abs(lane) < 3f;
                    float speed = inner ? 12f + (float)rng.NextDouble() * 4f : 8f + (float)rng.NextDouble() * 3f;

                    float along = -s.carRadius + (float)rng.NextDouble() * 20f;
                    while (along < s.carRadius)
                    {
                        bool bus = rng.NextDouble() < 0.05;
                        float length = bus ? 11f : 4.4f, width = bus ? 2.5f : 1.85f;
                        Vector3 pos = axis == 0
                            ? new Vector3(along + length * 0.5f, s.groundY, roadCenter + lane)
                            : new Vector3(roadCenter + lane, s.groundY, along + length * 0.5f);
                        float s0 = pos.x * dir.x + pos.z * dir.y;
                        var laneData = new Vector4(dir.x, dir.y, s0, speed);

                        Vector3 size = axis == 0 ? new Vector3(length, 0f, width) : new Vector3(width, 0f, length);
                        if (bus)
                        {
                            // Livery from the position, never from rng: the rest of the traffic stays identical.
                            int hash = Mathf.Abs(Mathf.RoundToInt(pos.x * 7.3f + pos.z * 13.1f));
                            AddBus(b, pos, dir, length, width, BusLiveries[hash % BusLiveries.Length], laneData);
                        }
                        else
                        {
                            Color32 body = s.carPalette[rng.Next(s.carPalette.Length)];
                            AddCarBox(b, pos + Vector3.up * 0.55f, new Vector3(size.x, 0.8f, size.z), body, laneData);
                            Vector3 cabin = axis == 0 ? new Vector3(length * 0.5f, 0.55f, width * 0.9f) : new Vector3(width * 0.9f, 0.55f, length * 0.5f);
                            AddCarBox(b, pos + Vector3.up * 1.22f, cabin, cabinColor, laneData);
                        }
                        along += length + 9f + (float)rng.NextDouble() * 45f;
                    }
                }
            }
            return b.ToMesh("City_Traffic");
        }

        /// <summary>City bus liveries: (body, belt stripe). Saturday-morning colours, never neon.</summary>
        static readonly (Color32 body, Color32 stripe)[] BusLiveries =
        {
            (new Color32(206, 72, 56, 255), new Color32(242, 226, 196, 255)),   // tomato red, cream belt
            (new Color32(236, 168, 48, 255), new Color32(64, 70, 92, 255)),     // school-bus amber, navy belt
            (new Color32(52, 146, 150, 255), new Color32(236, 236, 228, 255)),  // teal, white belt
            (new Color32(70, 112, 186, 255), new Color32(240, 198, 70, 255)),   // city blue, yellow belt
        };

        static readonly Color32 BusGlass = new(44, 58, 82, 255), BusDoor = new(32, 40, 58, 255), BusTyre = new(34, 34, 40, 255),
            BusSkirt = new(66, 66, 78, 255), BusRoof = new(236, 236, 230, 255), BusAc = new(196, 202, 210, 255),
            BusSign = new(255, 196, 70, 255), BusHead = new(255, 246, 220, 255), BusTail = new(206, 44, 44, 255);

        /// <summary>
        /// A city bus out of boxes (the old one was one blue block): tyres, dark skirt + bumpers, body, belt stripe,
        /// a window band split by pillars with a big windscreen, two doors on the curb (right) side, white roof with
        /// an AC pod and hatch, a lit destination sign, head and tail lights. Seen mostly from 170 m above, so the
        /// roof and the window band carry the read.
        /// </summary>
        static void AddBus(Builder b, Vector3 pos, Vector2 dir2, float L, float W, (Color32 body, Color32 stripe) livery, Vector4 lane)
        {
            Vector3 f = new(dir2.x, 0f, dir2.y), r = new(dir2.y, 0f, -dir2.x);
            float hl = L * 0.5f;
            // along (+ = front), up (from the street), across (+ = right/curb), sizes in the same local frame.
            void Part(float a, float y, float c, float sa, float sy, float sc, Color32 col)
            {
                Vector3 center = pos + f * a + Vector3.up * y + r * c;
                Vector3 size = new(Mathf.Abs(f.x) * sa + Mathf.Abs(r.x) * sc, sy, Mathf.Abs(f.z) * sa + Mathf.Abs(r.z) * sc);
                AddCarBox(b, center, size, col, lane);
            }

            // Tyres stick out a bit at both sides (one box per axle).
            foreach (float axle in new[] { hl - 2.5f, -hl + 2.9f })
                Part(axle, 0.5f, 0f, 1.0f, 1.0f, W + 0.08f, BusTyre);
            Part(0f, 0.48f, 0f, L, 0.36f, W - 0.04f, BusSkirt);                 // skirt between the wheels
            Part(hl + 0.04f, 0.5f, 0f, 0.14f, 0.3f, W - 0.1f, BusSkirt);        // front bumper
            Part(-hl - 0.04f, 0.5f, 0f, 0.14f, 0.3f, W - 0.1f, BusSkirt);       // rear bumper
            Part(0f, 1.05f, 0f, L, 0.8f, W, livery.body);                       // lower body
            Part(0f, 1.36f, 0f, L + 0.03f, 0.16f, W + 0.03f, livery.stripe);    // belt stripe
            Part(0f, 2.0f, 0f, L - 0.06f, 1.1f, W - 0.06f, BusGlass);           // window band (incl. windscreen + rear window)
            // Window pillars along both sides, a clear windscreen up front.
            for (float a = -hl + 0.15f; a < hl - 1.2f; a += 1.45f)
                Part(a, 2.0f, 0f, 0.16f, 1.1f, W, livery.body);
            // The windscreen and the rear window run up to the roof line, so from above (the player sees the street from
            // 170 m) a dark band marks both ends; the roof itself is a lighter body colour with a white AC pod.
            float r0 = -hl + 0.4f, r1 = hl - 0.7f, rc = (r0 + r1) * 0.5f, rl = r1 - r0;
            Part((hl + r1) * 0.5f, 2.15f, 0f, hl - r1 - 0.06f, 1.4f, W - 0.06f, BusGlass);    // windscreen
            Part((-hl + r0) * 0.5f, 2.15f, 0f, r0 + hl - 0.06f, 1.4f, W - 0.06f, BusGlass);   // rear window
            foreach (float side in new[] { -1f, 1f })
                Part(hl - 0.08f, 2.15f, side * (W * 0.5f - 0.08f), 0.16f, 1.4f, 0.16f, livery.body); // windscreen corner posts
            Part(rc, 2.7f, 0f, rl, 0.3f, W, livery.body);                       // above the windows
            Part(hl + 0.01f, 2.68f, 0f, 0.06f, 0.2f, W * 0.72f, BusSign);       // destination sign
            Color32 roof = Color32.Lerp(livery.body, BusRoof, 0.3f);
            Part(rc, 2.89f, 0f, rl - 0.1f, 0.08f, W - 0.2f, roof);              // roof
            Part(0.4f, 3.08f, 0f, 2.6f, 0.3f, W * 0.64f, BusRoof);              // AC pod
            Part(-3.0f, 2.96f, 0f, 0.9f, 0.06f, 0.9f, BusAc);                   // roof hatches
            Part(hl - 2.0f, 2.96f, 0f, 0.7f, 0.06f, 0.7f, BusAc);
            // Doors on the curb side: front (ahead of the front axle) and middle.
            foreach (float d in new[] { hl - 0.85f, 0.2f })
                Part(d, 1.45f, W * 0.5f + 0.015f, 1.15f, 2.1f, 0.03f, BusDoor);
            // Head and tail lights.
            foreach (float side in new[] { -1f, 1f })
            {
                Part(hl + 0.02f, 0.82f, side * (W * 0.5f - 0.32f), 0.05f, 0.18f, 0.34f, BusHead);
                Part(-hl - 0.02f, 1.05f, side * (W * 0.5f - 0.2f), 0.05f, 0.5f, 0.2f, BusTail);
            }
        }

        static void AddCarBox(Builder b, Vector3 center, Vector3 size, Color32 color, Vector4 lane)
        {
            int start = b.v.Count;
            SolidBox(b, center, size);
            for (int i = start; i < b.v.Count; i++)
            {
                b.colors.Add(color);
                b.lane.Add(lane);
            }
        }

        static void Trees(Settings s, System.Random rng, out Mesh trunks, out Mesh canopies)
        {
            var trunk = new Builder();
            var canopy = new Builder();
            int lines = Mathf.CeilToInt(s.treeRadius / s.cellSize);
            float sideOffset = (s.roadHalfWidth + s.sidewalkOuter) * 0.5f + 0.5f;

            for (int axis = 0; axis < 2; axis++)
            for (int k = -lines; k <= lines; k++)
            {
                float roadCenter = (axis == 0 ? s.gridOrigin.y : s.gridOrigin.x) + k * s.cellSize;
                float crossOrigin = axis == 0 ? s.gridOrigin.x : s.gridOrigin.y;
                foreach (float side in new[] { -sideOffset, sideOffset })
                {
                    for (float along = -s.treeRadius; along < s.treeRadius; along += 11f)
                    {
                        float toCross = Mathf.Abs(Mathf.Repeat(along - crossOrigin + s.cellSize * 0.5f, s.cellSize) - s.cellSize * 0.5f);
                        if (toCross < s.sidewalkOuter + 3f) continue;
                        Vector3 pos = axis == 0
                            ? new Vector3(along, s.groundY, roadCenter + side)
                            : new Vector3(roadCenter + side, s.groundY, along);
                        if (new Vector2(pos.x, pos.z).magnitude > s.treeRadius || s.reserved.Contains(new Vector2(pos.x, pos.z))) continue;

                        float scale = 0.8f + (float)rng.NextDouble() * 0.5f;
                        SolidBox(trunk, pos + Vector3.up * 1.6f * scale, new Vector3(0.35f, 3.2f, 0.35f) * scale);
                        Octahedron(canopy, pos + Vector3.up * 4.8f * scale, new Vector3(2.6f, 2.4f, 2.6f) * scale);
                    }
                }
            }
            trunks = trunk.ToMesh("City_TreeTrunks");
            canopies = canopy.ToMesh("City_TreeCanopies");
        }

        // ================================================================
        // Primitive helpers
        // ================================================================

        static readonly Vector3[] SideNormals = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up };

        static void SolidBox(Builder b, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            foreach (Vector3 nrm in SideNormals)
            {
                Vector3 u = Mathf.Abs(nrm.x) > 0.5f ? Vector3.forward : Vector3.right;
                Vector3 w = Vector3.Cross(nrm, u);
                float hn = Ext(nrm, h), hu = Ext(u, h), hw = Ext(w, h);
                Vector3 c = center + nrm * hn;
                // (c - u - w), (c - u + w), (c + u + w), (c + u - w) reversed for clockwise winding.
                b.Quad(c - u * hu - w * hw, c + u * hu - w * hw, c + u * hu + w * hw, c - u * hu + w * hw, nrm,
                    Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            }
        }

        static float Ext(Vector3 axis, Vector3 h) => Mathf.Abs(axis.x) * h.x + Mathf.Abs(axis.y) * h.y + Mathf.Abs(axis.z) * h.z;

        static void Octahedron(Builder b, Vector3 c, Vector3 r)
        {
            Vector3 top = c + Vector3.up * r.y, bottom = c - Vector3.up * r.y;
            Vector3[] ring =
            {
                c + Vector3.right * r.x, c + Vector3.forward * r.z, c + Vector3.left * r.x, c + Vector3.back * r.z,
            };
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = ring[i], q = ring[(i + 1) % 4];
                Tri(b, top, q, p);
                Tri(b, bottom, p, q);
            }
        }

        static void Tri(Builder b, Vector3 a, Vector3 c1, Vector3 c2)
        {
            Vector3 nrm = Vector3.Cross(c1 - a, c2 - a).normalized;
            int s = b.v.Count;
            b.v.Add(a); b.v.Add(c1); b.v.Add(c2);
            for (int i = 0; i < 3; i++) { b.n.Add(nrm); b.uv.Add(Vector2.zero); }
            b.t.Add(s); b.t.Add(s + 1); b.t.Add(s + 2);
        }
    }
}
