using UnityEngine;

namespace TidyMini
{
    /// <summary>Starts a looping AudioSource at a random point so copies of one loop never sound in sync.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class LoopStart : MonoBehaviour
    {
        void Start()
        {
            var s = GetComponent<AudioSource>();
            if (s.clip == null) return;
            s.loop = true;
            s.timeSamples = Random.Range(0, s.clip.samples);
            s.Play();
        }
    }
}
