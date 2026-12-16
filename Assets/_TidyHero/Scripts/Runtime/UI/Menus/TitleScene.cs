using System.Collections;
using TidyHero.Audio;
using TidyHero.Player;
using TidyHero.Tidy;
using TidyHero.Upgrades.Dog;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TidyHero.UI
{
    /// <summary>
    /// What is behind the title screen: a slowly drifting camera in the Great Hall over the real heap, with Freckles flying
    /// around (<see cref="TitleFreckles"/>). Created by <see cref="GameMenus"/> only when the title is shown and destroyed when
    /// a shift starts, so nothing of it exists during play. The player's own camera is only switched off meanwhile (its
    /// AudioListener, transform and settings stay as they are): this camera is tagged MainCamera, so everything that asks
    /// for Camera.main (shadow budget, dust motes, floating chunks) works for the hall view.
    /// The scene starts under a flat comic page (the logo and the buttons are above it and usable at once) and is revealed by a
    /// halftone wipe once the freshly dropped heap has settled enough; <see cref="WipeOut"/> covers it in black for the start.
    /// The title theme (<see cref="TitleMusic"/>) loops its intro behind the page; once the heap is calm the drop is scheduled on
    /// the music's next half-bar and the wipe runs on the music clock, in three eighth-note pushes that finish on the drop.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class TitleScene : MonoBehaviour
    {
        // Camera: base position and look point (hall: x Â±11, z 1..23, ceiling 8, dome above) and a slow drift around them.
        static readonly Vector3 CamBase = new(-6.8f, 3.4f, 20f), LookBase = new(1.8f, 2.2f, 11.7f);
        const float Fov = 55f, DriftSeconds = 48f;

        // The page opens on the music's drop: decided at MinCover..MaxCover (calm heap), the drop then lands on the next half-bar
        // at least DropLead later (fill 2 beats + 50 ms: 1.05-2.05 s at 120 BPM), so the latest full reveal is ~6.35 s (old 5.25 s).
        // The wipe is 1.5 beats = three eighth-note pushes over the fill's snare roll, the last one ending on the drop.
        const float MinCover = 1.0f, MaxCover = 4.3f, MusicWaitUntil = 4.4f;
        const float RevealSeconds = (float)(TitleTheme.Beat * 1.5);
        const double DropLead = TitleTheme.FillSeconds + 0.05;
        /// <summary>The heap counts as settled when fewer bodies than this still move faster than <see cref="CalmSpeed"/>.</summary>
        const int CalmCount = 40;
        const float CalmSpeed = 0.35f;

        static readonly Color PageColor = new(0.43f, 0.30f, 0.62f); // hall violet
        static readonly Color PageDot = new(0.34f, 0.22f, 0.52f);

        public static TitleScene Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            FreezeWipeAt = -1f;
        }

        /// <summary>Tests (screenshots): while â‰¥ 0 the opening page holds at this progress (0..1) instead of finishing.</summary>
        public static float FreezeWipeAt = -1f;

        Camera cam, playerCam;
        TitleMusic music;
        ComicWipe page, black;
        ComicShape pageDots;
        TitleFreckles dog;
        Rigidbody[] bodies;
        float time, nextCalmCheck;
        bool revealed;

        /// <summary>The hall is visible (the cover page is gone).</summary>
        public bool Revealed => revealed;
        /// <summary>The closing wipe covers the whole screen.</summary>
        public bool Covered => black && black.Coverage >= 1f;
        public TitleFreckles Dog => dog;
        public Camera Cam => cam;
        /// <summary>Seconds until the page opened and how many items still moved then (tests).</summary>
        public float RevealedAt { get; private set; }
        public int MovingAtReveal { get; private set; }
        /// <summary>Tests: title seconds when the heap counted as calm, and when the drop (= page fully open) was scheduled to land.</summary>
        public float SettledAt { get; private set; } = -1f;
        public float DropAt { get; private set; } = -1f;
        /// <summary>Tests: music clock minus the planned time at the frame the wipe started / the page was gone (seconds).</summary>
        public float WipeStartError { get; private set; } = float.NaN;
        public float WipeEndError { get; private set; } = float.NaN;
        /// <summary>Tests: the longest frame (s) while the page was opening.</summary>
        public float WipeMaxFrame { get; private set; }
        public float WipeEndFrame { get; private set; }

        public static TitleScene Create(FirstPersonController player)
        {
            var go = new GameObject("Title Scene");
            var t = go.AddComponent<TitleScene>();
            t.Build(player);
            Instance = t;
            return t;
        }

        void Build(FirstPersonController player)
        {
            playerCam = player && player.CameraTransform ? player.CameraTransform.GetComponent<Camera>() : Camera.main;
            var camGo = new GameObject("Title Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(transform, false);
            cam = camGo.AddComponent<Camera>();
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            if (playerCam)
            {
                cam.CopyFrom(playerCam);
                UniversalAdditionalCameraData from = playerCam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = from.renderPostProcessing;
                data.antialiasing = from.antialiasing;
                data.antialiasingQuality = from.antialiasingQuality;
                data.volumeLayerMask = from.volumeLayerMask;
                data.dithering = from.dithering;
                playerCam.enabled = false;
            }
            cam.fieldOfView = Fov;
            PoseCamera();

            RectTransform canvas = UiKit.Canvas("Title Wipe Canvas", transform, 55); // over the HUD, under the menus
            page = MakeWipe("Page", canvas, PageColor, new Vector2(-1f, 0.4f));
            page.Coverage = 1f;
            pageDots = ComicKit.StretchShape("PageDots", page.transform, Color.white, 0f, ComicShapeKind.Dots, 0f, Vector2.zero);
            pageDots.SetHalftone(PageDot, 30f, 0f, 0.46f, new Vector2(1f, -0.6f));
            pageDots.raycastTarget = false;
            black = MakeWipe("Black", canvas, Color.black, new Vector2(1f, -0.4f));

            dog = null; // Course build: no Freckles on the title screen (was TitleFreckles.Create)
            music = TitleMusic.Create(); // its own root: it fades out after this scene object is gone
        }

        static ComicWipe MakeWipe(string name, RectTransform canvas, Color fill, Vector2 dir)
        {
            var w = ComicKit.Stretch(name, canvas).gameObject.AddComponent<ComicWipe>();
            w.raycastTarget = false;
            w.Style(fill, ComicTheme.Ink, dir);
            return w;
        }

        void Start()
        {
            TidyItem[] items = FindObjectsByType<TidyItem>();
            bodies = new Rigidbody[items.Length];
            for (int i = 0; i < items.Length; i++) bodies[i] = items[i].Body;
            StartCoroutine(Reveal());
        }

        void Update()
        {
            time += Time.deltaTime;
            PoseCamera();
        }

        /// <summary>Closed loops of slow sines around the base pose: no seams, never near a wall or an item (the heap ends at ~2 m).</summary>
        void PoseCamera()
        {
            float a = time * Mathf.PI * 2f / DriftSeconds, b = a * 0.71f;
            float push = 1f - Mathf.SmoothStep(0f, 1f, time / 7f); // settles forward into the shot while the page opens
            Vector3 fwd = (LookBase - CamBase).normalized, right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 pos = CamBase + right * (1.3f * Mathf.Sin(a)) + fwd * (0.55f * Mathf.Sin(b + 0.8f) - 0.5f * push) + Vector3.up * (0.22f * Mathf.Sin(a * 1.3f + 0.4f));
            Vector3 look = LookBase + right * (0.5f * Mathf.Sin(a + 0.9f)) + Vector3.up * (0.18f * Mathf.Sin(b));
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
        }

        IEnumerator Reveal()
        {
            while (true)
            {
                yield return null;
                if (time < MinCover) continue;
                if (time >= MaxCover) break;
                if (time < nextCalmCheck) continue;
                nextCalmCheck = time + 0.2f;
                if (CountMoving() <= CalmCount) break;
            }
            SettledAt = time;
            MovingAtReveal = CountMoving();
            // The music's drop needs its clips: normally ready long before; never wait past the latest-case limit.
            while (music && !music.CanDrop && !music.FadingOut && time < MusicWaitUntil) yield return null;
            RevealedAt = time;
            if (dog) dog.Prepare(); // still behind the page

            if (music && music.CanDrop)
            {
                double drop = music.ScheduleDrop(DropLead), start = drop - RevealSeconds;
                DropAt = time + (float)(drop - music.Clock);
                bool started = false;
                while (music)
                {
                    double now = music.Clock;
                    // The frame nearest to the drop is the first one without the page.
                    if (FreezeWipeAt < 0f && now + 0.5 * Time.unscaledDeltaTime >= drop) break;
                    if (now >= start) WipeMaxFrame = Mathf.Max(WipeMaxFrame, Time.unscaledDeltaTime);
                    if (FreezeWipeAt >= 0f) ApplyWipe(FreezeWipeAt);
                    else if (now >= start)
                    {
                        if (!started) WipeStartError = (float)(now - start);
                        started = true;
                        ApplyWipe((float)((now - start) / RevealSeconds));
                    }
                    yield return null;
                }
                if (music) WipeEndError = (float)(music.Clock - drop);
                WipeEndFrame = Time.unscaledDeltaTime;
                Debug.Log($"[TidyHero] Title: heap calm at {SettledAt:F2} s ({MovingAtReveal} moving), drop at {DropAt:F2} s; wipe start {WipeStartError * 1000f:F0} ms, " +
                          $"page gone {WipeEndError * 1000f:F0} ms from the beat");
            }
            else
            {
                DropAt = time + RevealSeconds;
                for (float t = 0f; t < RevealSeconds; t += Time.unscaledDeltaTime)
                {
                    ApplyWipe(t / RevealSeconds);
                    yield return null;
                }
            }
            page.Coverage = 0f;
            page.gameObject.SetActive(false);
            revealed = true;
            bodies = null;
            if (dog) dog.Begin();
        }

        /// <summary>
        /// Page opening at progress u (0..1, ends exactly at 1): a smooth base plus three eighth-note pushes (ease-out in the first
        /// 60 % of each eighth), so the dots surge with the fill's snare and the last push lands on the drop.
        /// </summary>
        void ApplyWipe(float u)
        {
            u = Mathf.Clamp01(u);
            float steps = u * 3f;
            int k = Mathf.Min(2, (int)steps);
            float local = Mathf.Clamp01((steps - k) / 0.6f), inv = 1f - local;
            float pushed = (k + 1f - inv * inv * inv) / 3f;
            page.Coverage = 1f - (0.45f * Mathf.SmoothStep(0f, 1f, u) + 0.55f * pushed);
            pageDots.canvasRenderer.SetAlpha(Mathf.Clamp01(1f - u * RevealSeconds / 0.18f)); // the print dots fade as the front starts
        }

        int CountMoving()
        {
            int n = 0;
            if (bodies == null) return 0;
            foreach (Rigidbody b in bodies)
                if (b && !b.isKinematic && !b.IsSleeping() && b.linearVelocity.sqrMagnitude > CalmSpeed * CalmSpeed) n++;
            return n;
        }

        /// <summary>Covers the whole screen in black, diagonally, in front of everything but the menus.</summary>
        public void WipeOut(float seconds = 0.5f)
        {
            if (music) music.FadeOut(); // under the black wipe; the elevator has its own muzak, the score starts on DoorsOpening
            StartCoroutine(WipeRoutine(seconds));
        }

        IEnumerator WipeRoutine(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                black.Coverage = Mathf.SmoothStep(0f, 1f, t / seconds) * 0.999f;
                yield return null;
            }
            black.Coverage = 1f;
        }

        /// <summary>The shift starts: camera, dog and wipes are gone, the player's camera draws again.</summary>
        public void Close()
        {
            if (playerCam) playerCam.enabled = true;
            if (cam) cam.enabled = false;
            gameObject.SetActive(false); // gone from Camera.main at once, destroyed at the end of the frame
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (playerCam) playerCam.enabled = true;
            if (music) music.FadeOut();
            if (Instance == this) Instance = null;
        }
    }
}
