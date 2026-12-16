using System;
using System.Collections.Generic;
using System.IO;
using TidyHero.Upgrades.Dog;
using UnityEditor;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Builds Freckles from signed distance fields: every organic part is a smooth blend of ellipsoids and round
    /// cones, meshed with surface nets (smooth normals from the field). The coat's spots are cut into the mesh along
    /// their exact outline, so they stay crisp at any distance without textures or UVs.
    /// Space: meters, dog faces +Z, Y up, origin on the floor under the belly.
    /// </summary>
    public static class FrecklesModelBuilder
    {
        const string Folder = "Assets/_TidyHero/Resources/Freckles";
        const string AssetPath = Folder + "/FrecklesModel.asset";

        delegate float Sdf(Vector3 p);

        // ---------------- Field helpers ----------------

        static float Ell(Vector3 p, Vector3 c, Vector3 r)
        {
            Vector3 d = p - c;
            float k0 = new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).magnitude;
            float k1 = new Vector3(d.x / (r.x * r.x), d.y / (r.y * r.y), d.z / (r.z * r.z)).magnitude;
            return k1 < 1e-6f ? -Mathf.Min(r.x, Mathf.Min(r.y, r.z)) : k0 * (k0 - 1f) / k1;
        }

        static float Cone(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
        {
            Vector3 ab = b - a;
            float h = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * h)).magnitude - Mathf.Lerp(ra, rb, h);
        }

        static float SMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        static float SSub(float a, float cut, float k) => -SMin(-a, cut, k);

        static Vector3 Mx(Vector3 p, float side) => new(p.x * side, p.y, p.z);

        // ---------------- The dog's shapes (bind pose) ----------------

        static readonly Vector3 BodyPivot = new(0f, 0.31f, 0f), HeadPivot = new(0f, 0.50f, 0.20f), JawPivot = new(0f, 0.530f, 0.352f);
        static readonly Vector3 TailA = new(0f, 0.385f, -0.275f), TailB = new(0f, 0.455f, -0.345f), TailC = new(0f, 0.535f, -0.375f), TailD = new(0f, 0.615f, -0.355f);

        static float BodyF(Vector3 p)
        {
            float d = Ell(p, new Vector3(0f, 0.335f, 0.11f), new Vector3(0.150f, 0.158f, 0.170f));   // chest
            d = SMin(d, Ell(p, new Vector3(0f, 0.325f, -0.155f), new Vector3(0.142f, 0.145f, 0.160f)), 0.07f); // rump
            d = SMin(d, Cone(p, new Vector3(0f, 0.33f, 0.08f), new Vector3(0f, 0.33f, -0.13f), 0.125f, 0.120f), 0.05f); // waist
            d = SMin(d, Cone(p, new Vector3(0f, 0.40f, 0.14f), new Vector3(0f, 0.53f, 0.23f), 0.098f, 0.085f), 0.05f);  // neck
            float mx = Mathf.Abs(p.x);
            Vector3 q = new(mx, p.y, p.z);
            d = SMin(d, Ell(q, new Vector3(0.102f, 0.285f, 0.135f), new Vector3(0.062f, 0.085f, 0.075f)), 0.04f); // shoulders
            d = SMin(d, Ell(q, new Vector3(0.112f, 0.285f, -0.165f), new Vector3(0.070f, 0.105f, 0.098f)), 0.04f); // haunches
            return d;
        }

        static float HeadF(Vector3 p)
        {
            float d = Ell(p, new Vector3(0f, 0.625f, 0.275f), new Vector3(0.192f, 0.168f, 0.172f));  // skull
            Vector3 q = new(Mathf.Abs(p.x), p.y, p.z);
            d = SMin(d, Ell(q, new Vector3(0.098f, 0.555f, 0.355f), new Vector3(0.082f, 0.070f, 0.075f)), 0.05f); // cheeks
            d = SMin(d, Ell(p, new Vector3(0f, 0.565f, 0.425f), new Vector3(0.088f, 0.062f, 0.088f)), 0.045f);    // muzzle
            d = SMin(d, Ell(q, new Vector3(0.040f, 0.549f, 0.482f), new Vector3(0.048f, 0.046f, 0.040f)), 0.018f); // the two soft lips, over the chin
            d = SMin(d, Ell(q, new Vector3(0.075f, 0.700f, 0.375f), new Vector3(0.050f, 0.026f, 0.040f)), 0.035f); // brows
            d = SSub(d, Ell(q, new Vector3(0.082f, 0.630f, 0.449f), new Vector3(0.050f, 0.056f, 0.020f)), 0.014f); // soft eye sockets
            return d;
        }

        // ---------------- Mouth ----------------
        // The muzzle is its own finer mesh (the same field as the head, cut along MuzzleRegion, so the seam is invisible): jowls
        // that hang over a real lower jaw, and a mouth hollowed out between them. The jaw is a scoop with a rim (lower lip) and a
        // bowl; hollow and bowl are painted plum. The tongue is bent at runtime (FrecklesTongue).

        /// <summary>The space inside the closed mouth, carved out of the muzzle from below.</summary>
        static float HollowF(Vector3 p) => Ell(p, new Vector3(0f, 0.503f, 0.424f), new Vector3(0.057f, 0.037f, 0.066f));

        /// <summary>The part of the head that is meshed finely (around the mouth).</summary>
        static float MuzzleRegion(Vector3 p) => Ell(p, new Vector3(0f, 0.525f, 0.430f), new Vector3(0.118f, 0.072f, 0.118f));

        static float MuzzleF(Vector3 p)
        {
            Vector3 q = new(Mathf.Abs(p.x), p.y, p.z);
            float d = SMin(HeadF(p), Ell(q, new Vector3(0.047f, 0.537f, 0.468f), new Vector3(0.045f, 0.043f, 0.048f)), 0.016f); // jowls
            return SSub(d, HollowF(p), 0.010f);
        }

        static float BowlF(Vector3 p) => Ell(p, new Vector3(0f, 0.527f, 0.424f), new Vector3(0.051f, 0.021f, 0.063f));

        static float JawF(Vector3 p)
        {
            float d = Ell(p, new Vector3(0f, 0.507f, 0.437f), new Vector3(0.066f, 0.031f, 0.066f));                        // chin
            d = SMin(d, Cone(p, new Vector3(0f, 0.520f, 0.350f), new Vector3(0f, 0.508f, 0.42f), 0.040f, 0.046f), 0.022f);  // back to the hinge
            float top = p.y - (0.5205f - (p.z - 0.42f) * 0.04f);
            d = -SMin(-d, -top, 0.009f);                                                                                   // the rim: rounded, level
            return SSub(d, BowlF(p), 0.005f);
        }

        /// <summary>The tongue's root in the jaw's bowl (see FrecklesTongue).</summary>
        static readonly Vector3 TonguePivot = new(0f, 0.5185f, 0.388f);

        static float EarF(Vector3 p)
        {
            // Authored for the +X ear.
            // A soft flap: the space is squeezed along the ear's normal, so the rounded shape stays rounded everywhere.
            Vector3 n = new Vector3(0.93f, 0.22f, 0.05f).normalized, o = new(0.205f, 0.640f, 0.250f);
            float along = Vector3.Dot(p - o, n);
            Vector3 q = p + n * (along * 1.45f);
            float d = Cone(q, new Vector3(0.142f, 0.716f, 0.237f), new Vector3(0.196f, 0.660f, 0.250f), 0.046f, 0.062f);
            d = SMin(d, Cone(q, new Vector3(0.196f, 0.660f, 0.250f), new Vector3(0.226f, 0.535f, 0.262f), 0.062f, 0.068f), 0.035f);
            return d * 0.62f;
        }

        static float FrontUpperF(Vector3 p) => // +X leg
            Cone(p, new Vector3(0.096f, 0.27f, 0.135f), new Vector3(0.098f, 0.125f, 0.150f), 0.056f, 0.045f);

        static float BackUpperF(Vector3 p)
        {
            float d = Ell(p, new Vector3(0.118f, 0.255f, -0.170f), new Vector3(0.060f, 0.095f, 0.085f));
            return SMin(d, Cone(p, new Vector3(0.118f, 0.21f, -0.185f), new Vector3(0.118f, 0.122f, -0.205f), 0.052f, 0.045f), 0.03f);
        }

        static float PawF(Vector3 p, Vector3 c)
        {
            Vector3 q = p - c;
            float d = Ell(q, new Vector3(0f, 0.052f, 0.022f), new Vector3(0.060f, 0.052f, 0.076f));
            d = SMin(d, Cone(q, new Vector3(0f, 0.130f, 0f), new Vector3(0f, 0.06f, 0.01f), 0.037f, 0.05f), 0.02f);
            // Three chubby toes with a groove between them.
            for (int i = -1; i <= 1; i++)
                d = SMin(d, Ell(q, new Vector3(i * 0.034f, 0.036f, 0.078f - Mathf.Abs(i) * 0.008f), new Vector3(0.024f, 0.034f, 0.028f)), 0.006f);
            for (int i = -1; i <= 1; i += 2)
                d = SSub(d, Cone(q, new Vector3(i * 0.0175f, 0.075f, 0.10f), new Vector3(i * 0.0175f, 0.005f, 0.098f), 0.0035f, 0.0035f), 0.004f);
            return Mathf.Max(d, -q.y); // flat sole
        }

        static float TailF(Vector3 p, int seg)
        {
            return seg switch
            {
                0 => Cone(p, TailA, TailB, 0.044f, 0.036f),
                1 => Cone(p, TailB, TailC, 0.036f, 0.028f),
                _ => Cone(p, TailC, TailD, 0.028f, 0.014f),
            };
        }

        /// <summary>The collar: a soft flat band swept around the neck.</summary>
        static Geo CollarBand()
        {
            const int around = 44, profile = 10;
            Vector3 center = new(0f, 0.458f, 0.190f), axis = new Vector3(0f, 0.82f, 0.57f).normalized;
            Vector3 u = Vector3.right, v = Vector3.Cross(axis, u).normalized;
            var g = new Geo();
            for (int i = 0; i <= around; i++)
            {
                float a = i / (float)around * Mathf.PI * 2f;
                Vector3 radial = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                for (int k = 0; k <= profile; k++)
                {
                    // A rounded rectangle cross-section (superellipse).
                    float t = k / (float)profile * Mathf.PI * 2f;
                    float cx = Mathf.Cos(t), cy = Mathf.Sin(t);
                    float px = Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), 0.55f) * 0.0135f;
                    float py = Mathf.Sign(cy) * Mathf.Pow(Mathf.Abs(cy), 0.55f) * 0.027f;
                    g.V.Add(center + radial * (0.104f + px) + axis * py);
                    Vector3 n = radial * (Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), 1.45f) / 0.0135f) + axis * (Mathf.Sign(cy) * Mathf.Pow(Mathf.Abs(cy), 1.45f) / 0.027f);
                    g.N.Add(n.normalized);
                }
            }
            for (int i = 0; i < around; i++)
            for (int k = 0; k < profile; k++)
            {
                int a = i * (profile + 1) + k, b = a + 1, c = a + profile + 1, d = c + 1;
                g.T.AddRange(new[] { a, b, d, a, d, c });
            }
            FixWinding(g);
            return g;
        }

        // ---------------- Spots ----------------

        struct Blob { public Vector3 c; public float r; }

        static float CoatUnion(Vector3 p)
        {
            float d = BodyF(p);
            d = Mathf.Min(d, HeadF(p));
            Vector3 m = new(Mathf.Abs(p.x), p.y, p.z);
            d = Mathf.Min(d, EarF(m));
            d = Mathf.Min(d, FrontUpperF(m));
            d = Mathf.Min(d, BackUpperF(m));
            d = Mathf.Min(d, TailF(p, 0));
            d = Mathf.Min(d, TailF(p, 1));
            d = Mathf.Min(d, TailF(p, 2));
            return d;
        }

        static Vector3 Gradient(Sdf f, Vector3 p, float e = 0.0015f)
        {
            Vector3 n = new(f(p + Vector3.right * e) - f(p - Vector3.right * e),
                            f(p + Vector3.up * e) - f(p - Vector3.up * e),
                            f(p + Vector3.forward * e) - f(p - Vector3.forward * e));
            return n.sqrMagnitude < 1e-14f ? Vector3.up : n.normalized;
        }

        static List<Blob> MakeSpots()
        {
            var blobs = new List<Blob>();
            var rng = new System.Random(11);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            void Add(Vector3 at, float radius)
            {
                // Each spot is a few overlapping lobes: irregular, never a perfect circle.
                int lobes = 2 + rng.Next(3);
                blobs.Add(new Blob { c = at, r = radius });
                for (int i = 0; i < lobes; i++)
                {
                    Vector3 dir = new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)).normalized;
                    Vector3 c = at + dir * radius * R(0.45f, 0.85f);
                    c -= Gradient(CoatUnion, c) * CoatUnion(c);
                    blobs.Add(new Blob { c = c, r = radius * R(0.42f, 0.72f) });
                }
            }

            // Signature patch over the dog's left eye (+X).
            Vector3 eye = new(0.086f, 0.635f, 0.420f);
            blobs.Add(new Blob { c = eye, r = 0.078f });
            blobs.Add(new Blob { c = eye + new Vector3(0.040f, 0.034f, -0.030f), r = 0.058f });
            blobs.Add(new Blob { c = eye + new Vector3(0.056f, -0.030f, -0.042f), r = 0.046f });
            blobs.Add(new Blob { c = eye + new Vector3(-0.012f, 0.056f, -0.018f), r = 0.038f });

            // Hand-placed: the ones that read from the front and the side.
            Add(new Vector3(-0.112f, 0.735f, 0.300f), 0.034f);
            Add(new Vector3(-0.030f, 0.775f, 0.270f), 0.024f);
            Add(new Vector3(0.242f, 0.590f, 0.285f), 0.050f);   // left ear
            Add(new Vector3(-0.246f, 0.640f, 0.262f), 0.030f);  // right ear
            Add(new Vector3(-0.236f, 0.545f, 0.292f), 0.022f);
            Add(new Vector3(-0.112f, 0.420f, 0.205f), 0.030f);
            Add(new Vector3(0.126f, 0.345f, 0.225f), 0.026f);
            Add(new Vector3(0.000f, 0.455f, 0.015f), 0.046f);   // saddle
            Add(new Vector3(0.150f, 0.350f, -0.080f), 0.044f);
            Add(new Vector3(-0.148f, 0.320f, -0.020f), 0.048f);
            Add(new Vector3(-0.170f, 0.270f, -0.205f), 0.040f);
            Add(new Vector3(0.175f, 0.230f, -0.190f), 0.030f);
            Add(new Vector3(0f, 0.385f, -0.300f), 0.026f);
            Add(new Vector3(0f, 0.610f, -0.355f), 0.018f);      // tail tip

            int placed = 0;
            for (int tries = 0; tries < 900 && placed < 34; tries++)
            {
                Vector3 p = new(R(-0.22f, 0.22f), R(0.10f, 0.74f), R(-0.36f, 0.34f));
                for (int k = 0; k < 8; k++) p -= Gradient(CoatUnion, p) * CoatUnion(p);
                if (Mathf.Abs(CoatUnion(p)) > 0.004f) continue;
                if (p.z > 0.30f && p.y > 0.47f && Mathf.Abs(p.x) < 0.175f) continue; // the face stays clean
                if (p.y < 0.075f) continue;                                          // paws stay mostly white
                bool free = true;
                foreach (Blob b in blobs)
                    if ((b.c - p).sqrMagnitude < (b.r + 0.042f) * (b.r + 0.042f)) { free = false; break; }
                if (!free) continue;
                Add(p, p.y < 0.2f ? R(0.012f, 0.020f) : R(0.015f, 0.034f));
                placed++;
            }
            return blobs;
        }

        static float SpotField(List<Blob> blobs, Vector3 p)
        {
            float d = float.MaxValue;
            for (int i = 0; i < blobs.Count; i++)
            {
                float v = (p - blobs[i].c).magnitude - blobs[i].r;
                d = d < 1e8f ? SMin(d, v, 0.006f) : v;
            }
            return d;
        }

        // ---------------- Surface nets ----------------

        sealed class Geo
        {
            public readonly List<Vector3> V = new(), N = new();
            public readonly List<int> T = new();
            public readonly List<Vector2> UV = new();
        }

        static Geo Net(Sdf f, Vector3 min, Vector3 max, float cell)
        {
            // Two spare cells all around: the outermost layer of a grid makes no faces (it left holes).
            min -= Vector3.one * (cell * 2f);
            max += Vector3.one * (cell * 2f);
            Vector3Int size = new(Mathf.CeilToInt((max.x - min.x) / cell) + 1, Mathf.CeilToInt((max.y - min.y) / cell) + 1, Mathf.CeilToInt((max.z - min.z) / cell) + 1);
            int nx = size.x, ny = size.y, nz = size.z;
            var values = new float[nx * ny * nz];
            int Id(int x, int y, int z) => x + nx * (y + ny * z);
            Vector3 At(int x, int y, int z) => min + new Vector3(x, y, z) * cell;
            for (int z = 0; z < nz; z++) for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) values[Id(x, y, z)] = f(At(x, y, z));

            var geo = new Geo();
            var cellVert = new int[nx * ny * nz];
            Array.Fill(cellVert, -1);
            int[,] edges = { {0,1},{2,3},{4,5},{6,7},{0,2},{1,3},{4,6},{5,7},{0,4},{1,5},{2,6},{3,7} };
            var corner = new float[8];
            for (int z = 0; z < nz - 1; z++)
            for (int y = 0; y < ny - 1; y++)
            for (int x = 0; x < nx - 1; x++)
            {
                int mask = 0;
                for (int c = 0; c < 8; c++)
                {
                    corner[c] = values[Id(x + (c & 1), y + ((c >> 1) & 1), z + ((c >> 2) & 1))];
                    if (corner[c] < 0f) mask |= 1 << c;
                }
                if (mask == 0 || mask == 255) continue;
                Vector3 sum = Vector3.zero;
                int count = 0;
                for (int e = 0; e < 12; e++)
                {
                    int a = edges[e, 0], b = edges[e, 1];
                    if ((corner[a] < 0f) == (corner[b] < 0f)) continue;
                    float t = corner[a] / (corner[a] - corner[b]);
                    Vector3 pa = new(a & 1, (a >> 1) & 1, (a >> 2) & 1), pb = new(b & 1, (b >> 1) & 1, (b >> 2) & 1);
                    sum += Vector3.Lerp(pa, pb, t);
                    count++;
                }
                Vector3 p = At(x, y, z) + sum / count * cell;
                for (int k = 0; k < 2; k++) p -= Gradient(f, p) * Mathf.Clamp(f(p), -cell, cell);
                cellVert[Id(x, y, z)] = geo.V.Count;
                geo.V.Add(p);
                geo.N.Add(Gradient(f, p, cell * 0.35f));
            }

            void Quad(int a, int b, int c, int d, bool flip)
            {
                if (a < 0 || b < 0 || c < 0 || d < 0) return;
                if (flip) { geo.T.Add(a); geo.T.Add(c); geo.T.Add(b); geo.T.Add(a); geo.T.Add(d); geo.T.Add(c); }
                else { geo.T.Add(a); geo.T.Add(b); geo.T.Add(c); geo.T.Add(a); geo.T.Add(c); geo.T.Add(d); }
            }
            for (int z = 1; z < nz - 1; z++)
            for (int y = 1; y < ny - 1; y++)
            for (int x = 1; x < nx - 1; x++)
            {
                bool inside = values[Id(x, y, z)] < 0f;
                if (inside != values[Id(x + 1, y, z)] < 0f)
                    Quad(cellVert[Id(x, y - 1, z - 1)], cellVert[Id(x, y, z - 1)], cellVert[Id(x, y, z)], cellVert[Id(x, y - 1, z)], !inside);
                if (inside != values[Id(x, y + 1, z)] < 0f)
                    Quad(cellVert[Id(x - 1, y, z - 1)], cellVert[Id(x - 1, y, z)], cellVert[Id(x, y, z)], cellVert[Id(x, y, z - 1)], !inside);
                if (inside != values[Id(x, y, z + 1)] < 0f)
                    Quad(cellVert[Id(x - 1, y - 1, z)], cellVert[Id(x, y - 1, z)], cellVert[Id(x, y, z)], cellVert[Id(x - 1, y, z)], !inside);
            }
            FixWinding(geo);
            return geo;
        }

        /// <summary>Unity's front faces are clockwise: makes every triangle agree with its vertex normals.</summary>
        static void FixWinding(Geo g)
        {
            for (int i = 0; i < g.T.Count; i += 3)
            {
                Vector3 a = g.V[g.T[i]], b = g.V[g.T[i + 1]], c = g.V[g.T[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, g.N[g.T[i]] + g.N[g.T[i + 1]] + g.N[g.T[i + 2]]) < 0f)
                    (g.T[i + 1], g.T[i + 2]) = (g.T[i + 2], g.T[i + 1]);
            }
        }

        /// <summary>
        /// Splits every edge the spot outline crosses (no T-junctions) and puts the new points back on the surface,
        /// so the outline is smooth while the rest of the mesh stays coarse.
        /// </summary>
        static Geo RefineAlong(Geo g, Func<Vector3, float> s, Sdf surface)
        {
            var values = new float[g.V.Count];
            for (int i = 0; i < values.Length; i++) values[i] = s(g.V[i]);
            var o = new Geo();
            o.V.AddRange(g.V);
            o.N.AddRange(g.N);
            var mids = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                if ((values[a] < 0f) == (values[b] < 0f)) return -1;
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (mids.TryGetValue(key, out int id)) return id;
                Vector3 p = (g.V[a] + g.V[b]) * 0.5f;
                for (int k = 0; k < 2; k++) p -= Gradient(surface, p) * Mathf.Clamp(surface(p), -0.01f, 0.01f);
                id = o.V.Count;
                o.V.Add(p);
                o.N.Add(Gradient(surface, p, 0.003f));
                mids[key] = id;
                return id;
            }
            void Tri(int a, int b, int c) { o.T.Add(a); o.T.Add(b); o.T.Add(c); }
            for (int i = 0; i < g.T.Count; i += 3)
            {
                int a = g.T[i], b = g.T[i + 1], c = g.T[i + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                int n = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0);
                if (n == 0) { Tri(a, b, c); continue; }
                if (n == 3) { Tri(a, ab, ca); Tri(ab, b, bc); Tri(ca, bc, c); Tri(ab, bc, ca); continue; }
                if (n == 2)
                {
                    if (ab < 0) { (a, b, c) = (b, c, a); (ab, bc, ca) = (bc, ca, ab); }       // now bc... rotate so ca is the unsplit edge
                    else if (bc < 0) { (a, b, c) = (c, a, b); (ab, bc, ca) = (ca, ab, bc); }
                    Tri(ab, b, bc); Tri(a, ab, bc); Tri(a, bc, c);
                    continue;
                }
                if (bc >= 0) { (a, b, c) = (b, c, a); ab = bc; }
                else if (ca >= 0) { (a, b, c) = (c, a, b); ab = ca; }
                Tri(a, ab, c); Tri(ab, b, c);
            }
            return o;
        }

        /// <summary>Cuts a mesh along the zero line of <paramref name="s"/>: (outside, inside).</summary>
        static (Geo white, Geo dark) SplitBy(Geo g, Func<Vector3, float> s, Sdf surface)
        {
            var values = new float[g.V.Count];
            for (int i = 0; i < values.Length; i++) values[i] = s(g.V[i]);
            var white = new Geo();
            var dark = new Geo();
            var whiteMap = new Dictionary<int, int>();
            var darkMap = new Dictionary<int, int>();
            var cuts = new Dictionary<long, (Vector3 p, Vector3 n)>();

            int Keep(Geo o, Dictionary<int, int> map, int v)
            {
                if (map.TryGetValue(v, out int id)) return id;
                id = o.V.Count;
                o.V.Add(g.V[v]);
                o.N.Add(g.N[v]);
                map[v] = id;
                return id;
            }

            var cutIdsW = new Dictionary<long, int>();
            var cutIdsD = new Dictionary<long, int>();
            int Cut(Geo o, Dictionary<long, int> ids, int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (!cuts.TryGetValue(key, out var c))
                {
                    float t = values[a] / (values[a] - values[b]);
                    Vector3 p = Vector3.Lerp(g.V[a], g.V[b], t);
                    // A couple of secant steps keep the outline smooth instead of following the grid.
                    Vector3 lo = values[a] < 0f ? g.V[a] : g.V[b], hi = values[a] < 0f ? g.V[b] : g.V[a];
                    for (int k = 0; k < 4; k++)
                    {
                        float v = s(p);
                        if (v < 0f) lo = p; else hi = p;
                        p = (lo + hi) * 0.5f;
                    }
                    if (surface != null) p -= Gradient(surface, p) * Mathf.Clamp(surface(p), -0.004f, 0.004f);
                    c = (p, Vector3.Lerp(g.N[a], g.N[b], t).normalized);
                    cuts[key] = c;
                }
                if (ids.TryGetValue(key, out int id)) return id;
                id = o.V.Count;
                o.V.Add(c.p);
                o.N.Add(c.n);
                ids[key] = id;
                return id;
            }

            for (int i = 0; i < g.T.Count; i += 3)
            {
                int a = g.T[i], b = g.T[i + 1], c = g.T[i + 2];
                bool ia = values[a] < 0f, ib = values[b] < 0f, ic = values[c] < 0f;
                if (ia == ib && ib == ic)
                {
                    Geo o = ia ? dark : white;
                    var map = ia ? darkMap : whiteMap;
                    o.T.Add(Keep(o, map, a)); o.T.Add(Keep(o, map, b)); o.T.Add(Keep(o, map, c));
                    continue;
                }
                // Rotate so 'a' is the lone corner.
                if (ib != ia && ib != ic) { (a, b, c) = (b, c, a); (ia, ib, ic) = (ib, ic, ia); }
                else if (ic != ia && ic != ib) { (a, b, c) = (c, a, b); (ia, ib, ic) = (ic, ia, ib); }
                Geo lone = ia ? dark : white, rest = ia ? white : dark;
                var lm = ia ? darkMap : whiteMap;
                var rm = ia ? whiteMap : darkMap;
                var lc = ia ? cutIdsD : cutIdsW;
                var rc = ia ? cutIdsW : cutIdsD;
                int abL = Cut(lone, lc, a, b), caL = Cut(lone, lc, c, a);
                lone.T.Add(Keep(lone, lm, a)); lone.T.Add(abL); lone.T.Add(caL);
                int abR = Cut(rest, rc, a, b), caR = Cut(rest, rc, c, a);
                int br = Keep(rest, rm, b), cr = Keep(rest, rm, c);
                rest.T.Add(abR); rest.T.Add(br); rest.T.Add(cr);
                rest.T.Add(abR); rest.T.Add(cr); rest.T.Add(caR);
            }
            return (white, dark);
        }

        // ---------------- Small hard pieces ----------------

        static Geo Sphere(Vector3 c, Vector3 r, int rings = 12, int segs = 18)
        {
            var g = new Geo();
            for (int y = 0; y <= rings; y++)
            {
                float v = y / (float)rings * Mathf.PI;
                for (int x = 0; x <= segs; x++)
                {
                    float u = x / (float)segs * Mathf.PI * 2f;
                    Vector3 n = new(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                    g.V.Add(c + Vector3.Scale(n, r));
                    g.N.Add(new Vector3(n.x / r.x, n.y / r.y, n.z / r.z).normalized);
                }
            }
            for (int y = 0; y < rings; y++)
            for (int x = 0; x < segs; x++)
            {
                int a = y * (segs + 1) + x, b = a + 1, d = a + segs + 1, e = d + 1;
                g.T.AddRange(new[] { a, b, e, a, e, d });
            }
            FixWinding(g);
            return g;
        }

        /// <summary>A flat prism from a polygon in XY (extruded along Z), with hard edges.</summary>
        static Geo Prism(Vector2[] outline, float zFront, float zBack)
        {
            var g = new Geo();
            int n = outline.Length;
            Vector2 mid = Vector2.zero;
            foreach (Vector2 o in outline) mid += o;
            mid /= n;
            int f0 = g.V.Count;
            g.V.Add(new Vector3(mid.x, mid.y, zFront)); g.N.Add(Vector3.forward);
            for (int i = 0; i < n; i++) { g.V.Add(new Vector3(outline[i].x, outline[i].y, zFront)); g.N.Add(Vector3.forward); }
            for (int i = 0; i < n; i++) { g.T.Add(f0); g.T.Add(f0 + 1 + i); g.T.Add(f0 + 1 + (i + 1) % n); }
            for (int i = 0; i < n; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % n];
                Vector2 e = (b - a).normalized;
                Vector3 side = new(e.y, -e.x, 0f);
                if (Vector2.Dot((a + b) * 0.5f - mid, side) < 0f) side = -side;
                int s = g.V.Count;
                g.V.Add(new Vector3(a.x, a.y, zFront)); g.V.Add(new Vector3(b.x, b.y, zFront));
                g.V.Add(new Vector3(b.x, b.y, zBack)); g.V.Add(new Vector3(a.x, a.y, zBack));
                for (int k = 0; k < 4; k++) g.N.Add(side);
                g.T.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
            FixWinding(g);
            return g;
        }

        static void DomePoint(Vector3 dome, float x, float y, float lift, out Vector3 p, out Vector3 n)
        {
            float k = Mathf.Max(0f, 1f - x * x / (dome.x * dome.x) - y * y / (dome.y * dome.y));
            float z = dome.z * Mathf.Sqrt(k);
            n = new Vector3(x / (dome.x * dome.x), y / (dome.y * dome.y), z / (dome.z * dome.z)).normalized;
            p = new Vector3(x, y, z) + n * lift;
        }

        /// <summary>A flat oval that follows the front of an ellipsoid: inlaid, with no height of its own.</summary>
        static Geo Decal(Vector3 c, Quaternion rot, Vector3 dome, Vector2 at, Vector2 size, float lift, int rings = 3, int segs = 24)
        {
            var g = new Geo();
            DomePoint(dome, at.x, at.y, lift, out Vector3 p0, out Vector3 n0);
            g.V.Add(c + rot * p0);
            g.N.Add(rot * n0);
            for (int r = 1; r <= rings; r++)
            for (int s = 0; s < segs; s++)
            {
                float a = s / (float)segs * Mathf.PI * 2f, k = r / (float)rings;
                DomePoint(dome, at.x + Mathf.Cos(a) * size.x * k, at.y + Mathf.Sin(a) * size.y * k, lift, out Vector3 p, out Vector3 n);
                g.V.Add(c + rot * p);
                g.N.Add(rot * n);
            }
            for (int s = 0; s < segs; s++) { g.T.Add(0); g.T.Add(1 + s); g.T.Add(1 + (s + 1) % segs); }
            for (int r = 0; r < rings - 1; r++)
            for (int s = 0; s < segs; s++)
            {
                int a = 1 + r * segs + s, b = 1 + r * segs + (s + 1) % segs, d = a + segs, e = b + segs;
                g.T.AddRange(new[] { a, b, e, a, e, d });
            }
            FixWinding(g);
            return g;
        }

        /// <summary>The "^" of a happy closed eye, inlaid on the lid.</summary>
        static Geo ArcDecal(Vector3 c, Quaternion rot, Vector3 dome)
        {
            const int steps = 18;
            var g = new Geo();
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps * 2f - 1f;
                float x = u * 0.034f, y = -0.012f + 0.027f * (1f - u * u);
                float half = 0.0042f * (0.45f + 0.55f * Mathf.Sqrt(Mathf.Max(0f, 1f - u * u)));
                Vector2 normal2 = new Vector2(2f * 0.027f * u / 0.034f, 1f).normalized;
                for (int side = -1; side <= 1; side += 2)
                {
                    DomePoint(dome, x + normal2.x * half * side, y + normal2.y * half * side, 0.0009f, out Vector3 p, out Vector3 n);
                    g.V.Add(c + rot * p);
                    g.N.Add(rot * n);
                }
            }
            for (int i = 0; i < steps; i++)
            {
                int a = i * 2;
                g.T.AddRange(new[] { a, a + 1, a + 3, a, a + 3, a + 2 });
            }
            FixWinding(g);
            return g;
        }

        /// <summary>The little inked mouth on the muzzle: a line from the nose that splits into a smile. Hugs the surface.</summary>
        static Geo SmileTube(bool curves)
        {
            var g = new Geo();
            void Tube(Func<float, Vector3> curve, int steps, float radius)
            {
                const int sides = 6;
                int start = g.V.Count;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    Vector3 p = curve(t);
                    // Onto the muzzle along the ray from its center (robust where the fields blend).
                    Vector3 mc = new(0f, 0.565f, 0.40f), dirOut = (p - mc).normalized;
                    float lo = 0f, hi = 0.25f;
                    for (int k = 0; k < 18; k++) { float m = (lo + hi) * 0.5f; if (MuzzleF(mc + dirOut * m) < 0f) lo = m; else hi = m; }
                    p = mc + dirOut * lo;
                    Vector3 n = Gradient(MuzzleF, p);
                    Vector3 tangent = (curve(Mathf.Min(1f, t + 0.02f)) - curve(Mathf.Max(0f, t - 0.02f))).normalized;
                    Vector3 side = Vector3.Cross(n, tangent).normalized, up = Vector3.Cross(tangent, side).normalized;
                    float r = radius * Mathf.Lerp(0.55f, 1f, Mathf.Sin(t * Mathf.PI));
                    for (int s = 0; s < sides; s++)
                    {
                        float a = s / (float)sides * Mathf.PI * 2f;
                        Vector3 dir = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                        g.V.Add(p + n * 0.0022f + dir * r);
                        g.N.Add(dir);
                    }
                }
                for (int i = 0; i < steps; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = start + i * sides + s, b = start + i * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                    g.T.AddRange(new[] { a, b, d, a, d, c });
                }
            }
            Vector3 top = new(0f, 0.571f, 0.53f), fork = new(0f, 0.530f, 0.53f);
            if (!curves) Tube(t => Vector3.Lerp(top, fork, t), 4, 0.0030f); // the line under the nose always stays
            if (curves) foreach (float side in new[] { 1f, -1f })
            {
                float sx = side;
                Tube(t =>
                {
                    float a = Mathf.Sin(t * Mathf.PI * 0.5f);
                    // Along the lower edge of the lip and up into the cheek.
                    return new Vector3(sx * 0.082f * a, 0.530f - 0.021f * Mathf.Sin(Mathf.Min(1f, t * 1.15f) * Mathf.PI) + 0.012f * t * t, 0.53f - 0.075f * a * a);
                }, 14, 0.0030f);
            }
            FixWinding(g);
            return g;
        }

        // ---------------- Assembly ----------------

        sealed class PartDef
        {
            public string Name;
            public int Parent;
            public Vector3 Pivot;
            public Quaternion Rot = Quaternion.identity;
            public readonly List<(Geo geo, int mat)> Pieces = new();
        }

        static Mesh ToMesh(string name, Geo g, Vector3 pivot, Quaternion inv)
        {
            var v = new Vector3[g.V.Count];
            var n = new Vector3[g.N.Count];
            for (int i = 0; i < v.Length; i++) { v[i] = inv * (g.V[i] - pivot); n[i] = inv * g.N[i]; }
            var m = new Mesh { name = name, indexFormat = v.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(v);
            m.SetNormals(n);
            if (g.UV.Count == v.Length) m.SetUVs(0, g.UV);
            m.SetTriangles(g.T, 0);
            m.RecalculateBounds();
            m.UploadMeshData(false);
            return m;
        }

        [MenuItem("TidyHero/Build Freckles Model")]
        public static void Build()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            List<Blob> blobs = MakeSpots();
            float Spot(Vector3 p) => SpotField(blobs, p);

            var defs = new List<PartDef>();
            int Part(string name, int parent, Vector3 pivot, Quaternion? rot = null)
            {
                defs.Add(new PartDef { Name = name, Parent = parent, Pivot = pivot, Rot = rot ?? Quaternion.identity });
                return defs.Count - 1;
            }
            void Coat(int part, Sdf f, Vector3 min, Vector3 max, float cell, int refine = 1)
            {
                Geo g = Net(f, min, max, cell);
                for (int r = 0; r < refine; r++) g = RefineAlong(g, Spot, f);
                var (white, dark) = SplitBy(g, Spot, f);
                if (white.T.Count > 0) defs[part].Pieces.Add((white, FrecklesModelData.Coat));
                if (dark.T.Count > 0) defs[part].Pieces.Add((dark, FrecklesModelData.Spot));
            }
            void Solid(int part, Sdf f, Vector3 min, Vector3 max, float cell, int mat) => defs[part].Pieces.Add((Net(f, min, max, cell), mat));

            int root = Part("Root", -1, Vector3.zero);
            int body = Part("Body", root, BodyPivot);
            Coat(body, BodyF, new Vector3(-0.22f, 0.13f, -0.35f), new Vector3(0.22f, 0.60f, 0.32f), 0.036f, 2);

            int collar = Part("Collar", body, new Vector3(0f, 0.458f, 0.190f));
            defs[collar].Pieces.Add((CollarBand(), FrecklesModelData.Collar));
            Vector3 tagPivot = new(0f, 0.405f, 0.292f);
            int tag = Part("Tag", collar, tagPivot);
            const float hexR = 0.034f;
            var hex = new Vector2[6];
            for (int i = 0; i < 6; i++) { float a = Mathf.Deg2Rad * (90f + 60f * i); hex[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * hexR; }
            Vector3 tagAt = tagPivot + new Vector3(0f, -0.036f, 0.004f);
            Geo hexGeo = Prism(hex, 0.006f, -0.004f);
            for (int i = 0; i < hexGeo.V.Count; i++) hexGeo.V[i] += tagAt;
            defs[tag].Pieces.Add((hexGeo, FrecklesModelData.Tag));
            Vector2[] chev = { new(0f, 0.020f), new(0.020f, 0.001f), new(0.020f, -0.012f), new(0f, 0.007f), new(-0.020f, -0.012f), new(-0.020f, 0.001f) };
            Geo chevGeo = Prism(chev, 0.0085f, 0.005f);
            for (int i = 0; i < chevGeo.V.Count; i++) chevGeo.V[i] += tagAt;
            defs[tag].Pieces.Add((chevGeo, FrecklesModelData.TagMark));
            defs[tag].Pieces.Add((Sphere(tagPivot + new Vector3(0f, -0.001f, 0f), Vector3.one * 0.008f, 6, 10), FrecklesModelData.TagMark));

            int head = Part("Head", body, HeadPivot);
            {
                // Head without the mouth region, then the region itself on a finer grid (both split along MuzzleRegion).
                Geo g = Net(HeadF, new Vector3(-0.21f, 0.43f, 0.08f), new Vector3(0.21f, 0.81f, 0.53f), 0.0225f);
                for (int r = 0; r < 2; r++) g = RefineAlong(g, Spot, HeadF);
                g = RefineAlong(g, MuzzleRegion, HeadF);
                g = SplitBy(g, p => MuzzleRegion(p) + 0.007f, HeadF).white;
                var (headWhite, headDark) = SplitBy(g, Spot, HeadF);
                defs[head].Pieces.Add((headWhite, FrecklesModelData.Coat));
                defs[head].Pieces.Add((headDark, FrecklesModelData.Spot));

                Geo m = Net(MuzzleF, new Vector3(-0.13f, 0.44f, 0.30f), new Vector3(0.13f, 0.61f, 0.56f), 0.0115f);
                m = RefineAlong(m, p => HollowF(p) - 0.0012f, MuzzleF);
                m = SplitBy(m, p => MuzzleRegion(p) - 0.004f, MuzzleF).dark;
                var (skin, hollow) = SplitBy(m, p => HollowF(p) - 0.0012f, MuzzleF);
                var (muzzleWhite, muzzleDark) = SplitBy(skin, Spot, MuzzleF);
                defs[head].Pieces.Add((muzzleWhite, FrecklesModelData.Coat));
                if (muzzleDark.T.Count > 0) defs[head].Pieces.Add((muzzleDark, FrecklesModelData.Spot));
                defs[head].Pieces.Add((hollow, FrecklesModelData.Mouth));
            }
            defs[head].Pieces.Add((Sphere(new Vector3(0f, 0.598f, 0.512f), new Vector3(0.036f, 0.026f, 0.024f), 10, 16), FrecklesModelData.Nose));
            defs[head].Pieces.Add((Decal(new Vector3(0f, 0.598f, 0.512f), Quaternion.identity, new Vector3(0.036f, 0.026f, 0.024f), new Vector2(0.012f, 0.011f), new Vector2(0.0095f, 0.0055f), 0.0008f), FrecklesModelData.Shine));

            defs[head].Pieces.Add((SmileTube(false), FrecklesModelData.Mouth));
            // The smile line: the edge of the upper lip, drawn open or closed.
            int smile = Part("SmileCurves", head, HeadPivot);
            defs[smile].Pieces.Add((SmileTube(true), FrecklesModelData.Mouth));
            // The throat and the cheeks between the jaws, stretched by the rig as the jaw drops (no gap at the corners).
            int cavity = Part("MouthOpen", head, new Vector3(0f, 0.516f, 0.385f));
            defs[cavity].Pieces.Add((Sphere(new Vector3(0f, 0.500f, 0.385f), new Vector3(0.043f, 0.034f, 0.038f), 10, 18), FrecklesModelData.Mouth));

            int jaw = Part("Jaw", head, JawPivot);
            {
                Geo g = Net(JawF, new Vector3(-0.09f, 0.45f, 0.29f), new Vector3(0.09f, 0.57f, 0.52f), 0.0105f);
                g = RefineAlong(g, p => BowlF(p) - 0.0015f, JawF);
                var (chin, bowl) = SplitBy(g, p => BowlF(p) - 0.0015f, JawF);
                defs[jaw].Pieces.Add((chin, FrecklesModelData.Coat));
                defs[jaw].Pieces.Add((bowl, FrecklesModelData.Mouth));
            }
            Part("Tongue", jaw, TonguePivot); // meshed and bent at runtime (FrecklesTongue)

            foreach (int side in new[] { 1, -1 })
            {
                string s = side > 0 ? "L" : "R";
                Vector3 eyeAt = new(0.082f * side, 0.630f, 0.430f);
                int eye = Part("Eye" + s, head, eyeAt, Quaternion.Euler(-3f, 7f * side, 0f));
                Quaternion er = Quaternion.Euler(-3f, 7f * side, 0f);
                // A shallow dome seated in its socket. Iris, pupil and highlights are drawn per pixel (FrecklesToon, _EYE),
                // so the gaze can slide over the surface; UV = position on the eye, -1..1.
                Vector3 dome = new(0.047f, 0.054f, 0.020f);
                Geo white = Sphere(Vector3.zero, dome, 12, 28);
                for (int i = 0; i < white.V.Count; i++)
                {
                    white.UV.Add(new Vector2(white.V[i].x / dome.x, white.V[i].y / dome.y));
                    white.V[i] = eyeAt + er * white.V[i];
                    white.N[i] = er * white.N[i];
                }
                defs[eye].Pieces.Add((white, FrecklesModelData.EyeWhite));

                // Closed happy eye: a lid in the color of the fur around it, with an upward arc.
                int lid = Part("Lid" + s, head, eyeAt, Quaternion.Euler(-3f, 7f * side, 0f));
                Vector3 lidDome = dome + Vector3.one * 0.0012f;
                Geo lidGeo = Sphere(Vector3.zero, lidDome, 10, 24);
                for (int i = 0; i < lidGeo.V.Count; i++) { lidGeo.V[i] = eyeAt + er * lidGeo.V[i]; lidGeo.N[i] = er * lidGeo.N[i]; }
                bool onPatch = side > 0;
                defs[lid].Pieces.Add((lidGeo, onPatch ? FrecklesModelData.Spot : FrecklesModelData.Coat));
                defs[lid].Pieces.Add((ArcDecal(eyeAt, er, lidDome), onPatch ? FrecklesModelData.Shine : FrecklesModelData.Pupil));

                float sx = side;
                Sdf ear = p => EarF(Mx(p, sx));
                int earPart = Part("Ear" + s, head, new Vector3(0.142f * side, 0.722f, 0.238f));
                float xMin = side > 0 ? 0.09f : -0.32f, xMax = side > 0 ? 0.32f : -0.09f;
                Coat(earPart, ear, new Vector3(xMin, 0.44f, 0.15f), new Vector3(xMax, 0.81f, 0.35f), 0.0205f, 2);

                Sdf fu = p => FrontUpperF(Mx(p, sx));
                int fl = Part("LegF" + s, body, new Vector3(0.096f * side, 0.27f, 0.135f));
                xMin = side > 0 ? 0.02f : -0.17f; xMax = side > 0 ? 0.17f : -0.02f;
                Coat(fl, fu, new Vector3(xMin, 0.06f, 0.05f), new Vector3(xMax, 0.34f, 0.22f), 0.0225f);
                Vector3 fp = new(0.098f * side, 0f, 0.150f);
                int fpaw = Part("PawF" + s, fl, new Vector3(fp.x, 0.125f, fp.z));
                Sdf fpf = p => PawF(p, fp);
                Coat(fpaw, fpf, new Vector3(fp.x - 0.085f, -0.01f, fp.z - 0.075f), new Vector3(fp.x + 0.085f, 0.18f, fp.z + 0.125f), 0.0158f);

                Sdf bu = p => BackUpperF(Mx(p, sx));
                int bl = Part("LegB" + s, body, new Vector3(0.118f * side, 0.27f, -0.170f));
                xMin = side > 0 ? 0.03f : -0.20f; xMax = side > 0 ? 0.20f : -0.03f;
                Coat(bl, bu, new Vector3(xMin, 0.06f, -0.28f), new Vector3(xMax, 0.37f, -0.07f), 0.0235f);
                Vector3 bp = new(0.118f * side, 0f, -0.205f);
                int bpaw = Part("PawB" + s, bl, new Vector3(bp.x, 0.125f, bp.z));
                Sdf bpf = p => PawF(p, bp);
                Coat(bpaw, bpf, new Vector3(bp.x - 0.085f, -0.01f, bp.z - 0.075f), new Vector3(bp.x + 0.085f, 0.18f, bp.z + 0.125f), 0.0158f);
            }

            int t0 = Part("Tail0", body, TailA);
            Coat(t0, p => TailF(p, 0), new Vector3(-0.07f, 0.32f, -0.40f), new Vector3(0.07f, 0.51f, -0.23f), 0.0155f);
            int t1 = Part("Tail1", t0, TailB);
            Coat(t1, p => TailF(p, 1), new Vector3(-0.06f, 0.41f, -0.42f), new Vector3(0.06f, 0.58f, -0.30f), 0.0145f);
            int t2 = Part("Tail2", t1, TailC);
            Coat(t2, p => TailF(p, 2), new Vector3(-0.05f, 0.50f, -0.41f), new Vector3(0.05f, 0.65f, -0.32f), 0.0125f);

            WriteAsset(defs, watch);
        }

        static void WriteAsset(List<PartDef> defs, System.Diagnostics.Stopwatch watch)
        {
            if (!Directory.Exists(Folder)) Directory.CreateDirectory(Folder);
            AssetDatabase.DeleteAsset(AssetPath);
            var data = ScriptableObject.CreateInstance<FrecklesModelData>();
            data.name = "FrecklesModel";
            AssetDatabase.CreateAsset(data, AssetPath);

            // Our own flat toon shader: stable when serialized (no URP keyword fix-ups) and free of ambient-occlusion smudges.
            Shader toon = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_TidyHero/Shaders/FrecklesToon.shader");
            Material Mat(string n, string hex, string shade = "#CFC8DE", float unlit = 0f, string keyword = null)
            {
                ColorUtility.TryParseHtmlString(hex, out Color c);
                ColorUtility.TryParseHtmlString(shade, out Color s);
                var m = new Material(toon) { name = "Freckles_" + n, enableInstancing = false };
                m.SetColor("_BaseColor", c);
                m.SetColor("_ShadeColor", s);
                m.SetFloat("_Unlit", unlit);
                if (keyword != null)
                {
                    m.EnableKeyword(keyword);
                    m.SetFloat(keyword == "_EYE" ? "_Eye" : "_Orb", 1f);
                }
                AssetDatabase.AddObjectToAsset(m, data);
                return m;
            }
            data.materials = new[]
            {
                Mat("Coat", "#FFFBF0", "#E4DFEC"),
                Mat("Spot", "#3A3556", "#BDB6D2"),   // hue-shifted navy-plum, never pure black
                Mat("Eye", "#FFFFFF", "#FFFFFF", 1f, "_EYE"),
                Mat("Iris", "#C48642"),              // (drawn by the eye now; slot kept so indices stay put)
                Mat("Pupil", "#2C2440", "#C8C0DC"),
                Mat("Shine", "#FFFFFF", "#FFFFFF", 1f),
                Mat("Nose", "#3A3050", "#BDB6D2"),
                Mat("Tongue", "#F08FA2", "#DDB4D0"),
                Mat("Mouth", "#7A2F4C", "#C8AFCB"),
                Mat("Collar", "#7E3F9E", "#C4B4DE"), // Team violet
                Mat("Tag", "#F3E7C9", "#D9CFDD"),    // cream hexagon
                Mat("TagMark", "#7C8598", "#C9C8DC"), // steel chevron
                Mat("CapeOuter", "#2BA8A0", "#B5C4D6"),
                Mat("CapeInner", "#F2E7CC", "#D8D0DE"),
                Mat("CapeTrim", "#1D7F7C", "#BFC8DA"),
                Mat("Orb", "#2BA8A0", "#FFFFFF", 1f, "_ORB"),
                Mat("TongueDark", "#D96E88", "#D3A9C8"), // the tongue's centre groove
            };

            int tris = 0;
            var parts = new FrecklesModelData.Part[defs.Count];
            for (int i = 0; i < defs.Count; i++)
            {
                PartDef d = defs[i];
                Vector3 parentPivot = d.Parent >= 0 ? defs[d.Parent].Pivot : Vector3.zero;
                Quaternion parentRot = Quaternion.identity;
                for (int k = d.Parent; k >= 0; k = defs[k].Parent) parentRot = defs[k].Rot * parentRot;
                Quaternion worldRot = parentRot * d.Rot;
                Quaternion inv = Quaternion.Inverse(worldRot);
                var part = new FrecklesModelData.Part
                {
                    name = d.Name,
                    parent = d.Parent,
                    localPosition = Quaternion.Inverse(parentRot) * (d.Pivot - parentPivot),
                    localRotation = d.Rot,
                    pieces = new FrecklesModelData.Piece[d.Pieces.Count],
                };
                for (int p = 0; p < d.Pieces.Count; p++)
                {
                    Mesh mesh = ToMesh($"{d.Name}_{p}", d.Pieces[p].geo, d.Pivot, inv);
                    AssetDatabase.AddObjectToAsset(mesh, data);
                    part.pieces[p] = new FrecklesModelData.Piece { mesh = mesh, material = d.Pieces[p].mat };
                    tris += d.Pieces[p].geo.T.Count / 3;
                }
                parts[i] = part;
            }
            data.parts = parts;
            data.triangles = tris;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(AssetPath);
            Debug.Log($"[TidyHero] Freckles model: {parts.Length} parts, {tris} triangles (without the cape), built in {watch.Elapsed.TotalSeconds:0.0} s");
        }
    }
}
