using System.Collections;
using System.Collections.Generic;
using TidyHero.Tidy;
using UnityEngine;

namespace TidyHero.World
{
    public partial class WorldEventDirector
    {
        // Heroes flying by / to an incident: WorldEventDirector.HeroFigures.cs (owner: HEROES).

        // Explosion at a distant tower: WorldEventDirector.Explosion.cs (owner: EVENTFX).

        // =====================================================================
        // News helicopter
        // =====================================================================

        IEnumerator HelicopterEvent(EventContext ctx, Vector3? incident)
        {
            if (!helicopter || heliBusy) yield break;
            heliBusy = true;

            Vector3 side = ctx.side, across = Across(side);
            Vector3 facade = FacadePoint(side);
            float dir = Random.value < 0.5f ? -1f : 1f;
            // Only cover an incident that lies in this event's own sector.
            bool covering = incident.HasValue;
            Vector3 focus = incident ?? lastIncident;

            Vector3 pos = SectorPoint(side, 650f, -0.9f * dir, 60f);
            Vector3 vel = Vector3.zero;
            float yaw = Quaternion.LookRotation(across * dir).eulerAngles.y;
            helicopter.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            helicopter.gameObject.SetActive(true);
            LoopSound sound = StartLoop(ctx, helicopter.gameObject, heliClip, 1f, 28f, 1600f, 0.6f, 3);

            // Phases: approach -> hover/orbit -> leave
            Vector3 hoverPoint = SectorPoint(side, Random.Range(70f, 110f), Random.Range(-0.3f, 0.3f), Random.Range(-2f, 18f));
            float orbitAngle = Random.Range(0f, 360f);
            float phaseTime = 0f;
            int phase = 0;
            float elapsed = 0f;
            const float maxSpeed = 32f, accel = 9f;

            while (phase < 3 && elapsed < 140f)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                phaseTime += dt;

                Vector3 target;
                Vector3? lookAt = null;
                if (phase == 0)
                {
                    target = covering ? focus + (pos - focus).normalized * 100f + Vector3.up * 55f : hoverPoint;
                    if ((target - pos).magnitude < 25f) { phase = 1; phaseTime = 0f; }
                }
                else if (phase == 1)
                {
                    if (covering)
                    {
                        orbitAngle += 14f * dt;
                        target = focus + Quaternion.Euler(0f, orbitAngle, 0f) * Vector3.forward * 100f + Vector3.up * 55f;
                        lookAt = focus;
                        if (phaseTime > 35f) { phase = 2; phaseTime = 0f; }
                    }
                    else
                    {
                        target = hoverPoint + new Vector3(0f, Mathf.Sin(phaseTime * 0.8f) * 1.5f, 0f);
                        lookAt = facade; // filming the heroes' HQ
                        if (phaseTime > Random.Range(9f, 12f)) { phase = 2; phaseTime = 0f; }
                    }
                }
                else
                {
                    target = SectorPoint(side, 700f, 0.9f * dir, 120f);
                    if ((target - pos).magnitude < 60f || phaseTime > 40f) phase = 3;
                }

                Vector3 toTarget = target - pos;
                Vector3 desired = toTarget.normalized * Mathf.Min(maxSpeed, toTarget.magnitude * 0.5f);
                Vector3 newVel = Vector3.MoveTowards(vel, desired, accel * dt);
                Vector3 accelVec = (newVel - vel) / Mathf.Max(dt, 1e-4f);
                vel = newVel;
                pos = KeepOutsideHq(pos + vel * dt, 12f);

                Vector3 flatVel = Vector3.ProjectOnPlane(vel, Vector3.up);
                Vector3 face = lookAt.HasValue ? Vector3.ProjectOnPlane(lookAt.Value - pos, Vector3.up) : flatVel;
                if (face.sqrMagnitude > 1f)
                    yaw = Mathf.MoveTowardsAngle(yaw, Quaternion.LookRotation(face).eulerAngles.y, 35f * dt);

                Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
                Vector3 localAcc = Quaternion.Inverse(heading) * accelVec;
                Vector3 localVel = Quaternion.Inverse(heading) * vel;
                float pitch = Mathf.Clamp(localVel.z * 0.45f + localAcc.z * 0.8f, -20f, 20f);
                float roll = Mathf.Clamp(-localVel.x * 0.6f - localAcc.x * 1.2f, -25f, 25f);
                helicopter.SetPositionAndRotation(pos, heading * Quaternion.Euler(pitch, 0f, roll));

                if (helicopterRotor) helicopterRotor.Rotate(0f, 1440f * dt, 0f, Space.Self);
                if (helicopterTailRotor) helicopterTailRotor.Rotate(2600f * dt, 0f, 0f, Space.Self);
                yield return null;
            }

            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                sound.fade = 1f - t / 1.5f;
                yield return null;
            }
            StopLoop(sound);
            helicopter.gameObject.SetActive(false);
            heliBusy = false;
        }

        // =====================================================================
        // Colossal flying sky base
        // =====================================================================

        IEnumerator SkyBaseEvent(EventContext ctx)
        {
            if (!skyBase || skyBaseBusy) yield break;
            skyBaseBusy = true;

            Vector3 side = ctx.side;
            float dir = Random.value < 0.5f ? -1f : 1f;
            float lateral = Random.Range(480f, 720f), alt = Random.Range(110f, 190f);
            Vector3 start = SectorPoint(side, lateral, -0.85f * dir, alt);
            Vector3 end = SectorPoint(side, lateral + Random.Range(-100f, 100f), 0.85f * dir, alt + Random.Range(-20f, 30f));
            float speed = Random.Range(14f, 18f);
            float duration = Vector3.Distance(start, end) / speed;

            Vector3 heading = (end - start).normalized;
            Vector3 flat = Vector3.ProjectOnPlane(heading, Vector3.up).normalized; // the legs in / out stay level
            float passLength = Vector3.Distance(start, end);
            Quaternion course = Quaternion.LookRotation(heading);
            bool legacy = SkyBaseLegacyPath;

            skyBase.gameObject.SetActive(true);
            EnsureSkyBaseBounds();
            Camera cam = Camera.main;
            // Appear only where the camera can't see it (WorldEventDirector.SkyBase.cs): never pop in mid-view.
            float lead = legacy ? 0f : SkyBaseHiddenLead(cam, start, flat, course);
            SkyBaseLeadMeters = lead;
            SkyBaseTrailMeters = 0f;
            SkyBaseMaxCover = 0f;
            LoopSound sound = BeginSkyBaseSound(ctx); // WorldEventDirector.SkyBase.cs (owner: SKYSOUND)

            float u = -lead, time = 0f, outFade = -1f;
            while (true)
            {
                float speedNow = legacy ? speed : SkyBaseSpeedAt(u, passLength, speed);
                Vector3 p = u < 0f ? start + flat * u : u > passLength ? end + flat * (u - passLength) : Vector3.Lerp(start, end, u / passLength);
                p += Vector3.up * Mathf.Sin(time * 0.25f) * 2.5f;
                skyBase.SetPositionAndRotation(p, course * Quaternion.Euler(Mathf.Sin(time * 0.2f) * 0.6f, 0f, Mathf.Sin(time * 0.17f) * 1.2f));
                foreach (Transform fan in skyBaseFans) fan.Rotate(0f, TidyHero.Audio.CityAudio.SkyBaseFanDegPerSec * Time.deltaTime, 0f, Space.Self);
                float passT = u / speed; // time on the pass (horn, trace), negative on the way in
                if (legacy) sound.fade = Mathf.Clamp01(Mathf.Min(passT, duration - passT) / 8f);
                else sound.fade = Mathf.Clamp01(time / 8f) * (outFade >= 0f ? outFade / SkyBaseOutFade : 1f);
                StepSkyBaseSound(ctx, sound, passT, duration, (u < 0f || u > passLength ? flat : heading) * speedNow);
                if (!cam) cam = Camera.main;
                NoteSkyBaseFrame(cam, time == 0f);
                yield return null;

                float dt = Time.deltaTime;
                u += speedNow * dt;
                time += dt;
                if (legacy)
                {
                    if (u >= passLength) break;
                    continue;
                }
                if (u <= passLength) continue;
                // Leaving: keep flying until the camera can't see it, then fade the engine out (switch off only while hidden).
                SkyBaseTrailMeters = u - passLength;
                bool hidden = SkyBaseHidden(cam, skyBase.position, skyBase.rotation) || u - passLength > SkyBaseMaxLeg;
                if (!hidden) outFade = -1f;
                else if (outFade < 0f) outFade = SkyBaseOutFade;
                else if ((outFade -= dt) <= 0f) break;
            }

            FinishSkyBaseNotes(time);
            EndSkyBaseSound(sound);
            skyBase.gameObject.SetActive(false);
            skyBaseBusy = false;
        }
    }
}
