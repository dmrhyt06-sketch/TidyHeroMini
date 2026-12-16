using UnityEngine;

namespace TidyHero.Upgrades
{
    /// <summary>
    /// Saves store these names (never the number), so never rename one. Removed powers are refunded by
    /// <c>SaveSlots.RefundRetiredUpgrades</c>; don't reuse their names (TidalWave, FlameDash). <c>Freckles</c> is retired
    /// as an upgrade too (the dog is a free companion now; no def, so never pass it to <see cref="UpgradeCatalog.Get"/>), and
    /// <c>Telekinesis</c> (replaced by the teaser powers; refunded like the others). New ids only at the end.
    /// </summary>
    public enum UpgradeId { Strength, Speed, Vision, Telekinesis, VineLasso, Lightning, HeroPortal, Freckles, BubbleLift, HeroDouble, SortingCyclone, TimeOut }

    /// <summary>One upgrade: name, tagline, card color + icon and per-level effect text + price. The shop builds one card per def.</summary>
    public sealed class UpgradeDef
    {
        public UpgradeId Id;
        public string Name, Tagline;
        public Color Color;
        /// <summary>Draws the card icon into a ~120 px area centered on the given rect (see <see cref="UpgradeIcons"/>); null = a generic star.</summary>
        public System.Action<RectTransform, Color> Icon;
        /// <summary>Effect of each level (index 0 = level 1). Rich text: key values in &lt;b&gt;.</summary>
        public string[] LevelText;
        public int[] Costs;
        /// <summary>Activated power: its key as shown on the card and the HUD power bar (null = passive).</summary>
        public string Key;
        /// <summary>
        /// Optional gate: the card stays locked ("Unlocks at 60% tidied", can't be bought) until the player's best
        /// tidied share of the floor reaches this percent (<see cref="HeroProgress.BestTidiedPercent"/>). 0 = always open.
        /// </summary>
        public float UnlockAtTidiedPercent;
        /// <summary>
        /// Full game only: hidden in the demo (<see cref="UpgradeCatalog.IsDemo"/>). No card, no power bar badge, its key
        /// (if any) does nothing, its effect stays at level 0, <see cref="HeroProgress.Level"/> reads 0 and old bought levels are refunded once
        /// (<c>SaveSlots.RefundHiddenUpgrades</c>). Code, id and numbers stay for the full version.
        /// </summary>
        public bool FullVersionOnly;
        /// <summary>
        /// Card only, the effect isn't made yet: never sold in ANY build (also with <c>TIDYHERO_FULL</c>). Shown as a locked
        /// teaser card ("FULL GAME" in the demo, "COMING SOON" in the full build) like a <see cref="FullVersionOnly"/> power in
        /// the demo; level 0 everywhere. Drop the flag once its effect exists (and add the effect in UpgradeSystem / HeroPowers).
        /// </summary>
        public bool Teaser;

        public int MaxLevel => Costs.Length;
        /// <summary>Price of <paramref name="level"/> (1-based).</summary>
        public int Cost(int level) => Costs[Mathf.Clamp(level - 1, 0, Costs.Length - 1)];
    }

    /// <summary>
    /// The super-power upgrades and the economy. Adding a power: a new <see cref="UpgradeId"/>, a def below (the shop shows
    /// one card per def, 4 per page, extra pages get arrows), an icon in <see cref="UpgradeIcons"/>, its effect in UpgradeSystem.
    /// Balance (see Docs/UPGRADES.md; round 34 pacing model): the four powers sold in the demo (Strength, Speed, Vision,
    /// Vine Lasso) cost 12,470 (round 36: Lv 2 ~x1.6, Lv 3 ~x1.9) and are all maxed at ~50 % tidied, so the second half of
    /// the floor still has a purchase to work towards; the
    /// full game adds Lightning Delivery (3,700, <see cref="UpgradeDef.FullVersionOnly"/>) = 16,170, and the four planned
    /// <see cref="UpgradeDef.Teaser"/> powers (17,150) = 33,320 in all. Rule: by 80 % of the floor tidied (2,024 of 2,530
    /// items, racks filled one by one, Freckles' cheap deliveries counted) the player has earned every power, teasers
    /// included (~35,000 at 80 %); a whole floor pays 44,200 (+ Hero Combo). Raise rewards here (not prices) if a power is added.
    /// Shop: <see cref="ShopCards"/> = the sold powers, then the locked teaser cards (<see cref="IsTeaserCard"/>).
    /// </summary>
    public static class UpgradeCatalog
    {
        /// <summary>
        /// Demo build: <see cref="UpgradeDef.FullVersionOnly"/> powers (Lightning Delivery Q) can't be bought or used; they
        /// show as locked "FULL GAME" teaser cards. The full version: add the scripting define <c>TIDYHERO_FULL</c> (Player
        /// Settings) and they are sold again. <see cref="UpgradeDef.Teaser"/> powers stay locked in both.
        /// </summary>
#if TIDYHERO_FULL
        public static readonly bool IsDemo = false;
#else
        public static readonly bool IsDemo = true;
#endif

        // ---- Earning ----
        // Round 34 (owner: "more money, more useful powers" instead of cutting content): x1.5-1.7 of round 33's 6 / 12 / 100 / 800.
        // Course build: 250 fixture items instead of 2,500, so every reward is x10 (same pacing, a tenth of the items).
        public const int PerFixtureItem = 100;  // 250 fixture items = 25,000
        public const int PerExactItem = 60;     // 30 suit pieces = 1,800
        public const int PerSetComplete = 1500; // 10 sets = 15,000
        public const int PerRoomComplete = 3600; // 1 room = 3,600
        // Hero Combo (HeroCombo.cs, Docs/UPGRADES.md): extra on top, never instead of the above.
        public const int PerRowComplete = 60;   // 50 rows (10 racks x 5 variant groups) = 3,000
        public const int PerTeamUp = 300;       // 10 team-ups (2 families x 5 variants) = 3,000
        public const int PerChainItem = 10;     // Combo: each placement while the combo is x5 or longer
        public const int ChainBonusFrom = 5;
        /// <summary>Chain length that earns the bigger word (no extra credits).</summary>
        public const int ChainSuperFrom = 10;
        // Combo time (HeroCombo.cs; why these: Docs/COMBO_RESEARCH.md). Hidden; gameplay seconds, frozen in menus. Per tier
        // (ComboMeter.Tiers: CHAIN! NEAT! DASHING! HEROIC! STELLAR! LEGENDARY!): the longer the combo, the faster it runs out.
        /// <summary>Seconds after a placement before the time starts to run (45 / 35 / 22 / 15 / 11 / 8 s with the drain).</summary>
        public static readonly float[] ComboGrace = { 5f, 5f, 4f, 3f, 2f, 1.5f };
        /// <summary>Seconds from full to empty.</summary>
        public static readonly float[] ComboDrain = { 40f, 30f, 18f, 12f, 9f, 6.5f };
        /// <summary>Drain speed with something in the hands: no stalling from HEROIC! up.</summary>
        public static readonly float[] ComboHeldRate = { 0.6f, 0.75f, 0.9f, 1f, 1f, 1f };
        /// <summary>Another family costs this much of the time, but never leaves less than the floor; a suit piece tops it up to the floor too.</summary>
        public const float ComboSwitchCost = 0.25f, ComboSwitchFloor = 0.4f;
        /// <summary>When the time is up the combo steps down one tier and comes back this full.</summary>
        public const float ComboStepRefill = 0.5f;
        /// <summary>A ROW! or TEAM-UP! gives extra seconds of grace.</summary>
        public const float ComboRowGrace = 2f;

        // ---- Effects per level (index = level, 0 = not bought) ----
        /// <summary>Super Strength. 10 is the ceiling: the hands draw the active item + 9 pile points (PlayerInteractor).</summary>
        public static readonly int[] CarryCapacity = { 1, 5, 8, 10 };
        public static readonly float[] SpeedMultiplier = { 1f, 1.12f, 1.25f, 1.4f }; // Lv 3: walk 4.5, sprint 7.3 m/s
        public static readonly float[] GrabReach = { 3f, 4.5f, 6f, 7.5f };
        /// <summary>Extra look-to-place distance on top of the base 4.5 m.</summary>
        public static readonly float[] PlaceReachBonus = { 0f, 1.5f, 3f, 4.5f };

        // ---- Hero powers (activated, Upgrades/Powers/HeroPowers*.cs). Index = level, 0 = not bought ----
        /// <summary>
        /// Vine Lasso (F): range from the eye, items pulled per use, cooldown. Lv 3's 9 fills Super Strength's 10 hands in one
        /// pull (1 held + 9); the look-alikes thin out late, so the range grows too (the late-game "find the last ones" helper).
        /// </summary>
        public static readonly float[] VineRange = { 0f, 9f, 11f, 14f };
        public static readonly int[] VineCount = { 0, 4, 6, 9 };
        public static readonly float[] VineCooldown = { 0f, 5f, 4f, 3f };
        /// <summary>Lightning Delivery (Q): range to the free slot (0 = anywhere on the floor), cooldown.</summary>
        public static readonly float[] LightningRange = { 0f, 8f, 15f, 0f };
        public static readonly float[] LightningCooldown = { 0f, 8f, 6f, 4f };
        /// <summary>
        /// Super Vision (X): seconds of X-ray, recharge (counted from when it ends). Only the glow of the spot shows the way (no trail, no meters).
        /// Slower than the other recharges (3-8 s) on purpose: one X-ray finds a whole Strength pile's racks and lasts
        /// long enough to start walking (owner: an always-on finder was too easy). Round 34: about one X-ray per trip at Lv 2-3.
        /// </summary>
        public static readonly float[] VisionDuration = { 0f, 8f, 10f, 12f };
        public static readonly float[] VisionCooldown = { 0f, 30f, 22f, 15f };
        // ---- Freckles: the companion dog, with the player from the first shift (no longer sold; one fixed helper level,
        // the middle of the old Lv 1-3). Round 34 (owner): a real helper at ~5 items a minute MEASURED (bed rests included), ~25 % of the floor. ----
        /// <summary>Trot speed (m/s), MOST items per trip (one in the mouth, up to three on his back; each trip picks 1-4 at random,
        /// equal odds, owner round 35), rest between trips (s).</summary>
        public const float DogSpeed = 2.9f;
        public const int DogCarry = 4;
        public const float DogRest = 1.2f;
        /// <summary>Average work rate the pacing bank (FrecklesDog.Break.cs) aims for; bed rests come on top (see DogEnergyMax).</summary>
        public const float DogItemsPerMinute = 7f;
        /// <summary>He takes a break after 1..this many trips.</summary>
        public const int DogTripsBeforeBreak = 2;
        public const float DogBreakMin = 15f, DogBreakMax = 45f, DogBreakVisitChance = 0.45f;
        public const float DogRunSpeed = 4.3f;
        /// <summary>Petting him: work-speed multiplier, how long it lasts, cooldown of the boost.</summary>
        public const float DogPetBoost = 1.35f, DogPetBoostSeconds = 18f, DogPetCooldown = 30f;
        /// <summary>A tap on T: he follows the player this long, then goes back to what he was doing (work, his break, or staying).</summary>
        public const float DogFollowSeconds = 10f;
        /// <summary>Items he puts away pay this many credits (player: 10 / 20). Set and room bonuses are unchanged.</summary>
        public const int DogPerFixtureItem = 2, DogPerExactItem = 4;
        /// <summary>
        /// Energy (FrecklesDog.Energy.cs): every item he puts away, every fetch and every eye-beam burst costs 1. At 0 he
        /// walks to his bed in the reception and sleeps until full (empty -> full in <see cref="DogBedSleepSeconds"/>);
        /// only his bed refills him. Demo values (no Freckles upgrades in the demo; the full game's upgrades raise the
        /// energy and shorten the sleep from here): 24 = 6 trips of 4, 45 s asleep. Round 33's 9 / 70 s / 2 per trip /
        /// 1.5 a minute measured 1.8 items/min with the bed rests; round 34's numbers: Docs/UPGRADES.md.
        /// A Hero Combo TEAM-UP! gives him <see cref="DogTeamUpEnergy"/>.
        /// </summary>
        public const int DogEnergyMax = 24;
        public const float DogBedSleepSeconds = 45f;
        public const int DogTeamUpEnergy = 3;

        static readonly UpgradeDef[] defs =
        {
            new()
            {
                Id = UpgradeId.Strength, Name = "SUPER STRENGTH", Tagline = "Carry more in one trip",
                Color = new Color(0.91f, 0.282f, 0.31f), Icon = UpgradeIcons.Strength,
                LevelText = new[] { "Carry <b>5</b> items", "Carry <b>8</b> items", "Carry <b>10</b> items" },
                Costs = new[] { 150, 1000, 2900 },
            },
            new()
            {
                Id = UpgradeId.Speed, Name = "SUPER SPEED", Tagline = "Quicker on your feet",
                Color = new Color(1f, 0.757f, 0.196f), Icon = UpgradeIcons.Speed,
                LevelText = new[] { "Move <b>+12%</b> faster", "Move <b>+25%</b> faster", "Move <b>+40%</b> faster" },
                Costs = new[] { 120, 650, 1750 },
            },
            new()
            {
                Id = UpgradeId.Vision, Name = "SUPER VISION", Tagline = "X-ray: its spot through walls",
                Color = new Color(0.227f, 0.557f, 0.902f), Icon = UpgradeIcons.Vision, Key = "X",
                LevelText = new[] { "<nobr><b>8 s</b></nobr> X-ray, recharge <nobr><b>30 s</b></nobr>", "<nobr><b>10 s</b></nobr> X-ray, recharge <nobr><b>22 s</b></nobr>", "<nobr><b>12 s</b></nobr> X-ray, recharge <nobr><b>15 s</b></nobr>" },
                Costs = new[] { 100, 600, 1550 },
            },
            // Telekinesis (grab / place from afar, 300 / 900 / 1,900) was here: replaced by the teaser powers below (owner).
            // Its id and code stay (level 0 = grab 3 m, look-to-place 4.5 m); bought levels are refunded by SaveSlots.RefundRetiredUpgrades.
            // ---- Hero powers: in the hero's color (HeroInfo.Color) ----
            new()
            {
                Id = UpgradeId.VineLasso, Name = "VINE LASSO", Tagline = "Grove's vines fetch look-alikes",
                Color = new Color(0.271f, 0.678f, 0.325f), Icon = UpgradeIcons.VineLasso, Key = "F",
                LevelText = new[] { "Pull <b>4</b> within <nobr><b>9 m</b></nobr>", "Pull <b>6</b> within <nobr><b>11 m</b></nobr>", "Pull <b>9</b> within <nobr><b>14 m</b></nobr>" },
                Costs = new[] { 200, 950, 2500 },
            },
            new()
            {
                Id = UpgradeId.Lightning, Name = "LIGHTNING DELIVERY", Tagline = "Spark zaps it to its spot",
                Color = new Color(0.941f, 0.776f, 0.243f), Icon = UpgradeIcons.Lightning, Key = "Q",
                LevelText = new[] { "Zap within <nobr><b>8 m</b></nobr>", "Zap within <nobr><b>15 m</b></nobr>", "Zap <b>anywhere</b>" },
                Costs = new[] { 400, 1100, 2200 },
                FullVersionOnly = true, // owner: out of the demo (a locked teaser card there), sold in the full game
            },
            // ---- Teasers (owner: "show the full game's powers locked in the demo"): cards only, no effect yet, never sold
            // (UpgradeDef.Teaser). Planned prices = the full-game ladder (Docs/UPGRADES.md); shown nowhere in the demo.
            new()
            {
                Id = UpgradeId.BubbleLift, Name = "BUBBLE LIFT", Tagline = "Look-alikes float up in bubbles",
                Color = new Color(0.239f, 0.502f, 0.8f), Icon = UpgradeIcons.BubbleLift,
                LevelText = new[] { "Lift within <nobr><b>6 m</b></nobr>, <nobr><b>8 s</b></nobr>", "Lift within <nobr><b>10 m</b></nobr>, <nobr><b>10 s</b></nobr>", "Lift the <b>room</b>, <nobr><b>12 s</b></nobr>" },
                Costs = new[] { 400, 1100, 2200 },
                FullVersionOnly = true, Teaser = true,
            },
            new()
            {
                Id = UpgradeId.HeroDouble, Name = "HERO DOUBLE", Tagline = "Your hologram tidies with you",
                Color = new Color(0.494f, 0.247f, 0.62f), Icon = UpgradeIcons.HeroDouble,
                LevelText = new[] { "Helps for <nobr><b>12 s</b></nobr>", "Helps for <nobr><b>16 s</b></nobr>", "Helps for <nobr><b>20 s</b></nobr>" },
                Costs = new[] { 600, 1500, 3000 },
                FullVersionOnly = true, Teaser = true,
            },
            new()
            {
                Id = UpgradeId.SortingCyclone, Name = "SORTING CYCLONE", Tagline = "Whirls the heap into neat piles",
                Color = new Color(0.157f, 0.639f, 0.596f), Icon = UpgradeIcons.SortingCyclone,
                LevelText = new[] { "Sweeps a <nobr><b>2 m</b></nobr> circle", "Sweeps a <nobr><b>3 m</b></nobr> circle", "Sweeps a <nobr><b>4.5 m</b></nobr> circle" },
                Costs = new[] { 500, 1300, 2500 },
                FullVersionOnly = true, Teaser = true,
            },
            new()
            {
                Id = UpgradeId.TimeOut, Name = "TIME OUT", Tagline = "Everything slows down but you",
                Color = new Color(0.949f, 0.663f, 0.231f), Icon = UpgradeIcons.TimeOut,
                LevelText = new[] { "Slow-mo for <nobr><b>4 s</b></nobr>", "Slow-mo for <nobr><b>6 s</b></nobr>", "Slow-mo for <nobr><b>8 s</b></nobr>" },
                Costs = new[] { 450, 1200, 2400 },
                FullVersionOnly = true, Teaser = true,
            },
            // No longer sold, their ids stay in the enum, old levels are refunded (SaveSlots): Freckles (a companion from the
            // start), the Hero Portal (removed) and Telekinesis (replaced by the teasers).
        };

        static UpgradeDef[] available, shopCards;

        /// <summary>The powers this build sells (F9 rows, "new power ready" hint, unlock checks). Never the locked teasers.</summary>
        public static UpgradeDef[] All => available ??= System.Array.FindAll(defs, d => IsAvailable(d));

        /// <summary>
        /// The shop's cards in order: every sold power, then every locked one (<see cref="IsTeaserCard"/>: demo = Lightning
        /// Delivery + the four teasers, full build = the four teasers). Four per page.
        /// </summary>
        public static UpgradeDef[] ShopCards
        {
            get
            {
                if (shopCards != null) return shopCards;
                var list = new System.Collections.Generic.List<UpgradeDef>(All);
                foreach (UpgradeDef d in defs) if (IsTeaserCard(d)) list.Add(d);
                return shopCards = list.ToArray();
            }
        }

        /// <summary>Every def, hidden ones included (refunds of hidden powers).</summary>
        public static UpgradeDef[] AllDefs => defs;

        static bool IsAvailable(UpgradeDef d) => !d.Teaser && !(IsDemo && d.FullVersionOnly);

        /// <summary>A locked teaser card in this build's shop: shown, never bought (padlock, "FULL GAME" / "COMING SOON").</summary>
        public static bool IsTeaserCard(UpgradeDef d) => !IsAvailable(d);

        /// <summary>False for a power not sold in this build (demo: Lightning; every build: the teasers) and for ids without a def (retired ones).</summary>
        public static bool IsAvailable(UpgradeId id)
        {
            for (int i = 0; i < defs.Length; i++) if (defs[i].Id == id) return IsAvailable(defs[i]);
            return false;
        }

        /// <summary>The def of an id (by id, not by array position: the shop order may differ from the enum).</summary>
        public static UpgradeDef Get(UpgradeId id)
        {
            for (int i = 0; i < defs.Length; i++) if (defs[i].Id == id) return defs[i];
            throw new System.ArgumentOutOfRangeException(nameof(id), id, "No catalog entry");
        }
    }
}
