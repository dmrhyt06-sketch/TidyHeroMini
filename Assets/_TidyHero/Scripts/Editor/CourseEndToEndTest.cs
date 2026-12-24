using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Course build check, batch mode: start → finish. Opens Main.unity, enters Play, starts a NEW GAME in slot 1, waits for
    /// gameplay, tidies the whole Armory (F10 path) and checks that the floor reports complete.
    /// Run with TIDYHERO_SAVE_ROOT set to a temp folder (never the real saves):
    /// Unity -batchmode -projectPath . -executeMethod TidyHero.EditorTools.CourseEndToEndTest.Run -logFile log.txt
    /// Exit code 0 = finished, 1 = failed. Log lines start with "[Course E2E]".
    /// </summary>
    public static class CourseEndToEndTest
    {
        static double t0, phaseAt;
        static int phase;
        static bool allCompletedEvent;

        public static void Run()
        {
            if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("TIDYHERO_SAVE_ROOT")))
            {
                Debug.LogError("[Course E2E] TIDYHERO_SAVE_ROOT not set, refusing to touch the real saves");
                EditorApplication.Exit(1);
                return;
            }
            EditorSceneManager.OpenScene("Assets/_TidyHero/Scenes/Main.unity");
            t0 = EditorApplication.timeSinceStartup;
            phase = 0;
            allCompletedEvent = false;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        static void Done(bool ok, string why)
        {
            Debug.Log($"[Course E2E] {(ok ? "PASS" : "FAIL")}: {why} ({EditorApplication.timeSinceStartup - t0:F0} s)");
            EditorApplication.update -= Tick;
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - t0 > 420) { Done(false, "timeout in phase " + phase); return; }
            switch (phase)
            {
                case 0:
                    if (EditorApplication.isPlaying && TidyHero.UI.GameMenus.Instance)
                    {
                        TidyHero.UI.GameMenus.Instance.NewGame(1);
                        Debug.Log("[Course E2E] new game started");
                        phase = 1; phaseAt = now;
                    }
                    break;
                case 1:
                    var powers = Object.FindAnyObjectByType<TidyHero.Upgrades.HeroPowers>();
                    if (powers && powers.InGameplay)
                    {
                        Debug.Log($"[Course E2E] gameplay after {now - phaseAt:F0} s (elevator intro done)");
                        phase = 2; phaseAt = now;
                    }
                    break;
                case 2:
                    if (now - phaseAt < 3) break;
                    var tracker = Object.FindAnyObjectByType<TidyHero.Tidy.TidyProgressTracker>();
                    if (!tracker) { Done(false, "no progress tracker"); return; }
                    tracker.AllCompleted += () => allCompletedEvent = true;
                    Debug.Log($"[Course E2E] before: {tracker.FilledSlots}/{tracker.TotalSlots}");
                    var session = Object.FindAnyObjectByType<TidyHero.UI.RunSession>();
                    if (!session) { Done(false, "no run session"); return; }
                    session.DebugTidyEverything();
                    phase = 3; phaseAt = now;
                    break;
                case 3:
                    var tr = Object.FindAnyObjectByType<TidyHero.Tidy.TidyProgressTracker>();
                    if (tr && tr.IsAllComplete && now - phaseAt > 4)
                    {
                        Done(allCompletedEvent, $"{tr.FilledSlots}/{tr.TotalSlots} slots filled, AllCompleted event {(allCompletedEvent ? "fired" : "NOT fired")}");
                        return;
                    }
                    if (now - phaseAt > 60) Done(false, tr ? $"only {tr.FilledSlots}/{tr.TotalSlots} after tidy-all" : "tracker gone");
                    break;
            }
        }
    }
}
