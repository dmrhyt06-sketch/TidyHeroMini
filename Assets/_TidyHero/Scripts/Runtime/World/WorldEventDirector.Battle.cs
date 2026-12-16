using System;
using System.Collections;
using TidyHero.Tidy;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace TidyHero.World
{
    /// <summary>
    /// Hero vs. villain battle (F6) 120-215 m out in front of the player's view (owner: "the effects are too weak; the
    /// loser must fly toward the sun"). Beats: blasts with a charge glow in the palm, a beam from the hand in the shooter's
    /// colour (Cinderveil: ember red with a hot core), hits (flash, sparks, shock ring, comic word, knock-back), blocks
    /// (sparks off the crossed forearms, BLOCKED!), dodges (a quick side-step, the beam flies on, WHIFF!) and clashes
    /// (both rush in, WHAM!). The finale knocks the loser (usually the villain, sometimes the hero) away toward the sun:
    /// first across the player's view to a start point picked so the sun-ward leg stays visible as long as possible, then
    /// tumbling, shrinking and trailing toward the sun until it ends in a twinkle. The winner cheers (or gloats) and leaves.
    /// Everything alpha-blended (additive went white on the sky), shared Emit-only systems + two pooled beam lines, pooled
    /// comic words; no lights, no shadows, nothing allocated per frame.
    /// </summary>
    public partial class WorldEventDirector
    {
        // ---------------- test hooks ----------------
        /// <summary>-1 random (the hero wins ~75 %), 0 the hero wins, 1 the villain wins.</summary>
        public int BattleForceOutcome { get; set; } = -1;
        /// <summary>
        /// Who fights (one-shot: reset when a battle starts): -1 random, 0 one of our five vs Cinderveil, 1 the Tripo pair
        /// (Brightbolt vs Dreadcrown), 2 one of our five vs Dreadcrown. Random (when both Tripo figures are baked): the pair
        /// 35 %, our hero vs Dreadcrown 15 %, the classic cast 50 % - the built heroes stay the usual fighters.
        /// </summary>
        public int BattleForceCast { get; set; } = -1;
        /// <summary>The last battle's cast, e.g. "Brightbolt vs Dreadcrown" (test hook).</summary>
        public string BattleCast { get; private set; } = "";

        void PickBattleCast(out bool tripoHero, out bool tripoVillain)
        {
            int cast = BattleForceCast;
            BattleForceCast = -1;
            if (cast < 0)
            {
                float r = Random.value;
                cast = r < 0.35f ? 1 : r < 0.5f ? 2 : 0;
            }
            tripoVillain = cast >= 1 && TripoSkin.Available(TripoKind.Villain);
            tripoHero = cast == 1 && tripoVillain && TripoSkin.Available(TripoKind.Hero);
        }

        /// <summary>F9: a battle now with the given cast (see <see cref="BattleForceCast"/>).</summary>
        public void TriggerBattle(int cast)
        {
            BattleForceCast = cast;
            Trigger(EventKind.Battle);
        }
        public bool BattleHeroWon { get; private set; }
        public string BattlePhase { get; private set; } = "";
        public int BattleHits { get; private set; }
        public int BattleBlocks { get; private set; }
        public int BattleDodges { get; private set; }
        public int BattleClashes { get; private set; }
        public int BattleWords { get; private set; }
        public int BattleBeamClashes { get; private set; }
        public int BattleChases { get; private set; }
        public Transform BattleLoser { get; private set; }
        HeroFigure battleHeroFig, battleVillainFig;
        /// <summary>Meters of the loser's sun-ward leg the player could see when it was planned (-1: not even its start).</summary>
        public float SunExitVisible { get; private set; } = -1f;
        /// <summary>True when the whole sun-ward leg (1.8 km, i.e. into the sun's direction) was in view.</summary>
        public bool SunExitFull { get; private set; }
        public Vector3 SunExitStart { get; private set; }
        /// <summary>Estimated seconds the loser's flight (knock + sun-ward leg) is in view.</summary>
        public float SunExitOnScreen { get; private set; }
        public Vector3 SunTwinklePoint { get; private set; }
        public int SunTwinkles { get; private set; }

        /// <summary>CPU of the battle's own code (all its coroutines) in the last finished frame / the worst frame / the mean, and
        /// bytes it allocated after its first 30 frames (setup excluded): steady state must stay 0.</summary>
        public float BattleCpuMs { get; private set; }
        public float BattleCpuMaxMs { get; private set; }
        public float BattleCpuAvgMs => battleFrames > 0 ? (float)(battleCpuSum / battleFrames) : 0f;
        public long BattleSteadyBytes { get; private set; }
        public int BattleFrames => battleFrames;

        readonly System.Diagnostics.Stopwatch battleWatch = new();
        int battleFrame = -1, battleFrames;
        double battleThisFrame, battleCpuSum, battleWorstStep;
        public string BattleCpuMaxAt { get; private set; } = "";

        void ResetBattlePerf() { BattleCpuMs = BattleCpuMaxMs = 0f; battleCpuSum = 0; battleFrames = 0; battleFrame = -1; battleThisFrame = 0; BattleSteadyBytes = 0; battleWorstStep = 0; BattleCpuMaxAt = ""; }

        /// <summary>
        /// Runs a battle coroutine with every nested IEnumerator inline (so <c>yield return Shot(...)</c> stays in the same
        /// measured runner) and adds its time to this frame's battle CPU.
        /// </summary>
        IEnumerator Measured(IEnumerator root)
        {
            var stack = new System.Collections.Generic.Stack<IEnumerator>(8);
            stack.Push(root);
            while (stack.Count > 0)
            {
                if (battleFrame != Time.frameCount)
                {
                    if (battleFrame >= 0)
                    {
                        BattleCpuMs = (float)battleThisFrame;
                        if (battleFrames > 2) BattleCpuMaxMs = Mathf.Max(BattleCpuMaxMs, BattleCpuMs); // the spawn frames are setup
                        battleCpuSum += battleThisFrame;
                        battleFrames++;
                    }
                    battleThisFrame = 0;
                    battleFrame = Time.frameCount;
                }
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                battleWatch.Restart();
                IEnumerator top = stack.Peek();
                bool more = top.MoveNext();
                battleWatch.Stop();
                double ms = battleWatch.Elapsed.TotalMilliseconds;
                battleThisFrame += ms;
                if (battleFrames > 2 && ms > battleWorstStep) { battleWorstStep = ms; BattleCpuMaxAt = BattlePhase + " words " + BattleWords + " step " + ms.ToString("0.0"); }
                if (battleFrames > 30) BattleSteadyBytes += GC.GetAllocatedBytesForCurrentThread() - bytes;
                if (!more) { stack.Pop(); continue; }
                if (top.Current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return top.Current;
            }
        }

        const int BeamPoints = 10;
        static readonly float[] SunLeg = { 0f, 25f, 60f, 110f, 180f, 280f, 420f, 620f, 900f, 1300f, 1800f };

        Material battleRingMat, battleBurstMat, twinkleMat;
        static Texture2D battleBurstTex, twinkleTex;

        enum ShotEnd { Hit, Blocked, Dodged }

        sealed class ComicWord
        {
            public Transform holder, quad;
            public MeshRenderer qr;
            public TextMeshPro text;
            public MaterialPropertyBlock block;
            public Color tint;
            public float age, width, tilt, wordW;
            public Vector3 at;
            public bool alive;
        }

        sealed class BattleKit
        {
            public Transform root;
            public ParticleSystem sparks, flashes, rings, ash;
            public LineRenderer beam, core, beam2, core2;
            public readonly Vector3[] pts = new Vector3[BeamPoints], pts2 = new Vector3[BeamPoints];
            public Gradient beamGrad2 = new(), coreGrad2 = new();
            public float sparkleTimer, beamUntil;
            public Vector3 beamTarget;
            public readonly ComicWord[] words = new ComicWord[4];
            public int nextWord;
            public Gradient beamGrad = new(), coreGrad = new();
            public readonly GradientColorKey[] ck = new GradientColorKey[2];
            public readonly GradientAlphaKey[] ak = new GradientAlphaKey[2];
            public Transform star;
            public MeshRenderer starR;
            public MaterialPropertyBlock starBlock;
            public float starAge = 99f, starWidth;
            public Vector3 starAt;
        }

        sealed class Fight
        {
            public HeroFigure hero, villain;
            public Func<Vector3> heroOrbit, villainOrbit;
            public BattleKit kit;
            public Color heroCol, heroCore, vilCol, vilCore;
            public Vector3 side, center, eye, look, across;   // view frame of the fight (look = eye -> battle, flat)
        }

        sealed class SunPlan
        {
            public Vector3 p1, sunDir;
            public float seen = -1f, twinkleAt, onScreen;
            public bool full, done;
        }

        // =====================================================================
        // The event
        // =====================================================================

        IEnumerator BattleEvent(EventContext ctx)
        {
            ResetBattlePerf();
            return Measured(BattleRoutine(ctx));
        }

        IEnumerator BattleRoutine(EventContext ctx)
        {
            if (incidentSpots.Length == 0 || !HeroFigure.Available) yield break;
            const float ring = 40f; // a wider exchange out over the city (owner)
            Vector3 center = PlanBattle(ctx.side, ring);
            Vector3 spot = center + Vector3.down * 70f;
            lastIncident = spot;
            lastIncidentTime = Time.time;
            BattleHits = BattleBlocks = BattleDodges = BattleClashes = BattleWords = BattleBeamClashes = BattleChases = 0;
            BattleLoser = null;
            BattleFighterPct = 0f;
            SunExitVisible = -1f;
            SunExitFull = false;
            BattlePhase = "arrive";

            PickBattleCast(out bool tripoHero, out bool tripoVillain);
            // only fighters who aren't out in another event (round 36e): a busy Brightbolt gives way to one of our five, a busy
            // Dreadcrown to Cinderveil (and back); nobody free = no battle this time
            var freeHeroes = FreeHeroes(AllHeroes);
            if (tripoHero && HeroFigure.IsBusy(HeroFigure.CastBrightbolt)) tripoHero = false;
            if (!tripoHero && freeHeroes.Count == 0)
            {
                if (TripoSkin.Available(TripoKind.Hero) && !HeroFigure.IsBusy(HeroFigure.CastBrightbolt)) tripoHero = true;
                else yield break;
            }
            if (tripoVillain && HeroFigure.IsBusy(HeroFigure.CastDreadcrown)) tripoVillain = false;
            if (!tripoVillain && HeroFigure.IsBusy(HeroFigure.CastCinderveil))
            {
                if (TripoSkin.Available(TripoKind.Villain) && !HeroFigure.IsBusy(HeroFigure.CastDreadcrown)) tripoVillain = true;
                else yield break;
            }
            HeroId heroId = freeHeroes.Count > 0 ? freeHeroes[Random.Range(0, freeHeroes.Count)] : HeroId.Team;
            HeroFigure hero = tripoHero
                ? SpawnFigure(HeroLook.Team, HeroId.Team, BattleScale, "FlyingHero_Brightbolt", TripoKind.Hero)
                : SpawnFigure(LookOf(heroId), heroId, BattleScale, $"FlyingHero_{heroId}");
            HeroFigure villain = tripoVillain
                ? SpawnFigure(HeroLook.Villain, HeroId.Team, BattleScale * 1.1f, "Villain_Dreadcrown", TripoKind.Villain)
                : SpawnFigure(HeroLook.Villain, HeroId.Team, BattleScale * 1.1f, "Villain_Cinderveil");
            if (!hero || !villain) { Retire(hero, 0f); Retire(villain, 0f); yield break; }
            BattleCast = (hero.Tripo == TripoKind.Hero ? "Brightbolt" : heroId.ToString()) + " vs " + (villain.Tripo == TripoKind.Villain ? "Dreadcrown" : "Cinderveil");
            battleHeroFig = hero; battleVillainFig = villain; // the news cam follows them (BattleFighters)
            bool heroWins = BattleForceOutcome == 0 || (BattleForceOutcome != 1 && Random.value < 0.75f);
            BattleHeroWon = heroWins;
            villain.Pose = HeroPose.Menace;
            villain.CapeSpread = 18f;
            hero.Pose = FlyPose(hero);

            BattleKit kit = MakeBattleKit(center);
            // beams in the fighters' own colours: Brightbolt's suit orange, Dreadcrown's dark-orb violet (under the bloom threshold;
            // his beams leave from the orb between his hands: HeroFigure.Palm)
            Color heroCol = hero.Tripo == TripoKind.Hero ? C("#F08A2C") : HeroInfo.Color(heroId);
            bool dread = villain.Tripo == TripoKind.Villain;
            var fight = new Fight
            {
                hero = hero, villain = villain, kit = kit,
                heroCol = heroCol, heroCore = Color.Lerp(heroCol, Color.white, 0.62f),
                vilCol = dread ? C("#8E4FD0") : C("#E8512F"), vilCore = dread ? C("#DCC2FF") : C("#FFC46A"),
                side = ctx.side, center = center, eye = ListenerPos,
            };
            fight.look = Vector3.ProjectOnPlane(center - fight.eye, Vector3.up).normalized;
            if (fight.look.sqrMagnitude < 0.5f) fight.look = ctx.side;
            fight.across = Vector3.Cross(Vector3.up, fight.look);
            fightEye = fight.eye;
            fightLook = fight.look;
            fightMinDepth = ToFacade(ctx.side, fight.look) + 45f; // never at the window
            Vector3 fAcross = fight.across, fLook = fight.look;
            StartCoroutine(Measured(BattleFxLoop(kit)));

            // The hero arrives from far away; the villain is already causing trouble.
            // (from far out to one side, sweeping across the window view)
            Vector3 arriveFrom = center + fAcross * (Random.value < 0.5f ? -220f : 220f) + fLook * 90f + Vector3.up * 70f;
            float heroPhase = Random.Range(0f, 6f), villainPhase = heroPhase + Mathf.PI;
            // the orbit lies in the view frame: wide across the window, shallow in depth (never nearer the glass than PlanBattle checked)
            Vector3 Orbit(float t, float phase, float radius) =>
                center + fAcross * (Mathf.Cos(t * 0.75f + phase) * radius) + Vector3.up * (Mathf.Sin(t * 1.5f + phase) * 5f - 3f) + fLook * (Mathf.Sin(t * 0.75f + phase) * radius * 0.5f);

            var st = new FlyState();
            villain.transform.position = Orbit(0f, villainPhase, ring * 0.88f);
            hero.transform.position = arriveFrom;
            villain.SnapPose();
            hero.SnapPose();
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                if (!hero || !villain) break;
                float k = Mathf.SmoothStep(0f, 1f, t / 3f);
                Vector3 p = Vector3.Lerp(arriveFrom, Orbit(t, heroPhase, ring), k);
                Vector3 v = p - hero.transform.position;
                Quaternion flying = Fly(hero.Look, st, v, Time.deltaTime);
                hero.transform.SetPositionAndRotation(p, Quaternion.Slerp(flying, Upright(villain.transform.position - p, v), Mathf.SmoothStep(0f, 1f, (k - 0.6f) / 0.4f)));
                if (k > 0.7f) hero.Pose = HeroPose.Guard;
                Face(villain, Orbit(t, villainPhase, ring * 0.88f), hero.transform.position);
                yield return null;
            }

            // The fight: a beat every 0.7-1.6 s.
            BattlePhase = "fight";
            float t0 = Time.time - 3f;
            float Now() => Time.time - t0;
            fight.heroOrbit = () => Orbit(Now(), heroPhase, ring);
            fight.villainOrbit = () => Orbit(Now(), villainPhase, ring * 0.88f);
            float duration = Random.Range(24f, 30f), nextAction = 0.5f;
            var plan = new SunPlan();
            bool planning = false;
            float chaseCooldown = 0f;
            while (Now() < duration && hero && villain)
            {
                nextAction -= Time.deltaTime;
                chaseCooldown -= Time.deltaTime;
                // test hook: how tall the fighters are on screen during the exchange (% of the screen height)
                float pct = 190f * hero.Scale / Mathf.Max(1f, ScreenH(hero.transform.position)) + 190f * villain.Scale / Mathf.Max(1f, ScreenH(villain.transform.position));
                BattleFighterPct = Mathf.Lerp(BattleFighterPct <= 0f ? pct * 0.5f : BattleFighterPct, pct * 0.5f, 0.02f);
                Hold(fight); // eased back toward the orbits (a knock-back never snaps back)
                if (!planning && Now() > duration - 4f)
                {
                    planning = true;
                    StartCoroutine(Measured(PlanSunExit(center, plan)));
                }
                if (BattleForceChase && BattleChases == 0 && Now() > 8f && chaseCooldown <= 0f)
                {
                    yield return ChasePass(ctx, fight);
                    chaseCooldown = 7f;
                }
                if (nextAction <= 0f)
                {
                    nextAction = Random.Range(0.35f, 0.8f);
                    float r = Random.value;
                    if (r < 0.25f) yield return ShotAndCounter(ctx, fight, true);
                    else if (r < 0.46f) yield return ShotAndCounter(ctx, fight, false);
                    else if (r < 0.58f) yield return Clash(ctx, fight);
                    else if (r < 0.75f || chaseCooldown > 0f) yield return BeamClash(ctx, fight);
                    else { yield return ChasePass(ctx, fight); chaseCooldown = 7f; }
                    if (hero) hero.Pose = HeroPose.Guard;
                    if (villain) villain.Pose = HeroPose.Menace;
                }
                yield return null;
            }
            if (!hero || !villain) { EndBattle(hero, villain, kit); yield break; }
            if (!planning) StartCoroutine(Measured(PlanSunExit(center, plan)));

            // Finale: the winner's big blast knocks the loser away toward the sun.
            BattlePhase = "finale";
            HeroFigure winner = heroWins ? hero : villain, loser = heroWins ? villain : hero;
            yield return Shot(ctx, fight, heroWins, ShotEnd.Hit, 2f, "KA-BLAMM!", true);
            for (float w = 0f; !plan.done && w < 1.5f; w += Time.deltaTime) { Hold(fight, loser); yield return null; }
            if (!plan.done) { plan.p1 = loser.transform.position + Vector3.up * 20f; plan.sunDir = SunDirection(); plan.twinkleAt = 600f; }
            BattleLoser = loser.transform;
            Color lc = heroWins ? fight.vilCol : fight.heroCol, lt = heroWins ? C(dread ? "#6A3A5E" : "#5B4668") : Color.Lerp(fight.heroCol, Color.white, 0.4f);
            bool loserFlying = true;
            StartCoroutine(Counted(Measured(LoserToSun(ctx, loser, plan, kit, lc, lt)), () => loserFlying = false));

            // The winner: a short victory beat (fist up + the street cheers / Cinderveil gloats), watching it go.
            winner.Pose = heroWins ? HeroPose.Victory : HeroPose.Menace;
            if (!heroWins) winner.CapeSpread = 26f;
            if (heroWins) PlayAt(ctx, cheerClip, StreetPointNear(spot, 80f), 0.9f, 80f, 2000f, Random.Range(0.95f, 1.05f), 1.2f, 6f);
            Vector3 wp = winner.transform.position;
            for (float t = 0f; (loserFlying || t < 1.6f) && t < 12f && winner; t += Time.deltaTime)
            {
                Vector3 look = loser && loser.gameObject.activeSelf ? loser.transform.position : winner.transform.position + plan.sunDir;
                Face(winner, wp + Vector3.up * (Mathf.Sin(t * 2.2f) * 0.25f * winner.Scale), look);
                yield return null;
            }
            BattlePhase = "exit";
            if (winner)
            {
                winner.Pose = FlyPose(winner);
                if (!heroWins) winner.CapeSpread = 0f;
                Vector3 hpos = winner.transform.position;
                Vector3 away = Vector3.ProjectOnPlane(hpos - ListenerPos, Vector3.up).normalized;
                var exit = new PathCurve(hpos, hpos + Vector3.up * 30f + away * 20f, hpos + Vector3.up * 60f + away * 90f + Random.onUnitSphere * 30f,
                    hpos + Vector3.up * 260f + away * 300f + Random.onUnitSphere * 200f);
                st.started = false;
                float v = 10f;
                for (float d = 0f; d < exit.Length && winner; d += v * Time.deltaTime)
                {
                    v = Mathf.Min(90f, v + 50f * Time.deltaTime);
                    winner.transform.SetPositionAndRotation(exit.At(d), Quaternion.Slerp(winner.transform.rotation, Fly(winner.Look, st, exit.Tangent(d), Time.deltaTime), 1f - Mathf.Exp(-6f * Time.deltaTime)));
                    yield return null;
                }
            }
            EndBattle(hero, villain, kit);
        }

        void EndBattle(HeroFigure hero, HeroFigure villain, BattleKit kit)
        {
            BattlePhase = "done";
            fightMinDepth = -1f;
            battleHeroFig = battleVillainFig = null;
            Retire(hero);
            Retire(villain, 0.5f);
            if (kit != null && kit.root) Destroy(kit.root.gameObject, 3f);
        }

        static ShotEnd RandomEnd(float hit, float blocked)
        {
            float r = Random.value;
            return r < hit ? ShotEnd.Hit : r < hit + blocked ? ShotEnd.Blocked : ShotEnd.Dodged;
        }

        static string HitWord(HeroFigure f)
        {
            bool a = Random.value < 0.5f;
            return f.Tripo switch
            {
                TripoKind.Hero => a ? "KA-ZAPP!" : "BOLT-BAM!",
                TripoKind.Villain => a ? "DOOM-KRAK!" : "GRIMSLAM!",
                _ => HitWord(f.Look),
            };
        }

        static string HitWord(HeroLook look)
        {
            bool a = Random.value < 0.5f;
            return look switch
            {
                HeroLook.Ember => a ? "FWOOSH!" : "SIZZLE!",
                HeroLook.Tide => a ? "SPLOOSH!" : "KER-SPLASH!",
                HeroLook.Grove => a ? "THWACK!" : "WHUMP!",
                HeroLook.Spark => a ? "ZZAKT!" : "KRZZT!",
                HeroLook.Villain => a ? "SCORCH!" : "KRAKK!",
                _ => a ? "HEX-BAM!" : "WHAMMO!",
            };
        }

        // =====================================================================
        // Moving the fighters
        // =====================================================================

        /// <summary>Moves a fighter to a point, upright, facing its opponent and leaning into its motion.</summary>
        static Vector3 fightEye, fightLook;
        static float fightMinDepth = -1f;

        static void Face(HeroFigure f, Vector3 pos, Vector3 opponent)
        {
            if (!f) return;
            if (fightMinDepth > 0f)
            {
                // knock-backs and recoils never bring a fighter nearer than ~25 m beyond the glass
                float depth = Vector3.Dot(pos - fightEye, fightLook);
                if (depth < fightMinDepth) pos += fightLook * (fightMinDepth - depth);
            }
            Vector3 v = f.Velocity / Mathf.Max(1f, f.Scale);
            Quaternion want = Upright(opponent - pos, v, 1.2f, 40f);
            f.transform.SetPositionAndRotation(pos, Quaternion.Slerp(f.transform.rotation, want, 1f - Mathf.Exp(-8f * Time.deltaTime)));
        }

        /// <summary>Both drift back toward their orbits (except <paramref name="skip"/>, which is being moved by a beat).</summary>
        static void Hold(Fight f, HeroFigure skip = null)
        {
            if (!f.hero || !f.villain) return;
            float k = 1f - Mathf.Exp(-5f * Time.deltaTime);
            if (f.heroOrbit != null && f.hero != skip) Face(f.hero, Vector3.Lerp(f.hero.transform.position, f.heroOrbit(), k), f.villain.transform.position);
            if (f.villainOrbit != null && f.villain != skip) Face(f.villain, Vector3.Lerp(f.villain.transform.position, f.villainOrbit(), k), f.hero.transform.position);
        }

        // =====================================================================
        // Beats
        // =====================================================================

        /// <summary>Height of the whole screen in meters at the distance of <paramref name="p"/> (player camera): effects are sized in
        /// screen terms so they read at any battle distance (a beam >= ~10 px, impact flashes ~13 % of the screen).</summary>
        float ScreenH(Vector3 p)
        {
            Camera cam = Camera.main;
            if (!cam) return Vector3.Distance(ListenerPos, p) * 1.4f;
            float d = Mathf.Max(1f, Vector3.Dot(p - cam.transform.position, cam.transform.forward));
            return d * 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        }

        float PixelAt(Vector3 p)
        {
            Camera cam = Camera.main;
            return ScreenH(p) / Mathf.Max(200f, cam ? cam.pixelHeight : 1080f);
        }

        IEnumerator ShotAndCounter(EventContext ctx, Fight f, bool heroShoots)
        {
            ShotEnd end = heroShoots ? RandomEnd(0.55f, 0.25f) : RandomEnd(0.5f, 0.28f);
            yield return Shot(ctx, f, heroShoots, end);
            // a counter-attack straight back after a hit or a block
            if (end != ShotEnd.Dodged && Random.value < 0.5f) yield return Shot(ctx, f, !heroShoots, RandomEnd(0.45f, 0.3f), 0.9f);
        }

        IEnumerator Shot(EventContext ctx, Fight f, bool heroShoots, ShotEnd end, float power = 1f, string word = null, bool finale = false)
        {
            BattleKit k = f.kit;
            HeroFigure from = heroShoots ? f.hero : f.villain, to = heroShoots ? f.villain : f.hero;
            if (!from || !to) yield break;
            Color col = heroShoots ? f.heroCol : f.vilCol, core = heroShoots ? f.heroCore : f.vilCore;
            float s = from.Scale;

            // Wind-up: a glow grows in the shooter's open palm, the target raises its guard.
            from.Pose = HeroPose.Blast;
            to.Pose = end == ShotEnd.Blocked ? HeroPose.Block : HeroPose.Guard;
            float charge = (finale ? 0.55f : 0.32f) * Mathf.Sqrt(power);
            Color glow = Color.Lerp(core, Color.white, 0.25f);
            BattleSndCharge(ctx, from, charge, finale); // [battle audio] charge-up whine, cut by the shot
            for (float t = 0f; t < charge && from && to; t += Time.deltaTime)
            {
                Hold(f);
                float g = t / charge;
                Vector3 palm = from.Palm(true);
                Flash(k.flashes, palm, Mathf.Max((0.3f + 0.9f * g) * s, (0.015f + 0.04f * g) * ScreenH(palm)) * Mathf.Sqrt(power), 0.06f, glow, 0.95f);
                if (Random.value < 0.5f) Burst(k.sparks, palm, Vector3.zero, 0.08f * ScreenH(palm), core, col, 1, 0.006f * ScreenH(palm));
                yield return null;
            }
            if (!from || !to) yield break;

            // Fire: muzzle burst at the hand, the beam reaches out in 0.07 s and burns for a moment.
            Vector3 a0 = from.Palm(true), aim = to.Chest.position;
            Vector3 beamDir = (aim - a0).normalized;
            Vector3 dodgeStart = to.transform.position;
            Vector3 dodgeDir = (Vector3.Cross(beamDir, Vector3.up).normalized * (Random.value < 0.5f ? -1f : 1f) + Vector3.up * 0.35f).normalized;
            float shA = ScreenH(a0);
            Flash(k.flashes, a0, 0.07f * shA * power, 0.16f, glow, 1f);
            Burst(k.sparks, a0, beamDir * 0.8f, 0.25f * shA, core, col, 12, 0.008f * shA);
            SetBeamColours(k, k.beam, k.core, k.beamGrad, k.coreGrad, col, core);
            BattleSndShot(ctx, from, a0, finale); // [battle audio]
            float beamTime = 0.28f * power + 0.08f;
            Vector3 hit = aim;
            for (float t = 0f; t < beamTime && from && to; t += Time.deltaTime)
            {
                Hold(f, end == ShotEnd.Dodged ? to : null);
                Vector3 a = from.Palm(true);
                if (end == ShotEnd.Dodged)
                {
                    float dk = Mathf.SmoothStep(0f, 1f, t / 0.22f);
                    to.Pose = HeroPose.Recoil;
                    Face(to, dodgeStart + dodgeDir * (2.8f * to.Scale * dk), from.transform.position); // a quick side-step
                    hit = a0 + beamDir * (Vector3.Distance(a0, aim) + 110f);                         // ...and the beam flies on
                }
                else if (end == ShotEnd.Blocked) hit = to.Chest.position + (a - to.Chest.position).normalized * (0.6f * to.Scale); // on the forearms
                else hit = to.Chest.position;
                float px = PixelAt(Vector3.Lerp(a, hit, 0.5f));
                DrawBeam(k.beam, k.core, k.pts, a, hit, Mathf.Clamp01(t / 0.07f), Mathf.Max(0.55f * s, 11f * px) * power, Mathf.Max(0.2f * s, 4.5f * px) * power, t);
                yield return null;
            }
            k.beam.enabled = k.core.enabled = false;
            if (!from || !to) yield break;

            switch (end)
            {
                case ShotEnd.Hit:
                {
                    BattleHits++;
                    Impact(k, hit, col, core, ScreenH(hit), finale ? 1.9f : 1f, !heroShoots);
                    if (finale)
                    {
                        float sh = ScreenH(hit);
                        k.rings.Emit(new ParticleSystem.EmitParams { position = hit, startSize = 0.1f * sh, startColor = new Color(1f, 1f, 1f, 0.85f), startLifetime = 0.8f }, 1);
                        k.rings.Emit(new ParticleSystem.EmitParams { position = hit, startSize = 0.05f * sh, startColor = WithA(core, 0.9f), startLifetime = 1f }, 1);
                        Burst(k.sparks, hit, beamDir, 0.6f * sh, Color.white, core, 60, 0.012f * sh);
                    }
                    Word(k, word ?? HitWord(from), hit, col, finale ? 1.7f : 1f, !heroShoots);
                    BattleSndHit(ctx, from, hit, finale); // [battle audio]
                    if (finale) yield break;
                    // knock-back: shoved away along the beam, leaning back, then drifting back to the orbit
                    to.Pose = HeroPose.Recoil;
                    Vector3 push = (beamDir + Vector3.up * 0.25f).normalized * (4f * to.Scale * power);
                    Vector3 p0 = to.transform.position;
                    for (float t = 0f; t < 0.55f && to && from; t += Time.deltaTime)
                    {
                        Hold(f, to);
                        float kk = 1f - Mathf.Exp(-7f * t);
                        Face(to, p0 + push * kk, from.transform.position);
                        yield return null;
                    }
                    break;
                }
                case ShotEnd.Blocked:
                {
                    BattleBlocks++;
                    float sh = ScreenH(hit);
                    Vector3 across = Vector3.Cross(beamDir, Vector3.up).normalized;
                    Flash(k.flashes, hit, 0.08f * sh, 0.16f, Color.Lerp(core, Color.white, 0.5f), 1f);
                    Burst(k.sparks, hit, across * 1.2f, 0.3f * sh, core, col, 16, 0.008f * sh);
                    Burst(k.sparks, hit, -across * 1.2f, 0.3f * sh, core, col, 16, 0.008f * sh);
                    k.rings.Emit(new ParticleSystem.EmitParams { position = hit, startSize = 0.04f * sh, startColor = WithA(Color.Lerp(heroShoots ? f.vilCol : f.heroCol, Color.white, 0.3f), 0.9f), startLifetime = 0.45f }, 1);
                    Word(k, "BLOCKED!", hit, heroShoots ? f.vilCol : f.heroCol, 0.8f, heroShoots);
                    BattleSndBlock(ctx, hit); // [battle audio]
                    Vector3 p0 = to.transform.position, push = beamDir * (1.4f * to.Scale);
                    for (float t = 0f; t < 0.35f && to && from; t += Time.deltaTime)
                    {
                        Hold(f, to);
                        Face(to, p0 + push * (1f - Mathf.Exp(-9f * t)), from.transform.position);
                        yield return null;
                    }
                    break;
                }
                default:
                    BattleDodges++;
                    BattleSndWhiff(ctx, dodgeStart); // [battle audio]
                    Word(k, "WHIFF!", dodgeStart + Vector3.up * (1.2f * to.Scale), new Color(0.86f, 0.88f, 0.95f), 0.7f, false);
                    break;
            }
        }

        IEnumerator Clash(EventContext ctx, Fight f)
        {
            HeroFigure hero = f.hero, villain = f.villain;
            BattleKit k = f.kit;
            if (!hero || !villain) yield break;
            Vector3 a = hero.transform.position, b = villain.transform.position, mid = (a + b) * 0.5f;
            Vector3 ab = (b - a).normalized;
            float gap = 0.9f * hero.Scale;
            hero.Pose = HeroPose.Punch;
            villain.Pose = HeroPose.Punch;
            for (float t = 0f; t < 0.45f && hero && villain; t += Time.deltaTime)
            {
                float kk = t / 0.45f;
                Face(hero, Vector3.Lerp(a, mid - ab * gap, kk * kk), b);
                Face(villain, Vector3.Lerp(b, mid + ab * gap, kk * kk), a);
                yield return null;
            }
            if (!hero || !villain) yield break;
            BattleClashes++;
            Vector3 hit = (hero.Chest.position + villain.Chest.position) * 0.5f;
            float sh = ScreenH(hit);
            Flash(k.flashes, hit, 0.13f * sh, 0.2f, new Color(1f, 0.97f, 0.88f), 1f);
            Burst(k.sparks, hit, Vector3.zero, 0.35f * sh, f.heroCore, f.heroCol, 26, 0.009f * sh);
            Burst(k.sparks, hit, Vector3.zero, 0.35f * sh, f.vilCore, f.vilCol, 26, 0.009f * sh);
            k.rings.Emit(new ParticleSystem.EmitParams { position = hit, startSize = 0.06f * sh, startColor = WithA(f.heroCol, 0.9f), startLifetime = 0.55f }, 1);
            k.rings.Emit(new ParticleSystem.EmitParams { position = hit, startSize = 0.04f * sh, startColor = WithA(f.vilCol, 0.9f), startLifetime = 0.45f }, 1);
            AshPuffs(k, hit, hero.Scale, 4);
            Word(k, Random.value < 0.5f ? "WHAM!" : "KA-RUNCH!", hit, Color.white, 1.15f, true);
            BattleSndMelee(ctx, hit); // [battle audio]
            hero.Pose = HeroPose.Recoil;
            villain.Pose = HeroPose.Recoil;
            Vector3 ha = hero.transform.position, va = villain.transform.position;
            for (float t = 0f; t < 0.55f && hero && villain; t += Time.deltaTime)
            {
                float kk = 1f - Mathf.Pow(1f - t / 0.55f, 2f);
                Face(hero, Vector3.Lerp(ha, a - ab * (1.5f * hero.Scale), kk), villain.transform.position);
                Face(villain, Vector3.Lerp(va, b + ab * (1.5f * villain.Scale), kk), hero.transform.position);
                yield return null;
            }
        }

        /// <summary>
        /// Both fire at once: the beams meet, a ball of both colours grows and wobbles at the meeting point, then one side
        /// pushes it through and the other takes the hit (knock-back along the beam).
        /// </summary>
        IEnumerator BeamClash(EventContext ctx, Fight f)
        {
            HeroFigure hero = f.hero, villain = f.villain;
            BattleKit k = f.kit;
            if (!hero || !villain) yield break;
            BattleBeamClashes++;
            hero.Pose = villain.Pose = HeroPose.Blast;
            BattleSndCharge(ctx, hero, 0.35f, false); BattleSndCharge(ctx, villain, 0.35f, false); // [battle audio]
            for (float t = 0f; t < 0.35f && hero && villain; t += Time.deltaTime)
            {
                Hold(f);
                Vector3 ph = hero.Palm(true), pv = villain.Palm(true);
                Flash(k.flashes, ph, (0.015f + 0.1f * t) * ScreenH(ph), 0.06f, Color.Lerp(f.heroCore, Color.white, 0.3f), 0.95f);
                Flash(k.flashes, pv, (0.015f + 0.1f * t) * ScreenH(pv), 0.06f, Color.Lerp(f.vilCore, Color.white, 0.3f), 0.95f);
                yield return null;
            }
            if (!hero || !villain) yield break;
            SetBeamColours(k, k.beam, k.core, k.beamGrad, k.coreGrad, f.heroCol, f.heroCore);
            SetBeamColours(k, k.beam2, k.core2, k.beamGrad2, k.coreGrad2, f.vilCol, f.vilCore);
            bool heroWinsIt = Random.value < 0.55f;
            float push = 0f, dur = Random.Range(1.2f, 1.6f);
            BattleSndBeamClash(ctx, hero, villain, (hero.Palm(true) + villain.Palm(true)) * 0.5f, dur); // [battle audio]
            Vector3 meet = Vector3.zero;
            for (float t = 0f; t < dur && hero && villain; t += Time.deltaTime)
            {
                Hold(f);
                Vector3 ph = hero.Palm(true), pv = villain.Palm(true);
                // the meeting point sways, then the winner drives it through in the last 0.35 s
                float sway = 0.18f * Mathf.Sin(t * 9f) + 0.1f * Mathf.Sin(t * 23f);
                if (t > dur - 0.35f) push = Mathf.MoveTowards(push, heroWinsIt ? 0.5f : -0.5f, Time.deltaTime / 0.35f * 0.5f);
                meet = Vector3.Lerp(ph, pv, Mathf.Clamp01(0.5f + sway * 0.4f + push));
                float px = PixelAt(meet), sh = ScreenH(meet);
                DrawBeam(k.beam, k.core, k.pts, ph, meet, 1f, Mathf.Max(0.55f * hero.Scale, 11f * px), Mathf.Max(0.2f * hero.Scale, 4.5f * px), t);
                DrawBeam(k.beam2, k.core2, k.pts2, pv, meet, 1f, Mathf.Max(0.55f * villain.Scale, 11f * px), Mathf.Max(0.2f * villain.Scale, 4.5f * px), t + 0.5f);
                float grow = Mathf.Clamp01(t / dur);
                float pulse = Player.Comfort.ReducedFlashes ? 0f : 0.12f * Mathf.Sin(t * 40f); // 6 Hz pulsing off with FLASHES: REDUCED
                Flash(k.flashes, meet, (0.04f + 0.08f * grow) * sh * (1f + pulse), 0.05f, new Color(1f, 0.97f, 0.9f), 1f);
                Flash(k.flashes, meet + Random.insideUnitSphere * (0.01f * sh), (0.03f + 0.05f * grow) * sh, 0.12f, Random.value < 0.5f ? f.heroCol : f.vilCol, 0.85f);
                if (Random.value < 0.6f) Burst(k.sparks, meet, Vector3.zero, 0.3f * sh, Color.white, Random.value < 0.5f ? f.heroCore : f.vilCore, 2, 0.007f * sh);
                yield return null;
            }
            k.beam.enabled = k.core.enabled = k.beam2.enabled = k.core2.enabled = false;
            if (!hero || !villain) yield break;
            HeroFigure loser = heroWinsIt ? villain : hero, winner = heroWinsIt ? hero : villain;
            Vector3 hit = loser.Chest.position;
            Impact(k, meet, Color.white, Color.white, ScreenH(meet), 1.2f, false);
            Impact(k, hit, heroWinsIt ? f.heroCol : f.vilCol, heroWinsIt ? f.heroCore : f.vilCore, ScreenH(hit), 1f, !heroWinsIt);
            BattleHits++;
            Word(k, Random.value < 0.5f ? "KRA-THOOM!" : "OVERLOAD!", meet, Color.white, 1.3f, true);
            BattleSndOverload(ctx, winner, meet, hit); // [battle audio]
            loser.Pose = HeroPose.Recoil;
            Vector3 dir = (loser.transform.position - winner.transform.position).normalized;
            Vector3 p0 = loser.transform.position;
            for (float t = 0f; t < 0.6f && loser && winner; t += Time.deltaTime)
            {
                Hold(f, loser);
                Face(loser, p0 + (dir + Vector3.up * 0.2f) * (5f * loser.Scale * (1f - Mathf.Exp(-7f * t))), winner.transform.position);
                yield return null;
            }
        }

        /// <summary>Test hooks: the last chase's path length (m), its farthest point from the fight centre (m), the share of
        /// its path the player could see when it was planned, and whether it went round a tower.</summary>
        public float BattleChaseLength { get; private set; }
        /// <summary>Test hook: smoothed height of a fighter on screen in the exchange (% of the screen height, 1.9 m x scale).</summary>
        public float BattleFighterPct { get; private set; }
        public float BattleChaseReach { get; private set; }
        public float BattleChaseSeen { get; private set; }
        public bool BattleChaseTower { get; private set; }
        public int BattleChaseRejects { get; private set; }
        /// <summary>Test hook: start a chase as the first beat after 5 s of fighting.</summary>
        public bool BattleForceChase { get; set; }

        readonly Vector3[] chasePts = new Vector3[8];

        /// <summary>
        /// One chase candidate (owner: "the chase turns within a very short distance; they fly"): out between the towers and
        /// back in long arcs, 400-900 m, either a far loop (out to one side, deep across the city, back across the near side)
        /// or round a tower in front of the view. Points never come nearer than the fight's minimum depth.
        /// </summary>
        Vector3[] ChaseCandidate(Fight f, Vector3 start, Vector3 end, bool tower, out bool roundTower)
        {
            roundTower = false;
            float s = Random.value < 0.5f ? -1f : 1f;
            Vector3 c = f.center, L = f.look, A = f.across;
            if (tower)
            {
                // a tower 60-230 m beyond the fight's side of the view, tall enough to fly round below its roof
                int n = Mathf.Min(cityBoxMin.Length, cityBoxMax.Length);
                for (int tries = 0; tries < 24 && n > 0; tries++)
                {
                    int b = Random.Range(0, n);
                    Vector3 mn = cityBoxMin[b], mx = cityBoxMax[b];
                    Vector3 tc = (mn + mx) * 0.5f;
                    float half = Mathf.Max(mx.x - mn.x, mx.z - mn.z) * 0.5f;
                    if (half > 40f || mx.y < c.y + 8f) continue;
                    Vector3 rel = tc - c;
                    float depth = Vector3.Dot(rel, L), side = Vector3.Dot(rel, A);
                    if (depth < 40f || depth > 230f || Mathf.Abs(side) > 170f) continue;
                    float r = half + 26f, h = Mathf.Min(c.y + Random.Range(-2f, 10f), mx.y - 12f);
                    Vector3 hub = new(tc.x, h, tc.z);
                    float dir = side > 0f ? 1f : -1f;
                    // in from the near side, round the back, out the far side and home along the near side
                    chasePts[0] = start;
                    chasePts[1] = hub - L * r * 1.05f - A * (dir * r * 0.9f);
                    chasePts[2] = hub - A * (dir * r) + L * (r * 0.3f);
                    chasePts[3] = hub + L * r;
                    chasePts[4] = hub + A * (dir * r) + L * (r * 0.2f);
                    chasePts[5] = hub - L * (r * 1.2f) + A * (dir * r * 0.6f) + Vector3.up * 6f;
                    chasePts[6] = c + A * (-dir * 40f) - L * 10f + Vector3.up * Random.Range(0f, 12f);
                    chasePts[7] = end;
                    roundTower = true;
                    return chasePts;
                }
            }
            chasePts[0] = start;
            chasePts[1] = c + L * Random.Range(40f, 90f) + A * (s * Random.Range(70f, 130f)) + Vector3.up * Random.Range(4f, 30f);
            chasePts[2] = c + L * Random.Range(150f, 260f) + A * (s * Random.Range(20f, 90f)) + Vector3.up * Random.Range(10f, 45f);
            chasePts[3] = c + L * Random.Range(170f, 280f) + A * (-s * Random.Range(60f, 140f)) + Vector3.up * Random.Range(0f, 35f);
            chasePts[4] = c + L * Random.Range(60f, 120f) + A * (-s * Random.Range(110f, 160f)) + Vector3.up * Random.Range(-4f, 20f);
            chasePts[5] = c - L * Random.Range(5f, 20f) + A * (-s * Random.Range(60f, 100f)) + Vector3.up * Random.Range(-2f, 12f);
            chasePts[6] = c - L * Random.Range(0f, 15f) + A * (s * Random.Range(10f, 40f)) + Vector3.up * Random.Range(0f, 10f);
            chasePts[7] = end;
            return chasePts;
        }

        /// <summary>
        /// A long chase across the city: one flees on a planned 400-900 m route (far loop or round a tower, picked from 10
        /// candidates - one per frame, the fight goes on meanwhile - by city-box clearance, how much of it the player sees and
        /// its length), the other follows ~25 m behind and fires when both are in view; eased speed up to 95 m/s, foot jets
        /// and ribbons trail them, both swing back into the fight.
        /// </summary>
        IEnumerator ChasePass(EventContext ctx, Fight f)
        {
            HeroFigure hero = f.hero, villain = f.villain;
            BattleKit k = f.kit;
            if (!hero || !villain) yield break;
            Camera cam = Camera.main;
            Vector3 eye = cam ? cam.transform.position : ListenerPos;
            bool villainFlees = Random.value < 0.6f;
            HeroFigure runner = villainFlees ? villain : hero, chaser = villainFlees ? hero : villain;
            Vector3 end = f.center + f.across * (Vector3.Dot(runner.transform.position - f.center, f.across) > 0f ? -12f : 12f);

            BattlePhase = "chase-plan";
            PathCurve best = null;
            float bestScore = float.MinValue, bestSeen = 0f, bestReach = 0f;
            bool bestTower = false;
            for (int cand = 0; cand < 14; cand++)
            {
                Hold(f);
                Vector3[] pts = ChaseCandidate(f, runner.transform.position, end, cand % 3 == 0, out bool tower);
                for (int i = 1; i < pts.Length - 1; i++)
                {
                    Vector3 p = KeepOutsideHq(pts[i], 25f);
                    float depth = Vector3.Dot(p - fightEye, fightLook);
                    if (depth < fightMinDepth) p += fightLook * (fightMinDepth - depth);
                    pts[i] = p;
                }
                var path = new PathCurve((Vector3[])pts.Clone()); // PathCurve keeps the array
                float clear = 999f, reach = 0f;
                int seen = 0, samples = 0;
                for (float d = 0f; d <= path.Length; d += path.Length / 28f)
                {
                    Vector3 p = path.At(d);
                    samples++;
                    clear = Mathf.Min(clear, CityClear(p));
                    reach = Mathf.Max(reach, Vector3.Distance(p, f.center));
                    if (SeenNow(cam, eye, p)) seen++;
                    if (samples % 6 == 0) { Hold(f); yield return null; } // ~1-2 ms per 6 samples (every city box twice)
                }
                float seenFrac = seen / (float)Mathf.Max(1, samples);
                float score = clear < 9f ? -1000f + clear : seenFrac * 220f + Mathf.Min(clear, 25f) + Mathf.Min(path.Length, 900f) * 0.03f + (tower ? 12f : 0f);
                if (score > bestScore) { bestScore = score; best = path; bestSeen = seenFrac; bestReach = reach; bestTower = tower; }
            }
            BattlePhase = "chase";
            if (best == null || bestScore < -900f) { BattleChaseRejects++; BattlePhase = "fight"; yield break; } // nothing clear: no chase this time
            BattleChases++;
            BattleChaseLength = best.Length;
            BattleChaseReach = bestReach;
            BattleChaseSeen = bestSeen;
            BattleChaseTower = bestTower;

            var rs = new FlyState();
            var cs = new FlyState();
            int rush = BattleSndRushStart(ctx, runner); // [battle audio] air rush riding with the runner
            runner.Pose = FlyPose(runner);
            chaser.Pose = FlyPose(chaser);
            Vector3 c0 = chaser.transform.position;
            float L = best.Length, dr = 0f, v = 0f, t = 0f, nextShot = 1.6f;
            const float vmax = 95f, accel = 42f, lag = 26f;
            while (dr < L && hero && villain && t < 25f)
            {
                float dt = Time.deltaTime;
                t += dt;
                v = Mathf.Min(vmax, 8f + Mathf.Sqrt(2f * accel * dr), 8f + Mathf.Sqrt(2f * accel * Mathf.Max(0f, L - dr)));
                SetBattleLoop(rush, v / vmax); // [battle audio]
                dr = Mathf.Min(L, dr + v * dt);
                float dc = Mathf.Max(0f, dr - lag);
                Vector3 rp = best.At(dr);
                Vector3 cp = best.At(dc) + Vector3.Cross(best.Tangent(dc), Vector3.up).normalized * 5f + Vector3.up * 2f;
                cp = Vector3.Lerp(c0, cp, Mathf.SmoothStep(0f, 1f, t / 1.4f)); // the chaser swings onto the route
                float upright = Mathf.SmoothStep(0f, 1f, 1f - (L - dr) / 30f);
                runner.transform.SetPositionAndRotation(rp, Quaternion.Slerp(Fly(runner.Look, rs, best.Tangent(dr), dt), Upright(chaser.transform.position - rp, Vector3.zero), upright));
                Vector3 cdir = dc > 0f ? best.Tangent(dc) : (rp - cp);
                chaser.transform.SetPositionAndRotation(cp, Quaternion.Slerp(Fly(chaser.Look, cs, cdir, dt), Upright(rp - cp, Vector3.zero), upright));

                // shots on the way, whenever both are in view
                nextShot -= dt;
                if (nextShot <= 0f && dr < L - 40f && SeenNow(cam, eye, rp) && SeenNow(cam, eye, cp))
                {
                    nextShot = Random.Range(1.6f, 2.6f);
                    Vector3 a = chaser.Palm(true), hit = runner.Chest.position;
                    bool hits = Random.value < 0.55f;
                    Color col = villainFlees ? f.heroCol : f.vilCol, core = villainFlees ? f.heroCore : f.vilCore;
                    if (hits)
                    {
                        Impact(k, hit, col, core, ScreenH(hit), 0.9f, !villainFlees);
                        Word(k, HitWord(chaser), hit, col, 1f, !villainFlees);
                        BattleHits++;
                    }
                    else Word(k, "WHIFF!", hit, new Color(0.86f, 0.88f, 0.95f), 0.7f, false);
                    SetBeamColours(k, k.beam, k.core, k.beamGrad, k.coreGrad, col, core);
                    k.beamTarget = hits ? hit : hit + (hit - a).normalized * 80f + Vector3.up * 6f;
                    k.beamUntil = Time.time + 0.22f;
                    BattleSndShot(ctx, chaser, a, false); // [battle audio]
                    if (hits) BattleSndHit(ctx, chaser, hit, false);
                }
                if (Time.time < k.beamUntil)
                {
                    chaser.Pose = HeroPose.Blast;
                    Vector3 a = chaser.Palm(true);
                    float px = PixelAt(a);
                    DrawBeam(k.beam, k.core, k.pts, a, k.beamTarget, 1f, Mathf.Max(0.55f * chaser.Scale, 11f * px), Mathf.Max(0.2f * chaser.Scale, 4.5f * px), t);
                }
                else if (k.beam.enabled) { k.beam.enabled = k.core.enabled = false; chaser.Pose = FlyPose(chaser); }
                if (L - dr < 30f) { runner.Pose = HeroPose.Guard; chaser.Pose = HeroPose.Guard; }
                yield return null;
            }
            StopBattleLoop(rush); // [battle audio]
            k.beam.enabled = k.core.enabled = false;
            BattlePhase = "fight";
        }

        // =====================================================================
        // Knock-out toward the sun
        // =====================================================================

        /// <summary>Toward the sun in the sky (the key light shines along its forward).</summary>
        Vector3 SunDirection()
        {
            Vector3 d = sun ? -sun.transform.forward : Quaternion.Euler(45f, 50f, 0f) * Vector3.back;
            if (d.y < 0.12f) d.y = 0.12f; // a sun under the horizon would send him into the street
            return d.normalized;
        }

        static bool InView(Camera cam, Vector3 p)
        {
            if (!cam) return true;
            Vector3 v = cam.WorldToViewportPoint(p);
            return v.z > 1f && v.x > 0.03f && v.x < 0.97f && v.y > 0.03f && v.y < 0.97f;
        }

        /// <summary>How far along the sun-ward leg from <paramref name="p1"/> the player keeps seeing it (in the view, no HQ
        /// wall or city tower between); -1 = not even its start.</summary>
        float SunLegSeen(Camera cam, Vector3 eye, Vector3 p1, Vector3 sunDir)
        {
            float seen = -1f;
            for (int i = 0; i < SunLeg.Length; i++)
            {
                Vector3 p = p1 + sunDir * SunLeg[i];
                if (!InView(cam, p) || WallsBetween(eye, p) || Occluded(eye, p)) break;
                seen = SunLeg[i];
            }
            return seen;
        }

        /// <summary>Test hook: plans the knock-out for the current camera right now (same rules as the battle).</summary>
        public float SunExitPreview(Vector3 center, out bool full, out Vector3 start, out float onScreen)
        {
            var plan = new SunPlan();
            IEnumerator it = PlanSunExit(center, plan);
            while (it.MoveNext()) { }
            full = plan.full;
            start = plan.p1;
            onScreen = plan.onScreen;
            return plan.seen;
        }

        bool SeenNow(Camera cam, Vector3 eye, Vector3 p) => InView(cam, p) && !WallsBetween(eye, p) && !Occluded(eye, p);

        static float KnockTime(float span) => Mathf.Clamp(span / 75f, 1f, 2.4f);
        /// <summary>Speed on the visible part of the sun-ward leg: it always takes ~1.6 s on screen before the twinkle.</summary>
        static float SunLegSpeed(float twinkleAt) => Mathf.Clamp(twinkleAt / 1.6f, 25f, 450f);

        /// <summary>
        /// Picks where the sun-ward leg starts: around the battle (across the view, higher, nearer / further), the start
        /// that keeps the leg in the player's view longest wins (a few candidates per frame). The twinkle sits at the last
        /// point still seen: near the sun when the sun's direction is in view, at the top of the window otherwise.
        /// </summary>
        IEnumerator PlanSunExit(Vector3 center, SunPlan plan)
        {
            Camera cam = Camera.main;
            Vector3 eye = cam ? cam.transform.position : ListenerPos;
            Vector3 sunDir = SunDirection();
            Vector3 toEye = Vector3.ProjectOnPlane(eye - center, Vector3.up);
            toEye = toEye.sqrMagnitude > 1f ? toEye.normalized : Vector3.forward;
            Vector3 across = Vector3.Cross(Vector3.up, toEye);
            Vector3 best = center + Vector3.up * 12f;
            float bestScore = float.MinValue, bestSeen = -1f;
            for (int i = 0; i < 40; i++)
            {
                Vector3 p1 = i == 0 ? center + Vector3.up * 12f
                    : center + across * Random.Range(-120f, 120f) + Vector3.up * Random.Range(-8f, 90f) + toEye * Random.Range(-200f, 40f);
                p1.y = Mathf.Max(p1.y, eye.y + 6f);
                if (CityClear(p1) < 14f) continue;
                float seen = SunLegSeen(cam, eye, p1, sunDir);
                // the knock from the fight to p1 should be in view too (its middle, bent toward the sun like LoserToSun)
                float span = Vector3.Distance(center, p1);
                Vector3 m = p1 - sunDir * Mathf.Max(10f, span * 0.6f), mid = 0.25f * center + 0.5f * m + 0.25f * p1;
                bool knockSeen = seen >= 0f && SeenNow(cam, eye, mid);
                float score = (seen < 0f ? -2000f : Mathf.Min(seen, 900f)) + (knockSeen ? 300f : 0f) - Vector3.Distance(p1, center) * 0.08f;
                if (score > bestScore) { bestScore = score; best = p1; bestSeen = seen; plan.onScreen = (knockSeen ? KnockTime(span) : 0f) + (seen >= 0f ? Mathf.Max(8f, seen) / SunLegSpeed(Mathf.Max(8f, seen)) : 0f); }
                BattlePhase = "plan";
                yield return null; // one candidate per frame (~0.3-1 ms each: rays + every city box)
            }
            plan.p1 = best;
            plan.sunDir = sunDir;
            plan.seen = bestSeen;
            plan.full = bestSeen >= SunLeg[SunLeg.Length - 1];
            plan.twinkleAt = bestSeen >= 0f ? Mathf.Max(8f, bestSeen) : 600f; // the glint at the last point still seen
            plan.done = true;
            if (BattlePhase == "plan") BattlePhase = "fight";
            SunExitVisible = bestSeen;
            SunExitFull = plan.full;
            SunExitStart = best;
            SunExitOnScreen = plan.onScreen;
        }

        IEnumerator LoserToSun(EventContext ctx, HeroFigure loser, SunPlan plan, BattleKit k, Color head, Color tail)
        {
            if (!loser) yield break;
            BattlePhase = "knockout";
            loser.Pose = HeroPose.Tumble;
            loser.CapeSpread = 4f;
            Transform trailPoint = loser.AddEmitter(HeroFigureData.Chest, Vector3.zero);
            TrailRenderer trail = Trail(trailPoint, head, tail, 0.5f * loser.Scale, 1.3f, 0.85f);
            BattleSndLaunch(ctx, loser); // [battle audio]

            // 1) knocked across the view to the start of the sun-ward leg (arriving already heading for the sun)
            Vector3 p0 = loser.transform.position, p1 = plan.p1, sunDir = plan.sunDir;
            float span = Vector3.Distance(p0, p1);
            Vector3 m = p1 - sunDir * Mathf.Max(10f, span * 0.6f);
            float knock = KnockTime(span);
            Vector3 spin = Random.onUnitSphere * 560f;
            for (float t = 0f; t < knock && loser; t += Time.deltaTime)
            {
                float u = 1f - (1f - t / knock) * (1f - t / knock) * 0.35f - (1f - t / knock) * 0.65f; // fast off the hit
                float w = 1f - u;
                loser.transform.position = w * w * p0 + 2f * w * u * m + u * u * p1;
                loser.transform.Rotate(spin * Time.deltaTime, Space.World);
                yield return null;
            }
            if (!loser) yield break;

            // 2) toward the sun: faster and faster, tumbling, shrinking, until it is a twinkle
            // (the part in view always takes ~1.6 s, so the tumble + shrinking trail read on screen)
            float d = 0f, far = plan.twinkleAt, cruise = SunLegSpeed(far);
            float speed = Mathf.Max(cruise, 2f * 0.65f * Vector3.Distance(m, p1) / knock * 0.6f);
            float baseScale = loser.transform.localScale.x;
            while (d < far && loser)
            {
                speed = Mathf.MoveTowards(speed, cruise, 200f * Time.deltaTime);
                d = Mathf.Min(far, d + speed * Time.deltaTime);
                loser.transform.position = p1 + sunDir * d;
                loser.transform.Rotate(spin * Time.deltaTime, Space.World);
                loser.transform.localScale = Vector3.one * (baseScale * Mathf.Lerp(1f, 0.4f, d / far));
                if (trail) trail.widthMultiplier = Mathf.Max(0.5f * loser.Scale * Mathf.Lerp(1f, 0.6f, d / far), 10f * PixelAt(loser.transform.position));
                yield return null;
            }
            if (!loser) yield break;
            Vector3 at = loser.transform.position;
            if (trailPoint) { trailPoint.SetParent(k.root, true); if (trail) trail.emitting = false; }
            loser.StopEffects();
            loser.gameObject.SetActive(false);
            SunTwinklePoint = at;
            SunTwinkles++;
            k.starAt = at;
            k.starAge = 0f;
            float sh = ScreenH(at);
            k.starWidth = 0.11f * sh;
            k.sparkleTimer = 0f;
            if (k.star) k.star.gameObject.SetActive(true);
            // a short burst of rays in the view plane round the glint
            Vector3 toCam = (ListenerPos - at).normalized;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f;
                Vector3 r = Quaternion.LookRotation(toCam) * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                ep.position = at;
                ep.velocity = r * (0.32f * sh * Random.Range(0.8f, 1.15f));
                ep.startSize = 0.012f * sh;
                ep.startLifetime = 0.45f;
                ep.startColor = Color.Lerp(new Color(1f, 0.95f, 0.6f), Color.white, Random.value);
                k.sparks.Emit(ep, 1);
            }
            BattleSndTwinkle(ctx, at); // [battle audio] "ting!"
            BattlePhase = "twinkle";
            for (float t = 0f; t < 1.7f; t += Time.deltaTime) yield return null;
        }

        // =====================================================================
        // Effects kit (made once per battle, destroyed with it)
        // =====================================================================

        void EnsureBattleAssets()
        {
            EnsureExplosionAssets();
            if (battleRingMat || !debrisMat) return;
            battleRingMat = new Material(debrisMat) { name = "WorldFx_BattleRing" };
            battleRingMat.SetTexture("_BaseMap", RingTexture());
            battleBurstMat = new Material(debrisMat) { name = "WorldFx_BattleBurst" };
            battleBurstMat.SetTexture("_BaseMap", BattleBurstTexture());
            twinkleMat = new Material(debrisMat) { name = "WorldFx_Twinkle" };
            twinkleMat.SetTexture("_BaseMap", TwinkleTexture());
        }

        BattleKit MakeBattleKit(Vector3 center)
        {
            EnsureBattleAssets();
            var k = new BattleKit { root = new GameObject("Battle").transform };
            k.root.position = center;

            k.sparks = MakeParticles("Battle Sparks", k.root, debrisMat, 700);
            var m = k.sparks.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.6f);
            m.gravityModifier = 0.35f;
            var sc = k.sparks.colorOverLifetime; sc.enabled = true; sc.color = Life(Color.white, Color.white, Color.white, 1f);
            var sr = k.sparks.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Stretch; sr.velocityScale = 0.035f; sr.lengthScale = 1.5f;
            k.sparks.Play();

            k.flashes = MakeParticles("Battle Flashes", k.root, debrisMat, 160);
            var fm = k.flashes.main;
            fm.loop = true;
            var fc = k.flashes.colorOverLifetime; fc.enabled = true;
            var fg = new Gradient();
            fg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fc.color = fg;
            var fz = k.flashes.sizeOverLifetime; fz.enabled = true; fz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.25f));
            k.flashes.Play();

            k.rings = MakeParticles("Battle Rings", k.root, battleRingMat, 24);
            var rm = k.rings.main;
            rm.loop = true;
            rm.startLifetime = 0.55f;
            var rz = k.rings.sizeOverLifetime; rz.enabled = true; rz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 4.2f));
            var rc = k.rings.colorOverLifetime; rc.enabled = true; rc.color = fg;
            k.rings.Play();

            k.ash = MakeParticles("Battle Ash", k.root, toonPuffMat ? toonPuffMat : debrisMat, 80);
            var am = k.ash.main;
            am.loop = true;
            am.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
            am.startSize = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
            am.gravityModifier = -0.03f;
            var ac = k.ash.colorOverLifetime; ac.enabled = true; ac.color = Life(Color.white, Color.white, C("#C9B8D3"), 0.85f);
            var az = k.ash.sizeOverLifetime; az.enabled = true; az.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            k.ash.Play();

            k.beam = BeamLine(k.root, "Beam", AnimationCurve.Linear(0f, 0.65f, 1f, 1.15f));
            k.core = BeamLine(k.root, "Beam Core", AnimationCurve.Linear(0f, 0.8f, 1f, 1f));
            k.beam2 = BeamLine(k.root, "Beam 2", AnimationCurve.Linear(0f, 0.65f, 1f, 1.15f));
            k.core2 = BeamLine(k.root, "Beam 2 Core", AnimationCurve.Linear(0f, 0.8f, 1f, 1f));
            for (int i = 0; i < k.words.Length; i++) k.words[i] = MakeWord(k.root);
            // warm the words up in this setup frame (the first pop cost 14-18 ms: TMP enable + mesh + atlas)
            foreach (ComicWord w in k.words)
            {
                if (w == null || !w.text) continue;
                w.holder.gameObject.SetActive(true);
                w.text.text = "ABCDEFGHIJKLMNOPQRSTUVWXYZ!-";
                w.text.ForceMeshUpdate(true, true);
                w.holder.gameObject.SetActive(false);
            }

            var star = new GameObject("Twinkle");
            star.transform.SetParent(k.root, false);
            star.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            k.starR = star.AddComponent<MeshRenderer>();
            k.starR.sharedMaterial = twinkleMat;
            k.starR.shadowCastingMode = ShadowCastingMode.Off;
            k.starR.receiveShadows = false;
            k.starBlock = new MaterialPropertyBlock();
            k.star = star.transform;
            star.SetActive(false);
            return k;
        }

        LineRenderer BeamLine(Transform parent, string name, AnimationCurve width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = HeroTrailMat();
            lr.useWorldSpace = true;
            lr.positionCount = BeamPoints;
            lr.widthCurve = width;
            lr.numCapVertices = 3;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        static void SetBeamColours(BattleKit k, LineRenderer outer, LineRenderer inner, Gradient go, Gradient gi, Color col, Color core)
        {
            k.ck[0] = new GradientColorKey(col, 0f); k.ck[1] = new GradientColorKey(col, 1f);
            k.ak[0] = new GradientAlphaKey(0.92f, 0f); k.ak[1] = new GradientAlphaKey(0.85f, 1f);
            go.SetKeys(k.ck, k.ak);
            outer.colorGradient = go;
            k.ck[0] = new GradientColorKey(core, 0f); k.ck[1] = new GradientColorKey(core, 1f);
            k.ak[0] = new GradientAlphaKey(0.97f, 0f); k.ak[1] = new GradientAlphaKey(0.92f, 1f);
            gi.SetKeys(k.ck, k.ak);
            inner.colorGradient = gi;
        }

        /// <summary>The beam from the palm, reaching out (<paramref name="reach"/> 0..1), with a slight live wobble.</summary>
        static void DrawBeam(LineRenderer outer, LineRenderer inner, Vector3[] pts, Vector3 a, Vector3 b, float reach, float outerW, float innerW, float t)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-3f) return;
            Vector3 dir = d / len;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;
            Vector3 up = Vector3.Cross(side, dir);
            for (int i = 0; i < BeamPoints; i++)
            {
                float u = i / (BeamPoints - 1f);
                float env = 4f * u * (1f - u);
                pts[i] = a + dir * (len * reach * u) + (side * Mathf.Sin(u * 9f - t * 38f) + up * Mathf.Sin(u * 7f - t * 31f + 1.1f) * 0.6f) * (0.12f * outerW * env);
            }
            outer.SetPositions(pts);
            inner.SetPositions(pts);
            outer.widthMultiplier = outerW * (1f + 0.14f * Mathf.Sin(t * 55f));
            inner.widthMultiplier = innerW;
            outer.enabled = inner.enabled = true;
        }

        static Color WithA(Color c, float a) { c.a = a; return c; }

        /// <summary>Test hook: the most opaque battle flash emitted since the test reset it (FLASHES: REDUCED halves it).</summary>
        public static float BattleFlashPeakAlpha;

        static void Flash(ParticleSystem ps, Vector3 at, float size, float life, Color c, float alpha)
        {
            if (Player.Comfort.ReducedFlashes) { alpha *= 0.5f; size *= 0.8f; } // FLASHES: REDUCED
            if (alpha > BattleFlashPeakAlpha) BattleFlashPeakAlpha = alpha;
            c.a = alpha;
            ps.Emit(new ParticleSystem.EmitParams { position = at, velocity = Vector3.zero, startSize = size, startLifetime = life, startColor = c }, 1);
        }

        static void Burst(ParticleSystem ps, Vector3 at, Vector3 bias, float speed, Color a, Color b, int n, float size = -1f)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                ep.position = at;
                if (size > 0f) ep.startSize = size * Random.Range(0.6f, 1.4f);
                ep.velocity = (bias + Random.insideUnitSphere) * (speed * Random.Range(0.45f, 1f));
                ep.startColor = Color.Lerp(a, b, Random.value);
                ps.Emit(ep, 1);
            }
        }

        static void AshPuffs(BattleKit k, Vector3 at, float s, int n)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                ep.position = at + Random.insideUnitSphere * (0.6f * s);
                ep.velocity = Random.insideUnitSphere * (1.2f * s) + Vector3.up * (0.5f * s);
                ep.startColor = Color.Lerp(C("#6E5A7C"), C("#4E3F5E"), Random.value);
                k.ash.Emit(ep, 1);
            }
        }

        /// <summary>A hit: a pale flash, puffs in the shooter's colour, sparks, a shock ring (Cinderveil's hits leave ash).</summary>
        /// <summary>A hit sized in screen terms (<paramref name="sh"/> = screen height in m at the hit): a pale camera-facing flash
        /// ~13 % of the screen, puffs in the shooter's colour, sparks / debris, a shock ring (Cinderveil's hits leave ash).</summary>
        static void Impact(BattleKit k, Vector3 at, Color col, Color core, float sh, float power, bool villain)
        {
            Flash(k.flashes, at, 0.13f * sh * power, 0.2f, Color.Lerp(core, Color.white, 0.55f), 1f);
            for (int i = 0; i < 6; i++) Flash(k.flashes, at + Random.insideUnitSphere * (0.03f * sh * power), Random.Range(0.035f, 0.06f) * sh * power, Random.Range(0.25f, 0.45f), col, 0.9f);
            Burst(k.sparks, at, Vector3.zero, 0.4f * sh * power, core, col, power > 1.5f ? 60 : 32, 0.009f * sh);
            k.rings.Emit(new ParticleSystem.EmitParams { position = at, startSize = 0.06f * sh * power, startColor = WithA(Color.Lerp(col, Color.white, 0.2f), 0.9f), startLifetime = 0.55f }, 1);
            if (villain) AshPuffs(k, at, 0.02f * sh, 5);
        }

        // ---------------- comic words ----------------

        ComicWord MakeWord(Transform parent)
        {
            var w = new ComicWord { block = new MaterialPropertyBlock() };
            w.holder = new GameObject("Battle Word").transform;
            w.holder.SetParent(parent, false);
            var quad = new GameObject("Burst");
            quad.transform.SetParent(w.holder, false);
            quad.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            w.qr = quad.AddComponent<MeshRenderer>();
            w.qr.sharedMaterial = battleBurstMat;
            w.qr.shadowCastingMode = ShadowCastingMode.Off;
            w.qr.receiveShadows = false;
            w.quad = quad.transform;
            TMP_FontAsset font = UI.ComicTheme.Display;
            if (font)
            {
                var tgo = new GameObject("Word");
                tgo.transform.SetParent(w.holder, false);
                w.text = tgo.AddComponent<TextMeshPro>();
                w.text.font = font;
                if (!wordMat)
                {
                    wordMat = new Material(UI.ComicTheme.TitleMaterial) { name = "WorldFx_KaboomWord" };
                    wordMat.SetFloat("unity_GUIZTestMode", (float)CompareFunction.LessEqual); // hidden behind the HQ walls like the rest
                    wordMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.78f, 0.16f, 0.2f));
                }
                w.text.fontSharedMaterial = wordMat;
                w.text.fontSize = 10f;
                w.text.alignment = TextAlignmentOptions.Center;
                w.text.textWrappingMode = TextWrappingModes.NoWrap;
                w.text.rectTransform.sizeDelta = new Vector2(60f, 12f);
            }
            w.holder.gameObject.SetActive(false);
            return w;
        }

        /// <summary>Pops a comic word on a starburst at a hit (own words). <paramref name="baked"/> = the red KRA-KOOM burst
        /// (Cinderveil, clashes), otherwise the burst is tinted in <paramref name="tint"/>.</summary>
        void Word(BattleKit k, string text, Vector3 at, Color tint, float size, bool baked)
        {
            ComicWord w = k.words[k.nextWord];
            k.nextWord = (k.nextWord + 1) % k.words.Length;
            if (w == null) return;
            w.qr.sharedMaterial = baked && burstMat ? burstMat : battleBurstMat;
            w.tint = baked ? Color.white : Color.Lerp(tint, Color.white, 0.15f);
            if (w.text)
            {
                w.holder.gameObject.SetActive(true); // (an inactive TMP does not rebuild: the bounds of the last text stayed)
                w.text.text = text;
                float lum = w.tint.r * 0.3f + w.tint.g * 0.59f + w.tint.b * 0.11f;
                w.text.color = baked ? new Color(1f, 0.9f, 0.3f) : lum > 0.62f ? Color.white : new Color(1f, 0.93f, 0.45f); // light text: the ink outline carries it on any burst
                w.text.ForceMeshUpdate();
                w.wordW = Mathf.Max(1f, w.text.textBounds.size.x);
            }
            // pulled toward the camera (15 % of the way), so no fighter ever covers it; sized ~17 % of the screen height wide
            Camera cam = Camera.main;
            Vector3 eye = cam ? cam.transform.position : ListenerPos;
            w.at = Vector3.Lerp(at, eye, 0.15f);
            w.age = 0f;
            w.tilt = Random.Range(-12f, 12f);
            w.width = 0.17f * ScreenH(w.at) * size;
            w.alive = true;
            w.holder.gameObject.SetActive(true);
            BattleWords++;
        }

        IEnumerator BattleFxLoop(BattleKit k)
        {
            Camera cam = null;
            while (k.root)
            {
                if (!cam) cam = Camera.main;
                Vector3 eye = cam ? cam.transform.position : ListenerPos;
                float dt = Time.deltaTime;
                for (int i = 0; i < k.words.Length; i++) AnimateWord(k.words[i], eye, dt);
                AnimateTwinkle(k, eye, dt);
                yield return null;
            }
        }

        void AnimateWord(ComicWord w, Vector3 eye, float dt)
        {
            if (w == null || !w.alive) return;
            w.age += dt;
            const float popIn = 0.18f, hold = 0.8f, popOut = 0.3f;
            if (w.age > popIn + hold + popOut) { w.alive = false; w.holder.gameObject.SetActive(false); return; }
            float s, a = 1f, t = w.age;
            if (t < popIn) s = Mathf.LerpUnclamped(0.2f, 1f, EaseOutBackKaboom(t / popIn));
            else if (t < popIn + hold) s = 1f + 0.05f * Mathf.Sin((t - popIn) * 32f) * (1f - (t - popIn) / hold);
            else { float q = (t - popIn - hold) / popOut; s = 1f + 0.15f * q; a = 1f - q; }
            Vector3 pos = w.at + Vector3.up * (w.width * 0.3f + w.width * 0.12f * Mathf.Min(t, 1.2f));
            Vector3 toEye = (eye - pos).normalized;
            w.holder.SetPositionAndRotation(pos, Quaternion.LookRotation(-toEye, Vector3.up) * Quaternion.Euler(0f, 0f, w.tilt));
            w.quad.localScale = new Vector3(w.width * 1.25f, w.width * 0.8f, 1f) * s;
            w.quad.localPosition = new Vector3(0f, 0f, 0.03f * w.width);
            if (w.text)
            {
                w.text.transform.localScale = Vector3.one * (w.width * 0.88f / w.wordW) * s;
                w.text.alpha = a;
            }
            Color c = w.tint;
            c.a = a;
            w.block.SetColor("_BaseColor", c);
            w.qr.SetPropertyBlock(w.block);
        }

        /// <summary>The classic far-away twinkle: a four-point star pings twice and is gone.</summary>
        void AnimateTwinkle(BattleKit k, Vector3 eye, float dt)
        {
            if (!k.star || !k.star.gameObject.activeSelf) return;
            k.starAge += dt;
            float t = k.starAge;
            const float len = 1.6f;
            if (t > len) { k.star.gameObject.SetActive(false); return; }
            // three pings, the last one fading out
            float s = t < 0.22f ? EaseOutBackKaboom(t / 0.22f) * 1.3f
                : t < 0.42f ? Mathf.Lerp(1.3f, 0.45f, (t - 0.22f) / 0.2f)
                : t < 0.62f ? Mathf.Lerp(0.45f, 1.1f, (t - 0.42f) / 0.2f)
                : t < 0.85f ? Mathf.Lerp(1.1f, 0.4f, (t - 0.62f) / 0.23f)
                : t < 1.05f ? Mathf.Lerp(0.4f, 0.9f, (t - 0.85f) / 0.2f)
                : Mathf.Lerp(0.9f, 0f, (t - 1.05f) / (len - 1.05f));
            k.sparkleTimer -= dt;
            if (k.sparkleTimer <= 0f && t < len - 0.3f)
            {
                // tiny sparkles twinkling round the star
                k.sparkleTimer = 0.09f;
                Flash(k.flashes, k.starAt + Random.insideUnitSphere * (k.starWidth * 0.6f), k.starWidth * Random.Range(0.08f, 0.16f), 0.2f, new Color(1f, 0.97f, 0.75f), 1f);
            }
            Vector3 toEye = (eye - k.starAt).normalized;
            k.star.SetPositionAndRotation(k.starAt, Quaternion.LookRotation(-toEye, Vector3.up) * Quaternion.Euler(0f, 0f, t * 140f));
            k.star.localScale = Vector3.one * (k.starWidth * Mathf.Max(0.001f, s));
            k.starBlock.SetColor("_BaseColor", Color.white);
            k.starR.SetPropertyBlock(k.starBlock);
        }

        // ---------------- textures (painted once per launch) ----------------

        /// <summary>The starburst in light greys (tinted per hero by the property block): ink rims, dotted outer ring, pale core.</summary>
        static Texture2D BattleBurstTexture()
        {
            if (battleBurstTex) return battleBurstTex;
            const int size = 256;
            var tex = NewTex("BattleBurst", size);
            var px = new Color32[size * size];
            Color ink = new(0.13f, 0.1f, 0.24f), outer = new(0.74f, 0.74f, 0.74f), inner = new(1f, 1f, 1f), dots = new(0.88f, 0.88f, 0.88f);
            var rng = new System.Random(61);
            const int spikes = 13;
            var len = new float[spikes];
            for (int i = 0; i < spikes; i++) len[i] = 0.84f + (float)rng.NextDouble() * 0.16f;
            float Star(float a, float valley, float scale, float phase)
            {
                float f = Mathf.Repeat(a / (Mathf.PI * 2f) * spikes + phase, spikes);
                int i = (int)f;
                float k = f - i, tri = 1f - Mathf.Abs(k * 2f - 1f);
                return Mathf.Lerp(valley, len[i], tri) * scale;
            }
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Atan2(v, u), r = Mathf.Sqrt(u * u + v * v);
                float half = size * 0.5f;
                float dOut = (Star(a, 0.6f, 1f, 0f) - r) * half, dIn = (Star(a, 0.44f, 0.74f, 0.5f) - r) * half;
                Color c;
                if (dOut < 4f) c = ink;
                else if (dIn < 0f) { int hx = x % 10 - 5, hy = y % 10 - 5; c = hx * hx + hy * hy < 7 && dIn < -6f ? dots : outer; }
                else if (dIn < 3f) c = ink;
                else c = inner;
                px[y * size + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(Mathf.Clamp01(dOut) * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return battleBurstTex = tex;
        }

        /// <summary>Four-point twinkle star: pale yellow fill, white heart, ink rim (reads against a bright sky).</summary>
        static Texture2D TwinkleTexture()
        {
            if (twinkleTex) return twinkleTex;
            const int size = 128;
            var tex = NewTex("Twinkle", size);
            var px = new Color32[size * size];
            Color ink = new(0.13f, 0.1f, 0.24f), fill = new(1f, 0.93f, 0.55f), heart = new(1f, 1f, 0.95f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / size * 2f - 1f), v = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                // astroid-like star: |u|^p + |v|^p < 1 with p < 1 gives four sharp points
                float f = Mathf.Pow(u, 0.5f) + Mathf.Pow(v, 0.5f);
                float d = (1f - f) * size * 0.25f;            // ~px inside the edge
                float alpha = Mathf.Clamp01(d + 0.5f);
                Color c = d < 2.2f ? ink : (u * u + v * v < 0.02f ? heart : fill);
                px[y * size + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(alpha * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return twinkleTex = tex;
        }
    }
}
