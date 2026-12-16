using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.World
{
    /// <summary>
    /// The one shared mesh of every city bird (pigeons and gulls): a chunky lofted body with head, short beak, eye discs,
    /// a tail fan and two wings in three segments (arm, forearm, hand). Rest pose = wings spread flat, forward = +Z,
    /// up = +Y, a pigeon is ~0.41 m long and ~0.78 m across before the bird's own scale. The wing fold, head bob and tail
    /// spread happen in <c>Resources/Shaders/CityBird.shader</c>, which reads per vertex:
    /// uv0 = (region, span or length fraction, chord fraction, top surface), uv1 = (side, wing segment).
    /// Regions: 0 body, 1 head, 2 beak, 3 eye ring, 4 pupil, 5 wing, 6 tail.
    /// </summary>
    public static class CityBirdMesh
    {
        static Mesh cached;

        static readonly List<Vector3> V = new();
        static readonly List<Vector4> U0 = new();
        static readonly List<Vector4> U1 = new();
        static readonly List<int> T = new();

        public static Mesh Get()
        {
            if (cached) return cached;
            V.Clear(); U0.Clear(); U1.Clear(); T.Clear();
            Body();
            Beak();
            Eye(1f);
            Eye(-1f);
            Wing(1f);
            Wing(-1f);
            Tail();

            cached = new Mesh { name = "CityBird" };
            cached.SetVertices(V);
            cached.SetUVs(0, U0);
            cached.SetUVs(1, U1);
            cached.SetTriangles(T, 0);
            cached.RecalculateNormals();
            // Wings flap far outside the rest bounds (span scale up to ~1.6, ±70°).
            cached.bounds = new Bounds(Vector3.zero, new Vector3(1.4f, 1.2f, 0.9f));
            cached.UploadMeshData(true);
            return cached;
        }

        static int Add(Vector3 p, float region, float a = 0f, float b = 0f, float top = 1f, float side = 0f, float seg = 0f)
        {
            V.Add(p);
            U0.Add(new Vector4(region, a, b, top));
            U1.Add(new Vector4(side, seg, 0f, 0f));
            return V.Count - 1;
        }

        static void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }

        // ---- body + head: one loft, 10 sides (never 8: 45° facets sit on the ink crease threshold) ----
        static readonly float[,] Rings =
        {
            // z, center y, half width, half height
            { -0.150f, 0.012f, 0.022f, 0.018f },
            { -0.110f, 0.008f, 0.046f, 0.040f },
            { -0.050f, 0.000f, 0.069f, 0.066f },
            {  0.010f, -0.004f, 0.075f, 0.075f },
            {  0.065f, 0.008f, 0.066f, 0.068f },
            {  0.105f, 0.033f, 0.046f, 0.050f },
            {  0.135f, 0.058f, 0.045f, 0.046f },
            {  0.165f, 0.072f, 0.051f, 0.050f },
            {  0.195f, 0.074f, 0.045f, 0.043f },
            {  0.218f, 0.071f, 0.026f, 0.026f },
        };

        const int Sides = 10;

        static void Body()
        {
            int rings = Rings.GetLength(0);
            int start = V.Count;
            for (int r = 0; r < rings; r++)
            {
                float z = Rings[r, 0], cy = Rings[r, 1], rx = Rings[r, 2], ry = Rings[r, 3];
                float region = z >= 0.12f ? 1f : 0f;
                for (int j = 0; j < Sides; j++)
                {
                    float a = j * Mathf.PI * 2f / Sides;
                    Add(new Vector3(rx * Mathf.Sin(a), cy + ry * Mathf.Cos(a), z), region);
                }
            }
            for (int r = 0; r < rings - 1; r++)
                for (int j = 0; j < Sides; j++)
                {
                    int a = start + r * Sides + j, b = start + r * Sides + (j + 1) % Sides;
                    int c = a + Sides, d = b + Sides;
                    Tri(a, c, b);
                    Tri(b, c, d);
                }
            int back = Add(new Vector3(0f, 0.012f, -0.162f), 0f);
            int front = Add(new Vector3(0f, 0.071f, 0.226f), 1f);
            int last = start + (rings - 1) * Sides;
            for (int j = 0; j < Sides; j++)
            {
                Tri(back, start + j, start + (j + 1) % Sides);
                Tri(front, last + (j + 1) % Sides, last + j);
            }
        }

        static void Beak()
        {
            const int n = 6;
            int start = V.Count;
            for (int j = 0; j < n; j++)
            {
                float a = (j + 0.5f) * Mathf.PI * 2f / n;
                Add(new Vector3(0.016f * Mathf.Sin(a), 0.067f + 0.012f * Mathf.Cos(a), 0.210f), 2f);
            }
            int tip = Add(new Vector3(0f, 0.062f, 0.262f), 2f);
            for (int j = 0; j < n; j++) Tri(start + (j + 1) % n, start + j, tip);
        }

        /// <summary>A domed eye-ring disc with a pupil dome in front of it, on the side of the head.</summary>
        static void Eye(float side)
        {
            var c = new Vector3(0.0466f * side, 0.086f, 0.179f);
            Vector3 nrm = new Vector3(0.93f * side, 0.26f, 0.27f).normalized;
            Vector3 u = Vector3.Cross(nrm, Vector3.up).normalized;
            Vector3 w = Vector3.Cross(u, nrm).normalized;
            Disc(c + nrm * 0.0015f, nrm, u, w, 0.0145f, 0.004f, 3f);
            Disc(c + nrm * 0.0045f + w * 0.001f, nrm, u, w, 0.0085f, 0.0035f, 4f);
        }

        static void Disc(Vector3 c, Vector3 n, Vector3 u, Vector3 w, float r, float dome, float region)
        {
            const int seg = 10;
            int center = Add(c + n * dome, region);
            int start = V.Count;
            for (int j = 0; j < seg; j++)
            {
                float a = j * Mathf.PI * 2f / seg;
                Add(c + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * r, region);
            }
            for (int j = 0; j < seg; j++) Tri(center, start + (j + 1) % seg, start + j);
        }

        // ---- wings: span stations (right wing), arm | forearm | hand ----
        static readonly float[] WX = { 0.040f, 0.150f, 0.240f, 0.290f, 0.330f, 0.360f, 0.385f };
        static readonly float[] WLe = { 0.050f, 0.064f, 0.058f, 0.044f, 0.026f, 0.008f, -0.016f };
        static readonly float[] WTe = { -0.060f, -0.085f, -0.092f, -0.078f, -0.084f, -0.064f, -0.040f };
        static readonly float[] WT = { 0.018f, 0.016f, 0.012f, 0.009f, 0.007f, 0.005f, 0.003f };
        // The station AT a joint belongs to the inner segment, so the strip stays closed when the joint turns.
        static readonly float[] WSeg = { 0f, 0f, 1f, 2f, 2f, 2f, 2f };
        const float WingY = 0.025f;

        static void Wing(float side)
        {
            int n = WX.Length;
            float spanLen = WX[n - 1] - WX[0];
            // Top surface: nose, hump, trail; bottom: nose, belly, trail (separate rows: the leading/trailing edges are creases).
            int topStart = V.Count;
            for (int i = 0; i < n; i++)
            {
                float c = WLe[i] - WTe[i], s = (WX[i] - WX[0]) / spanLen, x = WX[i] * side;
                Add(new Vector3(x, WingY, WLe[i]), 5f, s, 0f, 1f, side, WSeg[i]);
                Add(new Vector3(x, WingY + WT[i], WLe[i] - 0.28f * c), 5f, s, 0.28f, 1f, side, WSeg[i]);
                Add(new Vector3(x, WingY - 0.002f, WTe[i]), 5f, s, 1f, 1f, side, WSeg[i]);
            }
            int botStart = V.Count;
            for (int i = 0; i < n; i++)
            {
                float c = WLe[i] - WTe[i], s = (WX[i] - WX[0]) / spanLen, x = WX[i] * side;
                Add(new Vector3(x, WingY, WLe[i]), 5f, s, 0f, 0f, side, WSeg[i]);
                Add(new Vector3(x, WingY - 0.35f * WT[i], WLe[i] - 0.25f * c), 5f, s, 0.25f, 0f, side, WSeg[i]);
                Add(new Vector3(x, WingY - 0.002f, WTe[i]), 5f, s, 1f, 0f, side, WSeg[i]);
            }
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < 2; k++)
                {
                    int a = topStart + i * 3 + k, b = a + 1, c = a + 3, d = a + 4;
                    Quad(a, c, d, b, side);
                    int e = botStart + i * 3 + k, f = e + 1, g = e + 3, h = e + 4;
                    Quad(e, g, h, f, side);
                }
            // tip cap
            int last = n - 1;
            float s1 = 1f, x1 = WX[last] * side;
            float cl = WLe[last] - WTe[last];
            int p0 = Add(new Vector3(x1, WingY, WLe[last]), 5f, s1, 0f, 1f, side, 2f);
            int p1 = Add(new Vector3(x1, WingY + WT[last], WLe[last] - 0.28f * cl), 5f, s1, 0.28f, 1f, side, 2f);
            int p2 = Add(new Vector3(x1, WingY - 0.002f, WTe[last]), 5f, s1, 1f, 1f, side, 2f);
            int p3 = Add(new Vector3(x1, WingY - 0.35f * WT[last], WLe[last] - 0.25f * cl), 5f, s1, 0.25f, 0f, side, 2f);
            Quad(p0, p3, p2, p1, side);
        }

        static void Quad(int a, int b, int c, int d, float side)
        {
            if (side > 0f) { Tri(a, b, c); Tri(a, c, d); }
            else { Tri(a, c, b); Tri(a, d, c); }
        }

        // ---- tail fan: rounded end with small notches ----
        static void Tail()
        {
            const int n = 7;
            var baseTop = new Vector3(0f, 0.028f, -0.120f);
            var baseBot = new Vector3(0f, 0.002f, -0.120f);
            int ct = Add(baseTop, 6f, 0f);
            int cb = Add(baseBot, 6f, 0f, 0f, 0f);
            int topStart = V.Count;
            for (int i = 0; i < n; i++) Add(TailPoint(i, n, true), 6f, 1f);
            int botStart = V.Count;
            for (int i = 0; i < n; i++) Add(TailPoint(i, n, false), 6f, 1f, 0f, 0f);
            for (int i = 0; i < n - 1; i++)
            {
                Tri(ct, topStart + i + 1, topStart + i);
                Tri(cb, botStart + i, botStart + i + 1);
            }
            // rim
            int rim = V.Count;
            for (int i = 0; i < n; i++) { Add(TailPoint(i, n, true), 6f, 1f); Add(TailPoint(i, n, false), 6f, 1f, 0f, 0f); }
            for (int i = 0; i < n - 1; i++)
            {
                int a = rim + i * 2, b = a + 1, c = a + 2, d = a + 3;
                Tri(a, d, b);
                Tri(a, c, d);
            }
        }

        static Vector3 TailPoint(int i, int n, bool top)
        {
            float t = i / (float)(n - 1);
            // A shallow roof: thicker along the middle feathers, so the fan reads as a wedge from the side, not a stick.
            float mid = 1f - Mathf.Abs(t - 0.5f) * 2f;
            float y = top ? 0.004f + 0.009f * mid : -0.003f - 0.005f * mid;
            float ang = Mathf.Lerp(-0.62f, 0.62f, t);
            float r = (i % 2 == 0) ? 0.150f : 0.141f;
            if (i == 0 || i == n - 1) r = 0.128f;
            return new Vector3(Mathf.Sin(ang) * r * 0.85f, 0.014f + y - (r - 0.12f) * 0.05f, -0.125f - Mathf.Cos(ang) * r);
        }
    }
}
