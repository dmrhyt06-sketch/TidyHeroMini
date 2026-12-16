using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // Eye beams: now and then two teal rays from his eyes stir a patch of the heap ("BZZT!"). Only loose items in the
    // middle of the Great Hall move, by a small hop toward the middle of the room, so nothing can land out of reach, and
    // the body count is capped. Never placed or held items, never on a finished floor. Lines are created once and reused.
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        const int MaxStirred = 14;
        const float BeamTime = 0.85f, StrikeAt = 0.42f, HallMargin = 1.6f;

        static readonly Color BeamTeal = new(0.16f, 0.92f, 0.86f);
        static readonly Color BeamInk = new(0.05f, 0.30f, 0.36f);

        readonly LineRenderer[] beams = new LineRenderer[6];
        readonly Collider[] laserHits = new Collider[48];
        readonly TidyItem[] laserPicked = new TidyItem[MaxStirred];
        Material beamMat;
        RoomZone hallZone;
        Vector3 beamTarget, beamSweep;
        float beamT, nextLaserAt = 18f;
        bool beamOn, beamStruck;
        int beamPicked;

        public int LasersFired { get; private set; }
        public int ItemsStirred { get; private set; }
        public int LastStirCount { get; private set; }
        public bool BeamActive => beamOn;

        void BuildBeams()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            beamMat = new Material(sh) { name = "Freckles_Beam" };
            beamMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            beamMat.SetFloat("_Surface", 1f);
            beamMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            beamMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            beamMat.SetFloat("_ZWrite", 0f);
            beamMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            beamMat.renderQueue = 3100;
            for (int i = 0; i < beams.Length; i++)
            {
                var go = new GameObject("Beam");
                go.transform.SetParent(transform, false);
                LineRenderer l = go.AddComponent<LineRenderer>();
                l.useWorldSpace = true;
                l.positionCount = 2;
                l.numCapVertices = 3;
                l.alignment = LineAlignment.View;
                l.shadowCastingMode = ShadowCastingMode.Off;
                l.receiveShadows = false;
                l.lightProbeUsage = LightProbeUsage.Off;
                l.reflectionProbeUsage = ReflectionProbeUsage.Off;
                l.sharedMaterial = beamMat;
                int layer = i % 3;
                l.widthMultiplier = layer == 0 ? 0.052f : layer == 1 ? 0.036f : 0.014f;
                Color c = layer == 0 ? BeamInk : layer == 1 ? BeamTeal : Color.white;
                l.startColor = l.endColor = c;
                l.sortingOrder = 30 + layer;
                l.enabled = false;
                beams[i] = l;
            }
            if (tracker)
                foreach (RoomZone r in tracker.Rooms)
                    if (r && r.RoomId == "hall") { hallZone = r; break; }
        }

        bool FloorDone => tracker && tracker.IsAllComplete;

        void UpdateLaser(float dt)
        {
#if UNITY_EDITOR
            if (debugHold) return; // test pose
#endif
            if (!beamOn)
            {
                if (Time.time >= nextLaserAt) FireLaser();
                return;
            }
            beamT += dt;
            float k = beamT / BeamTime;
            // A quick wiggle across the patch.
            beamTarget = beamSweep + new Vector3(Mathf.Sin(k * 15f) * 0.32f, 0f, Mathf.Cos(k * 11f) * 0.24f);
            lookOn = true;
            lookPoint = beamTarget;
            if (!beamStruck && beamT >= StrikeAt) Strike();
            if (beamT >= BeamTime) StopBeam();
        }

        /// <summary>Fires if there's a good patch of loose items in front of him. Also called from tests.</summary>
        public bool FireLaser()
        {
            if (!spawned || beamOn || FloorDone || energy < 1f || state == State.Intro || state == State.Petted || IsFunBusy) { nextLaserAt = Time.time + 4f; return false; }
            if (!NearPlayer(18f) || RunSession.FinishScreenOpen) { nextLaserAt = Time.time + 3f; return false; }
            beamPicked = PickPatch(out beamSweep);
            if (beamPicked < 3) { nextLaserAt = Time.time + 4f; return false; }
            beamOn = true;
            beamStruck = false;
            beamT = 0f;
            beamTarget = beamSweep;
            LasersFired++;
            SpendEnergy(1f);
            foreach (LineRenderer l in beams) l.enabled = true;
            PlayVoice(zapClip, 0.34f, Random.Range(0.95f, 1.1f));
            hud?.ComicPop(rig.HeadCenter + Vector3.up * 0.35f, Random.value < 0.5f ? "PEW!" : "BZZT!", ComicPopFx.StyleDog, 0f);
            nextLaserAt = Time.time + Random.Range(26f, 52f);
            Debug.Log($"[TidyHero] Freckles: eye beams, {beamPicked} loose items in the patch (in the air: {IsFlying})");
            return true;
        }

        /// <summary>Loose items around a point in front of him, well inside the hall.</summary>
        int PickPatch(out Vector3 center)
        {
            center = floorPos;
            if (!hallZone) return 0;
            Vector3 fwd = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            Bounds inner = hallZone.Bounds;
            inner.Expand(new Vector3(-2f * HallMargin, 8f, -2f * HallMargin));
            for (float reach = 2.8f; reach > 1.2f; reach -= 0.8f)
            {
                Vector3 c = floorPos + fwd * reach + Vector3.up * 0.15f;
                if (!inner.Contains(c)) continue;
                int n = Physics.OverlapSphereNonAlloc(c, 1.05f, laserHits, 1 << ItemPhysics.ItemLayer, QueryTriggerInteraction.Ignore);
                int count = 0;
                for (int i = 0; i < n && count < MaxStirred; i++)
                {
                    TidyItem item = laserHits[i].GetComponentInParent<TidyItem>();
                    if (!item || !item.CanBeGrabbed || !item.Body || item.Body.isKinematic) continue;
                    if (!inner.Contains(item.transform.position)) continue;
                    bool seen = false;
                    for (int k = 0; k < count; k++) if (laserPicked[k] == item) { seen = true; break; }
                    if (seen) continue;
                    laserPicked[count++] = item;
                }
                if (count >= 3) { center = c; return count; }
            }
            return 0;
        }

        void Strike()
        {
            beamStruck = true;
            Vector3 mid = hallZone.Bounds.center;
            Bounds touched = new(beamSweep, Vector3.one * 0.6f);
            int moved = 0;
            Rigidbody first = null;
            for (int i = 0; i < beamPicked; i++)
            {
                TidyItem item = laserPicked[i];
                laserPicked[i] = null;
                // Re-checked: the player or the dog may have taken it during the wind-up.
                if (!item || !item.CanBeGrabbed || item.Body.isKinematic) continue;
                Vector3 p = item.transform.position;
                Vector3 inward = mid - p;
                inward.y = 0f;
                inward = inward.sqrMagnitude > 0.01f ? inward.normalized : Vector3.zero;
                Vector2 r = Random.insideUnitCircle;
                Vector3 side = (inward * 0.55f + new Vector3(r.x, 0f, r.y) * 0.45f) * Random.Range(0.3f, 1.05f);
                item.Body.WakeUp();
                item.Body.linearVelocity = Vector3.ClampMagnitude(side + Vector3.up * Random.Range(1.5f, 2.6f), 3f);
                item.Body.angularVelocity = Random.onUnitSphere * Random.Range(2f, 5f);
                touched.Encapsulate(item.VisualBounds());
                if (!first) first = item.Body;
                moved++;
            }
            if (first) ItemPhysics.WakeAround(touched, first);
            ItemsStirred += moved;
            LastStirCount = moved;
            Puff(beamSweep, 10);
            Sparkle(beamSweep);
            PlayVoice(poofClip, 0.26f, 1.45f);
        }

        void StopBeam()
        {
            beamOn = false;
            foreach (LineRenderer l in beams) if (l) l.enabled = false;
        }

        void PoseBeams()
        {
            if (!beamOn) return;
            float a = Mathf.Min(1f, Mathf.Min(beamT / 0.06f, (BeamTime - beamT) / 0.12f)) ;
            float flicker = 0.86f + 0.14f * Mathf.Sin(Time.time * 70f);
            for (int e = 0; e < 2; e++)
            {
                Vector3 from = rig.EyePoint(e);
                Vector3 to = beamTarget + new Vector3(e == 0 ? 0.035f : -0.035f, 0f, 0f);
                for (int layer = 0; layer < 3; layer++)
                {
                    LineRenderer l = beams[e * 3 + layer];
                    l.SetPosition(0, from);
                    l.SetPosition(1, to);
                    l.widthMultiplier = (layer == 0 ? 0.052f : layer == 1 ? 0.036f : 0.014f) * a * flicker;
                }
            }
        }

        void DestroyBeams()
        {
            if (beamMat) Destroy(beamMat);
        }
    }
}
