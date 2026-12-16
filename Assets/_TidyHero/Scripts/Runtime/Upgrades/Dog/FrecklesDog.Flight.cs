using TidyHero.Tidy;
using UnityEngine;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // Flying: a crouch, a jump, the hero pose with the cape streaming, a soft landing. He flies ABOVE his normal floor
    // path, so a wall can never be crossed; the height is checked against ceilings, door lintels and shelves a few
    // times a second and drops when the way ahead is lower. Used now and then: long trips, high slots, sometimes for fun.
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        enum FlyPhase { None, Liftoff, Cruise, Hover, Landing }

        const float CruiseAlt = 1.45f, FlySpeedScale = 1.5f, ClimbRate = 2.6f, SinkRate = 2.2f;

        FlyPhase flyPhase;
        float flyAlt, flyGoalAlt, flyClearAlt, flyTimer, nextFlyAt = 6f, nextClearAt;

        /// <summary>Tests: the next trip is flown.</summary>
        public bool ForceFlyNext { get; set; }
        public bool IsFlying => flyPhase != FlyPhase.None;
        public string FlyStateName => flyPhase.ToString();
        public float FlyHeight => flyAlt;
        public int Flights { get; private set; }

        static int SolidMask => ~((1 << ItemPhysics.ItemLayer) | (1 << ItemPhysics.PlayerLayer) | (1 << 31));

        /// <summary>Takes off for this trip if it is worth it (long way, high slot, or just for fun). Rate limited.</summary>
        void MaybeFly(Vector3 goal, bool highSlot)
        {
            if (flyPhase != FlyPhase.None) return;
            bool force = ForceFlyNext;
            if (!force && Time.time < nextFlyAt) return;
            float distance = FlatDist(floorPos, goal);
            float chance = highSlot ? 0.75f : distance > 10f ? 0.45f : distance > 3f ? 0.12f : 0f;
            if (!force && Random.value > chance) return;
            ForceFlyNext = false;
            nextFlyAt = Time.time + Random.Range(9f, 20f);
            BeginFlight(CruiseAlt);
        }

        void BeginFlight(float altitude)
        {
            if (flyPhase != FlyPhase.None) return;
            flyPhase = FlyPhase.Liftoff;
            flyTimer = 0f;
            flyGoalAlt = altitude;
            flyClearAlt = altitude;
            rig.CrouchTarget = 1f;
            Flights++;
            Debug.Log($"[TidyHero] Freckles: take-off #{Flights}");
        }

        /// <summary>Comes down wherever he is (his floor point is always valid).</summary>
        void Land()
        {
            if (flyPhase == FlyPhase.None || flyPhase == FlyPhase.Landing) return;
            if (flyPhase == FlyPhase.Liftoff)
            {
                flyPhase = FlyPhase.None;
                rig.CrouchTarget = 0f;
                return;
            }
            flyPhase = FlyPhase.Landing;
        }

        void CancelFlight()
        {
            flyPhase = FlyPhase.None;
            flyAlt = 0f;
            rig.FlyTarget = 0f;
            rig.CrouchTarget = 0f;
        }

        void UpdateFlight(float dt)
        {
            switch (flyPhase)
            {
                case FlyPhase.Liftoff:
                    flyTimer += dt;
                    if (flyTimer < 0.26f) break;
                    rig.CrouchTarget = 0f;
                    rig.FlyTarget = 1f;
                    flyPhase = FlyPhase.Cruise;
                    Puff(root.position + Vector3.up * 0.06f, 12);
                    PlayVoice(whooshClip, 0.5f, Random.Range(0.95f, 1.12f));
                    break;

                case FlyPhase.Cruise:
                case FlyPhase.Hover:
                    if (Time.time >= nextClearAt)
                    {
                        nextClearAt = Time.time + 0.08f;
                        flyClearAlt = ClearAltitude(flyGoalAlt);
                    }
                    flyAlt = Mathf.MoveTowards(flyAlt, flyClearAlt, (flyClearAlt < flyAlt ? ClimbRate * 1.5f : ClimbRate) * dt);
                    break;

                case FlyPhase.Landing:
                    flyAlt = Mathf.MoveTowards(flyAlt, 0f, SinkRate * dt);
                    if (flyAlt < 0.45f) rig.FlyTarget = 0f;
                    if (flyAlt <= 0f)
                    {
                        flyPhase = FlyPhase.None;
                        Puff(root.position + Vector3.up * 0.05f, 14);
                        PlayVoice(pawClip, 0.3f, 0.8f);
                    }
                    break;
            }
        }

        /// <summary>The highest height up to <paramref name="wanted"/> with room for him here and just ahead.</summary>
        float ClearAltitude(float wanted)
        {
            Vector3 ahead = Quaternion.Euler(0f, heading, 0f) * Vector3.forward * 0.55f;
            for (float alt = wanted; alt > 0.1f; alt -= 0.18f)
                if (RoomAt(floorPos, alt) && RoomAt(floorPos + ahead, alt)) return alt;
            return 0.08f;
        }

        static bool RoomAt(Vector3 floor, float alt) =>
            !Physics.CheckCapsule(floor + Vector3.up * (alt + 0.22f), floor + Vector3.up * (alt + 0.72f), 0.27f, SolidMask, QueryTriggerInteraction.Ignore);
    }
}
