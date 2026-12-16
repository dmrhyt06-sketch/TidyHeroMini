using System.Threading.Tasks;
using TidyHero.Audio;
using TidyHero.UI;
using TidyHero.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.Environment
{
    // ------------------------------------------------------------------------------------------------
    // Program 2: SKY 88 NEWS (our own station, the news helicopter's livery). An outside world event can cut the hall TV to a
    // BREAKING NEWS break: station bug, LIVE bug, a painted illustration card per event (HallTvArt, painted on a worker),
    // the BREAKING NEWS slab, a headline (several comic variants per event), and a scrolling ticker. Held NewsHold s.
    // Not every event: big ones (creature, explosion, battle) after >= BigGap s since the last break; the others only after
    // the cool-down (default 150 s, F9) and with a per-kind chance. Each event instance gets at most one break.
    // ------------------------------------------------------------------------------------------------
    public partial class HallTv
    {
        public enum NewsTopic
        {
            CreatureHexfin, CreatureSickleclaw, CreatureGlimmerwhip, Explosion, BattleHeroWins, BattleVillainWins,
            HeroFlyby, HeroWave, Helicopter, SkyBase, Birds, Storm, Drizzle, FogBank, Rainbow, BattleLive,
        }

        /// <summary>Seconds between a big break (creature, explosion, battle) and the one before (round 35: 40 -> 60, every break is
        /// heard now).</summary>
        public const float BigGap = 60f;
        /// <summary>No break in the first seconds of a shift (elevator, doors, intro captions); breaks before gameplay (title
        /// screen) never air.</summary>
        public const float FirstBreakDelay = 45f;
        /// <summary>A break nobody has seen yet stays on air up to this long (s from its start), then <see cref="SeenHold"/> s after the
        /// player first sees it (the jingle called them over from another room).</summary>
        public const float UnseenHold = 30f, SeenHold = 8f;
        /// <summary>Seconds a break stays on air (a static so tests can hold it longer).</summary>
        public static float NewsHold = 12f;
        /// <summary>News breaks on/off (F9).</summary>
        public bool NewsEnabled { get; set; } = true;
        /// <summary>Seconds between two news breaks for the small events (F9 stepper).</summary>
        public float NewsCooldown { get; set; } = 150f;
        public int NewsBreaks { get; private set; }
        /// <summary>Test hook: every event makes the news (no per-kind chance roll).</summary>
        public static bool AlwaysNews;
        public NewsTopic LastTopic { get; private set; } = NewsTopic.CreatureHexfin;
        public float SinceLastBreak => Time.time - lastBreakTime;

        bool newsActive;
        float newsUntil, lastBreakTime = -9999f;

        // UI
        static readonly Rect PaintedUv = new(0f, 0.24f, 1f, 0.52f), LiveUv = new(0f, 0.035f, 1f, 0.93f); // the picture is ~1.9:1
        GameObject camOverlay;
        TextMeshProUGUI camLabel, stamp;
        Texture2D scanTex, vignetteTex;
        readonly char[] stampBuf = new char[5];
        int stampMinute = -1;
        RawImage newsArt;
        RectTransform newsArtRt, tickerRt, liveDot, breakingRt;
        TextMeshProUGUI headline, tickerText, liveText;
        float newsT, tickerW;
        Texture2D[] art;
        Color32[][] artPixels;
        Task paintTask;
        int artUploaded;
        Texture2D newsBgTex;

        static readonly string[][] Headlines =
        {
            new[] { "GIANT SKY SERPENT BUZZES DOWNTOWN - HQ WINDOWS RATTLE", "HEXFIN LEVIATHAN SPOTTED! CITY ASKS: WHO FEEDS IT?", "SHARK-WING BEAST SKIMS ROOFTOPS, TOWER STAFF KEEP TIDYING" },
            new[] { "MECHA SERPENT WITH SCYTHE ARMS ROARS OVER THE CITY", "SICKLECLAW SIGHTED! ROOFTOP GARDENS ADVISED TO DUCK", "CLANKING SKY MONSTER CIRCLES DOWNTOWN - NOBODY ORDERED IT" },
            new[] { "GLOWING SKY EEL WIGGLES PAST THE TOWER", "GLIMMERWHIP SPOTTED - LANTERNS AND ALL!", "SHINY SKY NOODLE LEAVES COMMUTERS SPEECHLESS" },
            new[] { "KRA-KOOM! ROOFTOP BLAZE DOWNTOWN - TIDE ON THE WAY", "EXPLOSION ROCKS OFFICE TOWER, HEROES RACE TO HELP", "BIG BANG DOWNTOWN: FIRE CREWS SAY 'TIDE'S GOT THIS'" },
            new[] { "HEROES WIN! CINDERVEIL SENT FLYING INTO THE SUN", "SKY BATTLE OVER DOWNTOWN - THE GOOD GUYS TAKE IT", "WHAM! KRA-THOOM! VILLAIN DEFEATED ABOVE THE CITY" },
            new[] { "CINDERVEIL WINS A ROUND - HEROES REGROUP", "VILLAIN GLOATS OVER DOWNTOWN AFTER SKY BRAWL", "SETBACK! OUR HERO TAKES A TUMBLE - REMATCH EXPECTED" },
            new[] { "HEROES ZOOM PAST HQ - 'JUST STRETCHING THEIR CAPES'", "FLYBY! TEAM SPOTTED ON PATROL OVER THE TOWER", "WHOOSH! CAPES SIGHTED AT WINDOW LEVEL" },
            new[] { "A HERO WAVES AT HQ - TIDY CREW WAVES BACK", "FRIENDLY FACE AT THE WINDOW: HERO SAYS HI", "HERO DROPS BY THE GLASS, ASKS HOW THE TIDYING GOES" },
            new[] { "SKY 88 CHOPPER CIRCLES HQ - SMILE, YOU'RE ON TV", "OUR NEWS CHOPPER IS UP! LIVE PICTURES SOON", "SKY 88 IN THE AIR OVER THE HERO TOWER" },
            new[] { "FLYING BATTLESHIP DRIFTS OVER THE CITY - ENGINES RUMBLING", "SKY WARSHIP 88 PASSES HQ, HONKS A HELLO", "GIANT SKY WARSHIP ON A SLOW CRUISE PAST THE TOWER" },
            new[] { "PIGEONS TAKE OVER THE SKYLINE - EXPERTS SHRUG", "BIRD FLOCK SPOTTED: NO CAPES, ALL WINGS", "FEATHERED SQUADRON BUZZES THE TOWER" },
            new[] { "STORM ROLLS IN! THUNDER OVER THE HERO TOWER", "LIGHTNING WEATHER - SPARK SAYS 'NOT ME'", "BIG STORM DOWNTOWN: STAY IN, KEEP TIDYING" },
            new[] { "DRIZZLE ALERT: UMBRELLAS OUT, CAPES DAMP", "LIGHT RAIN OVER THE CITY - COZY TIDYING WEATHER", "SOFT SHOWERS DOWNTOWN, TIDE TAKES THE CREDIT" },
            new[] { "FOG BANK SWALLOWS DOWNTOWN - HARBOR HORNS SOUNDING", "PEA-SOUP FOG! ROOFTOPS GO MISSING", "MYSTERY MIST ROLLS IN - HEROES SEE NOTHING" },
            new[] { "RAINBOW OVER THE CITY! NO VILLAIN INVOLVED", "AFTER THE RAIN: A RAINBOW ARCHES PAST HQ", "COLORS IN THE SKY - THE TEAM APPROVES" },
            new[] { "SKY BATTLE OVER DOWNTOWN - HEROES VS CINDERVEIL", "LIVE: BEAMS FLY ABOVE THE CITY", "SHOWDOWN IN THE SKY - WHO WILL WIN?" },
        };

        static readonly string[] Tickers =
        {
            "PILOTS ASKED TO FLY AROUND IT  ·  HQ STAFF: 'WE'RE STILL TIDYING'  ·  SNACKS SUSPECTED",
            "ROOFTOP GARDENS ADVISED TO DUCK  ·  THE CREATURE WAS LAST SEEN HEADING FOR THE HARBOR",
            "LANTERN LIGHTS REPORTED ACROSS DOWNTOWN  ·  EXPERTS CALL IT 'VERY SPARKLY'",
            "TIDE DOUSES THE FLAMES  ·  NOBODY HURT  ·  FIRE CREWS SAY THANK YOU",
            "CINDERVEIL LAST SEEN HEADING FOR THE SUN  ·  CITY CHEERS  ·  CLEAN-UP CREWS ON STANDBY",
            "HEROES REGROUP  ·  REMATCH RUMORS  ·  HQ ASKS FOR A TIDY FLOOR BEFORE THEY'RE BACK",
            "TEAM ON PATROL  ·  CAPES CLEAN  ·  THE HQ FLOOR, LESS SO",
            "WAVE BACK, IT'S POLITE  ·  HQ TIDY CREW ON SHIFT",
            "SKY 88 - ALWAYS FIRST, ALWAYS AIRBORNE  ·  SAY HI TO THE CAMERA",
            "SKY WARSHIP 88 ON A SLOW CRUISE  ·  ENGINE NOISE WITHIN LIMITS  ·  HORN: ONE HONK",
            "PIGEONS UNIMPRESSED BY CAPES  ·  WINDOWS: STILL CLEAN",
            "THUNDER EXPECTED  ·  WINDOWS SHUT  ·  TIDYING CONTINUES INDOORS",
            "LIGHT RAIN UNTIL LATER  ·  PERFECT DAY TO SORT A SHIELD RACK",
            "VISIBILITY LOW  ·  HARBOR HORNS SOUNDING  ·  FIND THE RACKS BY HEART",
            "RAINBOW SIGHTED  ·  ALL SEVEN COLORS ACCOUNTED FOR  ·  NO VILLAIN INVOLVED",
            "STAY INDOORS  ·  WINDOWS SHUT  ·  RESULT AS SOON AS IT IS IN",
        };

        // ---------------- schedule ----------------

        // Pending breaks, one per event (several events can overlap): each airs only once its event is clearly under way
        // (WorldEventDirector.NewsReady), the big ones first; a break never interrupts another.
        struct Pending { public WorldEventDirector.EventKind kind; public float start, seen; }
        readonly System.Collections.Generic.List<Pending> pendings = new(4);
        bool battleBreak, battleResultShown;
        // this battle: a live break aired / its result told (a live break that ended before the finale gets an "UPDATE:" replay break)
        bool battleLiveAired, battleResultAired;
        WorldEventDirector.EventKind onAirKind;

        /// <summary>Test hook: log event starts / ends and news breaks into <see cref="NewsLog"/> (time \t text).</summary>
        public static bool LogNews;
        public static readonly System.Collections.Generic.List<string> NewsLog = new();
        int runningMask;
        static void NLog(string s) => NewsLog.Add(Time.time.ToString("F1") + "\t" + s);

        void LogEventEnds()
        {
            if (!director) return;
            int mask = 0;
            for (int i = 0; i <= (int)WorldEventDirector.EventKind.Weather; i++)
                if (director.IsRunning((WorldEventDirector.EventKind)i)) mask |= 1 << i;
            int ended = runningMask & ~mask;
            for (int i = 0; ended != 0 && i <= (int)WorldEventDirector.EventKind.Weather; i++)
                if ((ended & (1 << i)) != 0) NLog("end\t" + (WorldEventDirector.EventKind)i);
            runningMask = mask;
        }

        void OnWorldEvent(WorldEventDirector.EventKind kind)
        {
            if (LogNews) NLog("start\t" + kind);
            if (kind == WorldEventDirector.EventKind.Battle) battleLiveAired = battleResultAired = false;
            if (!NewsEnabled) return;
            if (!IsBig(kind) && !AlwaysNews && firstBreakDone && Random.value > Chance(kind)) { if (LogNews) NLog("skip\t" + kind + "\tchance"); return; } // most small events never make the news
            for (int i = 0; i < pendings.Count; i++) if (pendings[i].kind == kind) return;
            if (pendings.Count >= 4) return;
            pendings.Add(new Pending { kind = kind, start = Time.time });
            StartClip(kind); // film it for a replay (the break may air when there is nothing live to show)
        }

        /// <summary>A pending break may also air after its event (or with nothing live) when its replay is in.</summary>
        bool ReplayLate(Pending pd)
        {
            Clip c = clips[(int)pd.kind];
            return c.frozen && c.startedAt >= pd.start - 1f && ReplayReady((int)pd.kind) && director && !EventAlive(pd.kind);
        }

        /// <summary>Is there still something of this event out there? (The explosion's event routine ends while its fire burns on.)</summary>
        bool EventAlive(WorldEventDirector.EventKind k) =>
            director && (director.IsRunning(k) || k == WorldEventDirector.EventKind.Explosion && director.IncidentRoot);
        /// <summary>WorldEventDirector's rainbow (after real rain) calls this.</summary>
        public void RainbowSeen()
        {
            if (!NewsEnabled || pendings.Count > 0) return;
            if (SinceLastBreak < Mathf.Min(NewsCooldown, 60f)) return; // the weather break may have just run
            rainbowDue = Time.time + 6f; // let it fade in first
        }
        float rainbowDue = -1f;

        static bool IsBig(WorldEventDirector.EventKind k) =>
            k is WorldEventDirector.EventKind.Creature or WorldEventDirector.EventKind.Explosion or WorldEventDirector.EventKind.Battle;

        static float Chance(WorldEventDirector.EventKind k) => k switch
        {
            WorldEventDirector.EventKind.SkyBase => 1f,
            WorldEventDirector.EventKind.Weather => 0.8f,
            WorldEventDirector.EventKind.HeroWave => 0.4f,
            WorldEventDirector.EventKind.Heroes => 0.35f,
            WorldEventDirector.EventKind.Helicopter => 0.35f,
            WorldEventDirector.EventKind.Birds => 0.15f,
            _ => 1f,
        };

        void UpdateNewsSchedule(float dt)
        {
            if (LogNews) LogEventEnds();
            // the shift's clock for the news: title-screen time never counts, and a break before gameplay never airs
            bool playing = !session || session.Started;
            if (playing && gameplayStart < 0f) { gameplayStart = Time.time; lastBreakTime = -9999f; }
            // first time the player has the screen in view during this break: keep it on a little longer
            if (newsActive && !newsSeen && ScreenSeenByPlayer())
            {
                newsSeen = true;
                newsUntil = Mathf.Max(newsUntil, Time.time + SeenHold);
            }
            // a break nobody has looked at yet holds on (up to UnseenHold s): the jingle may have called the player over
            if (newsActive && Time.time >= newsUntil && Forced != Program.News && (newsSeen || Time.time >= breakStart + UnseenHold))
            {
                newsActive = false; StopNewsCam(); EndReplay();
                if (LogNews) NLog("breakEnd\tseen=" + newsSeen);
            }
            // a live battle break: the result headline only once the finale happened
            if (newsActive && battleBreak && !battleResultShown && director && director.BattleLoser)
            {
                battleResultShown = true;
                battleResultAired = true;
                SetHeadline(director.BattleHeroWon ? NewsTopic.BattleHeroWins : NewsTopic.BattleVillainWins, true);
                newsUntil = Mathf.Max(newsUntil, Time.time + 7f);
            }
            // the live break ended before the finale: once the finale is recorded, an "UPDATE:" break replays it
            if (battleLiveAired && !battleResultAired && !newsActive && wipeT < 0f && director)
            {
                Clip bc = clips[(int)WorldEventDirector.EventKind.Battle];
                if (bc.frozen)
                {
                    if (!NewsEnabled || !bc.hasFinale || !ReplayReady((int)WorldEventDirector.EventKind.Battle) || Time.time - bc.frozenAt > 60f)
                        battleResultAired = true; // nothing to show (or too late): the story ends with the live break
                    else if (SinceLastBreak >= 6f)
                        ShowNews(bc.heroWon ? NewsTopic.BattleHeroWins : NewsTopic.BattleVillainWins, false, WorldEventDirector.EventKind.Battle, true);
                }
            }
            if (rainbowDue > 0f && Time.time >= rainbowDue && !newsActive && wipeT < 0f) { rainbowDue = -1f; ShowNews(NewsTopic.Rainbow, false); }
            if (pendings.Count == 0) return;
            for (int i = pendings.Count - 1; i >= 0; i--)
            {
                Pending pd = pendings[i];
                if (pd.kind == WorldEventDirector.EventKind.Creature && director && director.CreatureVisible) pd.seen += dt;
                pendings[i] = pd;
                if (!NewsEnabled || !director || Time.time - pd.start > WorldEventDirector.NewsDeadline(pd.kind))
                {
                    if (LogNews) NLog("drop\t" + pd.kind + "\tdeadline");
                    pendings.RemoveAt(i);
                }
            }
            int best = -1;
            for (int i = 0; i < pendings.Count; i++)
            {
                Pending pd = pendings[i];
                if (!director.NewsReady(pd.kind, Time.time - pd.start, pd.seen) && !ReplayLate(pd)) continue; // not yet seen: the news never comes first
                if (best < 0 || IsBig(pd.kind) && !IsBig(pendings[best].kind)) best = i;
            }
            if (best < 0 || newsActive || wipeT >= 0f) return; // wait for the current break to end
            if (!playing || Time.time - gameplayStart < FirstBreakDelay) return; // pendings wait (their deadlines still run)
            WorldEventDirector.EventKind k = pendings[best].kind;
            if (IsBig(k) ? SinceLastBreak < BigGap : SinceLastBreak < NewsCooldown)
            {
                if (!IsBig(k)) { if (LogNews) NLog("drop\t" + k + "\tcooldown"); pendings.RemoveAt(best); } // a small one just misses out; a big one waits (until its deadline)
                return;
            }
            pendings.RemoveAt(best);
            ShowNews(TopicFor(k), false, k);
        }
        NewsTopic TopicFor(WorldEventDirector.EventKind k)
        {
            switch (k)
            {
                case WorldEventDirector.EventKind.Creature:
                    int c = director ? director.CreatureKindUsed : 0;
                    return c == 1 ? NewsTopic.CreatureSickleclaw : c == 2 ? NewsTopic.CreatureGlimmerwhip : NewsTopic.CreatureHexfin;
                case WorldEventDirector.EventKind.Battle: // the result only after the finale
                    Clip bc = clips[(int)WorldEventDirector.EventKind.Battle];
                    if (director && director.BattleLoser) return director.BattleHeroWon ? NewsTopic.BattleHeroWins : NewsTopic.BattleVillainWins;
                    if (bc.hasFinale && director && !director.IsRunning(k)) return bc.heroWon ? NewsTopic.BattleHeroWins : NewsTopic.BattleVillainWins;
                    return NewsTopic.BattleLive;
                case WorldEventDirector.EventKind.Explosion: return NewsTopic.Explosion;
                case WorldEventDirector.EventKind.Heroes: return NewsTopic.HeroFlyby;
                case WorldEventDirector.EventKind.HeroWave: return NewsTopic.HeroWave;
                case WorldEventDirector.EventKind.Helicopter: return NewsTopic.Helicopter;
                case WorldEventDirector.EventKind.SkyBase: return NewsTopic.SkyBase;
                case WorldEventDirector.EventKind.Birds: return NewsTopic.Birds;
                default:
                    var w = director ? director.CurrentWeather : WorldEventDirector.WeatherKind.Storm;
                    return w == WorldEventDirector.WeatherKind.Drizzle ? NewsTopic.Drizzle : w == WorldEventDirector.WeatherKind.FogBank ? NewsTopic.FogBank : NewsTopic.Storm;
            }
        }

        /// <summary>Cuts to a news break about <paramref name="topic"/> (F9 calls it with force: no event needed). With a running
        /// event of that topic the SKY 88 CAM films it live; otherwise its recorded REPLAY plays; the painted card only when
        /// nothing was recorded. A battle's result prefers the replay (the finale) over the winner flying off live.
        /// <paramref name="update"/> = "UPDATE:" headline (the result after a live battle break).</summary>
        public void ShowNews(NewsTopic topic, bool force = true, WorldEventDirector.EventKind? fromEvent = null, bool update = false)
        {
            if (!headline) return;
            SetHeadline(topic, update);
            WorldEventDirector.EventKind kind = fromEvent ?? KindFor(topic);
            onAirKind = kind;
            EndReplay();
            bool result = topic is NewsTopic.BattleHeroWins or NewsTopic.BattleVillainWins;
            bool preferReplay = result && clips[(int)kind].hasFinale && ReplayReady((int)kind);
            bool cam = !preferReplay && director && (fromEvent.HasValue || EventAlive(kind)) && StartNewsCam(kind);
            if (!cam) StopNewsCam();
            newsActive = true; // RefreshPicture reads it
            RefreshPicture(true);
            if (topic == NewsTopic.BattleLive) battleLiveAired = true;
            if (result) battleResultAired = true;
            battleBreak = topic == NewsTopic.BattleLive;
            battleResultShown = false;
            newsActive = true;
            newsUntil = Time.time + NewsHold;
            lastBreakTime = Time.time;
            NewsBreaks++;
            newsT = 0f;
            breakStart = Time.time;
            newsSeen = ScreenSeenByPlayer();
            if (gameplayStart >= 0f) firstBreakDone = true;
            StartNewsSound(topic, update); // HallTv.Voice.cs: jingle from the screen
            if (LogNews) NLog("break\t" + topic + "\tplayerDist=" + PlayerDistance.ToString("F0") + "\tseen=" + newsSeen);
            if (force && Forced == Program.Dashboard) Forced = Program.Auto;
        }
        bool newsSeen, firstBreakDone;
        float breakStart = -9999f, gameplayStart = -1f;

        void SetHeadline(NewsTopic topic, bool update)
        {
            LastTopic = topic;
            int t = (int)topic;
            string[] h = Headlines[t];
            headline.text = update ? "UPDATE: " + h[Random.Range(0, h.Length)] : h[Random.Range(0, h.Length)];
            tickerText.text = Tickers[t] + "  ·  SKY 88 NEWS  ·  " + Tickers[(t + 7) % Tickers.Length] + "  ·  ";
            tickerText.ForceMeshUpdate();
            tickerW = tickerText.preferredWidth;
        }

        static WorldEventDirector.EventKind KindFor(NewsTopic t) => t switch
        {
            NewsTopic.CreatureHexfin or NewsTopic.CreatureSickleclaw or NewsTopic.CreatureGlimmerwhip => WorldEventDirector.EventKind.Creature,
            NewsTopic.Explosion => WorldEventDirector.EventKind.Explosion,
            NewsTopic.BattleHeroWins or NewsTopic.BattleVillainWins or NewsTopic.BattleLive => WorldEventDirector.EventKind.Battle,
            NewsTopic.HeroFlyby => WorldEventDirector.EventKind.Heroes,
            NewsTopic.HeroWave => WorldEventDirector.EventKind.HeroWave,
            NewsTopic.Helicopter => WorldEventDirector.EventKind.Helicopter,
            NewsTopic.SkyBase => WorldEventDirector.EventKind.SkyBase,
            NewsTopic.Birds => WorldEventDirector.EventKind.Birds,
            _ => WorldEventDirector.EventKind.Weather,
        };

        enum Pic { Card, Live, Replay }
        Pic pic = Pic.Card;

        /// <summary>The picture: the live camera (with scanlines, vignette, time stamp), else the event's recorded replay (same
        /// broadcast look, a REPLAY bug, the recording's time), else the painted illustration.</summary>
        void RefreshPicture(bool force = false)
        {
            Pic want = camOnAir && camOn && camPictureLive ? Pic.Live : ReplayReady((int)onAirKind) ? Pic.Replay : Pic.Card;
            if (!force && want == pic && (want != Pic.Replay || playKind == (int)onAirKind)) return;
            pic = want;
            if (want != Pic.Replay) playKind = -1;
            int t = (int)LastTopic;
            switch (want)
            {
                case Pic.Live:
                    newsArt.texture = camRt;
                    newsArt.color = Color.white;
                    newsArt.uvRect = LiveUv;
                    break;
                case Pic.Replay:
                    BeginReplay((int)onAirKind);
                    newsArt.color = Color.white;
                    newsArt.uvRect = LiveUv;
                    break;
                default:
                    newsArt.texture = art != null && art[t] ? art[t] : null;
                    newsArt.color = newsArt.texture ? Color.white : new Color(0.2f, 0.25f, 0.45f);
                    newsArt.uvRect = PaintedUv;
                    break;
            }
            bool cam = want != Pic.Card;
            camOverlay.SetActive(cam);
            camLabel.text = want == Pic.Live ? "LIVE  SKY 88 CAM" : want == Pic.Replay ? "REPLAY  SKY 88 CAM" : "SKY 88 ARCHIVE";
            liveText.text = want == Pic.Replay ? "REPLAY" : "LIVE";
            stampMinute = -1;
        }

        /// <summary>The break is over: the replay stops (its clip may be recorded into / reused again).</summary>
        void EndReplay()
        {
            playKind = -1;
            if (pic == Pic.Replay) pic = Pic.Card;
        }
        /// <summary>Called at the middle of the wipe, when the news program becomes visible.</summary>
        void OnNewsShown()
        {
            newsT = 0f;
            tickerRt.anchoredPosition = new Vector2(0f, 0f);
            // the jingle starts with the break itself (ShowNews -> StartNewsSound), not with the wipe: the wipe
            // only runs while the screen is in view, so the old sting here was never heard by anyone who wasn't looking
        }

        // ---------------- build ----------------

        void BuildNews(RectTransform parent)
        {
            Vector2 tl = new(0f, 1f);
            newsBgTex = GradientTex(new Color(0.1f, 0.12f, 0.32f), new Color(0.04f, 0.05f, 0.14f));
            var bg = ComicKit.Stretch("Bg", parent).gameObject.AddComponent<RawImage>();
            bg.texture = newsBgTex;
            bg.raycastTarget = false;
            // slanted red bands behind everything (studio look)
            for (int i = 0; i < 3; i++)
            {
                ComicShape band = ComicKit.Shape("Band", parent, new Vector2(0.5f, 0.5f), new Vector2(110f + i * 150f, 0f), new Vector2(64f, 560f),
                                                 new Color(0.62f, 0.08f, 0.14f, 0.35f - i * 0.08f), ComicShapeKind.RoundRect, 0f, Vector2.zero);
                band.rectTransform.localEulerAngles = new Vector3(0f, 0f, -24f);
            }
            ComicShape dots = ComicKit.StretchShape("Dots", parent, Color.white, 0f, ComicShapeKind.Dots, 0f, Vector2.zero);
            dots.SetHalftone(new Color(0.3f, 0.36f, 0.8f, 0.3f), 22f, 0.02f, 0.3f, new Vector2(-1f, 0.7f));
            Frame(parent, 14f, 7f, Gold);

            // station bug (our own station: SKY 88, the helicopter's livery)
            ComicShape bug = ComicKit.Shape("Station", parent, tl, new Vector2(40f, -28f), new Vector2(330f, 80f), new Color(0.36f, 0.16f, 0.5f),
                                            ComicShapeKind.RoundRect, 5f, new Vector2(5f, -5f), tl);
            bug.Corner = 12f;
            TextMeshProUGUI st = ComicKit.Title("Text", bug.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(320f, 76f), 58f, Color.white);
            st.text = "SKY <color=#FFD040>88</color> NEWS";
            // LIVE bug
            ComicShape live = ComicKit.Shape("Live", parent, new Vector2(1f, 1f), new Vector2(-40f, -28f), new Vector2(180f, 80f), new Color(0.86f, 0.12f, 0.12f),
                                             ComicShapeKind.RoundRect, 5f, new Vector2(5f, -5f), new Vector2(1f, 1f));
            live.Corner = 12f;
            Sub(live.rectTransform);
            liveDot = ComicKit.Shape("Dot", live.transform, new Vector2(0f, 0.5f), new Vector2(38f, 0f), new Vector2(30f, 30f), Color.white,
                                     ComicShapeKind.Ellipse, 0f, Vector2.zero).rectTransform;
            liveText = ComicKit.Title("Text", live.transform, new Vector2(0.5f, 0.5f), new Vector2(24f, 2f), new Vector2(120f, 76f), 58f, Color.white);
            liveText.text = "LIVE";
            liveText.enableAutoSizing = true; // "REPLAY" (a replay break) fits the same bug
            liveText.fontSizeMin = 30f;
            liveText.fontSizeMax = 58f;

            // the picture: live news cam (or the painted card), big, framed like a monitor
            ComicShape card = ComicKit.Shape("Card", parent, tl, new Vector2(40f, -108f), new Vector2(640f, 344f), new Color(0.08f, 0.08f, 0.14f),
                                             ComicShapeKind.RoundRect, 8f, new Vector2(7f, -7f), tl);
            card.Corner = 10f;
            card.Ink = Gold;
            Sub(card.rectTransform);
            newsArt = ComicKit.Stretch("Art", card.transform, 10f).gameObject.AddComponent<RawImage>();
            newsArt.raycastTarget = false;
            newsArt.uvRect = PaintedUv;
            newsArtRt = newsArt.rectTransform;
            camOverlay = ComicKit.Stretch("Broadcast", card.transform, 10f).gameObject;
            var lines = ComicKit.Stretch("Scanlines", camOverlay.transform).gameObject.AddComponent<RawImage>();
            lines.texture = scanTex = ScanlineTexture();
            lines.uvRect = new Rect(0f, 0f, 1f, 81f); // ~81 soft lines; mipmapped, so far away they melt into a light tint
            lines.raycastTarget = false;
            var vig = ComicKit.Stretch("Vignette", camOverlay.transform).gameObject.AddComponent<RawImage>();
            vig.texture = vignetteTex = VignetteTexture();
            vig.raycastTarget = false;
            stamp = TextT("Stamp", camOverlay.transform, new Vector2(1f, 1f), new Vector2(-16f, -26f), new Vector2(160f, 40f), 30f,
                          TextAlignmentOptions.Right, Color.white, pivot: new Vector2(1f, 0.5f));
            ComicShape camTag = ComicKit.Shape("CamTag", card.transform, new Vector2(0f, 0f), new Vector2(20f, 20f), new Vector2(300f, 44f),
                                               new Color(0.05f, 0.05f, 0.1f, 0.8f), ComicShapeKind.RoundRect, 0f, Vector2.zero, new Vector2(0f, 0f));
            camTag.Corner = 6f;
            ComicKit.Shape("Rec", camTag.transform, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(18f, 18f), new Color(0.95f, 0.2f, 0.2f),
                           ComicShapeKind.Ellipse, 0f, Vector2.zero);
            camLabel = TextT("Text", camTag.transform, new Vector2(0f, 0.5f), new Vector2(42f, 1f), new Vector2(250f, 40f), 28f,
                             TextAlignmentOptions.Left, Color.white, pivot: new Vector2(0f, 0.5f));
            camLabel.text = "SKY 88 ARCHIVE";
            camOverlay.SetActive(false);

            // BREAKING NEWS slab
            breakingRt = ComicKit.Rect("Breaking", parent, tl, new Vector2(975f, -286f), new Vector2(520f, 300f));
            Sub(breakingRt);
            ComicShape burst = ComicKit.StretchShape("Burst", breakingRt, new Color(0.86f, 0.12f, 0.12f), 0f, ComicShapeKind.Burst, 8f, new Vector2(7f, -7f));
            burst.SetBurst(16, 0.8f, 3, 0.1f);
            burst.Ink = new Color(0.25f, 0.02f, 0.05f);
            burst.SetHalftone(new Color(0.65f, 0.06f, 0.1f), 16f, 0.02f, 0.4f, new Vector2(1f, -1f));
            TextMeshProUGUI b1 = ComicKit.Title("Breaking", breakingRt, new Vector2(0.5f, 0.5f), new Vector2(0f, 42f), new Vector2(480f, 110f), 96f, Color.white);
            b1.text = "BREAKING";
            TextMeshProUGUI b2 = ComicKit.Title("News", breakingRt, new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(480f, 110f), 96f, Color.white);
            b2.text = "NEWS!";
            breakingRt.localEulerAngles = new Vector3(0f, 0f, 4f);
            // lower third: headline
            ComicShape lower = ComicKit.Shape("Lower", parent, new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(1220f, 118f), new Color(0.99f, 0.96f, 0.9f),
                                              ComicShapeKind.RoundRect, 6f, new Vector2(6f, -6f), new Vector2(0.5f, 0f));
            lower.Corner = 10f;
            headline = TextT("Headline", lower.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -1f), new Vector2(1180f, 112f), 48f,
                                     TextAlignmentOptions.Center, ComicTheme.Ink);
            headline.enableAutoSizing = true;
            headline.fontSizeMin = 36f;
            headline.fontSizeMax = 48f;
            headline.lineSpacing = -12f;

            // ticker
            ComicShape tick = ComicKit.Shape("Ticker", parent, new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(1220f, 58f), Gold,
                                             ComicShapeKind.RoundRect, 5f, new Vector2(4f, -4f), new Vector2(0.5f, 0f));
            tick.Corner = 8f;
            Sub(tick.rectTransform);
            RectTransform tclip = ComicKit.Rect("Clip", tick.transform, new Vector2(0f, 0.5f), new Vector2(176f, 0f), new Vector2(1030f, 54f), new Vector2(0f, 0.5f));
            tclip.gameObject.AddComponent<RectMask2D>();
            tickerRt = ComicKit.Rect("Scroll", tclip, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4000f, 54f), new Vector2(0f, 0.5f));
            tickerText = TextT("Text", tickerRt, new Vector2(0f, 0.5f), new Vector2(1040f, 1f), new Vector2(6000f, 54f), 34f, TextAlignmentOptions.Left,
                                       ComicTheme.Ink, pivot: new Vector2(0f, 0.5f));
            tickerText.textWrappingMode = TextWrappingModes.NoWrap;
            ComicShape tb = ComicKit.Shape("Box", tick.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(170f, 58f), new Color(0.86f, 0.12f, 0.12f),
                                           ComicShapeKind.RoundRect, 5f, Vector2.zero, new Vector2(0f, 0.5f));
            tb.Corner = 8f;
            TextMeshProUGUI tbt = ComicKit.Title("Text", tb.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(170f, 58f), 44f, Color.white);
            tbt.text = "SKY 88";
        }

        void TickNews(float dt)
        {
            newsT += dt;
            // LIVE dot breathes (no blinking), BREAKING slab pops in, the picture slowly pushes in, the ticker scrolls
            liveDot.localScale = Vector3.one * (0.8f + 0.2f * Mathf.Cos(newsT * 4f));
            float pop = Mathf.Clamp01(newsT / 0.35f);
            float s = pop < 1f ? Mathf.Lerp(0.6f, 1.08f, pop) : 1f + 0.08f * Mathf.Exp(-(newsT - 0.35f) * 6f);
            breakingRt.localScale = new Vector3(s, s, 1f);
            if (pic == Pic.Card)
            {
                // slow push-in on the painted card: shrink the uv window (no mask needed)
                float z = 0.06f * Mathf.Clamp01(newsT / NewsHold);
                newsArt.uvRect = new Rect(z * 0.5f, PaintedUv.y + PaintedUv.height * z * 0.5f, 1f - z, PaintedUv.height * (1f - z));
            }
            else
            {
                if (pic == Pic.Replay && playKind >= 0) TickReplay(dt);
                // live: the time now; replay: the time it was recorded
                int m;
                if (pic == Pic.Replay && playKind >= 0 && clips[playKind].stamp >= 0) m = clips[playKind].stamp;
                else { System.DateTime now = System.DateTime.Now; m = now.Hour * 60 + now.Minute; }
                if (m != stampMinute)
                {
                    stampMinute = m;
                    int hh = m / 60, mm = m % 60;
                    stampBuf[0] = (char)('0' + hh / 10); stampBuf[1] = (char)('0' + hh % 10); stampBuf[2] = ':';
                    stampBuf[3] = (char)('0' + mm / 10); stampBuf[4] = (char)('0' + mm % 10);
                    stamp.SetCharArray(stampBuf, 0, 5);
                }
            }
            float x = tickerRt.anchoredPosition.x - 150f * dt;
            if (x < -(tickerW + 1040f)) x = 0f;
            tickerRt.anchoredPosition = new Vector2(x, 0f);
        }

        // ---------------- assets: illustrations (worker) + sting ----------------

        void PrepareNewsAssets()
        {
            int n = System.Enum.GetValues(typeof(NewsTopic)).Length;
            art = new Texture2D[n];
            artPixels = new Color32[n][];
            paintTask = Task.Run(() =>
            {
                for (int i = 0; i < n; i++) artPixels[i] = HallTvArt.Paint((NewsTopic)i);
            });
            PrepareNewsSound(); // HallTv.Voice.cs: jingle (worker) + the TV speaker
        }

        /// <summary>Uploads one painted card per frame once the worker is done (no frame pays for all of them).</summary>
        void LateUpdate()
        {
            if (art == null || paintTask == null || !paintTask.IsCompleted) return;
            if (paintTask.IsFaulted)
            {
                Debug.LogWarning($"[TidyHero] Hall TV: news art failed: {paintTask.Exception?.GetBaseException().Message}");
                paintTask = null;
                return;
            }
            if (artUploaded < art.Length)
            {
                int i = artUploaded++;
                var tex = new Texture2D(HallTvArt.Size, HallTvArt.Size, TextureFormat.RGBA32, false)
                { name = "News_" + (NewsTopic)i, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                tex.SetPixels32(artPixels[i]);
                tex.Apply(false, true);
                artPixels[i] = null;
                art[i] = tex;
                if (newsActive && pic == Pic.Card && LastTopic == (NewsTopic)i) { newsArt.texture = tex; newsArt.color = Color.white; }
                return;
            }
        }

        void DestroyNewsAssets()
        {
            if (art != null) foreach (Texture2D t in art) if (t) Destroy(t);
            DestroyNewsSound();
            if (newsBgTex) Destroy(newsBgTex);
            if (scanTex) Destroy(scanTex);
            if (vignetteTex) Destroy(vignetteTex);
            DestroyNewsCam();
            if (bgTex) Destroy(bgTex);
        }

        static Texture2D ScanlineTexture()
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, true) { name = "TV Scanlines", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var px = new Color32[16];
            for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color32(10, 12, 30, (byte)(y == 0 ? 60 : y == 1 ? 25 : 0));
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static Texture2D VignetteTexture()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "TV Vignette", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Clamp01((Mathf.Sqrt(u * u * 0.8f + v * v) - 0.55f) / 0.6f);
                px[y * n + x] = new Color32(6, 6, 20, (byte)(d * d * 150f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

    }
}
