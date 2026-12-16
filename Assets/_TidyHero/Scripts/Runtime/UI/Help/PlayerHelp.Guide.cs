using TidyHero.Tidy;
using TidyHero.Upgrades;
using UnityEngine;

namespace TidyHero.UI
{
    /// <summary>
    /// Guided start + stuck helper. A fresh slot gets a short, skippable walk through its first placement on the HERO TIP card:
    /// grab -> "colour = hero, shape = rack" + the room of this kind -> put it on display; the target rack's status LED
    /// pulses for the first <see cref="GuidedPlacements"/> placements (<see cref="DisplayFixture.FlashStatus"/>, nothing new
    /// drawn). Waits for the doors' caption and Freckles' intro toast. Progress per slot: <see cref="HeroProgress.TutorialStage"/>.
    /// </summary>
    public partial class PlayerHelp
    {
        /// <summary>Placements the guide follows (the first one step by step, then short room reminders + rack pulse).</summary>
        public const int GuidedPlacements = 3;
        /// <summary>Stage saved once the guide is over (finished, skipped, or an existing player's slot).</summary>
        public const int GuideDoneStage = 100;
        /// <summary>Stuck helper: seconds the same item stays in the hands before the tip.</summary>
        public const float StuckSeconds = 75f;
        /// <summary>Stuck helper: at most one tip in this many seconds.</summary>
        public const float StuckCooldown = 240f;
        /// <summary>Stuck helper: only early in the game (share of the floor tidied).</summary>
        public const float StuckEarlyShare = 0.25f;

        enum Guide { Undecided, Waiting, Grab, Carry, Aim, Assist, Done }

        Guide guide = Guide.Undecided;
        float gameplayTime, quietTime;
        TidyItem guideItem;
        TidySpot guideTarget;

        // Rack pulse
        TidyItem pulseItem;
        DisplayFixture pulseFixture;
        float nextPulse, nextRetarget;

        void UpdateGuide(bool gameplay, float dt)
        {
            if (guide == Guide.Done) return;
            if (!GameSettings.TutorialHints)
            {
                if (cardOwner == CardOwner.Guide) HideCard();
                pulseFixture = null;
                return;
            }
            if (!gameplay) return;
            gameplayTime += dt;

            if (guide == Guide.Undecided)
            {
                // Decided once gameplay runs (the title's NEW GAME / LOAD switches the slot before that).
                int stage = HeroProgress.TutorialStage;
                if (stage == 0 && (HeroProgress.BestTidiedPercent > 0f || tracker.FilledSlots > 0)) stage = HeroProgress.TutorialStage = GuideDoneStage; // a slot from before the guide
                guide = stage >= GuidedPlacements ? Guide.Done : stage == 0 ? Guide.Waiting : Guide.Assist;
                Debug.Log($"[TidyHero] Help: guided start {(guide == Guide.Done ? "off (slot already played)" : $"on (stage {stage})")}");
                if (guide == Guide.Done) return;
            }

            if (Controls != null && Controls.SkipTips.WasPressedThisFrame() && cardOwner == CardOwner.Guide) { SkipGuide(); return; }

            TidyItem held = interactor.Held;
            switch (guide)
            {
                case Guide.Waiting:
                    if (held) { EnterCarry(held); break; }
                    // After the doors' caption and Freckles' "Meet FRECKLES" toast (both bottom-centre captions).
                    if (gameplayTime < 3f) break;
                    quietTime = hud.MessageVisible ? 0f : quietTime + dt;
                    if (quietTime < 0.8f && gameplayTime < 16f) break;
                    ShowGrab();
                    break;
                case Guide.Grab:
                    if (held) EnterCarry(held);
                    break;
                case Guide.Carry:
                case Guide.Aim:
                    if (!held) { ShowGrab(); break; } // dropped (a placement switches to Assist in OnPlayerPlaced first)
                    if (held != guideItem) { EnterCarry(held); break; }
                    TidySpot pending = interactor.PendingSpot;
                    if (guide == Guide.Carry && pending)
                    {
                        guide = Guide.Aim;
                        ShowCard(CardOwner.Guide, $"That's the spot! Press {K("LMB")} to put it on display.", SkipFoot, 0f);
                    }
                    break;
                case Guide.Assist:
                    if (held && held != guideItem)
                    {
                        guideItem = held;
                        TidySpot t = TidySpot.TargetFor(held, Eye);
                        if (t) ShowCard(CardOwner.Guide, $"{ItemWord(held)} → {Where(held, t)}.", SkipFoot, 6f);
                    }
                    break;
            }
            UpdateRackPulse(guide is Guide.Carry or Guide.Aim or Guide.Assist ? held : null);
        }

        static string SkipFoot => $"{K("K")} skip tips";

        void ShowGrab()
        {
            guide = Guide.Grab;
            guideItem = null;
            ShowCard(CardOwner.Guide, $"The heroes left their gear everywhere! Look at anything on the heap and press {K("LMB")} to pick it up.", SkipFoot, 0f);
        }

        void EnterCarry(TidyItem held)
        {
            guide = Guide.Carry;
            guideItem = held;
            guideTarget = TidySpot.TargetFor(held, Eye);
            TidyItemDefinition def = held.Definition;
            string body = guideTarget
                ? $"<b>Colour = hero, shape = rack.</b> This {ItemWord(held)} is {HeroWord(def.owner)}'s: it goes on {Where(held, guideTarget)}." +
                  (guideTarget.Fixture ? " Its rack's light is blinking for you." : "")
                : $"<b>Colour = hero, shape = rack.</b> This {ItemWord(held)} is {HeroWord(def.owner)}'s.";
            ShowCard(CardOwner.Guide, body, SkipFoot, 0f);
        }

        static string ItemWord(TidyItem item) => $"<b>{item.Definition.displayName}</b>";

        /// <summary>"Ember's Hammer rack in the ARMOR GALLERY" (or "... right here in ..."): the guide only.</summary>
        string Where(TidyItem item, TidySpot spot)
        {
            RoomZone room = spot.Room;
            string roomName = room ? $"<b>{room.DisplayName.ToUpperInvariant()}</b>" : "its room";
            bool here = room && tracker.PlayerRoom(player.transform.position, null) == room;
            string rack = spot.Fixture ? $"{HeroWord(spot.Fixture.Owner)}'s <b>{spot.Fixture.DisplayName}</b> rack" : $"{HeroWord(item.Definition.owner)}'s suit capsule";
            return here ? $"{rack}, right here in the {roomName}" : $"{rack} in the {roomName}";
        }

        void OnPlayerPlaced(TidyItem item, TidySpot spot)
        {
            stuckItem = null;
            stuckTime = 0f;
            if (guide is Guide.Done or Guide.Undecided || !GameSettings.TutorialHints) return;
            int stage = HeroProgress.TutorialStage + 1;
            guideItem = item;
            pulseFixture = null;
            if (stage >= GuidedPlacements)
            {
                HeroProgress.TutorialStage = GuideDoneStage;
                guide = Guide.Done;
                ShowCard(CardOwner.Guide, $"You've got it, hero! Hold {K("M")} any time to see what is still missing on the floor.", null, 7f);
                Debug.Log("[TidyHero] Help: guided start finished");
                return;
            }
            HeroProgress.TutorialStage = stage;
            if (stage == 1)
                ShowCard(CardOwner.Guide, $"Nice! Every item has a home: the <b>hero colour</b> picks the rack's owner, the <b>shape</b> picks the rack. " +
                                          $"The next ones get a blinking rack too.", SkipFoot, 8f);
            guide = Guide.Assist;
        }

        void SkipGuide()
        {
            HeroProgress.TutorialStage = GuideDoneStage;
            guide = Guide.Done;
            pulseFixture = null;
            HideCard();
            if (hud) hud.Toast("Tips skipped", 1.8f, HudController.MessageStyle.Caption);
            Debug.Log("[TidyHero] Help: guided start skipped");
        }

        /// <summary>The held item's target rack: its status LED blinks softly every 1.4 s (the guided placements only).</summary>
        void UpdateRackPulse(TidyItem held)
        {
            if (!held || HeroProgress.TutorialStage >= GuidedPlacements) { pulseItem = null; pulseFixture = null; return; }
            if (held != pulseItem || Time.time >= nextRetarget)
            {
                pulseItem = held;
                nextRetarget = Time.time + 2f; // Freckles may fill the slot meanwhile
                pulseFixture = TidySpot.TargetFor(held, Eye).Fixture;
                nextPulse = Mathf.Min(nextPulse, Time.time + 0.3f);
            }
            if (pulseFixture && Time.time >= nextPulse)
            {
                nextPulse = Time.time + 1.4f;
                pulseFixture.FlashStatus(0f, 0.6f);
                RackPulses++;
            }
        }

        // ---------------- Stuck helper ----------------

        TidyItem stuckItem;
        float stuckTime, nextStuckAt;

        void UpdateStuck(bool gameplay, float dt)
        {
            if (!GameSettings.TutorialHints || !gameplay) return;
            TidyItem held = interactor.Held;
            if (held != stuckItem) { stuckItem = held; stuckTime = 0f; return; }
            if (!held) return;
            stuckTime += dt;
            if (stuckTime < StuckSeconds || Time.time < nextStuckAt) return;
            if (guide is Guide.Carry or Guide.Aim) return; // the guide already names the room
            int total = tracker.TotalSlots;
            if (total > 0 && tracker.FilledSlots > total * StuckEarlyShare) { nextStuckAt = Time.time + StuckCooldown; return; }
            nextStuckAt = Time.time + StuckCooldown;
            stuckTime = 0f;
            TidySpot spot = TidySpot.TargetFor(held, Eye);
            RoomZone room = spot.Room;
            if (!room) return;
            // Room only, never the rack (owner): finding it is the game; Super Vision is the shortcut.
            string power = HeroProgress.Level(UpgradeId.Vision) > 0
                ? $"Press {K("X")} for <b>Super Vision</b>: it lights up the spot."
                : $"<b>Super Vision</b> from the hero shop {K("U")} can light up the spot.";
            ShowCard(CardOwner.Stuck, $"Lost? The {ItemWord(held)} belongs in the <b>{room.DisplayName.ToUpperInvariant()}</b>. {power}", null, 9f);
            StuckTips++;
            Debug.Log($"[TidyHero] Help: stuck tip for {held.Definition.itemId} ({room.RoomId})");
        }

        // ---------------- Test hooks ----------------

        public static int StuckTips { get; private set; }
        public static int RackPulses { get; private set; }
        public string GuideState => guide.ToString();

        /// <summary>Tests: pretends the same item has been in the hands this long (and the cool-down is over).</summary>
        public void DebugStuckTime(float seconds) { stuckItem = interactor ? interactor.Held : null; stuckTime = seconds; nextStuckAt = 0f; }
    }
}
