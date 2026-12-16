using TidyHero.Audio;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// A drawer (or any sliding part) the player can open and close with a click.
    /// Items placed in slots inside it are parented to it, so they ride along.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Drawer : MonoBehaviour
    {
        [SerializeField] Vector3 openOffset = new(0f, 0f, -0.35f); // local space, relative to the closed pose
        [SerializeField] float duration = 0.35f;

        static AudioClip openClip, closeClip;

        public bool IsOpen { get; private set; }

        Rigidbody body;
        Vector3 closedLocal;
        float t; // 0 = closed, 1 = open
        AudioSource source;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            closedLocal = transform.localPosition;

            source = gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(source, TidyHero.Audio.GameAudio.Bus.Sfx);
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1f;
            source.maxDistance = 12f;
            source.volume = 0.8f;
        }

        public void SetOpen(bool open)
        {
            if (open != IsOpen) Toggle();
        }

        public void Toggle()
        {
            IsOpen = !IsOpen;
            if (!openClip) { openClip = ProceduralAudio.DrawerSlide(false); closeClip = ProceduralAudio.DrawerSlide(true); }
            source.pitch = Random.Range(0.94f, 1.06f);
            source.volume = 0.8f * GameAudio.Effects;
            source.PlayOneShot(IsOpen ? openClip : closeClip);
        }

        void FixedUpdate()
        {
            float target = IsOpen ? 1f : 0f;
            if (Mathf.Approximately(t, target)) return;
            t = Mathf.MoveTowards(t, target, Time.fixedDeltaTime / Mathf.Max(0.01f, duration));
            float eased = t * t * (3f - 2f * t);
            Transform parent = transform.parent;
            Vector3 local = closedLocal + openOffset * eased;
            body.MovePosition(parent ? parent.TransformPoint(local) : local);
        }
    }
}
