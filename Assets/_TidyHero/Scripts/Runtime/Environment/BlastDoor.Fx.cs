using TidyHero.Audio;
using TidyHero.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Environment
{
    // Light runners, steam, sparks and sound of the blast door. Emit-only particle systems, no lights, no per-frame allocation.
    public partial class BlastDoor
    {
        Vector3[] sweepBase, sweepScale;
        float sweepT = -1f;
        bool sweepOut, sweepShown;
        AudioSource source;
        AudioClip openClip, closeClip;
        ParticleSystem steam, sparks;
        Texture2D puffTex;
        Material steamMat, sparkMat;

        static readonly Color Steam = new(0.95f, 0.96f, 1f, 0.8f), SparkColor = new(1f, 0.82f, 0.4f);

        void InitFx()
        {
            PrepareAudio();
            sweepBase = new Vector3[sweeps.Length];
            sweepScale = new Vector3[sweeps.Length];
            for (int i = 0; i < sweeps.Length; i++)
            {
                sweepBase[i] = sweeps[i].localPosition;
                sweepScale[i] = sweeps[i].localScale;
                sweeps[i].gameObject.SetActive(false);
            }
            source = gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(source, TidyHero.Audio.GameAudio.Bus.Sfx);
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 2.6f;
            source.maxDistance = 40f;

            Material src = particleMaterial ? particleMaterial : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            puffTex = PuffTexture();
            steamMat = new Material(src) { name = "Door Steam" };
            steamMat.SetTexture("_BaseMap", puffTex);
            steamMat.SetColor("_BaseColor", new Color(1.3f, 1.3f, 1.3f, 1f)); // unlit: tonemapping greys plain white (still under the bloom threshold)
            sparkMat = new Material(src) { name = "Door Spark" };
            sparkMat.SetTexture("_BaseMap", RuntimeSprites.SoftDotTexture(32));
            sparkMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            sparkMat.SetFloat("_DstBlend", (float)BlendMode.One);

            steam = MakeSystem("Buhar", steamMat, 120);
            var main = steam.main;
            main.gravityModifier = -0.03f;
            var drag = steam.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 3.2f;
            var grow = steam.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.35f, 1.9f), new Keyframe(1f, 2.5f)));
            var fade = steam.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.75f, 0.45f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var spin = steam.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);

            sparks = MakeSystem("Kıvılcım", sparkMat, 80);
            main = sparks.main;
            main.gravityModifier = 0.8f;
            var r = sparks.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.045f;
            r.lengthScale = 1f;
            var shrink = sparks.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        }

        void DestroyFx()
        {
            if (steamMat) Destroy(steamMat);
            if (sparkMat) Destroy(sparkMat);
            if (puffTex) Destroy(puffTex);
        }

        ParticleSystem MakeSystem(string name, Material mat, int max)
        {
            var go = new GameObject(name) { layer = 2 };
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        // ---------------- Light runners ----------------

        void StartSweep(bool outward)
        {
            sweepT = 0f;
            sweepOut = outward;
        }

        void UpdateSweep(float dt)
        {
            if (sweepT < 0f) return;
            sweepT += dt;
            const float once = 0.5f, gap = 0.12f;
            int run = Mathf.FloorToInt(sweepT / (once + gap));
            float k = (sweepT - run * (once + gap)) / once;
            bool on = run < (sweepOut ? 2 : 1) && k <= 1f;
            if (on != sweepShown)
            {
                sweepShown = on;
                for (int i = 0; i < sweeps.Length; i++) sweeps[i].gameObject.SetActive(on);
            }
            if (run >= 2) { sweepT = -1f; return; }
            if (!on) return;
            float e = k * k * (3f - 2f * k);
            float at = sweepOut ? e : 1f - e, w = Mathf.Lerp(0.06f, 1.1f, Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI));
            for (int i = 0; i < sweeps.Length; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                Vector3 p = sweepBase[i];
                p.x = side * Mathf.Clamp(Mathf.Lerp(0.1f, halfWidth - 0.1f, at), w * 0.5f, halfWidth - 0.08f - w * 0.5f);
                sweeps[i].localPosition = p;
                sweeps[i].localScale = new Vector3(w, sweepScale[i].y, sweepScale[i].z);
            }
        }

        // ---------------- Steam, sparks, dust ----------------

        bool FxVisible => cam && (cam.transform.position - transform.position).sqrMagnitude < 22f * 22f;

        /// <summary>Little jets out of the seam, on both sides.</summary>
        void SeamSteam(int perSide, float push)
        {
            if (!FxVisible) return;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < perSide; i++)
                {
                    float y = 0.1f + (height - 0.3f) * ((i + Random.value) / perSide);
                    float dir = Random.value < 0.5f ? -1f : 1f;
                    Vector3 v = new(dir * Random.Range(0.3f, 1.1f) * push, Random.Range(0.05f, 0.5f), side * Random.Range(0.35f, 0.95f) * push);
                    Puff(new Vector3(dir * Random.Range(0.02f, 0.1f), y, side * (SlabHalf + 0.03f)), v, Random.Range(0.1f, 0.2f), Random.Range(0.4f, 0.75f));
                }
        }

        /// <summary>The leaves stop in the wall: dust at the feet of the jambs, a few sparks from the track.</summary>
        void JambDust()
        {
            if (!FxVisible) return;
            for (int side = -1; side <= 1; side += 2)
                for (int wall = -1; wall <= 1; wall += 2)
                {
                    for (int i = 0; i < 4; i++)
                        Puff(new Vector3(wall * (halfWidth - Random.Range(0.02f, 0.2f)), Random.Range(0.04f, 0.2f), side * 0.14f),
                             new Vector3(-wall * Random.Range(0.3f, 0.9f), Random.Range(0.1f, 0.45f), side * Random.Range(0.1f, 0.5f)),
                             Random.Range(0.08f, 0.16f), Random.Range(0.35f, 0.6f));
                    for (int i = 0; i < 5; i++)
                        Spark(new Vector3(wall * (halfWidth - 0.05f), 0.03f, side * 0.1f),
                              new Vector3(-wall * Random.Range(0.6f, 2.4f), Random.Range(0.8f, 2.4f), side * Random.Range(0.1f, 1f)));
                }
        }

        void LockSparks()
        {
            if (!FxVisible) return;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 9; i++)
                {
                    float a = i * Mathf.PI * 2f / 9f + Random.value;
                    Vector3 r = new(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    Spark(new Vector3(0f, lockHeight, side * (SlabHalf + 0.02f)) + r * 0.4f, r * Random.Range(0.7f, 1.8f) + Vector3.forward * (side * Random.Range(0.3f, 1f)));
                }
        }

        void Puff(Vector3 local, Vector3 velocity, float size, float life)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = transform.TransformPoint(local), velocity = transform.TransformDirection(velocity), startSize = size, startLifetime = life,
                startColor = Steam, rotation = Random.Range(0f, 360f),
            };
            steam.Emit(p, 1);
        }

        void Spark(Vector3 local, Vector3 velocity)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = transform.TransformPoint(local), velocity = transform.TransformDirection(velocity), startSize = Random.Range(0.018f, 0.032f),
                startLifetime = Random.Range(0.2f, 0.45f), startColor = SparkColor,
            };
            sparks.Emit(p, 1);
        }

        /// <summary>A flat cartoon puff: lobes, pale lavender on the lower right.</summary>
        static Texture2D PuffTexture()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Door Puff", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            Vector3[] lobes = { new(0.5f, 0.56f, 0.3f), new(0.31f, 0.42f, 0.21f), new(0.69f, 0.4f, 0.23f), new(0.5f, 0.34f, 0.22f) };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new((x + 0.5f) / n, (y + 0.5f) / n);
                float d = 1f, lit = 1f;
                foreach (Vector3 l in lobes)
                {
                    d = Mathf.Min(d, Vector2.Distance(p, new Vector2(l.x, l.y)) - l.z);
                    lit = Mathf.Min(lit, Vector2.Distance(p, new Vector2(l.x - 0.05f, l.y + 0.06f)) - l.z * 0.9f);
                }
                Color c = Color.Lerp(Color.white, new Color(0.72f, 0.74f, 0.9f), Mathf.Clamp01(lit * n * 0.5f));
                c.a = Mathf.Clamp01(-d * n * 0.6f);
                px[y * n + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---------------- Sound (rendered once per launch on a worker thread) ----------------

        static System.Threading.Tasks.Task<float[][]> audioPrep;
        const int Rate = 44100;

        static void PrepareAudio()
        {
            if (audioPrep != null && !audioPrep.IsFaulted) return;
            audioPrep = System.Threading.Tasks.Task.Run(() => new[] { OpenSamples(), CloseSamples() });
        }

        void Play(bool open, float from)
        {
            if (!openClip)
            {
                if (audioPrep == null || !audioPrep.IsCompleted || audioPrep.IsFaulted) return; // the first moments after launch
                openClip = ProceduralAudio.FromSamples("BlastDoorOpen", audioPrep.Result[0]);
                closeClip = ProceduralAudio.FromSamples("BlastDoorClose", audioPrep.Result[1]);
            }
            source.Stop();
            source.clip = open ? openClip : closeClip;
            source.volume = 0.75f * GameAudio.Effects;
            source.time = Mathf.Clamp(from, 0f, source.clip.length - 0.05f);
            source.Play();
        }

        static float Thump(float t, float hz, float decay) => t < 0f ? 0f : Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t * decay);

        static float Servo(float x, ref float phase, float noise)
        {
            if (x <= 0f || x >= 1f) return 0f;
            float speed = 4f * x * (1f - x);
            phase += 2f * Mathf.PI * (62f + 95f * speed) / Rate;
            float hum = Mathf.Sin(phase) + 0.45f * Mathf.Sin(phase * 2.01f) + 0.25f * Mathf.Sin(phase * 5.02f);
            return (hum * 0.22f + noise * 1.5f) * Mathf.Sqrt(speed);
        }

        static float[] OpenSamples()
        {
            const float len = 1.75f, slide0 = UnlatchSeconds, slide1 = UnlatchSeconds + SlideSeconds;
            var data = new float[(int)(len * Rate)];
            var rng = new System.Random(88);
            float lp = 0f, lp2 = 0f, hp = 0f, phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.07f;
                lp2 += (n - lp2) * 0.5f;
                hp += (lp2 - hp) * 0.16f;
                float hiss = lp2 - hp, s = 0f;
                // Accepted: a small two-note chirp, then the lock ratchets round and lets go.
                if (t < 0.07f) s += 0.16f * Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Sin(Mathf.PI * t / 0.07f);
                else if (t < 0.16f) s += 0.16f * Mathf.Sin(2f * Mathf.PI * 1318.5f * t) * Mathf.Sin(Mathf.PI * (t - 0.07f) / 0.09f);
                for (int k = 0; k < 4; k++) s += 0.3f * (Thump(t - 0.06f - k * 0.065f, 330f - k * 25f, 70f) + 0.4f * Thump(t - 0.06f - k * 0.065f, 1450f, 160f));
                s += 0.75f * Thump(t - slide0 + 0.03f, 105f, 26f) + 0.3f * Thump(t - slide0 + 0.03f, 520f, 45f);
                // Two hisses: the unlatch and the seam opening.
                if (t > 0.04f) s += hiss * 0.5f * Mathf.Min(1f, (t - 0.04f) / 0.03f) * Mathf.Exp(-(t - 0.04f) * 9f);
                if (t > slide0) s += hiss * 0.8f * Mathf.Min(1f, (t - slide0) / 0.02f) * Mathf.Exp(-(t - slide0) * 6.5f);
                s += Servo((t - slide0) / SlideSeconds, ref phase, lp) * 0.85f;
                // Both leaves land in the wall.
                float q = t - slide1 + 0.03f;
                s += 0.95f * Thump(q, 68f, 13f) + 0.5f * Thump(q, 142f, 22f) + 0.22f * Thump(q, 640f, 60f) + (q > 0f ? lp * 1.6f * Mathf.Exp(-q * 22f) : 0f);
                data[i] = s * Mathf.Clamp01((len - t) / 0.06f);
            }
            return Scaled(data, 0.8f);
        }

        static float[] CloseSamples()
        {
            const float len = 1.75f;
            var data = new float[(int)(len * Rate)];
            var rng = new System.Random(89);
            float lp = 0f, lp2 = 0f, hp = 0f, phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.07f;
                lp2 += (n - lp2) * 0.5f;
                hp += (lp2 - hp) * 0.16f;
                float s = Servo(t / CloseSeconds, ref phase, lp) * 0.85f;
                float q = t - CloseSeconds + 0.03f;
                s += Thump(q, 60f, 12f) + 0.55f * Thump(q, 128f, 20f) + 0.25f * Thump(q, 700f, 70f) + (q > 0f ? lp * 1.6f * Mathf.Exp(-q * 20f) : 0f);
                float l = t - CloseSeconds - 0.1f; // the lock turns back
                s += 0.4f * Thump(l, 300f, 60f) + 0.25f * Thump(l - 0.1f, 250f, 55f) + 0.3f * Thump(l - 0.1f, 1300f, 120f);
                if (l > 0f) s += (lp2 - hp) * 0.4f * Mathf.Exp(-l * 10f);
                data[i] = s * Mathf.Clamp01((len - t) / 0.06f);
            }
            return Scaled(data, 0.8f);
        }

        static float[] Scaled(float[] data, float peak)
        {
            float max = 0.0001f;
            foreach (float v in data) max = Mathf.Max(max, Mathf.Abs(v));
            for (int i = 0; i < data.Length; i++) data[i] *= peak / max;
            return data;
        }
    }
}
