using UnityEngine;

namespace TidyMini
{
    /// <summary>
    /// A hero's display stand with 10 slots. Plays a quiet 3D hum in the hero's style that gets
    /// fuller as the stand fills (trigger: Distance 3D), lights one lamp per item, and plays the
    /// "complete" chord when the last item goes on (trigger: Game state).
    /// </summary>
    public class HeroStand : MonoBehaviour
    {
        public Hero hero;
        public Transform[] slots;
        public AudioSource hum;
        public Renderer[] lamps;
        public Material lampOff, lampOn;
        public Light glow;
        public float glowIntensity = 2.2f;

        int filled;
        float humTarget;

        public int Filled => filled;
        public int Capacity => slots != null ? slots.Length : 0;
        public bool Full => filled >= Capacity;

        void Start()
        {
            UpdateTargets();
            if (hum != null)
            {
                hum.volume = humTarget;
                // Start each hum at a different point so the four loops never pulse together.
                if (hum.clip != null) hum.timeSamples = Random.Range(0, hum.clip.samples);
                hum.Play();
            }
            if (glow != null) glow.intensity = 0f;
        }

        void UpdateTargets()
        {
            float f = Capacity > 0 ? (float)filled / Capacity : 0f;
            humTarget = Mathf.Lerp(0.22f, 0.75f, f);
        }

        public bool Accepts(TidyItem item)
        {
            return item != null && item.hero == hero && !Full;
        }

        public bool TryPlace(TidyItem item)
        {
            if (!Accepts(item)) return false;
            var slot = slots[filled];
            item.SetPlaced(slot);
            if (lamps != null && filled < lamps.Length && lamps[filled] != null) lamps[filled].sharedMaterial = lampOn;
            filled++;
            UpdateTargets();

            if (Full)
            {
                var lib = SoundLibrary.I;
                if (lib != null) lib.PlayAt("stand_complete", transform.position + Vector3.up * 1.5f, lib.sfx, 1f, 1f, 3f, 40f);
                if (MiniGame.I != null) MiniGame.I.OnStandComplete(this);
            }
            return true;
        }

        void Update()
        {
            if (hum != null) hum.volume = Mathf.MoveTowards(hum.volume, humTarget, Time.unscaledDeltaTime * 0.4f);
            if (glow != null)
            {
                float target = Full ? glowIntensity : 0f;
                glow.intensity = Mathf.MoveTowards(glow.intensity, target, Time.unscaledDeltaTime * 2f);
            }
        }
    }
}
