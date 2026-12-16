using System.Collections.Generic;
using TidyHero.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Upgrades
{
    /// <summary>
    /// Shared effects for the hero powers: materials (copies of the scene's particle material, so the shader
    /// ships with the build), a few world-space particle systems that are only ever <c>Emit</c>-ed into, and a
    /// pool of LineRenderers for vines, bolts and floor streaks. Everything is created once; no per-frame allocation.
    /// Comic look: flat hero colors, every line has a darker "ink" twin drawn under it.
    /// </summary>
    public sealed class PowerFx
    {
        public static readonly Color Ink = new(0.09f, 0.08f, 0.2f);

        public Material LineMat { get; }
        public Material GlowMat { get; }

        public ParticleSystem Sparks { get; }   // bright additive dots (bolts)
        public ParticleSystem Leaves { get; }   // fluttering leaf sprites (vines)

        readonly Transform root;
        readonly Stack<LineRenderer> freeLines = new();

        public PowerFx(Transform parent, Material particleMaterial)
        {
            root = new GameObject("Power FX").transform;
            root.SetParent(parent, false);

            Shader fallback = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Material src = particleMaterial ? particleMaterial : new Material(fallback);

            LineMat = new Material(src) { name = "PowerFx_Line" };
            LineMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            LineMat.SetColor("_BaseColor", Color.white);

            GlowMat = new Material(src) { name = "PowerFx_Glow" };
            GlowMat.SetTexture("_BaseMap", RuntimeSprites.SoftDotTexture(32));
            GlowMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            GlowMat.SetFloat("_DstBlend", (float)BlendMode.One);

            var leaf = new Material(src) { name = "PowerFx_Leaf" };
            leaf.SetTexture("_BaseMap", LeafTexture());

            Sparks = Make("Sparks", GlowMat, 600, ps =>
            {
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
                main.gravityModifier = 0.6f;
                var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.05f;
                var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
                var r = ps.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.04f;
                r.lengthScale = 1f;
            });

            Leaves = Make("Leaves", leaf, 400, ps =>
            {
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = 0.35f;
                var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.08f;
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
                var drag = ps.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 2.5f;
                FadeOut(ps, 0.7f);
            });

        }

        ParticleSystem Make(string name, Material mat, int max, System.Action<ParticleSystem> setup)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            setup(ps);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static void FadeOut(ParticleSystem ps, float holdUntil)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        /// <summary>Emits <paramref name="count"/> particles at a point (no allocation).</summary>
        public static void Emit(ParticleSystem ps, Vector3 at, Color color, int count, Vector3 velocity = default)
        {
            if (!ps || count <= 0) return;
            var p = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true, startColor = color };
            if (velocity != Vector3.zero) p.velocity = velocity;
            ps.Emit(p, count);
        }

        // ---------------- Lines ----------------

        /// <summary>A pooled LineRenderer (world space, view-facing, rounded ends). Give it back with <see cref="Release"/>.</summary>
        public LineRenderer GetLine(Material mat, int points, float width, Color color, int sortingOrder)
        {
            LineRenderer lr;
            if (freeLines.Count > 0) lr = freeLines.Pop();
            else
            {
                var go = new GameObject("Line");
                go.transform.SetParent(root, false);
                lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.numCapVertices = 3;
                lr.numCornerVertices = 2;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.lightProbeUsage = LightProbeUsage.Off;
                lr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                lr.textureMode = LineTextureMode.Stretch;
            }
            lr.gameObject.SetActive(true);
            lr.sharedMaterial = mat;
            lr.alignment = LineAlignment.View;
            lr.numCornerVertices = 2;
            lr.transform.rotation = Quaternion.identity;
            lr.positionCount = points;
            lr.widthMultiplier = width;
            lr.widthCurve = FlatWidth;
            lr.startColor = lr.endColor = color;
            lr.sortingOrder = sortingOrder;
            return lr;
        }

        public void Release(LineRenderer lr)
        {
            if (!lr) return;
            lr.gameObject.SetActive(false);
            freeLines.Push(lr);
        }

        static readonly AnimationCurve FlatWidth = AnimationCurve.Constant(0f, 1f, 1f);
        /// <summary>
        /// Vines: thin where they leave the hand (it is right in front of the eye), full in the middle, a bit thinner at the tip.
        /// </summary>
        public static readonly AnimationCurve Taper = new(new Keyframe(0f, 0.18f), new Keyframe(0.3f, 1f), new Keyframe(0.85f, 0.8f), new Keyframe(1f, 0.55f));

        // ---------------- Textures ----------------

        static Texture2D leafTex;

        /// <summary>A pointed leaf with a darker midrib and an ink edge (tinted by the particle color).</summary>
        static Texture2D LeafTexture()
        {
            if (leafTex) return leafTex;
            const int n = 48;
            leafTex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "PowerLeaf", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f;  // along the leaf
                float v = (y + 0.5f) / n * 2f - 1f;  // across
                float half = Mathf.Sin((u + 1f) * 0.5f * Mathf.PI) * 0.5f * (1f - 0.3f * (u + 1f) * 0.5f);
                float inside = half - Mathf.Abs(v);
                float a = Mathf.Clamp01(inside * n * 0.25f);
                float edge = Mathf.Clamp01(1f - inside * n * 0.12f);   // ink near the outline
                float rib = Mathf.Clamp01(1f - Mathf.Abs(v) * n * 0.25f) * (u < 0.85f ? 1f : 0f);
                float shade = Mathf.Lerp(1f, 0.3f, Mathf.Max(edge, rib * 0.6f));
                leafTex.SetPixel(x, y, new Color(shade, shade, shade, a));
            }
            leafTex.Apply(true);
            return leafTex;
        }
    }
}
