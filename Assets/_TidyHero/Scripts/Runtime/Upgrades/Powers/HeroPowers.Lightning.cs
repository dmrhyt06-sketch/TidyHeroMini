using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;

namespace TidyHero.Upgrades
{
    // ------------------------------------------------------------------------------------------------
    // Lightning Delivery (Spark, Q): the item in the hands rides a jagged bolt into the nearest free spot that
    // takes it (display fixture slot of its family + owner, or its suit capsule), within range. The flight is
    // ~0.3-0.55 s with no physics; then it is placed through TidySpot.Place, exactly like a normal placement
    // (events, credits, collection, autosave). With no line of sight it never flies through a wall: it vanishes
    // up a bolt and drops down another one onto the spot. No free spot in range: a fizzle, no cooldown to speak of.
    // ------------------------------------------------------------------------------------------------
    public partial class HeroPowers
    {
        static readonly Color SparkYellow = new(0.941f, 0.776f, 0.243f); // Spark #F0C63E
        static readonly Color BoltCore = new(1f, 0.98f, 0.86f);

        const int BoltPoints = 18;
        static readonly AnimationCurve BoltTaper = new(new Keyframe(0f, 0.25f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.85f));
        readonly Vector3[] boltPositions = new Vector3[BoltPoints];
        LineRenderer boltInk, boltColor, boltCore;

        bool flying, flyArrivedB;
        TidyItem flyItem;
        TidySpot flySpot;
        Vector3 flyFrom, flyTo, flyCtrl, flyScale, flyOut;
        Quaternion flyFromRot, flyToRot;
        float flyT, flyDur, boltRefreshAt, boltFade;
        bool flySight;

        /// <summary>The last item Lightning Delivery put away and where (tests).</summary>
        public TidyItem LastDelivered { get; private set; }
        public TidySpot LastDeliveredTo { get; private set; }
        public bool IsDelivering => flying;

        bool TryLightning(int level)
        {
            TidyItem held = interactor.Held;
            if (!held || !held.Definition)
            {
                Toast($"{ComicKit.Key("Q")} LIGHTNING DELIVERY: hold an item first, it zaps it to its spot!");
                return false;
            }
            if (flying) return false;

            Vector3 eye = Eye;
            TidySpot spot = TidySpot.TargetFor(held, eye);
            float range = UpgradeCatalog.LightningRange[level];
            if (!spot) { Fizzle("No free spot for this one!"); return false; }
            float dist = Vector3.Distance(eye, spot.Center);
            if (range > 0f && dist > range) { Fizzle($"No free spot within {range:0} m"); return false; }

            TidyItem item = interactor.TakeHeldForPower();
            if (!item) return false;

            if (spot.Fixture) spot.Fixture.PoseFor(spot.Index, item.LocalBounds, out flyTo, out flyToRot);
            else { flyTo = spot.Slot.transform.position; flyToRot = spot.Slot.transform.rotation; }
            flyItem = item;
            flySpot = spot;
            flyFrom = item.transform.position;
            flyFromRot = item.transform.rotation;
            flyScale = item.transform.localScale;
            flySight = spot.InSight(eye);
            flyDur = 0.3f + Mathf.Min(dist, 25f) * 0.01f + (flySight ? 0f : 0.15f);
            flyT = 0f;
            flyArrivedB = false;
            flyCtrl = (flyFrom + flyTo) * 0.5f + Vector3.up * (0.4f + dist * 0.08f);
            Transform look = cam.transform;
            Vector3 ahead = Vector3.ProjectOnPlane(look.forward, Vector3.up).normalized;
            float room = Physics.Raycast(eye, ahead, out RaycastHit wall, 2.3f, StaticMask, QueryTriggerInteraction.Ignore) ? Mathf.Max(0.5f, wall.distance - 0.4f) : 2f;
            flyOut = eye + ahead * room + Vector3.up * 0.3f;
            flying = true;
            boltRefreshAt = 0f;
            EnsureBolt();

            StartCooldown(PowerKind.Lightning, UpgradeCatalog.LightningCooldown[level]);
            Play(zapClip, 0.85f, Random.Range(0.96f, 1.06f));
            // Upper left: the bolt leaves the hand on the right and the word must not hide it.
            Transform ct = cam.transform;
            Word("ZAP!", ComicPopFx.StyleBolt, ct.position + ct.forward * 2.3f - ct.right * 0.95f + ct.up * 0.45f);
            Shake(0.01f, 0.22f);
            KickFov(3f, 0.25f);
            Vector3 c = Center(item);
            PowerFx.Emit(fx.Sparks, c, SparkYellow, 22);
            PowerFx.Emit(fx.Sparks, c, BoltCore, 10);
            return true;
        }

        /// <summary>A power with nowhere to go: sputter, a message and a short recharge.</summary>
        void Fizzle(string message, PowerKind kind = PowerKind.Lightning)
        {
            Play(fizzleClip, 0.7f, Random.Range(0.95f, 1.05f));
            Vector3 hand = HandPoint;
            PowerFx.Emit(fx.Sparks, hand + cam.transform.forward * 0.3f, SparkYellow, 6);
            PowerFx.Emit(fx.Sparks, hand + cam.transform.forward * 0.3f, new Color(0.6f, 0.6f, 0.65f), 6);
            Toast(message);
            StartCooldown(kind, 0.8f);
        }

        static Vector3 Center(TidyItem item) => item.transform.position + item.transform.rotation * item.LocalBounds.center;

        void EnsureBolt()
        {
            if (!boltInk) boltInk = fx.GetLine(fx.LineMat, BoltPoints, 0.12f, PowerFx.Ink, 20);
            if (!boltColor) boltColor = fx.GetLine(fx.LineMat, BoltPoints, 0.08f, SparkYellow, 21);
            if (!boltCore) boltCore = fx.GetLine(fx.LineMat, BoltPoints, 0.03f, BoltCore, 22);
            boltInk.numCornerVertices = boltColor.numCornerVertices = boltCore.numCornerVertices = 0; // sharp zigzags
            boltInk.widthCurve = boltColor.widthCurve = boltCore.widthCurve = BoltTaper; // thin where it leaves the hand
            SetBoltAlpha(1f);
        }

        void SetBoltAlpha(float a)
        {
            boltInk.startColor = boltInk.endColor = new Color(PowerFx.Ink.r, PowerFx.Ink.g, PowerFx.Ink.b, a);
            boltColor.startColor = boltColor.endColor = new Color(SparkYellow.r, SparkYellow.g, SparkYellow.b, a);
            boltCore.startColor = boltCore.endColor = new Color(BoltCore.r, BoltCore.g, BoltCore.b, a);
        }

        void HideBolt()
        {
            fx.Release(boltInk);
            fx.Release(boltColor);
            fx.Release(boltCore);
            boltInk = boltColor = boltCore = null;
        }

        void UpdateFlight(float dt)
        {
            if (!flying)
            {
                if (boltFade > 0f && boltInk)
                {
                    boltFade -= dt;
                    SetBoltAlpha(Mathf.Clamp01(boltFade / 0.2f) * (Random.value < 0.3f ? 0.3f : 1f));
                    if (boltFade <= 0f) HideBolt();
                }
                return;
            }
            if (!flyItem) { flying = false; HideBolt(); return; }
            if (flyItem.IsPlaced) // put away meanwhile (F10 tidy-all): leave it where it went
            {
                flyItem.transform.localScale = flyScale;
                foreach (Collider col in flyItem.Colliders) col.enabled = true;
                flyItem.NotifyReleased();
                flyItem = null;
                flying = false;
                HideBolt();
                return;
            }

            flyT += dt;
            float k = Mathf.Clamp01(flyT / flyDur);
            Transform t = flyItem.transform;
            Vector3 lc = flyItem.LocalBounds.center;
            bool refresh = Time.time >= boltRefreshAt;
            // the bolt flickers to a new zigzag ~30 times a second (FLASHES: REDUCED ~8 times)
            if (refresh) boltRefreshAt = Time.time + (TidyHero.Player.Comfort.ReducedFlashes ? 0.12f : 0.035f);

            if (flySight)
            {
                // Along a jagged arc, the bolt trailing from the hand to the item.
                float e = k * k * (3f - 2f * k);
                Quaternion r = Quaternion.Slerp(flyFromRot, flyToRot, e);
                Vector3 p = Bezier(flyFrom, flyCtrl, flyTo, e);
                t.SetPositionAndRotation(p, r);
                Vector3 off = r * lc;
                if (refresh) Zigzag(flyFrom, flyCtrl, flyTo, e, off, true, 0.06f + 0.012f * Vector3.Distance(flyFrom, p));
                PowerFx.Emit(fx.Sparks, p + off, Random.value < 0.5f ? SparkYellow : BoltCore, 2);
            }
            else
            {
                // No line of sight: up a bolt where it is, down another one onto the spot.
                const float split = 0.42f;
                if (k < split)
                {
                    // Out in front of the player, then it shrinks into the bolt going up.
                    float a = k / split;
                    float e = 1f - (1f - a) * (1f - a);
                    Vector3 pivot = Vector3.Lerp(flyFrom, flyOut - flyFromRot * lc, e);
                    t.position = pivot;
                    float shrink = Mathf.Clamp01((a - 0.45f) / 0.55f);
                    t.localScale = flyScale * Mathf.Max(0.001f, 1f - shrink * shrink);
                    Vector3 c = pivot + flyFromRot * lc;
                    Vector3 sky = flyOut + Vector3.up * 3.2f;
                    if (refresh) Zigzag(c, c, sky, 1f, Vector3.zero, false, 0.16f);
                    if (Random.value < 0.5f) PowerFx.Emit(fx.Sparks, c, SparkYellow, 1);
                }
                else
                {
                    float b = (k - split) / (1f - split);
                    if (!flyArrivedB)
                    {
                        flyArrivedB = true;
                        t.SetPositionAndRotation(flyTo, flyToRot);
                        PowerFx.Emit(fx.Sparks, flyTo + flyToRot * lc, SparkYellow, 25);
                    }
                    t.localScale = flyScale * Mathf.Max(0.001f, UiAnim.EaseOutBack(b, 1.4f));
                    Vector3 c = flyTo + flyToRot * lc;
                    Vector3 sky = c + Vector3.up * 3.2f;
                    if (refresh) Zigzag(sky, sky, c, 1f, Vector3.zero, false, 0.2f);
                }
            }

            if (k >= 1f) ArriveFlight();
        }

        /// <summary>
        /// A fresh zigzag (end points exact) along the arc a → ctrl → b up to <paramref name="upTo"/>, shifted by
        /// <paramref name="offset"/>; a straight segment a → b when <paramref name="curved"/> is false. No delegates: no garbage.
        /// </summary>
        void Zigzag(Vector3 a, Vector3 ctrl, Vector3 b, float upTo, Vector3 offset, bool curved, float amplitude)
        {
            Vector3 start = curved ? a + offset : a, end = curved ? Bezier(a, ctrl, b, upTo) + offset : b;
            Vector3 dir = end - start;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = cam.transform.right;
            side.Normalize();
            Vector3 up = Vector3.Cross(side, dir.normalized);
            for (int i = 0; i < BoltPoints; i++)
            {
                float s = i / (float)(BoltPoints - 1);
                float env = i == 0 || i == BoltPoints - 1 ? 0f : 0.35f + 0.65f * Mathf.Sin(Mathf.PI * s);
                float j1 = (i % 2 == 0 ? 1f : -1f) * Random.Range(0.4f, 1f); // alternate sides: a real zigzag
                float j2 = Random.Range(-0.5f, 0.5f);
                Vector3 on = curved ? Bezier(a, ctrl, b, s * upTo) + offset : Vector3.Lerp(a, b, s);
                boltPositions[i] = on + (side * j1 + up * j2) * (amplitude * env);
            }
            boltInk.SetPositions(boltPositions);
            boltColor.SetPositions(boltPositions);
            boltCore.SetPositions(boltPositions);
        }

        void ArriveFlight()
        {
            flying = false;
            boltFade = 0.2f;
            TidyItem item = flyItem;
            flyItem = null;
            Transform t = item.transform;
            t.localScale = flyScale;
            t.SetPositionAndRotation(flyTo, flyToRot);
            foreach (Collider col in item.Colliders) col.enabled = true;
            item.NotifyReleased();

            // Same path as a normal placement (TidySpot.Place → fixture/slot events → tracker → credits, save).
            bool ok = flySpot.IsFree && flySpot.Place(item, true);
            TidySpot used = flySpot;
            if (!ok)
            {
                // Someone took that slot during the flight: the next free one, else it just drops there.
                used = TidySpot.TargetFor(item, flyTo);
                ok = used && used.Place(item, true);
            }
            if (!ok)
            {
                item.Body.isKinematic = false;
                item.Body.WakeUp();
                used = TidySpot.None;
            }
            LastDelivered = item;
            LastDeliveredTo = used;
            Vector3 c = Center(item);
            PowerFx.Emit(fx.Sparks, c, SparkYellow, 28);
            PowerFx.Emit(fx.Sparks, c, BoltCore, 12);
        }
    }
}
