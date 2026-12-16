using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// A dashed ink line along a rounded rectangle (the highlighted "next" rows in the shop). Same texture and
    /// 1-unit alpha fringe as <see cref="ComicShape"/>, so it batches with it and stays sharp. The mesh is only
    /// rebuilt when the rect or a property changes.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ComicDashedBorder : MaskableGraphic
    {
        float width = 2.5f, dash = 7f, gap = 5f, corner = 12f;

        public float Width { get => width; set { width = value; SetVerticesDirty(); } }
        public float Dash { get => dash; set { dash = value; SetVerticesDirty(); } }
        public float Gap { get => gap; set { gap = value; SetVerticesDirty(); } }
        public float Corner { get => corner; set { corner = value; SetVerticesDirty(); } }

        public override Texture mainTexture => ComicTheme.DotTexture;

        const float Fringe = 1f;
        const int CornerSteps = 6;
        static readonly Vector2 SolidUv = new(0.5f, 0.5f);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            if (r.width < 4f || r.height < 4f) return;
            float inset = width * 0.5f;
            float x0 = r.xMin + inset, x1 = r.xMax - inset, y0 = r.yMin + inset, y1 = r.yMax - inset;
            float c = Mathf.Min(corner, (x1 - x0) * 0.5f, (y1 - y0) * 0.5f);

            // The outline as a closed path, walked once, cutting it into dashes.
            int n = 4 * (CornerSteps + 1);
            var path = new Vector2[n];
            int k = 0;
            AddCorner(path, ref k, new Vector2(x1 - c, y1 - c), c, 0f);
            AddCorner(path, ref k, new Vector2(x0 + c, y1 - c), c, 90f);
            AddCorner(path, ref k, new Vector2(x0 + c, y0 + c), c, 180f);
            AddCorner(path, ref k, new Vector2(x1 - c, y0 + c), c, 270f);

            float total = 0f;
            for (int i = 0; i < n; i++) total += Vector2.Distance(path[i], path[(i + 1) % n]);
            // A whole number of dashes, so the seam doesn't show.
            int count = Mathf.Max(3, Mathf.RoundToInt(total / (dash + gap)));
            float period = total / count, on = period * dash / (dash + gap);

            float walked = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = path[i], b = path[(i + 1) % n];
                float len = Vector2.Distance(a, b);
                if (len < 1e-4f) continue;
                Vector2 dir = (b - a) / len;
                // Every dash piece that falls on this segment.
                int first = Mathf.FloorToInt(walked / period);
                for (int d = first; d * period < walked + len; d++)
                {
                    float s = Mathf.Max(walked, d * period), e = Mathf.Min(walked + len, d * period + on);
                    if (e <= s) continue;
                    AddSegment(vh, a + dir * (s - walked), a + dir * (e - walked), dir);
                }
                walked += len;
            }
        }

        static void AddCorner(Vector2[] path, ref int k, Vector2 center, float radius, float startDeg)
        {
            for (int i = 0; i <= CornerSteps; i++)
            {
                float a = (startDeg + 90f * i / CornerSteps) * Mathf.Deg2Rad;
                path[k++] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            }
        }

        void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, Vector2 dir)
        {
            Vector2 side = new Vector2(-dir.y, dir.x);
            float h = width * 0.5f;
            Color32 solid = color;
            Color32 clear = solid;
            clear.a = 0;
            int v = vh.currentVertCount;
            for (int row = 0; row < 4; row++)
            {
                float off = row switch { 0 => -h - Fringe, 1 => -h, 2 => h, _ => h + Fringe };
                Color32 col = row is 1 or 2 ? solid : clear;
                vh.AddVert(a + side * off, col, SolidUv);
                vh.AddVert(b + side * off, col, SolidUv);
            }
            for (int row = 0; row < 3; row++)
            {
                int i = v + row * 2;
                vh.AddTriangle(i, i + 2, i + 1);
                vh.AddTriangle(i + 1, i + 2, i + 3);
            }
        }
    }
}
