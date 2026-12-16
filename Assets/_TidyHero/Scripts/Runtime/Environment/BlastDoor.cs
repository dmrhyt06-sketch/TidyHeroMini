using System.Collections.Generic;
using TidyHero.Audio;
using TidyHero.Player;
using TidyHero.Tidy;
using TidyHero.UI;
using TidyHero.Upgrades.Dog;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Environment
{
    /// <summary>
    /// The automatic blast door (armory - training). Local frame: X along the wall, Z through it. The player opens it with a
    /// click / E while looking at it (<see cref="PlayerInteractor"/>), Freckles opens it on his way through
    /// (FrecklesDog.Doors.cs). The lock ring spins and hisses, light runs along both frames' light bars, the two leaves slide
    /// into the wall; it closes by itself once nobody is near and nothing lies in the way, and turns around if someone comes.
    /// The leaves' colliders only exist while it isn't fully open. Not in the floor navmesh (VisionTrail leaves it out).
    /// Sound and effects: BlastDoor.Fx.cs.
    /// </summary>
    public partial class BlastDoor : MonoBehaviour
    {
        public enum Phase { Closed, Unlatching, Opening, Open, Closing, Latching }

        [SerializeField] Transform leafWest, leafEast;
        [SerializeField] Transform[] rings;        // lock ring halves (local Z = the lock's axis)
        [SerializeField] Renderer[] lights;        // status lights on the leaves
        [SerializeField] Transform[] sweeps;       // light runners on the frames' light bars (even: west, odd: east)
        [SerializeField] Material particleMaterial;
        [SerializeField] float halfWidth = 3f;
        [SerializeField] float height = 2.6f;
        [SerializeField] float travel = 3.24f;
        [SerializeField] float lockHeight = 1.38f;

        const float UnlatchSeconds = 0.36f, SlideSeconds = 0.95f, CloseSeconds = 1.15f, LatchSeconds = 0.3f;
        const float StayOpenSeconds = 3.5f, PlayerNear = 2.3f, DogNear = 0.85f, SlabHalf = 0.094f;

        static readonly List<BlastDoor> all = new();
        public static List<BlastDoor> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        public Phase State { get; private set; } = Phase.Closed;
        public bool IsOpen => State == Phase.Open;
        /// <summary>A click would do something (shut or on its way to it).</summary>
        public bool CanOpen => State is Phase.Closed or Phase.Closing or Phase.Latching;
        public Vector3 Center => transform.position;
        public Vector3 Normal => transform.forward;
        public Vector3 Right => transform.right;
        public float HalfWidth => halfWidth;
        // Tests
        public float Openness => u;
        public int Openings { get; private set; }
        public int Closings { get; private set; }
        public int Reopenings { get; private set; }

        FirstPersonController player;
        Camera cam;
        Collider[] leafColliders;
        Vector3 west0, east0;
        Quaternion[] ringBase;
        MaterialPropertyBlock block;
        float u, timer, quietFor, nextItemCheck;
        bool itemInWay, collidersOn = true, landed;
        readonly Collider[] hits = new Collider[2];

        static readonly Color Locked = new(1f, 0.6f, 0.2f), Unlocked = new(0.35f, 0.95f, 1f);
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseId = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            all.Add(this);
            west0 = leafWest.localPosition;
            east0 = leafEast.localPosition;
            leafColliders = new[] { leafWest.GetComponent<Collider>(), leafEast.GetComponent<Collider>() };
            ringBase = new Quaternion[rings.Length];
            for (int i = 0; i < rings.Length; i++) ringBase[i] = rings[i].localRotation;
            block = new MaterialPropertyBlock();
            SetLights(Locked, 1.1f);
            InitFx();
        }

        void Start()
        {
            player = FindAnyObjectByType<FirstPersonController>();
            if (player) cam = player.CameraTransform.GetComponent<Camera>();
        }

        void OnDestroy()
        {
            all.Remove(this);
            DestroyFx();
        }

        // ---------------- Opening and closing ----------------

        /// <summary>Opens it (or turns a closing door around). Safe to call every frame.</summary>
        public void Open()
        {
            quietFor = 0f;
            switch (State)
            {
                case Phase.Closed:
                case Phase.Latching:
                    State = Phase.Unlatching;
                    timer = 0f;
                    landed = false;
                    Openings++;
                    Play(true, 0f);
                    StartSweep(true);
                    SeamSteam(9, 1f);
                    LockSparks();
                    break;
                case Phase.Closing: // the leaves stay where they are and turn around
                    State = Phase.Opening;
                    landed = false;
                    Reopenings++;
                    Play(true, UnlatchSeconds + u * SlideSeconds);
                    StartSweep(true);
                    SetLights(Unlocked, 1.9f);
                    break;
            }
        }

        /// <summary>How far each leaf has slid (m); eased in and out over the slide.</summary>
        float Slide => u * u * (3f - 2f * u) * travel;

        /// <summary>Is there room to walk through at this spot along the wall (local X)?</summary>
        public bool IsClearAt(float x) => IsOpen || Mathf.Abs(x) + 0.5f < Slide;

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            switch (State)
            {
                case Phase.Closed:
                    if (InSlab(PlayerLocal, 0.4f)) SnapOpen();
                    break;

                case Phase.Unlatching:
                {
                    timer += dt;
                    float k = Mathf.Clamp01(timer / UnlatchSeconds);
                    SetRings(UiAnim.EaseOutBack(k, 1.2f) * 120f);
                    bool blink = timer < 0.22f && Mathf.Repeat(timer, 0.11f) < 0.055f;
                    SetLights(Color.Lerp(Locked, Unlocked, Mathf.Clamp01(timer / 0.16f)), blink ? 0.4f : 1.9f);
                    if (timer < UnlatchSeconds) break;
                    SetRings(0f); // six-fold ring: 120 degrees on looks the same, and now its halves part with the leaves
                    SeamSteam(12, 1.5f);
                    State = Phase.Opening;
                    break;
                }

                case Phase.Opening:
                    u = Mathf.MoveTowards(u, 1f, dt / SlideSeconds);
                    ApplyLeaves();
                    if (!landed && u > 0.9f) { landed = true; JambDust(); }
                    if (u >= 1f) { State = Phase.Open; quietFor = 0f; SetColliders(false); }
                    break;

                case Phase.Open:
                    quietFor = Occupied(false) ? 0f : quietFor + dt;
                    if (quietFor < StayOpenSeconds) break;
                    State = Phase.Closing;
                    Closings++;
                    SetColliders(true);
                    Play(false, 0f);
                    StartSweep(false);
                    SetLights(Color.Lerp(Locked, Unlocked, 0.35f), 1.4f);
                    break;

                case Phase.Closing:
                    if (Occupied(true)) { Open(); break; }
                    u = Mathf.MoveTowards(u, 0f, dt / CloseSeconds);
                    ApplyLeaves();
                    if (u > 0f) break;
                    State = Phase.Latching;
                    timer = 0f;
                    SeamSteam(4, 0.6f);
                    break;

                case Phase.Latching:
                {
                    timer += dt;
                    float k = Mathf.Clamp01(timer / LatchSeconds);
                    SetRings(-UiAnim.EaseOutBack(k, 1.2f) * 60f);
                    SetLights(Color.Lerp(Unlocked, Locked, k), 1.1f);
                    if (timer >= LatchSeconds) { SetRings(0f); State = Phase.Closed; }
                    break;
                }
            }
            UpdateSweep(dt);
        }

        /// <summary>Someone was put inside the shut leaves (a save made in the doorway): it makes way at once.</summary>
        void SnapOpen()
        {
            State = Phase.Open;
            u = 1f;
            quietFor = 0f;
            SetLights(Unlocked, 1.9f);
            ApplyLeaves();
            SetColliders(false);
        }

        void ApplyLeaves()
        {
            float s = Slide;
            leafWest.localPosition = west0 + Vector3.left * s;
            leafEast.localPosition = east0 + Vector3.right * s;
        }

        void SetColliders(bool on)
        {
            if (collidersOn == on) return;
            collidersOn = on;
            for (int i = 0; i < leafColliders.Length; i++) leafColliders[i].enabled = on;
        }

        void SetRings(float degrees)
        {
            Quaternion spin = Quaternion.Euler(0f, 0f, -degrees);
            for (int i = 0; i < rings.Length; i++) rings[i].localRotation = ringBase[i] * spin;
        }

        void SetLights(Color c, float gain)
        {
            block.SetColor(EmissionId, c * gain);
            block.SetColor(BaseId, Color.Lerp(c, Color.white, 0.25f));
            for (int i = 0; i < lights.Length; i++) lights[i].SetPropertyBlock(block);
        }

        // ---------------- Who is in the way ----------------

        Vector3 PlayerLocal => player ? transform.InverseTransformPoint(player.transform.position) : new Vector3(99f, 0f, 99f);

        bool InSlab(Vector3 local, float half) => Mathf.Abs(local.z) < half && Mathf.Abs(local.x) < halfWidth + 0.1f && Mathf.Abs(local.y) < height;

        /// <summary>Somebody near, or something lying in the slab. While closing only what the leaves could touch counts.</summary>
        bool Occupied(bool closing)
        {
            if (player)
            {
                Vector3 p = PlayerLocal;
                if (Mathf.Abs(p.x) < halfWidth + 0.6f && Mathf.Abs(p.y) < 3f)
                {
                    if (Mathf.Abs(p.z) < (closing ? 1f : PlayerNear)) return true;
                    if (closing && player.Character) // on the way in at speed (Super Speed): it turns around before they get here
                    {
                        float v = transform.InverseTransformDirection(player.Character.velocity).z;
                        if (p.z * v < 0f && Mathf.Abs(p.z) - Mathf.Abs(v) * 0.55f < 0.6f) return true;
                    }
                }
            }
            FrecklesDog dog = FrecklesDog.Instance;
            if (dog && dog.IsSpawned)
            {
                Vector3 d = transform.InverseTransformPoint(dog.Position);
                if (Mathf.Abs(d.x) < halfWidth + 0.5f && Mathf.Abs(d.z) < DogNear) return true;
                if (dog.PathEnters(this, out float dist, out _) && dist < 4.5f) return true;
                if (dog.CurrentBall is FrecklesDog.BallPhase.Flying or FrecklesDog.BallPhase.Resting or FrecklesDog.BallPhase.AtFeet &&
                    InSlab(transform.InverseTransformPoint(dog.BallPosition), 0.45f)) return true;
            }
            if (Time.time >= nextItemCheck)
            {
                nextItemCheck = Time.time + 0.12f;
                itemInWay = Physics.OverlapBoxNonAlloc(transform.position + Vector3.up * (height * 0.5f), new Vector3(halfWidth, height * 0.5f, SlabHalf + 0.12f),
                                                       hits, transform.rotation, 1 << ItemPhysics.ItemLayer, QueryTriggerInteraction.Ignore) > 0;
            }
            return itemInWay;
        }
    }
}
