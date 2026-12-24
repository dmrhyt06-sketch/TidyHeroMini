using TidyHero.Audio;
using UnityEngine;

namespace TidyHero.Feedback
{
    /// <summary>
    /// Course build: an item the player dropped or threw thuds when it hits something (trigger: Collision). Volume and pitch
    /// follow the hit speed. Lives on the item for a few seconds after the drop only, so the resting heap stays silent.
    /// 3D one-shots from a small pool routed to the mixer's SFX group.
    /// </summary>
    public class ItemImpactSound : MonoBehaviour
    {
        const float Life = 4f, MinSpeed = 1.2f, MaxSpeed = 7f;
        const int PoolSize = 6;

        static AudioSource[] pool;
        static int next;
        static AudioClip clip;

        float until, lastHit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pool = null;
            next = 0;
            clip = null;
        }

        /// <summary>Arms the item for <see cref="Life"/> seconds.</summary>
        public static void Arm(Component item, AudioClip thud)
        {
            if (!item) return;
            clip = thud;
            var s = item.GetComponent<ItemImpactSound>();
            if (!s) s = item.gameObject.AddComponent<ItemImpactSound>();
            s.until = Time.time + Life;
            s.lastHit = Time.time; // no thud from the release itself
            s.enabled = true;
        }

        void Update()
        {
            if (Time.time > until) enabled = false;
        }

        void OnCollisionEnter(Collision c)
        {
            if (!enabled || clip == null || Time.time - lastHit < 0.12f) return;
            float v = c.relativeVelocity.magnitude;
            if (v < MinSpeed) return;
            lastHit = Time.time;
            float k = Mathf.InverseLerp(MinSpeed, MaxSpeed, v);
            Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
            // Our own Foley: hit takes; a hard landing (top quarter of the speed range) gets a crack take on top.
            AudioClip own = OwnFoley.Pick(OwnFoley.ItemHit);
            if (own)
            {
                Play(p, Mathf.Lerp(0.2f, 0.8f, k) * GameAudio.Effects, Mathf.Lerp(1.08f, 0.92f, k) * Random.Range(0.95f, 1.05f), own);
                if (k > 0.75f) OwnFoley.PlayAt(OwnFoley.Pick(OwnFoley.ItemCrack), p, 0.5f * k, 0.05f, 1.2f);
            }
            else Play(p, Mathf.Lerp(0.15f, 0.7f, k) * GameAudio.Effects, Mathf.Lerp(1.15f, 0.85f, k) * Random.Range(0.94f, 1.06f), clip);
        }

        static void Play(Vector3 p, float volume, float pitch, AudioClip take)
        {
            if (pool == null)
            {
                var root = new GameObject("Item Impact Voices");
                DontDestroyOnLoad(root);
                pool = new AudioSource[PoolSize];
                for (int i = 0; i < PoolSize; i++)
                {
                    var go = new GameObject("Voice " + i);
                    go.transform.SetParent(root.transform, false);
                    var s = go.AddComponent<AudioSource>();
                    GameAudio.Route(s, GameAudio.Bus.Sfx);
                    s.playOnAwake = false;
                    s.spatialBlend = 1f;
                    s.rolloffMode = AudioRolloffMode.Logarithmic;
                    s.minDistance = 1.2f;
                    s.maxDistance = 25f;
                    s.dopplerLevel = 0f;
                    pool[i] = s;
                }
            }
            var src = pool[next];
            next = (next + 1) % PoolSize;
            if (!src) return;
            src.transform.position = p;
            src.pitch = pitch;
            src.volume = volume;
            src.clip = take;
            src.Play();
        }
    }
}
