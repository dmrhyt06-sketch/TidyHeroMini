using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// The reception (lobby) kit, models rc_* from Modeling/OpenSCAD/models/rc_kit.scad (gen_rooms.ps1 + export_armory.ps1).
    /// Owner: "detailed like the other rooms, but simple and minimal; few models, and big". Six models in all: the walnut and
    /// travertine reception desk (focal, the Team emblem inlaid in its front), the elevator portal (walnut ring, brass reveal,
    /// travertine plinths; placed by BuildElevator), the elevator wall's cladding (walnut panels, slat band), two benches, two
    /// planter trees and one new big piece, the floor medallion in front of the elevator. Reception paints (cream / walnut,
    /// warm, brass) from ReceptionMaterial. The floor stays open: the heap spills in here, Freckles' bed (DogBedPos) and his
    /// paths, the elevator doors and the arch to the hall stay clear.
    /// </summary>
    public static partial class BlockoutBuilder
    {
        static void ReceptionKit(Room r)
        {
            Transform k = Child(r.furniture, "Lobi Kiti");
            // Desk: front bulges toward the elevator, chord ~5.3 m (z -2.3..-0.6); lanes either side to the arch stay 1.2 m+.
            ReceptionPart("rc_desk", k, new Vector3(0f, 0f, -1.2f), 0f, "suitDark", "accent", "rubber");
            // Elevator wall cladding either side of the portal (on the wall face z -8.9, facing the room). Flat relief: no collider.
            ReceptionPart("rc_wall", k, new Vector3(0f, 0f, -8.9f), 180f);
            // Benches along the glass, their long side to the room.
            ReceptionPart("rc_bench", k, new Vector3(-6.2f, 0f, -4.5f), -90f, "*");
            ReceptionPart("rc_bench", k, new Vector3(6.2f, 0f, -4.5f), 90f, "*");
            // Two big planter trees in the back corners (only the planter is solid, like the hall trees).
            // Canopy radius ~0.98 m: 15+ cm clear of the wall cladding (front z -8.835) and the side glass (x +-6.94).
            ReceptionPart("rc_plant", k, new Vector3(-5.7f, 0f, -7.7f), 200f, "suitDark", "gold", "rubber", "stoneDark");
            ReceptionPart("rc_plant", k, new Vector3(5.7f, 0f, -7.7f), 20f, "suitDark", "gold", "rubber", "stoneDark");
            // The one new piece: a big flat floor medallion in front of the elevator (6 mm, no collider, no hatching, no shadow).
            GameObject inlay = ReceptionPart("rc_inlay", k, new Vector3(0f, 0f, -5.5f), 0f);
            if (inlay)
                foreach (MeshRenderer mr in inlay.GetComponentsInChildren<MeshRenderer>())
                {
                    mr.sharedMaterials = new[] { mr.sharedMaterials[0] };
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
        }

        /// <summary>
        /// Places one rc_* model with the reception paints. `solid` = the parts that get mesh colliders ("*" = all, none = no
        /// collider). Light lines and screens get no hatching and no shadow.
        /// </summary>
        static GameObject ReceptionPart(string id, Transform parent, Vector3 pos, float yaw, params string[] solid)
        {
            bool allSolid = System.Array.IndexOf(solid, "*") >= 0;
            GameObject go = Furn(id, parent, pos, yaw, collider: false);
            if (!go) return null;
            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] mats = mr.sharedMaterials;
                Material paint = ReceptionMaterial(mr.name);
                if (paint) mats[0] = paint;
                if (mr.name is "ledWhite" or "screen")
                {
                    mats = new[] { mats[0] };
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                mr.sharedMaterials = mats;
                bool hasCollider = mr.name != "ledWhite" && (allSolid || System.Array.IndexOf(solid, mr.name) >= 0);
                if (hasCollider) mr.gameObject.AddComponent<MeshCollider>().sharedMesh = mr.GetComponent<MeshFilter>().sharedMesh;
            }
            return go;
        }

        /// <summary>Reception paints: walnut, deep walnut, travertine, cream, brass, caramel leather, Team violet, warm light.</summary>
        static Material ReceptionMaterial(string part)
        {
            switch (part)
            {
                case "suitDark": return M.wood;                      // walnut
                case "metal": return M.metal;
                case "gold": return GearMaterial("gold");           // brass
                case "accent": return GearMaterial("stoneLight");   // travertine
                case "ledWhite": return M.ledWarm;                   // warm light lines
            }
            string key = "reception:" + part;
            if (M.gear.TryGetValue(key, out Material cached)) return cached;
            (string name, string hex, float s) = part switch
            {
                "rubber" => ("Reception_DeepWalnut", "5E3C2C", 0.3f),     // kicks, reveals, the portal's inner panel
                "paintSteel" => ("Reception_CreamPanel", "E6D2AE", 0.35f), // slat backer, desk leather top
                "cream" => ("Reception_Cream", "F3E6CB", 0.35f),
                "fabricTeal" => ("Reception_Leather", "C8874E", 0.3f),    // caramel bench leather
                "paintTeam" => ("Reception_TeamViolet", "7E3F9E", 0.3f),  // Team emblem (desk, floor medallion)
                _ => (null, null, 0f),                                    // tree parts, screen: the shared paints
            };
            if (name == null) return null;
            Material mat = LitMat(name, Hex(hex), s);
            M.gear[key] = mat;
            return mat;
        }
    }
}
