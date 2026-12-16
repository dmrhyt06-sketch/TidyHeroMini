using UnityEngine;

namespace TidyHero.Environment
{
    /// <summary>
    /// A hologram's slow turn and float (the emblem over the lab's analysis table). Gameplay time, so it stops with
    /// the pause menu. Added by the scene builder.
    /// </summary>
    public class HoloSpin : MonoBehaviour
    {
        [SerializeField] float degreesPerSecond = 14f;
        [SerializeField] float bobHeight = 0.03f;
        [SerializeField] float bobSeconds = 4.5f;

        Vector3 basePosition;

        void Awake() => basePosition = transform.localPosition;

        void Update()
        {
            transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World);
            transform.localPosition = basePosition + Vector3.up * (Mathf.Sin(Time.time * (2f * Mathf.PI / bobSeconds)) * bobHeight);
        }
    }
}
