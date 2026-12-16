using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// UI graphic that draws a prebuilt triangle mesh (vector shapes, no texture), so comic bursts
    /// stay razor sharp at any size.
    /// </summary>
    public class BurstGraphic : MaskableGraphic
    {
        public readonly List<UIVertex> Verts = new();
        public readonly List<int> Indices = new();

        public void Clear()
        {
            Verts.Clear();
            Indices.Clear();
        }

        public void Rebuild() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Verts.Count > 0) vh.AddUIVertexStream(Verts, Indices);
        }
    }
}
