using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.Audio
{
    /// <summary>
    /// Course build: the team's own Foley recordings in <c>Resources/Audio/Own/&lt;Folder&gt;/</c> (48 kHz 16-bit mono WAV).
    /// Each folder holds several takes; <see cref="Pick"/> returns a random one that is not the last one played, so a
    /// repeated sound never plays the same take twice in a row (variation). Empty folder = null, the caller keeps its
    /// code-generated fallback.
    /// </summary>
    public static class OwnFoley
    {
        public const string RackClang = "RackClang";   // sword clash takes: metal on the rack when an item is hung
        public const string ItemHit = "ItemHit";       // hit takes: a dropped item lands
        public const string ItemCrack = "ItemCrack";   // bone-crack takes: a hard, heavy landing
        public const string ItemSwish = "ItemSwish";   // sword swing takes: an item is tossed (drop) or grabbed

        static readonly Dictionary<string, AudioClip[]> sets = new();
        static readonly Dictionary<string, int> last = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            sets.Clear();
            last.Clear();
            pool = null;
            next = 0;
        }

        public static AudioClip[] Set(string folder)
        {
            if (!sets.TryGetValue(folder, out var clips))
            {
                clips = Resources.LoadAll<AudioClip>("Audio/Own/" + folder);
                if (clips != null && clips.Length > 0) Debug.Log($"[TidyHero] Own Foley ({folder}): {clips.Length} takes");
                else clips = null;
                sets[folder] = clips;
            }
            return clips;
        }

        public static bool Has(string folder) => Set(folder) != null;

        /// <summary>A random take, never the one played last from this folder; null when the folder is empty.</summary>
        public static AudioClip Pick(string folder)
        {
            var clips = Set(folder);
            if (clips == null) return null;
            int prev = last.TryGetValue(folder, out int p) ? p : -1;
            int i = Random.Range(0, clips.Length);
            if (clips.Length > 1 && i == prev) i = (i + 1 + Random.Range(0, clips.Length - 1)) % clips.Length;
            last[folder] = i;
            return clips[i];
        }

        static AudioSource[] pool;
        static int next;

        /// <summary>One 3D mono one-shot at a world position (SFX group), random pitch / volume spread. Far events outside the
        /// window (sky duel, flyby) pass a big <paramref name="minDistance"/> / <paramref name="maxDistance"/> so they carry.</summary>
        public static void PlayAt(AudioClip clip, Vector3 position, float volume, float pitchSpread = 0.06f, float minDistance = 1.5f,
            float pitch = 1f, float maxDistance = 30f)
        {
            if (!clip) return;
            if (pool == null || pool.Length == 0 || !pool[0])
            {
                var root = new GameObject("Own Foley Voices");
                Object.DontDestroyOnLoad(root);
                pool = new AudioSource[12];
                for (int i = 0; i < pool.Length; i++)
                {
                    var go = new GameObject("Voice " + i);
                    go.transform.SetParent(root.transform, false);
                    var s = go.AddComponent<AudioSource>();
                    GameAudio.Route(s, GameAudio.Bus.Sfx);
                    s.playOnAwake = false;
                    s.spatialBlend = 1f;
                    s.rolloffMode = AudioRolloffMode.Logarithmic;
                    s.maxDistance = 30f;
                    s.dopplerLevel = 0f;
                    pool[i] = s;
                }
            }
            var src = pool[next];
            next = (next + 1) % pool.Length;
            src.transform.position = position;
            src.minDistance = minDistance;
            src.maxDistance = Mathf.Max(maxDistance, minDistance * 2f);
            src.pitch = pitch * Random.Range(1f - pitchSpread, 1f + pitchSpread);
            src.volume = Mathf.Clamp01(volume * Random.Range(0.88f, 1f)) * GameAudio.Effects;
            src.clip = clip;
            src.Play();
        }
    }
}
