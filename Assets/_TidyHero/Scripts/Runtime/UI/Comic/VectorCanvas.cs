using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TidyHero.UI
{
    /// <summary>
    /// A small software vector painter for flat icon art: SVG-style paths (M L Q C Z, absolute), flattened finely,
    /// filled (non-zero) or stroked with true round joins and caps, then composited into a premultiplied buffer with
    /// analytic horizontal + 6x vertical coverage. <see cref="ToTexture"/> builds correct (premultiplied) mips, so the
    /// edges stay clean from the shop's big circle down to the HUD badge. Used once per icon, never per frame.
    /// Authoring space is y-down; <paramref name="viewMin"/> .. viewMin + viewSize maps onto the texture.
    /// </summary>
    public sealed class VectorCanvas
    {
        const int SubScans = 6;

        public readonly int Size;
        readonly float[] px;
        readonly float[] row;
        readonly float scale;
        readonly Vector2 viewMin;
        float[] clip;

        readonly List<Vector2> pts = new(256);
        readonly List<int> starts = new(8);
        readonly List<bool> closed = new(8);
        readonly List<Vector4> segs = new(512);

        float[] keys = new float[256], ends = new float[256];
        int[] dirs = new int[256];

        public VectorCanvas(int size, Vector2 viewMin, float viewSize)
        {
            Size = size;
            this.viewMin = viewMin;
            scale = size / viewSize;
            px = new float[size * size * 4];
            row = new float[size];
        }

        // ------------------------------------------------------------ path building

        Vector2 Map(float x, float y) => new((x - viewMin.x) * scale, (y - viewMin.y) * scale);

        public VectorCanvas Clear()
        {
            pts.Clear(); starts.Clear(); closed.Clear();
            return this;
        }

        /// <summary>Replaces the current path with an SVG-style one: absolute M, L, Q, C, Z.</summary>
        public VectorCanvas Path(string d) => Clear().Add(d);

        /// <summary>Appends an SVG-style path to the current one.</summary>
        public VectorCanvas Add(string d)
        {
            int i = 0;
            char cmd = 'M';
            Vector2 cur = Vector2.zero;
            while (true)
            {
                SkipSeparators(d, ref i);
                if (i >= d.Length) break;
                if (char.IsLetter(d[i])) cmd = d[i++];
                switch (cmd)
                {
                    case 'M':
                        cur = Map(Num(d, ref i), Num(d, ref i));
                        starts.Add(pts.Count); closed.Add(false); pts.Add(cur);
                        cmd = 'L';
                        break;
                    case 'L':
                        cur = Map(Num(d, ref i), Num(d, ref i));
                        pts.Add(cur);
                        break;
                    case 'Q':
                    {
                        Vector2 a = Map(Num(d, ref i), Num(d, ref i)), b = Map(Num(d, ref i), Num(d, ref i));
                        Vector2 c1 = cur + (a - cur) * (2f / 3f), c2 = b + (a - b) * (2f / 3f);
                        Cubic(cur, c1, c2, b);
                        cur = b;
                        break;
                    }
                    case 'C':
                    {
                        Vector2 a = Map(Num(d, ref i), Num(d, ref i)), b = Map(Num(d, ref i), Num(d, ref i)), c = Map(Num(d, ref i), Num(d, ref i));
                        Cubic(cur, a, b, c);
                        cur = c;
                        break;
                    }
                    case 'Z':
                        if (closed.Count > 0) closed[^1] = true;
                        if (starts.Count > 0) cur = pts[starts[^1]];
                        cmd = 'M';
                        break;
                    default:
                        throw new FormatException($"VectorCanvas: unknown path command '{cmd}'");
                }
            }
            return this;
        }

        void Cubic(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float len = (b - a).magnitude + (c - b).magnitude + (d - c).magnitude;
            int n = Mathf.Clamp(Mathf.CeilToInt(len / 2f), 6, 64);
            for (int k = 1; k <= n; k++)
            {
                float t = k / (float)n, u = 1f - t;
                pts.Add(u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d);
            }
        }

        static void SkipSeparators(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == ',' || s[i] == '\n' || s[i] == '\t')) i++;
        }

        static float Num(string s, ref int i)
        {
            SkipSeparators(s, ref i);
            int b = i;
            if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
            return float.Parse(s.AsSpan(b, i - b), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        /// <summary>Replaces the current path with an ellipse, optionally rotated (degrees, clockwise on screen).</summary>
        public VectorCanvas Ellipse(float cx, float cy, float rx, float ry, float deg = 0f)
        {
            Clear();
            int n = Mathf.Clamp(Mathf.CeilToInt((rx + ry) * scale * 1.6f), 32, 240);
            float cos = Mathf.Cos(deg * Mathf.Deg2Rad), sin = Mathf.Sin(deg * Mathf.Deg2Rad);
            starts.Add(0); closed.Add(true);
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * rx, y = Mathf.Sin(a) * ry;
                pts.Add(Map(cx + x * cos - y * sin, cy + x * sin + y * cos));
            }
            return this;
        }

        public VectorCanvas Circle(float cx, float cy, float r) => Ellipse(cx, cy, r, r);

        /// <summary>Replaces the current path with a rounded rectangle around (cx, cy), optionally rotated.</summary>
        public VectorCanvas RoundRect(float cx, float cy, float w, float h, float r, float deg = 0f)
        {
            Clear();
            float cos = Mathf.Cos(deg * Mathf.Deg2Rad), sin = Mathf.Sin(deg * Mathf.Deg2Rad);
            float hx = w * 0.5f - r, hy = h * 0.5f - r;
            starts.Add(0); closed.Add(true);
            const int perCorner = 14;
            for (int k = 0; k < 4; k++)
            {
                float qx = k is 0 or 3 ? hx : -hx, qy = k < 2 ? hy : -hy;
                for (int i = 0; i <= perCorner; i++)
                {
                    float a = (k + i / (float)perCorner) * Mathf.PI * 0.5f;
                    float x = qx + Mathf.Cos(a) * r, y = qy + Mathf.Sin(a) * r;
                    pts.Add(Map(cx + x * cos - y * sin, cy + x * sin + y * cos));
                }
            }
            return this;
        }

        /// <summary>Replaces the current path with an Archimedean spiral (open), for strokes.</summary>
        public VectorCanvas Spiral(float cx, float cy, float rx0, float ry0, float rx1, float ry1, float startDeg, float turns)
        {
            Clear();
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(turns) * 96f), 8, 1024);
            starts.Add(0); closed.Add(false);
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float a = (startDeg + turns * 360f * t) * Mathf.Deg2Rad;
                pts.Add(Map(cx + Mathf.Cos(a) * Mathf.Lerp(rx0, rx1, t), cy + Mathf.Sin(a) * Mathf.Lerp(ry0, ry1, t)));
            }
            return this;
        }

        // ------------------------------------------------------------ painting

        public VectorCanvas Fill(Color c)
        {
            BuildSegments(true);
            Raster(false, 0f, c, null);
            return this;
        }

        /// <summary>Round-joined, round-capped stroke of the current path; width in authoring units.</summary>
        public VectorCanvas Stroke(Color c, float width)
        {
            BuildSegments(false);
            Raster(true, width * 0.5f * scale, c, null);
            return this;
        }

        /// <summary>Dashed stroke with round caps (dash and gap in authoring units).</summary>
        public VectorCanvas Dashed(Color c, float width, float dash, float gap)
        {
            BuildSegments(false);
            float on = dash * scale, off = gap * scale;
            if (!(on >= 0.5f)) on = 0.5f; // also catches NaN
            if (!(off >= 0.5f)) off = 0.5f;
            var source = new List<Vector4>(segs);
            segs.Clear();
            // Distance left in the current dash/gap: never derived from a growing total, so rounding can't stall it.
            bool drawing = true;
            float remain = on;
            foreach (Vector4 s in source)
            {
                var a = new Vector2(s.x, s.y);
                var b = new Vector2(s.z, s.w);
                float len = (b - a).magnitude, at = 0f;
                if (!(len >= 1e-4f) || len > 1e6f) continue;
                // Every pass ends a dash/gap (>= 0.5 long) or the segment, so this bound is never reached in normal use.
                int maxSteps = Mathf.CeilToInt(len / 0.5f) + 2;
                for (int guard = 0; guard < maxSteps && len - at > 1e-4f; guard++)
                {
                    float step = Mathf.Min(remain, len - at);
                    if (drawing)
                    {
                        Vector2 p = Vector2.Lerp(a, b, at / len), q = Vector2.Lerp(a, b, (at + step) / len);
                        segs.Add(new Vector4(p.x, p.y, q.x, q.y));
                    }
                    at += step;
                    remain -= step;
                    if (remain <= 1e-4f)
                    {
                        drawing = !drawing;
                        remain = drawing ? on : off;
                    }
                }
            }
            Raster(true, width * 0.5f * scale, c, null);
            return this;
        }

        /// <summary>Limits painting to the current path's area until <see cref="EndClip"/>.</summary>
        public VectorCanvas BeginClip()
        {
            BuildSegments(true);
            var mask = new float[Size * Size];
            Raster(false, 0f, Color.white, mask);
            clip = mask;
            return this;
        }

        public VectorCanvas EndClip()
        {
            clip = null;
            return this;
        }

        void BuildSegments(bool forceClose)
        {
            segs.Clear();
            for (int k = 0; k < starts.Count; k++)
            {
                int b = starts[k], e = k + 1 < starts.Count ? starts[k + 1] : pts.Count;
                for (int i = b; i + 1 < e; i++) AddSegment(pts[i], pts[i + 1]);
                if ((forceClose || closed[k]) && e - b > 1) AddSegment(pts[e - 1], pts[b]);
            }
        }

        void AddSegment(Vector2 a, Vector2 b)
        {
            // Non-finite or absurd coordinates never reach the scan loops.
            const float Limit = 1e6f;
            if (!(Mathf.Abs(a.x) < Limit && Mathf.Abs(a.y) < Limit && Mathf.Abs(b.x) < Limit && Mathf.Abs(b.y) < Limit)) return;
            segs.Add(new Vector4(a.x, a.y, b.x, b.y));
        }

        void Raster(bool stroke, float halfWidth, Color c, float[] capture)
        {
            if (segs.Count == 0) return;
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (Vector4 s in segs)
            {
                minY = Mathf.Min(minY, Mathf.Min(s.y, s.w));
                maxY = Mathf.Max(maxY, Mathf.Max(s.y, s.w));
            }
            int y0 = Mathf.Max(0, Mathf.FloorToInt(minY - halfWidth - 1f));
            int y1 = Mathf.Min(Size - 1, Mathf.CeilToInt(maxY + halfWidth + 1f));
            EnsureCapacity(segs.Count * 2 + 8);
            float weight = 1f / SubScans;

            for (int y = y0; y <= y1; y++)
            {
                Array.Clear(row, 0, Size);
                bool any = false;
                for (int k = 0; k < SubScans; k++)
                {
                    float sy = y + (k + 0.5f) / SubScans;
                    any |= stroke ? ScanStroke(sy, halfWidth, weight) : ScanFill(sy, weight);
                }
                if (!any) continue;

                for (int x = 0; x < Size; x++)
                {
                    float cov = row[x];
                    if (cov <= 0f) continue;
                    if (cov > 1f) cov = 1f;
                    int idx = y * Size + x;
                    if (capture != null)
                    {
                        capture[idx] = clip != null ? cov * clip[idx] : cov;
                        continue;
                    }
                    if (clip != null) cov *= clip[idx];
                    float sa = cov * c.a;
                    if (sa <= 0f) continue;
                    int p = idx * 4;
                    float inv = 1f - sa;
                    px[p] = c.r * sa + px[p] * inv;
                    px[p + 1] = c.g * sa + px[p + 1] * inv;
                    px[p + 2] = c.b * sa + px[p + 2] * inv;
                    px[p + 3] = sa + px[p + 3] * inv;
                }
            }
        }

        void EnsureCapacity(int n)
        {
            if (keys.Length >= n) return;
            keys = new float[n];
            ends = new float[n];
            dirs = new int[n];
        }

        bool ScanFill(float sy, float weight)
        {
            int n = 0;
            for (int i = 0; i < segs.Count; i++)
            {
                Vector4 s = segs[i];
                if (s.y <= sy == s.w <= sy) continue;
                keys[n] = s.x + (sy - s.y) / (s.w - s.y) * (s.z - s.x);
                dirs[n] = s.w > s.y ? 1 : -1;
                n++;
            }
            if (n < 2) return false;
            Array.Sort(keys, dirs, 0, n);
            int wind = 0;
            for (int i = 0; i < n - 1; i++)
            {
                wind += dirs[i];
                if (wind != 0) Span(keys[i], keys[i + 1], weight);
            }
            return true;
        }

        bool ScanStroke(float sy, float r, float weight)
        {
            int n = 0;
            float r2 = r * r;
            for (int i = 0; i < segs.Count; i++)
            {
                Vector4 s = segs[i];
                if (sy < Mathf.Min(s.y, s.w) - r || sy > Mathf.Max(s.y, s.w) + r) continue;

                // The capsule is convex, so its slice is one interval: extend it over both end circles and the body.
                float lo = float.MaxValue, hi = float.MinValue;
                Circle(s.x, s.y, sy, r2, ref lo, ref hi);
                Circle(s.z, s.w, sy, r2, ref lo, ref hi);
                float dx = s.z - s.x, dy = s.w - s.y, len = Mathf.Sqrt(dx * dx + dy * dy);
                if (len > 1e-5f)
                {
                    float nx = -dy / len * r, ny = dx / len * r;
                    Edge(s.x + nx, s.y + ny, s.z + nx, s.w + ny, sy, ref lo, ref hi);
                    Edge(s.x - nx, s.y - ny, s.z - nx, s.w - ny, sy, ref lo, ref hi);
                    Edge(s.x + nx, s.y + ny, s.x - nx, s.y - ny, sy, ref lo, ref hi);
                    Edge(s.z + nx, s.w + ny, s.z - nx, s.w - ny, sy, ref lo, ref hi);
                }
                if (hi <= lo) continue;
                keys[n] = lo;
                ends[n] = hi;
                n++;
            }
            if (n == 0) return false;
            Array.Sort(keys, ends, 0, n);
            float a = keys[0], b = ends[0];
            for (int i = 1; i < n; i++)
            {
                if (keys[i] <= b) { if (ends[i] > b) b = ends[i]; continue; }
                Span(a, b, weight);
                a = keys[i];
                b = ends[i];
            }
            Span(a, b, weight);
            return true;
        }

        static void Circle(float cx, float cy, float sy, float r2, ref float lo, ref float hi)
        {
            float d = sy - cy, q = r2 - d * d;
            if (q <= 0f) return;
            q = Mathf.Sqrt(q);
            if (cx - q < lo) lo = cx - q;
            if (cx + q > hi) hi = cx + q;
        }

        static void Edge(float ax, float ay, float bx, float by, float sy, ref float lo, ref float hi)
        {
            if (ay <= sy == by <= sy) return;
            float x = ax + (sy - ay) / (by - ay) * (bx - ax);
            if (x < lo) lo = x;
            if (x > hi) hi = x;
        }

        void Span(float x0, float x1, float weight)
        {
            x0 = Mathf.Clamp(x0, 0f, Size);
            x1 = Mathf.Clamp(x1, 0f, Size);
            if (x1 <= x0) return;
            int i0 = (int)x0, i1 = (int)x1;
            if (i0 == i1) { row[i0] += (x1 - x0) * weight; return; }
            row[i0] += (i0 + 1 - x0) * weight;
            for (int i = i0 + 1; i < i1; i++) row[i] += weight;
            if (i1 < Size) row[i1] += (x1 - i1) * weight;
        }

        // ------------------------------------------------------------ output

        /// <summary>Straight-alpha pixels, bottom row first (Unity's order), with color bled into the clear area.</summary>
        public Color32[] ToPixels() => Level(px, Size);

        /// <summary>
        /// Takes <paramref name="desaturate"/> of the color out and moves everything <paramref name="fade"/> toward
        /// <paramref name="paper"/> (locked / unavailable art). Works on the premultiplied buffer, so edges stay clean.
        /// </summary>
        public VectorCanvas Mute(float desaturate, Color paper, float fade)
        {
            for (int q = 0; q < px.Length; q += 4)
            {
                float a = px[q + 3];
                if (a <= 0f) continue;
                float l = px[q] * 0.299f + px[q + 1] * 0.587f + px[q + 2] * 0.114f;
                for (int c = 0; c < 3; c++)
                    px[q + c] = Mathf.Lerp(Mathf.Lerp(px[q + c], l, desaturate), paper[c] * a, fade);
            }
            return this;
        }

        static Color32[] Level(float[] p, int size)
        {
            var o = new Color32[size * size];
            var known = new bool[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int s = y * size + x, d = (size - 1 - y) * size + x, q = s * 4;
                float a = p[q + 3];
                if (a <= 0.002f) continue;
                o[d] = new Color32(To8(p[q] / a), To8(p[q + 1] / a), To8(p[q + 2] / a), To8(a));
                known[d] = true;
            }
            Bleed(o, known, size);
            return o;
        }

        /// <summary>Clear pixels take their neighbors' color so bilinear filtering never pulls in black at a light edge.</summary>
        static void Bleed(Color32[] o, bool[] known, int size)
        {
            var next = new List<int>();
            for (int pass = 0; pass < 3; pass++)
            {
                next.Clear();
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x;
                    if (known[i]) continue;
                    int r = 0, g = 0, b = 0, n = 0;
                    if (x > 0 && known[i - 1]) { r += o[i - 1].r; g += o[i - 1].g; b += o[i - 1].b; n++; }
                    if (x < size - 1 && known[i + 1]) { r += o[i + 1].r; g += o[i + 1].g; b += o[i + 1].b; n++; }
                    if (y > 0 && known[i - size]) { r += o[i - size].r; g += o[i - size].g; b += o[i - size].b; n++; }
                    if (y < size - 1 && known[i + size]) { r += o[i + size].r; g += o[i + size].g; b += o[i + size].b; n++; }
                    if (n == 0) continue;
                    o[i] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 0);
                    next.Add(i);
                }
                if (next.Count == 0) break;
                foreach (int i in next) known[i] = true;
            }
        }

        static byte To8(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        /// <summary>A trilinear, mipmapped, non-readable texture; mips are averaged premultiplied, so edges don't darken.</summary>
        public Texture2D ToTexture(string name)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 1,
                hideFlags = HideFlags.HideAndDontSave,
            };
            float[] level = px;
            int size = Size;
            for (int mip = 0; mip < tex.mipmapCount; mip++)
            {
                tex.SetPixels32(Level(level, size), mip);
                if (size == 1) break;
                level = Halve(level, size);
                size = Mathf.Max(1, size / 2);
            }
            tex.Apply(false, true);
            return tex;
        }

        static float[] Halve(float[] p, int size)
        {
            int half = Mathf.Max(1, size / 2);
            var o = new float[half * half * 4];
            for (int y = 0; y < half; y++)
            for (int x = 0; x < half; x++)
            for (int c = 0; c < 4; c++)
            {
                int x1 = Mathf.Min(size - 1, x * 2 + 1), y1 = Mathf.Min(size - 1, y * 2 + 1);
                o[(y * half + x) * 4 + c] = 0.25f * (p[(y * 2 * size + x * 2) * 4 + c] + p[(y * 2 * size + x1) * 4 + c]
                                                     + p[(y1 * size + x * 2) * 4 + c] + p[(y1 * size + x1) * 4 + c]);
            }
            return o;
        }
    }
}
