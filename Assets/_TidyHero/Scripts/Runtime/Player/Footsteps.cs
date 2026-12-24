using System.Collections.Generic;
using TidyHero.Audio;
using TidyHero.Tidy;
using UnityEngine;

namespace TidyHero.Player
{
    /// <summary>
    /// Course build: the player's footsteps (trigger: Movement; running = faster and louder steps, trigger: Speed).
    /// The floor picks the set: wood in the Great Hall / reception, stone in the armory.
    ///
    /// OWN RECORDINGS: put .wav files in <c>Assets/_TidyHero/Resources/Audio/Own/Footsteps/Wood/</c> and
    /// <c>.../Footsteps/Stone/</c> (any names, several takes each). When a folder has clips they are used; otherwise a
    /// code-generated placeholder plays. Routed to the mixer's SFX group.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public class Footsteps : MonoBehaviour
    {
        public float walkStride = 0.75f;
        public float runStride = 1.05f;
        public float walkVolume = 0.32f;
        public float runVolume = 0.5f;

        FirstPersonController controller;
        CharacterController body;
        AudioSource source;
        AudioClip[] wood, stone;
        RoomZone[] rooms;
        Vector3 lastPos;
        float strideLeft;
        int lastIndex = -1;

        void Awake()
        {
            controller = GetComponent<FirstPersonController>();
            source = gameObject.AddComponent<AudioSource>();
            GameAudio.Route(source, GameAudio.Bus.Sfx);
            source.playOnAwake = false;
            source.spatialBlend = 1f; // 3D at the player's feet (world sound, mono)
            source.minDistance = 2f;
            source.maxDistance = 20f;
            source.dopplerLevel = 0f;

            wood = Load("Wood", false);
            stone = Load("Stone", true);
        }

        void Start()
        {
            body = controller.Character;
            rooms = FindObjectsByType<RoomZone>();
            lastPos = transform.position;
        }

        static AudioClip[] Load(string floor, bool hard)
        {
            var own = Resources.LoadAll<AudioClip>("Audio/Own/Footsteps/" + floor);
            if (own != null && own.Length > 0)
            {
                Debug.Log($"[TidyHero] Footsteps ({floor}): {own.Length} own recordings");
                return own;
            }
            var list = new List<AudioClip>();
            for (int i = 0; i < 5; i++) list.Add(Synth(floor, hard, 1000 + i * 17 + (hard ? 500 : 0)));
            return list.ToArray();
        }

        void Update()
        {
            Vector3 p = transform.position;
            Vector3 d = p - lastPos;
            lastPos = p;
            d.y = 0f;
            if (!controller.HasControl || body == null || !body.isGrounded || Time.deltaTime <= 0f) return;

            float speed = d.magnitude / Time.deltaTime;
            if (speed < 0.3f) { strideLeft = Mathf.Min(strideLeft, 0.2f); return; }
            bool running = speed > 4.2f;
            strideLeft -= d.magnitude;
            if (strideLeft > 0f) return;
            strideLeft = running ? runStride : walkStride;

            var clips = OnStone(p) ? stone : wood;
            if (clips == null || clips.Length == 0) return;
            int i = Random.Range(0, clips.Length);
            if (clips.Length > 1 && i == lastIndex) i = (i + 1) % clips.Length;
            lastIndex = i;
            source.pitch = Random.Range(0.94f, 1.06f);
            source.PlayOneShot(clips[i], (running ? runVolume : walkVolume) * GameAudio.Effects);
        }

        bool OnStone(Vector3 p)
        {
            if (rooms == null) return false;
            foreach (var r in rooms)
                if (r && r.RoomId == "armory" && p.x >= r.Bounds.min.x && p.x <= r.Bounds.max.x && p.z >= r.Bounds.min.z && p.z <= r.Bounds.max.z)
                    return true;
            return false;
        }

        // ---- placeholder (until the team's own recordings are in) ----

        static AudioClip Synth(string name, bool hard, int seed)
        {
            const int sr = 44100;
            var rng = new System.Random(seed);
            float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);
            int n = sr * 3 / 10;
            var data = new float[n];
            float lp = 0f, lp2 = 0f, ph = 0f;
            float body = hard ? 95f + (float)rng.NextDouble() * 25f : 70f + (float)rng.NextDouble() * 15f;
            float cut = hard ? 0.35f : 0.12f; // one-pole low-pass coefficient: stone is brighter
            float toe = 0.055f + (float)rng.NextDouble() * 0.025f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float heel = Env(t, 0.002f, hard ? 0.03f : 0.05f);
                float toeE = 0.45f * Env(t - toe, 0.002f, hard ? 0.025f : 0.04f);
                float w = Noise();
                lp += cut * (w - lp);
                lp2 += 0.05f * (w - lp2);
                ph += 2f * Mathf.PI * body * (1f - 0.3f * Mathf.Min(1f, t / 0.05f)) / sr;
                float click = hard ? (w - lp) * Env(t, 0.0005f, 0.004f) * 0.5f : 0f;
                data[i] = (lp * 1.4f + lp2 * 0.8f + Mathf.Sin(ph) * 0.6f) * (heel + toeE) + click;
            }
            float peak = 1e-4f;
            foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int i = 0; i < n; i++) data[i] *= 0.8f / peak * Mathf.Min(1f, (n - i) / (sr * 0.03f));
            var clip = AudioClip.Create("Footstep_" + name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Env(float t, float a, float d)
        {
            if (t < 0f) return 0f;
            return t < a ? t / a : Mathf.Exp(-(t - a) / d);
        }
    }
}
