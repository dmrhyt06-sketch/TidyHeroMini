using UnityEngine;

namespace TidyHero.World
{
    public partial class WorldEventDirector
    {
        // =====================================================================
        // Materials, textures & particle helpers shared by all events
        // =====================================================================

        Material additiveMat, smokeMat, debrisMat, beamMat, ringMat, rainMat, creatureMat;

        void CreateMaterials()
        {
            if (!particleMaterial) return;

            additiveMat = new Material(particleMaterial) { name = "WorldFx_Additive" };
            additiveMat.SetTexture("_BaseMap", TidyHero.UI.RuntimeSprites.SoftDotTexture(32));
            additiveMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            additiveMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);

            smokeMat = new Material(particleMaterial) { name = "WorldFx_Smoke" };
            smokeMat.SetTexture("_BaseMap", SmokeTexture());

            debrisMat = new Material(particleMaterial) { name = "WorldFx_Debris" };
            debrisMat.SetTexture("_BaseMap", TidyHero.UI.RuntimeSprites.SoftDotTexture(32));

            beamMat = new Material(additiveMat) { name = "WorldFx_Beam" };
            beamMat.SetTexture("_BaseMap", Texture2D.whiteTexture);

            ringMat = new Material(additiveMat) { name = "WorldFx_Ring" };
            ringMat.SetTexture("_BaseMap", RingTexture());

            // Rain streaks: a soft dot stretched along the velocity (thin motion-blurred lines).
            rainMat = new Material(particleMaterial) { name = "WorldFx_Rain" };
            rainMat.SetTexture("_BaseMap", TidyHero.UI.RuntimeSprites.SoftDotTexture(32));

            creatureMat = birdMaterial ? new Material(birdMaterial) { name = "WorldFx_Creature" } : null;
            if (creatureMat) creatureMat.SetColor("_BaseColor", new Color(0.07f, 0.08f, 0.1f));
        }

        static Texture2D ringTex, smokeTex;

        static Texture2D RingTexture()
        {
            if (ringTex) return ringTex;
            const int size = 128;
            ringTex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "ShockRing", wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r)) / r;
                float a = Mathf.Exp(-Mathf.Pow((d - 0.82f) / 0.07f, 2f));
                ringTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            ringTex.Apply(true);
            return ringTex;
        }

        static Texture2D SmokeTexture()
        {
            if (smokeTex) return smokeTex;
            const int size = 128;
            smokeTex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "SmokePuff", wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r)) / r;
                float n = Mathf.PerlinNoise(x * 0.06f, y * 0.06f) * 0.6f + Mathf.PerlinNoise(x * 0.15f + 10f, y * 0.15f) * 0.4f;
                float a = Mathf.Clamp01((1f - d) * 1.6f) * Mathf.Clamp01(n * 1.4f - 0.15f);
                float shade = 0.75f + 0.25f * n;
                smokeTex.SetPixel(x, y, new Color(shade, shade, shade, a));
            }
            smokeTex.Apply(true);
            return smokeTex;
        }

        static ParticleSystem MakeParticles(string name, Transform parent, Material mat, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static Gradient Fade(Color a, Color b, float peakAlpha, float fadeInAt = 0.08f)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakAlpha, fadeInAt), new GradientAlphaKey(peakAlpha * 0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return g;
        }
    }
}
