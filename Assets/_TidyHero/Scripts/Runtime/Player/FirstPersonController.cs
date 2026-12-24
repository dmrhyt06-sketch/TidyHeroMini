using UnityEngine;

namespace TidyHero.Player
{
    /// <summary>
    /// WASD movement and mouse look on a CharacterController. No player model.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] Transform cameraPivot;   // pitch rotates this
        [SerializeField] Transform cameraTransform; // shake offsets this

        [Header("Movement")]
        [SerializeField] float walkSpeed = 3.2f;
        [SerializeField] float sprintSpeed = 5.2f;
        [SerializeField] float acceleration = 12f;
        [SerializeField] float gravity = -20f;
        [SerializeField] float pushStrength = 1.2f;

        [Header("Crouch (hold Ctrl)")]
        [SerializeField] float crouchHeight = 1.05f;
        [SerializeField] float crouchSpeed = 1.9f;
        [SerializeField] float crouchTransition = 10f;

        [Header("Look")]
        [SerializeField] float lookSensitivity = 0.08f;
        [SerializeField] float maxPitch = 85f;

        /// <summary>Mouse-look degrees per pixel (Settings → Controls scales the serialized default).</summary>
        public float LookSensitivity { get => lookSensitivity; set => lookSensitivity = Mathf.Max(0.001f, value); }
        /// <summary>The serialized sensitivity, before any player setting.</summary>
        public float DefaultLookSensitivity { get; private set; }
        public bool InvertY { get; set; }

        public PlayerControls Controls { get; private set; }
        public CharacterController Character { get; private set; }
        public Transform CameraTransform => cameraTransform;

        public bool MovementEnabled { get; set; } = true;
        /// <summary>Scales walk, sprint and crouch speed (Super Speed upgrade).</summary>
        public float SpeedMultiplier { get; set; } = 1f;
        public bool LookEnabled { get; set; } = true;
        /// <summary>Set by the interactor while the player rotates a held object.</summary>
        public bool LookSuppressed { get; set; }
        /// <summary>Frame on which a click was used to re-lock the cursor (so it doesn't also grab).</summary>
        public int CursorLockedFrame { get; private set; } = -1;

        /// <summary>The player pressed Esc (cursor free, "click to continue").</summary>
        public bool Paused { get; private set; }

        /// <summary>
        /// The player is in control: not paused and no menu open. Deliberately NOT tied to
        /// Cursor.lockState — the Editor drops the cursor lock on its own (Game view loses focus,
        /// Play started while another window was in front…), which used to freeze walking and looking.
        /// </summary>
        public bool HasControl => !Paused && !externalUiOpen;

        /// <summary>
        /// A menu (e.g. the developer event menu) owns the mouse: the cursor stays free and clicks
        /// don't re-lock it. Look, move and interaction pause because the cursor is unlocked.
        /// </summary>
        public bool ExternalUiOpen
        {
            get => externalUiOpen;
            set
            {
                if (externalUiOpen == value) return;
                externalUiOpen = value;
                SetCursorLocked(!value);
                if (!value) CursorLockedFrame = Time.frameCount; // the closing click must not grab
            }
        }
        bool externalUiOpen;

        Vector3 velocity;
        float yaw, pitch;
        float standHeight, standEyeY, height;

        public bool IsCrouching { get; private set; }

        void Awake()
        {
            Character = GetComponent<CharacterController>();
            // Player layer: the body walks straight through loose items (Item layer, see ItemPhysics).
            gameObject.layer = TidyHero.Tidy.ItemPhysics.PlayerLayer;
            standHeight = height = Character.height;
            standEyeY = cameraPivot ? cameraPivot.localPosition.y : 1.65f;
            Controls = new PlayerControls();
            yaw = transform.eulerAngles.y;
            DefaultLookSensitivity = lookSensitivity;
        }

        void OnEnable() => Controls.Enable();
        void OnDisable() => Controls.Disable();
        void OnDestroy() => Controls.Dispose();

        // A menu opened in Awake (title screen) keeps the cursor free.
        void Start() => SetCursorLocked(!externalUiOpen);

        /// <summary>Leaves the Esc pause (the pause menu's Resume): cursor locked, control back.</summary>
        public void Resume()
        {
            if (!Paused) return;
            Paused = false;
            if (!externalUiOpen) SetCursorLocked(true);
            CursorLockedFrame = Time.frameCount;
        }

        void Update()
        {
            KeepInputAlive();
            Controls.Tick(MoveInput, MovementEnabled && HasControl);
            HandleCursor();
            HandleLook();
            HandleCrouch();
            HandleMove();
        }

        void HandleCrouch()
        {
            bool want = MovementEnabled && HasControl && Character.enabled && Controls.CrouchActive;
            // Don't stand up into a shelf or table.
            if (!want && IsCrouching && height < standHeight - 0.01f)
            {
                float r = Character.radius * 0.9f;
                Vector3 top = transform.position + Vector3.up * (height - r);
                foreach (RaycastHit hit in Physics.SphereCastAll(top, r, Vector3.up, standHeight - height + 0.05f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.transform.IsChildOf(transform) || hit.rigidbody && !hit.rigidbody.isKinematic) continue;
                    want = true;
                    break;
                }
            }
            IsCrouching = want;

            float target = want ? crouchHeight : standHeight;
            if (Mathf.Abs(height - target) < 0.001f) return;
            height = Mathf.MoveTowards(height, target, crouchTransition * Time.deltaTime * (standHeight - crouchHeight) * 0.6f);
            Character.height = height;
            Character.center = new Vector3(0f, height * 0.5f, 0f);
            if (cameraPivot)
            {
                Vector3 p = cameraPivot.localPosition;
                cameraPivot.localPosition = new Vector3(p.x, standEyeY - (standHeight - height), p.z);
            }
        }

        void HandleCursor()
        {
            if (externalUiOpen) return;
            // Skip the frame a menu closed on, so the Esc that closed it doesn't also pause.
            if (!Paused && Controls.Pause.WasPressedThisFrame() && CursorLockedFrame != Time.frameCount)
            {
                Paused = true;
                SetCursorLocked(false);
                // Input also reaches the game while the Editor is in the background (input settings:
                // IgnoreFocus), so an Esc typed in another window pauses too. Logged to tell them apart.
                Debug.Log($"[TidyHero] Paused by Esc (game focused: {Application.isFocused}, frame {Time.frameCount})");
            }
            else if (Paused && Controls.Grab.WasPressedThisFrame())
            {
                Paused = false;
                SetCursorLocked(true);
                CursorLockedFrame = Time.frameCount;
            }
            // Self-heal: something else released the cursor (Editor focus change). Take it back
            // as soon as the game has focus again — no click needed, control never stops.
            else if (!Paused && Cursor.lockState != CursorLockMode.Locked && GameHasFocus())
                SetCursorLocked(true);
        }

        /// <summary>In the Editor: the Game view is the focused window (so we don't grab the mouse from the Inspector).</summary>
        static bool GameHasFocus()
        {
#if UNITY_EDITOR
            var w = UnityEditor.EditorWindow.focusedWindow;
            return w && w.GetType().Name == "GameView";
#else
            return Application.isFocused;
#endif
        }

        /// <summary>
        /// Self-heal: the Input System disables keyboard/mouse while the game is unfocused and can leave
        /// them disabled after focus returns (seen in the Editor). With the window focused, make sure the
        /// devices and our actions are on again.
        /// </summary>
        void KeepInputAlive()
        {
            if (!Application.isFocused) return;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (kb != null && !kb.enabled) UnityEngine.InputSystem.InputSystem.EnableDevice(kb);
            if (mouse != null && !mouse.enabled) UnityEngine.InputSystem.InputSystem.EnableDevice(mouse);
            if (isActiveAndEnabled && !Controls.Move.enabled && !Controls.Rebinding) Controls.Enable();
        }

        public void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
            // Locking warps the cursor to the screen center; that jump would read as a huge mouse
            // move and spin the camera into a wall. Ignore the next few frames of mouse delta.
            if (locked) ignoreLookFrames = 3;
        }

        int ignoreLookFrames;

        void HandleLook()
        {
            if (!LookEnabled || LookSuppressed || !HasControl) { stickHeld = 0f; return; }

            bool stick = StickLook();
            Vector2 raw = Controls.Look.ReadValue<Vector2>();
            // Fallback: if the action is silent but the mouse is moving, read the mouse directly.
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (raw == Vector2.zero && mouse != null) raw = mouse.delta.ReadValue();
            if (ignoreLookFrames > 0) { ignoreLookFrames--; if (stick) ApplyRotation(); return; }
            if (raw.sqrMagnitude > 300f * 300f) { if (stick) ApplyRotation(); return; } // cursor warp / focus jump, not a real flick
            Vector2 delta = raw * lookSensitivity;
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - (InvertY ? -delta.y : delta.y), -maxPitch, maxPitch);
            ApplyRotation();
        }

        // Right stick look: response curve (fine aim near the centre) + a ramp while held at full tilt (quick turns).
        const float StickYawSpeed = 190f, StickPitchSpeed = 130f, StickCurve = 1.8f, StickRampDelay = 0.18f, StickRampTime = 0.5f, StickRampGain = 0.75f;
        float stickHeld;

        /// <summary>Gamepad look this frame (degrees from <see cref="GameInput.StickSpeed"/>, invert Y respected). True if it turned.</summary>
        bool StickLook()
        {
            // LT + right stick turns the held item (PlayerInteractor sets LookSuppressed one frame later: no camera jump).
            if (HoldsItem && Controls.Rotate.IsPressed()) { stickHeld = 0f; return false; }
            Vector2 s = Controls.LookStick.ReadValue<Vector2>();
            float m = s.magnitude;
            if (m < 0.001f) { stickHeld = 0f; return false; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            stickHeld = m > 0.92f ? stickHeld + dt : 0f;
            float ramp = 1f + StickRampGain * Mathf.Clamp01((stickHeld - StickRampDelay) / StickRampTime);
            float k = Mathf.Pow(Mathf.Clamp01(m), StickCurve) / m * ramp * GameInput.StickSpeed * dt;
            yaw += s.x * k * StickYawSpeed;
            float dy = s.y * k * StickPitchSpeed;
            pitch = Mathf.Clamp(pitch - (InvertY ? -dy : dy), -maxPitch, maxPitch); // stick up = look up (like the mouse)
            return true;
        }

        /// <summary>Set by <see cref="PlayerInteractor"/>: something is in the hands (LT + stick then turns it).</summary>
        public bool HoldsItem { get; set; }

        /// <summary>Test hook: seconds the right stick has been held at full tilt.</summary>
        public float StickHeldSeconds => stickHeld;

        void ApplyRotation()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cameraPivot) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void HandleMove()
        {
            if (!Character.enabled) return;

            Vector2 input = MoveInput;
            input = Vector2.ClampMagnitude(input, 1f);
            float speed = (IsCrouching ? crouchSpeed : (Controls.SprintActive || (Pilot && PilotSprint)) ? sprintSpeed : walkSpeed) * SpeedMultiplier;

            Vector3 wish = (transform.right * input.x + transform.forward * input.y) * speed;
            Vector3 horizontal = Vector3.Lerp(new Vector3(velocity.x, 0f, velocity.z), wish, 1f - Mathf.Exp(-acceleration * Time.deltaTime));

            if (Character.isGrounded && velocity.y < 0f) velocity.y = -2f;
            else velocity.y += gravity * Time.deltaTime;

            velocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
            Character.Move(velocity * Time.deltaTime);
        }

        /// <summary>The move keys this frame (x = strafe, y = forward); zero without control.</summary>
        public Vector2 MoveInput
        {
            get
            {
                if (!MovementEnabled || !HasControl) return Vector2.zero;
                if (Pilot) return PilotMove;
                Vector2 input = Controls.Move.ReadValue<Vector2>();
                if (input == Vector2.zero) input = DirectMove(); // fallback, see DirectMove
                return input;
            }
        }

        /// <summary>WASD/arrows straight from the keyboard, used only if the Move action reads nothing.</summary>
        static Vector2 DirectMove()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return Vector2.zero;
            float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
            float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
            return new Vector2(x, y);
        }

        /// <summary>
        /// Small positional offset for the camera: the ONE path for every camera shake (elevator ride, explosion tremble,
        /// power shakes). Scaled by the CAMERA SHAKE comfort setting (<see cref="Comfort.ShakeScale"/>).
        /// </summary>
        public void SetCameraShake(Vector3 localOffset)
        {
            float raw = localOffset.magnitude;
            localOffset *= Comfort.ShakeScale;
            if (raw > ShakeRawPeak) ShakeRawPeak = raw;
            float m = localOffset.magnitude;
            if (m > ShakePeak) ShakePeak = m;
            Haptics.Shake(m); // soft low pad rumble, same comfort scaling (OFF = none)
            if (cameraTransform) cameraTransform.localPosition = localOffset;
        }

        /// <summary>Test hooks: largest shake offset asked for / applied (m) since the test last reset them to 0.</summary>
        public float ShakeRawPeak { get; set; }
        public float ShakePeak { get; set; }

        /// <summary>Course video autopilot (editor tool CourseVideo): while true, movement comes from <see cref="PilotMove"/>
        /// (x strafe, y forward; footsteps, bob and collisions as usual) and the view from <see cref="SetLook"/>.</summary>
        public static bool Pilot;
        public static Vector2 PilotMove;
        public static bool PilotSprint;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPilot() { Pilot = false; PilotMove = Vector2.zero; PilotSprint = false; }

        /// <summary>Sets the view without moving the player (autopilot).</summary>
        public void SetLook(float newYaw, float newPitch)
        {
            yaw = newYaw;
            pitch = Mathf.Clamp(newPitch, -maxPitch, maxPitch);
            ApplyRotation();
        }

        public float Yaw => yaw;
        public float Pitch => pitch;

        /// <summary>Puts the player somewhere else, looking in the given direction (loading a save).</summary>
        public void Teleport(Vector3 position, float newYaw, float newPitch)
        {
            bool wasEnabled = Character.enabled;
            Character.enabled = false;
            transform.SetParent(null, true);
            transform.position = position;
            Character.enabled = wasEnabled;
            velocity = Vector3.zero;
            yaw = newYaw;
            pitch = Mathf.Clamp(newPitch, -maxPitch, maxPitch);
            ApplyRotation();
        }

        /// <summary>Re-read yaw from the transform (after it was moved/parented externally).</summary>
        public void SyncRotationFromTransform()
        {
            yaw = transform.eulerAngles.y;
            ApplyRotation();
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Rigidbody body = hit.rigidbody;
            if (body == null || body.isKinematic || hit.moveDirection.y < -0.3f) return;

            Vector3 push = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            body.linearVelocity = Vector3.Lerp(body.linearVelocity, push * pushStrength, 0.5f);
        }
    }
}
