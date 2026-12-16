using System;
using System.Collections.Generic;
using TidyHero.Audio;
using TidyHero.Player;
using TidyHero.Tidy;
using TidyHero.UI;
using TidyHero.Upgrades.Dog;
using UnityEngine;

namespace TidyHero.Upgrades
{
    /// <summary>
    /// Hero Combo: rewards for finishing groups, never for speed (cozy, like a library's series or a museum's skeleton).
    /// Every bonus is paid the moment it happens and is never taken back.
    /// - ROW!: a variant group (one row of 5 same-size items) on a rack is full. +<see cref="UpgradeCatalog.PerRowComplete"/>.
    /// - TEAM-UP!: that variant's row is full on all five hero racks of its family: a status-LED wave runs along the
    ///   run in hero order, a five-note chime, a banner and Freckles cheers. +<see cref="UpgradeCatalog.PerTeamUp"/>.
    /// - Combo: every placement of the player counts one up; from the 5th on each pays +<see cref="UpgradeCatalog.PerChainItem"/>.
    ///   Its time is hidden and shorter on every tier (<see cref="UpgradeCatalog.ComboDrain"/>; frozen in menus); a placement
    ///   refills it: full for the same family, another family costs a part. Used up, the combo steps down one tier; from the
    ///   lowest tiers it ends with its total. The meter wobbles and cools in the last quarter.
    /// - Family Chain: the run of one family inside it (<see cref="ChainClosed"/> when it ends). Freckles' placements neither feed
    ///   nor hurt any of this; a suit piece only tops the bar up.
    /// Rows and Team-Ups count whoever placed the last item (Freckles too). Save restores raise no events, so nothing is
    /// paid twice; a row filled by a restore still counts toward a later Team-Up. The combo itself is not saved. Added by
    /// <see cref="UpgradeSystem"/>, which calls <see cref="OnPlaced"/> after paying the item itself.
    /// </summary>
    public class HeroCombo : MonoBehaviour
    {
        /// <summary>Hooks for Steam / tests: (fixture, group), (family, variant), (family, chain length) when it closes.</summary>
        public static event Action<DisplayFixture, int> RowCompleted;
        public static event Action<string, int> TeamUp;
        public static event Action<string, int> ChainClosed;

        /// <summary>Frame of the last Team-Up: the set banner of the same placement steps aside for it.</summary>
        public static int TeamUpFrame { get; private set; } = -1;

        public static HeroCombo Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            RowCompleted = null; TeamUp = null; ChainClosed = null;
            TeamUpFrame = -1;
            Instance = null;
        }

        // Counters (tests, report).
        public int Rows { get; private set; }
        public int TeamUps { get; private set; }
        public int Chain => chain;
        public string ChainFamily => chainFamily;
        public int BestChain { get; private set; }
        /// <summary>Combo length, its longest, how full its time is, whether it stands still right now, steps down so far.</summary>
        public int Combo => combo;
        public int BestCombo { get; private set; }
        public float Bar => bar;
        public float Grace => grace;
        public bool Frozen { get; private set; }
        public int StepDowns { get; private set; }

        /// <summary>Hero order along a run (BlockoutBuilder.Run places Ember, Tide, Grove, Spark, Team).</summary>
        static readonly HeroId[] RunOrder = { HeroId.Ember, HeroId.Tide, HeroId.Grove, HeroId.Spark, HeroId.Team };
        const float WaveStep = 0.13f;

        HudController hud;
        FirstPersonController player;
        PlayerInteractor interactor;
        TidyProgressTracker tracker;
        AudioSource sfx, blip;
        AudioClip rowClip, teamClip, blipClip, tierClip, downClip;
        string chainFamily;
        string chainName;
        int chain;
        int combo, comboPeak, comboBonus;
        float bar, grace;
        Vector2Int rowFx = new(-1, 0), teamFx = new(-1, 0), chainFx = new(-1, 0), blipFx = new(-1, 0);
        float lastBannerTime = -100f;
        readonly List<DisplayFixture> family = new();

        public void Init(HudController hudController, FirstPersonController controller, PlayerInteractor hands, TidyProgressTracker progress)
        {
            hud = hudController;
            player = controller;
            interactor = hands;
            tracker = progress;
            if (tracker) tracker.AllCompleted += EndCombo;
        }

        void Awake()
        {
            Instance = this;
            sfx = gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(sfx, TidyHero.Audio.GameAudio.Bus.Sfx);
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            rowClip = ProceduralAudio.RowChime();
            teamClip = ProceduralAudio.TeamUp();
            tierClip = ProceduralAudio.ComboTier();
            downClip = ProceduralAudio.ComboDown();
            blipClip = ProceduralAudio.ComboBlip();
            blip = gameObject.AddComponent<AudioSource>(); // its own source: the pitch climbs with the chain
            TidyHero.Audio.GameAudio.Route(blip, TidyHero.Audio.GameAudio.Bus.Sfx);
            blip.playOnAwake = false;
            blip.spatialBlend = 0f;
        }

        void OnDestroy()
        {
            if (tracker) tracker.AllCompleted -= EndCombo;
            if (Instance == this) Instance = null;
        }

        /// <summary>An item finished snapping in (after its own credits were paid).</summary>
        public void OnPlaced(TidySpot spot, TidyItem item, bool byDog)
        {
            DisplayFixture fixture = spot.Fixture;
            if (!fixture || !item || !item.Definition)
            {
                // Suit pieces: not part of the combo, but nobody loses it for hanging up a suit.
                if (!byDog && combo > 0) bar = Mathf.Max(bar, UpgradeCatalog.ComboSwitchFloor);
                return;
            }

            bool row = CheckRow(fixture, spot.Index, item, out bool teamUp);
            if (!byDog) StepCombo(fixture, spot, row);
        }

        // ---------------- ROW! / TEAM-UP! ----------------

        bool CheckRow(DisplayFixture fixture, int index, TidyItem item, out bool teamUp)
        {
            teamUp = false;
            int group = fixture.SlotGroup(index);
            if (group < 0 || !fixture.IsGroupFull(group)) return false;

            Rows++;
            HeroProgress.Earn(UpgradeCatalog.PerRowComplete);
            RowCompleted?.Invoke(fixture, group);

            int variant = fixture.VariantOfGroup(group);
            teamUp = variant >= 0 && RunFull(fixture.Family, variant);
            // F10 fills hundreds of rows in one frame: effects for the first few only (each kind its own budget).
            if (teamUp)
            {
                TeamUps++;
                TeamUpFrame = Time.frameCount;
                HeroProgress.Earn(UpgradeCatalog.PerTeamUp);
                TeamUp?.Invoke(fixture.Family, variant);
                if (FrecklesDog.Instance) FrecklesDog.Instance.Treat(UpgradeCatalog.DogTeamUpEnergy); // a boost for the helper
                if (Budget(ref teamFx, 1)) PlayTeamUp(fixture, item);
            }
            else if (Budget(ref rowFx, 2)) PlayRow(fixture, group);
            return true;
        }

        /// <summary>That variant's row is full on every hero rack of the family (the fixtures of one run).</summary>
        bool RunFull(string familyId, int variant)
        {
            family.Clear();
            foreach (DisplayFixture f in DisplayFixture.All)
                if (f && f.Family == familyId) family.Add(f);
            if (family.Count < 2) return false;
            foreach (DisplayFixture f in family)
                if (!f.IsGroupFull(f.GroupOfVariant(variant))) return false;
            return true;
        }

        void PlayRow(DisplayFixture fixture, int group)
        {
            sfx.volume = GameAudio.Effects;
            sfx.PlayOneShot(rowClip, 0.7f);
            fixture.FlashStatus(0f, 0.8f);
            if (!hud) return;
            hud.ComicPop(RowCenter(fixture, group), "ROW!", ComicPopFx.StylePop, 0.45f);
            hud.ShowRow(fixture.Owner, UpgradeCatalog.PerRowComplete);
        }

        void PlayTeamUp(DisplayFixture fixture, TidyItem item)
        {
            sfx.volume = GameAudio.Effects;
            sfx.PlayOneShot(teamClip, 0.85f);
            GameMusic.Duck(2f);
            // The wave: each hero's rack blinks in run order, starting from the end nearest the rack just finished.
            int start = Array.IndexOf(RunOrder, fixture.Owner);
            bool backwards = start > RunOrder.Length / 2;
            for (int i = 0; i < RunOrder.Length; i++)
            {
                HeroId hero = RunOrder[backwards ? RunOrder.Length - 1 - i : i];
                foreach (DisplayFixture f in family)
                    if (f.Owner == hero) f.FlashStatus(i * WaveStep, 1.2f);
            }
            if (hud)
            {
                hud.ComicPop(fixture.AreaCenter, "TEAM-UP!", ComicPopFx.StyleSunset, 0.6f);
                // One banner at a time: F10 or two racks in a row must not stack them.
                if (Time.unscaledTime - lastBannerTime > 3f)
                {
                    lastBannerTime = Time.unscaledTime;
                    hud.ShowTeamUp($"{item.Definition.displayName} on all five hero racks", UpgradeCatalog.PerTeamUp); // emblems, then the banner
                }
            }
            if (FrecklesDog.Instance) FrecklesDog.Instance.QueueCheer();
        }

        Vector3 RowCenter(DisplayFixture fixture, int group)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            for (int i = 0; i < fixture.SlotCount; i++)
                if (fixture.SlotGroup(i) == group) { sum += fixture.SlotCenter(i); n++; }
            return n > 0 ? sum / n : fixture.AreaCenter;
        }

        /// <summary>Per-frame effect budget: x = frame, y = effects started in it.</summary>
        static bool Budget(ref Vector2Int b, int max)
        {
            if (b.x != Time.frameCount) b = new Vector2Int(Time.frameCount, 0);
            b.y++;
            return b.y <= max;
        }

        // ---------------- Combo + Family Chain ----------------

        void StepCombo(DisplayFixture fixture, TidySpot spot, bool row)
        {
            bool sameFamily = fixture.Family == chainFamily;
            if (!sameFamily)
            {
                CloseChain();
                chainFamily = fixture.Family;
                chainName = fixture.DisplayName;
            }
            chain++;
            combo++;
            BestChain = Mathf.Max(BestChain, chain);
            BestCombo = Mathf.Max(BestCombo, combo);
            comboPeak = Mathf.Max(comboPeak, combo);
            bool pays = combo >= UpgradeCatalog.ChainBonusFrom;
            if (pays)
            {
                HeroProgress.Earn(UpgradeCatalog.PerChainItem);
                comboBonus += UpgradeCatalog.PerChainItem;
            }
            // The time: the same family (or a finished row) fills it, another family costs a bit, never below the floor.
            bar = sameFamily || row || combo == 1 ? 1f : Mathf.Max(bar - UpgradeCatalog.ComboSwitchCost, UpgradeCatalog.ComboSwitchFloor);
            grace = UpgradeCatalog.ComboGrace[TimeTier] + (row ? UpgradeCatalog.ComboRowGrace : 0f);
            if (!hud) return;
            hud.SetChain(combo, chainName, pays, fixture.Owner);
            hud.SetComboUrgency(0f, false);
            bool tier = ComboMeter.IsTierStart(combo);
            if (combo >= 2 && Budget(ref blipFx, 1)) PlayBlip(tier && !row);
            if (!row && tier && Budget(ref chainFx, 1))
                hud.ComicPop(spot.Center, ComboMeter.TierWord(ComboMeter.TierOf(combo)), combo >= UpgradeCatalog.ChainSuperFrom ? ComicPopFx.StyleZap : ComicPopFx.StyleBang, 0.45f);
        }

        void Update()
        {
            if (combo <= 0) return;
            // Menus, shop, album, pause, the lift and another window never cost anything (Time.deltaTime is 0 while paused).
            Frozen = !player || !player.HasControl || !player.MovementEnabled;
#if !UNITY_EDITOR
            Frozen |= !Application.isFocused;
#endif
            if (!Frozen)
            {
                int tier = TimeTier;
                float dt = Time.deltaTime * (interactor && interactor.Held ? UpgradeCatalog.ComboHeldRate[tier] : 1f);
                if (grace > 0f) grace -= dt;
                else bar -= dt / UpgradeCatalog.ComboDrain[tier];
                if (bar <= 0f) StepDown();
            }
            if (hud && combo > 0) hud.SetComboUrgency(1f - Mathf.Clamp01(bar / WarnBelow), Frozen);
        }

        const float WarnBelow = 0.25f;
        /// <summary>Tier whose time runs now (x1 counts as CHAIN!).</summary>
        int TimeTier => Mathf.Max(0, ComboMeter.TierOf(combo));

        /// <summary>The time is up: one tier down, half of that tier's time comes back; the lowest tiers end the combo.</summary>
        void StepDown()
        {
            int tier = ComboMeter.TierOf(combo);
            if (tier <= 1) { EndCombo(); return; }
            StepDowns++;
            combo = ComboMeter.TierFrom(tier - 1);
            bar = UpgradeCatalog.ComboStepRefill;
            grace = 0f;
            sfx.volume = GameAudio.Effects;
            sfx.PlayOneShot(downClip, 0.35f);
            if (hud) hud.ComboDown(combo);
        }

        /// <summary>The combo is over: its total is shown (already paid).</summary>
        void EndCombo()
        {
            CloseChain();
            if (combo <= 0) return;
            if (hud) hud.EndChain(comboPeak, "Combo", comboBonus);
            combo = comboPeak = comboBonus = 0;
            bar = grace = 0f;
        }

        /// <summary>Tests: the time left, 0-1 (no grace).</summary>
        public void SetBarForTest(float value) { bar = Mathf.Clamp01(value); grace = 0f; }
        /// <summary>Major pentatonic steps (semitones): every step of the chain rings one higher, two octaves, then it stays.</summary>
        static readonly int[] BlipSteps = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24 };

        void PlayBlip(bool tierUp)
        {
            blip.volume = GameAudio.Effects;
            blip.pitch = Mathf.Pow(2f, BlipSteps[Mathf.Min(combo - 2, BlipSteps.Length - 1)] / 12f);
            blip.PlayOneShot(blipClip, 0.32f);
            if (!tierUp) return;
            sfx.volume = GameAudio.Effects;
            sfx.PlayOneShot(tierClip, 0.5f);
        }

        void CloseChain()
        {
            if (chain > 0) ChainClosed?.Invoke(chainFamily, chain);
            chain = 0;
            chainFamily = null;
        }
    }
}
