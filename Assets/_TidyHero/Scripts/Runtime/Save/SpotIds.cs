using System.Collections.Generic;
using TidyHero.Tidy;
using UnityEngine;

namespace TidyHero.Save
{
    /// <summary>
    /// Stable ids for the places items go, the same on every build of the same scene (no instance ids or
    /// hierarchy order): a display fixture is <c>"{family}.{owner}"</c>, an exact slot is the id of the item it
    /// takes. If two ever share an id, the later ones (sorted by position, x then z, rounded to cm) get
    /// <c>"#2"</c>, <c>"#3"</c>… Built from the live lists once all fixtures/slots are enabled (Start or later).
    /// </summary>
    public static class SpotIds
    {
        public static List<(string id, DisplayFixture fixture)> Fixtures()
        {
            var list = new List<DisplayFixture>();
            foreach (DisplayFixture f in DisplayFixture.All) if (f) list.Add(f);
            list.Sort((a, b) =>
            {
                int c = string.CompareOrdinal(Base(a), Base(b));
                return c != 0 ? c : ComparePos(a.transform.position, b.transform.position);
            });
            var result = new List<(string, DisplayFixture)>(list.Count);
            string last = null;
            int n = 0;
            foreach (DisplayFixture f in list)
            {
                string b = Base(f);
                n = b == last ? n + 1 : 1;
                last = b;
                result.Add((n == 1 ? b : b + "#" + n, f));
            }
            return result;
        }

        public static List<(string id, PlacementSlot slot)> Slots()
        {
            var list = new List<PlacementSlot>();
            foreach (PlacementSlot s in PlacementSlot.All) if (s && s.AcceptedItem) list.Add(s);
            list.Sort((a, b) =>
            {
                int c = string.CompareOrdinal(a.AcceptedItem.itemId, b.AcceptedItem.itemId);
                return c != 0 ? c : ComparePos(a.transform.position, b.transform.position);
            });
            var result = new List<(string, PlacementSlot)>(list.Count);
            string last = null;
            int n = 0;
            foreach (PlacementSlot s in list)
            {
                string b = s.AcceptedItem.itemId;
                n = b == last ? n + 1 : 1;
                last = b;
                result.Add((n == 1 ? b : b + "#" + n, s));
            }
            return result;
        }

        static string Base(DisplayFixture f) => f.Family + "." + f.Owner;

        static int ComparePos(Vector3 a, Vector3 b)
        {
            int c = Mathf.RoundToInt(a.x * 100f).CompareTo(Mathf.RoundToInt(b.x * 100f));
            return c != 0 ? c : Mathf.RoundToInt(a.z * 100f).CompareTo(Mathf.RoundToInt(b.z * 100f));
        }
    }
}
