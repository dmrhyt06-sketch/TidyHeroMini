using UnityEngine;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // Pacing: he is a helper, not a machine. Every delivered item adds its "cost" (60 / items per minute) to a time bank
    // that drains as time passes. After 1-3 trips he takes a break as long as the bank asks for (within limits), so the
    // average rate holds whatever the length of his trips. On a break he wanders, sniffs, sits and looks around, and
    // sometimes trots over to sit beside the player for a few seconds. He never stands in the middle of their view.
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        enum BreakAct { Pick, Wander, Sniff, SitLook, ToPlayerSide, BesidePlayer }

        const float BreakWalk = 1.15f, BreakTrot = 1.8f;

        BreakAct breakAct;
        Vector3 breakGoal;
        float breakLeft, breakActTime, breakActFor, paceBank, nextGlanceAt, nextSideAt;
        int tripsUntilBreak = -1;
        bool breakWantsVisit;

        public int Breaks { get; private set; }
        public int BreakVisits { get; private set; }
        public float BreakSecondsTotal { get; private set; }
        public string BreakActName => state == State.Break ? breakAct.ToString() : "-";
#if UNITY_EDITOR
        /// <summary>Tests: no breaks, for capturing carrying poses quickly.</summary>
        public bool DebugSkipBreaks { get; set; }
#endif

        void RollTrips() => tripsUntilBreak = Random.Range(1, UpgradeCatalog.DogTripsBeforeBreak + 1);

        void NotePaced() => paceBank += 60f / UpgradeCatalog.DogItemsPerMinute;

        // May go below zero: the walk to the next item counts toward that item's time. The floor keeps a long game of
        // fetch from buying a burst of break-free deliveries afterwards.
        void UpdatePace(float dt) => paceBank = Mathf.Max(-30f, paceBank - dt * BoostScale);

        /// <summary>True when he went on a break instead of looking for the next job.</summary>
        bool TakeBreakIfDue()
        {
#if UNITY_EDITOR
            if (DebugSkipBreaks) return false;
#endif
            if (TryBedRest()) return true; // out of energy: his bed first (Energy.cs)
            if (tripsUntilBreak < 0) RollTrips();
            if (tripsUntilBreak > 0) return false;
            if (paceBank < 6f) { RollTrips(); return false; } // already paid for (a long game of fetch, say)
            breakLeft = Mathf.Clamp(paceBank * Random.Range(0.85f, 1.15f), UpgradeCatalog.DogBreakMin, UpgradeCatalog.DogBreakMax);
            Breaks++;
            BreakSecondsTotal += breakLeft;
            RollTrips();
            breakWantsVisit = Random.value < UpgradeCatalog.DogBreakVisitChance;
            breakAct = BreakAct.Pick;
            Land();
            ClearPath();
            Enter(State.Break);
            return true;
        }

        void UpdateBreak(float dt)
        {
            if (mode != Mode.Work || FloorDone || RunSession_Open) { Enter(State.Waiting); return; }
            breakLeft -= dt;
            breakActTime += dt;
            rig.PantTarget = 0f;
            switch (breakAct)
            {
                case BreakAct.Pick: PickBreakAct(); break;

                case BreakAct.Wander:
                    rig.SitTarget = 0f;
                    rig.WagTarget = 0.3f;
                    lookOn = false;
                    if (MoveTo(breakGoal, BreakWalk, 0.3f, dt) || breakActTime > 7f) NextBreakAct();
                    break;

                case BreakAct.Sniff:
                    rig.SitTarget = 0f;
                    rig.BowTarget = 0.55f + Mathf.Sin(breakActTime * 9f) * 0.06f;
                    rig.WagTarget = 0.35f;
                    lookOn = false;
                    if (breakActTime > breakActFor) NextBreakAct();
                    break;

                case BreakAct.SitLook:
                    rig.SitTarget = 1f;
                    rig.WagTarget = 0.25f;
                    lookOn = true;
                    if (Time.time >= nextGlanceAt)
                    {
                        nextGlanceAt = Time.time + Random.Range(0.9f, 2.2f);
                        Vector3 around = Quaternion.Euler(0f, heading + Random.Range(-55f, 55f), 0f) * Vector3.forward * 3f;
                        lookPoint = floorPos + around + Vector3.up * Random.Range(0.3f, 1.3f);
                    }
                    if (breakActTime > breakActFor) NextBreakAct();
                    break;

                case BreakAct.ToPlayerSide:
                    rig.SitTarget = 0f;
                    rig.WagTarget = 0.7f;
                    lookOn = true;
                    lookPoint = cam.transform.position;
                    if (Time.time >= nextSideAt)
                    {
                        nextSideAt = Time.time + 0.7f;
                        if (!SpotBesidePlayer(out breakGoal)) { NextBreakAct(); break; }
                    }
                    if (MoveTo(breakGoal, BreakTrot, 0.35f, dt))
                    {
                        BreakVisits++;
                        ClearPath();
                        breakAct = BreakAct.BesidePlayer;
                        breakActTime = 0f;
                        breakActFor = Random.Range(3f, 6.5f);
                        Bark(0.35f);
                    }
                    else if (breakActTime > 14f) NextBreakAct();
                    break;

                case BreakAct.BesidePlayer:
                    rig.SitTarget = 1f;
                    rig.WagTarget = 0.85f;
                    lookOn = true;
                    lookPoint = cam.transform.position;
                    FacePlayer(dt);
                    // Stays only while the player stays; he doesn't tail them around the floor.
                    if (breakActTime > breakActFor || !NearPlayer(3.6f)) NextBreakAct();
                    break;
            }
        }

        void NextBreakAct()
        {
            rig.BowTarget = 0f;
            ClearPath();
            breakAct = BreakAct.Pick;
        }

        void PickBreakAct()
        {
            if (breakLeft <= 0f) { Enter(State.Waiting); return; }
            breakActTime = 0f;
            rig.BowTarget = 0f;
            if (breakWantsVisit)
            {
                breakWantsVisit = false;
                if (NearPlayer(24f) && SpotBesidePlayer(out breakGoal))
                {
                    nextSideAt = Time.time + 0.7f;
                    breakAct = BreakAct.ToPlayerSide;
                    return;
                }
            }
            // Companion moments (each with its own chance and cooldown; see Gift.cs, Fun.cs).
            if (TryBreakGift() || TryBreakZoomies()) return; // no naps on a break: he only sleeps in his bed
            float roll = Random.value;
            if (roll < 0.45f)
            {
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(1.5f, 4.5f);
                if (FloorNear(floorPos + new Vector3(r.x, 0f, r.y), 0.9f, out breakGoal)) { breakAct = BreakAct.Wander; return; }
            }
            if (roll < 0.72f)
            {
                breakAct = BreakAct.Sniff;
                breakActFor = Random.Range(1.4f, 3.2f);
                return;
            }
            breakAct = BreakAct.SitLook;
            breakActFor = Random.Range(2.5f, 6f);
            nextGlanceAt = 0f;
        }

        /// <summary>A spot at the player's side, a little ahead: visible when they glance over, never in the middle of the view.</summary>
        bool SpotBesidePlayer(out Vector3 spot)
        {
            Transform t = cam.transform;
            Vector3 forward = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = player.transform.forward;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float side = Vector3.Dot(floorPos - PlayerFloor, right) >= 0f ? 1f : -1f; // the side he's already on
            if (FloorNear(PlayerFloor + right * (side * 1.25f) + forward * 0.35f, 0.9f, out spot)) return true;
            return FloorNear(PlayerFloor - right * (side * 1.25f) + forward * 0.35f, 0.9f, out spot);
        }

        static bool RunSession_Open => TidyHero.UI.RunSession.FinishScreenOpen;
    }
}
