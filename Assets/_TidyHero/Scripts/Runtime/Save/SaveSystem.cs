using System;
using System.Collections;
using System.Diagnostics;
using System.Threading.Tasks;
using TidyHero.Intro;
using TidyHero.Player;
using TidyHero.Tidy;
using TidyHero.UI;
using TidyHero.Upgrades;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

namespace TidyHero.Save
{
    /// <summary>
    /// Autosaves the active slot (<see cref="SaveSlots"/>) and resumes a loaded shift. Created by
    /// <see cref="GameMenus"/> in its Awake (before any Start).
    /// Triggers: an item placed (throttled to one save per <see cref="AutosaveInterval"/>, never in the frame of
    /// the placement), entering/leaving a room, opening the pause menu, quitting (to title / game / app),
    /// focus loss, a finished shift, upgrade purchases. Data is gathered on the main thread (small copies),
    /// serialized and written on a worker thread; a comic "SAVING…" sticker shows meanwhile.
    /// The static events are hooks for platform code (Steam achievements, rich presence, cloud).
    /// </summary>
    [DefaultExecutionOrder(-35)]
    public class SaveSystem : MonoBehaviour
    {
        public const float AutosaveInterval = 20f;
        const float RoomSaveInterval = 5f, FocusSaveInterval = 5f;

        public static SaveSystem Instance { get; private set; }

        // ---------------- Hooks (Steam package) ----------------
        /// <summary>A slot was written (slot number). Main thread.</summary>
        public static event Action<int> SlotSaved;
        /// <summary>The floor is tidy: shift time in seconds.</summary>
        public static event Action<float> ShiftFinished;
        /// <summary>The player walked into a room (room id: reception, hall, armory, training, lab…).</summary>
        public static event Action<string> RoomEntered;
        /// <summary>An item snapped into place: its definition, whether that completed its fixture / its room.</summary>
        public static event Action<TidyItemDefinition, bool, bool> ItemPlaced;
        /// <summary>A display fixture is full: family id, hero.</summary>
        public static event Action<string, HeroId> FixtureCompleted;
        /// <summary>Every spot on the floor is filled.</summary>
        public static event Action AllTidied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            SlotSaved = null; ShiftFinished = null; RoomEntered = null; ItemPlaced = null; FixtureCompleted = null; AllTidied = null;
        }

        // ---------------- Measurements (tests / report) ----------------
        public double LastCaptureMs { get; private set; }
        public double LastWriteMs { get; private set; }
        public int LastBytes { get; private set; }
        public int SaveCount { get; private set; }
        public string LastReason { get; private set; }
        public bool IsWriting => task != null;
        /// <summary>Saves whose files could not be written (disk full, locked, ...); each is retried later.</summary>
        public int FailedSaves { get; private set; }
        /// <summary>Saves that failed while gathering the state (main thread).</summary>
        public int CaptureFailures { get; private set; }
        public string LastError { get; private set; }
        /// <summary>This scene continues a saved shift.</summary>
        public bool Resumed { get; private set; }

        FirstPersonController player;
        PlayerInteractor interactor;
        ElevatorIntroSequence intro;
        HudController hud;
        TidyProgressTracker tracker;
        RunSession run;
        MessGenerator mess;
        ItemCatalog catalog;

        ShiftState resume;
        bool shiftDone;
        bool floorDiscarded;         // NEW SHIFT was confirmed: this scene's finished floor is never written again
        System.Collections.Generic.List<(string id, DisplayFixture fixture)> fixtureIds;
        System.Collections.Generic.List<(string id, PlacementSlot slot)> slotIds;
        SlotMeta meta;               // the active slot's meta, kept current
        int metaSlot = -1;
        double sessionPlay;          // seconds played since the meta was read

        bool dirty, immediate;
        float lastSaveTime = -999f;
        int lastPlacedFrame = -1;
        float nextRoomCheck;
        string room;
        bool roomKnown;

        // Background write
        Task task;
        Job running;
        bool manualFeedback;

        class Job
        {
            public int slot;
            public SlotMeta meta;
            public ShiftState shift;
            public CollectionData collection;
            public ProgressData progress;
            public string reason;
            public bool sync, manual;
            public double captureMs, writeMs;
            public int bytes;
            public Exception error;
        }

        // Indicator
        RectTransform indicator;
        ComicShape indicatorIcon, indicatorChip;
        TextMeshProUGUI indicatorText;
        CanvasGroup indicatorGroup;
        float indicatorUntil;

        /// <summary>Wires the save system (called by GameMenus.Awake, before any Start).</summary>
        public void Init(FirstPersonController p, PlayerInteractor i, ElevatorIntroSequence elevator, HudController h)
        {
            Instance = this;
            player = p;
            interactor = i;
            intro = elevator;
            hud = h;
            tracker = FindAnyObjectByType<TidyProgressTracker>();
            run = FindAnyObjectByType<RunSession>();
            mess = FindAnyObjectByType<MessGenerator>();
            catalog = mess ? mess.Catalog : null;

            SaveSlots.Boot(catalog);
            ReadActiveMeta();

            resume = SaveSlots.PendingShift;
            SaveSlots.PendingShift = null;
            if (resume != null)
            {
                Resumed = true;
                if (intro) intro.SkipRide = true;
                if (resume.finished)
                {
                    // Silent: no AllCompleted, so no celebration, credits, collection or shift count. Checked in WelcomeBack.
                    shiftDone = true;
                    if (run) run.ResumeFinished(resume.elapsed);
                }
                else if (run) run.ResumeFrom(resume.elapsed);
            }
            if (tracker)
            {
                tracker.ItemPlaced += OnItemPlaced;
                tracker.FixtureCompleted += OnFixtureCompleted;
                tracker.AllCompleted += OnAllCompleted;
            }
            BuildIndicator();
        }

        void OnDestroy()
        {
            if (tracker)
            {
                tracker.ItemPlaced -= OnItemPlaced;
                tracker.FixtureCompleted -= OnFixtureCompleted;
                tracker.AllCompleted -= OnAllCompleted;
            }
            WaitForWrite();
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            StartCoroutine(PrebuildSpotIds());
            if (resume == null) return;
            if (player)
            {
                // A damaged or hand-edited shift file must never drop the player into the void (NaN, outside the floor).
                Vector3 p = resume.playerPosition;
                bool ok = float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z) && float.IsFinite(resume.playerYaw) && float.IsFinite(resume.playerPitch)
                          && Mathf.Abs(p.x) < 45f && p.y > -1f && p.y < 4f && p.z > -20f && p.z < 45f;
                if (ok) player.Teleport(p, resume.playerYaw, Mathf.Clamp(resume.playerPitch, -89f, 89f));
                else Debug.LogWarning($"[TidyHero] Save: saved player pose {p} is invalid; starting at the elevator");
            }
            StartCoroutine(WelcomeBack());
        }

        /// <summary>
        /// Perf: the spot ids (sorting + string ids) are built while the scene loads, not in the first autosave's frame,
        /// which lands just as the player gets control (with Freckles' spawn and the floor navmesh bake).
        /// </summary>
        IEnumerator PrebuildSpotIds()
        {
            yield return null; // fixtures and slots register in their Awake/Start
            yield return null;
            if (fixtureIds == null || fixtureIds.Count != DisplayFixture.All.Count) fixtureIds = SpotIds.Fixtures();
            if (slotIds == null || slotIds.Count != PlacementSlot.All.Count) slotIds = SpotIds.Slots();
        }

        IEnumerator WelcomeBack()
        {
            bool tidy = resume.finished;
            if (tidy)
            {
                yield return null; // every fixture has registered with its room
                if (tracker && !tracker.IsAllComplete)
                {
                    // The game changed since the save (a fixture or item is gone or new): carry on as a normal shift.
                    Debug.LogWarning($"[TidyHero] Save: finished floor restored only {tracker.FilledSlots}/{tracker.TotalSlots}; continuing it as an open shift");
                    tidy = false;
                    shiftDone = false;
                    if (run) run.ReopenShift(resume.elapsed);
                }
            }
            yield return new WaitForSeconds(0.9f);
            if (hud) hud.Toast(tidy ? "Welcome back! Your floor is still spotless." : "Welcome back!", 3f, HudController.MessageStyle.Caption);
        }

        /// <summary>This scene shows a finished floor that is still kept (the pause menu then offers NEW SHIFT).</summary>
        public bool FloorFinished => shiftDone && !floorDiscarded;

        /// <summary>
        /// The player confirmed a new shift: saves the profile (collection, credits, upgrades), then forgets the
        /// floor arrangement of the active slot.
        /// </summary>
        public void DiscardFloor()
        {
            if (!EnsureSlot()) return;
            SaveBlocking("before new shift");
            SaveSlots.ClearFloor(SaveSlots.ActiveSlot);
            floorDiscarded = shiftDone;
            metaSlot = -1;
            ReadActiveMeta();
        }

        void ReadActiveMeta()
        {
            int slot = SaveSlots.ActiveSlot;
            if (slot == metaSlot && meta != null) return;
            metaSlot = slot;
            meta = slot > 0 ? SaveSlots.ReadMeta(slot) : null;
            if (slot > 0 && meta == null)
                meta = new SlotMeta { slot = slot, createdUtc = SlotMeta.Now(), lastPlayedUtc = SlotMeta.Now() };
            sessionPlay = 0;
        }

        // ---------------- Tracker events ----------------

        void OnItemPlaced(RoomZone r, TidySpot spot, TidyItem item)
        {
            lastPlacedFrame = Time.frameCount;
            dirty = true;
            if (item && item.Definition)
                ItemPlaced?.Invoke(item.Definition, spot.Fixture && spot.Fixture.IsComplete, r && r.IsComplete);
        }

        void OnFixtureCompleted(RoomZone r, DisplayFixture f)
        {
            lastPlacedFrame = Time.frameCount;
            FixtureCompleted?.Invoke(f.Family, f.Owner);
        }

        void OnAllCompleted()
        {
            if (shiftDone) return;
            shiftDone = true;
            dirty = immediate = true;
            lastPlacedFrame = Time.frameCount;
            ShiftFinished?.Invoke(run ? run.Elapsed : 0f);
            AllTidied?.Invoke();
        }

        // ---------------- Loop ----------------

        bool InGameplay => !(GameMenus.Instance && GameMenus.Instance.Current == GameMenus.Menu.Title);
        bool ShiftLive => run && run.Started && !run.Finished && !shiftDone;

        /// <summary>Duration of the last frame that started a save, and the running average frame (ms).</summary>
        public float LastSaveFrameMs { get; private set; }
        public float AverageFrameMs { get; private set; }
        bool measureFrame;

        void Update()
        {
            float dt = Time.unscaledDeltaTime * 1000f;
            if (measureFrame) { LastSaveFrameMs = dt; measureFrame = false; }
            else AverageFrameMs = AverageFrameMs <= 0f ? dt : Mathf.Lerp(AverageFrameMs, dt, 0.05f);
            if (InGameplay && Time.timeScale > 0f) sessionPlay += Time.unscaledDeltaTime;
            TrackRoom();
            UpdateIndicator();
        }

        void LateUpdate()
        {
            if (SaveSlots.TakeRequest(out bool imm)) { dirty = true; immediate |= imm; }
            if (task != null)
            {
                if (!task.IsCompleted) return;
                Complete();
            }
            if (!dirty || Time.frameCount == lastPlacedFrame) return;
            if (!immediate && Time.unscaledTime - lastSaveTime < AutosaveInterval) return;
            Save(manualFeedback ? "manual" : "autosave");
        }

        RoomZone trackedZone;

        void TrackRoom()
        {
            if (!tracker || !player || Time.unscaledTime < nextRoomCheck) return;
            nextRoomCheck = Time.unscaledTime + 0.25f;
            // Same doorway hysteresis as the room card: standing in a doorway never fires RoomEntered back and forth.
            RoomZone z = tracker.PlayerRoom(player.transform.position, trackedZone);
            trackedZone = z;
            string id = z ? z.RoomId : null;
            if (roomKnown && id == room) return;
            bool first = !roomKnown;
            roomKnown = true;
            room = id;
            if (meta != null && id != null) { meta.room = id; meta.roomName = z.DisplayName; }
            if (id != null && ShiftLive) RoomEntered?.Invoke(id);
            if (first || !ShiftLive) return;
            dirty = true;
            if (Time.unscaledTime - lastSaveTime >= RoomSaveInterval) immediate = true;
        }

        // ---------------- Saving ----------------

        /// <summary>Starts a save now (background write). False when there is nothing to save to.</summary>
        public bool Save(string reason, bool sync = false)
        {
            if (!EnsureSlot()) { dirty = immediate = false; return false; }
            if (task != null)
            {
                if (!sync && !task.IsCompleted) { dirty = immediate = true; return true; } // right after the running write
                WaitForWrite();
            }
            Job job;
            try { job = Capture(reason); }
            catch (Exception e)
            {
                // Never retried every frame (LateUpdate): the next try waits for the normal autosave interval.
                CaptureFailures++;
                LastError = e.Message;
                lastSaveTime = Time.unscaledTime;
                dirty = true;
                immediate = false;
                Debug.LogWarning($"[TidyHero] Save: capturing the game state failed ({reason}): {e}");
                if (manualFeedback && hud) hud.Toast("Could not save the game!", 2.5f, HudController.MessageStyle.Caption);
                manualFeedback = false;
                return false;
            }
            job.manual = manualFeedback;
            manualFeedback = false;
            measureFrame = !sync;
            dirty = immediate = false;
            lastSaveTime = Time.unscaledTime;
            if (sync)
            {
                job.sync = true;
                Write(job);
                running = job;
                Complete();
            }
            else
            {
                running = job;
                task = Task.Run(() => Write(job));
                ShowIndicator(false);
            }
            return true;
        }

        /// <summary>Manual save (pause menu): shows "GAME SAVED!" when done.</summary>
        public bool SaveManual()
        {
            manualFeedback = true; // claimed by the save job that runs next (now, or right after a running write)
            bool ok = Save("manual");
            if (ok) ShowIndicator(false);
            else manualFeedback = false;
            return ok;
        }

        /// <summary>Saves and waits for the file (quitting).</summary>
        public void SaveBlocking(string reason) => Save(reason, sync: true);

        /// <summary>Marks the active slot as played now (picked from the menu) without waiting for a full save.</summary>
        public void TouchActive()
        {
            ReadActiveMeta();
            if (meta == null) return;
            meta.lastPlayedUtc = SlotMeta.Now();
            SaveSlots.WriteJson(SaveSlots.PathOf(metaSlot, SaveSlots.MetaFile), meta);
        }

        /// <summary>The active slot changed (menus): forget the old meta.</summary>
        public void ActiveSlotChanged()
        {
            WaitForWrite();
            metaSlot = -1;
            ReadActiveMeta();
        }

        bool EnsureSlot()
        {
            if (SaveSlots.ActiveSlot > 0) { ReadActiveMeta(); return meta != null; }
            // Started without choosing a slot (Editor shortcut): adopt the first free one, never overwrite a used one.
            int free = SaveSlots.FirstEmptySlot();
            if (free < 0)
            {
                Debug.LogWarning("[TidyHero] Save: no active slot and no free slot; not saving");
                return false;
            }
            SaveSlots.AdoptActive(free);
            ReadActiveMeta();
            Debug.Log($"[TidyHero] Save: no slot chosen, using free slot {free}");
            return meta != null;
        }

        Job Capture(string reason)
        {
            var watch = Stopwatch.StartNew();
            var job = new Job { slot = SaveSlots.ActiveSlot, reason = reason };
            job.collection = CollectionStore.Snapshot();
            job.progress = HeroProgress.Snapshot();

            if (ShiftLive)
            {
                job.shift = CaptureShift();
                meta.shiftInProgress = true;
                meta.floorFinished = false;
                meta.placed = job.shift.PlacedCount; // includes items still snapping in, like the shift file
                meta.total = tracker ? tracker.TotalSlots : 0;
            }
            else if (FloorFinished)
            {
                // The finished floor stays in the slot until the player explicitly starts a new shift.
                job.shift = CaptureShift();
                job.shift.finished = true;
                meta.shiftInProgress = false;
                meta.floorFinished = true;
                meta.placed = job.shift.PlacedCount;
                meta.total = tracker ? tracker.TotalSlots : 0;
            }
            meta.version = SaveSlots.FormatVersion;
            meta.slot = job.slot;
            meta.lastPlayedUtc = SlotMeta.Now();
            meta.playSeconds += sessionPlay;
            sessionPlay = 0;
            meta.gameVersion = Application.version;
            meta.collection = CollectionStore.CountIn(catalog);
            meta.collectionTotal = catalog ? catalog.Count : 0;
            meta.credits = job.progress.credits;
            meta.shiftsCompleted = job.collection.runsCompleted;
            job.meta = meta.Clone();
            job.captureMs = watch.Elapsed.TotalMilliseconds;
            return job;
        }

        ShiftState CaptureShift()
        {
            var s = new ShiftState
            {
                seed = mess ? mess.Seed : 0,
                elapsed = run ? run.Elapsed : 0f,
                room = room,
            };
            if (player)
            {
                s.playerPosition = player.transform.position;
                s.playerYaw = player.Yaw;
                s.playerPitch = player.Pitch;
            }
            // The spot ids are built once per scene (sorting + string ids); rebuilt only if fixtures/slots come or go.
            if (fixtureIds == null || fixtureIds.Count != DisplayFixture.All.Count) fixtureIds = SpotIds.Fixtures();
            if (slotIds == null || slotIds.Count != PlacementSlot.All.Count) slotIds = SpotIds.Slots();
            // Only placed items: carried ones (and the heap) are re-generated from the seed on load.
            foreach (var (id, f) in fixtureIds)
            {
                if (!f) continue;
                string[] items = null;
                for (int i = 0; i < f.SlotCount; i++)
                {
                    TidyItem o = f.OccupantAt(i);
                    if (!o || !o.IsPlaced || !o.Definition) continue;
                    if (items == null)
                    {
                        items = new string[f.SlotCount];
                        for (int k = 0; k < items.Length; k++) items[k] = "";
                    }
                    items[i] = o.Definition.itemId;
                }
                if (items != null) s.fixtures.Add(new FixtureState { id = id, items = items });
            }
            foreach (var (id, slot) in slotIds)
                if (slot && slot.IsFilled && slot.Occupant && slot.Occupant.Definition)
                    s.slots.Add(new SlotState { id = id, item = slot.Occupant.Definition.itemId });
            return s;
        }

        /// <summary>Worker thread: serialize and write. Meta last, so it never claims more than the other files hold.</summary>
        static void Write(Job job)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                int bytes = 0;
                byte[] b;
                if (job.shift != null)
                {
                    b = SaveSlots.ToBytes(job.shift);
                    SaveStorage.Write(SaveSlots.PathOf(job.slot, SaveSlots.ShiftFile), b);
                    bytes += b.Length;
                }
                b = SaveSlots.ToBytes(job.collection);
                SaveStorage.Write(SaveSlots.PathOf(job.slot, SaveSlots.CollectionFile), b);
                bytes += b.Length;
                b = SaveSlots.ToBytes(job.progress);
                SaveStorage.Write(SaveSlots.PathOf(job.slot, SaveSlots.ProgressFile), b);
                bytes += b.Length;
                b = SaveSlots.ToBytes(job.meta);
                SaveStorage.Write(SaveSlots.PathOf(job.slot, SaveSlots.MetaFile), b);
                bytes += b.Length;
                job.bytes = bytes;
            }
            catch (Exception e) { job.error = e; }
            job.writeMs = watch.Elapsed.TotalMilliseconds;
        }

        void WaitForWrite()
        {
            if (task == null) return;
            try
            {
                // A hung disk must not freeze the game forever (quit, scene change): give up waiting after 10 s.
                if (!task.Wait(10000))
                {
                    Debug.LogWarning("[TidyHero] Save: the background write is still running after 10 s; not waiting any longer");
                    return;
                }
            }
            catch (Exception) { /* reported by Complete */ }
            Complete();
        }

        /// <summary>Main thread, after the write finished.</summary>
        void Complete()
        {
            task = null;
            Job job = running;
            running = null;
            if (job == null) return;
            if (job.error != null)
            {
                FailedSaves++;
                LastError = job.error.Message;
                Debug.LogWarning($"[TidyHero] Save: writing slot {job.slot} failed ({job.reason}): {job.error.Message}; the previous save files are kept, retrying later");
                dirty = true; // try again at the next opportunity
                if (job.manual && hud) hud.Toast("Could not save the game!", 2.5f, HudController.MessageStyle.Caption);
                return;
            }
            SaveCount++;
            LastCaptureMs = job.captureMs;
            LastWriteMs = job.writeMs;
            LastBytes = job.bytes;
            LastReason = job.reason;
            string where = job.sync ? "blocking (quit)" : $"in the background; save frame {LastSaveFrameMs:F1} ms (average frame {AverageFrameMs:F1} ms)";
            Debug.Log($"[TidyHero] Save: slot {job.slot} saved ({job.reason}{(job.shift != null ? $", {(job.shift.finished ? "finished floor" : "shift")} {job.meta.placed}/{job.meta.total}" : "")}): " +
                      $"capture {job.captureMs:F2} ms on the main thread, write {job.writeMs:F1} ms {where}, {job.bytes / 1024f:F1} KB");
            if (job.manual)
            {
                ShowIndicator(true);
                if (hud) hud.Toast("Game saved", 2f, HudController.MessageStyle.Caption);
            }
            SlotSaved?.Invoke(job.slot);
        }

        // ---------------- Application events ----------------

        void OnApplicationQuit()
        {
            WaitForWrite(); // a background write still running must finish before the process ends (it is not a foreground thread)
            if (!dirty && Time.unscaledTime - lastSaveTime < 1f) return; // QUIT GAME just saved
            if (ShiftLive || dirty || FloorFinished || CollectionStore.Dirty || HeroProgress.Dirty) SaveBlocking("quit");
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus && ShiftLive && Time.unscaledTime - lastSaveTime >= FocusSaveInterval) Save("focus lost");
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && ShiftLive) SaveBlocking("app paused");
        }

        // ---------------- Indicator ----------------

        void BuildIndicator()
        {
            RectTransform canvas = UiKit.Canvas("Save Canvas", transform, 70);
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            if (raycaster) raycaster.enabled = false;
            // Bottom-right, just above the HUD's [ESC] MENU chip (the bottom-left holds the upgrade/collection chips).
            // HUD-sized (Hud.ChipScale), bottom-right above the [ESC] MENU chip.
            const float k = Hud.ChipScale;
            float y = Hud.Margin + Mathf.Round(ComicKit.HudChipHeight) + Hud.Gap - 6f;
            indicator = ComicKit.Rect("SaveIndicator", canvas, new Vector2(1f, 0f), new Vector2(-Hud.Margin + 6f, y), new Vector2(330f * k, 76f * k), new Vector2(1f, 0f));
            indicatorGroup = indicator.gameObject.AddComponent<CanvasGroup>();
            indicatorGroup.blocksRaycasts = false;
            indicatorIcon = ComicKit.Shape("Icon", indicator, new Vector2(1f, 0.5f), new Vector2(-38f * k, 0f), new Vector2(70f, 70f) * k, ComicTheme.Yellow,
                                           ComicShapeKind.Burst, 3f, Hud.DropThin);
            indicatorIcon.SetBurst(10, 0.66f, 5, 0.12f);
            // A little floppy disk on the burst: body, label, shutter.
            ComicShape disk = ComicKit.Shape("Disk", indicatorIcon.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f) * k, ComicTheme.Blue,
                                             ComicShapeKind.RoundRect, 2.5f, Vector2.zero);
            disk.Corner = 3f;
            ComicShape label = ComicKit.Shape("Label", disk.transform, new Vector2(0.5f, 0f), new Vector2(0f, 9f * k), new Vector2(18f, 11f) * k, ComicTheme.White,
                                              ComicShapeKind.RoundRect, 0f, Vector2.zero);
            label.Corner = 1f;
            ComicShape shutter = ComicKit.Shape("Shutter", disk.transform, new Vector2(0.5f, 1f), new Vector2(1f, -7f) * k, new Vector2(12f, 8f) * k, ComicTheme.Grey,
                                                ComicShapeKind.RoundRect, 0f, Vector2.zero);
            shutter.Corner = 1f;
            // The words on a white sticker chip (like the HUD's key chips), tucked under the burst's left edge.
            (indicatorChip, indicatorText) = ComicKit.HudChip("Chip", indicator, new Vector2(1f, 0.5f), new Vector2(-62f * k, -2f), new Vector2(1f, 0.5f));
            indicatorText.fontSize = Mathf.Round(30f * k);
            ComicKit.SetChip(indicatorChip, indicatorText, "SAVING…");
            indicatorIcon.transform.SetAsLastSibling(); // burst on top of the chip
            // Stays built and active; hidden by switching its canvas off (no re-activation or text rebuild per save).
            indicatorCanvas = canvas.GetComponent<Canvas>();
            indicatorCanvas.enabled = false;
        }

        Canvas indicatorCanvas;
        bool indicatorSaved;

        void ShowIndicator(bool saved)
        {
            if (!indicator) return;
            if (saved != indicatorSaved)
            {
                indicatorSaved = saved;
                ComicKit.SetChip(indicatorChip, indicatorText, saved ? "GAME SAVED!" : "SAVING…");
                indicatorIcon.Fill = saved ? ComicTheme.Green : ComicTheme.Yellow;
            }
            indicatorUntil = Time.unscaledTime + (saved ? 2.2f : 0.9f);
            if (!indicatorCanvas.enabled)
            {
                indicatorCanvas.enabled = true;
                indicatorGroup.alpha = 1f;
                StartCoroutine(UiAnim.PopIn(indicator, null, 0.18f, 0.6f));
            }
        }

        void UpdateIndicator()
        {
            if (!indicator || !indicatorCanvas.enabled) return;
            indicatorIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 160f);
            if (task != null || manualFeedback) { indicatorUntil = Mathf.Max(indicatorUntil, Time.unscaledTime + 0.3f); return; }
            float left = indicatorUntil - Time.unscaledTime;
            indicatorGroup.alpha = Mathf.Clamp01(left / 0.25f);
            if (left <= 0f) indicatorCanvas.enabled = false;
        }

        /// <summary>Tests/screenshots: shows the sticker for a moment.</summary>
        public void DebugShowIndicator(bool saved, float seconds)
        {
            ShowIndicator(saved);
            indicatorUntil = Time.unscaledTime + seconds;
        }
    }
}
