using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.World
{
    /// <summary>Catmull-Rom path through points, sampled by distance so things move at constant speed.</summary>
    public class PathCurve
    {
        readonly Vector3[] points;
        readonly List<float> lengths = new();
        readonly List<Vector3> samples = new();

        public float Length { get; }

        public PathCurve(params Vector3[] pts)
        {
            points = pts;
            const int perSegment = 40;
            Vector3 prev = Evaluate01(0f);
            float total = 0f;
            int steps = perSegment * (points.Length - 1);
            for (int i = 0; i <= steps; i++)
            {
                Vector3 p = Evaluate01(i / (float)steps);
                total += Vector3.Distance(prev, p);
                samples.Add(p);
                lengths.Add(total);
                prev = p;
            }
            Length = total;
        }

        /// <summary>Position at a distance along the path (clamped).</summary>
        public Vector3 At(float distance)
        {
            distance = Mathf.Clamp(distance, 0f, Length);
            int lo = 0, hi = lengths.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (lengths[mid] < distance) lo = mid; else hi = mid;
            }
            float span = lengths[hi] - lengths[lo];
            float k = span > 1e-5f ? (distance - lengths[lo]) / span : 0f;
            // Evaluate the spline itself between the arc-length samples (not a polyline): the tangent turns smoothly, so a
            // body laid along the path (the sky creature) never steps from one sample segment to the next.
            int steps = lengths.Count - 1;
            return Evaluate01((lo + k) / steps);
        }

        public Vector3 Tangent(float distance)
        {
            Vector3 d = At(distance + 1f) - At(distance - 1f);
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
        }

        Vector3 Evaluate01(float t)
        {
            int segs = points.Length - 1;
            float f = Mathf.Clamp01(t) * segs;
            int i = Mathf.Min((int)f, segs - 1);
            float u = f - i;
            Vector3 p0 = points[Mathf.Max(i - 1, 0)], p1 = points[i], p2 = points[i + 1], p3 = points[Mathf.Min(i + 2, segs)];
            return 0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u + (-p0 + 3f * p1 - 3f * p2 + p3) * u * u * u);
        }
    }
}
