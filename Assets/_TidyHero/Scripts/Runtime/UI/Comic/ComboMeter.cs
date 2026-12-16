using System.Collections;
using System.Collections.Generic;
using TidyHero.Tidy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// The Hero Combo on screen (HeroCombo.cs decides, this only draws), right side of the HUD, under the credits counter:
    /// - Family Chain: a tilted starburst with a huge "x5" that punches on every placement, a hero-colored middle and the
    ///   hero's emblem, the family on a tab, and a tier word (<see cref="Tiers"/>) that changes color, size, rays and lines.
    ///   "+1" coins fly up to the credits counter. The number stands on a plum plate inside the hero-colored ring and the
    ///   words on pale ribbons (readable on every tier, hero and room). Its time is hidden: when it is nearly up the whole meter
    ///   wobbles and its colors cool (<see cref="SetUrgency"/>), then it sags one tier (<see cref="Down"/>). Idle for a few seconds
    ///   it shrinks a little. A combo that ended shows its total, then pops out.
    /// - ROW!: a hero-colored ribbon sweeps in under the meter, five stars fill, "+4 CR".
    /// - TEAM-UP!: the five emblems slam in one by one in hero order over burst rays, then the HUD banner.
    /// Everything is built once; callers only store values and <see cref="Update"/> applies the last one of the frame (F10
    /// fires hundreds). No strings, no layout and no mesh rebuilds per frame: colors go through the canvas renderers, every tier's
    /// burst is its own mesh (the others are culled), and hidden parts are alpha 0, never inactive (that would rebuild them).
    /// Unscaled time, soft swells only: nothing flashes.
    /// </summary>
    public sealed class ComboMeter : MonoBehaviour
    {
        readonly struct Tier
        {
            public readonly int From;
            public readonly string Word;
            public readonly Color Fill, Dots, Ribbon, Rays;
            public readonly float Size, Depth;
            public readonly int Spikes, RaySpikes;

            public Tier(int from, string word, Color fill, Color dots, Color ribbon, Color rays, float size, int spikes, float depth, int raySpikes)
            {
                From = from; Word = word; Fill = fill; Dots = dots; Ribbon = ribbon; Rays = rays; Size = size; Spikes = spikes; Depth = depth; RaySpikes = raySpikes;
            }
        }

        static Color C(float r, float g, float b) => new(r, g, b);
        static readonly Color Orange = C(0.97f, 0.56f, 0.16f), Violet = C(0.52f, 0.3f, 0.72f), Teal = C(0.16f, 0.66f, 0.66f), Cream = C(1f, 0.94f, 0.72f);

        /// <summary>Our own words; bigger, spikier and richer with the chain. Credits don't depend on them.</summary>
        static readonly Tier[] Tiers =
        {
            new(2, "CHAIN!", ComicTheme.Paper, ComicTheme.PaperDot, ComicTheme.BlueLight, Color.clear, 196f, 12, 0.8f, 0),
            new(3, "NEAT!", ComicTheme.Yellow, ComicTheme.YellowDot, C(0.72f, 0.94f, 0.98f), Color.clear, 214f, 14, 0.76f, 0),
            new(5, "DASHING!", Orange, C(0.9f, 0.38f, 0.1f), C(0.68f, 0.95f, 0.82f), Cream, 232f, 16, 0.74f, 14),
            new(10, "HEROIC!", ComicTheme.Red, ComicTheme.RedDot, ComicTheme.YellowLight, ComicTheme.Yellow, 250f, 18, 0.72f, 18),
            new(15, "STELLAR!", Violet, C(0.36f, 0.18f, 0.56f), C(0.9f, 0.82f, 1f), ComicTheme.BlueLight, 264f, 20, 0.7f, 22),
            new(25, "LEGENDARY!", Cream, ComicTheme.Yellow, ComicTheme.Yellow, ComicTheme.Yellow, 280f, 24, 0.7f, 26),
        };

        /// <summary>Index of the tier a chain of this length is in (-1 below 2).</summary>
        public static int TierOf(int count)
        {
            int t = -1;
            for (int i = 0; i < Tiers.Length; i++) if (count >= Tiers[i].From) t = i;
            return t;
        }

        /// <summary>Combo length a tier starts at.</summary>
        public static int TierFrom(int tier) => Tiers[Mathf.Clamp(tier, 0, Tiers.Length - 1)].From;

        public static string TierWord(int tier) => tier >= 0 && tier < Tiers.Length ? Tiers[tier].Word : "";

        /// <summary>This placement opened a new paying tier (NEAT! and up).</summary>
        public static bool IsTierStart(int count)
        {
            int t = TierOf(count);
            return t >= 1 && Tiers[t].From == count;
        }

        enum Mode { Hidden, Chain, Summary, Leaving }

        const float InTime = 0.28f, PunchTime = 0.28f, OutTime = 0.26f, SummaryTime = 1.9f;
        const float IdleAfter = 6f, CompactScale = 0.76f;
        static readonly Vector2 Home = new(-176f, 122f); // from the right edge's middle: under the credits counter, above the carry chip

        HudController hud;
        RectTransform root, body, linesRt, innerRt, numberRt, tabRt, ribbonRt, emblemRt;
        CanvasGroup group, linesGroup;
        readonly ComicShape[] bursts = new ComicShape[Tiers.Length], rays = new ComicShape[Tiers.Length]; // one per tier, meshes built once
        ComicShape inner, plate, tab, ribbon;
        readonly List<CanvasRenderer> lineFills = new();
        TextMeshProUGUI number, tabText, ribbonText;
        RawImage emblem;

        // What the callers asked for (applied once per frame).
        float urgency, urgencyShown, cooled = -1f, downAt = -10f;
        bool urgencyFrozen;

        bool dirty, wantSummary, wantDown, paid;
        int wantCount, sumBonus, sumCount;
        string wantFamily, sumFamily;
        HeroId wantHero, sumHero;

        Mode mode = Mode.Hidden;
        int shownCount, shownTier = -1;
        string shownFamily;
        HeroId shownHero = (HeroId)(-1);
        float modeAt, punchAt = -10f, tierAt = -10f, emblemAt = -10f, lastStep = -10f, compact, punchSide = 1f;

        sealed class Coin { public RectTransform Rt; public CanvasGroup Group; public float At = -10f; }
        readonly Coin[] coins = new Coin[4];
        int nextCoin;

        // ROW! ribbon
        RectTransform rowRoot, rowBurst;
        CanvasGroup rowGroup;
        ComicShape rowRibbon;
        readonly RectTransform[] rowPips = new RectTransform[5];
        TextMeshProUGUI rowTitle, rowGain;
        float rowAt = -10f;
        int rowCount, rowCredits;
        bool rowRun;

        // TEAM-UP! stage
        RectTransform teamRoot, teamBack, teamRays, teamGain;
        CanvasGroup teamGroup, teamBackGroup;
        readonly RectTransform[] teamSlots = new RectTransform[5], teamBursts = new RectTransform[5];
        readonly RawImage[] teamImages = new RawImage[5];
        TextMeshProUGUI teamGainText;
        Coroutine teamCo;

        /// <summary>The emblems are on stage (the HUD keeps its messages off the top of the screen).</summary>
        public bool TeamStageOn { get; private set; }
        /// <summary>Tests: what the meter shows.</summary>
        public string State => $"{mode} x{shownCount} tier {shownTier} compact {compact:0.00}";

        static readonly Color SumGreen = C(0.74f, 0.95f, 0.66f), Plate = C(0.16f, 0.1f, 0.26f), NumberYellow = C(1f, 0.86f, 0.2f), NumberMint = C(0.72f, 0.97f, 0.86f);
        static readonly Color Cool = C(0.56f, 0.66f, 0.95f); // what the meter's colors are multiplied toward when time runs out
        static readonly Dictionary<string, string> Upper = new(), Summaries = new();

        static string SummaryOf(string family)
        {
            if (!Summaries.TryGetValue(family ?? "", out string s)) Summaries[family ?? ""] = s = UpperOf(family) + " TOTAL";
            return s;
        }

        static string UpperOf(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (!Upper.TryGetValue(s, out string u)) Upper[s] = u = s.ToUpperInvariant();
            return u;
        }

        // ------------------------------------------------------------ API (HudController)

        public static ComboMeter Create(HudController hud, RectTransform gameplay, RectTransform stage, int behind)
        {
            var m = hud.gameObject.AddComponent<ComboMeter>();
            m.hud = hud;
            m.Build(gameplay);
            m.BuildRow(gameplay);
            m.BuildTeam(stage, behind);
            return m;
        }

        /// <summary>The chain is now this long (2+ shows; 1 = a new chain began).</summary>
        public void SetChain(int count, string family, HeroId hero, bool paidCredit)
        {
            wantCount = count;
            wantFamily = family;
            wantHero = hero;
            paid |= paidCredit;
            dirty = true;
        }

        /// <summary>0 = plenty of time, 1 = about to step down; called every frame while a combo runs.</summary>
        public void SetUrgency(float value, bool frozen)
        {
            urgency = value;
            urgencyFrozen = frozen;
        }

        /// <summary>One tier down: the number and word change, the meter sags for a moment.</summary>
        public void Down(int count)
        {
            wantCount = count;
            wantDown = true;
            dirty = true;
        }

        /// <summary>A chain closed: its total is shown for a moment (nothing for a short one).</summary>
        public void EndChain(int count, string family, int bonus)
        {
            wantSummary = bonus > 0;
            sumCount = count;
            sumFamily = family;
            sumHero = wantHero;
            sumBonus = bonus;
            wantCount = 0;
            paid = false;
            dirty = true;
        }

        public void Row(HeroId hero, int credits)
        {
            float now = Time.unscaledTime;
            bool again = rowRun && now - rowAt < RowIn + RowHold;
            rowCount = again ? rowCount + 1 : 1;
            rowCredits = again ? rowCredits + credits : credits;
            if (rowCount == 1) rowTitle.text = "ROW!"; else rowTitle.SetText("ROW! x{0}", rowCount);
            rowTitle.rectTransform.sizeDelta = new Vector2(rowCount == 1 ? 160f : 210f, 70f); // two rows: the title takes the stars' place
            rowTitle.rectTransform.anchoredPosition = new Vector2(rowCount == 1 ? 118f : 160f, 3f);
            rowGain.SetText("+{0}", rowCredits);
            rowAt = again ? Mathf.Max(rowAt, now - RowIn - 0.15f) : now; // already in: the hold starts over
            rowRun = true;
            rowGroup.alpha = 1f;
            rowRibbon.canvasRenderer.SetColor(HeroInfo.Color(hero));
            TickRow(now);
        }

        public void TeamUp(string subtitle, int credits)
        {
            if (teamCo != null) return; // one stage at a time
            teamGainText.SetText("+{0} CR", credits);
            teamCo = StartCoroutine(TeamRoutine(subtitle));
        }

        // ------------------------------------------------------------ chain meter

        IEnumerator Start()
        {
            // Paint the emblems ahead, one per frame, so the first TEAM-UP! costs nothing.
            yield return null;
            for (int i = 0; i < HeroEmblems.Order.Length; i++)
            {
                teamImages[i].texture = HeroEmblems.Get(HeroEmblems.Order[i]);
                yield return null;
            }
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (dirty) Apply(now);
            if (mode != Mode.Hidden) Tick(now);
            if (rowRun) TickRow(now);
        }

        void Apply(float now)
        {
            dirty = false;
            if (wantCount >= 2)
            {
                wantSummary = false;
                bool fresh = mode != Mode.Chain;
                if (fresh) Enter(Mode.Chain, now);
                int tier = TierOf(wantCount);
                if (tier != shownTier || fresh) ApplyTier(tier, now, fresh);
                if (wantDown) downAt = now;
                if (wantCount != shownCount || fresh) number.SetText("x{0}", wantCount);
                shownCount = wantCount;
                ShowFamily(wantFamily);
                ShowHero(wantHero, now);
                lastStep = now;
                if (!wantDown) { punchAt = now; punchSide = -punchSide; }
                if (paid) FlyCoin(now);
            }
            else if (wantSummary)
            {
                wantSummary = false;
                Enter(Mode.Summary, now);
                ApplyTier(Mathf.Max(1, TierOf(sumCount)), now, true);
                number.SetText("x{0}", sumCount);
                ShowFamily(SummaryOf(sumFamily));
                ShowHero(sumHero, now);
                ribbon.Fill = SumGreen;
                ribbonText.SetText("+{0} CR", sumBonus);
                urgency = 0f;
                punchAt = tierAt = lastStep = now;
            }
            else if (mode == Mode.Chain) Enter(Mode.Leaving, now); // a short chain: quietly out
            paid = wantDown = false;
        }

        void Enter(Mode m, float now)
        {
            bool onScreen = mode is Mode.Chain or Mode.Summary;
            mode = m;
            modeAt = now;
            if (m == Mode.Leaving) return;
            group.alpha = 1f;
            if (onScreen) modeAt = now - InTime; // no second pop-in
        }

        void ApplyTier(int tier, float now, bool fresh)
        {
            if (fresh || tier > shownTier) tierAt = now;
            shownTier = tier;
            Tier t = Tiers[tier];
            for (int i = 0; i < Tiers.Length; i++)
            {
                bursts[i].canvasRenderer.cull = i != tier;
                if (rays[i]) rays[i].canvasRenderer.cull = i != tier;
            }
            float s = t.Size / 250f;
            numberRt.sizeDelta = new Vector2(138f, 122f) * s;
            number.color = tier == 0 ? NumberMint : NumberYellow;
            tabRt.anchoredPosition = new Vector2(6f, t.Size * 0.43f);
            ribbonRt.anchoredPosition = new Vector2(0f, -t.Size * 0.37f);
            emblemRt.anchoredPosition = new Vector2(-t.Size * 0.43f, t.Size * 0.2f);
            ribbon.Fill = t.Ribbon;
            ribbonText.text = t.Word;
            foreach (CanvasRenderer r in lineFills) r.SetColor(t.RaySpikes > 0 ? t.Rays : t.Fill);
            cooled = -1f;
        }

        void ShowFamily(string family)
        {
            if (family == shownFamily) return;
            shownFamily = family;
            string u = UpperOf(family);
            tabText.text = u;
            float w = Mathf.Min(230f, Mathf.Ceil(tabText.GetPreferredValues(u, 800f, 0f).x));
            tabText.rectTransform.sizeDelta = new Vector2(w + 4f, 34f);
            tabRt.sizeDelta = new Vector2(w + 34f, 38f);
        }

        void ShowHero(HeroId hero, float now)
        {
            if (hero == shownHero) return;
            shownHero = hero;
            cooled = -1f; // tinted in Tick
            emblem.texture = HeroEmblems.Get(hero);
            emblemAt = now;
        }

        static float EaseOut(float k) => 1f - (1f - k) * (1f - k);
        static void Scale(Transform t, float s) => t.localScale = new Vector3(s, s, 1f);

        void Tick(float now)
        {
            float age = now - modeAt, appear = 1f, alpha = 1f, spin = 0f;
            if (mode == Mode.Summary && age > SummaryTime) { Enter(Mode.Leaving, now); age = 0f; }
            if (mode == Mode.Leaving)
            {
                float k = Mathf.Clamp01(age / OutTime);
                appear = Mathf.Max(0f, 1f - UiAnim.EaseInBack(k));
                alpha = 1f - Mathf.Clamp01((k - 0.5f) * 2f);
                spin = -22f * k * k;
                if (k >= 1f)
                {
                    mode = Mode.Hidden;
                    shownTier = -1;
                    shownCount = 0;
                    compact = 0f;
                    foreach (Coin c in coins) { c.At = -10f; c.Group.alpha = 0f; }
                    group.alpha = 0f;
                    return;
                }
            }
            else if (age < InTime) appear = Mathf.LerpUnclamped(0.25f, 1f, UiAnim.EaseOutBack(age / InTime));

            // Idle: a small badge at the edge; every step brings it back.
            float wantCompact = mode == Mode.Chain && now - lastStep > IdleAfter && urgency <= 0f ? 1f : 0f;
            compact = Mathf.MoveTowards(compact, wantCompact, Time.unscaledDeltaTime / (wantCompact > compact ? 0.6f : 0.16f));
            float small = Mathf.SmoothStep(0f, 1f, compact);
            Scale(root, appear * Mathf.Lerp(1f, CompactScale, small));
            float dk = Mathf.Clamp01((now - downAt) / 0.5f), sag = Mathf.Sin(dk * Mathf.PI) * (1f - dk); // a tier down: it sags and comes back
            root.anchoredPosition = Home + new Vector2(64f * small * 0.6f, -26f * sag);
            if (group.alpha != alpha) group.alpha = alpha;

            float p = Mathf.Clamp01((now - punchAt) / PunchTime), back = UiAnim.EaseOutBack(p, 2.6f);
            float tp = Mathf.Clamp01((now - tierAt) / 0.38f), tBack = UiAnim.EaseOutBack(tp);
            Scale(numberRt, Mathf.LerpUnclamped(1.55f, 1f, back));
            float breathe = 1f + 0.012f * Mathf.Sin(now * 2.4f);
            int tier = Mathf.Max(0, shownTier);
            // Nearly out of time: a soft wobble (about 1.3 swings a second), a little smaller, cooler colors. Never a flash.
            urgencyShown = Mathf.MoveTowards(urgencyShown, mode == Mode.Chain ? urgency : 0f, Time.unscaledDeltaTime * 3f);
            float u = Mathf.SmoothStep(0f, 1f, urgencyShown), wobble = urgencyFrozen ? 0f : u * 4.5f * Mathf.Sin(now * 8.2f);
            Scale(body, 1f - 0.07f * u);
            float cool = Mathf.Round(u * 24f) / 24f;
            if (cool != cooled) Tint(tier, cool);
            float b = Mathf.LerpUnclamped(1.13f, 1f, back) * Mathf.LerpUnclamped(0.72f, 1f, tBack) * breathe;
            Scale(bursts[tier].rectTransform, b);
            Scale(innerRt, b * Tiers[tier].Size / 250f);
            body.localRotation = Quaternion.Euler(0f, 0f, -5f + spin + wobble - 9f * sag + punchSide * 8f * (1f - p) * Mathf.Cos(p * 8f));
            if (rays[tier])
            {
                Scale(rays[tier].rectTransform, Mathf.LerpUnclamped(0.5f, 1f, tBack) * Mathf.LerpUnclamped(1.08f, 1f, back));
                rays[tier].rectTransform.localRotation = Quaternion.Euler(0f, 0f, now * 7f % 360f);
            }
            // Action lines fly out with each punch.
            float lp = Mathf.Clamp01((now - punchAt) / 0.42f), la = lp >= 1f ? 0f : Mathf.Clamp01((1f - lp) * 2f);
            if (linesGroup.alpha != la) linesGroup.alpha = la;
            Scale(linesRt, Mathf.Lerp(0.8f, shownTier >= 2 ? 1.16f : 1.08f, EaseOut(lp)) * (Tiers[tier].Size / 250f));

            Scale(ribbonRt, Mathf.LerpUnclamped(0.4f, 1f, UiAnim.EaseOutBack(tp, 2.4f)));
            Scale(emblemRt, Mathf.LerpUnclamped(0.4f, 1f, UiAnim.EaseOutBack(Mathf.Clamp01((now - emblemAt) / 0.24f), 2.6f)));
            TickCoins(now);
        }

        /// <summary>Colors through the canvas renderers only (ink stays ink): burst, rays, ribbon and hero ring.</summary>
        void Tint(int tier, float cool)
        {
            cooled = cool;
            Color k = Color.Lerp(Color.white, Cool, cool);
            bursts[tier].canvasRenderer.SetColor(k);
            if (rays[tier]) rays[tier].canvasRenderer.SetColor(k);
            ribbon.canvasRenderer.SetColor(Color.Lerp(Color.white, Cool, cool * 0.5f));
            inner.canvasRenderer.SetColor(HeroInfo.Color(shownHero) * k);
        }

        void FlyCoin(float now)
        {
            Coin c = coins[nextCoin];
            nextCoin = (nextCoin + 1) % coins.Length;
            c.At = now;
        }

        void TickCoins(float now)
        {
            foreach (Coin c in coins)
            {
                if (c.At < 0f) continue;
                float k = (now - c.At) / 0.85f;
                if (k >= 1f) { c.At = -10f; c.Group.alpha = 0f; continue; }
                // Hops out of the burst, then up to the credits counter.
                float hop = Mathf.Clamp01(k / 0.3f), fly = Mathf.Clamp01((k - 0.3f) / 0.7f);
                c.Rt.anchoredPosition = new Vector2(86f, 20f) + new Vector2(44f, 30f) * EaseOut(hop) + new Vector2(-56f * fly, 230f * fly * fly);
                Scale(c.Rt, hop < 1f ? Mathf.LerpUnclamped(0.4f, 1f, UiAnim.EaseOutBack(hop, 2.6f)) : Mathf.Lerp(1f, 0.6f, fly * fly));
                c.Group.alpha = 1f - Mathf.Clamp01((fly - 0.7f) / 0.3f);
            }
        }

        // ------------------------------------------------------------ ROW!

        const float RowW = 400f, RowH = 76f, RowIn = 0.26f, RowHold = 1.5f, RowOut = 0.22f;
        static readonly Vector2 RowHome = new(-Hud.Margin, -58f);

        void TickRow(float now)
        {
            float age = now - rowAt, off = 0f;
            if (age < RowIn) { float k = 1f - age / RowIn; off = 520f * k * k * k; }
            else if (age > RowIn + RowHold)
            {
                float k = (age - RowIn - RowHold) / RowOut;
                if (k >= 1f) { rowRun = false; rowGroup.alpha = 0f; return; }
                off = 520f * k * k;
            }
            rowRoot.anchoredPosition = RowHome + new Vector2(off, 0f);
            for (int i = 0; i < rowPips.Length; i++)
            {
                float k = Mathf.Clamp01((age - 0.16f - i * 0.055f) / 0.18f);
                Scale(rowPips[i], k <= 0f || rowCount > 1 ? 0f : UiAnim.EaseOutBack(k, 2.8f));
            }
            float g = Mathf.Clamp01((age - 0.4f) / 0.24f);
            Scale(rowBurst, g <= 0f ? 0f : UiAnim.EaseOutBack(g, 2.4f));
        }

        // ------------------------------------------------------------ TEAM-UP!

        const float TeamStep = 0.11f, TeamSlam = 0.17f, TeamHold = 3.1f; // the step is the TeamUp clip's note spacing

        IEnumerator TeamRoutine(string subtitle)
        {
            TeamStageOn = true;
            int bannerSerial = hud.BannerSerial;
            teamGroup.alpha = teamBackGroup.alpha = 1f;
            teamRoot.localScale = teamBack.localScale = Vector3.one;
            Scale(teamGain, 0f);
            for (int i = 0; i < 5; i++)
            {
                teamImages[i].texture = HeroEmblems.Get(HeroEmblems.Order[i]);
                Scale(teamSlots[i], 0f);
                Scale(teamBursts[i], 0f);
            }
            bool banner = false;
            float start = Time.unscaledTime, slams = TeamStep * 4f + TeamSlam;
            while (true)
            {
                float t = Time.unscaledTime - start;
                if (t > slams + 0.1f + TeamHold) break;
                Scale(teamRays, Mathf.LerpUnclamped(0.3f, 1f, UiAnim.EaseOutBack(Mathf.Clamp01(t / slams), 1.4f)));
                teamRays.localRotation = Quaternion.Euler(0f, 0f, t * 4f);
                for (int i = 0; i < 5; i++)
                {
                    float k = (t - i * TeamStep) / TeamSlam;
                    if (k <= 0f) continue;
                    // Comes down big, lands with a small squash, its burst opens behind it.
                    Scale(teamSlots[i], k < 1f ? Mathf.Lerp(2.3f, 1f, k * k) : 1f + 0.12f * Mathf.Exp(-(k - 1f) * 3f) * Mathf.Cos((k - 1f) * 7f));
                    float bk = Mathf.Clamp01((k - 0.8f) / 1.4f);
                    Scale(teamBursts[i], bk <= 0f ? 0f : UiAnim.EaseOutBack(bk, 2.4f));
                    float a = Mathf.Clamp01(k * 3f);
                    if (teamImages[i].canvasRenderer.GetAlpha() != a) teamImages[i].canvasRenderer.SetAlpha(a);
                }
                if (!banner && t > slams + 0.06f)
                {
                    banner = true;
                    // A room / floor banner of the same placement stays.
                    if (hud.BannerSerial == bannerSerial) hud.Banner("TEAM-UP!", subtitle, TeamHold - 0.35f);
                }
                float gk = Mathf.Clamp01((t - slams - 0.4f) / 0.26f);
                Scale(teamGain, gk <= 0f ? 0f : UiAnim.EaseOutBack(gk, 2.4f));
                yield return null;
            }
            for (float t = 0f; t < 0.24f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.24f;
                Scale(teamRoot, Mathf.Max(0f, 1f - UiAnim.EaseInBack(k) * 0.6f));
                teamBack.localScale = teamRoot.localScale;
                teamGroup.alpha = teamBackGroup.alpha = 1f - k * k;
                yield return null;
            }
            teamGroup.alpha = teamBackGroup.alpha = 0f;
            TeamStageOn = false;
            teamCo = null;
        }

        // ------------------------------------------------------------ construction

        static readonly Vector2 Mid = new(0.5f, 0.5f);
        static readonly Vector2[] TierPoly = { new(-1f, -1f), new(1f, -1f), new(0.88f, 0f), new(1f, 1f), new(-1f, 1f), new(-0.88f, 0f) };
        static readonly Vector2[] RowPoly = { new(-1f, -1f), new(1f, -1f), new(1f, 1f), new(-1f, 1f), new(-0.88f, 0f) };
        static readonly Vector2[] LinePoly = { new(-1f, -0.5f), new(-0.8f, -1f), new(1f, 0f), new(-0.8f, 1f), new(-1f, 0.5f) };

        void Build(RectTransform parent)
        {
            root = ComicKit.Rect("ComboMeter", parent, new Vector2(1f, 0.5f), Home, new Vector2(300f, 300f));
            root.gameObject.AddComponent<Canvas>(); // own batch: it animates, the cards don't
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            body = ComicKit.Rect("Body", root, Mid, Vector2.zero, new Vector2(300f, 300f));

            group.alpha = 0f;
            for (int i = 0; i < Tiers.Length; i++)
            {
                Tier t = Tiers[i];
                if (t.RaySpikes == 0) continue;
                rays[i] = ComicKit.Shape("Rays" + i, body, Mid, Vector2.zero, Vector2.one * (t.Size * 1.34f), t.Rays, ComicShapeKind.Burst, ComicTheme.LineSmall, Vector2.zero);
                rays[i].SetBurst(t.RaySpikes, 0.6f, 5 + i, 0.26f);
                rays[i].SetHalftone(ComicKit.Shade(t.Rays, 0.82f), 13f, 0.1f, 0.38f, new Vector2(1f, -1f));
            }

            linesRt = ComicKit.Rect("Lines", body, Mid, Vector2.zero, new Vector2(300f, 300f));
            linesGroup = linesRt.gameObject.AddComponent<CanvasGroup>();
            var rng = new System.Random(8);
            for (int i = 0; i < 12; i++)
            {
                float a = (i + 0.35f * ((float)rng.NextDouble() - 0.5f)) / 12f * 360f, len = 34f + 34f * (float)rng.NextDouble();
                RectTransform pivot = ComicKit.Rect("Dir", linesRt, Mid, Vector2.zero, Vector2.zero);
                pivot.localRotation = Quaternion.Euler(0f, 0f, a);
                ComicShape l = ComicKit.Shape("Line", pivot, Mid, new Vector2(142f + len * 0.5f, 0f), new Vector2(len, 12f), Color.white, ComicShapeKind.Polygon, 2.5f, Vector2.zero);
                l.SetPolygon(LinePoly, new Vector2(-0.4f, 0f));
                lineFills.Add(l.canvasRenderer);
            }

            for (int i = 0; i < Tiers.Length; i++)
            {
                Tier t = Tiers[i];
                bursts[i] = ComicKit.Shape("Burst" + i, body, Mid, Vector2.zero, new Vector2(t.Size * 1.08f, t.Size * 0.96f), t.Fill, ComicShapeKind.Burst, ComicTheme.Line,
                                           new Vector2(7f, -7f));
                bursts[i].SetBurst(t.Spikes, t.Depth, 17 + i * 5, 0.14f);
                bursts[i].SetHalftone(t.Dots, 14f, 0.04f, 0.46f, new Vector2(1f, -1f));
            }
            inner = ComicKit.Shape("Hero", body, Mid, Vector2.zero, new Vector2(186f, 152f), Color.white, ComicShapeKind.Ellipse, ComicTheme.LineSmall, new Vector2(3f, -3f));
            innerRt = inner.rectTransform;
            inner.SetHalftone(C(0.8f, 0.78f, 0.82f), 10f, 0.03f, 0.42f, new Vector2(1f, -1f)); // grey dots: the hero tint multiplies them
            // The number's own plate: dark plum, so it reads the same on every tier, hero and room.
            plate = ComicKit.Shape("Plate", innerRt, Mid, Vector2.zero, new Vector2(160f, 124f), Plate, ComicShapeKind.Ellipse, 3f, Vector2.zero);

            number = ComicKit.Title("Count", body, Mid, new Vector2(0f, 2f), new Vector2(138f, 122f), 108f, NumberYellow);
            number.fontSharedMaterial = NumberMaterial();
            number.enableAutoSizing = true;
            number.fontSizeMin = 40f;
            number.fontSizeMax = 108f;
            number.characterSpacing = 9f; // "25" and "100" stay apart
            numberRt = number.rectTransform;

            emblemRt = ComicKit.Rect("Emblem", body, Mid, new Vector2(-106f, 50f), new Vector2(78f, 78f));
            emblemRt.localRotation = Quaternion.Euler(0f, 0f, 10f);
            emblem = emblemRt.gameObject.AddComponent<RawImage>();
            emblem.raycastTarget = false;

            tab = ComicKit.Shape("Family", body, Mid, new Vector2(6f, 106f), new Vector2(200f, 38f), ComicTheme.White, ComicShapeKind.RoundRect, ComicTheme.LineSmall,
                                 ComicTheme.DropSmall);
            tab.Corner = 5f;
            tabRt = tab.rectTransform;
            tabRt.localRotation = Quaternion.Euler(0f, 0f, 2f);
            tabText = ComicKit.Text("Text", tabRt, Mid, new Vector2(0f, 1f), new Vector2(190f, 34f), 25f, TextAlignmentOptions.Center);
            tabText.textWrappingMode = TextWrappingModes.NoWrap;

            ribbon = ComicKit.Shape("Tier", body, Mid, new Vector2(0f, -92f), new Vector2(232f, 56f), ComicTheme.Blue, ComicShapeKind.Polygon, ComicTheme.LineSmall,
                                    ComicTheme.DropSmall);
            ribbon.SetPolygon(TierPoly);
            ribbonRt = ribbon.rectTransform;
            ribbonRt.localRotation = Quaternion.Euler(0f, 0f, 3f);
            ribbonText = ComicKit.Text("Word", ribbonRt, Mid, new Vector2(0f, 1f), new Vector2(196f, 50f), 40f, TextAlignmentOptions.Center);
            ribbonText.textWrappingMode = TextWrappingModes.NoWrap;

            for (int i = 0; i < coins.Length; i++)
            {
                RectTransform rt = ComicKit.Rect("Coin", root, Mid, Vector2.zero, new Vector2(110f, 44f));
                ComicShape rim = ComicKit.Shape("Rim", rt, Mid, new Vector2(-28f, 0f), new Vector2(34f, 34f), C(0.93f, 0.62f, 0.12f), ComicShapeKind.Ellipse, 3f, new Vector2(2f, -2f));
                ComicKit.Shape("Face", rim.transform, Mid, Vector2.zero, new Vector2(21f, 21f), C(1f, 0.83f, 0.28f), ComicShapeKind.Ellipse, 0f, Vector2.zero);
                TextMeshProUGUI t = ComicKit.Title("Gain", rt, Mid, new Vector2(22f, 0f), new Vector2(60f, 44f), 36f, ComicTheme.Yellow);
                t.text = "+1";
                var g = rt.gameObject.AddComponent<CanvasGroup>();
                g.alpha = 0f;
                coins[i] = new Coin { Rt = rt, Group = g };
            }
        }

        static Material numberMat;

        /// <summary>The kit's title lettering with a thinner, rounder face: open counters, ink outline, small block shadow.</summary>
        static Material NumberMaterial()
        {
            if (numberMat) return numberMat;
            numberMat = new Material(ComicTheme.TitleMaterial) { name = "Combo Number" };
            numberMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.06f);
            numberMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.2f);
            numberMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.5f);
            numberMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.5f);
            numberMat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.2f);
            return numberMat;
        }

        void BuildRow(RectTransform parent)
        {
            rowRoot = ComicKit.Rect("RowRibbon", parent, new Vector2(1f, 0.5f), RowHome, new Vector2(RowW, RowH), new Vector2(1f, 0.5f));
            rowRoot.gameObject.AddComponent<Canvas>();
            rowGroup = rowRoot.gameObject.AddComponent<CanvasGroup>();
            rowGroup.blocksRaycasts = false;
            rowGroup.alpha = 0f;
            RectTransform tilt = ComicKit.Stretch("Tilt", rowRoot);
            tilt.localRotation = Quaternion.Euler(0f, 0f, 2.5f);
            rowRibbon = ComicKit.StretchShape("Ribbon", tilt, Color.white, 0f, ComicShapeKind.Polygon, ComicTheme.Line, new Vector2(6f, -6f));
            rowRibbon.SetPolygon(RowPoly, new Vector2(0.1f, 0f));
            rowRibbon.SetHalftone(C(0.82f, 0.8f, 0.84f), 11f, 0.02f, 0.42f, new Vector2(1f, -0.6f));
            rowTitle = ComicKit.Title("Title", tilt, new Vector2(0f, 0.5f), new Vector2(118f, 3f), new Vector2(160f, 70f), 58f, ComicTheme.White);
            rowTitle.enableAutoSizing = true;
            rowTitle.fontSizeMin = 34f;
            rowTitle.fontSizeMax = 58f;
            for (int i = 0; i < rowPips.Length; i++)
            {
                ComicShape pip = ComicKit.Shape("Pip", tilt, new Vector2(0f, 0.5f), new Vector2(198f + i * 18f, i % 2 == 0 ? 8f : -8f), new Vector2(30f, 30f),
                                                ComicTheme.YellowLight, ComicShapeKind.Burst, 2.5f, Vector2.zero);
                pip.SetBurst(5, 0.5f, 3, 0f);
                rowPips[i] = pip.rectTransform;
            }
            ComicShape gain = ComicKit.Shape("Gain", tilt, new Vector2(1f, 0.5f), new Vector2(-44f, 4f), new Vector2(118f, 104f), ComicTheme.Red, ComicShapeKind.Burst,
                                             ComicTheme.LineSmall, ComicTheme.DropSmall);
            gain.SetBurst(13, 0.74f, 9, 0.12f);
            rowBurst = gain.rectTransform;
            rowGain = ComicKit.Title("Text", rowBurst, Mid, new Vector2(0f, 8f), new Vector2(90f, 50f), 42f, ComicTheme.Yellow);
            ComicKit.Text("Unit", rowBurst, Mid, new Vector2(0f, -20f), new Vector2(80f, 24f), 22f, TextAlignmentOptions.Center, ComicTheme.White).text = "CR";
        }

        void BuildTeam(RectTransform parent, int behind)
        {
            teamRoot = ComicKit.Rect("TeamUpStage", parent, Mid, new Vector2(0f, 400f), new Vector2(860f, 200f));
            teamRoot.gameObject.AddComponent<Canvas>();
            teamGroup = teamRoot.gameObject.AddComponent<CanvasGroup>();
            teamGroup.blocksRaycasts = false;
            teamGroup.interactable = false;
            // Wide rays: a round burst turning inside a flattened holder.
            teamBack = ComicKit.Rect("TeamUpRays", parent, Mid, new Vector2(0f, 394f), new Vector2(10f, 10f));
            teamBack.gameObject.AddComponent<Canvas>();
            teamBackGroup = teamBack.gameObject.AddComponent<CanvasGroup>();
            teamBackGroup.blocksRaycasts = false;
            teamBack.SetSiblingIndex(behind); // under the banner: they must not cover its title
            RectTransform flat = ComicKit.Rect("Flat", teamBack, Mid, Vector2.zero, new Vector2(10f, 10f));
            flat.localScale = new Vector3(1f, 0.3f, 1f);
            ComicShape r = ComicKit.Shape("Rays", flat, Mid, Vector2.zero, new Vector2(960f, 960f), Cream, ComicShapeKind.Burst, 0f, Vector2.zero);
            r.SetBurst(34, 0.55f, 12, 0.2f);
            teamRays = r.rectTransform;
            for (int i = 0; i < 5; i++)
            {
                int d = Mathf.Abs(i - 2);
                var pos = new Vector2((i - 2) * 148f, d == 0 ? 20f : d == 1 ? 10f : -10f);
                Color hero = HeroInfo.Color(HeroEmblems.Order[i]);
                ComicShape b = ComicKit.Shape("Burst", teamRoot, Mid, pos, new Vector2(170f, 160f), Color.Lerp(hero, Color.white, 0.45f), ComicShapeKind.Burst,
                                              ComicTheme.LineSmall, ComicTheme.DropSmall);
                b.SetBurst(13, 0.7f, 30 + i, 0.14f);
                b.SetHalftone(hero, 10f, 0.02f, 0.4f, new Vector2(1f, -1f));
                teamBursts[i] = b.rectTransform;
            }
            for (int i = 0; i < 5; i++)
            {
                RectTransform s = ComicKit.Rect("Emblem", teamRoot, Mid, teamBursts[i].anchoredPosition, new Vector2(122f, 122f));
                s.localRotation = Quaternion.Euler(0f, 0f, (2 - i) * 4f);
                var img = s.gameObject.AddComponent<RawImage>();
                img.raycastTarget = false;
                teamSlots[i] = s;
                teamImages[i] = img;
            }
            ComicShape gain = ComicKit.Shape("Gain", teamRoot, Mid, new Vector2(404f, -196f), new Vector2(180f, 140f), ComicTheme.Red, ComicShapeKind.Burst,
                                             ComicTheme.LineSmall, ComicTheme.DropSmall);
            gain.SetBurst(15, 0.76f, 6, 0.12f);
            teamGain = gain.rectTransform;
            teamGain.localRotation = Quaternion.Euler(0f, 0f, 7f);
            teamGainText = ComicKit.Title("Text", teamGain, Mid, new Vector2(0f, 2f), new Vector2(150f, 60f), 42f, ComicTheme.Yellow);
            teamGroup.alpha = teamBackGroup.alpha = 0f;
        }
    }
}
