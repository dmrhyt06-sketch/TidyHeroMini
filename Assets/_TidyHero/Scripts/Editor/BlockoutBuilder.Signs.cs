using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Room name signs on the OUTSIDE of the doorways (owner: "names outside, not inside"): the player reads where a door
    /// leads before going in. Models sign_* (OpenSCAD models/sign_kit.scad, Bangers 3D letters on a framed plate, a room
    /// motif either side), painted in the destination room's identity colours. Names = the rooms' display names
    /// (BuildRooms -> RoomZone, shown on the HUD room card). Wall pieces: back 2 mm off the wall face, no colliders,
    /// no shadows, no hatching, no lights. Above every door: clear of the hall trees (palms 2.41 m), the soffits and the
    /// rack lamps (the hall has none).
    /// </summary>
    public static partial class BlockoutBuilder
    {
        static void RoomNameSigns(Transform arch)
        {
            Transform root = Child(arch, "Oda Tabelaları");
            const float hallW = -10.898f, hallE = 10.898f, hallN = 22.898f, y = 2.9f;
            // Great Hall -> the rooms (hall walls are 8 m tall: the signs sit above the 2.6 m doors, over the palms).
            NameSign(root, "sign_armory", "armory", new Vector3(hallW, y, 7.5f), -90f);
            NameSign(root, "sign_training", "training", new Vector3(hallW, y, 19.5f), -90f);
            NameSign(root, "sign_lab", "lab", new Vector3(hallE, y, 7.5f), 90f);
            // Closed rooms, a size smaller, in the shared lavender-grey (their maintenance dressing stays).
            NameSign(root, "sign_briefing", "closed", new Vector3(hallE, y, 20.5f), 90f);
            NameSign(root, "sign_lounge", "closed", new Vector3(-3.5f, y, hallN), 0f);
            NameSign(root, "sign_wc", "closed", new Vector3(7.75f, y, hallN), 0f);
            // Reception -> hall: the arch reaches the soffit, so one sign on each pier beside it.
            foreach (float x in new[] { -5.5f, 5.5f })
                NameSign(root, "sign_hall", "hall", new Vector3(x, 2.75f, 0.898f), 0f);
            // The blast door's two signs (armory <-> training, each side names the room behind it) belong to the rooms' wall
            // art (TrainingWallArt, ArmoryKit), so the lamp checks cover them.
        }

        /// <summary>Frame / plate / letters / motif colours per destination room (identity colour + its deep tone + cream).</summary>
        static readonly Dictionary<string, (string frame, string plate, string letters, string motif)> SignColors = new()
        {
            ["armory"] = ("C9534A", "3A4A6B", "F3E9D6", "9DB2D4"),     // red frame, steel navy plate, light steel shields
            ["training"] = ("E4A84A", "5B3B5C", "F6E7CF", "E07A45"),   // gym yellow, plum, orange dumbbells
            ["lab"] = ("6FBF5A", "2C6266", "EAF7EF", "8FD9C3"),        // lab green, teal, mint flasks
            ["hall"] = ("E0B54A", "4B3780", "F6EDD8", "E0B54A"),       // gold, violet, gold domes
            ["closed"] = ("9A93B3", "4A4563", "DCD6E8", "9A93B3"),     // lavender grey
        };

        static GameObject NameSign(Transform parent, string id, string palette, Vector3 pos, float yaw)
        {
            GameObject go = Furn(id, parent, pos, yaw, collider: false);
            if (!go) return null;
            var c = SignColors[palette];
            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                string hex = mr.name switch { "gold" => c.frame, "suitDark" => c.plate, "cream" => c.letters, "red" => c.motif, _ => null };
                if (hex == null) continue;
                string key = $"sign:{palette}:{mr.name}";
                if (!M.gear.TryGetValue(key, out Material mat))
                    M.gear[key] = mat = LitMat($"Sign_{palette}_{mr.name}", Hex(hex), 0.35f);
                // Flat graphics: no hatching overlay (second material), no shadow.
                mr.sharedMaterials = new[] { mat };
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }
    }
}
