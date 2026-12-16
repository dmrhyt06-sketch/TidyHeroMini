using UnityEngine;

namespace TidyMini
{
    /// <summary>
    /// The wall TV plays a short news jingle every couple of minutes from its own 3D speaker
    /// (trigger: Distance 3D / Game state). The screen flashes while the jingle plays.
    /// </summary>
    public class TvNews : MonoBehaviour
    {
        public AudioSource speaker;
        public Renderer screen;
        public Color idle = new Color(0.16f, 0.20f, 0.34f);
        public Color flash = new Color(0.95f, 0.35f, 0.30f);
        public float firstDelay = 25f;
        public Vector2 gap = new Vector2(90f, 150f);

        float nextTime;
        MaterialPropertyBlock block;
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Start()
        {
            block = new MaterialPropertyBlock();
            nextTime = Time.time + firstDelay;
            SetScreen(idle);
        }

        public void PlayNow()
        {
            if (speaker == null || speaker.clip == null) return;
            speaker.Play();
            var lib = SoundLibrary.I;
            if (lib != null) lib.Count("tv_jingle");
            nextTime = Time.time + Random.Range(gap.x, gap.y);
        }

        void Update()
        {
            var game = MiniGame.I;
            if (game != null && game.Playing && Time.time >= nextTime) PlayNow();

            if (speaker != null && speaker.isPlaying)
            {
                float t = Mathf.PingPong(speaker.time * 3f, 1f);
                SetScreen(Color.Lerp(idle, flash, t));
            }
            else SetScreen(idle);
        }

        void SetScreen(Color c)
        {
            if (screen == null) return;
            screen.GetPropertyBlock(block);
            block.SetColor(ColorId, c);
            block.SetColor(EmissionId, c * 0.8f);
            screen.SetPropertyBlock(block);
        }
    }
}
