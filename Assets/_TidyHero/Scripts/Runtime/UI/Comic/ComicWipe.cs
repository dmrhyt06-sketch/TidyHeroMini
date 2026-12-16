using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// Comic screen wipe: a halftone front of growing dots (ink rim, flat fill) that sweeps diagonally over the whole
    /// rect. <see cref="Coverage"/> 0 = nothing drawn, 1 = one solid quad. The mesh is only rebuilt when it changes.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ComicWipe : MaskableGraphic
    {
        const float Cell = 92f, Soft = 0.42f, Rim = 9f;
        static readonly Vector2 SolidUv = new(0.5f, 0.5f);

        float coverage;
        Color fill = Color.black, ink = ComicTheme.Ink;
        Vector2 dir = new(1f, -0.35f);

        public float Coverage
        {
            get => coverage;
            set
            {
                value = Mathf.Clamp01(value);
                if (value == coverage) return;
                coverage = value;
                SetVerticesDirty();
            }
        }

        /// <summary>Fill and rim colour, and the direction the front moves in.</summary>
        public void Style(Color fillColor, Color inkColor, Vector2 direction)
        {
            fill = fillColor;
            ink = inkColor;
            dir = direction.normalized;
            SetVerticesDirty();
        }

        public override Texture mainTexture => ComicTheme.DotTexture;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (coverage <= 0f) return;
            Rect r = rectTransform.rect;
            if (coverage >= 1f)
            {
                Quad(vh, r.min, r.max, fill, SolidUv, SolidUv);
                return;
            }
            for (int layer = 0; layer < 2; layer++)
            {
                Color c = layer == 0 ? ink : fill;
                float stepY = Cell * 0.8660254f;
                int rows = Mathf.CeilToInt(r.height / stepY) + 2, cols = Mathf.CeilToInt(r.width / Cell) + 2;
                float half = Mathf.Abs(dir.x) * r.width * 0.5f + Mathf.Abs(dir.y) * r.height * 0.5f;
                for (int y = -1; y < rows; y++)
                for (int x = -1; x < cols; x++)
                {
                    var q = new Vector2(r.xMin + (x + ((y & 1) == 0 ? 0f : 0.5f)) * Cell, r.yMin + y * stepY);
                    float along = Vector2.Dot(q - r.center, dir) / (2f * half) + 0.5f;
                    float local = Mathf.Clamp01((coverage * (1f + Soft) - along) / Soft);
                    if (local <= 0.001f) continue;
                    local = local * local * (3f - 2f * local);
                    float rad = Cell * 0.63f * local;      // 0.577 of the cell covers a hexagonal grid
                    if (layer == 0) rad += Rim * Mathf.Min(1f, local * 3f);
                    rad /= 0.953f;                          // the dot in the texture is a bit smaller than its quad
                    Quad(vh, q - new Vector2(rad, rad), q + new Vector2(rad, rad), c, Vector2.zero, Vector2.one);
                }
            }
        }

        static void Quad(VertexHelper vh, Vector2 min, Vector2 max, Color c, Vector2 uv0, Vector2 uv1)
        {
            int b = vh.currentVertCount;
            Color32 c32 = c;
            vh.AddVert(new Vector3(min.x, min.y), c32, new Vector4(uv0.x, uv0.y));
            vh.AddVert(new Vector3(min.x, max.y), c32, new Vector4(uv0.x, uv1.y));
            vh.AddVert(new Vector3(max.x, max.y), c32, new Vector4(uv1.x, uv1.y));
            vh.AddVert(new Vector3(max.x, min.y), c32, new Vector4(uv1.x, uv0.y));
            vh.AddTriangle(b, b + 1, b + 2);
            vh.AddTriangle(b, b + 2, b + 3);
        }
    }
}
