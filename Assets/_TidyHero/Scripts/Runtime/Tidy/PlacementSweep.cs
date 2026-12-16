#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using TidyHero.Player;
using TidyHero.UI;
using TidyHero.Upgrades;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// Editor-only placement test harness (eval scripts, no gameplay change). For every item definition it puts a real
    /// heap item into the player's hands (<see cref="PlayerInteractor.AddToPile"/>), teleports the player in front of the
    /// item's own fixture and checks, over real frames, that a placement target (<see cref="PlayerInteractor.PendingSpot"/>),
    /// the ghost and the "PLACE ON DISPLAY" prompt appear; on the same frame a synchronous grid of views (closest standable
    /// spot / 1.2 / 2 / 2.5 / 3 m, straight and 30 degrees to each side, looking at the target slot, the rack's centre and the corners of
    /// its front) is checked with the same query the interactor uses (<see cref="TidySpot.FindFor"/>).
    /// Phase A ("states"): the 500 definitions in each Super Vision state (fresh, during X-ray, after it ended by timer / X again /
    /// placing / dropping / an R swap / pause-resume), nothing placed except the probes. Phase B ("fill"): every heap item is
    /// placed by the click path (<see cref="PlayerInteractor.Release"/>) rack after rack, so each rack is checked empty, half
    /// full and with one free slot per group; then the 30 suit pieces at their capsules.
    /// Writes <c>summary.txt</c> + <c>failures.csv</c> to the given folder. Run under TIDYHERO_SAVE_ROOT: placing writes the slot.
    /// Usage (Play, gameplay running): <c>TidyHero.Tidy.PlacementSweep.Begin(@"C:\temp\sweep", "AB")</c>; poll
    /// <c>PlacementSweep.Running</c> / <c>Status</c>.
    /// </summary>
    public class PlacementSweep : MonoBehaviour
    {
        public static bool Running { get; private set; }
        public static string Status { get; private set; } = "idle";
        public static string Summary { get; private set; } = "";

        string outDir, phases, familyFilter, stateList;
        int fixtureLimit;

        PlayerInteractor interactor;
        FirstPersonController player;
        HudController hud;
        HeroPowers powers;
        Transform cam;

        readonly StringBuilder fails = new();
        readonly StringBuilder summary = new();
        readonly Dictionary<string, int[]> tally = new(); // key -> {checks, fails}

        public static void Begin(string outDir, string phases = "AB", string familyFilter = null, int fixtureLimit = 999, string states = null)
        {
            if (Running) { Debug.LogWarning("[TidyHero] PlacementSweep already running"); return; }
            var go = new GameObject("Placement Sweep");
            var s = go.AddComponent<PlacementSweep>();
            s.outDir = outDir;
            s.phases = phases ?? "AB";
            s.familyFilter = string.IsNullOrEmpty(familyFilter) ? null : familyFilter;
            s.fixtureLimit = fixtureLimit;
            s.stateList = states;
            Running = true;
            Status = "starting";
            s.StartCoroutine(s.Run());
        }

        public static void Stop()
        {
            var s = FindAnyObjectByType<PlacementSweep>();
            if (s) { s.StopAllCoroutines(); s.Finish("stopped"); }
        }

        // ---------------------------------------------------------------- run

        IEnumerator Run()
        {
            Directory.CreateDirectory(outDir);
            interactor = FindAnyObjectByType<PlayerInteractor>();
            player = FindAnyObjectByType<FirstPersonController>();
            hud = FindAnyObjectByType<HudController>();
            powers = HeroPowers.Instance;
            if (!interactor || !player || !hud) { Finish("no player / HUD"); yield break; }
            cam = player.CameraTransform;
            fails.AppendLine("phase,state,family,owner,variant,item,check,view,detail");

            // Freckles would carry items away mid-sweep.
            var dog = FindAnyObjectByType<TidyHero.Upgrades.Dog.FrecklesDog>();
            if (dog) dog.gameObject.SetActive(false);
            HeroProgress.DevSetLevel(UpgradeId.Vision, 3);
            HeroProgress.DevSetLevel(UpgradeId.Strength, 3);
            yield return null;
            yield return null;

            var fixtures = new List<DisplayFixture>();
            foreach (DisplayFixture f in DisplayFixture.All)
                if (familyFilter == null || familyFilter.Split(',').Contains(f.Family)) fixtures.Add(f);
            // The owner's report (a Tide polearm) first.
            fixtures.Sort((a, b) => a.Family == b.Family ? string.CompareOrdinal(a.name, b.name)
                                  : a.Family == "polearm" ? -1 : b.Family == "polearm" ? 1 : string.CompareOrdinal(a.Family, b.Family));
            if (fixtures.Count > fixtureLimit) fixtures.RemoveRange(fixtureLimit, fixtures.Count - fixtureLimit);
            summary.AppendLine($"fixtures: {fixtures.Count}");

            if (phases.Contains("A"))
            {
                string[] states = { "fresh", "xray_on", "after_timer", "after_xagain", "after_place", "after_drop", "after_swapR", "after_pause" };
                foreach (string st in states)
                {
                    if (stateList != null && !stateList.Split(',').Contains(st)) continue;
                    yield return SetUpState(st);
                    yield return StateSweep(st, fixtures);
                    WriteFiles();
                }
            }
            if (phases.Contains("B"))
            {
                yield return EndXRay();
                foreach (DisplayFixture f in fixtures) yield return FillFixture(f);
                if (familyFilter == null) yield return SuitSweep();
            }
            else if (phases.Contains("S")) { yield return EndXRay(); yield return SuitSweep(); } // the 30 suit pieces only
            Finish("done");
        }

        void Finish(string why)
        {
            if (interactor) interactor.DropAll();
            var sb = new StringBuilder();
            sb.AppendLine($"PlacementSweep {why} at {System.DateTime.Now:HH:mm:ss}");
            sb.Append(summary);
            sb.AppendLine("--- tally (checks / fails) ---");
            var keys = new List<string>(tally.Keys);
            keys.Sort(string.CompareOrdinal);
            foreach (string k in keys) sb.AppendLine($"{k}: {tally[k][0]} / {tally[k][1]}");
            Summary = sb.ToString();
            WriteFiles();
            Status = why;
            Running = false;
            Destroy(gameObject);
        }

        void WriteFiles()
        {
            try
            {
                File.WriteAllText(Path.Combine(outDir, "failures.csv"), fails.ToString());
                var sb = new StringBuilder(summary.ToString());
                var keys = new List<string>(tally.Keys);
                keys.Sort(string.CompareOrdinal);
                foreach (string k in keys) sb.AppendLine($"{k}: {tally[k][0]} / {tally[k][1]}");
                File.WriteAllText(Path.Combine(outDir, "summary.txt"), sb.ToString());
            }
            catch (System.Exception e) { Debug.LogWarning("[TidyHero] PlacementSweep write: " + e.Message); }
        }

        void Count(string key, bool ok)
        {
            if (!tally.TryGetValue(key, out int[] t)) tally[key] = t = new int[2];
            t[0]++;
            if (!ok) t[1]++;
        }

        void Fail(string phase, string state, TidyItem item, string check, string view, string detail)
        {
            TidyItemDefinition d = item ? item.Definition : null;
            fails.AppendLine($"{phase},{state},{d?.family},{d?.owner},{d?.Variant},{d?.itemId},{check},{view.Replace(',', '.')},{detail.Replace(',', ';')}");
        }

        // ---------------------------------------------------------------- states (phase A)

        TidyItem Probe(System.Predicate<TidyItem> extra = null)
        {
            foreach (TidyItem it in FindObjectsByType<TidyItem>())
                if (it && it.CanBeGrabbed && it.Definition && DisplayFixtureOf(it.Definition) && (extra == null || extra(it))) return it;
            return null;
        }

        static DisplayFixture DisplayFixtureOf(TidyItemDefinition def)
        {
            foreach (DisplayFixture f in DisplayFixture.All) if (f.Accepts(def)) return f;
            return null;
        }

        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator StartXRay()
        {
            if (!powers) yield break;
            if (!interactor.Held) { TidyItem p = Probe(); if (p) interactor.AddToPile(p); yield return Frames(2); }
            powers.ResetCooldowns();
            powers.Use(PowerKind.Vision);
            yield return Frames(3);
        }

        IEnumerator EndXRay()
        {
            if (!powers) yield break;
            if (powers.VisionActive) { powers.ResetCooldowns(); powers.Use(PowerKind.Vision); }
            float t = 0f;
            while (powers.VisionAmount > 0f && t < 3f) { t += Time.unscaledDeltaTime; yield return null; }
        }

        IEnumerator SetUpState(string st)
        {
            Status = "setup " + st;
            interactor.DropAll();
            yield return EndXRay();
            switch (st)
            {
                case "xray_on":
                case "after_drop":
                case "after_swapR":
                    yield return StartXRay();
                    if (st == "after_drop") { LookAtSky(); yield return Frames(2); interactor.Release(); yield return Frames(2); }
                    break;
                case "after_timer":
                    yield return StartXRay();
                    float t = 0f;
                    while (powers && (powers.VisionActive || powers.VisionAmount > 0f) && t < 20f) { t += Time.deltaTime; yield return null; }
                    break;
                case "after_xagain":
                    yield return StartXRay();
                    yield return Frames(20);
                    powers?.ResetCooldowns();
                    powers?.Use(PowerKind.Vision);
                    yield return Frames(30);
                    break;
                case "after_place":
                {
                    interactor.DropAll();
                    TidyItem p = Probe(it => it.Definition.family == "throwing_blade") ?? Probe();
                    interactor.AddToPile(p);
                    yield return Frames(2);
                    yield return StartXRay();
                    DisplayFixture f = DisplayFixtureOf(p.Definition);
                    yield return StandAndLook(f, p, 1.6f, 0f, null);
                    yield return Frames(3);
                    bool before = powers && powers.VisionActive;
                    if (interactor.PendingSpot) interactor.Release();
                    yield return Frames(30);
                    summary.AppendLine($"after_place probe {p.Definition.itemId}: placed {p.IsPlaced}, x-ray was {before}, now {(powers ? powers.VisionActive : false)}");
                    break;
                }
                case "after_pause":
                    yield return StartXRay();
                    GameMenus.Instance?.OpenPause();
                    for (int i = 0; i < 20; i++) yield return null;
                    GameMenus.Instance?.Resume();
                    yield return Frames(5);
                    break;
            }
            summary.AppendLine($"state {st}: x-ray active {(powers ? powers.VisionActive : false)}, amount {(powers ? powers.VisionAmount : 0f):F2}");
        }

        void LookAtSky()
        {
            player.Teleport(player.transform.position, player.Yaw, -80f);
        }

        IEnumerator StateSweep(string st, List<DisplayFixture> fixtures)
        {
            bool keepXRay = st == "xray_on" || st == "after_drop" || st == "after_swapR" || st == "after_pause";
            int n = 0;
            foreach (DisplayFixture f in fixtures)
            {
                for (int g = 0; g < Mathf.Max(1, f.GroupCount); g++)
                {
                    int variant = f.VariantOfGroup(g);
                    TidyItem item = HeapItemFor(f, variant);
                    if (!item) { summary.AppendLine($"{st}: no heap item for {f.name} v{variant}"); continue; }
                    Status = $"A {st} {++n}";
                    if (st == "after_swapR")
                    {
                        // The sweep item goes onto the pile under another item, then R brings it to the hands.
                        interactor.DropAll();
                        TidyItem other = Probe(it => it != item && it.Definition.family != f.Family);
                        if (other) interactor.AddToPile(other);
                        interactor.AddToPile(item);
                        yield return null;
                        interactor.SwitchToNext();
                    }
                    else
                    {
                        interactor.DropAll();
                        interactor.AddToPile(item);
                    }
                    if (keepXRay && powers && !powers.VisionActive) { powers.ResetCooldowns(); powers.Use(PowerKind.Vision); }
                    yield return CheckItem("A", st, f, item, place: false);
                }
            }
            interactor.DropAll();
        }

        TidyItem HeapItemFor(DisplayFixture f, int variant)
        {
            MessGenerator mg = MessGenerator.Instance;
            if (!mg) return null;
            foreach (TidyItem it in mg.ItemsOf(f.Family, f.Owner))
                if (it && it.CanBeGrabbed && it.Definition && (variant < 0 || it.Definition.Variant == variant)) return it;
            return null;
        }

        // ---------------------------------------------------------------- fill (phase B)

        IEnumerator FillFixture(DisplayFixture f)
        {
            MessGenerator mg = MessGenerator.Instance;
            var items = new List<TidyItem>();
            foreach (TidyItem it in mg.ItemsOf(f.Family, f.Owner)) if (it && it.CanBeGrabbed) items.Add(it);
            // Group by group so each row goes empty -> one free slot -> full, but start in the middle row.
            items.Sort((a, b) => ((f.GroupOf(a.Definition) + 2) % 5).CompareTo((f.GroupOf(b.Definition) + 2) % 5));
            int k = 0;
            foreach (TidyItem item in items)
            {
                Status = $"B {f.name} {++k}/{items.Count}";
                interactor.DropAll();
                interactor.AddToPile(item);
                yield return CheckItem("B", "fill" + f.ReservedCount, f, item, place: true);
            }
            Count($"B fixture full {f.Family}", f.ReservedCount == f.SlotCount);
            if (f.ReservedCount != f.SlotCount) Fail("B", "end", null, "not_full", f.name, $"{f.ReservedCount}/{f.SlotCount}");
        }

        // ---------------------------------------------------------------- one item

        static readonly float[] Distances = { -1f, 1.2f, 2f, 2.5f, 3f };   // -1 = closest standable
        static readonly float[] Angles = { 0f, -30f, 30f };

        IEnumerator CheckItem(string phase, string st, DisplayFixture f, TidyItem item, bool place)
        {
            yield return null;
            if (interactor.Held != item) { Count($"{phase} {st} held", false); Fail(phase, st, item, "not_in_hands", "", ""); yield break; }

            // Real frames at the natural view: 1.6 m in front, looking at the slot it will take.
            bool stood = false;
            yield return StandAndLook(f, item, 1.6f, 0f, ok => stood = ok);
            if (!stood) yield return StandAndLook(f, item, -1f, 0f, ok => stood = ok);
            yield return Frames(3);
            TidySpot pending = interactor.PendingSpot;
            bool spotOk = pending && pending.Fixture == f && f.Takes(pending.Index, item.Definition);
            float dist = pending ? Vector3.Distance(cam.position, f.SlotCenter(pending.Index)) : 99f;
            bool ghostOk = !spotOk || dist >= PlacementSlot.GhostDistance || PlacementGhost.Visible;
            string prompt = hud.PromptShown;
            bool promptOk = prompt.Contains("PLACE ON DISPLAY");
            string key = $"{phase} {(st.StartsWith("fill") ? "fill" : st)}";
            Count($"{key} real spot", spotOk);
            Count($"{key} real ghost", ghostOk);
            Count($"{key} real prompt", promptOk);
            Count($"family {f.Family} real", spotOk && promptOk);
            if (!spotOk) Fail(phase, st, item, "real_spot", "1.6m/0", pending ? $"{pending.Fixture?.name}#{pending.Index}" : "none");
            if (!ghostOk) Fail(phase, st, item, "real_ghost", "1.6m/0", $"dist {dist:F2}");
            if (!promptOk) Fail(phase, st, item, "real_prompt", "1.6m/0", prompt.Replace(',', ' ').Replace('\n', ' '));

            // Same frame: the synchronous grid of views.
            Grid(phase, st, f, item);
            yield return StandAndLook(f, item, 1.6f, 0f, null);
            if (!stood) yield return StandAndLook(f, item, -1f, 0f, null);

            if (place)
            {
                yield return null;
                yield return null;
                TidySpot p = interactor.PendingSpot;
                if (p) interactor.Release(); // the click's "put it away" branch
                bool placed = item.IsPlaced && item.PlacedAt.Fixture == f && f.Takes(item.PlacedAt.Index, item.Definition);
                Count($"{phase} click places", placed);
                if (!placed) { Fail(phase, st, item, "click", "1.6m/0", p ? "release failed" : "no pending"); interactor.DropAll(); }
                if (!placed && f.TryPlace(item)) { } // keep the rack filling so later rows are still tested
            }
        }

        readonly List<Vector3> looks = new();
        readonly List<string> lookNames = new();

        void Grid(string phase, string st, DisplayFixture f, TidyItem item)
        {
            Vector3 savedPos = player.transform.position;
            float savedYaw = player.Yaw, savedPitch = player.Pitch;
            FixtureBox(f, out Bounds box);
            string key = $"{phase} {(st.StartsWith("fill") ? "fill" : st)}";
            foreach (float d in Distances)
                foreach (float a in Angles)
                {
                    if (!StandPoint(f, item, box, d, a, out Vector3 foot, out float used)) { Count($"{key} grid skipped (no floor)", true); continue; }
                    player.Teleport(foot, 0f, 0f);
                    Physics.SyncTransforms();
                    Vector3 eye = cam.position;
                    looks.Clear(); lookNames.Clear();
                    int slot = f.NearestFreeSlotFor(item.Definition, eye);
                    if (slot >= 0) { looks.Add(f.CenterFor(slot, item.LocalBounds)); lookNames.Add("slot"); }
                    looks.Add(f.transform.TransformPoint(box.center)); lookNames.Add("center");
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 l = new(Mathf.Lerp(box.min.x, box.max.x, c % 2 == 0 ? 0.15f : 0.85f), Mathf.Lerp(box.min.y, box.max.y, c < 2 ? 0.15f : 0.85f), box.min.z);
                        looks.Add(f.transform.TransformPoint(l)); lookNames.Add(c < 2 ? "corner_low" : "corner_high");
                    }
                    for (int i = 0; i < looks.Count; i++)
                    {
                        // Only views where the rack point is actually in sight count (another island or a wall between = skipped).
                        if (!Seen(eye, looks[i], f)) { Count($"{key} grid skipped (blocked)", true); continue; }
                        Vector3 dir = looks[i] - eye;
                        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                        float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
                        player.Teleport(foot, yaw, pitch);
                        Physics.SyncTransforms();
                        PlacementSlot.ViewRay = new Ray(cam.position, cam.forward);
                        PlacementSlot.HasViewRay = true;
                        TidySpot s = TidySpot.FindFor(item);
                        bool ok = s && s.Fixture == f && f.Takes(s.Index, item.Definition);
                        string dn = d < 0f ? "closest" : $"{d:0.#}m";
                        Count($"{key} grid {lookNames[i]} {dn}", ok);
                        if (!ok) Fail(phase, st, item, "grid_" + lookNames[i], $"{dn}({used:F2})/{a:F0}", s ? $"{(s.Fixture ? s.Fixture.name : "slot")}#{s.Index}" : "none " + Why(f, item, cam.position));
                    }
                }
            player.Teleport(savedPos, savedYaw, savedPitch);
            Physics.SyncTransforms();
        }

        /// <summary>Diagnostics for a miss: every free slot of the item's group, its distance and what hides it from the eye.</summary>
        string Why(DisplayFixture f, TidyItem item, Vector3 eye)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < f.SlotCount; i++)
            {
                if (!f.IsFreeFor(i, item.Definition)) continue;
                Vector3 c = f.CenterFor(i, item.LocalBounds);
                Vector3 to = c - eye;
                string block = "";
                int n = Physics.RaycastNonAlloc(eye, to.normalized, seenHits, to.magnitude - 0.03f, StaticMask, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < n; h++)
                {
                    Collider col = seenHits[h].collider;
                    if (col is CharacterController || col.transform.IsChildOf(f.transform)) continue;
                    block = col.name + "<" + (col.transform.parent ? col.transform.parent.name : "") + ">";
                    break;
                }
                sb.Append($" s{i}:{to.magnitude:F1}m{(block.Length > 0 ? " hidden by " + block : " seen")}");
            }
            return sb.ToString().Replace(',', ';');
        }

        readonly RaycastHit[] seenHits = new RaycastHit[32];

        /// <summary>Nothing solid but the rack itself (items and the player don't count) between the eye and the point.</summary>
        bool Seen(Vector3 eye, Vector3 target, DisplayFixture f)
        {
            Vector3 to = target - eye;
            float dist = to.magnitude;
            if (dist < 0.05f) return true;
            int n = Physics.RaycastNonAlloc(eye, to / dist, seenHits, dist - 0.02f, StaticMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = seenHits[i].collider;
                if (c is CharacterController || c.transform.IsChildOf(f.transform) || c.transform.IsChildOf(player.transform)) continue;
                return false;
            }
            return true;
        }

        IEnumerator StandAndLook(DisplayFixture f, TidyItem item, float d, float angle, System.Action<bool> done)
        {
            FixtureBox(f, out Bounds box);
            bool ok = StandPoint(f, item, box, d, angle, out Vector3 foot, out _);
            if (ok)
            {
                player.Teleport(foot, 0f, 0f);
                Physics.SyncTransforms();
                Vector3 eye = cam.position;
                int slot = f.NearestFreeSlotFor(item.Definition, eye);
                Vector3 look = slot >= 0 ? f.CenterFor(slot, item.LocalBounds) : f.transform.TransformPoint(box.center);
                Vector3 dir = look - eye;
                player.Teleport(foot, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg);
            }
            done?.Invoke(ok);
            yield return null;
        }

        static int StaticMask => ~((1 << ItemPhysics.ItemLayer) | (1 << ItemPhysics.PlayerLayer) | (1 << 2));

        /// <summary>A floor point the player's capsule fits on, <paramref name="d"/> m in front of the rack's front (-1 = closest).</summary>
        bool StandPoint(DisplayFixture f, TidyItem item, Bounds box, float d, float angle, out Vector3 foot, out float used)
        {
            foot = default;
            used = d;
            int slot = f.NearestFreeSlotFor(item.Definition, f.transform.TransformPoint(new Vector3(box.center.x, 1.6f, box.min.z - 1.6f)));
            Vector3 pivotLocal = slot >= 0 ? f.transform.InverseTransformPoint(f.CenterFor(slot, item.LocalBounds)) : box.center;
            Vector3 front = f.transform.TransformPoint(new Vector3(pivotLocal.x, 0f, box.min.z));
            Vector3 n = -f.transform.forward; n.y = 0f; n.Normalize();
            n = Quaternion.Euler(0f, angle, 0f) * n;
            float floorY = f.transform.position.y;
            if (d >= 0f) return Standable(front + n * d, floorY, out foot);
            for (float t = 0.36f; t < 2.5f; t += 0.04f)
                if (Standable(front + n * t, floorY, out foot)) { used = t; return true; }
            return false;
        }

        bool Standable(Vector3 p, float floorY, out Vector3 foot)
        {
            foot = default;
            Vector3 top = new(p.x, floorY + 1.2f, p.z);
            if (!Physics.Raycast(top, Vector3.down, out RaycastHit hit, 2f, StaticMask, QueryTriggerInteraction.Ignore)) return false;
            if (Mathf.Abs(hit.point.y - floorY) > 0.35f) return false;
            foot = hit.point;
            Vector3 a = foot + Vector3.up * 0.37f, b = foot + Vector3.up * 1.45f;
            foreach (Collider c in Physics.OverlapCapsule(a, b, 0.34f, StaticMask, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(player.transform)) return false;
            return true;
        }

        /// <summary>The rack's drawn box in its own space (no placed items, no lamp hardware, no shadow-slot quads).</summary>
        static void FixtureBox(DisplayFixture f, out Bounds box)
        {
            box = new Bounds(Vector3.zero, Vector3.zero);
            bool any = false;
            foreach (Renderer r in f.GetComponentsInChildren<Renderer>())
            {
                if (r.GetComponentInParent<TidyItem>()) continue;
                string n = r.transform.parent ? r.transform.parent.name : "";
                if (n == "Raf Lambası" || n == "Raf Gölgeleri" || r.name == "Raf Gölgeleri") continue;
                Bounds wb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = f.transform.InverseTransformPoint(wb.min + Vector3.Scale(wb.size, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1)));
                    if (!any) { box = new Bounds(p, Vector3.zero); any = true; } else box.Encapsulate(p);
                }
            }
        }

        // ---------------------------------------------------------------- suits

        IEnumerator SuitSweep()
        {
            var all = new List<TidyItem>(FindObjectsByType<TidyItem>());
            int k = 0;
            foreach (PlacementSlot slot in new List<PlacementSlot>(PlacementSlot.All))
            {
                if (slot.IsFilled || !slot.AcceptedItem) continue;
                TidyItem item = all.Find(it => it && it.CanBeGrabbed && it.Definition == slot.AcceptedItem);
                if (!item) { summary.AppendLine($"suit: no item for {slot.AcceptedItem.itemId}"); continue; }
                Status = $"B suit {++k}";
                interactor.DropAll();
                interactor.AddToPile(item);
                yield return Frames(2);
                // In front of its capsule (closest / 1.2 / 1.6 / 2 / 2.5 m, straight and 30 degrees to each side), looking at the
                // piece's spot: real frames (PlacementSlot.InSight caches per frame, so one view per frame).
                Vector3 c = slot.Center;
                var own = OwnerField?.GetValue(slot) as Transform;
                Vector3 front = own ? -own.forward : -slot.transform.forward;
                front.y = 0f;
                front.Normalize();
                float floorY = own ? own.position.y : c.y - 1.3f;
                int views = 0, good = 0;
                Vector3 lastFoot = default; float lastYaw = 0f, lastPitch = 0f;
                foreach (float d in new[] { -1f, 1.2f, 1.6f, 2f, 2.5f })
                    foreach (float a in Angles)
                    {
                        Vector3 n = Quaternion.Euler(0f, a, 0f) * front;
                        Vector3 foot = default;
                        bool ok0 = false;
                        float used = d;
                        if (d >= 0f) ok0 = Standable(c + n * d, floorY, out foot);
                        else for (float t = 0.4f; t < 2.5f && !ok0; t += 0.04f) { ok0 = Standable(c + n * t, floorY, out foot); used = t; }
                        if (!ok0) { Count("B suit view skipped (no floor)", true); continue; }
                        player.Teleport(foot, 0f, 0f);
                        Physics.SyncTransforms();
                        if (!SeenSuit(cam.position, c, own)) { Count("B suit view skipped (blocked)", true); continue; }
                        Vector3 dir = c - cam.position;
                        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
                        player.Teleport(foot, yaw, pitch);
                        yield return Frames(3);
                        views++;
                        TidySpot s = interactor.PendingSpot;
                        bool ok = s && s.Slot == slot;
                        bool promptOk = hud.PromptShown.Contains("PUT IN PLACE");
                        string dn = d < 0f ? $"closest({used:F2})" : $"{d:0.#}m";
                        Count($"B suit real spot {(d < 0f ? "closest" : dn)}", ok);
                        Count("B suit real prompt", promptOk);
                        if (!ok) Fail("B", "suit", item, "suit_spot", $"{dn}/{a:F0}", s ? "other" : "none");
                        if (!promptOk) Fail("B", "suit", item, "suit_prompt", $"{dn}/{a:F0}", hud.PromptShown.Replace(',', ' '));
                        if (ok) { good++; lastFoot = foot; lastYaw = yaw; lastPitch = pitch; }
                    }
                Count("B suit has a view", views > 0);
                if (views == 0) { Fail("B", "suit", item, "suit_noview", "", ""); continue; }
                if (good == 0) continue;
                player.Teleport(lastFoot, lastYaw, lastPitch);
                yield return Frames(3);
                if (interactor.PendingSpot) interactor.Release();
                Count("B suit click places", item.IsPlaced);
                if (!item.IsPlaced) Fail("B", "suit", item, "suit_click", "", "");
            }
        }

        static readonly System.Reflection.FieldInfo OwnerField =
            typeof(PlacementSlot).GetField("owner", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        bool SeenSuit(Vector3 eye, Vector3 target, Transform own)
        {
            Vector3 to = target - eye;
            float dist = to.magnitude;
            int n = Physics.RaycastNonAlloc(eye, to / dist, seenHits, dist - 0.03f, StaticMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider col = seenHits[i].collider;
                if (col is CharacterController || (own && col.transform.IsChildOf(own)) || col.transform.IsChildOf(player.transform)) continue;
                return false;
            }
            return true;
        }
    }
}
#endif
