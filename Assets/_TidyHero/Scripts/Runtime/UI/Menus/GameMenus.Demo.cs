using TidyHero.Platform;
using TidyHero.Upgrades;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// Store / feedback buttons of the menus: title WISHLIST NOW (demo only, bottom right over the version line) and a
    /// strip under the pause menu with WISHLIST (demo only) + REVIEW (every build) + FEEDBACK (only with a configured link).
    /// They go through <see cref="StoreLinks"/> (Steam overlay, else the browser).
    /// </summary>
    public partial class GameMenus
    {
        ComicButton titleWishlist;
        Selectable[] pauseLinkRow;

        /// <summary>Title: WISHLIST NOW at the bottom right; every column button's Right goes there, its Left back to CONTINUE.</summary>
        void BuildTitleLinks(Selectable[] column)
        {
            ComicKit.LinkVertical(column);
            if (!UpgradeCatalog.IsDemo) return;
            titleWishlist = ComicKit.Button("Wishlist", titleRoot, new Vector2(1f, 0f), new Vector2(-250f, 128f), new Vector2(400f, 86f), "WISHLIST NOW",
                                            () => StoreLinks.OpenStorePage(), ComicTheme.Yellow, 50f);
            foreach (Selectable s in column)
            {
                Navigation n = s.navigation;
                n.selectOnRight = titleWishlist;
                s.navigation = n;
            }
            titleWishlist.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = column[0] };
        }

        /// <summary>
        /// Pause: a row under the menu panel (outside the button column, which fills the panel): WISHLIST (demo), REVIEW
        /// (Steam's review page), FEEDBACK (only if a link is configured), evenly over the panel's 620 px.
        /// </summary>
        void BuildPauseLinks()
        {
            bool demo = UpgradeCatalog.IsDemo, feedback = StoreLinks.FeedbackAvailable;
            int count = 1 + (demo ? 1 : 0) + (feedback ? 1 : 0);
            const float span = 580f, gap = 14f;
            float w = Mathf.Min(280f, (span - gap * (count - 1)) / count);
            float x = 310f - (count * w + (count - 1) * gap) * 0.5f + w * 0.5f;
            var row = new System.Collections.Generic.List<Selectable>(count);
            ComicButton Add(string name, string label, System.Action click, Color fill)
            {
                ComicButton b = ComicKit.Button(name, pausePanel, new Vector2(0f, 0f), new Vector2(x, -52f), new Vector2(w, 70f), label, click, fill,
                                                count > 2 ? 34f : 38f);
                x += w + gap;
                row.Add(b);
                return b;
            }
            if (demo) Add("Wishlist", "WISHLIST", () => StoreLinks.OpenStorePage(), ComicTheme.Yellow);
            Add("Review", "REVIEW", () => StoreLinks.OpenReview(), ComicTheme.White);
            if (feedback) Add("Feedback", "FEEDBACK", () => StoreLinks.OpenFeedback(), ComicTheme.White);
            pauseLinkRow = row.ToArray();
            ComicKit.LinkHorizontal(pauseLinkRow);
        }

        /// <summary>After the column is linked (<see cref="LayoutPause"/>): its last button goes down to the row, the row up to it.</summary>
        void LinkPauseLinks(Selectable last)
        {
            if (pauseLinkRow == null || pauseLinkRow.Length == 0 || !last) return;
            Navigation n = last.navigation;
            n.selectOnDown = pauseLinkRow[0];
            last.navigation = n;
            foreach (Selectable s in pauseLinkRow)
            {
                Navigation m = s.navigation;
                m.selectOnUp = last;
                s.navigation = m;
            }
        }
    }
}
