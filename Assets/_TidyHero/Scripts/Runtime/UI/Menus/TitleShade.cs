using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>The title's backdrop: an ink shade on the left (under the logo and buttons) fading to clear before the middle,
    /// and a light one along the bottom. Its mesh never changes; the whole rect takes clicks.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class TitleShade : MaskableGraphic
    {
        static readonly Color Ink = new(0.10f, 0.05f, 0.18f, 1f); // plum ink

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            // Columns with a smooth alpha ramp (a two-vertex gradient shows its edge).
            const int n = 12;
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n, k = 1f - u;
                Color c = Ink;
                c.a = 0.62f * k * k * (3f - 2f * k);
                float x = r.xMin + r.width * 0.56f * u;
                vh.AddVert(new Vector3(x, r.yMin), c, Vector4.zero);
                vh.AddVert(new Vector3(x, r.yMax), c, Vector4.zero);
                if (i == 0) continue;
                int b = i * 2 - 2;
                vh.AddTriangle(b, b + 1, b + 3);
                vh.AddTriangle(b, b + 3, b + 2);
            }
        }
    }
}
