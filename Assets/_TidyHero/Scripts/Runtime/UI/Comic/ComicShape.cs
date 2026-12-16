using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    public enum ComicShapeKind { RoundRect, Ellipse, Burst, Cloud, Polygon, Dots }

    /// <summary>
    /// The comic kit's one drawing primitive: a vector shape (rounded rect, ellipse, starburst, cloud or a
    /// custom polygon) with a thick ink outline, a hard offset shadow, optional halftone dots and an optional
    /// speech-bubble tail (triangle, or thought-bubble circles). Edges get a 1-unit alpha fringe, so they
    /// stay smooth and razor sharp at any resolution without textures or MSAA.
    ///
    /// The rect is the OUTER edge of the outline; the shadow hangs outside it. The mesh is rebuilt only
    /// when a property or the rect size changes (never per frame). Tint at runtime with
    /// <c>canvasRenderer.SetColor</c>/<c>CrossFadeColor</c>: ink stays ink, the fill takes the tint.
    /// All shapes share one texture (<see cref="ComicTheme.DotTexture"/>), so they batch together.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ComicShape : MaskableGraphic
    {
        ComicShapeKind kind = ComicShapeKind.RoundRect;
        Color fill = Color.white, ink = ComicTheme.Ink, shadowColor = ComicTheme.Ink, dots = new(0, 0, 0, 0);
        float line = ComicTheme.Line, corner = ComicTheme.Corner;
        Vector2 drop = ComicTheme.Drop;
        float dotCell = 13f, dotMin = 0.06f, dotMax = 0.4f;
        Vector2 dotDir = new(1f, -1f);
        int spikes = 14, seed = 1;
        float spikeDepth = 0.72f, spikeJitter = 0.16f, bump = 26f;
        Vector2[] points;
        Vector2 polyCenter;
        bool hasTail, thought;
        Vector2 tailBase = new(0.3f, 0f), tailTip = new(-26f, -40f);
        float tailWidth = 36f;

        static void Mark(ComicShape s) => s.SetVerticesDirty();

        public ComicShapeKind Kind { get => kind; set { if (kind != value) { kind = value; Mark(this); } } }
        public Color Fill { get => fill; set { if (fill != value) { fill = value; Mark(this); } } }
        public Color Ink { get => ink; set { if (ink != value) { ink = value; Mark(this); } } }
        public Color ShadowColor { get => shadowColor; set { if (shadowColor != value) { shadowColor = value; Mark(this); } } }
        /// <summary>Halftone dot color (alpha 0 = no dots).</summary>
        public Color Dots { get => dots; set { if (dots != value) { dots = value; Mark(this); } } }
        public float Line { get => line; set { if (!Mathf.Approximately(line, value)) { line = value; Mark(this); } } }
        public float Corner { get => corner; set { if (!Mathf.Approximately(corner, value)) { corner = value; Mark(this); } } }
        /// <summary>Hard shadow offset (zero = none).</summary>
        public Vector2 Drop { get => drop; set { if (drop != value) { drop = value; Mark(this); } } }

        /// <summary>Halftone grid spacing, dot radius range (fraction of the cell) and the direction in which dots grow.</summary>
        public void SetHalftone(Color color, float cell = 13f, float min = 0.06f, float max = 0.4f, Vector2? growToward = null)
        {
            dots = color; dotCell = Mathf.Max(4f, cell); dotMin = min; dotMax = max;
            dotDir = growToward ?? new Vector2(1f, -1f);
            Mark(this);
        }

        public void SetBurst(int spikeCount, float depth = 0.72f, int randomSeed = 1, float jitter = 0.16f)
        {
            spikes = Mathf.Max(3, spikeCount); spikeDepth = depth; seed = randomSeed; spikeJitter = jitter;
            Mark(this);
        }

        /// <summary>Cloud bump size in units.</summary>
        public float Bump { get => bump; set { if (!Mathf.Approximately(bump, value)) { bump = value; Mark(this); } } }

        /// <summary>Custom outline in -1..1 rect space (counter-clockwise or not), fanned from <paramref name="center"/>.</summary>
        public void SetPolygon(Vector2[] pts, Vector2 center = default)
        {
            points = pts; polyCenter = center;
            Mark(this);
        }

        /// <summary>
        /// Speech-bubble tail: <paramref name="baseAt"/> is a point on the rect border in 0..1 rect space
        /// (e.g. (0.3, 0) = bottom edge, 30% from the left), <paramref name="tip"/> the tip offset from it in units.
        /// </summary>
        public void SetTail(Vector2 baseAt, Vector2 tip, float width = 36f, bool thoughtBubbles = false)
        {
            hasTail = true; tailBase = baseAt; tailTip = tip; tailWidth = width; thought = thoughtBubbles;
            Mark(this);
        }

        public void ClearTail()
        {
            if (!hasTail) return;
            hasTail = false;
            Mark(this);
        }

        public override Texture mainTexture => ComicTheme.DotTexture;

        // ------------------------------------------------------------------ mesh

        const float Fringe = 1.1f;
        static readonly Vector2 SolidUv = new(0.5f, 0.5f);
        static readonly List<UIVertex> Verts = new();
        static readonly List<int> Tris = new();
        static readonly List<(List<Vector2> pts, Vector2 center)> Parts = new();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            if (r.width < 1f || r.height < 1f) return;
            Verts.Clear();
            Tris.Clear();
            Color tint = color;

            if (kind == ComicShapeKind.Dots)
            {
                if (dots.a > 0f) Halftone(null, r, Mul(dots, tint), false);
                vh.AddUIVertexStream(Verts, Tris);
                return;
            }

            float o = Mathf.Max(0f, line);
            var fr = new Rect(r.xMin + o, r.yMin + o, Mathf.Max(1f, r.width - 2f * o), Mathf.Max(1f, r.height - 2f * o));

            Parts.Clear();
            List<Vector2> main = MainPath(fr, o);
            Parts.Add((main, kind == ComicShapeKind.Polygon ? fr.center + Vector2.Scale(polyCenter, fr.size * 0.5f) : fr.center));
            if (hasTail) AddTail(r);

            Color shadowC = new(shadowColor.r, shadowColor.g, shadowColor.b, shadowColor.a * tint.a);
            Color inkC = new(ink.r, ink.g, ink.b, ink.a * tint.a);

            if (drop != Vector2.zero && shadowC.a > 0f)
                foreach (var (pts, c) in Parts) Poly(o > 0f ? Offset(pts, o) : pts, c, shadowC, drop);
            if (o > 0f && inkC.a > 0f)
                foreach (var (pts, c) in Parts) Poly(Offset(pts, o), c, inkC, Vector2.zero);
            Color fillC = Mul(fill, tint);
            foreach (var (pts, c) in Parts) Poly(pts, c, fillC, Vector2.zero);
            if (dots.a > 0f) Halftone(main, fr, Mul(dots, tint), kind == ComicShapeKind.RoundRect);

            vh.AddUIVertexStream(Verts, Tris);
        }

        static Color Mul(Color a, Color b) => new(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);

        List<Vector2> MainPath(Rect fr, float o)
        {
            var p = new List<Vector2>(96);
            Vector2 c = fr.center, h = fr.size * 0.5f;
            switch (kind)
            {
                case ComicShapeKind.Ellipse:
                {
                    int n = Mathf.Clamp(Mathf.RoundToInt((h.x + h.y) * 0.35f), 32, 96);
                    for (int i = 0; i < n; i++)
                    {
                        float a = i / (float)n * Mathf.PI * 2f;
                        p.Add(c + new Vector2(Mathf.Cos(a) * h.x, Mathf.Sin(a) * h.y));
                    }
                    break;
                }
                case ComicShapeKind.Burst:
                {
                    var rng = new System.Random(seed);
                    int n = spikes;
                    float phase = (float)rng.NextDouble() * 0.6f;
                    var tip = new float[n];
                    for (int i = 0; i < n; i++) tip[i] = 1f - spikeJitter * (float)rng.NextDouble();
                    for (int i = 0; i < n; i++)
                    {
                        float valley = spikeDepth * Mathf.Lerp(0.96f, 1.04f, (float)rng.NextDouble());
                        float a0 = (i + phase) / n * Mathf.PI * 2f;
                        float a1 = (i + 0.5f + phase + Mathf.Lerp(-0.12f, 0.12f, (float)rng.NextDouble())) / n * Mathf.PI * 2f;
                        p.Add(c + new Vector2(Mathf.Cos(a0) * h.x * valley, Mathf.Sin(a0) * h.y * valley));
                        p.Add(c + new Vector2(Mathf.Cos(a1) * h.x * tip[i], Mathf.Sin(a1) * h.y * tip[i]));
                    }
                    break;
                }
                case ComicShapeKind.Cloud:
                    CloudPath(p, c, h);
                    break;
                case ComicShapeKind.Polygon when points is { Length: >= 3 }:
                    foreach (Vector2 q in points) p.Add(c + Vector2.Scale(q, h));
                    break;
                default:
                {
                    float rr = Mathf.Min(Mathf.Max(0f, corner - o), Mathf.Min(h.x, h.y));
                    if (rr < 0.5f)
                    {
                        p.Add(new Vector2(fr.xMax, fr.yMin)); p.Add(new Vector2(fr.xMax, fr.yMax));
                        p.Add(new Vector2(fr.xMin, fr.yMax)); p.Add(new Vector2(fr.xMin, fr.yMin));
                        break;
                    }
                    const int seg = 7;
                    Vector2[] centers =
                    {
                        new(fr.xMax - rr, fr.yMin + rr), new(fr.xMax - rr, fr.yMax - rr),
                        new(fr.xMin + rr, fr.yMax - rr), new(fr.xMin + rr, fr.yMin + rr),
                    };
                    for (int k = 0; k < 4; k++)
                    for (int i = 0; i <= seg; i++)
                    {
                        float a = (-90f + k * 90f + i * 90f / seg) * Mathf.Deg2Rad;
                        p.Add(centers[k] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr);
                    }
                    break;
                }
            }
            if (SignedArea(p) < 0f) p.Reverse();
            return p;
        }

        /// <summary>Round bumps of a constant size (in units) along an ellipse, so wide clouds don't stretch.</summary>
        void CloudPath(List<Vector2> p, Vector2 c, Vector2 h)
        {
            float b = Mathf.Min(bump, Mathf.Min(h.x, h.y) * 0.45f);
            Vector2 e = new(Mathf.Max(4f, h.x - b * 0.55f), Mathf.Max(4f, h.y - b * 0.55f));
            const int samples = 256;
            var ring = new Vector2[samples + 1];
            var len = new float[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                float a = i / (float)samples * Mathf.PI * 2f + 0.3f;
                ring[i] = new Vector2(Mathf.Cos(a) * e.x, Mathf.Sin(a) * e.y);
                if (i > 0) len[i] = len[i - 1] + Vector2.Distance(ring[i], ring[i - 1]);
            }
            float total = len[samples];
            int count = Mathf.Max(6, Mathf.RoundToInt(total / (b * 1.9f)));
            var rng = new System.Random(seed);
            var knots = new Vector2[count];
            for (int k = 0, j = 0; k < count; k++)
            {
                float target = total * (k + 0.15f * (float)rng.NextDouble()) / count;
                while (j < samples - 1 && len[j + 1] < target) j++;
                float t = Mathf.InverseLerp(len[j], len[j + 1], target);
                knots[k] = Vector2.Lerp(ring[j], ring[j + 1], t);
            }
            const int per = 9;
            for (int k = 0; k < count; k++)
            {
                Vector2 a = knots[k], z = knots[(k + 1) % count];
                Vector2 chord = z - a;
                Vector2 outN = new Vector2(chord.y, -chord.x).normalized; // CCW ring: right normal points out
                float height = Mathf.Min(b, chord.magnitude * 0.55f) * Mathf.Lerp(0.85f, 1.1f, (float)rng.NextDouble());
                for (int i = 0; i < per; i++)
                {
                    float t = i / (float)per;
                    p.Add(c + Vector2.Lerp(a, z, t) + outN * (height * Mathf.Sqrt(Mathf.Sin(Mathf.PI * t))));
                }
            }
        }

        void AddTail(Rect r)
        {
            Vector2 b = new(r.xMin + tailBase.x * r.width, r.yMin + tailBase.y * r.height);
            Vector2 tip = b + tailTip;
            // Inward direction (into the body) from the side the base sits on.
            bool horizontalEdge = tailBase.y <= 0.001f || tailBase.y >= 0.999f;
            Vector2 inward = horizontalEdge ? new Vector2(0f, tailBase.y <= 0.5f ? 1f : -1f) : new Vector2(tailBase.x <= 0.5f ? 1f : -1f, 0f);
            Vector2 along = new(inward.y, -inward.x);

            if (thought)
            {
                for (int i = 0; i < 3; i++)
                {
                    float t = 0.28f + 0.36f * i;
                    float rad = tailWidth * 0.5f * (0.78f - 0.22f * i);
                    Vector2 at = Vector2.Lerp(b, tip, t);
                    var circle = new List<Vector2>(24);
                    for (int k = 0; k < 24; k++)
                    {
                        float a = k / 24f * Mathf.PI * 2f;
                        circle.Add(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad);
                    }
                    Parts.Add((circle, at));
                }
                return;
            }

            // The base sits well inside the body so its fill covers the body's outline at the joint.
            float push = Mathf.Min(r.width, r.height) * 0.28f + line;
            Vector2 b0 = b + inward * push - along * tailWidth * 0.5f;
            Vector2 b1 = b + inward * push + along * tailWidth * 0.5f;
            var tri = new List<Vector2> { b0, tip, b1 };
            if (SignedArea(tri) < 0f) tri.Reverse();
            Parts.Add((tri, (b0 + b1 + tip) / 3f));
        }

        /// <summary>Triangle fan with an alpha fringe on the rim.</summary>
        static void Poly(List<Vector2> pts, Vector2 center, Color c, Vector2 shift)
        {
            int n = pts.Count;
            if (n < 3) return;
            Color clear = new(c.r, c.g, c.b, 0f);
            int b = Verts.Count;
            Verts.Add(V(center + shift, c, SolidUv));
            for (int i = 0; i < n; i++) Verts.Add(V(pts[i] + shift, c, SolidUv));
            for (int i = 0; i < n; i++) Verts.Add(V(pts[i] + shift + Normal(pts, i) * Fringe, clear, SolidUv));
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Tris.Add(b); Tris.Add(b + 1 + i); Tris.Add(b + 1 + j);
                Tris.Add(b + 1 + i); Tris.Add(b + 1 + n + i); Tris.Add(b + 1 + n + j);
                Tris.Add(b + 1 + i); Tris.Add(b + 1 + n + j); Tris.Add(b + 1 + j);
            }
        }

        /// <summary>Mitred outward normal at a vertex of a counter-clockwise outline (length > 1 at corners, clamped).</summary>
        static Vector2 Normal(List<Vector2> p, int i)
        {
            int n = p.Count;
            Vector2 prev = p[(i - 1 + n) % n], cur = p[i], nxt = p[(i + 1) % n];
            Vector2 e1 = (cur - prev).normalized, e2 = (nxt - cur).normalized;
            Vector2 n1 = new(e1.y, -e1.x), n2 = new(e2.y, -e2.x);
            Vector2 m = n1 + n2;
            if (m.sqrMagnitude < 1e-6f) return n1;
            m.Normalize();
            float cos = Vector2.Dot(m, n1);
            return m / Mathf.Max(cos, 0.4f);
        }

        static List<Vector2> Offset(List<Vector2> p, float width)
        {
            var o = new List<Vector2>(p.Count);
            for (int i = 0; i < p.Count; i++) o.Add(p[i] + Normal(p, i) * width);
            return o;
        }

        static float SignedArea(List<Vector2> p)
        {
            float a = 0f;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) a += (p[j].x * p[i].y) - (p[i].x * p[j].y);
            return a * 0.5f;
        }

        /// <summary>Halftone dots on a 45° grid, kept inside the outline, growing toward <see cref="dotDir"/>.</summary>
        void Halftone(List<Vector2> poly, Rect bounds, Color c, bool roundRect)
        {
            Vector2 center = bounds.center, half = bounds.size * 0.5f;
            Vector2 dir = dotDir.sqrMagnitude > 1e-6f ? dotDir.normalized : Vector2.right;
            float extent = Mathf.Abs(half.x * dir.x) + Mathf.Abs(half.y * dir.y);
            float s = dotCell * 0.70710678f;
            int range = Mathf.CeilToInt((half.x + half.y) / s) + 1;
            float safe = Mathf.Max(corner, 2f);
            for (int u = -range; u <= range; u++)
            for (int v = -range; v <= range; v++)
            {
                Vector2 q = center + new Vector2((u - v) * s, (u + v) * s);
                float t = Mathf.Clamp01((Vector2.Dot(q - center, dir) / Mathf.Max(extent, 1f) + 1f) * 0.5f);
                float rad = dotCell * Mathf.Lerp(dotMin, dotMax, t * t);
                if (rad < 0.75f) continue;
                float edge = Mathf.Min(Mathf.Min(q.x - bounds.xMin, bounds.xMax - q.x), Mathf.Min(q.y - bounds.yMin, bounds.yMax - q.y));
                if (edge < rad + 1.5f) continue;
                if (poly != null && !(roundRect && edge > safe + rad + 2f))
                    if (!Inside(poly, q) || EdgeDistance(poly, q) < rad + 1.5f) continue;
                int b = Verts.Count;
                Verts.Add(V(q + new Vector2(-rad, -rad), c, new Vector2(0f, 0f)));
                Verts.Add(V(q + new Vector2(-rad, rad), c, new Vector2(0f, 1f)));
                Verts.Add(V(q + new Vector2(rad, rad), c, new Vector2(1f, 1f)));
                Verts.Add(V(q + new Vector2(rad, -rad), c, new Vector2(1f, 0f)));
                Tris.Add(b); Tris.Add(b + 1); Tris.Add(b + 2);
                Tris.Add(b); Tris.Add(b + 2); Tris.Add(b + 3);
                if (Verts.Count > 60000) return;
            }
        }

        static bool Inside(List<Vector2> poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        static float EdgeDistance(List<Vector2> poly, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[j], ab = poly[i] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                best = Mathf.Min(best, (a + ab * t - p).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }

        static UIVertex V(Vector2 pos, Color color, Vector2 uv)
        {
            UIVertex v = UIVertex.simpleVert;
            v.position = pos;
            v.color = color;
            v.uv0 = uv;
            return v;
        }
    }
}
