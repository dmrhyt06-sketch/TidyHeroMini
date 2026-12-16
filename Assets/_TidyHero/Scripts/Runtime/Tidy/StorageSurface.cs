using System;
using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// Shelf boards / drawer floors on a piece of storage furniture, in its own space
    /// (x along the board, y up, front = -z). The mess generator puts tidy slots here.
    /// </summary>
    public class StorageSurface : MonoBehaviour
    {
        [Serializable]
        public struct Board
        {
            public float y, x0, x1, z, depth, height;
        }

        public Board[] boards = Array.Empty<Board>();
        [Tooltip("Space already taken by hand-placed slots: (board index, x from, x to).")]
        public List<Vector3> reserved = new();

        public Drawer Drawer => GetComponent<Drawer>();

        public bool IsFree(int board, float a, float b, List<Vector3> taken)
        {
            Board s = boards[board];
            if (a < s.x0 || b > s.x1) return false;
            foreach (Vector3 r in reserved) if ((int)r.x == board && a < r.z && b > r.y) return false;
            foreach (Vector3 r in taken) if ((int)r.x == board && a < r.z && b > r.y) return false;
            return true;
        }
    }
}
