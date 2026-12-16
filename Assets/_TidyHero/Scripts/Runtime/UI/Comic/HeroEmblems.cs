using System.Collections.Generic;
using TidyHero.Tidy;
using UnityEngine;

namespace TidyHero.UI
{
    /// <summary>
    /// The five hero emblems as flat badges (our hexagon plate in the hero color, white symbol, ink lines), painted once per
    /// hero by <see cref="VectorCanvas"/>: Ember flame, Tide waves, Grove leaf, Spark bolt, Team chevron.
    /// Used by the combo meter and the TEAM-UP! stage (<see cref="ComboMeter"/> paints them ahead, one per frame).
    /// </summary>
    public static class HeroEmblems
    {
        /// <summary>Hero order along a run of racks (Ember, Tide, Grove, Spark, Team).</summary>
        public static readonly HeroId[] Order = { HeroId.Ember, HeroId.Tide, HeroId.Grove, HeroId.Spark, HeroId.Team };

        const int TexSize = 160;
        static readonly Dictionary<HeroId, Texture2D> Cache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (Texture2D t in Cache.Values) if (t) Object.Destroy(t);
            Cache.Clear();
        }

        public static Texture2D Get(HeroId hero)
        {
            if (Cache.TryGetValue(hero, out Texture2D t) && t) return t;
            return Cache[hero] = Paint(hero).ToTexture("Emblem_" + hero);
        }

        const string Hex = "M0 -98 L85 -49 L85 49 L0 98 L-85 49 L-85 -49 Z";
        const string HexIn = "M0 -80 L69 -40 L69 40 L0 80 L-69 40 L-69 -40 Z";

        static VectorCanvas Paint(HeroId hero)
        {
            Color ink = ComicTheme.Ink, fill = HeroInfo.Color(hero), white = Color.white, dark = ComicKit.Shade(fill, 0.8f);
            var v = new VectorCanvas(TexSize, new Vector2(-108f, -108f), 216f);
            v.Path(Hex).Fill(white).Stroke(ink, 14f);
            v.Path(HexIn).Fill(fill).BeginClip();
            v.Path("M-90 90 L90 -30 L90 110 L-90 110 Z").Fill(dark); // flat shadow half
            v.EndClip();
            v.Path(HexIn).Stroke(ink, 5f);
            switch (hero)
            {
                case HeroId.Ember:
                    v.Path("M8 -66 C14 -38 48 -24 48 16 C48 48 24 62 0 62 C-26 62 -48 46 -48 14 C-48 -8 -38 -20 -28 -34 " +
                           "C-26 -18 -20 -10 -12 -8 C-14 -32 -6 -52 8 -66 Z").Fill(white).Stroke(ink, 8f);
                    v.Path("M4 0 C10 14 22 20 22 36 C22 50 12 57 0 57 C-14 57 -22 49 -22 36 C-22 24 -14 16 -10 8 C-6 14 -2 14 0 14 C0 8 2 4 4 0 Z").Fill(fill);
                    break;
                case HeroId.Tide:
                    foreach (string wave in new[]
                             {
                                 "M-44 -32 Q-22 -58 0 -32 Q22 -6 44 -32", "M-52 0 Q-26 -28 0 0 Q26 28 52 0", "M-44 32 Q-22 6 0 32 Q22 58 44 32",
                             })
                    {
                        v.Path(wave).Stroke(ink, 24f);
                        v.Path(wave).Stroke(white, 13f);
                    }
                    break;
                case HeroId.Grove:
                    v.Path("M-38 46 C-58 -8 -18 -56 50 -54 C58 8 22 56 -24 42 L-42 60 Z").Fill(white).Stroke(ink, 8f);
                    v.Path("M-32 42 C-12 22 6 2 28 -28").Stroke(dark, 7f);
                    v.Path("M-10 18 L-14 -14").Stroke(dark, 5f);
                    v.Path("M0 8 L26 10").Stroke(dark, 5f);
                    break;
                case HeroId.Spark:
                    v.Path("M18 -66 L-40 10 L-6 10 L-20 66 L42 -14 L8 -14 Z").Fill(white).Stroke(ink, 8f);
                    break;
                default:
                    v.Path("M0 -46 L46 2 L46 40 L0 -6 L-46 40 L-46 2 Z").Fill(new Color(1f, 0.82f, 0.36f)).Stroke(ink, 8f);
                    break;
            }
            return v;
        }
    }
}
