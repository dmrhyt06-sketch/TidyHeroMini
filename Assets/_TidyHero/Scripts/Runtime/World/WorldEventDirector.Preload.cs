using System.Collections;
using UnityEngine;

namespace TidyHero.World
{
    public partial class WorldEventDirector
    {
        // Round 35 (PERF): the event assets are big (HeroFigures 24 MB, TripoFigures 7.7 MB, three creatures 8 MB) and were
        // loaded with a synchronous Resources.Load in the frame their first event started (Loading.ReadObject up to 63 ms in the
        // Editor). They are now loaded in the background behind the title / elevator ride, one after the other; the later
        // Resources.Load calls (HeroFigure.Data, TripoSkin, CreatureData) then just find the loaded object. The references are
        // kept here so nothing unloads them in between.
        Object[] preloaded;

        /// <summary>Test hook: seconds the background preload took (-1 = not done yet).</summary>
        public static float PreloadSeconds { get; private set; } = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPreloadStatics() => PreloadSeconds = -1f;

        IEnumerator PreloadEventAssets()
        {
            yield return null; // after the scene's first frame
            float t0 = Time.realtimeSinceStartup;
            string[] paths =
            {
                HeroFigureData.ResourcePath, TripoFigureData.ResourcePath,
                SkyCreatureData.ResourcePaths[0], SkyCreatureData.ResourcePaths[1], SkyCreatureData.ResourcePaths[2],
            };
            preloaded = new Object[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                ResourceRequest r = Resources.LoadAsync(paths[i]);
                while (!r.isDone) yield return null;
                preloaded[i] = r.asset;
                if (i >= 2 && r.asset is SkyCreatureData d && !creatureData[i - 2]) creatureData[i - 2] = d;
            }
            PreloadSeconds = Time.realtimeSinceStartup - t0;
        }
    }
}
