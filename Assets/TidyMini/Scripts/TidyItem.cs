using UnityEngine;

namespace TidyMini
{
    /// <summary>
    /// One piece of hero gear. Belongs to one hero; its material picks the pickup and impact sounds.
    /// Impact sound volume follows the hit speed (trigger: Collision).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class TidyItem : MonoBehaviour
    {
        public Hero hero;
        public ItemMaterial material;
        public string displayName = "Item";
        [Tooltip("Half of the item's height when it stands upright on a shelf.")]
        public float halfHeight = 0.1f;

        public bool Placed { get; private set; }

        Rigidbody body;
        Collider[] colliders;
        float lastHit = -1f;
        string hitKey, pickKey;

        public Rigidbody Body => body;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>();
            hitKey = "hit_" + HeroInfo.Key(material);
            pickKey = "pick_" + HeroInfo.Key(material);
        }

        public string PickKey => pickKey;

        /// <summary>Held in the hands: no physics, no collisions.</summary>
        public void SetHeld(bool held)
        {
            body.isKinematic = held;
            foreach (var c in colliders) c.enabled = !held;
            if (!held) lastHit = Time.time; // no impact sound from the release itself
        }

        /// <summary>Put on a stand for good.</summary>
        public void SetPlaced(Transform slot)
        {
            Placed = true;
            body.isKinematic = true;
            transform.SetParent(slot, false);
            transform.localRotation = Quaternion.identity;
            transform.localPosition = new Vector3(0f, halfHeight + 0.005f, 0f);
            foreach (var c in colliders) c.enabled = true;
        }

        void OnCollisionEnter(Collision c)
        {
            if (Placed || body.isKinematic) return;
            var lib = SoundLibrary.I;
            if (lib == null || Time.timeSinceLevelLoad < 1f) return;

            float v = c.relativeVelocity.magnitude;
            if (v < 0.8f || Time.time - lastHit < 0.12f) return;
            lastHit = Time.time;

            float volume = Mathf.Lerp(0.15f, 1f, Mathf.InverseLerp(0.8f, 6f, v));
            float pitch = Random.Range(0.93f, 1.07f) * Mathf.Lerp(1.05f, 0.95f, Mathf.InverseLerp(0.8f, 6f, v));
            Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
            lib.PlayAt(hitKey, p, lib.sfx, volume, pitch, 1.2f, 25f);
        }
    }
}
