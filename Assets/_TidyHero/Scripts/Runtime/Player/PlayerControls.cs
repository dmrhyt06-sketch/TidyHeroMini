using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TidyHero.Player
{
    /// <summary>
    /// All gameplay input in one place: keyboard + mouse AND gamepad bindings, defined in code so there is no asset to
    /// keep in sync. The player's rebinding (Settings > CONTROLS > CUSTOMIZE) is applied from PlayerPrefs on creation
    /// (<see cref="GameInput.LoadOverrides"/>). Gamepad layout (generic names):
    /// LS move, RS look, L3 sprint (toggle until the stick rests), R3 crouch (toggle), RT grab / place, B drop,
    /// LT (hold) + RS rotate the item, LT + D-pad up / down hold distance, RB next carried item, X Vine Lasso, Y Super Vision,
    /// LB Lightning Delivery (full game), A call Freckles (hold: stay), D-pad left his orb, D-pad right collection,
    /// D-pad up (hold) floor status, D-pad down stray scan, LB + RB skip tips, VIEW upgrades, START pause.
    /// Menus: A select, B back (<see cref="MenuBack"/>).
    /// F-keys (F8-F10 developer tools) stay keyboard only and are read where they are used.
    /// </summary>
    public sealed class PlayerControls : IDisposable
    {
        /// <summary>The live instance (the player's): rebinding and key labels use it.</summary>
        public static PlayerControls Active { get; private set; }

        public readonly InputAction Move;
        /// <summary>Mouse look (pixels per frame).</summary>
        public readonly InputAction Look;
        /// <summary>Right stick look (-1..1, dead zone applied); turned into degrees per second by the controller.</summary>
        public readonly InputAction LookStick;
        public readonly InputAction Sprint;
        public readonly InputAction Grab;
        public readonly InputAction Rotate;
        public readonly InputAction HoldDistance;
        /// <summary>Gamepad D-pad up / down: the held item comes closer / goes further (one wheel notch per press).</summary>
        public readonly InputAction HoldCloser, HoldFurther;
        public readonly InputAction Pause;
        /// <summary>Close / back in menus: Esc, gamepad B or START. Not rebindable.</summary>
        public readonly InputAction MenuBack;
        public readonly InputAction Album;
        public readonly InputAction Crouch;
        public readonly InputAction Upgrades;
        /// <summary>Carrying several items (Super Strength): bring the next one to the hands.</summary>
        public readonly InputAction SwitchItem;
        /// <summary>Drop the item in the hands (also when looking at another item).</summary>
        public readonly InputAction DropItem;
        /// <summary>Hero powers (Upgrades/Powers): Vine Lasso F, Lightning Delivery Q.</summary>
        public readonly InputAction VineLasso, Lightning;
        /// <summary>Super Vision's X-ray (X).</summary>
        public readonly InputAction SuperVision;
        /// <summary>Freckles (late-game dog): T = call (hold: stay / back to work), B = throw his ball.</summary>
        public readonly InputAction DogCall, DogBall;
        /// <summary>Player help (UI/Help/PlayerHelp): M = FLOOR STATUS while held, H = STRAY SCAN ping, K = skip the guided start's tips.</summary>
        public readonly InputAction FloorStatus, FindStrays, SkipTips;
        /// <summary>Demo feedback prompt: answer it (V; pad LT + VIEW, the shop ignores that VIEW press).</summary>
        public readonly InputAction Feedback;
        /// <summary>Pet Freckles while his orb is in the hand (LMB / RT throw it): E; pad RB (no carried items with the orb).</summary>
        public readonly InputAction PetWithOrb;

        readonly InputActionMap map;
        public InputActionMap Map => map;

        /// <summary>An interactive rebinding is running: the actions stay disabled (the controller must not re-enable them).</summary>
        public bool Rebinding { get; set; }

        public PlayerControls()
        {
            map = new InputActionMap("Player");

            Move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            Move.AddBinding("<Gamepad>/leftStick").WithProcessor("stickDeadzone(min=0.15,max=0.95)");

            Look = map.AddAction("Look", InputActionType.Value, "<Mouse>/delta", expectedControlLayout: "Vector2");
            LookStick = map.AddAction("LookStick", InputActionType.Value, expectedControlLayout: "Vector2");
            LookStick.AddBinding("<Gamepad>/rightStick").WithProcessor("stickDeadzone(min=0.12,max=0.95)");
            Sprint = map.AddAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            Sprint.AddBinding("<Gamepad>/leftStickPress");

            Grab = map.AddAction("Grab", InputActionType.Button, "<Mouse>/leftButton");
            Grab.AddBinding("<Keyboard>/e");
            Grab.AddBinding("<Gamepad>/rightTrigger");

            Rotate = map.AddAction("Rotate", InputActionType.Button, "<Mouse>/rightButton");
            Rotate.AddBinding("<Gamepad>/leftTrigger");
            HoldDistance = map.AddAction("HoldDistance", InputActionType.Value, "<Mouse>/scroll/y", expectedControlLayout: "Axis");
            // Pad: hold LT (rotate) and tap the D-pad up / down; the plain D-pad is FLOOR STATUS / STRAY SCAN (below).
            GameInput.EnsureComposites();
            HoldCloser = map.AddAction("HoldCloser", InputActionType.Button);
            HoldCloser.AddCompositeBinding("OneModifier").With("Modifier", "<Gamepad>/leftTrigger").With("Binding", "<Gamepad>/dpad/up");
            HoldFurther = map.AddAction("HoldFurther", InputActionType.Button);
            HoldFurther.AddCompositeBinding("OneModifier").With("Modifier", "<Gamepad>/leftTrigger").With("Binding", "<Gamepad>/dpad/down");
            Pause = map.AddAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            Pause.AddBinding("<Gamepad>/start");
            MenuBack = map.AddAction("MenuBack", InputActionType.Button, "<Keyboard>/escape");
            MenuBack.AddBinding("<Gamepad>/buttonEast");
            MenuBack.AddBinding("<Gamepad>/start");
            Album = map.AddAction("Album", InputActionType.Button, "<Keyboard>/tab");
            Album.AddBinding("<Gamepad>/dpad/right");
            Upgrades = map.AddAction("Upgrades", InputActionType.Button, "<Keyboard>/u");
            Upgrades.AddBinding("<Gamepad>/select");
            SwitchItem = map.AddAction("SwitchItem", InputActionType.Button, "<Keyboard>/r");
            SwitchItem.AddBinding("<Gamepad>/rightShoulder");
            DropItem = map.AddAction("DropItem", InputActionType.Button, "<Keyboard>/g");
            DropItem.AddBinding("<Gamepad>/buttonEast");
            Crouch = map.AddAction("Crouch", InputActionType.Button, "<Keyboard>/leftCtrl");
            Crouch.AddBinding("<Keyboard>/rightCtrl");
            Crouch.AddBinding("<Keyboard>/c");
            Crouch.AddBinding("<Gamepad>/rightStickPress");
            // E is already Grab and C Crouch: the powers sit on free keys around WASD.
            VineLasso = map.AddAction("VineLasso", InputActionType.Button, "<Keyboard>/f");
            VineLasso.AddBinding("<Gamepad>/buttonWest");
            Lightning = map.AddAction("Lightning", InputActionType.Button, "<Keyboard>/q");
            Lightning.AddBinding("<Gamepad>/leftShoulder");
            SuperVision = map.AddAction("SuperVision", InputActionType.Button, "<Keyboard>/x");
            SuperVision.AddBinding("<Gamepad>/buttonNorth");
            DogCall = map.AddAction("DogCall", InputActionType.Button, "<Keyboard>/t");
            DogCall.AddBinding("<Gamepad>/buttonSouth");
            DogBall = map.AddAction("DogBall", InputActionType.Button, "<Keyboard>/b");
            DogBall.AddBinding("<Gamepad>/dpad/left");
            // Player help (ONBOARD). Pad: D-pad up (hold) / down, unless LT is held (then the D-pad sets the hold distance);
            // skip tips = LB + RB together (both do nothing harmful on their own during the guided start).
            FloorStatus = map.AddAction("FloorStatus", InputActionType.Button, "<Keyboard>/m");
            FloorStatus.AddCompositeBinding(GameInput.ButtonUnless).With("Button", "<Gamepad>/dpad/up").With("Blocker", "<Gamepad>/leftTrigger");
            FindStrays = map.AddAction("FindStrays", InputActionType.Button, "<Keyboard>/h");
            FindStrays.AddCompositeBinding(GameInput.ButtonUnless).With("Button", "<Gamepad>/dpad/down").With("Blocker", "<Gamepad>/leftTrigger");
            SkipTips = map.AddAction("SkipTips", InputActionType.Button, "<Keyboard>/k");
            SkipTips.AddCompositeBinding("OneModifier").With("Modifier", "<Gamepad>/leftShoulder").With("Binding", "<Gamepad>/rightShoulder");
            Feedback = map.AddAction("Feedback", InputActionType.Button, "<Keyboard>/v");
            Feedback.AddCompositeBinding("OneModifier").With("Modifier", "<Gamepad>/leftTrigger").With("Binding", "<Gamepad>/select");
            PetWithOrb = map.AddAction("PetWithOrb", InputActionType.Button, "<Keyboard>/e");
            PetWithOrb.AddBinding("<Gamepad>/rightShoulder");

            GameInput.LoadOverrides(map);
            Active = this;
            GameInput.MarkChanged(); // labels follow this instance's bindings
        }

        public void Enable() => map.Enable();
        public void Disable() => map.Disable();

        public void Dispose()
        {
            if (Active == this) Active = null;
            map.Dispose();
        }

        // ------------------------------------------------------------ hold vs toggle

        bool sprintLatch, crouchLatch;

        /// <summary>Sprint this frame: Shift held, or L3 clicked (stays on until the left stick rests).</summary>
        public bool SprintActive { get; private set; }
        /// <summary>Crouch this frame: Ctrl / C held, or R3 clicked (toggle).</summary>
        public bool CrouchActive { get; private set; }

        /// <summary>Once per frame from the controller (before movement), with the move input of this frame.</summary>
        public void Tick(Vector2 move, bool control)
        {
            if (!control) { sprintLatch = false; SprintActive = false; CrouchActive = crouchLatch; return; }
            if (Sprint.WasPressedThisFrame() && FromGamepad(Sprint)) sprintLatch = !sprintLatch;
            if (move.sqrMagnitude < 0.04f) sprintLatch = false;
            SprintActive = sprintLatch || HeldNotByPad(Sprint);

            if (Crouch.WasPressedThisFrame())
            {
                if (FromGamepad(Crouch)) crouchLatch = !crouchLatch;
                else crouchLatch = false; // a keyboard crouch takes over
            }
            CrouchActive = crouchLatch || HeldNotByPad(Crouch);
        }

        static bool FromGamepad(InputAction a) => a.activeControl != null && a.activeControl.device is Gamepad;
        static bool HeldNotByPad(InputAction a) => a.IsPressed() && !FromGamepad(a);

        /// <summary>Hold distance steps this frame: the wheel (any sign / size) or one D-pad notch (+1 closer, -1 further).</summary>
        public float ReadZoom()
        {
            float s = HoldDistance.ReadValue<float>();
            if (Mathf.Abs(s) > 0.01f) return s;
            if (HoldCloser.WasPressedThisFrame()) return 1f;
            if (HoldFurther.WasPressedThisFrame()) return -1f;
            return 0f;
        }

        /// <summary>The action of this name (rebinding rows), or null.</summary>
        public InputAction Find(string name) => map.FindAction(name);
    }
}
