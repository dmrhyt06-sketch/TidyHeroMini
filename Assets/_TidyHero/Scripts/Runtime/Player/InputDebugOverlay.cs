using UnityEngine;
using UnityEngine.InputSystem;

namespace TidyHero.Player
{
    /// <summary>
    /// F8 (Editor / development builds only): shows what the input pipeline sees, to diagnose
    /// "the player doesn't move" reports at a glance.
    /// </summary>
    public class InputDebugOverlay : MonoBehaviour
    {
        [SerializeField] FirstPersonController player;
        [SerializeField] PlayerInteractor interactor;
        bool visible;
        GUIStyle style;

        void Awake()
        {
            if (!Debug.isDebugBuild) Destroy(this);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f8Key.wasPressedThisFrame) visible = !visible;
        }

        void OnGUI()
        {
            if (!visible || !player) return;
            style ??= new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.UpperLeft, richText = true };
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var s = InputSystem.settings;
            string text =
                $"<b>Input diagnostics (F8)</b>\n" +
                $"Window focused: {Application.isFocused}\n" +
                $"Cursor: {Cursor.lockState}   Control: {player.HasControl}   Paused: {player.Paused}   Menu open: {player.ExternalUiOpen}\n" +
                $"Keyboard: {(kb == null ? "none" : kb.enabled ? "on" : "OFF")}   W: {(kb != null && kb.wKey.isPressed)}\n" +
                $"Mouse: {(mouse == null ? "none" : mouse.enabled ? "on" : "OFF")}   Delta: {(mouse != null ? mouse.delta.ReadValue().ToString("F0") : "-")}\n" +
                $"Move action: {player.Controls.Move.ReadValue<Vector2>()}  (enabled: {player.Controls.Move.enabled})\n" +
                $"Movement allowed: {player.MovementEnabled}   Look allowed: {player.LookEnabled}\n" +
                $"Interaction: {(interactor ? interactor.InteractionEnabled.ToString() : "-")}   Time scale: {Time.timeScale}\n" +
                $"Position: {player.transform.position:F1}   Crouching: {player.IsCrouching}\n" +
                $"Background behavior: {s.backgroundBehavior}\nEditor input: {s.editorInputBehaviorInPlayMode}";
            GUI.Box(new Rect(20, 120, 560, 290), text, style);
        }
    }
}
