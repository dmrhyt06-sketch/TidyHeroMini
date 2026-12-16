using System.Collections.Generic;
using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // Lost and found: now and then on a break he digs an item out of the heap that helps what the player is doing
    // (PickSmartGift): with something in their hands, one of the same family (it keeps their Family Chain going),
    // preferring the variant whose row is closest to full; with empty hands, the missing piece of a row that is only
    // 1-2 short (a ROW! for the player). Nothing like that within reach: a random one whose rack still has room.
    // He brings it to the player and sits with it in his mouth, tail going, waiting for praise. Pet him (E) and he hands it
    // over: it goes into the player's hands like a Vine Lasso pull, also with full hands (one over the limit).
    // Nobody answers for a while: he puts it down at their feet. The item is "held" while he has it (nobody else takes it).
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        const float GiftChance = 0.3f, GiftCooldown = 110f, GiftWaitSeconds = 20f, GiftReach = 22f;
        /// <summary>How far he goes for a helpful gift (a random one stays within 26 m); far ones he runs to.</summary>
        const float SmartGiftRange = 40f;

        public int Gifts { get; private set; }
        public int GiftsPraised { get; private set; }
        public int GiftsDropped { get; private set; }
        public bool HasGift => state == State.GiftWait && carried.Count > 0;

        TidyItem giftItem;
        Vector3 giftGoal;
        float nextGiftAt = 60f, giftWaitT;
        int giftRefollows;
        bool giftGrabbing;
        string giftPrompt, giftHeldPrompt;

        enum GiftReason { Random, SameFamily, RowFinisher }
        GiftReason giftReason;
        int giftNeed;               // items the row still needed when he picked it (1 = this one finishes it)
        string giftHero;            // owner name of that row
        public string GiftReasonName => giftReason.ToString();

        /// <summary>Break act: a gift for the player.</summary>
        bool TryBreakGift()
        {
            if (Time.time < nextGiftAt || interactor.CarriedCount > interactor.CarryCapacity || // one over the limit already
                Random.value > GiftChance || !NearPlayer(GiftReach)) return false;
            funReturn = State.Break;
            return StartGift();
        }

        /// <summary>Tests: fetch a gift now.</summary>
        public bool ForceGift()
        {
            if (!CanStartFun) return false;
            funReturn = ReturnState(state);
            return StartGift();
        }

        bool StartGift()
        {
            nextGiftAt = Time.time + GiftCooldown;
            if (!PickGift(out giftItem, out giftGoal)) return false;
            giftPrompt ??= $"{KeyPet} GOOD BOY!";
            giftHeldPrompt ??= $"{KeyPet} TAKE GIFT";
            Gifts++;
            giftGrabbing = false;
            giftRefollows = 0;
            ClearPath();
            Land();
            Enter(State.GiftFetch);
            Debug.Log($"[TidyHero] Freckles: gift #{Gifts}, fetching {giftItem.Definition.displayName} ({giftReason}, row needs {giftNeed})");
            return true;
        }

        /// <summary>The gift: something that helps the player right now (<see cref="PickSmartGift"/>), else a random one.</summary>
        bool PickGift(out TidyItem item, out Vector3 goal)
        {
            if (PickSmartGift(out item, out goal)) return true;
            giftReason = GiftReason.Random;
            return PickRandomGift(out item, out goal);
        }

        // ---------------- Smart pick ----------------

        const int SmartCandidates = 4;
        readonly DisplayFixture[] candFixture = new DisplayFixture[SmartCandidates];
        readonly int[] candVariant = new int[SmartCandidates], candNeed = new int[SmartCandidates];
        readonly float[] candScore = new float[SmartCandidates];

        /// <summary>
        /// Rows worth helping, best first: same family as what the player holds (any row of it, fullest first), or with
        /// empty hands rows only 1-2 short. Score = items still needed x 10 + distance to the player / 4.
        /// Items the player already carries for that row count as delivered.
        /// </summary>
        bool PickSmartGift(out TidyItem item, out Vector3 goal)
        {
            item = null;
            goal = floorPos;
            MessGenerator mess = MessGenerator.Instance;
            if (!mess) return false;
            string family = HeldFamily();
            int n = 0;
            IReadOnlyList<DisplayFixture> fixtures = DisplayFixture.All;
            for (int i = 0; i < fixtures.Count; i++)
            {
                DisplayFixture f = fixtures[i];
                if (!f || !f.HasFreeSlot || (family != null && f.Family != family)) continue;
                for (int g = 0; g < f.GroupCount; g++)
                {
                    int free = f.FreeInGroup(g);
                    if (free <= 0) continue;
                    int variant = f.VariantOfGroup(g);
                    int need = free - HeldOfVariant(f.Family, f.Owner, variant);
                    if (need <= 0 || (family == null && need > 2)) continue;
                    float score = need * 10f + FlatDist(f.AreaCenter, PlayerFloor) * 0.25f;
                    n = InsertCandidate(n, f, variant, need, score);
                }
            }
            int reachTests = 0;
            for (int c = 0; c < n && reachTests < 3; c++)
            {
                TidyItem it = NearestLooseVariant(mess.ItemsOf(candFixture[c].Family, candFixture[c].Owner), candVariant[c]);
                if (!it || !TidySpot.TargetFor(it, floorPos)) continue;
                reachTests++;
                if (!FloorNear(it.VisualBounds().center, 1.35f, out goal)) { unreachable.Add(it); continue; }
                item = it;
                giftReason = family != null && candNeed[c] > 1 ? GiftReason.SameFamily : GiftReason.RowFinisher;
                giftNeed = candNeed[c];
                giftHero = HeroInfo.DisplayName(candFixture[c].Owner);
                return true;
            }
            return false;
        }

        int InsertCandidate(int n, DisplayFixture f, int variant, int need, float score)
        {
            int at = n;
            while (at > 0 && candScore[at - 1] > score) at--;
            if (at >= SmartCandidates) return n;
            int last = Mathf.Min(n, SmartCandidates - 1);
            for (int k = last; k > at; k--)
            {
                candFixture[k] = candFixture[k - 1]; candVariant[k] = candVariant[k - 1];
                candNeed[k] = candNeed[k - 1]; candScore[k] = candScore[k - 1];
            }
            candFixture[at] = f; candVariant[at] = variant; candNeed[at] = need; candScore[at] = score;
            return Mathf.Min(n + 1, SmartCandidates);
        }

        /// <summary>Family of what the player carries (the item in the hands first), null with empty hands.</summary>
        string HeldFamily()
        {
            TidyItem held = interactor.Held;
            if (held && held.Definition && !string.IsNullOrEmpty(held.Definition.family)) return held.Definition.family;
            IReadOnlyList<TidyItem> pile = interactor.Carried;
            for (int i = 0; i < pile.Count; i++)
                if (pile[i] && pile[i].Definition && !string.IsNullOrEmpty(pile[i].Definition.family)) return pile[i].Definition.family;
            return null;
        }

        int HeldOfVariant(string family, HeroId owner, int variant)
        {
            int count = 0;
            if (Matches(interactor.Held, family, owner, null) && interactor.Held.Definition.Variant == variant) count++;
            IReadOnlyList<TidyItem> pile = interactor.Carried;
            for (int i = 0; i < pile.Count; i++)
                if (Matches(pile[i], family, owner, null) && pile[i].Definition.Variant == variant) count++;
            return count;
        }

        /// <summary>Nearest loose item of that variant (to him), within his gift range, that nobody holds.</summary>
        TidyItem NearestLooseVariant(IReadOnlyList<TidyItem> list, int variant)
        {
            TidyItem best = null;
            float bestD = SmartGiftRange * SmartGiftRange;
            for (int i = 0; i < list.Count; i++)
            {
                TidyItem it = list[i];
                if (!it || it.IsPlaced || it.IsHeld || it == interactor.Hovered || unreachable.Contains(it)) continue;
                if (!it.Definition || it.Definition.Variant != variant) continue;
                Vector3 p = it.transform.position;
                if (p.y < -1f) continue;
                float d = (p - floorPos).sqrMagnitude;
                if (d < bestD) { bestD = d; best = it; }
            }
            return best;
        }

        /// <summary>A random loose item whose rack (or capsule) still has room, that he can walk up to. A handful of tries.</summary>
        bool PickRandomGift(out TidyItem item, out Vector3 goal)
        {
            item = null;
            goal = floorPos;
            MessGenerator mess = MessGenerator.Instance;
            IReadOnlyList<DisplayFixture> fixtures = DisplayFixture.All;
            if (!mess || fixtures.Count == 0) return false;
            int reachTests = 0;
            for (int tries = 0; tries < 12 && reachTests < 3; tries++)
            {
                DisplayFixture f = fixtures[Random.Range(0, fixtures.Count)];
                if (!f || !f.HasFreeSlot) continue;
                IReadOnlyList<TidyItem> list = mess.ItemsOf(f.Family, f.Owner);
                if (list.Count == 0) continue;
                TidyItem it = list[Random.Range(0, list.Count)];
                if (!it || it.IsPlaced || it.IsHeld || it == interactor.Hovered || unreachable.Contains(it)) continue;
                Vector3 p = it.transform.position;
                if (p.y < -1f || FlatDist(p, floorPos) > 26f) continue;
                if (!TidySpot.TargetFor(it, floorPos)) continue;
                reachTests++;
                if (!FloorNear(it.VisualBounds().center, 1.35f, out goal)) { unreachable.Add(it); continue; }
                item = it;
                return true;
            }
            return false;
        }

        void UpdateGiftFetch(float dt)
        {
            if (funReturn == State.Break) breakLeft -= dt;
            if (!giftItem || giftItem.IsPlaced || giftItem.IsHeld) { BackFromFun(); return; } // the player took it meanwhile
            Vector3 at = giftItem.VisualBounds().center;
            rig.SitTarget = 0f;
            rig.WagTarget = 0.7f;
            lookOn = true;
            lookPoint = at;
            if (!giftGrabbing)
            {
                float speed = FlatDist(floorPos, giftGoal) > 6f ? UpgradeCatalog.DogRunSpeed : BreakTrot * 1.3f; // a far one: he runs
                if (MoveTo(giftGoal, speed, 0.3f, dt)) { giftGrabbing = true; stateTime = 0f; }
                else if (stateTime > 25f) BackFromFun();
                return;
            }
            // Nose in the heap, then up it comes.
            Face(at, dt);
            rig.BowTarget = 1f;
            rig.JawTarget = 0.85f;
            if (stateTime < 0.4f) return;
            TakeItem(giftItem);
            rig.BowTarget = 0f;
            rig.MouthFull = true;
            rig.JawTarget = carried[0].JawOpen;
            Word("FOUND IT!");
            ClearPath();
            Enter(State.GiftBring);
            rig.MouthFull = true;
            rig.JawTarget = carried[0].JawOpen;
        }

        void UpdateGiftBring(float dt)
        {
            if (funReturn == State.Break) breakLeft -= dt;
            if (carried.Count == 0) { BackFromFun(); return; }
            rig.SitTarget = 0f;
            rig.WagTarget = 1f;
            rig.JawTarget = carried[0].JawOpen;
            lookOn = true;
            lookPoint = cam.transform.position;
            float speed = FlatDist(floorPos, PlayerFloor) > 4f ? UpgradeCatalog.DogRunSpeed : BreakTrot * 1.3f;
            if (MoveTo(PlayerSpot(), speed, 0.45f, dt))
            {
                giftWaitT = 0f;
                Enter(State.GiftWait);
                rig.MouthFull = true;
                rig.JawTarget = carried[0].JawOpen;
                Bark(0.4f);
            }
            else if (stateTime > 25f) { GiftDown(); BackFromFun(); }
        }

        void UpdateGiftWait(float dt)
        {
            if (funReturn == State.Break) breakLeft -= dt;
            if (carried.Count == 0) { BackFromFun(); return; }
            giftWaitT += dt;
            rig.SitTarget = 1f;
            rig.WagTarget = 1f;
            rig.JawTarget = carried[0].JawOpen;
            rig.MouthFull = true;
            lookOn = true;
            lookPoint = cam.transform.position;
            FacePlayer(dt);
            // A hopeful little bounce of the front paws every few seconds.
            float k = Mathf.Repeat(giftWaitT, 3.2f);
            rig.Hop = k < 0.3f ? Mathf.Sin(k / 0.3f * Mathf.PI) * 0.06f : 0f;
            if (k < dt && giftWaitT > 1f) Hearts(1);
            if (!NearPlayer(4.5f) && giftRefollows < 3) { giftRefollows++; Enter(State.GiftBring); return; } // tags along
            if (giftWaitT < GiftWaitSeconds && NearPlayer(4.5f)) return;
            // Nobody answered: he leaves it at their feet.
            GiftDown();
            Word("HERE!");
            BackFromFun();
        }

        /// <summary>The gift goes down at his feet (loose again).</summary>
        void GiftDown()
        {
            if (carried.Count == 0) return;
            GiftsDropped++;
            DropCarried();
            Debug.Log($"[TidyHero] Freckles: left the gift at the player's feet (waited {giftWaitT:0.0} s, {FlatDist(floorPos, PlayerFloor):0.0} m away, state {state})");
        }

        /// <summary>Set by a pet while he waited with a gift; handed over a moment into the cuddle.</summary>
        bool pendingGift;

        /// <summary>The gift goes into the player's hands, past the carry limit if need be. True if there was one.</summary>
        bool GiveGift()
        {
            if (!pendingGift || carried.Count == 0) { pendingGift = false; return false; }
            pendingGift = false;
            Carried e = carried[0];
            carried.RemoveAt(0);
            TidyItem item = e.Item;
            GiftsPraised++;
            if (item && !item.IsPlaced)
            {
                // Full size where it is (the hands then shrink it into place like any pick-up).
                Vector3 center = item.VisualBounds().center;
                item.transform.localScale = e.Scale;
                item.transform.position += center - item.VisualBounds().center;
                if (interactor.AddToPile(item, overLimit: true))
                {
                    e.Item = null;
                    carriedPool.Push(e);
                    if (hud) hud.Toast(GiftToast(item), 3.2f, HudController.MessageStyle.Caption);
                }
                else
                {
                    ReleaseEntry(e); // no control (end of shift): at the feet
                    if (hud) hud.Toast($"<b>Good boy!</b> He left the <b>{item.Definition.displayName}</b> at your feet", 3f, HudController.MessageStyle.Caption);
                }
            }
            else { e.Item = null; carriedPool.Push(e); }
            rig.MouthFull = false;
            rig.JawTarget = 0f;
            Debug.Log($"[TidyHero] Freckles: gift handed over ({GiftsPraised} so far)");
            return true;
        }

        /// <summary>What the gift is for, in his words (only built when he hands it over).</summary>
        string GiftToast(TidyItem item)
        {
            string name = item.Definition.displayName;
            return giftReason switch
            {
                GiftReason.RowFinisher when giftNeed == 1 => $"<b>Good boy!</b> The last <b>{name}</b> for {giftHero}'s row!",
                GiftReason.RowFinisher => $"<b>Good boy!</b> A <b>{name}</b> for {giftHero}'s almost-full row",
                GiftReason.SameFamily => $"<b>Good boy!</b> Another <b>{name}</b> to go with yours",
                _ => $"<b>Good boy!</b> Freckles found your <b>{name}</b>",
            };
        }
    }
}
