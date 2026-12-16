using TidyHero.Environment;
using UnityEngine;

namespace TidyHero.World
{
    // ------------------------------------------------------------------------------------------------
    // What the hall TV's SKY 88 NEWS needs from the events (HallTv.News / HallTv.NewsCam): where the subject is right now and
    // how big it is (for the news cam), and whether the event is clearly under way - the news must come AFTER the player
    // could see it (owner): the creature after its closest pass, the explosion after the blast, weather once it has set in.
    // ------------------------------------------------------------------------------------------------
    public partial class WorldEventDirector
    {
        /// <summary>The news cam's subject for a running event: position and rough size (m). False = nothing to film.</summary>
        public bool NewsSubject(EventKind kind, out Vector3 pos, out float size)
        {
            pos = default;
            size = 40f;
            switch (kind)
            {
                case EventKind.Creature:
                    if (!CreatureRoot) return false;
                    if (CreatureFade < 0.5f) return false; // fading in / out (a dithered dot cloud on the small picture): nothing to film
                    pos = CreatureBodyPos; size = 110f; return true; // the root stays at the origin (= our tower!): use the bones
                case EventKind.Explosion:
                    if (!IncidentRoot) return false;
                    pos = IncidentRoot.position + Vector3.up * 18f; size = 90f; return true;
                case EventKind.Battle:
                    if (!IsRunning(EventKind.Battle)) return false;
                    pos = BattleCenter; size = 45f; return true; // fallback only: the news cam frames the fighters (BattleFighters)
                case EventKind.SkyBase:
                    if (!skyBase || !skyBase.gameObject.activeInHierarchy) return false;
                    pos = skyBase.position; size = 160f; return true;
                case EventKind.Helicopter:
                    if (!helicopter || !helicopter.gameObject.activeInHierarchy) return false;
                    pos = helicopter.position; size = 30f; return true;
                case EventKind.Birds:
                    if (!flockRoot || !flockRoot.gameObject.activeInHierarchy) return false;
                    pos = flockRoot.position; size = 60f; return true;
                case EventKind.Heroes:
                    if (!IsRunning(EventKind.Heroes)) return false;
                    pos = HeroPassPoint; size = 30f; return true;
                case EventKind.Weather:
                    if (!IsRunning(EventKind.Weather)) return false;
                    if (RainbowRoot)
                    {
                        // after the rain: the skyline under the rainbow (arc 950 m round a point 1100 m out, 260 m down, x RainbowScale)
                        Vector3 dir = Vector3.ProjectOnPlane(RainbowRoot.forward, Vector3.up).normalized;
                        pos = hqCenter + (dir * 800f + Vector3.up * 250f) * RainbowScale; size = 640f * RainbowScale; return true;
                    }
                    pos = hqCenter + ViewSide() * 800f + Vector3.up * 40f; size = 700f; return true; // the skyline under the weather (above the roofs: down in the streets every view was blocked)
                case EventKind.HeroWave:
                    // the hero flying in / away (at the window itself no chopper view keeps our tower out: the replay covers that)
                    HeroFigure w = WaverFigure;
                    if (!w || !w.gameObject.activeInHierarchy) return false;
                    pos = w.Body ? w.Body.bounds.center : w.transform.position;
                    size = 8f; // a 1.8 m figure: ~12 % of the picture from the 70 m chopper (tighter lost him on his fast approach)
                    return true;
                default: return false;
            }
        }

        /// <summary>The rainbow after a rain (null when none): the weather's news shot looks at it.</summary>
        public Transform RainbowRoot { get; private set; }

        /// <summary>The battle's two fighters for the news cam (owner: "follow the fighters"): body centres, whether each is
        /// still out there (the loser disappears after the knock toward the sun), and the figure height (m).</summary>
        public bool BattleFighters(out Vector3 hero, out Vector3 villain, out bool heroOn, out bool villainOn, out float figure)
        {
            figure = 9f;
            heroOn = FighterAt(battleHeroFig, out hero, ref figure);
            villainOn = FighterAt(battleVillainFig, out villain, ref figure);
            return IsRunning(EventKind.Battle) && (heroOn || villainOn);
        }

        static bool FighterAt(HeroFigure f, out Vector3 p, ref float figure)
        {
            p = default;
            if (!f || !f.gameObject.activeInHierarchy) return false;
            p = f.Body ? f.Body.bounds.center : f.transform.position;
            figure = Mathf.Max(figure, 1.8f * f.Scale);
            return true;
        }

        /// <summary>Is the event clearly under way (seen) so a news break may tell about it? <paramref name="since"/> = s since it began.</summary>
        public bool NewsReady(EventKind kind, float since, float seenFor)
        {
            switch (kind)
            {
                case EventKind.Creature: // after its closest pass (CreatureToPass = metres of path left to it); it is in view from ~1 km off,
                    // so "seen for a while" alone aired the news long before the pass: only a very long sighting counts
                    return CreatureRoot && seenFor >= 3f && (CreatureToPass <= 0f || seenFor >= 40f);
                case EventKind.Explosion: return IncidentRoot && IncidentAge >= 3f;
                case EventKind.Battle: return IsRunning(EventKind.Battle) && since >= 10f;
                case EventKind.SkyBase: return since >= 8f && SkyBaseDistance > SkyBaseClosest + 25f; // after its closest pass
                case EventKind.Weather:
                    return CurrentWeather == WeatherKind.FogBank ? CityMist.Amount >= 0.8f
                         : RainOnGlass.Intensity >= (CurrentWeather == WeatherKind.Storm ? 0.5f : 0.16f);
                default: return since >= 6f && IsRunning(kind);
            }
        }

        /// <summary>Seconds after the start a news break may still come (later = the moment has gone).</summary>
        public static float NewsDeadline(EventKind kind) => kind switch
        {
            EventKind.Creature => 120f,
            EventKind.Battle => 150f,
            EventKind.Weather => 150f,
            EventKind.SkyBase => 90f,
            EventKind.Explosion => 70f,
            _ => 30f,
        };

        /// <summary>Everything that belongs to our tower as seen from outside: the playable top floor with the dome (to y ~22.5),
        /// the plain shell under it down to the street (`HQ_Tower`, x -33..33, z -9.2..33, y -170..0) and the glass elevator
        /// in front of the reception (z ~ -12). The news cam never lets any of it into its view (owner: the unmodelled floors
        /// "look very bad, don't show it").</summary>
        public static readonly Bounds HqTowerBounds = MinMax(new Vector3(-36f, -172f, -17f), new Vector3(36f, 26f, 36f));

        static Bounds MinMax(Vector3 mn, Vector3 mx) { var b = new Bounds(); b.SetMinMax(mn, mx); return b; }

        /// <summary>News cam: false when a camera at <paramref name="cam"/> would stand inside a city building or a building
        /// hides <paramref name="subject"/> from it.</summary>
        public bool NewsCamClear(Vector3 cam, Vector3 subject, bool needSight = true)
        {
            int n = Mathf.Min(cityBoxMin.Length, cityBoxMax.Length);
            for (int i = 0; i < n; i++)
            {
                Vector3 mn = cityBoxMin[i], mx = cityBoxMax[i];
                if (cam.x > mn.x - 4f && cam.x < mx.x + 4f && cam.z > mn.z - 4f && cam.z < mx.z + 4f && cam.y < mx.y + 4f) return false;
            }
            return !needSight || !Occluded(cam, subject);
        }
    }
}
