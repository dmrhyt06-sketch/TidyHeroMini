using TidyHero.Tidy;
using UnityEngine;

namespace TidyHero.UI
{
    /// <summary>
    /// Adds the comic hatching overlay (TidyHero/ComicHatch) to every tidy item's renderers once the mess
    /// is spawned. Furniture gets the overlay at build time (BlockoutBuilder.Furn). Walls, floors, glass
    /// and glowing parts never get it.
    /// </summary>
    public class ComicHatching : MonoBehaviour
    {
        [SerializeField] Material hatchMaterial;

        /// <summary>The shared overlay, for things spawned later (Freckles).</summary>
        public Material HatchMaterial => hatchMaterial;

        void Start()
        {
            if (!hatchMaterial) return;
            foreach (TidyItem item in FindObjectsByType<TidyItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (MeshRenderer r in item.GetComponentsInChildren<MeshRenderer>(true))
                    AddOverlay(r, hatchMaterial);
        }

        /// <summary>True for plain opaque lit materials (no glass, no glow).</summary>
        public static bool Eligible(Material m) =>
            m && m.renderQueue < 2450 && !m.IsKeywordEnabled("_EMISSION") &&
            m.shader && m.shader.name == "Universal Render Pipeline/Lit";

        public static void AddOverlay(Renderer r, Material hatch)
        {
            Material[] mats = r.sharedMaterials;
            if (mats.Length != 1 || !Eligible(mats[0])) return;
            r.sharedMaterials = new[] { mats[0], hatch };
        }
    }
}
