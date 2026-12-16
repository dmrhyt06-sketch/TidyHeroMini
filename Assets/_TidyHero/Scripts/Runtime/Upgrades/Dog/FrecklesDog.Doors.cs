using TidyHero.Environment;
using UnityEngine;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // The blast door: it isn't in the floor navmesh, so his paths run straight through it. He opens it early enough to
    // arrive at an open door; if he starts too close to it he waits that second in front of the leaves.
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        const float DoorSlab = 0.34f;

        /// <summary>Tests: seconds he stood waiting in front of a door.</summary>
        public float DoorWaited { get; private set; }

        /// <summary>Does the rest of his current walk enter the door's opening? Distance along the path and where (local X).</summary>
        public bool PathEnters(BlastDoor door, out float distance, out float x)
        {
            distance = float.MaxValue;
            x = 0f;
            if (!hasPath) return false;
            Vector3 n = door.Normal, r = door.Right, c = door.Center, a = floorPos;
            float da = Vector3.Dot(a - c, n), xa = Vector3.Dot(a - c, r), along = 0f;
            for (int i = Mathf.Clamp(cornerIndex, 0, cornerCount); i < cornerCount; i++)
            {
                Vector3 b = corners[i];
                float db = Vector3.Dot(b - c, n), xb = Vector3.Dot(b - c, r), len = FlatDist(a, b);
                // First point of the segment inside the slab |d| < DoorSlab (-1 = none).
                float t = Mathf.Abs(da) <= DoorSlab ? 0f
                        : da > 0f ? (db <= DoorSlab ? (da - DoorSlab) / (da - db) : -1f)
                        : db >= -DoorSlab ? (-DoorSlab - da) / (db - da) : -1f;
                if (t >= 0f)
                {
                    float at = Mathf.Lerp(xa, xb, t);
                    if (Mathf.Abs(at) < door.HalfWidth + 0.1f)
                    {
                        distance = along + len * t;
                        x = at;
                        return true;
                    }
                }
                along += len;
                a = b;
                da = db;
                xa = xb;
            }
            return false;
        }

        /// <summary>MoveTo: 0..1 on his speed; opens the door ahead in time.</summary>
        float DoorGate(float speed, float dt)
        {
            if (!hasPath) return 1f;
            var doors = BlastDoor.All;
            for (int i = 0; i < doors.Count; i++)
            {
                BlastDoor door = doors[i];
                if (!PathEnters(door, out float dist, out float x)) continue;
                if (dist < Mathf.Max(speed, rig.Speed) * 1.75f + 0.9f) door.Open();
                if (door.IsClearAt(x)) continue;
                float gate = Mathf.Clamp01((dist - 0.32f) / 1.1f);
                if (gate < 0.1f) { gate = 0f; DoorWaited += dt; }
                return gate;
            }
            return 1f;
        }
    }
}
