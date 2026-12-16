using UnityEngine;

namespace TidyMini
{
    /// <summary>
    /// First-person walk / run / look. Footsteps play by distance walked (trigger: Movement) and
    /// change with the floor under the player (carpet or hard floor); running makes them faster and
    /// louder (trigger: Speed).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        public Transform cameraPivot;
        public float walkSpeed = 3.0f;
        public float runSpeed = 5.2f;
        public float mouseSensitivity = 2.0f;
        public float walkStride = 0.72f;
        public float runStride = 1.0f;

        /// <summary>Set by the interactor while the player rotates a held item.</summary>
        [System.NonSerialized] public bool lookLocked;

        // Autotest input (used only by MiniGame's -autotest run).
        [System.NonSerialized] public Vector2 testMove;
        [System.NonSerialized] public bool testRun;

        CharacterController cc;
        float pitch, yaw, verticalSpeed, strideLeft;
        float airTime;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            yaw = transform.eulerAngles.y;
        }

        void Update()
        {
            var game = MiniGame.I;
            if (game == null || !game.Playing) return;

            if (!lookLocked)
            {
                yaw += Input.GetAxisRaw("Mouse X") * mouseSensitivity;
                pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * mouseSensitivity, -85f, 85f);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }

            var input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")) + testMove;
            input = Vector2.ClampMagnitude(input, 1f);
            bool running = (Input.GetKey(KeyCode.LeftShift) || testRun) && input.y > 0.1f;
            float speed = running ? runSpeed : walkSpeed;

            Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;
            if (cc.isGrounded) verticalSpeed = -1f;
            else verticalSpeed -= 9.81f * Time.deltaTime;
            move.y = verticalSpeed;

            Vector3 before = transform.position;
            cc.Move(move * Time.deltaTime);
            Vector3 delta = transform.position - before;
            delta.y = 0f;

            if (cc.isGrounded)
            {
                if (airTime > 0.25f) Footstep(running, 1.1f); // landing after a real fall
                airTime = 0f;
                strideLeft -= delta.magnitude;
                if (strideLeft <= 0f)
                {
                    Footstep(running, 1f);
                    strideLeft = running ? runStride : walkStride;
                }
                if (input.sqrMagnitude < 0.01f) strideLeft = Mathf.Min(strideLeft, 0.25f); // first step comes quickly
            }
            else airTime += Time.deltaTime;
        }

        void Footstep(bool running, float boost)
        {
            var lib = SoundLibrary.I;
            if (lib == null) return;
            bool carpet = false;
            if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var hit, 1f,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                var s = hit.collider.GetComponentInParent<Surface>();
                carpet = s != null && s.carpet;
            }
            float volume = (running ? 0.85f : 0.55f) * boost * (carpet ? 0.8f : 1f);
            float p = Random.Range(0.94f, 1.06f) * (running ? 1.04f : 1f);
            lib.Play2D(carpet ? "step_carpet" : "step_hard", lib.sfx, volume, p);
        }

        public void ResetLook(float newYaw)
        {
            yaw = newYaw;
            pitch = 0f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            cameraPivot.localRotation = Quaternion.identity;
        }
    }
}
