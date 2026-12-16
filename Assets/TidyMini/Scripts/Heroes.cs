using UnityEngine;

namespace TidyMini
{
    /// <summary>The four heroes of the team (our own original characters).</summary>
    public enum Hero { Ember, Tide, Grove, Spark }

    /// <summary>What an item is made of. Picks its pickup and impact sounds.</summary>
    public enum ItemMaterial { Metal, Cloth, Wood, Plastic }

    public static class HeroInfo
    {
        public static readonly Hero[] All = { Hero.Ember, Hero.Tide, Hero.Grove, Hero.Spark };

        public static Color Color(Hero h)
        {
            switch (h)
            {
                case Hero.Ember: return new Color(0.86f, 0.36f, 0.26f);
                case Hero.Tide: return new Color(0.27f, 0.52f, 0.86f);
                case Hero.Grove: return new Color(0.38f, 0.70f, 0.36f);
                default: return new Color(0.94f, 0.78f, 0.26f);
            }
        }

        /// <summary>Sound key part, e.g. "ember".</summary>
        public static string Key(Hero h)
        {
            switch (h)
            {
                case Hero.Ember: return "ember";
                case Hero.Tide: return "tide";
                case Hero.Grove: return "grove";
                default: return "spark";
            }
        }

        public static string Key(ItemMaterial m)
        {
            switch (m)
            {
                case ItemMaterial.Metal: return "metal";
                case ItemMaterial.Cloth: return "cloth";
                case ItemMaterial.Wood: return "wood";
                default: return "plastic";
            }
        }
    }
}
