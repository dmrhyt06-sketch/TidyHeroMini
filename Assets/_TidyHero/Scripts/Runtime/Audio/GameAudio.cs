using System;
using UnityEngine;
using UnityEngine.Audio;

namespace TidyHero.Audio
{
    /// <summary>
    /// Volume manager and Audio Mixer routing. Every AudioSource goes to one group of the mixer
    /// <c>Resources/Audio/TidyHeroMixer.mixer</c> (Master → Music / SFX / Ambience) through <see cref="Route"/>.
    /// The player's settings (<see cref="Master"/>, <see cref="Music"/>, <see cref="Effects"/>) still scale the sources in
    /// code; the mixer groups are where the mix is balanced (group faders, exposed MusicVol / SFXVol / AmbienceVol).
    /// Values come from <c>GameSettings</c> (PlayerPrefs).
    /// </summary>
    public static class GameAudio
    {
        public enum Bus { Music, Sfx, Ambience }

        public const string MixerResource = "Audio/TidyHeroMixer";

        public static float Master { get; private set; } = 1f;
        public static float Music { get; private set; } = 1f;
        public static float Effects { get; private set; } = 1f;

        /// <summary>Raised after any level changed (sources that set their volume once re-apply it here).</summary>
        public static event Action Changed;

        static AudioMixer mixer;
        static AudioMixerGroup musicGroup, sfxGroup, ambienceGroup;
        static bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Master = Music = Effects = 1f;
            Changed = null;
            loaded = false;
            mixer = null;
            musicGroup = sfxGroup = ambienceGroup = null;
        }

        public static void Set(float master, float music, float effects)
        {
            Master = Mathf.Clamp01(master);
            Music = Mathf.Clamp01(music);
            Effects = Mathf.Clamp01(effects);
            AudioListener.volume = Master;
            Changed?.Invoke();
        }

        public static AudioMixer Mixer
        {
            get { Load(); return mixer; }
        }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            mixer = Resources.Load<AudioMixer>(MixerResource);
            if (!mixer)
            {
                Debug.LogWarning("[TidyHero] Audio Mixer missing at Resources/" + MixerResource + " (TidyHero > Build Audio Mixer)");
                return;
            }
            musicGroup = Find("Music");
            sfxGroup = Find("SFX");
            ambienceGroup = Find("Ambience");
        }

        static AudioMixerGroup Find(string name)
        {
            var g = mixer.FindMatchingGroups(name);
            return g.Length > 0 ? g[0] : null;
        }

        public static AudioMixerGroup Group(Bus bus)
        {
            Load();
            return bus switch { Bus.Music => musicGroup, Bus.Ambience => ambienceGroup, _ => sfxGroup };
        }

        /// <summary>Sends a source to its mixer group. Call it right after creating the AudioSource.</summary>
        public static AudioSource Route(AudioSource source, Bus bus)
        {
            if (source) source.outputAudioMixerGroup = Group(bus);
            return source;
        }
    }
}
