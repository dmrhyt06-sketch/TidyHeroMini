using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Tidy
{
    /// <summary>
    /// One shared see-through preview of the held item, shown at the fixture slot it would snap into.
    /// (Exact-item <see cref="PlacementSlot"/>s keep their own built-in ghosts.)
    /// </summary>
    public static class PlacementGhost
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Transparent material for the preview (set by the mess generator). No material = no preview.</summary>
        public static Material Material { get; set; }
        public static Color Color { get; set; } = new(0.55f, 0.95f, 1f, 0.5f);

        static GameObject root;
        static Renderer[] renderers;
        static TidyItemDefinition shownDef;
        static MaterialPropertyBlock block;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Material = null; root = null; renderers = null; shownDef = null; block = null; }

        public static void Show(TidyItemDefinition def, Vector3 position, Quaternion rotation)
        {
            if (!Material || !def || !def.HasModel) { Hide(); return; }
            if (!root || shownDef != def)
            {
                if (root) Object.Destroy(root);
                root = ItemFactory.CreateVisual(def, "Placement Ghost", null, Material);
                renderers = root.GetComponentsInChildren<Renderer>();
                foreach (Renderer r in renderers) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
                shownDef = def;
            }
            root.transform.SetPositionAndRotation(position, rotation);
            if (!root.activeSelf) root.SetActive(true);
            block ??= new MaterialPropertyBlock();
            Color c = Color;
            c.a *= 0.8f + 0.2f * Mathf.Sin(Time.time * 6f);
            block.SetColor(BaseColorId, c);
            foreach (Renderer r in renderers) if (r) r.SetPropertyBlock(block);
        }

        public static void Hide()
        {
            if (root && root.activeSelf) root.SetActive(false);
        }

        /// <summary>The preview is drawn this frame (tests).</summary>
        public static bool Visible => root && root.activeSelf;
    }
}
