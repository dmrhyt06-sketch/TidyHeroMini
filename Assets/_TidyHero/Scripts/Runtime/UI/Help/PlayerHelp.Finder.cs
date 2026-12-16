using System.Collections.Generic;
using System.Diagnostics;
using TidyHero.Tidy;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace TidyHero.UI
{
    /// <summary>
    /// STRAY SCAN (H, <see cref="Player.PlayerControls.FindStrays"/>): once the floor or a room is <see cref="FinderShare"/>
    /// tidied, a press pings the items still lying around (of the rooms that far along; every room once the floor is):
    /// a hero-coloured burst over each one in view (nearest <see cref="MaxMarkers"/>, dimmer when a wall is in between) with
    /// a sparkle on the item, plus an edge arrow toward the nearest <see cref="MaxArrows"/> out of view. Lasts
    /// <see cref="PingSeconds"/>, then <see cref="FinderCooldown"/> s to recharge. Only remaining items are looked at, once
    /// per ping; the markers follow them per frame with pooled UI (no allocations). Not Super Vision: no rack, no path.
    /// </summary>
    public partial class PlayerHelp
    {
        public const float FinderShare = 0.9f, FinderCooldown = 30f, PingSeconds = 4f, PingRange = 70f;
        public const int MaxMarkers = 40, MaxArrows = 3;

        struct Mark
        {
            public TidyItem Item;
            public float Dist2;
            public float Delay;
            public bool Occluded;
        }

        readonly Mark[] marks = new Mark[MaxMarkers];
        readonly Mark[] arrowMarks = new Mark[MaxArrows];
        ComicShape[] markShapes, arrowShapes;
        int markCount, arrowCount;
        float pingStart = -100f, readyAt;
        bool finderAvailable, finderAnnounced;
        float nextFinderCheck;
        ParticleSystem sparkles;
        RectTransform finderRoot;
        Dictionary<(string, HeroId), RoomZone> roomOfKind;

        static int StaticMask => ~((1 << ItemPhysics.ItemLayer) | (1 << ItemPhysics.PlayerLayer) | (1 << 31) | (1 << 2));

        void BuildFinder()
        {
            finderRoot = ComicKit.Stretch("Stray Scan", canvas);
            finderRoot.SetAsFirstSibling(); // under the tip card
            markShapes = new ComicShape[MaxMarkers];
            for (int i = 0; i < MaxMarkers; i++)
            {
                ComicShape s = ComicKit.Shape("Stray", finderRoot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f), ComicTheme.Yellow,
                                              ComicShapeKind.Burst, 3f, Hud.DropThin);
                s.SetBurst(9, 0.55f, 17 + i, 0.12f);
                s.gameObject.SetActive(false);
                markShapes[i] = s;
            }
            arrowShapes = new ComicShape[MaxArrows];
            for (int i = 0; i < MaxArrows; i++)
            {
                ComicShape s = ComicKit.Shape("Stray Arrow", finderRoot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 46f), ComicTheme.Yellow,
                                              ComicShapeKind.Polygon, 3.5f, ComicTheme.DropSmall);
                s.SetPolygon(ComicKit.ArrowRight);
                s.gameObject.SetActive(false);
                arrowShapes[i] = s;
            }
            sparkles = MakeSparkles();
        }

        ParticleSystem MakeSparkles()
        {
            var feedback = FindAnyObjectByType<Feedback.FeedbackService>();
            Material src = feedback && feedback.ParticleMaterial ? feedback.ParticleMaterial : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            var mat = new Material(src) { name = "StrayScan_Sparkle" };
            mat.SetTexture("_BaseMap", RuntimeSprites.SoftDotTexture(32));
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            var go = new GameObject("Stray Scan Sparkles");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 800;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.gravityModifier = -0.05f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.18f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        /// <summary>0 ready, 1 recharging, 2 locked (under the share), 3 floor tidied.</summary>
        int FinderState()
        {
            if (tracker.IsAllComplete) return 3;
            if (!finderAvailable) return 2;
            return Time.time < readyAt ? 1 : 0;
        }

        void UpdateFinder(bool gameplay)
        {
            if (Time.time >= nextFinderCheck)
            {
                nextFinderCheck = Time.time + 1f;
                finderAvailable = ComputeFinderAvailable();
                if (finderAvailable && !finderAnnounced && gameplay)
                {
                    finderAnnounced = true; // once per session; the status view and the pause card name the key too
                    if (hud) hud.Toast($"<b>STRAY SCAN</b> is ready!  {ComicKit.Key("H")} pings the items still lying around", 4.5f, HudController.MessageStyle.Caption);
                }
            }
            if (gameplay && Controls != null && Controls.FindStrays.WasPressedThisFrame()) TryPing();
            if (markCount > 0 || arrowCount > 0) TickMarkers();
        }

        bool ComputeFinderAvailable()
        {
            int total = tracker.TotalSlots;
            if (total == 0 || tracker.IsAllComplete) return false;
            if (tracker.FilledSlots >= total * FinderShare) return true;
            foreach (RoomZone r in tracker.Rooms)
                if (r && r.Total > 0 && !r.IsComplete && r.Progress >= FinderShare) return true;
            return false;
        }

        /// <summary>Key press (or tests): pings if ready, otherwise says why not. True = pinged.</summary>
        public bool TryPing()
        {
            finderAvailable = ComputeFinderAvailable();
            if (!finderAvailable)
            {
                if (tracker.IsAllComplete) return false;
                PlaySound(deniedClip, 0.5f);
                int pct = tracker.TotalSlots > 0 ? Mathf.FloorToInt(100f * tracker.FilledSlots / tracker.TotalSlots) : 0;
                if (hud) hud.Toast($"<b>STRAY SCAN</b> works from {Mathf.RoundToInt(FinderShare * 100f)} % tidied (a room or the floor). The floor is at {pct} %.", 3f, HudController.MessageStyle.Caption);
                return false;
            }
            if (Time.time < readyAt)
            {
                PlaySound(deniedClip, 0.5f);
                if (hud) hud.Toast($"<b>STRAY SCAN</b> is recharging: {Mathf.CeilToInt(readyAt - Time.time)} s", 1.6f, HudController.MessageStyle.Caption);
                return false;
            }
            Ping();
            return true;
        }

        void Ping()
        {
            var watch = Stopwatch.StartNew();
            MessGenerator mess = MessGenerator.Instance;
            if (!mess || !cam) return;
            if (roomOfKind == null)
            {
                roomOfKind = new Dictionary<(string, HeroId), RoomZone>();
                foreach (DisplayFixture f in DisplayFixture.All)
                    if (f && f.Room) roomOfKind[(f.Family ?? "", f.Owner)] = f.Room;
            }
            bool floorWide = tracker.FilledSlots >= tracker.TotalSlots * FinderShare;
            Vector3 eye = cam.transform.position;
            markCount = arrowCount = 0;
            int remaining = 0;
            var items = mess.PileItems;
            for (int i = 0; i < items.Count; i++)
            {
                TidyItem item = items[i];
                if (!item || item.IsPlaced || item.IsHeld || !item.Definition) continue;
                Vector3 c = ItemCenter(item);
                if (c.y < -10f) continue; // parked for a save restore
                if (!floorWide)
                {
                    RoomZone room = RoomOf(item);
                    if (!room || room.IsComplete || room.Progress < FinderShare) continue;
                }
                remaining++;
                float d2 = (c - eye).sqrMagnitude;
                Vector3 vp = cam.WorldToViewportPoint(c);
                bool inView = vp.z > 0.25f && vp.x > 0.03f && vp.x < 0.97f && vp.y > 0.05f && vp.y < 0.95f;
                if (inView && d2 < PingRange * PingRange) Keep(marks, ref markCount, item, d2);
                else if (!inView) Keep(arrowMarks, ref arrowCount, item, d2);
            }
            // In view: nearest first, a ripple outwards; dimmer behind walls. Sparkles on the item itself.
            for (int i = 0; i < markCount; i++)
            {
                Vector3 c = ItemCenter(marks[i].Item);
                marks[i].Occluded = Physics.Linecast(eye, c, StaticMask, QueryTriggerInteraction.Ignore);
                marks[i].Delay = i * 0.035f;
                Color hero = HeroInfo.Color(marks[i].Item.Definition.owner);
                ComicShape s = markShapes[i];
                s.Fill = hero;
                s.gameObject.SetActive(true);
                s.canvasRenderer.SetAlpha(0f);
                if (!marks[i].Occluded)
                {
                    var p = new ParticleSystem.EmitParams { position = c, applyShapeToPosition = true, startColor = Color.Lerp(hero, Color.white, 0.45f) };
                    sparkles.Emit(p, 10);
                }
            }
            for (int i = markCount; i < MaxMarkers; i++) if (markShapes[i].gameObject.activeSelf) markShapes[i].gameObject.SetActive(false);
            for (int i = 0; i < MaxArrows; i++)
            {
                bool on = i < arrowCount;
                if (on) arrowShapes[i].Fill = HeroInfo.Color(arrowMarks[i].Item.Definition.owner);
                if (arrowShapes[i].gameObject.activeSelf != on) arrowShapes[i].gameObject.SetActive(on);
            }
            pingStart = Time.time;
            readyAt = Time.time + FinderCooldown;
            PlaySound(pingClip, 0.6f);
            if (hud)
            {
                hud.Toast(remaining == 1 ? "<b>STRAY SCAN!</b>  One item is still out of place" : $"<b>STRAY SCAN!</b>  {remaining} items are still out of place",
                          2.6f, HudController.MessageStyle.Caption);
                hud.ComicPop(eye + cam.transform.forward * 2.3f + cam.transform.up * 0.5f - cam.transform.right * 0.6f, "SPOTTED!", ComicPopFx.StyleVision, 0f);
            }
            watch.Stop();
            PingMs = (float)watch.Elapsed.TotalMilliseconds;
            Pings++;
            LastPingMarkers = markCount;
            LastPingArrows = arrowCount;
            LastPingRemaining = remaining;
            pingFrames = 0;
            pingFrameMsSum = 0f;
            PingFrameMsMax = 0f;
            Debug.Log($"[TidyHero] Stray scan: {remaining} remaining{(floorWide ? "" : " (rooms >= 90 %)")}, {markCount} marked in view, {arrowCount} arrows, {PingMs:F2} ms");
        }

        RoomZone RoomOf(TidyItem item)
        {
            TidyItemDefinition def = item.Definition;
            if (roomOfKind.TryGetValue((def.family ?? "", def.owner), out RoomZone r)) return r;
            PlacementSlot slot = PlacementSlot.TargetFor(def); // suit pieces
            return slot ? slot.Room : null;
        }

        static Vector3 ItemCenter(TidyItem item) => item.Body ? item.Body.worldCenterOfMass : item.transform.position;

        /// <summary>Keeps the nearest <c>list.Length</c> by distance (insertion into a short sorted array).</summary>
        static void Keep(Mark[] list, ref int count, TidyItem item, float d2)
        {
            int cap = list.Length;
            if (count == cap && d2 >= list[cap - 1].Dist2) return;
            int i = count < cap ? count++ : cap - 1;
            while (i > 0 && list[i - 1].Dist2 > d2) { list[i] = list[i - 1]; i--; }
            list[i] = new Mark { Item = item, Dist2 = d2 };
        }

        int pingFrames;
        float pingFrameMsSum;

        void TickMarkers()
        {
            long t0 = Stopwatch.GetTimestamp();
            float age = Time.time - pingStart;
            bool over = age > PingSeconds || !cam;
            Vector2 size = canvas.rect.size;
            Vector2 half = size * 0.5f;
            float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
            bool showUi = cardVisible; // hidden under menus / the status view like the tip card
            for (int i = 0; i < markCount; i++)
            {
                ComicShape s = markShapes[i];
                TidyItem item = marks[i].Item;
                float k = age - marks[i].Delay;
                if (over || !item || item.IsPlaced || item.IsHeld || !showUi)
                {
                    if (over || !item || item.IsPlaced || item.IsHeld) { if (s.gameObject.activeSelf) s.gameObject.SetActive(false); }
                    else s.canvasRenderer.SetAlpha(0f);
                    continue;
                }
                Vector3 sp = cam.WorldToScreenPoint(ItemCenter(item));
                if (sp.z <= 0.1f || k < 0f) { s.canvasRenderer.SetAlpha(0f); continue; }
                s.rectTransform.anchoredPosition = new Vector2(sp.x / sw * size.x - half.x, sp.y / sh * size.y - half.y);
                float pop = k < 0.18f ? Mathf.SmoothStep(0f, 1.25f, k / 0.18f) : k < 0.3f ? Mathf.Lerp(1.25f, 1f, (k - 0.18f) / 0.12f) : 1f;
                float fade = Mathf.Clamp01((PingSeconds - age) / 0.5f);
                float dist = Mathf.Sqrt(marks[i].Dist2);
                float scale = pop * (1f + 0.1f * Mathf.Sin(k * 9f)) * Mathf.Lerp(1.1f, 0.65f, Mathf.InverseLerp(3f, 30f, dist)) * (marks[i].Occluded ? 0.8f : 1f);
                s.rectTransform.localScale = new Vector3(scale, scale, 1f);
                s.rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * 40f);
                s.canvasRenderer.SetAlpha(fade * (marks[i].Occluded ? 0.55f : 1f));
            }
            Vector2 margin = half - new Vector2(80f, 80f);
            for (int i = 0; i < arrowCount; i++)
            {
                ComicShape s = arrowShapes[i];
                TidyItem item = arrowMarks[i].Item;
                if (over || !item || item.IsPlaced || item.IsHeld) { if (s.gameObject.activeSelf) s.gameObject.SetActive(false); continue; }
                if (!showUi) { s.canvasRenderer.SetAlpha(0f); continue; }
                Vector3 sp = cam.WorldToScreenPoint(ItemCenter(item));
                bool behind = sp.z < 0f;
                Vector2 local = new(sp.x / sw * size.x - half.x, sp.y / sh * size.y - half.y);
                if (behind) local = -local;
                if (local.sqrMagnitude < 1f) local = new Vector2(0f, -1f);
                bool inside = !behind && Mathf.Abs(local.x) < margin.x && Mathf.Abs(local.y) < margin.y;
                if (inside) { s.canvasRenderer.SetAlpha(0f); continue; } // came into view: the burst would say more, the arrow just steps aside
                float f = Mathf.Min(margin.x / Mathf.Max(Mathf.Abs(local.x), 0.001f), margin.y / Mathf.Max(Mathf.Abs(local.y), 0.001f));
                Vector2 edge = local * f;
                s.rectTransform.anchoredPosition = edge + local.normalized * (6f * Mathf.Sin(age * 8f + i));
                s.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg);
                float k = age - i * 0.08f;
                float pop = k < 0.2f ? Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, k) / 0.2f) : 1f;
                s.rectTransform.localScale = new Vector3(pop, pop, 1f);
                s.canvasRenderer.SetAlpha(Mathf.Clamp01((PingSeconds - age) / 0.5f));
            }
            if (over) { markCount = 0; arrowCount = 0; }
            float ms = (float)((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency);
            pingFrames++;
            pingFrameMsSum += ms;
            PingFrameMsAvg = pingFrameMsSum / pingFrames;
            if (ms > PingFrameMsMax) PingFrameMsMax = ms;
        }

        // ---------------- Test hooks ----------------

        public static float PingMs { get; private set; }
        public static float PingFrameMsAvg { get; private set; }
        public static float PingFrameMsMax { get; private set; }
        public static int Pings { get; private set; }
        public static int LastPingMarkers { get; private set; }
        public static int LastPingArrows { get; private set; }
        public static int LastPingRemaining { get; private set; }
        public bool FinderAvailable => ComputeFinderAvailable();

        /// <summary>Tests: the next ping is ready now.</summary>
        public void DebugResetFinder() { readyAt = 0f; }

        /// <summary>
        /// Tests: tidies the floor up to <paramref name="share"/> (0..1) through the real placement path (events, credits,
        /// saves: run under the save override). <paramref name="wholeRacks"/> fills rack after rack (finished racks to tick),
        /// otherwise a spread of items over every rack (deterministic order).
        /// </summary>
        public int DebugTidyTo(float share, bool wholeRacks)
        {
            if (interactor) interactor.DropAll();
            if (Upgrades.Dog.FrecklesDog.Instance) Upgrades.Dog.FrecklesDog.Instance.ReleaseAll();
            MessGenerator mess = MessGenerator.Instance;
            if (!mess) return 0;
            int want = Mathf.CeilToInt(tracker.TotalSlots * Mathf.Clamp01(share));
            int have = 0;
            foreach (RoomZone r in tracker.Rooms) if (r) foreach (DisplayFixture f in r.Fixtures) have += f.ReservedCount;
            foreach (PlacementSlot s in PlacementSlot.All) if (s.IsFilled) have++;
            var loose = new List<TidyItem>();
            foreach (TidyItem item in mess.PileItems)
                if (item && !item.IsPlaced && !item.IsHeld && item.Definition && ItemCenter(item).y > -10f) loose.Add(item);
            if (!wholeRacks)
            {
                var rng = new System.Random(1234);
                for (int i = loose.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (loose[i], loose[j]) = (loose[j], loose[i]); }
            }
            else loose.Sort((a, b) => string.CompareOrdinal(a.Definition.family + a.Definition.owner, b.Definition.family + b.Definition.owner));
            int placed = 0;
            foreach (TidyItem item in loose)
            {
                if (have >= want) break;
                bool ok;
                PlacementSlot slot = PlacementSlot.TargetFor(item.Definition);
                if (slot) { slot.Place(item, ignoreDrawer: true); ok = item.IsPlaced; }
                else
                {
                    DisplayFixture f = null;
                    foreach (DisplayFixture d in DisplayFixture.All)
                        if (d.Accepts(item.Definition) && d.FirstFreeSlotFor(item.Definition) >= 0) { f = d; break; }
                    ok = f && f.PlaceAt(item, f.FirstFreeSlotFor(item.Definition));
                }
                if (ok) { have++; placed++; }
            }
            Debug.Log($"[TidyHero] Help test: {placed} items placed (floor target {share:P0})");
            return placed;
        }
    }
}
