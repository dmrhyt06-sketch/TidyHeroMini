using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace TidyMini
{
    /// <summary>
    /// Every clip of the game by key (filled by TidyMini > Build Scene), the mixer groups,
    /// and a small pool of AudioSources for one-shot sounds (2D or 3D).
    /// </summary>
    public class SoundLibrary : MonoBehaviour
    {
        [System.Serializable]
        public class Entry
        {
            public string key;
            public AudioClip[] clips;
        }

        public static SoundLibrary I { get; private set; }

        public AudioMixer mixer;
        public AudioMixerGroup music, sfx, ambience;
        public Entry[] entries;

        const int PoolSize = 32;
        readonly Dictionary<string, AudioClip[]> map = new Dictionary<string, AudioClip[]>();
        readonly Dictionary<string, int> lastIndex = new Dictionary<string, int>();
        readonly Dictionary<string, int> playCounts = new Dictionary<string, int>();
        AudioSource[] pool;
        int next;

        public IReadOnlyDictionary<string, int> PlayCounts => playCounts;

        void Awake()
        {
            I = this;
            map.Clear();
            if (entries != null)
                foreach (var e in entries)
                    if (e != null && !string.IsNullOrEmpty(e.key)) map[e.key] = e.clips;

            pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("OneShot " + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.dopplerLevel = 0f;
                pool[i] = s;
            }
        }

        public AudioClip[] Get(string key)
        {
            return map.TryGetValue(key, out var c) ? c : null;
        }

        /// <summary>A random clip of the key, never the same one twice in a row.</summary>
        public AudioClip Pick(string key)
        {
            var clips = Get(key);
            if (clips == null || clips.Length == 0)
            {
                Debug.LogWarning("[TidyMini] No sound for key '" + key + "'");
                return null;
            }
            if (clips.Length == 1) return clips[0];
            lastIndex.TryGetValue(key, out int last);
            int i = Random.Range(0, clips.Length - 1);
            if (i >= last) i++;
            lastIndex[key] = i;
            return clips[i];
        }

        /// <summary>Plays a 2D one-shot (UI, the player's own sounds).</summary>
        public AudioSource Play2D(string key, AudioMixerGroup group, float volume = 1f, float pitch = 1f)
        {
            return PlayClip(Pick(key), key, group, volume, pitch, false, Vector3.zero, 1f, 20f);
        }

        /// <summary>Plays a 3D one-shot at a point in the world.</summary>
        public AudioSource PlayAt(string key, Vector3 position, AudioMixerGroup group, float volume = 1f,
            float pitch = 1f, float minDistance = 1f, float maxDistance = 25f)
        {
            return PlayClip(Pick(key), key, group, volume, pitch, true, position, minDistance, maxDistance);
        }

        /// <summary>Counts a play of a sound that has its own AudioSource (loops, the TV) for the autotest log.</summary>
        public void Count(string key)
        {
            playCounts.TryGetValue(key, out int n);
            playCounts[key] = n + 1;
        }

        public AudioSource PlayClip(AudioClip clip, string key, AudioMixerGroup group, float volume, float pitch,
            bool spatial, Vector3 position, float minDistance, float maxDistance)
        {
            if (clip == null) return null;
            Count(key);

            // Take the next free source; if all are busy, steal the oldest one.
            AudioSource s = null;
            for (int k = 0; k < PoolSize; k++)
            {
                var c = pool[(next + k) % PoolSize];
                if (!c.isPlaying) { s = c; next = (next + k + 1) % PoolSize; break; }
            }
            if (s == null) { s = pool[next]; next = (next + 1) % PoolSize; }

            s.Stop();
            s.transform.position = position;
            s.clip = clip;
            s.outputAudioMixerGroup = group;
            s.volume = volume;
            s.pitch = pitch;
            s.spatialBlend = spatial ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            s.Play();
            return s;
        }
    }
}
