using UnityEngine;

namespace TidyHero.Intro
{
    /// <summary>
    /// The landing doors the elevator passes on its way up (built by BlockoutBuilder.BuildElevator).
    /// A small pool of landing units is recycled treadmill style: each unit owns the floors n with
    /// n mod pool size = its index and shows whichever of them is nearest the cab. Floor n sits at
    /// world y = topY + (n - topFloor) * floorHeight + offset, where offset follows the ride (see
    /// <see cref="Show"/>); at the end of the ride (and before it) the units rest at their real heights
    /// right under the top floor, so the last one meets the real portal without a pop.
    /// </summary>
    public class ElevatorLandings : MonoBehaviour
    {
        [System.Serializable]
        public class Unit
        {
            public Transform root;
            [Tooltip("Every text that shows the floor number (plate, painted on the door leaves, their shadows).")]
            public TextMesh[] numbers;
            public TextMesh label;
            public GameObject sign;
            public Renderer door;
            [System.NonSerialized] public int floor = int.MinValue;
        }

        [SerializeField] Unit[] units;
        [SerializeField] Material[] doorVariants;
        [SerializeField] float floorHeight = 4f;
        [SerializeField] int topFloor = 88;
        [Tooltip("World y of the top floor (the reception).")]
        [SerializeField] float topY;

        public float FloorHeight => floorHeight;

        /// <summary>Used by the scene builder (the units are a serializable class array).</summary>
        public void Configure(Unit[] pool, Material[] doors, float height, int top, float topWorldY)
        {
            units = pool;
            doorVariants = doors;
            floorHeight = height;
            topFloor = top;
            topY = topWorldY;
        }

        // Level signs of our own: floor -> label (anything else shows no sign).
        static readonly int[] LabelFloors = { 1, 9, 21, 34, 47, 60, 73, 87 };
        static readonly string[] Labels = { "LOBBY", "MAIL ROOM", "HANGAR", "R&D", "MED BAY", "SIM DECK", "COMMS", "SERVICE" };

        static string[] numbers;
        public static string Number(int n)
        {
            if (numbers == null)
            {
                numbers = new string[200];
                for (int i = 0; i < numbers.Length; i++) numbers[i] = i.ToString();
            }
            return n >= 0 && n < numbers.Length ? numbers[n] : n.ToString();
        }

        void Awake()
        {
            // Fonts are dynamic: put every glyph the landings need into the font texture once, up front.
            if (units != null && units.Length > 0 && units[0].numbers.Length > 0 && units[0].numbers[0].font)
                units[0].numbers[0].font.RequestCharactersInTexture("0123456789LOBYMAIRNGD&ESCVHQ ");
            foreach (Unit u in units) u.floor = int.MinValue;
            Show(topFloor, topY);
        }

        /// <summary>
        /// Places the units for the virtual floor position <paramref name="floorValue"/> (1 .. topFloor, the
        /// floor whose landing is level with the cab floor) with the cab floor at world y <paramref name="cabY"/>.
        /// </summary>
        public void Show(float floorValue, float cabY)
        {
            int count = units.Length;
            int first = Mathf.FloorToInt(floorValue) - (count - 1) / 2;
            for (int j = 0; j < count; j++)
            {
                int n = first + j;
                Unit u = units[((n % count) + count) % count];
                bool visible = n >= 1 && n < topFloor; // the top floor itself is the real reception portal
                if (u.root.gameObject.activeSelf != visible) u.root.gameObject.SetActive(visible);
                if (!visible) continue;
                if (u.floor != n) Assign(u, n);
                Vector3 p = u.root.position;
                p.y = cabY + (n - floorValue) * floorHeight;
                u.root.position = p;
            }
        }

        void Assign(Unit u, int n)
        {
            u.floor = n;
            string s = Number(n);
            foreach (TextMesh t in u.numbers) t.text = s;
            if (doorVariants != null && doorVariants.Length > 0)
            {
                // Stable, uneven variety (neighbours never share a door color).
                int v = n == 1 ? 0 : (n * 5 + n / 3) % doorVariants.Length; // steps of 1 or 2 (mod 4)
                u.door.sharedMaterial = doorVariants[v];
            }
            int label = System.Array.IndexOf(LabelFloors, n);
            if (u.sign) u.sign.SetActive(label >= 0);
            if (label >= 0 && u.label) u.label.text = Labels[label];
        }
    }
}
