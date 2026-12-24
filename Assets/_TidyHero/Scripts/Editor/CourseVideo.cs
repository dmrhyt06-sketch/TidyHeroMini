using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TidyHero.Player;
using TidyHero.Tidy;
using TidyHero.World;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Course deliverable: records the 2-3 minute gameplay video headless (batch mode, no window), with the game's own
    /// audio. An autopilot plays a short shift: the elevator ride, the hall, a toss, tidying into the Armory, the three
    /// outside events voiced by our own Foley (hero knocking on the glass, flyby, sky duel), the shop and the finish.
    /// Frames come from the main camera (UI drawn by an overlay camera), audio from <see cref="AudioRenderer"/> at a fixed
    /// 30 fps capture rate, so picture and sound stay in sync however slow the machine renders.
    /// Unity -batchmode -projectPath . -executeMethod TidyHero.EditorTools.CourseVideo.Record -logFile log.txt
    /// (TIDYHERO_SAVE_ROOT must point at a temp folder; COURSE_VIDEO_OUT = output .mp4, COURSE_VIDEO_PROBE=1 = 4 s test).
    /// Log lines start with "[Course Video]".
    /// </summary>
    public static class CourseVideo
    {
        const int Fps = 30, W = 1920, H = 1080;
        // Script steps run from EditorApplication.update, where Time.deltaTime is the editor's: use the capture rate instead.
        const float Dt = 1f / Fps;
        static float Now => Time.frameCount * Dt;
        static MediaEncoder encoder;
        static RenderTexture rt, big;
        static int ss = 1;
        static Texture2D frame;
        static Camera cam, uiCam;
        static FirstPersonController fpc;
        static PlayerInteractor hands;
        static WorldEventDirector director;
        static IEnumerator script;
        static bool recording, probe;
        static int lastFrame = -1, frames, audioSamples, channels;
        static double t0;
        static float audioPeak;
        static string outPath;
        static string stillsDir;
        static int converted;
        static int lastClipLog = -100;
        static readonly List<string> stills = new();

        public static void Record()
        {
            if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("TIDYHERO_SAVE_ROOT")))
            {
                Debug.LogError("[Course Video] TIDYHERO_SAVE_ROOT not set, refusing to touch the real saves");
                EditorApplication.Exit(1);
                return;
            }
            probe = System.Environment.GetEnvironmentVariable("COURSE_VIDEO_PROBE") == "1";
            stillsDir = System.Environment.GetEnvironmentVariable("COURSE_VIDEO_STILLS");
            if (!string.IsNullOrEmpty(stillsDir)) System.IO.Directory.CreateDirectory(stillsDir); else stillsDir = null;
            outPath = System.Environment.GetEnvironmentVariable("COURSE_VIDEO_OUT");
            if (string.IsNullOrEmpty(outPath)) outPath = System.IO.Path.GetFullPath("Video/TidyHeroMini_Gameplay.mp4");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(outPath));
            EditorSceneManager.OpenScene("Assets/_TidyHero/Scenes/Main.unity");
            t0 = EditorApplication.timeSinceStartup;
            script = Main();
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        static void Log(string s) => Debug.Log($"[Course Video] {s} (frame {frames}, {frames / (float)Fps:F1} s video, {EditorApplication.timeSinceStartup - t0:F0} s real)");

        static void Finish(bool ok, string why)
        {
            EditorApplication.update -= Tick;
            RenderPipelineManager.endContextRendering -= OnRendered;
            if (recording)
            {
                recording = false;
                AudioRenderer.Stop();
                encoder?.Dispose();
                encoder = null;
            }
            FirstPersonController.Pilot = false;
            Time.captureFramerate = 0;
            Log($"{(ok ? "DONE" : "FAIL")}: {why}; {frames} frames, {audioSamples / (float)Mathf.Max(1, AudioSettings.outputSampleRate):F1} s audio, peak {audioPeak:F2} -> {outPath}");
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static readonly Stack<IEnumerator> stack = new();

        /// <summary>One frame of the script; a yielded IEnumerator runs nested (like a Unity coroutine).</summary>
        static bool Step()
        {
            if (stack.Count == 0) stack.Push(script);
            while (stack.Count > 0)
            {
                IEnumerator top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator inner) { stack.Push(inner); continue; }
                return true;
            }
            return false;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup - t0 > 3000) { Finish(false, "timeout"); return; }
            if (!EditorApplication.isPlaying) return;
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            if (recording && frames % 30 == 0) ConvertCanvases();
            bool more;
            try { more = Step(); }
            catch (System.Exception e) { Debug.LogException(e); Finish(false, "script threw " + e.GetType().Name); return; }
            if (!more) Finish(true, "script finished");
        }

        // =====================================================================
        // Capture
        // =====================================================================

        static void StartRecording()
        {
            cam = Camera.main;
            // Supersampling (COURSE_VIDEO_SS=2): the camera renders at 2x and each video pixel is the average of 2x2 (bilinear
            // blit at exactly half size): no stair-stepping or shimmer on thin racks, text and ink lines.
            int.TryParse(System.Environment.GetEnvironmentVariable("COURSE_VIDEO_SS"), out ss);
            ss = Mathf.Clamp(ss, 1, 2);
            rt = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32) { name = "CourseVideo" };
            rt.Create();
            big = new RenderTexture(W * ss, H * ss, 24, RenderTextureFormat.ARGB32) { name = "CourseVideo SS", filterMode = FilterMode.Bilinear };
            big.Create();
            cam.targetTexture = big;
            uiCam = cam; // HUD canvases are drawn by the main camera just past its near plane (in front of held items)
            frame = new Texture2D(W, H, TextureFormat.RGBA32, false);
            ConvertCanvases();

            int rate = AudioSettings.outputSampleRate;
            channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            float.TryParse(System.Environment.GetEnvironmentVariable("COURSE_VIDEO_MBPS"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float mbps);
            if (mbps <= 0f) mbps = 5f;
            var v = new VideoTrackEncoderAttributes(new H264EncoderAttributes { gopSize = 30, numConsecutiveBFrames = 2, profile = VideoEncodingProfile.H264High })
            {
                frameRate = new MediaRational(Fps), width = W, height = H, includeAlpha = false, targetBitRate = (uint)(mbps * 1000000f),
            };
            var a = new AudioTrackAttributes { sampleRate = new MediaRational(rate), channelCount = (ushort)channels, language = "en" };
            if (System.IO.File.Exists(outPath)) System.IO.File.Delete(outPath);
            encoder = new MediaEncoder(outPath, v, a);
            Time.captureFramerate = Fps;
            AudioRenderer.Start();
            RenderPipelineManager.endContextRendering += OnRendered;
            recording = true;
            Log($"supersampling x{ss}, H.264 High {mbps:F1} Mbit/s");
            Log($"recording {W}x{H} @ {Fps}, audio {rate} Hz x{channels}");
        }

        /// <summary>Overlay canvases don't draw into a render texture: draw them with the main camera instead.</summary>
        static void ConvertCanvases()
        {
            if (!uiCam) return;
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if ((uiCam.cullingMask & (1 << c.gameObject.layer)) == 0) SetLayer(c.transform, 0);
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = uiCam;
                c.planeDistance = uiCam.nearClipPlane + 0.012f;
                converted++;
                if (converted <= 40) Log($"canvas {c.name} order {c.sortingOrder} layer {c.gameObject.layer} active {c.gameObject.activeInHierarchy}");
            }
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        static void OnRendered(ScriptableRenderContext ctx, List<Camera> cams)
        {
            if (!recording || !cams.Contains(cam)) return;
            var prev = RenderTexture.active;
            Graphics.Blit(big, rt);
            RenderTexture.active = rt;
            frame.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
            frame.Apply(false);
            RenderTexture.active = prev;
            encoder.AddFrame(frame);
            int n = AudioRenderer.GetSampleCountForCaptureFrame();
            if (n > 0)
            {
                var buf = new NativeArray<float>(n * channels, Allocator.Temp);
                AudioRenderer.Render(buf);
                float fp = 0f;
                for (int i = 0; i < buf.Length; i++)
                {
                    float s = buf[i], m = Mathf.Abs(s);
                    if (m > fp) fp = m;
                    if (m > 0.85f) buf[i] = Mathf.Sign(s) * (0.85f + 0.15f * (float)System.Math.Tanh((m - 0.85f) / 0.15f)); // soft knee: no hard clipping in the file
                }
                if (fp > audioPeak) audioPeak = fp;
                if (fp > 0.97f && frames - lastClipLog > 15) { lastClipLog = frames; Log($"audio peak {fp:F2}"); }
                encoder.AddSamples(buf);
                buf.Dispose();
                audioSamples += n;
            }
            frames++;
            if (probe ? (frames == 30 || frames == 100) : stillsDir != null && frames % 300 == 150) SaveStill();
        }

        static void SaveStill()
        {
            string p = stillsDir != null ? System.IO.Path.Combine(stillsDir, $"still_{frames:D5}.png") : System.IO.Path.ChangeExtension(outPath, null) + $"_still_{frames}.png";
            System.IO.File.WriteAllBytes(p, frame.EncodeToPNG());
            stills.Add(p);
        }

        // =====================================================================
        // The shift (autopilot)
        // =====================================================================

        static IEnumerator Main()
        {
            while (!TidyHero.UI.GameMenus.Instance) yield return null;
            for (int i = 0; i < 30; i++) yield return null;
            bool loaded = false;
            UnityEngine.Events.UnityAction<UnityEngine.SceneManagement.Scene, UnityEngine.SceneManagement.LoadSceneMode> onLoad = (s, m) => loaded = true;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += onLoad;
            TidyHero.UI.GameMenus.Instance.NewGame(1);
            Log("new game");
            for (int i = 0; i < 600 && !loaded; i++) yield return null; // NewGame reloads the scene
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= onLoad;
            yield return null;
            StartRecording();
            var powers = (TidyHero.Upgrades.HeroPowers)null;
            while (!(powers = Object.FindAnyObjectByType<TidyHero.Upgrades.HeroPowers>()) || !powers.InGameplay) yield return null;
            fpc = Object.FindAnyObjectByType<FirstPersonController>();
            hands = Object.FindAnyObjectByType<PlayerInteractor>();
            director = Object.FindAnyObjectByType<WorldEventDirector>();
            if (director) director.SchedulerPaused = true; // only the events this script starts
            BakeFloor();
            FirstPersonController.Pilot = true;
            Log($"gameplay at {fpc.transform.position}, yaw {fpc.Yaw:F0}");
            if (probe) { Dump(); yield return Wait(1f); SaveStill(); yield return Wait(2f); yield break; }

            // 1) out of the lift into the hall (wood footsteps): grab something off the heap and toss it
            //    (pick-up SFX, own swish on the throw, own hit / crack on landing)
            yield return Wait(0.8f);
            TidyItem toss = PickHeapItem(null);
            if (toss) yield return TossItem(toss);

            // 2) the first item into the Armory (stone footsteps, place chord + own rack clang)
            TidyItem first = PickHeapItem(ArmoryDoor());
            if (first) yield return Carry(first);

            // 3) to the Armory's window over the city
            Vector3 glass, outward;
            Vector3 stand = WindowStand(out glass, out outward);
            yield return WalkTo(stand, false);
            Vector3 view = glass + Vector3.up * 1.4f + outward * 6f;
            yield return LookAt(view, 0.8f);

            // 4) a hero knocks on the glass (own hit takes), waves, swings away (own swish)
            int knocks = WorldEventDirector.KnocksOnGlass;
            director.Trigger(WorldEventDirector.EventKind.HeroWave);
            yield return Follow(14f, () => WorldEventDirector.WaverFigure ? WorldEventDirector.WaverFigure.transform.position + Vector3.up * 1.2f : (Vector3?)null, view);
            Log($"hero wave: {WorldEventDirector.KnocksOnGlass - knocks} knocks");

            // 5) heroes rush past (own swish whoosh)
            director.Trigger(WorldEventDirector.EventKind.Heroes);
            yield return Follow(8f, FlyingHero, view);

            // 6) the sky duel (own sword clash, hits, swings, bone crack): watch the first exchanges
            yield return LookAt(view, 0.5f);
            director.Trigger(WorldEventDirector.EventKind.Battle);
            yield return Follow(22f, Fighters, view);

            // 7) back to tidying while the duel goes on outside
            for (int i = 0; i < 4; i++)
            {
                TidyItem item = PickHeapItem(ArmoryDoor());
                if (!item) { Log("no heap item for the Armory"); break; }
                yield return Carry(item);
            }

            // 8) the shop (UI focus ticks, purchase)
            yield return Shop();

            // 9) finish: the rest of the Armory goes up (F10 path), rack + room fanfares, the end screen
            yield return LookAt(FixtureView(), 0.8f);
            var session = Object.FindAnyObjectByType<TidyHero.UI.RunSession>();
            if (session) session.DebugTidyEverything();
            Log("tidy everything");
            yield return Wait(12f);
            Log($"progress: {(Object.FindAnyObjectByType<TidyProgressTracker>() is var tr && tr ? tr.FilledSlots + "/" + tr.TotalSlots : "?")}");
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) { FirstPersonController.PilotMove = Vector2.zero; yield return null; }
        }

        // ---------------- moving and looking ----------------

        static Vector3 Eye => cam ? cam.transform.position : fpc.transform.position + Vector3.up * 1.65f;

        static void Angles(Vector3 target, out float yaw, out float pitch)
        {
            Vector3 d = target - Eye;
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitch = -Mathf.Asin(Mathf.Clamp(d.y / Mathf.Max(0.001f, d.magnitude), -1f, 1f)) * Mathf.Rad2Deg;
        }

        static IEnumerator LookAt(Vector3 target, float seconds)
        {
            float y0 = fpc.Yaw, p0 = fpc.Pitch;
            for (float t = 0f; t < seconds; t += Dt)
            {
                Angles(target, out float y1, out float p1);
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                fpc.SetLook(Mathf.LerpAngle(y0, y1, k), Mathf.Lerp(p0, p1, k));
                FirstPersonController.PilotMove = Vector2.zero;
                yield return null;
            }
            Angles(target, out float yy, out float pp);
            fpc.SetLook(yy, pp);
        }

        /// <summary>Keeps the view on a moving target (smoothed); falls back to <paramref name="rest"/> when there is none.</summary>
        static IEnumerator Follow(float seconds, System.Func<Vector3?> target, Vector3 rest, float clampDeg = 55f)
        {
            Vector3 aim = rest;
            Angles(rest, out float restYaw, out _);
            for (float t = 0f; t < seconds; t += Dt)
            {
                Vector3 want = target() ?? rest;
                aim = Vector3.Lerp(aim, want, 1f - Mathf.Exp(-2.5f * Dt));
                Angles(aim, out float y, out float p);
                y = restYaw + Mathf.Clamp(Mathf.DeltaAngle(restYaw, y), -clampDeg, clampDeg); // never turn from the window to a wall
                fpc.SetLook(Mathf.LerpAngle(fpc.Yaw, y, 1f - Mathf.Exp(-6f * Dt)), Mathf.Lerp(fpc.Pitch, Mathf.Clamp(p, -14f, 25f), 1f - Mathf.Exp(-6f * Dt)));
                FirstPersonController.PilotMove = Vector2.zero;
                yield return null;
            }
        }

        static IEnumerator WalkTo(Vector3 target, bool sprint)
        {
            var path = new NavMeshPath();
            Vector3 from = fpc.transform.position;
            if (NavMesh.SamplePosition(from, out var a, 2f, NavMesh.AllAreas)) from = a.position;
            if (NavMesh.SamplePosition(target, out var b, 2f, NavMesh.AllAreas)) target = b.position;
            Vector3[] corners = NavMesh.CalculatePath(from, target, NavMesh.AllAreas, path) && path.corners.Length > 1
                ? path.corners : new[] { from, target };
            FirstPersonController.PilotSprint = sprint;
            float started = Now;
            Vector3 lastPos = fpc.transform.position;
            float lastMove = Now, strafeUntil = -1f, strafeDir = 1f;
            for (int i = 1; i < corners.Length; i++)
            {
                Vector3 c = corners[i];
                bool last = i == corners.Length - 1;
                while (true)
                {
                    Vector3 p = fpc.transform.position;
                    Vector3 to = new Vector3(c.x - p.x, 0f, c.z - p.z);
                    if (to.magnitude < (last ? 0.35f : 0.6f)) break;
                    if (Now - started > 30f) { Log($"walk timeout near {p}"); i = corners.Length; break; }
                    float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    float yaw = Mathf.MoveTowardsAngle(fpc.Yaw, want, 220f * Dt);
                    fpc.SetLook(Mathf.LerpAngle(fpc.Yaw, yaw, 0.6f), Mathf.Lerp(fpc.Pitch, 6f, 1f - Mathf.Exp(-3f * Dt)));
                    if ((p - lastPos).sqrMagnitude > 0.04f) { lastPos = p; lastMove = Now; }
                    else if (Now - lastMove > 1.0f) { strafeUntil = Now + 0.5f; strafeDir = -strafeDir; lastMove = Now; } // snagged on a corner: side-step
                    float off = Mathf.Abs(Mathf.DeltaAngle(fpc.Yaw, want));
                    float speed = off > 60f ? 0.15f : off > 25f ? 0.6f : 1f;
                    if (last && to.magnitude < 1.2f) speed *= Mathf.Clamp(to.magnitude / 1.2f, 0.35f, 1f);
                    FirstPersonController.PilotMove = Now < strafeUntil ? new Vector2(strafeDir, 0.2f) : new Vector2(0f, speed);
                    yield return null;
                }
            }
            FirstPersonController.PilotMove = Vector2.zero;
            FirstPersonController.PilotSprint = false;
            for (int i = 0; i < 6; i++) yield return null; // settle
        }

        // ---------------- items ----------------

        static readonly MethodInfo PickUpMethod = typeof(PlayerInteractor).GetMethod("PickUp", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly HashSet<TidyItem> used = new();

        /// <summary>A heap item at the rim (reachable from the floor), going to the Armory; nearest to <paramref name="toward"/>.</summary>
        static TidyItem PickHeapItem(Vector3? toward)
        {
            TidyItem best = null;
            float bestScore = float.MaxValue;
            Vector3 me = fpc.transform.position;
            foreach (TidyItem it in Object.FindObjectsByType<TidyItem>(FindObjectsSortMode.None))
            {
                if (!it || it.IsPlaced || !it.Definition || used.Contains(it) || !it.gameObject.activeInHierarchy) continue;
                Bounds bb = it.VisualBounds();
                if (bb.center.y - me.y > 1.3f || bb.size.magnitude > 1.6f) continue;
                if (!NavMesh.SamplePosition(bb.center, out var hit, 2.5f, NavMesh.AllAreas)) continue;
                Vector2 flat = new(hit.position.x - bb.center.x, hit.position.z - bb.center.z);
                if (flat.magnitude > 1.4f) continue;
                TidySpot spot = TidySpot.TargetFor(it, toward ?? me);
                if (!spot || !spot.Fixture) continue;
                float score = Vector3.Distance(me, hit.position) + (toward.HasValue ? Vector3.Distance(hit.position, spot.Center) : 0f);
                if (score < bestScore) { bestScore = score; best = it; }
            }
            if (best) used.Add(best);
            return best;
        }

        static IEnumerator Grab(TidyItem item)
        {
            Bounds bb = item.VisualBounds();
            if (NavMesh.SamplePosition(bb.center, out var hit, 2.5f, NavMesh.AllAreas))
            {
                Vector3 away = (fpc.transform.position - hit.position);
                away.y = 0f;
                Vector3 standAt = hit.position + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back) * 0.9f;
                yield return WalkTo(standAt, false);
            }
            yield return LookAt(item.VisualBounds().center, 0.45f);
            yield return Wait(0.15f);
            PickUpMethod.Invoke(hands, new object[] { item });
            Log($"picked up {item.Definition.name}");
            yield return Wait(0.35f);
        }

        static IEnumerator TossItem(TidyItem item)
        {
            yield return Grab(item);
            Vector3 fwd = fpc.transform.forward;
            yield return LookAt(Eye + fwd * 5f + Vector3.up * 0.8f, 0.4f);
            hands.Release();
            if (item.Body && !item.IsPlaced) item.Body.linearVelocity = cam.transform.forward * 6.5f + Vector3.up * 2f;
            Log("tossed " + item.Definition.name);
            yield return Follow(2.2f, () => item ? item.VisualBounds().center : (Vector3?)null, Eye + fwd * 4f);
        }

        static IEnumerator Carry(TidyItem item)
        {
            yield return Grab(item);
            TidySpot spot = TidySpot.TargetFor(item, Eye);
            if (!spot) { Log("no spot for " + item.Definition.name); yield break; }
            Vector3 standAt = StandFor(spot);
            yield return WalkTo(standAt, true);
            yield return LookAt(spot.Center, 0.5f);
            yield return Wait(0.2f);
            TidySpot looked = TidySpot.FindFor(item);
            hands.Release();
            if (!item.IsPlaced) { spot.Place(item); Log($"placed {item.Definition.name} by fallback (look found {(looked ? looked.Fixture.name : "none")})"); }
            else Log($"placed {item.Definition.name} on {spot.Fixture.name}");
            yield return Wait(0.9f);
        }

        /// <summary>A floor point ~2.2 m from the slot with a clear view of it.</summary>
        static Vector3 StandFor(TidySpot spot)
        {
            Vector3 c = spot.Center, me = fpc.transform.position, best = c;
            float bestScore = float.MaxValue;
            for (int i = 0; i < 24; i++)
            {
                float ang = i * 15f * Mathf.Deg2Rad;
                Vector3 p = new Vector3(c.x + Mathf.Sin(ang) * 2.2f, me.y, c.z + Mathf.Cos(ang) * 2.2f);
                if (!NavMesh.SamplePosition(p, out var hit, 0.4f, NavMesh.AllAreas)) continue;
                Vector3 eye = hit.position + Vector3.up * 1.6f;
                if (!spot.InSight(eye)) continue;
                float score = Vector3.Distance(me, hit.position);
                if (score < bestScore) { bestScore = score; best = hit.position; }
            }
            return best;
        }

        static Vector3 ArmoryDoor()
        {
            foreach (var f in Object.FindObjectsByType<DisplayFixture>(FindObjectsSortMode.None))
                return f.transform.position;
            return fpc.transform.position;
        }

        static Vector3 FixtureView()
        {
            DisplayFixture near = null;
            float best = float.MaxValue;
            foreach (var f in Object.FindObjectsByType<DisplayFixture>(FindObjectsSortMode.None))
            {
                float d = Vector3.Distance(f.transform.position, fpc.transform.position);
                if (d < best) { best = d; near = f; }
            }
            return near ? near.transform.position + Vector3.up * 1.3f : Eye + fpc.transform.forward * 3f;
        }

        // ---------------- the window and the events ----------------

        static Vector3 WindowStand(out Vector3 glass, out Vector3 outward)
        {
            var f = typeof(WorldEventDirector).GetField("glassStart", BindingFlags.Instance | BindingFlags.NonPublic);
            var g = typeof(WorldEventDirector).GetField("glassEnd", BindingFlags.Instance | BindingFlags.NonPublic);
            var s = (Vector3[])f.GetValue(director);
            var e = (Vector3[])g.GetValue(director);
            Vector3 me = fpc.transform.position;
            glass = me; outward = Vector3.forward;
            Vector3 bestStand = me;
            float best = float.MaxValue;
            for (int i = 0; i < s.Length && i < e.Length; i++)
            {
                for (int k = 1; k < 8; k++)
                {
                    Vector3 p = Vector3.Lerp(s[i], e[i], k / 8f);
                    p.y = me.y;
                    Vector3 ab = e[i] - s[i];
                    Vector3 n = new Vector3(ab.z, 0f, -ab.x).normalized;
                    Vector3 inside = p + n * 2.2f;
                    if (!InsideHq(inside)) { n = -n; inside = p + n * 2.2f; }
                    if (!NavMesh.SamplePosition(inside, out var hit, 0.5f, NavMesh.AllAreas)) continue;
                    var path = new NavMeshPath();
                    if (!NavMesh.CalculatePath(me, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    float len = 0f;
                    for (int c = 1; c < path.corners.Length; c++) len += Vector3.Distance(path.corners[c - 1], path.corners[c]);
                    // the Armory's south glass: a clear view over the city, right where the tidying happens
                    float score = len * 0.2f - (InRoom(hit.position, "armor") ? 100f : 0f) + ViewBlocked(hit.position, p, -n) * 50f;
                    if (probe) Log($"glass {i} k{k} {p} armory {InRoom(hit.position, "armor")} blocked {ViewBlocked(hit.position, p, -n):F2} walk {len:F1}");
                    if (score < best) { best = score; bestStand = hit.position; glass = p; outward = -n; }
                }
            }
            Log($"window: stand {bestStand}, glass {glass}, outward {outward}, walk {best:F1} m");
            return bestStand;
        }

        static bool InRoom(Vector3 p, string name)
        {
            var tracker = Object.FindAnyObjectByType<TidyProgressTracker>();
            if (tracker) foreach (RoomZone r in tracker.Rooms)
                if (r && r.DisplayName.ToLowerInvariant().Contains(name) && r.Bounds.Contains(new Vector3(p.x, r.Bounds.center.y, p.z))) return true;
            return false;
        }

        /// <summary>Share of view rays from the stand that hit something before the glass (plants, posts): 0 = a clear view out.</summary>
        static float ViewBlocked(Vector3 stand, Vector3 glassPoint, Vector3 outward)
        {
            Vector3 eye = stand + Vector3.up * 1.6f;
            int blocked = 0, n = 0;
            int mask = ~((1 << ItemPhysics.ItemLayer) | (1 << ItemPhysics.PlayerLayer));
            for (int a = -2; a <= 2; a++)
                for (int b = -1; b <= 1; b++)
                {
                    Vector3 dir = Quaternion.AngleAxis(a * 14f, Vector3.up) * Quaternion.AngleAxis(b * 10f, Vector3.Cross(outward, Vector3.up)) * outward;
                    float toGlass = Vector3.Dot(new Vector3(glassPoint.x, eye.y, glassPoint.z) - eye, outward) / Mathf.Max(0.2f, Vector3.Dot(dir, outward));
                    n++;
                    if (Physics.Raycast(eye, dir, out RaycastHit h, toGlass + 0.6f, mask, QueryTriggerInteraction.Ignore) && h.distance < toGlass - 0.25f) blocked++;
                    else if (Physics.Raycast(eye + dir * (toGlass + 0.6f), dir, 45f, mask, QueryTriggerInteraction.Ignore)) blocked++; // our own wing outside
                }
            return blocked / (float)n;
        }

        static bool InsideHq(Vector3 p) =>
            (p.x > -33f && p.x < 33f && p.z > 1f && p.z < 33f) || (p.x > -7f && p.x < 7f && p.z > -9f && p.z <= 1f);

        static Vector3? FlyingHero()
        {
            HeroFigure best = null;
            float d = float.MaxValue;
            foreach (var h in Object.FindObjectsByType<HeroFigure>(FindObjectsSortMode.None))
            {
                if (!h || !h.gameObject.activeInHierarchy) continue;
                float dd = Vector3.Distance(h.transform.position, Eye);
                if (dd < d) { d = dd; best = h; }
            }
            return best && d < 400f ? best.transform.position : null;
        }

        static readonly FieldInfo HeroFig = typeof(WorldEventDirector).GetField("battleHeroFig", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo VillainFig = typeof(WorldEventDirector).GetField("battleVillainFig", BindingFlags.Instance | BindingFlags.NonPublic);

        static Vector3? Fighters()
        {
            var h = HeroFig?.GetValue(director) as HeroFigure;
            var v = VillainFig?.GetValue(director) as HeroFigure;
            if (h && v) return (h.transform.position + v.transform.position) * 0.5f;
            if (h) return h.transform.position;
            return v ? v.transform.position : null;
        }

        // ---------------- shop ----------------

        static IEnumerator Shop()
        {
            var shop = Object.FindAnyObjectByType<TidyHero.Upgrades.UpgradeShop>();
            if (!shop) { Log("no shop"); yield break; }
            if (TidyHero.Upgrades.HeroProgress.Credits < 2000) TidyHero.Upgrades.HeroProgress.DevSetCredits(2000);
            shop.Open();
            Log("shop open");
            yield return Wait(1.2f);
            var cardsField = typeof(TidyHero.Upgrades.UpgradeShop).GetField("cards", BindingFlags.Instance | BindingFlags.NonPublic);
            var cards = cardsField?.GetValue(shop) as IList;
            if (cards != null)
            {
                int bought = 0;
                for (int i = 0; i < cards.Count && i < 4; i++)
                {
                    var buy = cards[i].GetType().GetField("Buy")?.GetValue(cards[i]) as UnityEngine.UI.Button;
                    if (!buy) continue;
                    UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(buy.gameObject);
                    yield return Wait(0.6f);
                    if (bought < 1 && buy.interactable) { buy.onClick.Invoke(); bought++; yield return Wait(1.0f); }
                }
            }
            yield return Wait(0.8f);
            shop.Close();
            yield return Wait(0.5f);
        }

        /// <summary>The floor's walkable area for the autopilot (same recipe as VisionTrail's bake).</summary>
        static void BakeFloor()
        {
            var tracker = Object.FindAnyObjectByType<TidyProgressTracker>();
            Bounds area = new Bounds(fpc.transform.position, new Vector3(80f, 10f, 80f));
            bool any = false;
            if (tracker)
                foreach (RoomZone r in tracker.Rooms)
                {
                    if (!r) continue;
                    if (!any) { area = r.Bounds; any = true; } else area.Encapsulate(r.Bounds);
                }
            area.Encapsulate(fpc.transform.position);
            area.Expand(new Vector3(6f, 4f, 6f));
            int mask = ~((1 << ItemPhysics.ItemLayer) | (1 << ItemPhysics.PlayerLayer) | (1 << 31));
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(area, mask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(s => s.component && s.component.GetComponentInParent<Rigidbody>() is Rigidbody rb && !rb.isKinematic);
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.55f; // wider than the player capsule: corners never snag
            settings.agentHeight = 1.6f;
            settings.agentClimb = 0.3f;
            settings.agentSlope = 30f;
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity);
            NavMesh.AddNavMeshData(data);
            Log($"navmesh baked from {sources.Count} colliders");
        }

        // ---------------- probe ----------------

        static void Dump()
        {
            Log($"camera near {cam.nearClipPlane}, fov {cam.fieldOfView}, audio {AudioSettings.outputSampleRate} Hz {AudioSettings.speakerMode}, dsp {AudioSettings.dspTime:F2}");
            foreach (var f in Object.FindObjectsByType<DisplayFixture>(FindObjectsSortMode.None))
                Log($"fixture {f.name} at {f.transform.position} fwd {f.transform.forward} room {(f.Room ? f.Room.DisplayName : "-")}");
            int heap = 0;
            Bounds hb = default;
            foreach (TidyItem it in Object.FindObjectsByType<TidyItem>(FindObjectsSortMode.None))
            {
                if (it.IsPlaced) continue;
                if (heap++ == 0) hb = new Bounds(it.transform.position, Vector3.zero); else hb.Encapsulate(it.transform.position);
            }
            Log($"heap {heap} items, bounds {hb.center} size {hb.size}");
            WindowStand(out _, out _);
            TidyItem pick = PickHeapItem(ArmoryDoor());
            Log("first armory pick: " + (pick ? pick.Definition.name + " at " + pick.transform.position : "none"));
        }
    }
}
