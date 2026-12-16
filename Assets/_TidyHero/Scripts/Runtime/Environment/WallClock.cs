using System;
using UnityEngine;

namespace TidyHero.Environment
{
    /// <summary>
    /// A wall clock's hands (models tr_clock_*): the real local time. Hour and minute glide, the second hand ticks with a
    /// small comic overshoot. Only works while the face is in a camera's view; no allocations.
    /// </summary>
    public class WallClock : MonoBehaviour
    {
        [SerializeField] Transform hour, minute, second;
        [SerializeField] Renderer face;

        const float TickSeconds = 0.24f;

        void Update()
        {
            if (face && !face.isVisible) return;
            double now = DateTime.Now.TimeOfDay.TotalSeconds % 43200.0;
            float s = (float)now, whole = (float)Math.Floor(now), frac = (float)(now - Math.Floor(now));
            // The tick: past the mark, back, then still until the next second.
            float k = Mathf.Clamp01(frac / TickSeconds);
            float tick = 1f - Mathf.Cos(k * Mathf.PI * 2.5f) * (1f - k) * (1f - k) * (1f - k);
            second.localRotation = Quaternion.Euler(0f, 0f, -(Mathf.Repeat(whole, 60f) - 1f + tick) * 6f);
            minute.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Repeat(s / 60f, 60f) * 6f);
            hour.localRotation = Quaternion.Euler(0f, 0f, -s / 120f);
        }

        /// <summary>Tests: degrees clockwise from 12 (hour, minute, second).</summary>
        public Vector3 HandDegrees => new(Mathf.Repeat(-hour.localEulerAngles.z, 360f), Mathf.Repeat(-minute.localEulerAngles.z, 360f), Mathf.Repeat(-second.localEulerAngles.z, 360f));
    }
}
