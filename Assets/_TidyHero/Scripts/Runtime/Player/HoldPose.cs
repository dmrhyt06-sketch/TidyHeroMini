using System.Collections.Generic;
using TidyHero.Tidy;
using UnityEngine;

namespace TidyHero.Player
{
    /// <summary>How an item is held in the hands.</summary>
    public enum HoldStyle
    {
        /// <summary>Picked from the item's proportions (long → diagonal, flat → face, else upright).</summary>
        Auto,
        /// <summary>Stands up, front turned three-quarters toward the screen center, top tipped toward the eye.</summary>
        Upright,
        /// <summary>Long things (staffs, spears, bows, hammers): leaning across the view, top toward the center.</summary>
        Diagonal,
        /// <summary>Flat things (shields, plates, discs): the broad face turned toward the player.</summary>
        Face,
    }

    /// <summary>
    /// The resting rotation of an item in the hands, per catalog family (falls back to the item's proportions).
    /// Rotations are relative to the line of sight to the hand point, so the pose reads the same wherever the
    /// hand point sits on screen. Item space: Y up, front -Z (OpenSCAD -Y); catalog items are modeled lying on
    /// their back, so for flat items +Y is the decorated face.
    /// </summary>
    public static class HoldPose
    {
        readonly struct Entry
        {
            public readonly HoldStyle Style;
            public readonly bool Flip; // long axis the other way round (Diagonal)
            public Entry(HoldStyle style, bool flip = false) { Style = style; Flip = flip; }
        }

        static readonly Dictionary<string, Entry> Families = new()
        {
            // armory
            { "round_shield", new Entry(HoldStyle.Face) },
            { "polearm", new Entry(HoldStyle.Diagonal) },
            { "war_hammer", new Entry(HoldStyle.Diagonal, flip: true) }, // modeled standing on its head
            { "throwing_blade", new Entry(HoldStyle.Face) },
            { "power_gauntlet", new Entry(HoldStyle.Upright) },
            { "energy_bow", new Entry(HoldStyle.Diagonal) },
            { "wrist_launcher", new Entry(HoldStyle.Upright) },
            // training
            { "dumbbell", new Entry(HoldStyle.Upright) },
            { "kettlebell", new Entry(HoldStyle.Upright) },
            { "weight_plate", new Entry(HoldStyle.Face) },
            { "medicine_ball", new Entry(HoldStyle.Upright) },
            { "baton_staff", new Entry(HoldStyle.Diagonal) },
            { "water_bottle", new Entry(HoldStyle.Upright) },
            // lab
            { "power_cell", new Entry(HoldStyle.Upright) },
            { "power_core", new Entry(HoldStyle.Face) },
            { "serum_vial", new Entry(HoldStyle.Upright) },
            { "gadget_capsule", new Entry(HoldStyle.Upright) },   // test tube racks stand
            { "energy_crystal", new Entry(HoldStyle.Upright) },
            { "specimen_jar", new Entry(HoldStyle.Upright) },
            { "data_disc", new Entry(HoldStyle.Upright) },        // hazmat canisters stand
        };

        // Target directions in "line of sight" space (+Z = away from the eye, +X = right, +Y = up).
        static readonly Vector3 DiagonalLong = new Vector3(-0.62f, 0.72f, 0.32f).normalized;  // top leans left, a bit away
        static readonly Vector3 DiagonalFace = new Vector3(-0.2f, 0.12f, -1f).normalized;
        static readonly Vector3 FaceNormal = new Vector3(-0.34f, 0.16f, -1f).normalized;      // turned toward the screen center
        static readonly Vector3 FaceUp = new Vector3(0.1f, 1f, 0f).normalized;
        static readonly Vector3 PistolBarrel = new Vector3(0.5f, 0.06f, 0.86f).normalized;   // forward, a bit right: right side in 3/4 view
        static readonly Vector3 PistolUp = new Vector3(0f, 1f, -0.22f).normalized;            // top tipped toward the eye
        static readonly Quaternion UprightTurn = Quaternion.Euler(-16f, 32f, 0f);               // top tipped toward the eye, 3/4 view

        public static HoldStyle StyleFor(TidyItemDefinition def, Bounds local)
        {
            if (def && !string.IsNullOrEmpty(def.family) && Families.TryGetValue(def.family, out Entry e) && e.Style != HoldStyle.Auto) return e.Style;
            Sort(local.size, out int big, out int mid, out int small);
            Vector3 s = local.size;
            if (s[big] >= 2.2f * Mathf.Max(0.001f, s[mid])) return HoldStyle.Diagonal;
            if (s[small] <= 0.4f * s[mid]) return HoldStyle.Face;
            return HoldStyle.Upright;
        }

        /// <summary>Rotation of the item relative to the line of sight to its hand point.</summary>
        public static Quaternion For(TidyItemDefinition def, Bounds local)
        {
            // Blasters (energy_bow's alt set for Ember / Spark / Team) are held like a pistol: grip down, barrel forward,
            // turned a bit to the right so the decorated right side shows. Modeled lying on the left side:
            // barrel +X, top +Z (Unity), right side +Y.
            if (def && def.category == "Blaster")
                return Map(Vector3.right, Vector3.forward, PistolBarrel, PistolUp);
            HoldStyle style = StyleFor(def, local);
            bool flip = def && !string.IsNullOrEmpty(def.family) && Families.TryGetValue(def.family, out Entry e) && e.Flip;
            Sort(local.size, out int big, out _, out int small);
            switch (style)
            {
                case HoldStyle.Diagonal:
                {
                    // Long axis: the end farther from the pivot (head of a hammer, top of a staff) goes up.
                    float c = local.center[big];
                    float sign = Mathf.Abs(c) > local.size[big] * 0.04f ? Mathf.Sign(c) : 1f;
                    if (flip) sign = -sign;
                    Vector3 along = Axis(big) * sign;
                    Vector3 face = FaceAxis(small);
                    return Map(face, along, DiagonalFace, DiagonalLong);
                }
                case HoldStyle.Face:
                {
                    Vector3 face = FaceAxis(small);
                    // In-plane "up": the far edge of a lying item (+Z), or +Y when the item stands on its edge.
                    Vector3 up = small == 1 ? Vector3.forward : Vector3.up;
                    return Map(face, up, FaceNormal, FaceUp);
                }
                default:
                    return UprightTurn;
            }
        }

        /// <summary>Rotation taking item axis <paramref name="itemFwd"/> to <paramref name="toFwd"/> and <paramref name="itemUp"/> (roughly) to <paramref name="toUp"/>.</summary>
        static Quaternion Map(Vector3 itemFwd, Vector3 itemUp, Vector3 toFwd, Vector3 toUp)
        {
            Quaternion from = Quaternion.LookRotation(itemFwd, itemUp);
            Quaternion to = Quaternion.LookRotation(toFwd, toUp);
            return to * Quaternion.Inverse(from);
        }

        static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        /// <summary>The side of the thin axis that is "the face": top for lying items, front (-Z) or -X otherwise.</summary>
        static Vector3 FaceAxis(int i) => i == 1 ? Vector3.up : i == 2 ? Vector3.back : Vector3.left;

        static void Sort(Vector3 s, out int big, out int mid, out int small)
        {
            big = s.x >= s.y ? (s.x >= s.z ? 0 : 2) : (s.y >= s.z ? 1 : 2);
            small = s.x <= s.y ? (s.x <= s.z ? 0 : 2) : (s.y <= s.z ? 1 : 2);
            if (small == big) small = (big + 1) % 3;
            mid = 3 - big - small;
        }
    }
}
