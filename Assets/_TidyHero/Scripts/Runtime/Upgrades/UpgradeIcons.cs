using TidyHero.UI;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.Upgrades
{
    /// <summary>
    /// The shop's power icons: flat 2D vector art from <see cref="UpgradeIconArt"/>, painted once into a shared texture.
    /// Each method matches <see cref="UpgradeDef.Icon"/> and fills a ~120 px square around the rect's center;
    /// the art has its own fixed colors, so <c>color</c> (the card color) is only used by <see cref="Generic"/>.
    /// Our own designs: no logos or costume details from any existing hero.
    /// </summary>
    public static class UpgradeIcons
    {
        static readonly Vector2 C = new(0.5f, 0.5f);

        static void Place(RectTransform at, string id)
        {
            var go = new GameObject("Art", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            var r = (RectTransform)go.transform;
            r.SetParent(at, false);
            r.anchorMin = r.anchorMax = C;
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(UpgradeIconArt.UiSize, UpgradeIconArt.UiSize);
            var image = go.GetComponent<RawImage>();
            image.texture = UpgradeIconArt.Get(id);
            image.raycastTarget = false;
        }

        public static void Strength(RectTransform at, Color color) => Place(at, UpgradeIconArt.Strength);
        public static void Speed(RectTransform at, Color color) => Place(at, UpgradeIconArt.Speed);
        public static void Vision(RectTransform at, Color color) => Place(at, UpgradeIconArt.Vision);
        public static void Telekinesis(RectTransform at, Color color) => Place(at, UpgradeIconArt.Telekinesis);
        public static void VineLasso(RectTransform at, Color color) => Place(at, UpgradeIconArt.VineLasso);
        public static void Lightning(RectTransform at, Color color) => Place(at, UpgradeIconArt.Lightning);
        public static void Freckles(RectTransform at, Color color) => Place(at, UpgradeIconArt.Freckles);
        // Teaser cards (full game, not made yet).
        public static void BubbleLift(RectTransform at, Color color) => Place(at, UpgradeIconArt.BubbleLift);
        public static void HeroDouble(RectTransform at, Color color) => Place(at, UpgradeIconArt.HeroDouble);
        public static void SortingCyclone(RectTransform at, Color color) => Place(at, UpgradeIconArt.SortingCyclone);
        public static void TimeOut(RectTransform at, Color color) => Place(at, UpgradeIconArt.TimeOut);

        /// <summary>
        /// Locked teaser cards: swaps every icon texture under <paramref name="at"/> for its muted copy (desaturated, lighter;
        /// <see cref="UpgradeIconArt.MutedOf"/>). Called once when the card is built.
        /// </summary>
        public static void Mute(RectTransform at)
        {
            foreach (RawImage image in at.GetComponentsInChildren<RawImage>(true))
                image.texture = UpgradeIconArt.MutedOf(image.texture);
        }

        // ------------------------------------------------------------ fallback

        /// <summary>For a power without its own icon yet: a star in the card color.</summary>
        public static void Generic(RectTransform at, Color color)
        {
            ComicShape star = ComicKit.Shape("Star", at, C, Vector2.zero, new Vector2(96f, 96f), color, ComicShapeKind.Burst, 3f, new Vector2(2f, -2f));
            star.SetBurst(5, 0.45f, 1, 0f);
        }
    }
}
