using System;
using System.Collections;
using TidyHero.Audio;
using TidyHero.Player;
using TidyHero.UI;
using UnityEngine;

namespace TidyHero.Intro
{
    /// <summary>
    /// Opening: the player rides the elevator up to the top floor, the doors open
    /// onto the reception desk, then control is handed over.
    /// </summary>
    public class ElevatorIntroSequence : MonoBehaviour
    {
        [Header("Elevator")]
        [SerializeField] Transform cab;
        [SerializeField] Transform doorLeft;
        [SerializeField] Transform doorRight;
        [SerializeField] float doorOpenOffset = 0.8f;
        [Tooltip("Round cab: if > 0 the door leaves swing around the cab center by this angle instead of sliding.")]
        [SerializeField] float doorSwingDegrees;
        [Header("Top-floor landing doors")]
        [Tooltip("The hoistway doors in the reception wall: slide along their parent's x, coupled to the cab doors.")]
        [SerializeField] Transform landingDoorLeft;
        [SerializeField] Transform landingDoorRight;
        [SerializeField] float landingDoorTravel = 0.84f;
        [Tooltip("Cab door progress (0..1) before its vane picks up the landing doors (real door coupler); both arrive together.")]
        [SerializeField, Range(0f, 0.2f)] float landingDoorClutch = 0.03f;
        [SerializeField] TextMesh floorDisplay;
        [Tooltip("Small floor display on the (decorative) button panel.")]
        [SerializeField] TextMesh panelDisplay;
        [Tooltip("The top floor's button: lit during the ride, goes dark at the ding.")]
        [SerializeField] Renderer topButton;
        [SerializeField] Material buttonLit, buttonUnlit;
        [Tooltip("Recycled landing doors that pass by during the ride.")]
        [SerializeField] ElevatorLandings landings;

        [Header("Player")]
        [SerializeField] FirstPersonController player;
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] HudController hud;

        [Header("Timing")]
        [Tooltip("How far below the top floor the cab physically starts (city view). The landings pass at full floor height; see CabDepth.")]
        [SerializeField] float startDepth = 60f;
        [Tooltip("Within this distance of the top the cab moves exactly as far as the landings, so the real top floor lines up.")]
        [SerializeField] float trueScaleDepth = 8f;
        [Tooltip("Seconds from leaving floor 1 to standing still at the top (see BuildRideProfile).")]
        [SerializeField] float rideSeconds = 11.5f;
        [Tooltip("The long braking phase ends this many seconds before the stop, at approachSpeed.")]
        [SerializeField] float finalStopSeconds = 2.2f;
        [SerializeField] float brakeSeconds = 4.2f;
        [Tooltip("Landing speed (m/s) at the start of the final stop: about 0.7 floors per second.")]
        [SerializeField] float approachSpeed = 2.8f;
        [Tooltip("Standing still before the ding (the cab's soft settle plays here).")]
        [SerializeField] float settleSeconds = 0.7f;
        [Tooltip("From the ding to the doors starting to move.")]
        [SerializeField] float dingToDoorSeconds = 0.9f;
        [SerializeField] float doorOpenSeconds = 2.7f;
        [SerializeField] int startFloor = 1;
        [SerializeField] int topFloor = 88;
        [SerializeField] float shakeAmount = 0.012f;
        [SerializeField] bool skipIntro;

        public bool IsRunning { get; private set; }
        public event Action Finished;
        /// <summary>Once per scene, when the doors start opening (or are already open: loaded shift, skip, watchdog).</summary>
        public event Action DoorsOpening;
        bool doorsOpeningRaised;

        void RaiseDoorsOpening()
        {
            if (doorsOpeningRaised) return;
            doorsOpeningRaised = true;
            DoorsOpening?.Invoke();
        }

        /// <summary>
        /// Set before Start (the title screen does it in Awake): the ride waits, player locked and HUD
        /// hidden, until <see cref="ReleaseHold"/> (PLAY).
        /// </summary>
        public bool HoldAtStart { get; set; }
        public bool IsHolding => IsRunning && HoldAtStart;
        /// <summary>Set before Start (loading a saved shift): no ride, the doors are open and control is handed over at once.</summary>
        public bool SkipRide { get; set; }
        public void ReleaseHold()
        {
            HoldAtStart = false;
            startedAt = Time.time; // the stall guard counts from PLAY, not from scene load
        }

        [Header("Music")]
        [SerializeField, Range(0f, 1f)] float musicVolume = 0.42f;
        [SerializeField] float musicFadeOut = 3f;

        AudioSource hum, oneShots, music;
        // Volumes before the player's category levels (applied in LateUpdate).
        float humLevel, musicLevel;

        float startedAt;
        Vector3 cabTopPos, leftClosedPos, rightClosedPos, landingLeftClosed, landingRightClosed;

        void Start()
        {
            startedAt = Time.time;
            StartCoroutine(Run());
        }

        /// <summary>
        /// Safety net: the ride takes ~17 s. If it is ever still "running" well after that
        /// (coroutine stopped by an error, a paused frame, …), hand control back anyway.
        /// </summary>
        void Update()
        {
            float limit = 0.8f + rideSeconds + settleSeconds + dingToDoorSeconds + doorOpenSeconds + 14f;
            if (!IsRunning || HoldAtStart || Time.time - startedAt < limit) return;
            Debug.LogWarning("[TidyHero] Elevator intro stalled; giving control back.");
            StopAllCoroutines();
            // Arrive at the top with the doors open, so the player isn't left in a closed cab.
            cab.position = cabTopPos;
            SetFloor(topFloor);
            if (landings) landings.Show(topFloor, cabTopPos.y); // park the landing doors at their real heights
            SetTopButton(false);
            SetDoors(leftClosedPos, rightClosedPos, 1f);
            player.SetCameraShake(Vector3.zero);
            player.transform.SetParent(null, true);
            player.Character.enabled = true;
            player.SyncRotationFromTransform();
            if (music) music.Stop();
            if (hum) hum.Stop();
            if (hud) hud.SetFade(0f);
            RaiseDoorsOpening();
            Finish();
        }

        IEnumerator Run()
        {
            IsRunning = true;
            Vector3 cabTop = cabTopPos = cab.position;
            Vector3 leftClosed = leftClosedPos = doorLeft.localPosition;
            Vector3 rightClosed = rightClosedPos = doorRight.localPosition;
            if (landingDoorLeft) landingLeftClosed = landingDoorLeft.localPosition;
            if (landingDoorRight) landingRightClosed = landingDoorRight.localPosition;

            if (HoldAtStart)
            {
                // Title screen: the closed cab waits at the top behind the menu.
                SetPlayerLocked(true);
                if (hud) { hud.SetGameplayHudVisible(false); hud.SetFade(0f); }
                while (HoldAtStart) yield return null;
                startedAt = Time.time;
            }

            if (skipIntro || SkipRide)
            {
                SetDoors(leftClosed, rightClosed, 1f);
                SetFloor(topFloor);
                SetTopButton(false);
                if (landings) landings.Show(topFloor, cabTop.y);
                if (hud)
                {
                    if (SkipRide) { hud.SetFade(1f); hud.FadeTo(0f, 0.8f); }
                    else hud.SetFade(0f);
                }
                RaiseDoorsOpening();
                Finish();
                yield break;
            }

            SetupAudio();
            SetPlayerLocked(true);
            player.Character.enabled = false;
            player.transform.SetParent(cab, true);
            float floorHeight = landings ? landings.FloorHeight : startDepth / Mathf.Max(1, topFloor - startFloor);
            float virtualDepth = (topFloor - startFloor) * floorHeight;
            float logScale = SolveLogScale(virtualDepth);
            cab.position = cabTop + Vector3.down * CabDepth(virtualDepth, logScale);
            SetFloor(startFloor);
            SetTopButton(true);
            if (landings) landings.Show(startFloor, cab.position.y);
            AudioClip floorTick = ProceduralAudio.FloorTick();

            if (hud)
            {
                hud.SetGameplayHudVisible(false);
                hud.SetFade(1f);
                hud.FadeTo(0f, 1.5f);
            }

            humLevel = 0f;
            hum.Play();
            musicLevel = 0f;
            music.Play();
            StartCoroutine(FadeVolume(v => musicLevel = v, musicLevel, musicVolume, 1.2f, music, false));
            if (hud) hud.Toast("Going up to the top floor…", rideSeconds + 1f, HudController.MessageStyle.Caption);
            yield return new WaitForSeconds(0.8f);

            BuildRideProfile(virtualDepth, out float[] progress, out float[] speeds);
            for (float t = 0f; t < rideSeconds; t += Time.deltaTime)
            {
                float eased = SampleProfile(progress, t / rideSeconds);
                float speed01 = SampleProfile(speeds, t / rideSeconds);

                // The floor value drives everything: the display, the landings (full 4 m floors) and the
                // cab's real height (compressed far from the top, true to scale near it).
                float floorValue = Mathf.Lerp(startFloor, topFloor, eased);
                cab.position = cabTop + Vector3.down * CabDepth((topFloor - floorValue) * floorHeight, logScale);
                if (landings) landings.Show(floorValue, cab.position.y);
                if (SetFloor(Mathf.RoundToInt(floorValue)) && floorTick)
                    // A soft tick per floor; it fades into the hum at full speed.
                    oneShots.PlayOneShot(floorTick, Mathf.Lerp(0.5f, 0.06f, speed01));

                // Square root: speed drops by a factor of 20 while braking, the hum should glide down with it.
                float hearing = Mathf.Sqrt(speed01);
                humLevel = 0.26f * hearing; // quieter so the music sits on top
                hum.pitch = 0.82f + 0.23f * hearing;

                float time = Time.time * 18f;
                player.SetCameraShake(new Vector3(
                    (Mathf.PerlinNoise(time, 0.3f) - 0.5f),
                    (Mathf.PerlinNoise(0.7f, time) - 0.5f), 0f) * (shakeAmount * speed01));
                yield return null;
            }

            cab.position = cabTop;
            SetFloor(topFloor);
            if (landings) landings.Show(topFloor, cabTop.y);
            player.SetCameraShake(Vector3.zero);
            StartCoroutine(FadeVolume(v => humLevel = v, humLevel, 0f, 0.6f, hum, true));

            // A calm beat: the cab settles by a few millimeters (camera only, so the landings stay aligned).
            for (float t = 0f; t < settleSeconds; t += Time.deltaTime)
            {
                float x = t / settleSeconds, dip = Mathf.Sin(x * Mathf.PI);
                player.SetCameraShake(Vector3.down * (0.009f * dip * dip * (1f - x)));
                yield return null;
            }
            player.SetCameraShake(Vector3.zero);

            oneShots.PlayOneShot(dingClip ? dingClip : ProceduralAudio.Ding(), 0.8f);
            SetTopButton(false); // arrived: the call light goes out with the ding
            yield return new WaitForSeconds(dingToDoorSeconds);

            oneShots.PlayOneShot(doorClip, 0.55f);
            RaiseDoorsOpening();
            // The muzak drifts away as the doors open onto the floor.
            StartCoroutine(FadeVolume(v => musicLevel = v, musicLevel, 0f, musicFadeOut, music, true));
            for (float t = 0f; t < doorOpenSeconds; t += Time.deltaTime)
            {
                SetDoors(leftClosed, rightClosed, Mathf.SmoothStep(0f, 1f, t / doorOpenSeconds));
                yield return null;
            }
            SetDoors(leftClosed, rightClosed, 1f);

            player.transform.SetParent(null, true);
            player.Character.enabled = true;
            player.SyncRotationFromTransform();
            Finish();

            if (hud) hud.Toast("The heroes left a mess again. Let's tidy up!", 4f, HudController.MessageStyle.Caption);
        }

        /// <summary>Category volumes (Settings → Audio) on top of the ride's own levels.</summary>
        void LateUpdate()
        {
            if (hum) hum.volume = humLevel * GameAudio.Effects;
            if (music) music.volume = musicLevel * GameAudio.Music;
            if (oneShots) oneShots.volume = GameAudio.Effects;
        }

        void Finish()
        {
            SetPlayerLocked(false);
            if (hud) hud.SetGameplayHudVisible(true);
            IsRunning = false;
            Finished?.Invoke();
        }

        void SetPlayerLocked(bool locked)
        {
            player.MovementEnabled = !locked;
            if (interactor) interactor.InteractionEnabled = !locked;
        }

        /// <summary>
        /// Every open/close of the cab doors goes through here (ride, skip, SkipRide, watchdog), so the top
        /// floor's landing doors always follow: same eased value, same side, picked up after a small clutch.
        /// </summary>
        void SetDoors(Vector3 leftClosed, Vector3 rightClosed, float open01)
        {
            float landing = Mathf.Clamp01((open01 - landingDoorClutch) / Mathf.Max(0.01f, 1f - landingDoorClutch));
            if (landingDoorLeft) landingDoorLeft.localPosition = landingLeftClosed + Vector3.left * (landingDoorTravel * landing);
            if (landingDoorRight) landingDoorRight.localPosition = landingRightClosed + Vector3.right * (landingDoorTravel * landing);

            if (doorSwingDegrees > 0f)
            {
                // Curved leaves pivot at the cab center and slide around the capsule's glass.
                doorLeft.localRotation = Quaternion.Euler(0f, -doorSwingDegrees * open01, 0f);
                doorRight.localRotation = Quaternion.Euler(0f, doorSwingDegrees * open01, 0f);
                return;
            }
            doorLeft.localPosition = leftClosed + Vector3.left * (doorOpenOffset * open01);
            doorRight.localPosition = rightClosed + Vector3.right * (doorOpenOffset * open01);
        }

        int shownFloor = int.MinValue;

        /// <summary>Updates the floor displays; true when the floor changed.</summary>
        bool SetFloor(int floor)
        {
            if (floor == shownFloor) return false;
            shownFloor = floor;
            string s = ElevatorLandings.Number(floor); // cached strings, no per-frame garbage
            if (floorDisplay) floorDisplay.text = s;
            if (panelDisplay) panelDisplay.text = s;
            return true;
        }

        void SetTopButton(bool lit)
        {
            if (topButton && buttonLit && buttonUnlit) topButton.sharedMaterial = lit ? buttonLit : buttonUnlit;
        }

        const int ProfileSteps = 1024;

        /// <summary>
        /// Speed over the ride, integrated into progress (0..1) with the speed (0..1 of the peak) beside it:
        /// a smooth start, cruise, a long brake down to <see cref="approachSpeed"/> (interpolated in sqrt(speed),
        /// so it keeps slowing visibly instead of dropping at once), then a cosine stop with zero acceleration
        /// at both ends. The old cosine over the whole ride still did 19 m/s with 8 m to go.
        /// </summary>
        void BuildRideProfile(float distance, out float[] progress, out float[] speeds)
        {
            progress = new float[ProfileSteps + 1];
            speeds = new float[ProfileSteps + 1];
            double dt = rideSeconds / ProfileSteps, cruise = distance / Mathf.Max(1f, rideSeconds - 4f);
            var v = new double[ProfileSteps + 1];
            for (int pass = 0; pass < 24; pass++) // the cruise speed that covers exactly the distance
            {
                double sum = 0;
                for (int i = 0; i <= ProfileSteps; i++)
                {
                    v[i] = RideSpeed(i * dt, cruise);
                    if (i > 0) sum += (v[i] + v[i - 1]) * 0.5 * dt;
                }
                cruise *= distance / sum;
            }
            double peak = 0, covered = 0;
            for (int i = 0; i <= ProfileSteps; i++) if (v[i] > peak) peak = v[i];
            for (int i = 0; i <= ProfileSteps; i++)
            {
                if (i > 0) covered += (v[i] + v[i - 1]) * 0.5 * dt;
                progress[i] = (float)(covered / distance);
                speeds[i] = (float)(v[i] / peak);
            }
            progress[ProfileSteps] = 1f;
            speeds[ProfileSteps] = 0f;
        }

        double RideSpeed(double t, double cruise)
        {
            double stopAt = rideSeconds - finalStopSeconds;
            double up = Smoother(t / 2.0);
            double brake = Smoother((t - (stopAt - brakeSeconds)) / brakeSeconds);
            double root = Math.Sqrt(cruise) + (Math.Sqrt(approachSpeed) - Math.Sqrt(cruise)) * brake;
            double y = Math.Max(0.0, Math.Min(1.0, (t - stopAt) / finalStopSeconds));
            return up * root * root * (0.5 + 0.5 * Math.Cos(Math.PI * y));
        }

        static double Smoother(double x)
        {
            x = Math.Max(0.0, Math.Min(1.0, x));
            return x * x * x * (x * (x * 6.0 - 15.0) + 10.0);
        }

        static float SampleProfile(float[] table, float k)
        {
            float p = Mathf.Clamp01(k) * ProfileSteps;
            int i = Mathf.Min((int)p, ProfileSteps - 1);
            return Mathf.Lerp(table[i], table[i + 1], p - i);
        }

        /// <summary>
        /// Real depth of the cab below the top floor for a remaining landing distance <paramref name="u"/>
        /// (floors left x floor height). True to scale for the last <see cref="trueScaleDepth"/> meters, so
        /// the landings and the real top floor (portal, shaft roof) meet exactly; further down it grows
        /// logarithmically (C1-continuous) so the whole 87-floor climb fits into <see cref="startDepth"/>.
        /// </summary>
        float CabDepth(float u, float logScale)
        {
            float a = Mathf.Min(trueScaleDepth, startDepth);
            if (u <= a || logScale <= 0f) return u;
            return a + logScale * Mathf.Log(1f + (u - a) / logScale);
        }

        /// <summary>Scale s with CabDepth(virtualDepth) = startDepth (bisection; CabDepth grows with s).</summary>
        float SolveLogScale(float virtualDepth)
        {
            float a = Mathf.Min(trueScaleDepth, startDepth);
            if (virtualDepth <= startDepth) return 0f; // no compression needed
            float lo = 1e-3f, hi = 1e5f;
            for (int i = 0; i < 60; i++)
            {
                float mid = Mathf.Sqrt(lo * hi);
                if (a + mid * Mathf.Log(1f + (virtualDepth - a) / mid) > startDepth) hi = mid; else lo = mid;
            }
            return lo;
        }

        AudioClip doorClip, dingClip;

        // Perf: the ride's procedural sounds (17 s of muzak, the hum, the door slide) used to be rendered on the main thread
        // the moment PLAY was pressed (~300 ms freeze in the Editor). Their samples are now rendered once per launch on a
        // worker thread, started by the first scene's Awake (title screen), and only turned into clips here (SetData).
        static System.Threading.Tasks.Task<float[][]> audioPrep;
        static float audioPrepDoor;

        void Awake() => PrepareAudio(doorOpenSeconds);

        static void PrepareAudio(float door)
        {
            if (audioPrep != null && !audioPrep.IsFaulted && Mathf.Approximately(audioPrepDoor, door)) return;
            audioPrepDoor = door;
            audioPrep = System.Threading.Tasks.Task.Run(() => new[]
            {
                ProceduralAudio.ElevatorMusicSamples(), ProceduralAudio.ElevatorHumSamples(), ProceduralAudio.DoorSlideSamples(door),
                ProceduralAudio.DingSamples(),
            });
        }

        void SetupAudio()
        {
            float[][] samples = null;
            try
            {
                PrepareAudio(doorOpenSeconds);
                samples = audioPrep.Result; // normally finished during the title screen; otherwise waits for it
            }
            catch (Exception e) { Debug.LogWarning($"[TidyHero] Elevator audio prep failed ({e.Message}); rendering it now"); }
            doorClip = samples != null ? ProceduralAudio.FromSamples("DoorSlide", samples[2]) : ProceduralAudio.DoorSlide(doorOpenSeconds);
            dingClip = samples != null ? ProceduralAudio.FromSamples("Ding", samples[3]) : ProceduralAudio.Ding();
            hum = cab.gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(hum, TidyHero.Audio.GameAudio.Bus.Ambience);
            hum.clip = samples != null ? ProceduralAudio.FromSamples("ElevatorHum", samples[1]) : ProceduralAudio.ElevatorHum();
            hum.loop = true;
            hum.playOnAwake = false;
            hum.spatialBlend = 0f;

            oneShots = cab.gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(oneShots, TidyHero.Audio.GameAudio.Bus.Sfx);
            oneShots.playOnAwake = false;
            oneShots.spatialBlend = 1f; // course build: bell and doors are world sounds (3D, mono) in the cab
            oneShots.minDistance = 3f;
            oneShots.dopplerLevel = 0f;

            music = cab.gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(music, TidyHero.Audio.GameAudio.Bus.Music);
            music.clip = samples != null ? ProceduralAudio.ElevatorMusicClip(samples[0]) : ProceduralAudio.ElevatorMusic();
            music.loop = true;
            music.playOnAwake = false;
            music.spatialBlend = 0f;
        }

        static IEnumerator FadeVolume(Action<float> set, float start, float target, float duration, AudioSource source, bool stopAtEnd)
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                set(Mathf.Lerp(start, target, t / duration));
                yield return null;
            }
            set(target);
            if (stopAtEnd) source.Stop();
        }
    }
}
