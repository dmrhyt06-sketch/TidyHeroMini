using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// Canvas and EventSystem plumbing for the code-built UI. The look itself lives in the comic kit
    /// (<see cref="ComicKit"/>, <see cref="ComicTheme"/>, <see cref="ComicShape"/>).
    /// </summary>
    public static class UiKit
    {
        /// <summary>One EventSystem with the Input System UI module (mouse, keyboard arrows/Enter/Esc).</summary>
        public static void EnsureEventSystem()
        {
            EventSystem es = EventSystem.current ? EventSystem.current : Object.FindAnyObjectByType<EventSystem>();
            if (!es)
            {
                var go = new GameObject("EventSystem", typeof(EventSystem));
                Object.DontDestroyOnLoad(go);
                es = go.GetComponent<EventSystem>();
            }
            var module = es.GetComponent<InputSystemUIInputModule>();
            if (!module) module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (!module.actionsAsset || module.move == null || module.move.action == null || module.point == null || module.point.action == null)
                module.AssignDefaultActions();
            UiSound.Prepare(); // UI sound clips once, at startup
        }

        /// <summary>Screen-space overlay canvas scaled from a 1920×1080 reference.</summary>
        public static RectTransform Canvas(string name, Transform parent, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return (RectTransform)go.transform;
        }
    }
}
