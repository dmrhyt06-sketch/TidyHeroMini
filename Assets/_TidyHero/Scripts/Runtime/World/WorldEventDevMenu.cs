using System;
using TidyHero.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TidyHero.World
{
    /// <summary>
    /// Developer-only menu (F9) to start any world event by hand and see the scheduler's state.
    /// Exists only in the Editor and Development builds; in release builds it removes itself.
    /// Events may run together but each keeps its own facade; if no suitable facade is free, a pick is queued.
    /// </summary>
    [DefaultExecutionOrder(-50)] // before the player, so the Esc/click that closes the menu isn't reused
    public class WorldEventDevMenu : MonoBehaviour
    {
        [SerializeField] WorldEventDirector director;
        [SerializeField] FirstPersonController player;

        bool open;
        Vector2 scroll;
        GUIStyle window, title, label, small, button, toggle;
        Texture2D panelTex, buttonTex, buttonHoverTex;
        static readonly WorldEventDirector.EventKind[] Kinds =
            (WorldEventDirector.EventKind[])Enum.GetValues(typeof(WorldEventDirector.EventKind));

        void Awake()
        {
            if (!Debug.isDebugBuild) Destroy(this); // release builds: no developer menu
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f9Key.wasPressedThisFrame) SetOpen(!open);
            else if (open && kb.escapeKey.wasPressedThisFrame) SetOpen(false);
        }

        void OnDisable() => SetOpen(false);

        void SetOpen(bool value)
        {
            open = value;
            if (player) player.ExternalUiOpen = value;
        }

        void OnGUI()
        {
            if (!open || !director) return;
            EnsureStyles();

            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = 660f, h = 880f;
            var rect = new Rect((Screen.width / scale - w) * 0.5f, (1080f - h) * 0.5f, w, h);

            GUILayout.BeginArea(rect, window);
            GUILayout.Label("Developer Menu  ·  Upgrades & Events", title);
            GUILayout.Label($"Now: <b>{director.RunningSummary()}</b>", small);
            GUILayout.Label($"Queued: <b>{director.QueuedCount}</b>", label);
            director.SchedulerPaused = GUILayout.Toggle(director.SchedulerPaused, "  Pause automatic random events", toggle);
            var comic = TidyHero.UI.ComicLook.Instance;
            if (comic) comic.SetOn(GUILayout.Toggle(comic.IsOn, "  Comic look", toggle));
            RainRow();
            MistRow();
            WeatherRow();
            CreatureRow();
            BattleRow();
            GUILayout.Space(10f);

            scroll = GUILayout.BeginScrollView(scroll);
            WaverRow();
            NewsSection();
            FrecklesSection();
            UpgradesSection();
            foreach (WorldEventDirector.EventKind kind in Kinds)
            {
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical();
                GUILayout.Label(WorldEventDirector.DisplayName(kind), label);
                GUILayout.Label(StatusText(kind), small);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();

                GUI.enabled = director.IsSupported(kind);
                string action = director.CanStartNow(kind) ? "Start" : "Queue";
                if (GUILayout.Button(action, button, GUILayout.Width(150f), GUILayout.Height(44f)))
                    director.Trigger(kind);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
            }
            GUILayout.EndScrollView();

            GUILayout.Space(6f);
            GUILayout.Label("F9 / Esc: close   ·   Events can overlap, but each plays on its own facade and their sounds " +
                            "never pile up. If no suitable facade is free, the picked event is queued.", small);
            GUILayout.EndArea();
            GUI.matrix = Matrix4x4.identity;
        }

        static readonly float[] NewsCooldowns = { 60f, 90f, 150f, 240f, 360f, 600f };
        static readonly string[] NewsLabels =
        {
            "Hexfin", "Sickleclaw", "Glimmerwhip", "Explosion", "Hero wins fight", "Villain wins fight",
            "Hero flyby", "Hero waves", "Chopper", "Sky base", "Birds", "Storm", "Drizzle", "Fog bank", "Rainbow", "Battle (live)",
        };

        /// <summary>The hall TV: a news break now (no event needed), news on/off, the cool-down, and a forced program.</summary>
        void NewsSection()
        {
            var tv = TidyHero.Environment.HallTv.Instance;
            GUILayout.Label("HALL TV  ·  SKY 88 NEWS", title);
            if (!tv) { GUILayout.Label("No hall TV in this scene.", small); GUILayout.Space(8f); return; }
            GUILayout.Label($"On air: <b>{(tv.ShowingNews ? "NEWS" : "DASHBOARD")}</b>   breaks {tv.NewsBreaks}   last {Mathf.Min(9999f, tv.SinceLastBreak):0} s ago   " +
                            $"cpu {tv.CpuMs:0.00} ms (max {tv.CpuMaxMs:0.0})   rt {tv.RenderMs:0.00} ms", small);
            GUILayout.BeginHorizontal();
            tv.NewsEnabled = GUILayout.Toggle(tv.NewsEnabled, "  News breaks", toggle, GUILayout.Width(200f));
            foreach (TidyHero.Environment.HallTv.Program p in Enum.GetValues(typeof(TidyHero.Environment.HallTv.Program)))
            {
                string n = p.ToString();
                if (GUILayout.Button(tv.Forced == p ? $"[{n}]" : n, button, GUILayout.Width(130f), GUILayout.Height(36f)))
                {
                    tv.Forced = p;
                    if (p == TidyHero.Environment.HallTv.Program.News) tv.ShowNews(tv.LastTopic, false);
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Cool-down (small events)  <b>{tv.NewsCooldown:0} s</b>", label, GUILayout.Width(330f));
            int ci = Array.IndexOf(NewsCooldowns, tv.NewsCooldown);
            if (ci < 0) ci = 2;
            if (GUILayout.Button("-", button, GUILayout.Width(60f), GUILayout.Height(36f))) tv.NewsCooldown = NewsCooldowns[Mathf.Max(0, ci - 1)];
            if (GUILayout.Button("+", button, GUILayout.Width(60f), GUILayout.Height(36f))) tv.NewsCooldown = NewsCooldowns[Mathf.Min(NewsCooldowns.Length - 1, ci + 1)];
            GUILayout.EndHorizontal();
            GUILayout.Label("Breaking news now (the card only, no event):", small);
            for (int i = 0; i < NewsLabels.Length; i += 3)
            {
                GUILayout.BeginHorizontal();
                for (int k = i; k < Mathf.Min(i + 3, NewsLabels.Length); k++)
                    if (GUILayout.Button(NewsLabels[k], button, GUILayout.Width(200f), GUILayout.Height(36f)))
                    {
                        tv.ShowNews((TidyHero.Environment.HallTv.NewsTopic)k);
                        SetOpen(false);
                    }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(12f);
        }

        /// <summary>Rain on its own (glass + streaks, no storm sky): Auto follows the weather event.</summary>
        void RainRow()
        {
            float o = TidyHero.Environment.RainOnGlass.Override;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Rain  <b>{TidyHero.Environment.RainOnGlass.Intensity:0.00}</b>", label, GUILayout.Width(170f));
            (string name, float value)[] levels = { ("Auto", -1f), ("Off", 0f), ("Light", 0.35f), ("Heavy", 1f) };
            foreach (var (name, value) in levels)
            {
                bool active = Mathf.Abs(o - value) < 0.01f || (value < 0f && o < 0f);
                if (GUILayout.Button(active ? $"[{name}]" : name, button, GUILayout.Width(100f), GUILayout.Height(36f)))
                    TidyHero.Environment.RainOnGlass.Override = value;
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>The street mist on its own (Auto follows the weather: none on a clear day).</summary>
        void MistRow()
        {
            float o = TidyHero.Environment.CityMist.Override;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Mist  <b>{TidyHero.Environment.CityMist.Amount:0.00}</b>", label, GUILayout.Width(170f));
            (string name, float value)[] levels = { ("Auto", -1f), ("Off", 0f), ("Thin", 0.35f), ("Thick", 1f) };
            foreach (var (name, value) in levels)
            {
                bool active = Mathf.Abs(o - value) < 0.01f || (value < 0f && o < 0f);
                if (GUILayout.Button(active ? $"[{name}]" : name, button, GUILayout.Width(100f), GUILayout.Height(36f)))
                    TidyHero.Environment.CityMist.Override = value;
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>Start one weather kind (the random schedule picks one at random).</summary>
        void WeatherRow()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Weather", label, GUILayout.Width(170f));
            GUI.enabled = !director.IsRunning(WorldEventDirector.EventKind.Weather);
            foreach (WorldEventDirector.WeatherKind kind in (WorldEventDirector.WeatherKind[])Enum.GetValues(typeof(WorldEventDirector.WeatherKind)))
                if (GUILayout.Button(kind == WorldEventDirector.WeatherKind.FogBank ? "Fog bank" : kind.ToString(), button, GUILayout.Width(134f), GUILayout.Height(36f)))
                    director.TriggerWeather(kind);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        /// <summary>One event per creature: "Fly by" = its normal flyby now, "Inspect" = a slow close parade in front of the
        /// glass you look through (to look at the model). Both play on the facade you face; each click closes the menu.</summary>
        void CreatureRow()
        {
            bool busy = director.IsRunning(WorldEventDirector.EventKind.Creature);
            string[] names = { "Hexfin", "Sickleclaw", "Glimmerwhip" };
            for (int k = 0; k < names.Length; k++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(k == 0 ? "Creatures" : "", label, GUILayout.Width(170f));
                GUILayout.Label(names[k], label, GUILayout.Width(150f));
                GUI.enabled = !busy;
                if (GUILayout.Button("Fly by", button, GUILayout.Width(130f), GUILayout.Height(34f)))
                {
                    SetOpen(false);
                    director.TriggerCreature(k);
                }
                if (GUILayout.Button("Inspect", button, GUILayout.Width(130f), GUILayout.Height(34f)))
                {
                    SetOpen(false);
                    director.TriggerCreature(k, true);
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            if (busy) GUILayout.Label("A creature is in the sky; wait until it has gone.", small);
        }

        /// <summary>A battle now with a chosen cast: our hero vs Cinderveil, the Tripo pair (Brightbolt vs Dreadcrown), our hero vs Dreadcrown.</summary>
        void BattleRow()
        {
            bool busy = director.IsRunning(WorldEventDirector.EventKind.Battle);
            string[] names = { "Classic", "Tripo pair", "Hero vs Dread" };
            GUILayout.BeginHorizontal();
            GUILayout.Label("Battle", label, GUILayout.Width(170f));
            GUI.enabled = !busy;
            for (int k = 0; k < names.Length; k++)
                if (GUILayout.Button(names[k], button, GUILayout.Width(150f), GUILayout.Height(34f)))
                {
                    SetOpen(false);
                    director.TriggerBattle(k);
                }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        /// <summary>The waving hero now, with a chosen hero ("Auto" = the fair pick); each click closes the menu.</summary>
        void WaverRow()
        {
            string[] names = { "Auto", "Ember", "Tide", "Grove", "Spark", "Team", "Brightbolt", "Solvane" };
            bool busy = director.IsRunning(WorldEventDirector.EventKind.HeroWave);
            GUILayout.Label($"WAVING HERO  ·  last <b>{(WorldEventDirector.WaverLast < 0 ? "-" : ((WorldEventDirector.WaverPick)WorldEventDirector.WaverLast).ToString())}</b>", title);
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                GUI.enabled = !busy;
                for (int k = row * 4; k < row * 4 + 4; k++)
                    if (GUILayout.Button(names[k], button, GUILayout.Width(150f), GUILayout.Height(34f)))
                    {
                        SetOpen(false);
                        WorldEventDirector.WaverForce = k - 1;
                        director.Trigger(WorldEventDirector.EventKind.HeroWave);
                    }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            if (busy) GUILayout.Label("A hero is waving now; wait until he has gone.", small);
            GUILayout.Space(10f);
        }

        /// <summary>Hero Credits and upgrade levels, to try the powers without tidying a whole floor.</summary>
        void UpgradesSection()
        {
            GUILayout.Label($"Hero Credits  <b>{TidyHero.Upgrades.HeroProgress.Credits:N0}</b>", label);
            GUILayout.BeginHorizontal();
            foreach (int amount in new[] { 100, 1000, 10000 })
                if (GUILayout.Button($"+{amount:N0}", button, GUILayout.Width(130f), GUILayout.Height(36f)))
                    TidyHero.Upgrades.HeroProgress.DevSetCredits(TidyHero.Upgrades.HeroProgress.Credits + amount);
            if (GUILayout.Button("Set 0", button, GUILayout.Width(130f), GUILayout.Height(36f)))
                TidyHero.Upgrades.HeroProgress.DevSetCredits(0);
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);

            foreach (TidyHero.Upgrades.UpgradeDef def in TidyHero.Upgrades.UpgradeCatalog.All)
            {
                int level = TidyHero.Upgrades.HeroProgress.Level(def.Id);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{def.Name}  <b>Lv {level}/{def.MaxLevel}</b>", label, GUILayout.Width(330f));
                GUI.enabled = level > 0;
                if (GUILayout.Button("-", button, GUILayout.Width(56f), GUILayout.Height(34f)))
                    TidyHero.Upgrades.HeroProgress.DevSetLevel(def.Id, level - 1);
                GUI.enabled = level < def.MaxLevel;
                if (GUILayout.Button("+", button, GUILayout.Width(56f), GUILayout.Height(34f)))
                    TidyHero.Upgrades.HeroProgress.DevSetLevel(def.Id, level + 1);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("All max", button, GUILayout.Width(160f), GUILayout.Height(36f)))
                foreach (TidyHero.Upgrades.UpgradeDef def in TidyHero.Upgrades.UpgradeCatalog.All)
                    TidyHero.Upgrades.HeroProgress.DevSetLevel(def.Id, def.MaxLevel);
            if (GUILayout.Button("Reset all", button, GUILayout.Width(160f), GUILayout.Height(36f)))
                TidyHero.Upgrades.HeroProgress.DevResetAll();
            GUILayout.EndHorizontal();
            GUILayout.Label("Levels set here are free (no credits spent) and saved like real purchases.", small);
            GUILayout.Space(14f);
        }

        static readonly (string label, TidyHero.Upgrades.Dog.FrecklesDog.DevAction action)[] DogButtons =
        {
            ("Cheer", TidyHero.Upgrades.Dog.FrecklesDog.DevAction.Cheer),
            ("Victory lap", TidyHero.Upgrades.Dog.FrecklesDog.DevAction.VictoryLap),
            ("Zoomies", TidyHero.Upgrades.Dog.FrecklesDog.DevAction.Zoomies),
            ("Nap", TidyHero.Upgrades.Dog.FrecklesDog.DevAction.Nap),
            ("Wake", TidyHero.Upgrades.Dog.FrecklesDog.DevAction.Wake),
            ("Gift", TidyHero.Upgrades.Dog.FrecklesDog.DevAction.Gift),
            ("Throw orb", TidyHero.Upgrades.Dog.FrecklesDog.DevAction.Fetch),
            ("Fly next trip", TidyHero.Upgrades.Dog.FrecklesDog.DevAction.FlyNext),
            ("Eye beams", TidyHero.Upgrades.Dog.FrecklesDog.DevAction.Laser),
            ("Call (follow)", TidyHero.Upgrades.Dog.FrecklesDog.DevAction.Call),
            ("Stay / work", TidyHero.Upgrades.Dog.FrecklesDog.DevAction.Stay),
            ("Summon here", TidyHero.Upgrades.Dog.FrecklesDog.DevAction.Summon),
        };

        /// <summary>Freckles' moments on demand. A button closes the menu so the moment can be watched (he poofs in front of you first).</summary>
        void FrecklesSection()
        {
            var dog = TidyHero.Upgrades.Dog.FrecklesDog.Instance;
            string status = !dog ? "no dog in the scene"
                : !dog.IsSpawned ? "not here yet (start a shift)"
                : $"{dog.CurrentMode} · {dog.StateName}" + (dog.FollowSecondsLeft > 0f ? $" · {dog.FollowSecondsLeft:0}s" : "");
            GUILayout.Label($"<b>FRECKLES</b>   {status}", label);
            GUI.enabled = dog && dog.IsSpawned;
            for (int i = 0; i < DogButtons.Length; i += 3)
            {
                GUILayout.BeginHorizontal();
                for (int k = i; k < i + 3 && k < DogButtons.Length; k++)
                    if (GUILayout.Button(DogButtons[k].label, button, GUILayout.Width(190f), GUILayout.Height(36f)))
                    {
                        SetOpen(false); // watch it: the menu gets out of the way
                        dog.DevRun(DogButtons[k].action);
                    }
                GUILayout.EndHorizontal();
            }
            GUI.enabled = true;
            GUILayout.Label("Each button closes the menu; he poofs in front of you first. Eye beams need loose items in the middle of " +
                            "the Great Hall. Fly: his next trip is flown.", small);
            GUILayout.Space(14f);
        }

        string StatusText(WorldEventDirector.EventKind kind)
        {
            if (!director.IsSupported(kind)) return "<color=#FF9A8A>the scene lacks the model/spot it needs</color>";
            if (director.IsRunning(kind)) return "<color=#9FF3C8>playing</color>";
            if (!director.CanStartNow(kind)) return "starts when a suitable facade is free";
            float wait = director.CooldownRemaining(kind);
            if (wait <= 0f) return "ready in the random schedule";
            int s = Mathf.CeilToInt(wait);
            return $"random schedule cooldown: {s / 60}:{s % 60:00}";
        }

        void EnsureStyles()
        {
            if (window != null) return;
            panelTex = Solid(new Color(0.08f, 0.09f, 0.11f, 0.92f));
            buttonTex = Solid(new Color(0.95f, 0.7f, 0.4f, 1f));
            buttonHoverTex = Solid(new Color(1f, 0.8f, 0.52f, 1f));

            window = new GUIStyle { padding = new RectOffset(28, 28, 22, 22), normal = { background = panelTex } };
            title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.85f, 0.6f) } };
            label = new GUIStyle(GUI.skin.label) { fontSize = 22, richText = true, normal = { textColor = new Color(1f, 0.97f, 0.92f) } };
            small = new GUIStyle(label) { fontSize = 16, wordWrap = true, normal = { textColor = new Color(0.75f, 0.75f, 0.78f) } };
            toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 20, normal = { textColor = Color.white }, onNormal = { textColor = Color.white } };
            button = new GUIStyle(GUI.skin.button)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                normal = { background = buttonTex, textColor = new Color(0.15f, 0.1f, 0.05f) },
                hover = { background = buttonHoverTex, textColor = new Color(0.15f, 0.1f, 0.05f) },
                active = { background = buttonTex, textColor = Color.black },
            };
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
#endif
    }
}
