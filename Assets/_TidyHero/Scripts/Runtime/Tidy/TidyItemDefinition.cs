using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>Placeholder heroes. Original names, owned by this game.</summary>
    public enum HeroId { Team, Ember, Tide, Grove, Spark }

    public static class HeroInfo
    {
        public static string DisplayName(HeroId hero) => hero switch
        {
            HeroId.Ember => "Ember",
            HeroId.Tide => "Tide",
            HeroId.Grove => "Grove",
            HeroId.Spark => "Spark",
            _ => "Team",
        };

        /// <summary>
        /// Hero colors (sRGB): mid-value, clearly saturated cartoon colors, each in its own hue family and
        /// also apart in brightness (Team darkest, Spark lightest) so they separate for color-blind players.
        /// </summary>
        public static Color Color(HeroId hero) => hero switch
        {
            HeroId.Ember => new Color(0.871f, 0.349f, 0.216f), // #DE5937 flame red-orange
            HeroId.Tide => new Color(0.239f, 0.502f, 0.8f),    // #3D80CC ocean blue
            HeroId.Grove => new Color(0.271f, 0.678f, 0.325f), // #45AD53 leaf green
            HeroId.Spark => new Color(0.941f, 0.776f, 0.243f), // #F0C63E bolt yellow
            _ => new Color(0.494f, 0.247f, 0.62f),             // #7E3F9E Team violet
        };
    }

    /// <summary>What an item is and who it belongs to. One asset per item.</summary>
    [CreateAssetMenu(menuName = "TidyHero/Tidy Item Definition", fileName = "NewTidyItem")]
    public class TidyItemDefinition : ScriptableObject
    {
        public string itemId;
        public string displayName;
        public HeroId owner;
        [TextArea] public string description;

        [Header("Catalog")]
        public string category;          // e.g. "Kupa", "Kalkan"
        public string family;            // OpenSCAD family id
        public string[] rooms;           // room ids where it belongs
        public bool heroGear;

        [Header("Visual (model items)")]
        public Mesh[] meshes;            // one per material part, pivot = bottom-center
        public Material[] materials;
        public Bounds bounds;            // item space

        public string OwnerName => HeroInfo.DisplayName(owner);
        public bool HasModel => meshes != null && meshes.Length > 0;

        [System.NonSerialized] int variant = int.MinValue;

        /// <summary>Catalog variant number: the v of "{family}_{v}_{owner}" (-1 for hand-made items). Picks the
        /// variant's slot group on its display fixture.</summary>
        public int Variant
        {
            get
            {
                if (variant != int.MinValue) return variant;
                variant = -1;
                if (!string.IsNullOrEmpty(itemId) && !string.IsNullOrEmpty(family) && itemId.Length > family.Length + 1 &&
                    itemId.StartsWith(family, System.StringComparison.Ordinal) && itemId[family.Length] == '_')
                {
                    int a = family.Length + 1, b = itemId.IndexOf('_', a);
                    if (int.TryParse(b > a ? itemId.Substring(a, b - a) : itemId.Substring(a), out int v)) variant = v;
                }
                return variant;
            }
        }

        public bool BelongsIn(string roomId)
        {
            if (rooms == null) return false;
            foreach (string r in rooms) if (r == roomId) return true;
            return false;
        }
    }
}
