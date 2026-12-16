using System.Collections.Generic;
using TidyHero.Audio;
using UnityEngine;

namespace TidyHero.World
{
    /// <summary>
    /// The sky base's sound (owner: "add a sound effect for the sky base"; round 32: redone for the flying battleship - turbine
    /// roar, jet whine, pulsing lift wash, hull groans, radar pings, a two-blast warship horn) and its cyan thruster glow
    /// (<see cref="StepSkyBaseGlow"/>, a property block on the "Screen" part). The engine loop and the horn are rendered on a
    /// worker thread from Awake (<see cref="CityAudio.SkyBaseEngineSamples"/>, <see cref="CityAudio.SkyBaseHornSamples"/>);
    /// the clips are made at the first pass. The loop plays on an "Engine Voice" child at the fans' centre through the shared
    /// loop mixer (<see cref="StartLoop"/>: event fade, lane / explosion ducking, x Effects), with log rolloff, a low-pass that
    /// opens as the base comes closer and its own gentle doppler (pitch from the radial speed, +-5 % max; Unity's doppler stays
    /// off so frame jitter can't warble it). One horn call per pass, a little before the closest point, through the lane.
    /// </summary>
    public partial class WorldEventDirector
    {
        const float SkyBaseMinDistance = 250f, SkyBaseNearCutoff = 6000f, SkyBaseFarCutoff = 700f, SkyBaseNearAt = 550f, SkyBaseFarAt = 1000f;
        const float SkyBaseHornAt = 0.42f, SkyBaseHornVolume = 0.75f, SkyBaseHornMinDistance = 520f;

        System.Threading.Tasks.Task<float[][]> skyBaseAudioPrep;
        AudioClip skyBaseEngineClip, skyBaseHornClip;
        Transform skyBaseVoice;
        AudioLowPassFilter skyBaseFilter;
        bool skyBaseHornDone;
        long skyBaseCpuTicks;
        int skyBaseCpuFrames;
        float skyBaseTraceNext;
        readonly float[] skyBaseListenBuffer = new float[1024];

        // ---- test hooks ----
        public bool SkyBaseSoundActive { get; private set; }
        public AudioSource SkyBaseSource { get; private set; }
        public float SkyBaseDistance { get; private set; }
        public float SkyBaseClosest { get; private set; }
        public float SkyBaseCutoff { get; private set; }
        public float SkyBasePitch { get; private set; } = 1f;
        /// <summary>Source volume x log rolloff: how much of the clip reaches the listener (0..1, before panning).</summary>
        public float SkyBaseLevel { get; private set; }
        public int SkyBaseHorns { get; private set; }
        public float SkyBaseCpuMs { get; private set; }
        public float SkyBaseCpuMaxMs { get; private set; }
        /// <summary>Main-thread cost of turning the worker's samples into clips (first pass only), and whether the worker had finished.</summary>
        public float SkyBaseClipMs { get; private set; }
        public bool SkyBasePrepWasDone { get; private set; }
        /// <summary>Set before a pass to fill <see cref="SkyBaseTrace"/> every 0.5 s (no allocations until it outgrows 256 rows).</summary>
        public bool SkyBaseRecord { get; set; }
        public struct SkyBaseSample { public float t, distance, level, cutoff, pitch, fade, listenerRms; }
        public readonly List<SkyBaseSample> SkyBaseTrace = new(256);

        // ---- thruster glow: the model's "screen" part (duct rings, keel pods, nozzles) is lit cyan while it flies ----
        static readonly int SkyBaseEmissionId = Shader.PropertyToID("_EmissionColor"), SkyBaseBaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color SkyBaseGlowBase = new(0.16f, 0.42f, 0.52f), SkyBaseGlow = new(0.30f, 0.80f, 1.00f);
        Renderer[] skyBaseGlow;
        MaterialPropertyBlock skyBaseGlowBlock;
        /// <summary>Renderers of the sky base's thruster glow (material "Screen"), found at the first pass.</summary>
        public int SkyBaseGlowRenderers => skyBaseGlow?.Length ?? 0;

        /// <summary>Slow "throttle" breathing of the cyan glow (0.9..1.0 of <see cref="SkyBaseGlow"/>: stays under the bloom threshold).</summary>
        void StepSkyBaseGlow(float t)
        {
            if (skyBaseGlow == null)
            {
                var list = new List<Renderer>();
                foreach (Renderer r in skyBase.GetComponentsInChildren<Renderer>(true))
                    if (r.sharedMaterial && r.sharedMaterial.name.StartsWith("Screen")) list.Add(r);
                skyBaseGlow = list.ToArray();
                skyBaseGlowBlock = new MaterialPropertyBlock();
            }
            float k = 0.95f + 0.05f * Mathf.Sin(t * Mathf.PI * 0.5f);
            foreach (Renderer r in skyBaseGlow)
            {
                if (!r) continue;
                r.GetPropertyBlock(skyBaseGlowBlock);
                skyBaseGlowBlock.SetColor(SkyBaseBaseColorId, SkyBaseGlowBase);
                skyBaseGlowBlock.SetColor(SkyBaseEmissionId, SkyBaseGlow * k);
                r.SetPropertyBlock(skyBaseGlowBlock);
            }
        }

        // ---- flight in / out of view (round 35, owner: "the ship suddenly disappeared right in front of my eyes") ----
        // The pass runs between two points ~35 deg either side of the facade the player faces, i.e. INSIDE the view: the old
        // event switched the 245 m hull on at the first point and off at the second while it filled a big part of the screen.
        // Now it flies in along its heading from a spot the camera can't see (outside the frustum, or far and fogged), and after
        // the pass keeps flying (speeding up) until it is hidden the same way, then fades its sound for a moment and only then
        // switches off. Never deactivate it while <see cref="SkyBaseHidden"/> is false.
        const float SkyBaseLegSpeed = 38f, SkyBaseLegRamp = 350f, SkyBaseLeadStep = 40f, SkyBaseMaxLeg = 3600f, SkyBaseOutFade = 2.5f;
        const float SkyBaseHideCover = 0.004f, SkyBaseHideFog = 0.14f; // fog 0.14 = ~2.2 km on a clear day (far plane 2.5 km)

        /// <summary>Test hook: true = the old pass (switched on / off at the pass ends), for before / after measurements.</summary>
        public static bool SkyBaseLegacyPath { get; set; }
        /// <summary>Screen share of the ship's box (0..1), whether it was in the main camera's frustum, and the fog keep (1 = no fog), at
        /// the frame it was switched on / off; the largest share during the flight; lead / trail legs in m; flight time.</summary>
        public float SkyBaseStartCover { get; private set; }
        public bool SkyBaseStartInView { get; private set; }
        public float SkyBaseEndCover { get; private set; }
        public bool SkyBaseEndInView { get; private set; }
        public float SkyBaseEndFog { get; private set; }
        public float SkyBaseMaxCover { get; private set; }
        public float SkyBaseLeadMeters { get; private set; }
        public float SkyBaseTrailMeters { get; private set; }
        public float SkyBaseFlightSeconds { get; private set; }
        /// <summary>Switch-on / switch-off frames (counted apart) that showed more than 0.5 % of the screen (box in the frustum).</summary>
        public int SkyBasePops { get; private set; }
        public int SkyBaseFlights { get; private set; }

        Bounds skyBaseLocalBounds;
        bool skyBaseBoundsReady;
        readonly Plane[] skyBaseFrustum = new Plane[6];

        void EnsureSkyBaseBounds()
        {
            if (skyBaseBoundsReady) return;
            bool any = false;
            Bounds b = default;
            foreach (Renderer r in skyBase.GetComponentsInChildren<Renderer>(true))
            {
                Bounds lb = r.localBounds;
                Transform rt = r.transform;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 p = skyBase.InverseTransformPoint(rt.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            b.Expand(b.size * 0.05f); // spinning fans, bob and roll
            skyBaseLocalBounds = b;
            skyBaseBoundsReady = any;
        }

        /// <summary>Screen share (0..1) of the ship's box at this pose for <paramref name="cam"/> (projected rect, clipped to the
        /// screen: an overestimate), whether the box is in the frustum, and how much of it the fog keeps.</summary>
        float SkyBaseCover(Camera cam, Vector3 pos, Quaternion rot, out bool inView, out float fogKeep)
        {
            inView = false;
            fogKeep = 1f;
            if (!cam || !skyBaseBoundsReady) return 0f;
            Matrix4x4 m = Matrix4x4.TRS(pos, rot, skyBase.lossyScale);
            Vector3 c0 = skyBaseLocalBounds.center, e = skyBaseLocalBounds.extents;
            Vector3 wmin = new(float.MaxValue, float.MaxValue, float.MaxValue), wmax = -wmin;
            float vx0 = float.MaxValue, vy0 = float.MaxValue, vx1 = float.MinValue, vy1 = float.MinValue;
            bool behind = false;
            for (int i = 0; i < 8; i++)
            {
                Vector3 w = m.MultiplyPoint3x4(c0 + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                wmin = Vector3.Min(wmin, w);
                wmax = Vector3.Max(wmax, w);
                Vector3 v = cam.WorldToViewportPoint(w);
                if (v.z <= 0f) { behind = true; continue; }
                vx0 = Mathf.Min(vx0, v.x); vx1 = Mathf.Max(vx1, v.x);
                vy0 = Mathf.Min(vy0, v.y); vy1 = Mathf.Max(vy1, v.y);
            }
            Bounds wb = default;
            wb.SetMinMax(wmin, wmax);
            GeometryUtility.CalculateFrustumPlanes(cam, skyBaseFrustum);
            inView = GeometryUtility.TestPlanesAABB(skyBaseFrustum, wb);
            float d = Mathf.Sqrt(wb.SqrDistance(cam.transform.position));
            if (RenderSettings.fog)
            {
                float k = RenderSettings.fogDensity * d;
                fogKeep = RenderSettings.fogMode switch
                {
                    FogMode.Exponential => Mathf.Exp(-k),
                    FogMode.ExponentialSquared => Mathf.Exp(-k * k),
                    _ => 1f - Mathf.Clamp01((d - RenderSettings.fogStartDistance) / Mathf.Max(1f, RenderSettings.fogEndDistance - RenderSettings.fogStartDistance)),
                };
            }
            if (!inView) return 0f;
            if (behind) return 1f;
            float w2 = Mathf.Max(0f, Mathf.Min(1f, vx1) - Mathf.Max(0f, vx0)), h2 = Mathf.Max(0f, Mathf.Min(1f, vy1) - Mathf.Max(0f, vy0));
            return w2 * h2;
        }

        /// <summary>Hidden = outside the frustum, or small and deep in the haze.</summary>
        bool SkyBaseHidden(Camera cam, Vector3 pos, Quaternion rot)
        {
            float cover = SkyBaseCover(cam, pos, rot, out bool inView, out float fog);
            return !inView || (cover < SkyBaseHideCover && fog < SkyBaseHideFog);
        }

        /// <summary>Meters behind the pass start (along the level heading) where the ship can appear unseen.</summary>
        float SkyBaseHiddenLead(Camera cam, Vector3 start, Vector3 flat, Quaternion rot)
        {
            for (float d = 0f; d < SkyBaseMaxLeg; d += SkyBaseLeadStep)
                if (SkyBaseHidden(cam, start - flat * d, rot)) return d;
            return SkyBaseMaxLeg;
        }

        /// <summary>Cruise on the pass, up to <see cref="SkyBaseLegSpeed"/> on the legs in / out (eased over <see cref="SkyBaseLegRamp"/>).</summary>
        static float SkyBaseSpeedAt(float u, float passLength, float cruise)
        {
            float off = u < 0f ? -u : Mathf.Max(0f, u - passLength);
            return Mathf.Lerp(cruise, Mathf.Max(cruise, SkyBaseLegSpeed), Smooth01(0f, SkyBaseLegRamp, off));
        }

        /// <summary>Per shown frame (after the pose is set): hooks. The End* values are those of the last frame shown.</summary>
        void NoteSkyBaseFrame(Camera cam, bool first)
        {
            float cover = SkyBaseCover(cam, skyBase.position, skyBase.rotation, out bool inView, out float fog);
            SkyBaseMaxCover = Mathf.Max(SkyBaseMaxCover, cover);
            if (first)
            {
                SkyBaseStartCover = cover;
                SkyBaseStartInView = inView;
                if (inView && cover > 0.005f) SkyBasePops++;
            }
            SkyBaseEndCover = cover;
            SkyBaseEndInView = inView;
            SkyBaseEndFog = fog;
        }

        void FinishSkyBaseNotes(float seconds)
        {
            SkyBaseFlightSeconds = seconds;
            SkyBaseFlights++;
            if (SkyBaseEndInView && SkyBaseEndCover > 0.005f) SkyBasePops++;
        }

        void PrepareSkyBaseAudio() => skyBaseAudioPrep = System.Threading.Tasks.Task.Run(() => new[]
        {
            CityAudio.SkyBaseEngineSamples(), CityAudio.SkyBaseHornSamples(),
        });

        void EnsureSkyBaseClips()
        {
            if (skyBaseEngineClip && skyBaseHornClip) return;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            SkyBasePrepWasDone = skyBaseAudioPrep != null && skyBaseAudioPrep.IsCompleted;
            float[][] s = null;
            try { s = skyBaseAudioPrep?.Result; } // long done by now; otherwise waits for it
            catch (System.Exception e) { Debug.LogWarning($"[TidyHero] Sky base: audio prep failed ({e.Message}); rendering it now"); }
            skyBaseEngineClip = CityAudio.SkyBaseEngineClip(s != null ? s[0] : CityAudio.SkyBaseEngineSamples());
            skyBaseHornClip = CityAudio.SkyBaseHornClip(s != null ? s[1] : CityAudio.SkyBaseHornSamples());
            SkyBaseClipMs = (float)((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        }

        LoopSound BeginSkyBaseSound(EventContext ctx)
        {
            EnsureSkyBaseClips();
            if (!skyBaseVoice)
            {
                skyBaseVoice = new GameObject("Engine Voice").transform;
                skyBaseVoice.SetParent(skyBase, false);
                Vector3 c = Vector3.zero;
                int count = 0;
                foreach (Transform fan in skyBaseFans)
                    if (fan) { c += skyBase.InverseTransformPoint(fan.position); count++; }
                skyBaseVoice.localPosition = count > 0 ? c / count : Vector3.zero;
            }

            LoopSound loop = StartLoop(ctx, skyBaseVoice.gameObject, skyBaseEngineClip, 1f, SkyBaseMinDistance, 9000f, 0f, 2);
            loop.source.spread = 50f; // a 240 m craft: a wide source, not a point
            loop.source.timeSamples = Random.Range(0, skyBaseEngineClip.samples);
            skyBaseFilter = skyBaseVoice.gameObject.AddComponent<AudioLowPassFilter>(); // after the source: filters follow it
            skyBaseFilter.cutoffFrequency = SkyBaseFarCutoff;

            SkyBaseSource = loop.source;
            SkyBaseSoundActive = true;
            SkyBaseClosest = float.MaxValue;
            SkyBaseCpuMaxMs = 0f;
            skyBaseCpuTicks = 0;
            skyBaseCpuFrames = 0;
            skyBaseHornDone = false;
            skyBaseTraceNext = 0f;
            if (SkyBaseRecord) SkyBaseTrace.Clear();
            return loop;
        }

        /// <summary>Per frame while the base flies: doppler, distance low-pass, the horn, hooks.</summary>
        void StepSkyBaseSound(EventContext ctx, LoopSound loop, float t, float duration, Vector3 velocity)
        {
            if (loop == null || !loop.source || !skyBaseVoice) return;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            StepSkyBaseGlow(t);

            Vector3 toSource = skyBaseVoice.position - ListenerPos;
            float dist = Mathf.Max(1f, toSource.magnitude);
            float radial = Vector3.Dot(velocity, toSource) / dist; // > 0: moving away
            float pitch = Mathf.Clamp(343f / (343f + radial), 0.95f, 1.05f);
            loop.source.pitch = pitch;
            float cutoff = Mathf.Lerp(SkyBaseNearCutoff, SkyBaseFarCutoff, Smooth01(SkyBaseNearAt, SkyBaseFarAt, dist));
            if (skyBaseFilter) skyBaseFilter.cutoffFrequency = cutoff;

            if (!skyBaseHornDone && t >= SkyBaseHornAt * duration)
            {
                skyBaseHornDone = true;
                if (PlayAt(ctx, skyBaseHornClip, skyBaseVoice.position, SkyBaseHornVolume, SkyBaseHornMinDistance, 9000f, pitch, 0f, 4f)) SkyBaseHorns++;
            }

            SkyBaseDistance = dist;
            SkyBaseClosest = Mathf.Min(SkyBaseClosest, dist);
            SkyBaseCutoff = cutoff;
            SkyBasePitch = pitch;
            SkyBaseLevel = loop.source.volume * Mathf.Min(1f, SkyBaseMinDistance / dist);

            float ms = (float)((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
            skyBaseCpuTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            skyBaseCpuFrames++;
            SkyBaseCpuMs = (float)(skyBaseCpuTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / skyBaseCpuFrames);
            SkyBaseCpuMaxMs = Mathf.Max(SkyBaseCpuMaxMs, ms);

            if (SkyBaseRecord && t >= skyBaseTraceNext)
            {
                skyBaseTraceNext = t + 0.5f;
                AudioListener.GetOutputData(skyBaseListenBuffer, 0);
                double sum = 0.0;
                foreach (float v in skyBaseListenBuffer) sum += v * v;
                SkyBaseTrace.Add(new SkyBaseSample
                {
                    t = t, distance = dist, level = SkyBaseLevel, cutoff = cutoff, pitch = pitch, fade = loop.fade,
                    listenerRms = (float)System.Math.Sqrt(sum / skyBaseListenBuffer.Length),
                });
            }
        }

        void EndSkyBaseSound(LoopSound loop)
        {
            // The filter depends on the source: it has to go first (StopLoop destroys the source).
            if (skyBaseFilter) DestroyImmediate(skyBaseFilter);
            skyBaseFilter = null;
            StopLoop(loop);
            SkyBaseSource = null;
            SkyBaseSoundActive = false;
        }
    }
}
