using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>Every tidy item the game knows about (generated from the OpenSCAD families).</summary>
    [CreateAssetMenu(menuName = "TidyHero/Item Catalog", fileName = "ItemCatalog")]
    public class ItemCatalog : ScriptableObject
    {
        public List<TidyItemDefinition> items = new();

        public int Count => items.Count;

        public List<TidyItemDefinition> ForRoom(string roomId)
        {
            var result = new List<TidyItemDefinition>();
            foreach (TidyItemDefinition d in items) if (d && d.BelongsIn(roomId)) result.Add(d);
            return result;
        }
    }
}
