using System.Collections.Generic;
using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;

namespace TidyHero.Upgrades
{
    // ------------------------------------------------------------------------------------------------
    // Vine Lasso (Grove, F): leafy vines whip out of the hand to the nearest loose items of the same family
    // and owner as the one in the hands, wrap them and reel them in along curved paths. As many as the hands
    // can still carry (Super Strength) go onto the carry pile; the rest land in a neat bundle at the feet.
    // Only items in sight (walls and furniture block, other items don't) within range. Candidates come from
    // MessGenerator.ItemsOf (a cached list per family + owner), never a scene search.
    // ------------------------------------------------------------------------------------------------
    public partial class HeroPowers
    {
        sealed class VinePull
        {
            public TidyItem Item;
            public LineRenderer Line, Ink;
            public float Age, Shoot, Reel, Seed, Side, Radius, Spin;
            public int Index;
            public bool ToHands, Wrapped;
            public Vector3 ReelFrom, Feet;
            public Quaternion StartRot;
        }

        static readonly Color VineGreen = new(0.271f, 0.678f, 0.325f);   // Grove #45AD53
        static readonly Color VineDark = new(0.14f, 0.36f, 0.2f);
        static readonly Color LeafLight = new(0.62f, 0.82f, 0.3f);

        const int VinePoints = 22, LoopPoints = 10;
        readonly List<VinePull> pulls = new();
        readonly Stack<VinePull> freePulls = new();
        readonly TidyItem[] vineCandidates = new TidyItem[96];
        readonly float[] vineDistances = new float[96];
        readonly Vector3[] vinePositions = new Vector3[VinePoints + LoopPoints];
        float lastFullToastAt = -100f;

        /// <summary>Items being pulled right now (tests).</summary>
        public int ActivePulls => pulls.Count;

        bool TryVine(int level)
        {
            TidyItem held = interactor.Held;
            if (!held || !held.Definition)
            {
                Toast($"{ComicKit.Key("F")} VINE LASSO: hold an item first, the vines fetch its look-alikes!");
                return false;
            }
            MessGenerator mess = MessGenerator.Instance;
            if (!mess) return false;

            TidyItemDefinition def = held.Definition;
            IReadOnlyList<TidyItem> list = mess.ItemsOf(def.family, def.owner);
            float range = UpgradeCatalog.VineRange[level];
            Vector3 eye = Eye;
            float pre = (range + 1f) * (range + 1f);
            int n = 0;
            for (int i = 0; i < list.Count && n < vineCandidates.Length; i++)
            {
                TidyItem it = list[i];
                if (!it || it == held || it.IsHeld || it.IsPlaced || !it.gameObject.activeInHierarchy) continue;
                float d = (it.transform.position - eye).sqrMagnitude;
                if (d > pre) continue;
                vineCandidates[n] = it;
                vineDistances[n] = d;
                n++;
            }
            System.Array.Sort(vineDistances, vineCandidates, 0, n);

            int want = UpgradeCatalog.VineCount[level];
            int free = interactor.FreeCarrySlots;
            int taken = 0;
            for (int i = 0; i < n && taken < want; i++)
            {
                TidyItem it = vineCandidates[i];
                Vector3 c = it.VisualBounds().center;
                if ((c - eye).sqrMagnitude > range * range) continue;
                if (Physics.Linecast(eye, c, StaticMask, QueryTriggerInteraction.Ignore)) continue; // behind a wall or furniture
                StartPull(it, taken < free, taken);
                taken++;
            }
            System.Array.Clear(vineCandidates, 0, n);

            if (taken == 0)
            {
                Play(notReadyClip, 0.5f, 0.9f);
                Toast($"No other {def.displayName} in reach ({range:0} m)");
                return false;
            }
            if (taken > free && Time.unscaledTime - lastFullToastAt > 12f)
            {
                lastFullToastAt = Time.unscaledTime;
                Toast(free == 0 ? "Hands full! The vines drop them at your feet." : "No room for all: the rest land at your feet.");
            }

            StartCooldown(PowerKind.Vine, UpgradeCatalog.VineCooldown[level]);
            Play(whipClip, 0.9f, Random.Range(0.95f, 1.06f));
            Word("SNAG!", ComicPopFx.StyleVine);
            Shake(0.006f, 0.18f);
            return true;
        }

        void StartPull(TidyItem item, bool toHands, int index)
        {
            VinePull p = freePulls.Count > 0 ? freePulls.Pop() : new VinePull();
            Vector3 center = item.VisualBounds().center;
            float dist = Vector3.Distance(HandPoint, center);
            p.Item = item;
            p.Index = index;
            p.Age = -index * 0.07f; // a quick stagger: whip, whip, whip
            p.Shoot = 0.09f + dist * 0.022f;
            p.Reel = 0.38f + dist * 0.03f;
            p.Seed = Random.Range(0f, 10f);
            p.Side = Random.value < 0.5f ? -1f : 1f;
            p.Spin = Random.Range(-260f, 260f);
            p.Radius = Mathf.Clamp(item.LocalBounds.extents.magnitude * 0.85f, 0.08f, 0.45f);
            p.ToHands = toHands;
            p.Wrapped = false;

            p.Ink = fx.GetLine(fx.LineMat, VinePoints + LoopPoints, 0.068f, PowerFx.Ink, 20);
            p.Ink.widthCurve = PowerFx.Taper;
            p.Line = fx.GetLine(fx.LineMat, VinePoints + LoopPoints, 0.04f, VineGreen, 21);
            p.Line.widthCurve = PowerFx.Taper;
            p.Line.enabled = p.Ink.enabled = false; // until its turn in the stagger

            // Take it: whatever rested on it falls; it hangs on the vine (kinematic, no colliders, nobody can grab it).
            ItemPhysics.WakeAround(item.VisualBounds(), item.Body);
            Rigidbody body = item.Body;
            if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            body.isKinematic = true;
            foreach (Collider col in item.Colliders) col.enabled = false;
            item.NotifyCarried();
            pulls.Add(p);
        }

        void UpdateVines(float dt)
        {
            if (pulls.Count == 0) return;
            // The vines start a little out from the hand (right at the eye they would fill the screen).
            Vector3 eyeNow = Eye;
            Vector3 hand = eyeNow + (HandPoint - eyeNow) * 1.8f;
            for (int i = pulls.Count - 1; i >= 0; i--)
            {
                VinePull p = pulls[i];
                p.Age += dt;
                if (p.Age < 0f) continue;
                if (!p.Item) { EndPull(i); continue; }
                if (p.Item.IsPlaced) // put away meanwhile (F10 tidy-all): let go of it
                {
                    foreach (Collider col in p.Item.Colliders) col.enabled = true;
                    p.Item.NotifyReleased();
                    EndPull(i);
                    continue;
                }
                if (!p.Line.enabled) p.Line.enabled = p.Ink.enabled = true;

                Transform t = p.Item.transform;
                Vector3 localCenter = p.Item.LocalBounds.center;
                Vector3 center = t.position + t.rotation * localCenter;

                if (p.Age < p.Shoot)
                {
                    // The vine whips out; leaves peel off its tip.
                    float k = p.Age / p.Shoot;
                    Vector3 tip = Vector3.Lerp(hand, center, 1f - (1f - k) * (1f - k));
                    DrawVine(p, hand, tip, 0f);
                    if (Random.value < 0.6f) PowerFx.Emit(fx.Leaves, tip, Random.value < 0.5f ? VineGreen : LeafLight, 1);
                    continue;
                }

                if (!p.Wrapped)
                {
                    // Snag: it wraps the item, a puff of leaves.
                    p.Wrapped = true;
                    p.ReelFrom = center;
                    p.StartRot = t.rotation;
                    PowerFx.Emit(fx.Leaves, center, VineGreen, 7);
                    PowerFx.Emit(fx.Leaves, center, LeafLight, 5);
                    p.Feet = FeetPoint(p.Index, p.Item);
                }

                float r = (p.Age - p.Shoot) / p.Reel;
                if (r >= 1f) { Arrive(p); EndPull(i); continue; }

                // Reel it in on a curve: a little hop up, then a pull that speeds up (smoothstep).
                Vector3 target = p.ToHands ? eyeNow + (hand - eyeNow).normalized * 1.25f : p.Feet;
                float e = r * r * (3f - 2f * r);
                float lift = 0.35f + 0.12f * Vector3.Distance(p.ReelFrom, target);
                Vector3 ctrl = (p.ReelFrom + target) * 0.5f + Vector3.up * lift;
                Vector3 pos = Bezier(p.ReelFrom, ctrl, target, e);
                Quaternion rot = p.StartRot * Quaternion.Euler(0f, p.Spin * e, p.Spin * 0.3f * e);
                t.SetPositionAndRotation(pos - rot * localCenter, rot);
                DrawVine(p, hand, pos, Mathf.Clamp01((p.Age - p.Shoot) / 0.08f));
            }
        }

        /// <summary>Where the extra items land: a little bundle on the floor in front of the player.</summary>
        Vector3 FeetPoint(int index, TidyItem item)
        {
            Transform pt = player.transform;
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = pt.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            int slot = index % 6;
            Vector3 p = pt.position + fwd * (0.95f + (slot / 3) * 0.4f) + right * ((slot % 3) - 1) * 0.42f;
            float half = item.LocalBounds.extents.magnitude * 0.6f;
            // Rest on whatever is there (floor or the heap), never inside it.
            Vector3 top = p + Vector3.up * 1.6f;
            if (Physics.SphereCast(top, 0.08f, Vector3.down, out RaycastHit hit, 3f, ~(1 << ItemPhysics.PlayerLayer), QueryTriggerInteraction.Ignore))
                p.y = hit.point.y + half + 0.04f;
            else p.y += half + 0.05f;
            return p;
        }

        void Arrive(VinePull p)
        {
            TidyItem item = p.Item;
            if (p.ToHands && interactor.AddToPile(item))
            {
                Play(popClip, 0.55f, 1f + 0.08f * p.Index);
                PowerFx.Emit(fx.Leaves, HandPoint, LeafLight, 4);
                return;
            }
            // At the feet (or the hands filled up meanwhile): back to physics, gently.
            Rigidbody body = item.Body;
            foreach (Collider col in item.Colliders) col.enabled = true;
            body.position = item.transform.position;
            body.rotation = item.transform.rotation;
            body.isKinematic = false;
            body.linearVelocity = Vector3.down * 0.5f;
            body.angularVelocity = Vector3.zero;
            item.NotifyReleased();
            body.WakeUp();
            Play(popClip, 0.45f, 0.85f + 0.05f * p.Index);
            PowerFx.Emit(fx.Leaves, item.transform.position, VineGreen, 5);
        }

        void EndPull(int i)
        {
            VinePull p = pulls[i];
            fx.Release(p.Line);
            fx.Release(p.Ink);
            p.Line = p.Ink = null;
            p.Item = null;
            pulls.RemoveAt(i);
            freePulls.Push(p);
        }

        /// <summary>A curly vine from the hand to <paramref name="to"/>, ending in a loop around it (<paramref name="loop"/> 0..1).</summary>
        void DrawVine(VinePull p, Vector3 from, Vector3 to, float loop)
        {
            Vector3 d = to - from;
            float len = Mathf.Max(0.05f, d.magnitude);
            Vector3 dir = d / len;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 1e-3f) side = cam.transform.right;
            side.Normalize();
            Vector3 up = Vector3.Cross(side, dir);
            Vector3 ctrl = from + d * 0.5f + up * (len * 0.16f) + side * (len * 0.1f * p.Side);
            float amp = 0.04f + 0.012f * len;
            float time = Time.time * 9f + p.Seed;

            for (int i = 0; i < VinePoints; i++)
            {
                float s = i / (float)(VinePoints - 1);
                float env = Mathf.Sin(Mathf.PI * s);
                float w = Mathf.Sin(s * 14f - time) * amp * env;
                float w2 = Mathf.Cos(s * 11f - time * 0.8f) * amp * 0.6f * env;
                vinePositions[i] = Bezier(from, ctrl, to, s) + side * w + up * w2;
            }
            float radius = p.Radius * loop;
            for (int j = 0; j < LoopPoints; j++)
            {
                float a = (j + 1) / (float)LoopPoints * Mathf.PI * 2.2f * p.Side;
                vinePositions[VinePoints + j] = to + (side * Mathf.Cos(a) + up * Mathf.Sin(a) - side) * radius + dir * (0.02f * j * loop);
            }
            p.Line.SetPositions(vinePositions);
            p.Ink.SetPositions(vinePositions);
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }
    }
}
