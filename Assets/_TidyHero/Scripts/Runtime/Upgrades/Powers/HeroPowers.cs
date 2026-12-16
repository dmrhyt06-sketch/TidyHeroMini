using TidyHero.Audio;
using TidyHero.Feedback;
using TidyHero.Player;
using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;

namespace TidyHero.Upgrades
{
    /// <summary>The activated hero powers (HUD bar order).</summary>
    public enum PowerKind { Vine, Lightning, Vision }

    /// <summary>
    /// Activated hero powers bought in the upgrade shop: Vine Lasso (F, Grove), Lightning Delivery (Q, Spark)
    /// and Super Vision's X-ray (X). Each use gets its own effect, sound, a comic word burst (SNAG! ZAP! SEE-THRU!) and a
    /// small camera kick. Powers only work in gameplay
    /// (<see cref="FirstPersonController.HasControl"/>, not during the ride, menus, shop or album).
    /// One file per power (HeroPowers.*.cs); levels and numbers come from <see cref="UpgradeCatalog"/>.
    /// Created by <see cref="UpgradeSystem"/> (no scene wiring).
    /// </summary>
    public partial class HeroPowers : MonoBehaviour
    {
        const int PowerCount = 3;

        public static HeroPowers Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        /// <summary>
        /// Scales camera shake and FOV kicks (1 = default, 0 = none). Kept small on purpose; a future
        /// "reduce motion" setting can set it.
        /// </summary>
        public static float CameraMotion = 1f;

        FirstPersonController player;
        PlayerInteractor interactor;
        HudController hud;
        UpgradeShop shop;
        Camera cam;
        PowerFx fx;
        PowerBar bar;

        AudioSource[] voices;
        int nextVoice;
        AudioClip whipClip, popClip, zapClip, fizzleClip, notReadyClip;

        // Next time each power is ready (Time.time).
        readonly float[] readyAt = new float[PowerCount];
        readonly float[] cooldownOf = new float[PowerCount];
        float lastToastAt = -10f;

        public void Init(FirstPersonController player, PlayerInteractor interactor, HudController hud, UpgradeShop shop)
        {
            Instance = this;
            this.player = player;
            this.interactor = interactor;
            this.hud = hud;
            this.shop = shop;
            cam = player ? player.CameraTransform.GetComponent<Camera>() : Camera.main;

            FeedbackService feedback = FindAnyObjectByType<FeedbackService>();
            fx = new PowerFx(transform, feedback ? feedback.ParticleMaterial : null);

            voices = new AudioSource[4];
            for (int i = 0; i < voices.Length; i++)
            {
                AudioSource s = gameObject.AddComponent<AudioSource>();
                TidyHero.Audio.GameAudio.Route(s, TidyHero.Audio.GameAudio.Bus.Sfx);
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                voices[i] = s;
            }
            whipClip = ProceduralAudio.VineWhip();
            popClip = ProceduralAudio.VinePop();
            zapClip = ProceduralAudio.Zap();
            fizzleClip = ProceduralAudio.Fizzle();
            notReadyClip = ProceduralAudio.PowerNotReady();

            bar = new PowerBar(this);
            HeroProgress.Changed += OnLevelsChanged;
            OnLevelsChanged();
            if (interactor) interactor.Dropped += OnItemDropped;
            InitVision();
        }

        void OnDestroy()
        {
            HeroProgress.Changed -= OnLevelsChanged;
            if (interactor) interactor.Dropped -= OnItemDropped;
            if (Instance == this) Instance = null;
        }

        void OnDisable()
        {
            // Never leave a kick behind (scene unload, quitting mid-jump).
            if (player) player.SetCameraShake(Vector3.zero);
            if (fovKicking && cam) cam.fieldOfView = baseFov;
            fovKicking = false;
            ResetVision(); // the X-ray globals outlive Play mode in the Editor
        }

        void OnItemDropped(TidyItem item, TidySpot spot)
        {
            if (spot && visionOn) EndVision(true); // put in place: Super Vision did its job
        }

        public static UpgradeId IdOf(PowerKind k) => k switch
        {
            PowerKind.Vine => UpgradeId.VineLasso,
            PowerKind.Lightning => UpgradeId.Lightning,
            _ => UpgradeId.Vision,
        };

        // Levels cached on change (HeroProgress.Level builds a string key: not every frame).
        readonly int[] levels = new int[PowerCount];

        public int Level(PowerKind k) => levels[(int)k];

        void OnLevelsChanged()
        {
            // HeroProgress.Changed also fires for every credit earned: only a real level change touches the bar.
            bool changed = false;
            for (int i = 0; i < levels.Length; i++)
            {
                int l = HeroProgress.Level(IdOf((PowerKind)i));
                if (l != levels[i]) { levels[i] = l; changed = true; }
            }
            if (!changed && barBuilt) return;
            barBuilt = true;
            bar?.Rebuild();
        }

        bool barBuilt;

        /// <summary>Gameplay with the player in control: no ride, menu, shop, album or finish screen.</summary>
        public bool InGameplay =>
            player && player.MovementEnabled && player.HasControl && interactor && interactor.InteractionEnabled
            && !(shop && shop.IsOpen) && !RunSession.FinishScreenOpen;

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateVines(dt);
            UpdateFlight(dt);
            UpdateVision(dt);
            UpdateFeel();
            bar.Tick(InGameplay);

            if (!InGameplay) return;
            PlayerControls c = player.Controls;
            if (c.VineLasso.WasPressedThisFrame()) Use(PowerKind.Vine);
            if (c.Lightning.WasPressedThisFrame()) Use(PowerKind.Lightning);
            if (c.SuperVision.WasPressedThisFrame()) Use(PowerKind.Vision);
        }

        /// <summary>
        /// Tries a power (key press, or tests). Not bought = nothing; recharging = a soft tick and a shake on the bar.
        /// A power hidden in this build (demo: Vine F, Lightning Q, <see cref="UpgradeDef.FullVersionOnly"/>) reads level 0
        /// (<see cref="HeroProgress.Level"/>), so its key does nothing at all: no toast, no cooldown, no badge.
        /// </summary>
        public bool Use(PowerKind kind)
        {
            int level = Level(kind);
            if (level <= 0 || !InGameplay) return false;
            if (!IsReady(kind))
            {
                Play(notReadyClip, 0.5f, 1f);
                bar.Deny(kind);
                return false;
            }
            bool used = kind switch
            {
                PowerKind.Vine => TryVine(level),
                PowerKind.Lightning => TryLightning(level),
                _ => TryVision(level),
            };
            // The zapped item is on its way to its spot: the X-ray has done its job.
            if (used && kind == PowerKind.Lightning && visionOn) EndVision(true);
            if (used)
            {
                Uses[(int)kind]++;
                Debug.Log($"[TidyHero] Power used: {kind} (level {level})");
            }
            return used;
        }

        /// <summary>Times each power was used this session (tests).</summary>
        public readonly int[] Uses = new int[PowerCount];

        /// <summary>Ready to use.</summary>
        public bool IsReady(PowerKind kind) => Time.time >= readyAt[(int)kind];

        void StartCooldown(PowerKind kind, float seconds)
        {
            readyAt[(int)kind] = Time.time + seconds;
            cooldownOf[(int)kind] = Mathf.Max(0.01f, seconds);
        }

        /// <summary>0 = ready, 1 = just used (for the HUD sweep).</summary>
        public float Cooldown01(PowerKind kind)
        {
            int i = (int)kind;
            return Mathf.Clamp01((readyAt[i] - Time.time) / Mathf.Max(0.01f, cooldownOf[i]));
        }

        /// <summary>Developer / tests: every power ready now.</summary>
        public void ResetCooldowns()
        {
            for (int i = 0; i < readyAt.Length; i++) readyAt[i] = 0f;
        }

        // ---------------- Shared helpers ----------------

        Vector3 Eye => cam ? cam.transform.position : player.transform.position + Vector3.up * 1.6f;

        /// <summary>Where the right hand is (lower right of the view, like the held item).</summary>
        Vector3 HandPoint
        {
            get
            {
                Transform t = cam.transform;
                return t.position + t.right * 0.26f - t.up * 0.2f + t.forward * 0.45f;
            }
        }

        /// <summary>Everything that is not a loose item or the player: walls, floors, furniture, fixtures.</summary>
        static int StaticMask => ~((1 << ItemPhysics.ItemLayer) | (1 << ItemPhysics.PlayerLayer) | (1 << 31));

        void Play(AudioClip clip, float volume, float pitch)
        {
            if (!clip) return;
            AudioSource s = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;
            s.pitch = pitch;
            s.volume = GameAudio.Effects;
            s.PlayOneShot(clip, volume);
        }

        void Toast(string text, float seconds = 2.2f)
        {
            if (!hud) return;
            lastToastAt = Time.unscaledTime;
            hud.Toast(text, seconds, HudController.MessageStyle.Caption);
        }

        /// <summary>The comic word, a little in front of the player and to the side, readable at once.</summary>
        void Word(string word, int style, Vector3? at = null)
        {
            if (!hud) return;
            Transform t = cam.transform;
            Vector3 p = at ?? t.position + t.forward * 2.3f + t.right * 0.85f + t.up * 0.4f;
            hud.ComicPop(p, word, style, 0f);
        }

        // ---------------- Camera feel (subtle) ----------------

        float shakeUntil, shakeTime, shakeAmp;
        bool shaking;
        float fovUntil, fovTime, fovAmount, baseFov;
        bool fovKicking;

        void Shake(float amplitude, float seconds)
        {
            shakeAmp = amplitude * CameraMotion;
            shakeTime = seconds;
            shakeUntil = Time.time + seconds;
            shaking = shakeAmp > 0f;
        }

        void KickFov(float degrees, float seconds)
        {
            float motion = CameraMotion * TidyHero.Player.Comfort.FovKickScale; // CAMERA SHAKE comfort setting (shakes are scaled in SetCameraShake)
            if (!cam || motion <= 0f) return;
            if (!fovKicking) baseFov = cam.fieldOfView;
            fovKicking = true;
            fovAmount = degrees * motion;
            fovTime = seconds;
            fovUntil = Time.time + seconds;
        }

        void UpdateFeel()
        {
            if (shaking)
            {
                float left = shakeUntil - Time.time;
                if (left <= 0f || !player.HasControl) { shaking = false; player.SetCameraShake(Vector3.zero); }
                else
                {
                    float k = left / shakeTime;
                    float s = Time.time * 38f;
                    player.SetCameraShake(new Vector3(Mathf.PerlinNoise(s, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, s) - 0.5f, 0f) * (2f * shakeAmp * k * k));
                }
            }
            if (fovKicking && cam)
            {
                float left = fovUntil - Time.time;
                // Also ends on pause: the Settings screen may set a new FOV, which a late restore would overwrite.
                if (left <= 0f || !player.HasControl) { fovKicking = false; cam.fieldOfView = baseFov; }
                else
                {
                    float k = 1f - left / fovTime;               // 0..1
                    float env = k < 0.18f ? k / 0.18f : 1f - (k - 0.18f) / 0.82f; // snap out, ease back
                    cam.fieldOfView = baseFov + fovAmount * Mathf.SmoothStep(0f, 1f, env);
                }
            }
        }
    }
}
