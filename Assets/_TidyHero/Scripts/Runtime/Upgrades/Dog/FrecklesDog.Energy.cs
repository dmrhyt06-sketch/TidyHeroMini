using TidyHero.UI;
using TMPro;
using UnityEngine;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // Energy (UpgradeCatalog.DogEnergyMax, 15 since round 34): every item he puts away, every fetch and every eye-beam burst costs 1.
    // An item's cost is mostly paid on the way (owner: "show the energy going down bit by bit"): while he is on a job he
    // drains WorkDrainPerSecond, up to WorkDrainShare of each item he is fetching; the rest goes when the item is placed.
    // Per item it is still exactly 1, so a full bar is DogEnergyMax items and a refill takes DogBedSleepSeconds.
    // At 0, the next time he would look for a job he says so and walks to his bed in the reception (FrecklesBed): round
    // the front corner, lined up at the dip, steps in, turns once on the middle of the cushion, lies down along the bed's
    // long axis facing out and sleeps until he is full again (the nap code in Nap.cs). His bed is the only place he sleeps.
    // Calling him (T), petting or a thrown orb wakes him early with what he has. A Hero Combo TEAM-UP! gives a few points.
    // Shown as a small bar above his HUD chip that eases to its value, with a fading "ghost" of a lost chunk.
    // Not saved: a loaded shift starts him full.
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        /// <summary>Drain while on a job (energy per second) and the share of an item's cost that may go that way.</summary>
        const float WorkDrainPerSecond = 0.07f, WorkDrainShare = 0.7f;

        float energy = UpgradeCatalog.DogEnergyMax;
        float prepaid; // energy already drained on the way for items not delivered yet
        bool bedRest;

        public float Energy => energy;
        public int BedRests { get; private set; }
        public bool InBedRest => state == State.Nap && bedRest;
        /// <summary>Tests: the bar's shown fraction and its ghost (fraction top, alpha).</summary>
        public float EnergyBarShown => barShown;
        public Vector2 EnergyBarGhost => new(ghostTop, ghostAlpha);

        float RefillPerSecond => UpgradeCatalog.DogEnergyMax / UpgradeCatalog.DogBedSleepSeconds;

        void SpendEnergy(float amount)
        {
            if (amount <= 0f || energy <= 0f) return;
            energy = Mathf.Max(0f, energy - amount);
            if (energy <= 0f) Debug.Log("[TidyHero] Freckles: out of energy, bed after this job");
        }

        /// <summary>An item he put away: what was not drained on the way.</summary>
        void SpendDelivery()
        {
            float paid = Mathf.Min(prepaid, WorkDrainShare);
            prepaid -= paid;
            SpendEnergy(1f - paid);
        }

        /// <summary>On a job (fetching, carrying, placing): a slow drain, at most WorkDrainShare per item of the job.</summary>
        void UpdateEnergyDrain(float dt)
        {
            if (mode != Mode.Work || energy <= 0f) return;
            if (state != State.ToItem && state != State.Grabbing && state != State.ToRack && state != State.Placing) return;
            int items = Mathf.Max(jobWanted, carried.Count);
            float room = WorkDrainShare * items - prepaid;
            if (room <= 0f) return;
            float d = Mathf.Min(WorkDrainPerSecond * dt, room);
            prepaid += Mathf.Min(d, energy);
            SpendEnergy(d);
        }

        /// <summary>Hero Combo TEAM-UP!: a little boost (hearts, a happy word).</summary>
        public void Treat(int amount)
        {
            if (!spawned || amount <= 0) return;
            energy = Mathf.Min(UpgradeCatalog.DogEnergyMax, energy + amount);
            Hearts(5);
            if (!InBedRest) Word("POWER UP!");
        }

        /// <summary>Tests: empty his energy (he goes to bed at his next job search).</summary>
        public void ForceTired() => energy = 0f;

        /// <summary>Tests: set his energy (the bar eases to it).</summary>
        public void SetEnergyForTest(float value) => energy = Mathf.Clamp(value, 0f, UpgradeCatalog.DogEnergyMax);

        /// <summary>Out of energy while working: off to bed. True when he went.</summary>
        bool TryBedRest()
        {
            if (energy > 0f || mode != Mode.Work || FloorDone) return false;
            return StartBedRest();
        }

        /// <summary>Walks to the bed and sleeps there until full. False when there is no bed or no floor at it.</summary>
        bool StartBedRest()
        {
            FrecklesBed bed = FrecklesBed.Instance;
            if (!bed || !FloorNear(bed.RestPoint, 0.3f, out Vector3 spot)) return false;
            // The way in: round the front corner when he comes from beside the bed, then in front of the dip.
            bedLeg = bed.NeedsCorner(floorPos) ? 0 : 1;
            Vector3 corner = bed.CornerFor(floorPos), door = bed.Doorstep;
            bedCorner = FloorNear(corner, 0.45f, out Vector3 c) ? c : corner;
            bedDoor = FloorNear(door, 0.3f, out Vector3 d) ? d : door;
            BedRests++;
            bedRest = true;
            funReturn = State.Waiting;
            ClearPath();
            Land();
            napSpot = spot;
            Naps++;
            napSleepFor = UpgradeCatalog.DogBedSleepSeconds + 2f; // woken by "full" first
            napPhase = NapPhase.Walk;
            napPhaseT = 0f;
            Enter(State.Nap);
            Word("*YAWN*");
            if (hud && NearPlayer(25f)) hud.Toast("Freckles is worn out: off to his bed for a nap!", 3f, HudController.MessageStyle.Thought);
            Debug.Log($"[TidyHero] Freckles: bed rest #{BedRests}");
            return true;
        }

        /// <summary>Sleeping (any nap): energy comes back.</summary>
        void RefillWhileSleeping(float dt)
        {
            if (!bedRest) return; // only his bed refills him
            energy = Mathf.Min(UpgradeCatalog.DogEnergyMax, energy + RefillPerSecond * dt);
            if (bedRest && energy >= UpgradeCatalog.DogEnergyMax) WakeUp();
        }

        /// <summary>Lift that puts him on the cushion: standing paws and the lying belly both rest ~3 cm above his navmesh
        /// height there, so the cushion top (PadTop) is met without sinking in or floating.</summary>
        const float BedContact = 0.034f;

        /// <summary>On the cushion (walking in, turning, lying, waking up): he stands and lies on it, not in it.</summary>
        void ApplyBedLift()
        {
            if (flyPhase != FlyPhase.None) return;
            FrecklesBed bed = FrecklesBed.Instance;
            if (bed && bed.Contains(floorPos))
                heapTarget = Mathf.Max(heapTarget, bed.RestPoint.y + FrecklesBed.PadTop + BedContact - floorPos.y);
        }

        /// <summary>Back up after a bed rest: a happy word when he is full.</summary>
        void EndBedRest()
        {
            if (!bedRest) return;
            bedRest = false;
            // The bed rest was his break: straight back to work, no break right after it.
            paceBank = Mathf.Min(paceBank, 0f);
            RollTrips();
            if (energy >= UpgradeCatalog.DogEnergyMax - 0.01f) Word("READY!");
        }

        // ---------------- HUD bar ----------------
        // The bar eases to the energy (SmoothDamp, ~0.8 s for a 1-point drop), so nothing jumps. A drop bigger than a
        // sliver leaves a pale "ghost" of the lost chunk that holds a moment, then shrinks back and fades (CanvasGroup alpha:
        // no mesh rebuild for the fade). Mesh/rect updates only when a value moves by a visible amount; no strings per frame.

        // GhostMinDrop: a drop in ONE frame (a delivery is >= 0.03 of the bar; the drain on the way is ~0.0002 a frame).
        const float BarSmooth = 0.24f, GhostHold = 0.45f, GhostFade = 0.7f, GhostSmooth = 0.3f, GhostMinDrop = 0.01f;

        ComicBar energyBar;
        RectTransform ghostRect;
        CanvasGroup ghostGroup;
        float barShown = -1f, barTarget, barVel, ghostTop, ghostVel, ghostAlpha, ghostAge, ghostSetMin = -1f, ghostSetMax = -1f, ghostSetAlpha = -1f;
        bool shownLow;

        void BuildEnergyBar(RectTransform canvas)
        {
            const float y = Hud.Margin + 92f + 54f;
            energyLabel = ComicKit.Text("EnergyLabel", canvas, Vector2.zero, new Vector2(Hud.Margin + 2f, y - 3f), new Vector2(190f, 26f), 21f,
                                        TextAlignmentOptions.Left, ComicTheme.White, pivot: Vector2.zero);
            energyLabel.fontSharedMaterial = ComicTheme.StickerMaterial;
            energyLabel.richText = true;
            // Whose bar it is, in a light teal that reads on dark and light floors: nobody takes it for the player's own energy.
            energyLabel.text = "<color=#7FE3DA>FRECKLES'</color> ENERGY";
            float labelW = Mathf.Ceil(energyLabel.GetPreferredValues(energyLabel.text, 400f, 0f).x);
            energyBar = ComicKit.Bar("FrecklesEnergy", canvas, Vector2.zero, new Vector2(Hud.Margin + labelW + 12f, y), new Vector2(150f, 18f), Teal,
                                     Vector2.zero, ComicTheme.LineSmall, Hud.DropThin);

            // The ghost: a pale segment behind the fill, from the shown value up to where the bar just was.
            ComicShape ghost = ComicKit.StretchShape("Ghost", energyBar.FillRect.parent, GhostColor, 0f, ComicShapeKind.RoundRect, 0f, Vector2.zero);
            ghost.Corner = 3f * (18f / 34f);
            ghost.transform.SetAsFirstSibling();
            ghostRect = ghost.rectTransform;
            ghostRect.anchorMin = new Vector2(0f, 0f);
            ghostRect.anchorMax = new Vector2(0f, 1f);
            ghostRect.offsetMin = ghostRect.offsetMax = Vector2.zero;
            ghostGroup = ghost.gameObject.AddComponent<CanvasGroup>();
            ghostGroup.blocksRaycasts = false;
            ghostGroup.interactable = false;
            ghostGroup.alpha = 0f;
            ghost.gameObject.SetActive(false);
        }

        TextMeshProUGUI energyLabel;
        static readonly Color Teal = new(0.114f, 0.498f, 0.486f);
        static readonly Color GhostColor = new(0.98f, 0.72f, 0.28f); // warm amber: the chunk he just used up (reads on the white empty part)

        void UpdateEnergyBar(bool show)
        {
            if (!energyBar) return;
            if (energyBar.gameObject.activeSelf != show)
            {
                energyBar.gameObject.SetActive(show);
                energyLabel.gameObject.SetActive(show);
            }
            float target = energy / UpgradeCatalog.DogEnergyMax;
            if (!show || barShown < 0f)
            {
                // Hidden (menus, intro): no animation to catch up on later.
                bool first = barShown < 0f;
                barShown = barTarget = target;
                barVel = 0f;
                ghostAlpha = 0f;
                if (show || first) ApplyBar(first);
                return;
            }
            float dt = Mathf.Min(Time.deltaTime, 0.1f); // gameplay time, like the energy itself (the bar is hidden while paused)

            // A real drop (a delivery, a fetch, a beam burst; not the slow drain on the way): the ghost marks the lost chunk.
            if (barTarget - target > GhostMinDrop)
            {
                ghostTop = ghostAlpha > 0.01f ? Mathf.Max(ghostTop, barShown) : barShown;
                ghostAge = 0f;
                ghostVel = 0f;
                ghostAlpha = 1f;
            }
            barTarget = target;
            barShown = Mathf.SmoothDamp(barShown, target, ref barVel, BarSmooth, Mathf.Infinity, dt);
            if (Mathf.Abs(barShown - target) < 0.0005f) { barShown = target; barVel = 0f; }

            if (ghostAlpha > 0f)
            {
                ghostAge += dt;
                if (ghostAge > GhostHold)
                {
                    ghostTop = Mathf.SmoothDamp(ghostTop, barShown, ref ghostVel, GhostSmooth, Mathf.Infinity, dt);
                    ghostAlpha = Mathf.Max(0f, 1f - (ghostAge - GhostHold) / GhostFade);
                }
                if (target >= ghostTop - 0.002f) ghostAlpha = 0f; // won back past it (refill, treat)
            }
            ApplyBar(false);
        }

        /// <summary>Writes the shown values to the bar and the ghost, only when they changed visibly.</summary>
        void ApplyBar(bool force)
        {
            energyBar.Set(barShown); // ComicBar ignores changes under 0.05 %
            bool ghostOn = ghostAlpha > 0.01f;
            if (ghostRect.gameObject.activeSelf != ghostOn) ghostRect.gameObject.SetActive(ghostOn);
            if (ghostOn)
            {
                float lo = barShown, hi = Mathf.Max(ghostTop, barShown);
                if (Mathf.Abs(lo - ghostSetMin) > 0.002f || Mathf.Abs(hi - ghostSetMax) > 0.002f)
                {
                    ghostSetMin = lo;
                    ghostSetMax = hi;
                    ghostRect.anchorMin = new Vector2(lo, 0f);
                    ghostRect.anchorMax = new Vector2(hi, 1f);
                }
                if (Mathf.Abs(ghostAlpha - ghostSetAlpha) > 0.02f) { ghostSetAlpha = ghostAlpha; ghostGroup.alpha = ghostAlpha; }
            }
            bool low = energy < 3f;
            if (low == shownLow && !force) return;
            shownLow = low;
            Color c = low ? ComicTheme.Red : Teal;
            energyBar.SetColor(c, Color.Lerp(c, Color.white, 0.25f));
        }
    }
}
