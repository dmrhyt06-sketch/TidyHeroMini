using UnityEngine;

namespace TidyHero.Upgrades.Dog
{
    /// <summary>
    /// Freckles' bed (reception, model <c>dog_bed</c>, placed by the scene builder): where he goes to sleep when his
    /// energy runs out (FrecklesDog.Energy.cs). Origin = floor centre of the bed, front (the dipped bolster) = -Z, long
    /// axis = Z: he steps in over the dip, turns on the cushion and lies along the long axis looking out over the dip.
    /// No collider: the floor navmesh runs under it, he walks in through the dip and lies on the cushion.
    /// Sizes mirror <c>models/dog_bed.scad</c> (outer 1.20 x 1.44, bolster 0.16, cushion top 0.08).
    /// </summary>
    public class FrecklesBed : MonoBehaviour
    {
        /// <summary>Top of the cushion above the floor (base + pad).</summary>
        public const float PadTop = 0.08f;
        /// <summary>Half sizes of the outer plan (x across, z along the long axis) and of the cushion inside the bolster.</summary>
        public const float OuterHalfWidth = 0.60f, OuterHalfLength = 0.72f, InnerHalfWidth = 0.44f, InnerHalfLength = 0.56f;

        public static FrecklesBed Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void OnEnable() => Instance = this;
        void OnDisable() { if (Instance == this) Instance = null; }

        /// <summary>Floor point in the middle of the cushion.</summary>
        public Vector3 RestPoint => transform.position;

        /// <summary>Heading (degrees) that looks out over the dipped front.</summary>
        public float FacingOut => transform.eulerAngles.y + 180f;

        /// <summary>Unit vector (flat) out over the dipped front.</summary>
        public Vector3 OutDir => -transform.forward;

        /// <summary>Floor point in front of the dip where he lines up before stepping in.</summary>
        public Vector3 Doorstep => transform.TransformPoint(new Vector3(0f, 0f, -(OuterHalfLength + 0.38f)));

        /// <summary>Floor point beside the front corner on the side of <paramref name="from"/> (the way round, never over the bolster).</summary>
        public Vector3 CornerFor(Vector3 from)
        {
            float side = transform.InverseTransformPoint(from).x >= 0f ? 1f : -1f;
            return transform.TransformPoint(new Vector3(side * (OuterHalfWidth + 0.42f), 0f, -(OuterHalfLength + 0.3f)));
        }

        /// <summary>True when <paramref name="p"/> is beside or behind the front line: he goes round the corner first.</summary>
        public bool NeedsCorner(Vector3 p)
        {
            Vector3 l = transform.InverseTransformPoint(p);
            return l.z > -(OuterHalfLength + 0.15f);
        }

        /// <summary>Tests: a floor point on the bolster ring itself (not on the cushion, not in the front dip).</summary>
        public bool OverRim(Vector3 p)
        {
            Vector3 l = transform.InverseTransformPoint(p);
            float ax = Mathf.Abs(l.x), az = Mathf.Abs(l.z);
            if (ax >= OuterHalfWidth || az >= OuterHalfLength) return false;
            if (ax < InnerHalfWidth && az < InnerHalfLength) return false;
            return !(ax < 0.24f && l.z < 0f); // the dip
        }

        /// <summary>A floor point on the cushion (inside the bolster).</summary>
        public bool Contains(Vector3 p)
        {
            Vector3 l = transform.InverseTransformPoint(p);
            return Mathf.Abs(l.x) < InnerHalfWidth + 0.02f && Mathf.Abs(l.z) < InnerHalfLength + 0.02f;
        }
    }
}
