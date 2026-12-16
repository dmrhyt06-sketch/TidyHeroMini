using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.World
{
    public partial class WorldEventDirector
    {
        // =====================================================================
        // Smooth flight line for the sky creatures (owner: "the descent and the climb look like climbing stairs"; the body
        // hung head-down and kinked into a V). Two causes, both fixed here:
        //  - the lift over towers was max(raw need, blurred need): the raw part put back every step of the city skyline and
        //    let the creature drop off a tower almost vertically. Now: cone-dilated with a slope limit (LiftSlope), then
        //    blurred three times (no raw max; a margin keeps the clearance).
        //  - every spine bone sampled the route at its own path parameter, but lift / keep-out / weave are added per point, so
        //    in a dive the samples bunched or spread and the rigid chain had to fix it joint by joint (clamps = steps).
        //    Now the final 3D line (route + everything added to it) is sampled once per flight into a table, its pitch is
        //    limited (MaxPitchDeg) and smoothed, and the bones follow the leader by TRUE ARC LENGTH along it: one curve.
        // The head also moves at its true 3D speed (the path parameter is advanced by speed / (d arc / d param)).
        // =====================================================================

        const float LiftSlope = 0.5f;      // max lift climb / drop per meter of path (~27 deg)
        const float LiftMargin = 16f;      // extra height so the blur never dips under the clearance
        const float MaxPitchDeg = 32f;     // the flight line never climbs / dives steeper than this
        const float TrailStep = 2f;        // m of path parameter per table sample

        /// <summary>Test hook / measuring: false = the old lift (max of raw and blurred) and the per-point spine sampling.</summary>
        public bool CreatureSmoothRoute { get; set; } = true;

        sealed class CreatureTrail
        {
            public float d0, step;
            public Vector3[] p;
            public float[] arc;

            public static CreatureTrail Build(CreatureRoute route, float d0, float d1, float step)
            {
                int n = Mathf.Max(4, Mathf.CeilToInt((d1 - d0) / step) + 1);
                var t = new CreatureTrail { d0 = d0, step = step, p = new Vector3[n], arc = new float[n] };
                for (int k = 0; k < n; k++) t.p[k] = CreaturePoint(route, d0 + k * step);

                // Ground track: two box passes of +-10 m round off any corner the route / keep-out push left, so the curvature
                // stays below what the bend limit can follow (bones then never sit at their clamp in turns).
                var xs = new float[n];
                var zs = new float[n];
                for (int k = 0; k < n; k++) { xs[k] = t.p[k].x; zs[k] = t.p[k].z; }
                Blur(xs, 5); Blur(xs, 5);
                Blur(zs, 5); Blur(zs, 5);
                for (int k = 0; k < n; k++) { t.p[k].x = xs[k]; t.p[k].z = zs[k]; }
                // Pitch limit: raise the low side of anything steeper than MaxPitchDeg (both directions), then smooth the
                // heights (three box passes of +-20 m: the bottom of a swoop is a round curve the bend limit can follow).
                float tan = Mathf.Tan(MaxPitchDeg * Mathf.Deg2Rad);
                var y = new float[n];
                var h = new float[n];
                for (int k = 0; k < n; k++)
                {
                    y[k] = t.p[k].y;
                    if (k > 0) { Vector3 dd = t.p[k] - t.p[k - 1]; dd.y = 0f; h[k] = Mathf.Max(0.5f, dd.magnitude); }
                }
                for (int k = 1; k < n; k++) y[k] = Mathf.Max(y[k], y[k - 1] - tan * h[k]);
                for (int k = n - 2; k >= 0; k--) y[k] = Mathf.Max(y[k], y[k + 1] - tan * h[k + 1]);
                Blur(y, 10);
                Blur(y, 10);
                Blur(y, 10);
                for (int k = 0; k < n; k++) t.p[k].y = y[k];

                for (int k = 1; k < n; k++) t.arc[k] = t.arc[k - 1] + Vector3.Distance(t.p[k], t.p[k - 1]);
                return t;
            }

            static void Blur(float[] v, int r)
            {
                int n = v.Length;
                var c = (float[])v.Clone();
                for (int i = 0; i < n; i++)
                {
                    float s = 0f;
                    for (int j = -r; j <= r; j++) s += c[Mathf.Clamp(i + j, 0, n - 1)];
                    v[i] = s / (2 * r + 1);
                }
            }

            public float ArcAt(float d)
            {
                float f = Mathf.Clamp((d - d0) / step, 0f, p.Length - 1.001f);
                int k = (int)f;
                return Mathf.Lerp(arc[k], arc[k + 1], f - k) + (d < d0 ? d - d0 : 0f);
            }

            /// <summary>d arc / d path parameter at d.</summary>
            public float RateAt(float d)
            {
                float f = Mathf.Clamp((d - d0) / step, 0f, p.Length - 1.001f);
                int k = (int)f;
                return (arc[k + 1] - arc[k]) / step;
            }

            /// <summary>Point at arc length s along the line (Catmull-Rom between the samples; straight past both ends).</summary>
            public Vector3 At(float s)
            {
                int n = p.Length;
                if (s <= 0f) return p[0] + (p[0] - p[1]).normalized * -s;
                if (s >= arc[n - 1]) return p[n - 1] + (p[n - 1] - p[n - 2]).normalized * (s - arc[n - 1]);
                int lo = 0, hi = n - 1;
                while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (arc[mid] <= s) lo = mid; else hi = mid; }
                float u = (s - arc[lo]) / Mathf.Max(1e-4f, arc[lo + 1] - arc[lo]);
                Vector3 p0 = p[Mathf.Max(0, lo - 1)], p1 = p[lo], p2 = p[lo + 1], p3 = p[Mathf.Min(n - 1, lo + 2)];
                float u2 = u * u, u3 = u2 * u;
                return 0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
            }
        }

        /// <summary>Lift profile (smooth route): cone dilation with a slope limit, then three blur passes (see the header).</summary>
        static float[] SmoothLift(float[] raw)
        {
            int n = raw.Length;
            var v = new float[n];
            for (int i = 0; i < n; i++) v[i] = raw[i] > 0f ? raw[i] + LiftMargin : 0f;
            float fall = LiftSlope * CreatureLiftStep;
            for (int i = 1; i < n; i++) v[i] = Mathf.Max(v[i], v[i - 1] - fall);
            for (int i = n - 2; i >= 0; i--) v[i] = Mathf.Max(v[i], v[i + 1] - fall);
            for (int pass = 0; pass < 3; pass++)
            {
                var c = (float[])v.Clone();
                for (int i = 0; i < n; i++)
                {
                    float s = 0f;
                    for (int j = -3; j <= 3; j++) s += c[Mathf.Clamp(i + j, 0, n - 1)];
                    v[i] = s / 7f;
                }
            }
            return v;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Test hooks (measuring the flight line): joint-frames where the bend clamp engaged, the largest joint angle
        /// (deg), the steepest bone pitch (deg) since reset; per-frame trace while <see cref="CreatureTraceOn"/>:
        /// t, head x, y, z, max pitch, max joint angle, clamps this frame, jaw.</summary>
        public int CreatureBendClamps { get; set; }
        public float CreatureMaxJointDeg { get; set; }
        public float CreatureMaxPitchDeg { get; set; }
        public bool CreatureTraceOn { get; set; }
        public readonly List<float> CreatureTrace = new();
#endif
    }
}
