using UnityEngine;

namespace TidyHero.UI
{
    /// <summary>
    /// Drives the comic-book full-screen pass (TidyHero/ComicFullscreen) through the global
    /// _TH_ComicAmount, with a smooth fade when it is switched on or off.
    /// </summary>
    public class ComicLook : MonoBehaviour
    {
        static readonly int AmountId = Shader.PropertyToID("_TH_ComicAmount");

        [SerializeField] bool enabledOnStart = true;
        [SerializeField, Range(0f, 1f)] float strength = 1f;

        public static ComicLook Instance { get; private set; }

        public bool IsOn { get; private set; }
        float current;

        void Awake()
        {
            Instance = this;
            IsOn = enabledOnStart;
            current = IsOn ? strength : 0f;
            Shader.SetGlobalFloat(AmountId, current);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Shader.SetGlobalFloat(AmountId, 0f);
        }

        public void SetOn(bool on) => IsOn = on;

        void Update()
        {
            float target = IsOn ? strength : 0f;
            if (Mathf.Approximately(current, target)) return;
            current = Mathf.MoveTowards(current, target, Time.unscaledDeltaTime * 2f);
            Shader.SetGlobalFloat(AmountId, current);
        }
    }
}
