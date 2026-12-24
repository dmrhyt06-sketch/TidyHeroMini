using System;
using System.Collections;
using System.Collections.Generic;
using TidyHero.Audio;
using TidyHero.Tidy;
using UnityEngine;
using Random = UnityEngine.Random;

namespace TidyHero.World
{
    /// <summary>
    /// The events with our hero figures (HeroFigure / HeroFigureData, worn by the Blender heroes of TripoFigureData): heroes flying by
    /// the facade (or to an incident), the hero-vs-villain battle and the hero waving at the window, plus the public
    /// <see cref="SpawnHeroFlyer"/> used by other events. Each hero flies in its own pose (<see cref="HeroFigure.FlyPose"/>) with its
    /// own trail, sole jets and hand power (Dress): Team violet + gold, Ember flames, Tide water, Grove leaves under his sail, Spark
    /// crackling bolts, Brightbolt orange energy, Solvane sun light. No lights; the suits keep their true colours, only small parts glow.
    /// </summary>
    public partial class WorldEventDirector
    {
        static readonly HeroId[] AllHeroes = { HeroId.Team, HeroId.Ember, HeroId.Tide, HeroId.Grove, HeroId.Spark };
        const float FlyScale = 1.6f, PassScale = 2.4f, BattleScale = 5f;

        /// <summary>True when Resources/HeroFigures/HeroFigures.asset exists (otherwise SpawnHeroFlyer returns null).</summary>
        public static bool HeroFiguresAvailable => HeroFigure.Available;

        static HeroLook LookOf(HeroId hero) => (HeroLook)(int)hero;

        /// <summary>Our five heroes that are not out in another event right now (allocates: once per event).</summary>
        static List<HeroId> FreeHeroes(IEnumerable<HeroId> from)
        {
            var l = new List<HeroId>();
            foreach (HeroId h in from) if (!HeroFigure.IsBusy(h)) l.Add(h);
            return l;
        }

        /// <summary>The figure's own flight pose (each hero flies in its own style, see <see cref="HeroFigure.FlyPose"/>).</summary>
        static HeroPose FlyPose(HeroFigure f) => f ? f.FlyPose : HeroPose.FlyFist;

        // =====================================================================
        // Figures, trails
        // =====================================================================

        HeroFigure SpawnFigure(HeroLook look, HeroId hero, float scale, string name, TripoKind tripo = TripoKind.None)
        {
            HeroFigure fig = HeroFigure.Create(look, hero, scale, name, tripo);
            if (fig) Dress(fig);
            return fig;
        }

        Material heroTrailMat;

        /// <summary>Alpha-blended (never additive: against the bright sky every trail went white), soft across its width.</summary>
        Material HeroTrailMat()
        {
            if (heroTrailMat || !particleMaterial) return heroTrailMat;
            var tex = new Texture2D(4, 32, TextureFormat.RGBA32, false) { name = "HeroTrail", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            {
                float e = Mathf.Abs((y + 0.5f) / 16f - 1f);
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, (e - 0.55f) / 0.45f)));
            }
            tex.Apply();
            heroTrailMat = new Material(particleMaterial) { name = "WorldFx_HeroTrail" };
            heroTrailMat.SetTexture("_BaseMap", tex);
            return heroTrailMat;
        }

        TrailRenderer Trail(Transform at, Color head, Color tail, float width, float time, float alpha = 0.8f)
        {
            if (!at) return null;
            var tr = at.gameObject.AddComponent<TrailRenderer>();
            tr.sharedMaterial = HeroTrailMat();
            tr.time = time;
            tr.minVertexDistance = Mathf.Max(0.15f, width * 0.6f);
            tr.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f);
            tr.widthMultiplier = width;
            tr.colorGradient = TrailGradient(head, tail, alpha);
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.emitting = true;
            return tr;
        }

        static Gradient TrailGradient(Color head, Color tail, float alpha)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 0.3f), new GradientColorKey(tail, 1f) },
                      new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha * 0.7f, 0.4f), new GradientAlphaKey(0f, 1f) });
            return g;
        }
        /// <summary>An Emit-only, world-space particle system for one figure's flight jets, sized to the figure (alpha-blended).</summary>
        ParticleSystem JetFx(HeroFigure fig, string name, Material mat, Vector2 size, Vector2 life, float gravity, AnimationCurve sizeOverLife,
                             Gradient overLife, float stretch = 0f, int max = 90, bool spin = false)
        {
            ParticleSystem ps = MakeParticles(name, fig.transform, mat ? mat : debrisMat, max);
            var m = ps.main;
            m.scalingMode = ParticleSystemScalingMode.Local; // sizes below are already x scale
            m.loop = true;                                    // Emit-only: rate 0, kept alive
            m.startSize = new ParticleSystem.MinMaxCurve(size.x * fig.Scale, size.y * fig.Scale);
            m.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            m.gravityModifier = gravity;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = overLife;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, sizeOverLife);
            if (spin) { var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f); }
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (stretch > 0f) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = stretch; r.lengthScale = 1.2f; }
            ps.Play();
            return ps;
        }

        static AnimationCurve Curve(params float[] kv)
        {
            var c = new AnimationCurve();
            for (int i = 0; i + 1 < kv.Length; i += 2) c.AddKey(kv[i], kv[i + 1]);
            return c;
        }

        /// <summary>Colour (multiplied with the start colour) + alpha over a particle's life: quick in, held, out.</summary>
        static Gradient Life(Color a, Color b, Color c, float alpha)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 0.45f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.07f), new GradientAlphaKey(alpha * 0.75f, 0.55f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        static Color C(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;

        Transform Sole(HeroFigure fig, int foot) => fig.AddEmitter(foot, new Vector3(0f, -0.08f, 0.02f));

        /// <summary>
        /// Each hero's flight look: thrust out of the soles in the hero's own element (emitters follow the foot bones, the
        /// jets leave along the shins = against the thrust, sized to the figure), thin ribbons from both feet while moving.
        /// Grove hangs under his leaf sail: wind streaks + leaves off its rear edge and leaves drifting from under him.
        /// Cinderveil: embers + plum ash smoke from under him. All alpha-blended, under the bloom threshold, no lights.
        /// </summary>
        void Dress(HeroFigure fig)
        {
            if (!debrisMat) return;
            EnsureExplosionAssets();
            float s = fig.Scale;
            const int footR = HeroFigureData.FootR, footL = HeroFigureData.FootL;
            Color w = Color.white;
            if (fig.Tripo == TripoKind.Hero) // Brightbolt: orange energy out of the soles with teal crackles (his suit's two colours)
            {
                Trail(Sole(fig, footR), C("#FFC27A"), C("#E8782A"), 0.18f * s, 0.5f, 0.8f);
                Trail(Sole(fig, footL), C("#FFC27A"), C("#E8782A"), 0.18f * s, 0.5f, 0.8f);
                fig.AddJet(JetFx(fig, "Bolt Jet", debrisMat, new Vector2(0.22f, 0.38f), new Vector2(0.18f, 0.34f), 0f, Curve(0f, 0.8f, 0.35f, 1.3f, 1f, 0.45f),
                    Life(w, C("#FFC07A"), C("#D8662A"), 0.92f), 0f, 70), JetSource.Feet, 52f, 6.5f, 0.13f, C("#FFE6B0"), C("#F29A3C"));
                fig.AddJet(JetFx(fig, "Teal Crackles", debrisMat, new Vector2(0.05f, 0.1f), new Vector2(0.14f, 0.3f), 0f, Curve(0f, 1f, 1f, 0.4f),
                    Life(w, w, C("#2E9FB5"), 1f), 0.05f, 60), JetSource.Feet, 34f, 9f, 0.6f, C("#BFF2F7"), C("#3BB2C8"));
                // his power: bright orange energy licking off the giant gauntlets
                fig.AddJet(JetFx(fig, "Fist Energy", debrisMat, new Vector2(0.09f, 0.17f), new Vector2(0.2f, 0.38f), -0.05f, Curve(0f, 0.6f, 0.3f, 1.2f, 1f, 0.3f),
                    Life(w, C("#FFD7A0"), C("#E0702A"), 0.9f), 0f, 50), JetSource.Hands, 26f, 1.4f, 0.35f, C("#FFE6C0"), C("#F29A3C"), 0.6f);
                return;
            }
            if (fig.Tripo == TripoKind.Caped) // Solvane: warm gold light out of the soles with violet sparkle (his suit's two colours)
            {
                Trail(Sole(fig, footR), C("#FFE3A0"), C("#E2AE45"), 0.17f * s, 0.6f, 0.8f);
                Trail(Sole(fig, footL), C("#FFE3A0"), C("#E2AE45"), 0.17f * s, 0.6f, 0.8f);
                fig.AddJet(JetFx(fig, "Sun Jet", debrisMat, new Vector2(0.22f, 0.4f), new Vector2(0.22f, 0.4f), 0f, Curve(0f, 0.8f, 0.35f, 1.3f, 1f, 0.45f),
                    Life(w, C("#FFE0A0"), C("#C98A2E"), 0.9f), 0f, 70), JetSource.Feet, 50f, 6f, 0.13f, C("#FFF3D0"), C("#F0BE52"));
                fig.AddJet(JetFx(fig, "Violet Sparkle", debrisMat, new Vector2(0.06f, 0.12f), new Vector2(0.3f, 0.55f), 0f, Curve(0f, 1f, 1f, 0.3f),
                    Life(w, w, C("#7E3F9E"), 1f), 0.04f, 50), JetSource.Feet, 24f, 6.5f, 0.45f, C("#E3CCF5"), C("#9A62C0"));
                // sun motes rising from his hands
                fig.AddJet(JetFx(fig, "Sun Motes", debrisMat, new Vector2(0.05f, 0.1f), new Vector2(0.6f, 1.1f), -0.08f, Curve(0f, 0.4f, 0.3f, 1f, 1f, 0.2f),
                    Life(w, C("#FFF0C0"), C("#E2AE45"), 1f), 0f, 40), JetSource.Hands, 12f, 0.8f, 0.5f, C("#FFF6D8"), C("#F0C060"), 0.7f);
                return;
            }
            if (fig.Tripo == TripoKind.Villain) // Dreadcrown: rune-magenta cinders + plum smoke, the dark-energy orb in his hands
            {
                fig.AddDarkOrb();
                Trail(Sole(fig, footR), C("#E86AAE"), C("#5E3A62"), 0.18f * s, 0.7f, 0.7f);
                Trail(Sole(fig, footL), C("#E86AAE"), C("#5E3A62"), 0.18f * s, 0.7f, 0.7f);
                fig.AddJet(JetFx(fig, "Rune Core", debrisMat, new Vector2(0.2f, 0.34f), new Vector2(0.2f, 0.34f), 0f, Curve(0f, 0.8f, 0.4f, 1.2f, 1f, 0.4f),
                    Life(w, C("#F08AC0"), C("#8A3A66"), 0.9f), 0f, 50), JetSource.Feet, 34f, 6f, 0.15f, C("#FFB6DA"), C("#D43C86"));
                fig.AddJet(JetFx(fig, "Ash Smoke", toonPuffMat, new Vector2(0.38f, 0.6f), new Vector2(0.8f, 1.4f), -0.04f, Curve(0f, 0.6f, 1f, 2.2f),
                    Life(w, w, C("#C9B8D3"), 0.85f), 0f, 50), JetSource.Feet, 16f, 2.6f, 0.3f, C("#6E5A7C"), C("#4E3F5E"));
                fig.AddJet(JetFx(fig, "Rune Embers", debrisMat, new Vector2(0.06f, 0.13f), new Vector2(0.5f, 1f), -0.05f, Curve(0f, 1f, 1f, 0.3f),
                    Life(w, w, C("#A8346E"), 1f), 0f, 60), JetSource.Feet, 24f, 4.5f, 0.55f, C("#FFC0E0"), C("#D43C86"));
                return;
            }
            switch (fig.Look)
            {
                case HeroLook.Ember: // flame jets + embers
                    Trail(Sole(fig, footR), C("#F7C24A"), C("#E0602F"), 0.2f * s, 0.55f, 0.75f);
                    Trail(Sole(fig, footL), C("#F7C24A"), C("#E0602F"), 0.2f * s, 0.55f, 0.75f);
                    fig.AddJet(JetFx(fig, "Flame Jet", debrisMat, new Vector2(0.26f, 0.46f), new Vector2(0.22f, 0.42f), 0f, Curve(0f, 0.7f, 0.35f, 1.35f, 1f, 0.5f),
                        Life(w, C("#FFB070"), C("#C8442E"), 0.95f), 0f, 80), JetSource.Feet, 64f, 7f, 0.12f, C("#FFF0A0"), C("#F7B23C"));
                    fig.AddJet(JetFx(fig, "Embers", debrisMat, new Vector2(0.06f, 0.12f), new Vector2(0.5f, 0.9f), -0.06f, Curve(0f, 1f, 1f, 0.3f),
                        Life(w, w, C("#E0602F"), 1f), 0f, 60), JetSource.Feet, 20f, 4f, 0.6f, C("#F7C24A"), C("#E0602F"));
                    // flames licking up from his fists
                    fig.AddJet(JetFx(fig, "Hand Flames", debrisMat, new Vector2(0.1f, 0.19f), new Vector2(0.22f, 0.42f), -0.1f, Curve(0f, 0.7f, 0.3f, 1.25f, 1f, 0.2f),
                        Life(w, C("#FFC070"), C("#D8502E"), 0.9f), 0f, 50), JetSource.Hands, 30f, 1.6f, 0.25f, C("#FFF0A0"), C("#F7A23C"), 0.6f);
                    break;
                case HeroLook.Tide: // water jets + spray mist
                    Trail(Sole(fig, footR), C("#C9F0FA"), C("#4FA9DC"), 0.16f * s, 0.75f);
                    Trail(Sole(fig, footL), C("#C9F0FA"), C("#4FA9DC"), 0.16f * s, 0.75f);
                    fig.AddJet(JetFx(fig, "Water Jet", waterMat, new Vector2(0.11f, 0.2f), new Vector2(0.35f, 0.6f), 0.45f, Curve(0f, 1f, 1f, 0.6f),
                        Life(w, w, C("#9FD6F2"), 0.95f), 0.07f, 90), JetSource.Feet, 66f, 8f, 0.12f, C("#E6F8FF"), C("#6FBDEB"));
                    fig.AddJet(JetFx(fig, "Spray Mist", debrisMat, new Vector2(0.26f, 0.44f), new Vector2(0.4f, 0.7f), 0.1f, Curve(0f, 0.6f, 1f, 2f),
                        Life(w, w, C("#CDEBF7"), 0.55f), 0f, 50), JetSource.Feet, 18f, 3f, 0.35f, C("#F2FBFF"), C("#A9DDF5"));
                    // droplets falling off her hands
                    fig.AddJet(JetFx(fig, "Hand Droplets", waterMat, new Vector2(0.05f, 0.09f), new Vector2(0.5f, 0.8f), 0.9f, Curve(0f, 1f, 1f, 0.6f),
                        Life(w, w, C("#9FD6F2"), 0.95f), 0.05f, 40), JetSource.Hands, 14f, 0.6f, 0.4f, C("#E6F8FF"), C("#6FBDEB"), 0.5f);
                    break;
                case HeroLook.Grove: // leaf sail: wind streaks and leaves off its rear edge, leaves drifting from under him
                    Trail(fig.AddEmitter(-1, new Vector3(0f, 1.9f, -0.9f), 0.13f, 5f, 0f), C("#B7DB7A"), C("#45AD53"), 0.15f * s, 1.5f);
                    Trail(fig.AddEmitter(-1, new Vector3(0f, 1.9f, -0.9f), 0.13f, 5f, Mathf.PI), C("#93C65A"), C("#2F7D45"), 0.12f * s, 1.5f);
                    fig.AddJet(JetFx(fig, "Sail Wind", debrisMat, new Vector2(0.05f, 0.09f), new Vector2(0.45f, 0.75f), 0f, Curve(0f, 1f, 1f, 0.5f),
                        Life(w, w, w, 0.7f), 0.12f, 50), JetSource.Sail, 26f, 6f, 0.1f, C("#EEF8E0"), C("#C4E39A"));
                    fig.AddJet(JetFx(fig, "Sail Leaves", chunkMat, new Vector2(0.13f, 0.22f), new Vector2(1.1f, 1.8f), 0.12f, Curve(0f, 1f, 1f, 0.7f),
                        Life(w, w, w, 1f), 0f, 50, true), JetSource.Sail, 9f, 2.5f, 0.5f, C("#93C65A"), C("#3F8C59"));
                    fig.AddJet(JetFx(fig, "Under Leaves", chunkMat, new Vector2(0.12f, 0.2f), new Vector2(1.2f, 2f), 0.18f, Curve(0f, 1f, 1f, 0.7f),
                        Life(w, w, w, 1f), 0f, 50, true), JetSource.Feet, 10f, 1.8f, 0.6f, C("#B7DB7A"), C("#45AD53"));
                    // a leaf now and then drifting off his hands
                    fig.AddJet(JetFx(fig, "Hand Leaves", chunkMat, new Vector2(0.09f, 0.15f), new Vector2(1.2f, 2f), 0.1f, Curve(0f, 1f, 1f, 0.7f),
                        Life(w, w, w, 1f), 0f, 30, true), JetSource.Hands, 4f, 0.6f, 0.6f, C("#B7DB7A"), C("#45AD53"), 0.4f);
                    break;
                case HeroLook.Spark: // crackling bolts + sparks
                    Trail(fig.AddEmitter(footR, new Vector3(0f, -0.08f, 0.02f), 0f, 0f, 0f, 0.12f), C("#FFF2A8"), C("#E9B52E"), 0.13f * s, 0.4f, 0.9f);
                    Trail(fig.AddEmitter(footL, new Vector3(0f, -0.08f, 0.02f), 0f, 0f, 0f, 0.12f), C("#FFF2A8"), C("#E9B52E"), 0.13f * s, 0.4f, 0.9f);
                    fig.AddJet(JetFx(fig, "Spark Glow", debrisMat, new Vector2(0.2f, 0.34f), new Vector2(0.14f, 0.28f), 0f, Curve(0f, 1f, 1f, 0.4f),
                        Life(w, w, C("#E9B52E"), 0.85f), 0f, 50), JetSource.Feet, 34f, 4f, 0.2f, C("#FFF6C0"), C("#F0C63E"));
                    fig.AddJet(JetFx(fig, "Crackles", debrisMat, new Vector2(0.05f, 0.1f), new Vector2(0.12f, 0.26f), 0f, Curve(0f, 1f, 1f, 0.5f),
                        Life(w, w, w, 1f), 0.05f, 60), JetSource.Feet, 46f, 11f, 0.65f, C("#FFFBE0"), C("#F0C63E"));
                    // crackles jumping off his coil gauntlets
                    fig.AddJet(JetFx(fig, "Hand Crackles", debrisMat, new Vector2(0.04f, 0.08f), new Vector2(0.08f, 0.18f), 0f, Curve(0f, 1f, 1f, 0.4f),
                        Life(w, w, w, 1f), 0.06f, 50), JetSource.Hands, 34f, 5f, 0.9f, C("#FFFBE0"), C("#F0C63E"), 0.6f);
                    fig.SetBolts(BoltLine(fig, "Bolt R", C("#FFF6C0"), C("#F0C63E"), 0.1f * s), BoltLine(fig, "Bolt L", C("#FFF6C0"), C("#F0C63E"), 0.1f * s), 1.3f);
                    break;
                case HeroLook.Villain: // embers + plum ash smoke from under him
                    Trail(Sole(fig, footR), C("#E8743A"), C("#5B4668"), 0.18f * s, 0.7f, 0.7f);
                    Trail(Sole(fig, footL), C("#E8743A"), C("#5B4668"), 0.18f * s, 0.7f, 0.7f);
                    fig.AddJet(JetFx(fig, "Cinder Core", debrisMat, new Vector2(0.2f, 0.34f), new Vector2(0.2f, 0.34f), 0f, Curve(0f, 0.8f, 0.4f, 1.2f, 1f, 0.4f),
                        Life(w, C("#FF9A5A"), C("#8A3A3A"), 0.9f), 0f, 50), JetSource.Feet, 34f, 6f, 0.15f, C("#FFB347"), C("#E8512F"));
                    fig.AddJet(JetFx(fig, "Ash Smoke", toonPuffMat, new Vector2(0.38f, 0.6f), new Vector2(0.8f, 1.4f), -0.04f, Curve(0f, 0.6f, 1f, 2.2f),
                        Life(w, w, C("#C9B8D3"), 0.85f), 0f, 50), JetSource.Feet, 16f, 2.6f, 0.3f, C("#6E5A7C"), C("#4E3F5E"));
                    fig.AddJet(JetFx(fig, "Cinder Embers", debrisMat, new Vector2(0.06f, 0.13f), new Vector2(0.5f, 1f), -0.05f, Curve(0f, 1f, 1f, 0.3f),
                        Life(w, w, C("#C8442E"), 1f), 0f, 60), JetSource.Feet, 24f, 4.5f, 0.55f, C("#FFC46A"), C("#E8512F"));
                    break;
                case HeroLook.Waver: // a soft jet in whichever hero colour he wears today
                    fig.AddJet(JetFx(fig, "Hero Jet", debrisMat, new Vector2(0.12f, 0.22f), new Vector2(0.3f, 0.5f), 0f, Curve(0f, 1f, 1f, 0.5f),
                        Life(w, w, w, 0.85f), 0f, 50), JetSource.Feet, 30f, 4f, 0.2f, w, w, 0f, true);
                    break;
                default: // Team: violet energy with gold sparkle
                    Trail(Sole(fig, footR), C("#C49AE0"), C("#7E3F9E"), 0.16f * s, 0.7f);
                    Trail(Sole(fig, footL), C("#C49AE0"), C("#7E3F9E"), 0.16f * s, 0.7f);
                    fig.AddJet(JetFx(fig, "Hex Energy", debrisMat, new Vector2(0.22f, 0.4f), new Vector2(0.3f, 0.55f), 0f, Curve(0f, 0.7f, 0.4f, 1.4f, 1f, 0.6f),
                        Life(w, w, C("#9A62C0"), 0.9f), 0f, 70), JetSource.Feet, 50f, 5.5f, 0.15f, C("#D2AEEB"), C("#8E52B4"));
                    fig.AddJet(JetFx(fig, "Gold Sparkle", debrisMat, new Vector2(0.07f, 0.13f), new Vector2(0.35f, 0.6f), 0f, Curve(0f, 1f, 1f, 0.3f),
                        Life(w, w, w, 1f), 0.04f, 50), JetSource.Feet, 22f, 7f, 0.45f, C("#F7D27A"), C("#E2AA48"));
                    // gold glints round his fists
                    fig.AddJet(JetFx(fig, "Hand Glints", debrisMat, new Vector2(0.05f, 0.09f), new Vector2(0.3f, 0.55f), 0f, Curve(0f, 1f, 1f, 0.3f),
                        Life(w, w, w, 1f), 0.04f, 30), JetSource.Hands, 10f, 0.9f, 0.6f, C("#F7D27A"), C("#C49AE0"), 0.6f);
                    break;
            }
        }

        /// <summary>A zigzag bolt line for Spark's soles (positions are written by HeroFigure every frame).</summary>
        LineRenderer BoltLine(HeroFigure fig, string name, Color a, Color b, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(fig.transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = HeroTrailMat();
            lr.useWorldSpace = true;
            lr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.25f);
            lr.widthMultiplier = width;
            lr.colorGradient = TrailGradient(a, b, 0.95f);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 0;
            return lr;
        }

        static void Retire(HeroFigure fig, float after = 2.5f)
        {
            if (!fig) return;
            fig.ReleaseCast();      // gone from this event: free for the next one
            fig.StopEffects();
            Destroy(fig.gameObject, after);
        }

        // =====================================================================
        // Flight orientation
        // =====================================================================

        /// <summary>Banking + heading state of one flyer (allocated once per flight).</summary>
        sealed class FlyState
        {
            public Vector3 lastFlat;
            public float bank;
            public bool started;
        }

        /// <summary>Body along the flight direction (head first, front facing down) or, for Grove, standing on his glider.</summary>
        static Quaternion StyleRotation(HeroLook look, Vector3 dir, float bank)
        {
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            dir.Normalize();
            if (look == HeroLook.Grove)
            {
                Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
                if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
                flat.Normalize();
                float climb = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
                return Quaternion.AngleAxis(bank * 0.8f, flat) * Quaternion.LookRotation(flat) * Quaternion.Euler(Mathf.Clamp(14f - climb * 0.6f, -20f, 35f), 0f, 0f);
            }
            Vector3 down = Vector3.ProjectOnPlane(Vector3.down, dir);
            if (down.sqrMagnitude < 1e-4f) down = Vector3.ProjectOnPlane(Vector3.forward, dir);
            return Quaternion.AngleAxis(bank, dir) * Quaternion.LookRotation(down.normalized, dir);
        }

        static Quaternion Fly(HeroLook look, FlyState st, Vector3 dir, float dt)
        {
            Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (flat.sqrMagnitude > 1e-4f)
            {
                flat.Normalize();
                if (st.started && dt > 1e-5f)
                {
                    float turn = Vector3.SignedAngle(st.lastFlat, flat, Vector3.up) / dt; // deg/s, + = right turn
                    float target = Mathf.Clamp(-turn * 0.9f, -55f, 55f);
                    st.bank = Mathf.Lerp(st.bank, target, 1f - Mathf.Exp(-4f * dt));
                }
                st.lastFlat = flat;
                st.started = true;
            }
            return StyleRotation(look, dir, st.bank);
        }

        /// <summary>Upright, facing <paramref name="face"/>, leaning into <paramref name="velocity"/> (battle, hovering).</summary>
        static Quaternion Upright(Vector3 face, Vector3 velocity, float leanPerMs = 0.9f, float maxLean = 35f)
        {
            Vector3 lean = Vector3.ClampMagnitude(velocity * leanPerMs, maxLean);
            Vector3 up = (Quaternion.AngleAxis(lean.magnitude, Vector3.Cross(Vector3.up, lean.sqrMagnitude > 1e-6f ? lean.normalized : Vector3.forward)) * Vector3.up);
            Vector3 f = Vector3.ProjectOnPlane(face, up);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.ProjectOnPlane(Vector3.forward, up);
            return Quaternion.LookRotation(f.normalized, up);
        }

        // =====================================================================
        // Public API: a hero flies to a point, helps there, then leaves
        // =====================================================================

        /// <summary>
        /// Spawns one of our team heroes, flies it from <paramref name="from"/> to the hover point <paramref name="to"/> in
        /// <paramref name="duration"/> seconds (eased, banking, cape + trail), calls <paramref name="onArrive"/> once on
        /// arrival, hovers in a "helping" pose facing <paramref name="lookAt"/> (default: the flight direction) for
        /// <paramref name="hoverSeconds"/>, then flies up and away and destroys itself. heroIndex = (int)HeroId
        /// (0 Team, 1 Ember, 2 Tide, 3 Grove, 4 Spark). Returns the figure's root, or null without the hero asset.
        /// </summary>
        public Transform SpawnHeroFlyer(int heroIndex, Vector3 from, Vector3 to, float duration, Action onArrive = null,
                                        float hoverSeconds = 6f, Vector3? lookAt = null, float scale = FlyScale)
        {
            HeroId hero = heroIndex >= 0 && heroIndex <= 4 ? (HeroId)heroIndex : HeroId.Team;
            HeroFigure fig = SpawnFigure(LookOf(hero), hero, scale, $"FlyingHero_{hero}");   // null while that hero is busy elsewhere
            if (!fig) return null;
            StartCoroutine(HeroFlyerRoutine(fig, from, to, Mathf.Max(0.5f, duration), onArrive, hoverSeconds, lookAt, null));
            return fig.transform;
        }

        IEnumerator HeroFlyerRoutine(HeroFigure fig, Vector3 from, Vector3 to, float duration, Action onArrive, float hoverSeconds,
                                     Vector3? lookAt, EventContext ctx)
        {
            HeroLook look = fig.Look;
            Vector3 span = to - from;
            float len = span.magnitude;
            Vector3 side = Vector3.Cross(Vector3.up, span).normalized;
            float bend = Random.Range(-0.12f, 0.12f) * len;
            var path = new PathCurve(from, Vector3.Lerp(from, to, 0.45f) + Vector3.up * len * 0.06f + side * bend,
                Vector3.Lerp(from, to, 0.86f) + Vector3.up * Mathf.Min(6f, len * 0.03f) + side * bend * 0.2f, to);
            Vector3 approachDir = path.Tangent(path.Length - 2f);
            Vector3 face = lookAt.HasValue ? lookAt.Value - to : approachDir;
            face.y = 0f;
            if (face.sqrMagnitude < 1e-4f) face = Vector3.forward;
            var st = new FlyState();
            fig.Pose = FlyPose(fig);
            bool whooshed = false;

            fig.transform.SetPositionAndRotation(from, StyleRotation(look, path.Tangent(0f), 0f));
            fig.SnapPose();
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (!fig) yield break;
                float k = t / duration;
                float e = k < 0.75f ? k / 0.75f * 0.86f : 0.86f + 0.14f * (1f - Mathf.Pow(1f - (k - 0.75f) / 0.25f, 2f)); // cruise, then brake
                float d = path.Length * Mathf.Clamp01(e);
                Vector3 tangent = path.Tangent(d);
                Quaternion flying = Fly(look, st, tangent, Time.deltaTime);
                float upright = Mathf.SmoothStep(0f, 1f, (k - 0.72f) / 0.28f);
                Quaternion hover = Upright(face, fig.Velocity / Mathf.Max(1f, fig.Scale) * 0.4f);
                fig.transform.SetPositionAndRotation(KeepOutsideHq(path.At(d), 4f), Quaternion.Slerp(flying, hover, upright));
                if (k > 0.78f) fig.Pose = HeroPose.Hover;
                if (ctx != null && !whooshed && Vector3.Distance(fig.transform.position, ListenerPos) < 120f)
                {
                    whooshed = true;
                    PlayAttached(ctx, fig.gameObject, whooshClip, 1f, 25f, 900f, 1.2f);
                    OwnFar(OwnFoley.ItemSwish, fig.transform.position, 1f, 0.75f); // our sword-swing take as the rush past
                }
                yield return null;
            }
            if (!fig) yield break;
            fig.Pose = HeroPose.Help;
            try { onArrive?.Invoke(); } catch (Exception ex) { Debug.LogException(ex); }

            for (float t = 0f; t < hoverSeconds; t += Time.deltaTime)
            {
                if (!fig) yield break;
                Vector3 bob = new(Mathf.Sin(t * 0.9f) * 0.6f, Mathf.Sin(t * 1.4f) * 0.5f, Mathf.Cos(t * 0.7f) * 0.6f);
                fig.transform.SetPositionAndRotation(KeepOutsideHq(to + bob * fig.Scale * 0.5f, 4f),
                    Quaternion.Slerp(fig.transform.rotation, Upright(face, Vector3.zero), 1f - Mathf.Exp(-3f * Time.deltaTime)));
                yield return null;
            }

            // Off again: a short rise (the classic hover-to-flight), then away and up.
            Vector3 away = Vector3.ProjectOnPlane(-face, Vector3.up).normalized + side * Random.Range(-0.6f, 0.6f);
            var leave = new PathCurve(to, to + Vector3.up * 6f * fig.Scale, to + Vector3.up * 40f + away * 30f, to + Vector3.up * 220f + away.normalized * 420f);
            fig.Pose = HeroPose.Victory;
            for (float t = 0f; t < 0.6f; t += Time.deltaTime) { if (!fig) yield break; yield return null; }
            fig.Pose = FlyPose(fig);
            st.started = false;
            float dist = 0f, v = 4f;
            while (dist < leave.Length)
            {
                if (!fig) yield break;
                v = Mathf.Min(80f, v + 45f * Time.deltaTime);
                dist += v * Time.deltaTime;
                Quaternion flying = Fly(look, st, leave.Tangent(dist), Time.deltaTime);
                fig.transform.SetPositionAndRotation(KeepOutsideHq(leave.At(dist), 4f), Quaternion.Slerp(fig.transform.rotation, flying, 1f - Mathf.Exp(-5f * Time.deltaTime)));
                yield return null;
            }
            Retire(fig);
        }

        // =====================================================================
        // Heroes flying by (or responding to an incident)
        // =====================================================================

        IEnumerator HeroesEvent(EventContext ctx, Vector3? target)
        {
            if (!HeroFigure.Available) yield break;
            Vector3 side = ctx.side;
            float dir = Random.value < 0.5f ? -1f : 1f;
            float pass = Random.Range(35f, 110f), alt = Random.Range(-12f, 30f);
            var picks = FreeHeroes(AllHeroes);                      // only heroes not busy elsewhere
            int count = Mathf.Min(Random.Range(1, 4), picks.Count);
            if (count == 0) yield break;
            var chosen = new List<HeroId>();
            for (int i = 0; i < count; i++)
            {
                HeroId hero = picks[Random.Range(0, picks.Count)];
                picks.Remove(hero);
                chosen.Add(hero);
            }

            if (target.HasValue)
            {
                // Responding to an incident: each flies in, helps for a while, leaves.
                int running = 0;
                for (int i = 0; i < chosen.Count; i++)
                {
                    HeroFigure fig = SpawnFigure(LookOf(chosen[i]), chosen[i], FlyScale * 1.5f, $"FlyingHero_{chosen[i]}");
                    if (!fig) continue;
                    Vector3 from = SectorPoint(side, pass + 260f, -0.9f * dir, alt + 90f) + Random.insideUnitSphere * 20f;
                    Vector3 ring = Quaternion.Euler(0f, i * 120f + Random.Range(-20f, 20f), 0f) * Vector3.forward * 28f;
                    Vector3 to = target.Value + Vector3.up * (26f + i * 7f) + ring;
                    running++;
                    StartCoroutine(Counted(HeroFlyerRoutine(fig, from, to, Vector3.Distance(from, to) / 70f + 1.5f, null, Random.Range(7f, 10f), target, ctx), () => running--));
                    yield return new WaitForSeconds(Random.Range(0.4f, 1.1f));
                }
                while (running > 0) yield return null;
                yield break;
            }

            HeroPass plan = PlanHeroPass(side, dir);
            var path = new PathCurve(plan.points);
            float passD = 0f, best = float.MaxValue;
            for (float d = 0f; d < path.Length; d += 2f) { float m = (path.At(d) - plan.pass).sqrMagnitude; if (m < best) { best = m; passD = d; } }

            var heroes = new List<(HeroFigure fig, float delay, Vector3 offset, FlyState st)>();
            for (int i = 0; i < chosen.Count; i++)
            {
                HeroFigure fig = SpawnFigure(LookOf(chosen[i]), chosen[i], PassScale, $"FlyingHero_{chosen[i]}");
                if (!fig) continue;
                fig.Pose = FlyPose(fig);
                fig.transform.position = path.At(0f);
                fig.SnapPose();
                heroes.Add((fig, i * 10f, new Vector3(Random.Range(-3f, 3f), (i % 2 == 0 ? 1f : -1f) * i * 2.2f, 0f), new FlyState()));
            }

            // Fast out there, slow and close past the opening the player looks through.
            bool whooshed = false;
            float head = 0f, total = path.Length + chosen.Count * 9f;
            for (float t = 0f; head < total && t < 40f; t += Time.deltaTime)
            {
                float dt = Time.deltaTime;
                float near = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(head - passD) - 30f) / 60f);
                head += Mathf.Lerp(95f, 15f, near) * dt;
                foreach (var h in heroes)
                {
                    if (!h.fig) continue;
                    float d = head - h.delay;
                    Vector3 tangent = path.Tangent(d);
                    Quaternion frame = Quaternion.LookRotation(tangent);
                    Vector3 p = path.At(d) + frame * (h.offset + new Vector3(Mathf.Sin(t * 1.3f + h.delay) * 0.8f, Mathf.Sin(t * 1.7f + h.delay) * 0.5f, 0f));
                    h.fig.transform.SetPositionAndRotation(KeepOutsideHq(p, 4f), Fly(h.fig.Look, h.st, tangent, dt));
                }
                if (!whooshed && heroes.Count > 0 && heroes[0].fig && Vector3.Distance(heroes[0].fig.transform.position, ListenerPos) < 110f)
                {
                    whooshed = true;
                    PlayAttached(ctx, heroes[0].fig.gameObject, whooshClip, 1f, 25f, 900f, 1.2f);
                    OwnFar(OwnFoley.ItemSwish, heroes[0].fig.transform.position, 1f, 0.75f);
                }
                yield return null;
            }
            foreach (var h in heroes) Retire(h.fig);
        }

        // =====================================================================
        // Finding room in the sky: in front of what the player looks at, clear of towers
        // =====================================================================

        struct HeroPass { public Vector3 pass; public Vector3[] points; public float clear; }

        /// <summary>
        /// Smallest distance from a point to any city box (negative inside), capped at 999: exactly what testing every box gives.
        /// Round 35 (PERF): the flyby planner asked this ~7,000 times per event against 3,430 boxes = one 1.6-2.3 s frame in the
        /// Editor (the "freeze every other minute"), the battle planner ~0.3-0.4 s. Now an XZ grid of box indices (<see cref="CityCell"/>)
        /// searched in rings round the point's cell, stopping as soon as no farther ring can beat the best distance found.
        /// </summary>
        float CityClear(Vector3 p)
        {
            int n = Mathf.Min(cityBoxMin.Length, cityBoxMax.Length);
            if (n != cityGridCount || cityCellStart == null) BuildCityGrid(n);
            if (n == 0) return 999f;
            int cx = Mathf.FloorToInt((p.x - cityGridX0) / CityCell), cz = Mathf.FloorToInt((p.z - cityGridZ0) / CityCell);
            if (cx < 0 || cz < 0 || cx >= cityGridW || cz >= cityGridH) return CityClearAll(p, n); // outside the city's extent
            if (++cityQuery == int.MaxValue) { Array.Clear(cityStamp, 0, cityStamp.Length); cityQuery = 1; }
            float best = 999f;
            int maxR = Mathf.Max(cityGridW, cityGridH);
            for (int r = 0; r <= maxR; r++)
            {
                if (r > 0 && best <= (r - 1) * CityCell) break; // every cell of ring r is at least r-1 whole cells away
                for (int dz = -r; dz <= r; dz++)
                {
                    int z = cz + dz;
                    if (z < 0 || z >= cityGridH) continue;
                    int step = dz == -r || dz == r ? 1 : Mathf.Max(1, 2 * r); // middle rows: only the ring's two ends
                    for (int dx = -r; dx <= r; dx += step)
                    {
                        int x = cx + dx;
                        if (x < 0 || x >= cityGridW) continue;
                        int c = z * cityGridW + x;
                        for (int k = cityCellStart[c], e = cityCellStart[c + 1]; k < e; k++)
                        {
                            int i = cityCellItems[k];
                            if (cityStamp[i] == cityQuery) continue; // a box spans several cells: test it once
                            cityStamp[i] = cityQuery;
                            float d = CityBoxDistance(p, i);
                            if (d < best) best = d;
                        }
                    }
                }
            }
            return best;
        }

        float CityBoxDistance(Vector3 p, int i)
        {
            Vector3 mn = cityBoxMin[i], mx = cityBoxMax[i];
            float dx = Mathf.Max(mn.x - p.x, p.x - mx.x), dy = Mathf.Max(mn.y - p.y, p.y - mx.y), dz = Mathf.Max(mn.z - p.z, p.z - mx.z);
            return dx <= 0f && dy <= 0f && dz <= 0f ? Mathf.Max(dx, Mathf.Max(dy, dz))
                : Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f) + Mathf.Max(dz, 0f) * Mathf.Max(dz, 0f));
        }

        /// <summary>The old brute force (points outside the city's extent; test reference).</summary>
        float CityClearAll(Vector3 p, int n)
        {
            float best = 999f;
            for (int i = 0; i < n; i++) { float d = CityBoxDistance(p, i); if (d < best) best = d; }
            return best;
        }

        /// <summary>Test hook: largest |grid - brute force| over <paramref name="samples"/> random points round the HQ.</summary>
        public float CityClearSelfTest(int samples, int seed)
        {
            var rng = new System.Random(seed);
            int n = Mathf.Min(cityBoxMin.Length, cityBoxMax.Length);
            float worst = 0f;
            for (int s = 0; s < samples; s++)
            {
                var p = new Vector3((float)(rng.NextDouble() * 3200 - 1600), (float)(rng.NextDouble() * 400 - 200), (float)(rng.NextDouble() * 3200 - 1600));
                worst = Mathf.Max(worst, Mathf.Abs(CityClear(p) - CityClearAll(p, n)));
            }
            return worst;
        }

        const float CityCell = 48f;
        int[] cityCellStart, cityCellItems, cityStamp;
        int cityGridW, cityGridH, cityGridCount = -1, cityQuery;
        float cityGridX0, cityGridZ0;

        /// <summary>Box indices per XZ cell (CSR arrays), built on the first query (~1-2 ms for 3,430 boxes).</summary>
        void BuildCityGrid(int n)
        {
            cityGridCount = n;
            cityStamp = new int[Mathf.Max(1, n)];
            cityQuery = 0;
            if (n == 0) { cityCellStart = new int[1]; cityCellItems = Array.Empty<int>(); cityGridW = cityGridH = 0; return; }
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                x0 = Mathf.Min(x0, cityBoxMin[i].x); z0 = Mathf.Min(z0, cityBoxMin[i].z);
                x1 = Mathf.Max(x1, cityBoxMax[i].x); z1 = Mathf.Max(z1, cityBoxMax[i].z);
            }
            cityGridX0 = x0; cityGridZ0 = z0;
            cityGridW = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / CityCell) + 1);
            cityGridH = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / CityCell) + 1);
            var cursor = new int[cityGridW * cityGridH + 1];
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1)
                {
                    for (int c = 1; c < cursor.Length; c++) cursor[c] += cursor[c - 1];       // cursor[c] = end of cell c
                    cityCellItems = new int[cursor[cursor.Length - 1]];
                    cityCellStart = new int[cursor.Length];
                    Array.Copy(cursor, 0, cityCellStart, 1, cursor.Length - 1);               // start of c = end of c - 1
                    Array.Copy(cityCellStart, cursor, cursor.Length);                         // fill cursor = start of c
                }
                for (int i = 0; i < n; i++)
                {
                    int ax = CityCellOf(cityBoxMin[i].x, cityGridX0, cityGridW), bx = CityCellOf(cityBoxMax[i].x, cityGridX0, cityGridW);
                    int az = CityCellOf(cityBoxMin[i].z, cityGridZ0, cityGridH), bz = CityCellOf(cityBoxMax[i].z, cityGridZ0, cityGridH);
                    for (int z = az; z <= bz; z++)
                        for (int x = ax; x <= bx; x++)
                        {
                            int c = z * cityGridW + x;
                            if (pass == 0) cursor[c]++;
                            else cityCellItems[cursor[c]++] = i;
                        }
                }
            }
        }

        static int CityCellOf(float v, float origin, int size) => Mathf.Clamp(Mathf.FloorToInt((v - origin) / CityCell), 0, size - 1);

        /// <summary>Where the player looks, kept within 50 degrees of this facade's outward direction.</summary>
        Vector3 LookTowards(Vector3 side)
        {
            Vector3 f = listener ? Vector3.ProjectOnPlane(listener.forward, Vector3.up) : side;
            if (f.sqrMagnitude < 1e-4f) return side;
            return Vector3.RotateTowards(side, f.normalized, 50f * Mathf.Deg2Rad, 0f).normalized;
        }

        /// <summary>Meters from the eye to the facade plane of this side along a direction.</summary>
        float ToFacade(Vector3 side, Vector3 dir) =>
            Mathf.Max(0f, HalfDepth(side) - Vector3.Dot(ListenerPos - hqCenter, side)) / Mathf.Max(0.3f, Vector3.Dot(dir, side));

        HeroPass PlanHeroPass(Vector3 side, float dir)
        {
            Vector3 eye = ListenerPos, look = LookTowards(side);
            HeroPass best = default;
            float bestScore = float.MinValue;
            for (int i = 0; i < 40; i++)
            {
                float yaw = i == 0 ? 0f : Random.Range(-16f, 16f), sign = i % 2 == 0 ? dir : -dir;
                Vector3 d = Quaternion.AngleAxis(yaw, Vector3.up) * look;
                float dist = ToFacade(side, d) + Random.Range(28f, 42f);
                Vector3 pass = eye + d * dist + Vector3.up * Random.Range(1.5f, 9f);
                Vector3 across = Vector3.Cross(Vector3.up, d) * sign;
                var pts = new[]
                {
                    pass - across * 420f + d * 170f + Vector3.up * 150f,
                    pass - across * 150f + d * 55f + Vector3.up * 42f,
                    pass - across * 38f + d * 5f + Vector3.up * 5f,
                    pass,
                    pass + across * 38f + d * 5f + Vector3.up * 4f,
                    pass + across * 150f + d * 60f + Vector3.up * 50f,
                    pass + across * 420f + d * 220f + Vector3.up * 220f,
                };
                var path = new PathCurve(pts);
                float clear = 999f;
                for (float s = 60f; s < path.Length - 60f; s += 6f)
                {
                    Vector3 p = path.At(s);
                    clear = Mathf.Min(clear, CityClear(p));
                    if ((KeepOutsideHq(p, 10f) - p).sqrMagnitude > 0.01f) clear = -10f;
                    if (clear < 0f) break;
                }
                float score = Mathf.Min(clear, 14f) * 3f - Mathf.Abs(yaw) * 0.4f - (dist > 70f ? 8f : 0f);
                if (WallsBetween(eye, pass)) score -= 30f;
                if (Occluded(eye, pass)) score -= 60f;
                if (score <= bestScore) continue;
                bestScore = score;
                best = new HeroPass { pass = pass, points = pts, clear = clear };
            }
            HeroPassClear = best.clear;
            HeroPassPoint = best.pass;
            return best;
        }

        /// <summary>Test hooks: clearance and point of the last planned flyby / battle.</summary>
        public float HeroPassClear { get; private set; }
        public Vector3 HeroPassPoint { get; private set; }
        public float BattleClear { get; private set; }
        public Vector3 BattleCenter { get; private set; }

        /// <summary>
        /// A clear patch of sky close in front of the player's view for the fight (owner: "the effects are too weak": at 120-215 m
        /// the fighters were 1.5-2 % of the screen): 45-80 m beyond the glass, the orbit (across +-<paramref name="radius"/>, depth
        /// +-radius/2, +-7 m) checked against every city box and never closer than 25 m to the glass.
        /// </summary>
        Vector3 PlanBattle(Vector3 side, float radius)
        {
            Vector3 eye = ListenerPos, look = LookTowards(side), best = eye + look * 80f + Vector3.up * 10f;
            float bestScore = float.MinValue;
            for (int i = 0; i < 60; i++)
            {
                float yaw = Random.Range(-14f, 14f);
                Vector3 d = Quaternion.AngleAxis(yaw, Vector3.up) * look;
                float dist = ToFacade(side, d) + radius * 0.5f + Random.Range(90f, 130f); // out over the city (owner: "too close")
                Vector3 p = eye + d * dist + Vector3.up * Random.Range(-4f, 12f); // near eye height: the window frames the sky above only so far
                Vector3 across = Vector3.Cross(Vector3.up, d);
                float clear = CityClear(p);
                for (int k = 0; k < 12 && clear > 0f; k++)
                {
                    float a = k * Mathf.PI / 6f;
                    Vector3 q = p + across * (Mathf.Cos(a) * radius) - d * (Mathf.Sin(a) * radius * 0.5f) + Vector3.up * (k % 2 == 0 ? 15f : -7f); // incl. the figures' height
                    clear = Mathf.Min(clear, CityClear(q));
                    if ((KeepOutsideHq(q, 20f) - q).sqrMagnitude > 0.01f) clear = -5f;
                }
                float score = Mathf.Min(clear - 10f, 10f) * 3f - Mathf.Abs(yaw) * 0.5f - dist * 0.05f - Mathf.Abs(p.y - eye.y) * 0.6f;
                if (Occluded(eye, p)) score -= 80f;
                if (WallsBetween(eye, p)) score -= 25f;
                if (score > bestScore) { bestScore = score; best = p; BattleClear = clear; }
            }
            BattleCenter = best;
            return best;
        }
        IEnumerator Counted(IEnumerator routine, Action done)
        {
            yield return StartCoroutine(routine);
            done();
        }

        // =====================================================================
        // A hero flies up to the window nearest the player and waves
        // =====================================================================

        // ---- Who waves (owner round 32: "always the same one: show all our heroes, equal chances, and if one keeps coming, lower it") ----

        /// <summary>The waving-hero roster: our five built heroes and the two Tripo heroes (never a villain).</summary>
        public enum WaverPick { Ember = 0, Tide = 1, Grove = 2, Spark = 3, Team = 4, Brightbolt = 5, Solvane = 6 }
        public const int WaverCount = 7;

        /// <summary>Test / F9: the next waving hero (-1 = auto, the fair pick). One-shot.</summary>
        public static int WaverForce = -1;
        /// <summary>Who waved last (-1 none) and how often each one waved this session.</summary>
        public static int WaverLast { get; private set; } = -1;
        public static readonly int[] WaverShown = new int[WaverCount];
        static int waverPrev = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetWaverStatics()
        {
            WaverForce = -1;
            WaverLast = waverPrev = -1;
            Array.Clear(WaverShown, 0, WaverShown.Length);
            WaverFigure = null;
            WaverInClear = WaverOutClear = -1f;
        }

        /// <summary>The cast key of a roster entry (HeroFigure.CastKeyOf).</summary>
        static int WaverCast(int pick) => pick switch
        {
            (int)WaverPick.Ember => (int)HeroId.Ember, (int)WaverPick.Tide => (int)HeroId.Tide, (int)WaverPick.Grove => (int)HeroId.Grove,
            (int)WaverPick.Spark => (int)HeroId.Spark, (int)WaverPick.Team => (int)HeroId.Team,
            (int)WaverPick.Brightbolt => HeroFigure.CastBrightbolt, _ => HeroFigure.CastSolvane,
        };

        /// <summary>Can this one come and wave now: baked, and not busy in another event (fighting, at a fire, flying by).</summary>
        static bool WaverAvailable(int pick) => !HeroFigure.IsBusy(WaverCast(pick)) && pick switch
        {
            (int)WaverPick.Brightbolt => TripoSkin.Available(TripoKind.Hero),
            (int)WaverPick.Solvane => TripoSkin.Available(TripoKind.Caped),
            _ => true,
        };

        /// <summary>
        /// Weight of each roster entry for the next pick: equal at the start; 0 for the one shown last (never twice in a row),
        /// x0.5 for the one before it, and x e^(-0.6 n) for every time it was shown more often than the least shown one, so a
        /// hero that has come up a lot fades back until the others catch up.
        /// </summary>
        static float WaverWeight(int i, int last, int prev, int[] shown, int minShown)
        {
            if (i == last) return 0f;
            float w = Mathf.Exp(-0.6f * (shown[i] - minShown));
            if (i == prev) w *= 0.5f;
            return w;
        }

        static int PickWaver(int last, int prev, int[] shown, float roll, Func<int, bool> available)
        {
            int min = int.MaxValue;
            for (int i = 0; i < WaverCount; i++) if (available(i) && shown[i] < min) min = shown[i];
            float total = 0f;
            for (int i = 0; i < WaverCount; i++) if (available(i)) total += WaverWeight(i, last, prev, shown, min);
            if (total <= 0f) return 0;
            float r = roll * total;
            for (int i = 0; i < WaverCount; i++)
            {
                if (!available(i)) continue;
                r -= WaverWeight(i, last, prev, shown, min);
                if (r < 0f) return i;
            }
            for (int i = WaverCount - 1; i >= 0; i--) if (available(i) && i != last) return i;
            return 0;
        }

        /// <summary>Test: <paramref name="picks"/> simulated fair picks from a fresh history (all seven available); one line per pick
        /// plus the counts and the longest repeat run.</summary>
        public static string SimulateWaverPicks(int picks, int seed)
        {
            var rnd = new System.Random(seed);
            var shown = new int[WaverCount];
            int last = -1, prev = -1, repeats = 0;
            var sb = new System.Text.StringBuilder();
            for (int n = 0; n < picks; n++)
            {
                int p = PickWaver(last, prev, shown, (float)rnd.NextDouble(), _ => true);
                if (p == last) repeats++;
                shown[p]++;
                sb.Append($"{n + 1,3} {(WaverPick)p}\n");
                prev = last;
                last = p;
            }
            sb.Append("counts:");
            for (int i = 0; i < WaverCount; i++) sb.Append($" {(WaverPick)i} {shown[i]}");
            sb.Append($"\nsame twice in a row: {repeats}\n");
            return sb.ToString();
        }

        /// <summary>The waving figure of one roster entry (fresh per event, dressed in its own jets / trails, retired after).</summary>
        HeroFigure SpawnWaver(int pick)
        {
            switch (pick)
            {
                case (int)WaverPick.Brightbolt: return SpawnFigure(HeroLook.Team, HeroId.Team, 1f, "Waving Hero (Brightbolt)", TripoKind.Hero);
                case (int)WaverPick.Solvane: return SpawnFigure(HeroLook.Team, HeroId.Team, 1f, "Waving Hero (Solvane)", TripoKind.Caped);
                default:
                {
                    HeroId hero = pick switch
                    {
                        (int)WaverPick.Ember => HeroId.Ember, (int)WaverPick.Tide => HeroId.Tide, (int)WaverPick.Grove => HeroId.Grove,
                        (int)WaverPick.Spark => HeroId.Spark, _ => HeroId.Team,
                    };
                    return SpawnFigure(LookOf(hero), hero, 1f, $"Waving Hero ({hero})");
                }
            }
        }

        /// <summary>The figure of the running wave event (null between events).</summary>
        public static HeroFigure WaverFigure { get; private set; }

        /// <summary>The point on this facade's glass the player is looking through (not just the nearest one), if there is one.</summary>
        bool GlassInView(Vector3 side, out Vector3 point) => GlassInView(side, out point, out _);

        /// <summary>As above, plus that glass's own outward normal (away from the HQ).</summary>
        bool GlassInView(Vector3 side, out Vector3 point, out Vector3 outward)
        {
            point = default;
            outward = side;
            Vector3 eye = ListenerPos, look = LookTowards(side);
            float best = 22f;
            for (int i = 0; i < glassStart.Length && i < glassEnd.Length; i++)
            {
                Vector2 a = new(glassStart[i].x, glassStart[i].z), b = new(glassEnd[i].x, glassEnd[i].z), o = new(eye.x, eye.z), d = new(look.x, look.z);
                Vector2 ab = b - a, n = new(ab.y, -ab.x);
                if (Mathf.Abs(Vector2.Dot(n.normalized, new Vector2(side.x, side.z))) < 0.7f) continue;
                float den = Vector2.Dot(n, d);
                if (Mathf.Abs(den) < 1e-4f) continue;
                float t = Vector2.Dot(n, a - o) / den;
                if (t < 0.2f || t > best) continue;
                Vector2 hit = o + d * t;
                float u = Vector2.Dot(hit - a, ab) / ab.sqrMagnitude;
                if (u < 0f || u > 1f) continue;
                u = Mathf.Clamp(u, 0.04f, 0.96f);
                Vector2 q = a + ab * u;
                best = t;
                point = new Vector3(q.x, 0f, q.y);
                Vector3 nn = new Vector3(n.x, 0f, n.y).normalized;
                if (InsideHq(point + nn * 1.5f)) nn = -nn;
                outward = nn;
            }
            return best < 22f;
        }

        /// <summary>Test hooks: the smallest tower clearance (m) along the last waver's way in / out (beyond 14 m from the glass).</summary>
        public static float WaverInClear { get; private set; } = -1f;
        public static float WaverOutClear { get; private set; } = -1f;

        /// <summary>
        /// The waving hero's way to the glass (arrive) or away from it: 28 candidate curves with random far ends (side, height,
        /// distance), each sampled every ~6 m and scored by its smallest clearance from the city's towers (CityClear); the first
        /// 14 m at the glass don't count (our own facade). The clearest one wins; ties go to the earlier (random) candidate.
        /// </summary>
        PathCurve WaverPath(Vector3 hover, Vector3 outward, Vector3 across, bool arrive)
        {
            PathCurve best = null;
            float bestClear = float.MinValue;
            for (int c = 0; c < 28; c++)
            {
                float side = Random.Range(-1f, 1f);
                PathCurve path;
                if (arrive)
                {
                    Vector3 far = hover + outward * Random.Range(220f, 300f) + across * (side * 220f) + Vector3.up * Random.Range(40f, 120f);
                    path = new PathCurve(far, hover + outward * 60f + across * (side * 30f) + Vector3.up * 15f, hover + outward * 8f + Vector3.up * 1f, hover);
                }
                else
                {
                    Vector3 far = hover + outward * Random.Range(160f, 240f) + across * (side * 200f) + Vector3.up * Random.Range(200f, 300f);
                    path = new PathCurve(hover, hover + outward * 6f + Vector3.up * 8f, hover + outward * 40f + Vector3.up * 60f, far);
                }
                float clear = 999f;
                int n = Mathf.Max(8, Mathf.CeilToInt(path.Length / 6f));
                for (int i = 0; i <= n; i++)
                {
                    Vector3 p = path.At(path.Length * i / n);
                    if ((p - hover).sqrMagnitude < 14f * 14f) continue;
                    clear = Mathf.Min(clear, CityClear(p));
                    // our own tower: never through its footprint below the roof line
                    if (InsideHq(p) && p.y < hover.y + 8f) clear = Mathf.Min(clear, -50f);
                }
                if (clear > bestClear) { bestClear = clear; best = path; }
                if (bestClear > 30f) break; // plenty of room: no need to look further
            }
            if (arrive) WaverInClear = bestClear; else WaverOutClear = bestClear;
            return best;
        }

        /// <summary>Test hook (course build): knocks on the glass heard so far (own hit takes).</summary>
        public static int KnocksOnGlass;

        IEnumerator HeroWaveEvent(EventContext ctx)
        {
            if (!HeroFigure.Available) yield break;
            int pick = WaverForce >= 0 && WaverForce < WaverCount && WaverAvailable(WaverForce) ? WaverForce
                : PickWaver(WaverLast, waverPrev, WaverShown, Random.value, WaverAvailable);
            WaverForce = -1;
            if (!WaverAvailable(pick)) yield break;            // everybody is busy elsewhere: no wave this time
            HeroFigure waver = SpawnWaver(pick);
            if (!waver) yield break;
            waverPrev = WaverLast;
            WaverLast = pick;
            WaverShown[pick]++;
            WaverFigure = waver;
            HeroLook look = waver.Look;
            waver.gameObject.SetActive(false);
            try
            {
                DistanceToGlass(out Vector3 glass, out Vector3 outward);
                // round 36c: the glass the player looks through brings ITS OWN outward normal (before, the nearest pane's normal
                // was kept: on another facade the hero hovered at the wrong side and flew in through the building)
                if (GlassInView(ctx.side, out Vector3 seen, out Vector3 seenOut)) { glass = seen; outward = seenOut; }
                Vector3 across = Across(outward);
                Vector3 eye = ListenerPos;
                Vector3 hover = new Vector3(glass.x, eye.y - 1.36f, glass.z) + outward * 2.6f;
                Quaternion facing = Quaternion.LookRotation(-outward);
                waver.Thrust = 1f;

                // round 36c (owner: "some heroes fly through the buildings on their way to the glass"): the way in and the way out
                // are picked from candidates by their clearance from the city's towers (CityClear grid), never just at random
                var approach = WaverPath(hover, outward, across, true);
                Vector3 start = approach.At(0f);
                waver.transform.SetPositionAndRotation(start, StyleRotation(look, approach.Tangent(0f), 0f));
                waver.Pose = FlyPose(waver);
                waver.SnapPose();
                waver.gameObject.SetActive(true);
                PlayAttached(ctx, waver.gameObject, windClip, 1.1f, 4f, 400f, 0.5f, 1.5f);

                // Fly in fast, then ease out right in front of the glass (rising upright, legs swinging down).
                var st = new FlyState();
                const float approachTime = 5f;
                for (float t = 0f; t < approachTime; t += Time.deltaTime)
                {
                    float k = 1f - Mathf.Pow(1f - t / approachTime, 3f);
                    float d = approach.Length * k;
                    float upright = Mathf.SmoothStep(0f, 1f, (k - 0.8f) / 0.2f);
                    Quaternion flying = Fly(look, st, approach.Tangent(d), Time.deltaTime);
                    waver.transform.SetPositionAndRotation(approach.At(d), Quaternion.Slerp(flying, facing, upright));
                    if (k > 0.84f) waver.Pose = HeroPose.Hover;
                    yield return null;
                }
                waver.Thrust = 0.55f; // a gentle hover jet while he waves

                // Course build: knock knock on the glass first (our own hit takes at the pane, punch pose), then the wave.
                Vector3 pane = new Vector3(glass.x, eye.y - 0.2f, glass.z);
                Vector3 close = hover - outward * 1.6f; // 1 m off the glass: a fist reaches the pane
                for (float t = 0f; t < 0.7f; t += Time.deltaTime)
                {
                    waver.transform.SetPositionAndRotation(Vector3.Lerp(hover, close, Mathf.SmoothStep(0f, 1f, t / 0.7f)), facing);
                    yield return null;
                }
                for (int knock = 0; knock < 3; knock++)
                {
                    waver.Pose = HeroPose.Punch;
                    for (float t = 0f; t < 0.14f; t += Time.deltaTime)
                    {
                        waver.transform.SetPositionAndRotation(close - outward * (0.22f * t / 0.14f), facing);
                        yield return null;
                    }
                    KnocksOnGlass++;
                    OwnFoley.PlayAt(OwnFoley.Pick(OwnFoley.ItemHit), pane, knock == 2 ? 0.9f : 0.7f, 0.04f, 2.5f, 1.15f, 40f);
                    for (float t = 0f; t < 0.28f; t += Time.deltaTime)
                    {
                        waver.transform.SetPositionAndRotation(close - outward * (0.22f * (1f - t / 0.28f)), facing);
                        yield return null;
                    }
                }
                waver.Pose = HeroPose.Hover;
                for (float t = 0f; t < 0.6f; t += Time.deltaTime)
                {
                    waver.transform.SetPositionAndRotation(Vector3.Lerp(close, hover, Mathf.SmoothStep(0f, 1f, t / 0.6f)), facing);
                    yield return null;
                }

                // Hover and wave (arm + a little body bob; a cape ripples on its own), in the hero's own manner (HeroFigure.Style).
                waver.Pose = HeroPose.Wave;
                waver.WaveRate = waver.StyleWaveRate * Random.Range(0.9f, 1.1f);  // each hero waves in its own tempo
                float waveTime = Random.Range(3.5f, 5f);
                for (float t = 0f; t < waveTime; t += Time.deltaTime)
                {
                    float bob = Mathf.Sin(t * 1.6f) * 0.12f;
                    waver.transform.SetPositionAndRotation(hover + Vector3.up * bob, facing * Quaternion.Euler(Mathf.Sin(t * 1.6f + 0.6f) * 2f, Mathf.Sin(t * 0.9f) * 4f, 0f));
                    yield return null;
                }

                // Off again: rise up and away with a gust.
                waver.Pose = FlyPose(waver);
                waver.Thrust = 1f;
                PlayAttached(ctx, waver.gameObject, windClip, 1f, 4f, 400f, 0.6f, 1f);
                OwnFoley.PlayAt(OwnFoley.Pick(OwnFoley.ItemSwish), hover, 1f, 0.05f, 4f, 0.8f, 120f); // off with a swing whoosh
                var leave = WaverPath(hover, outward, across, false);
                st.started = false;
                for (float t = 0f; t < 3.5f; t += Time.deltaTime)
                {
                    float k = Mathf.Pow(t / 3.5f, 2f);
                    float d = leave.Length * k;
                    Quaternion flying = Fly(look, st, leave.Tangent(d), Time.deltaTime);
                    waver.transform.SetPositionAndRotation(leave.At(d), Quaternion.Slerp(facing, flying, Mathf.Clamp01(t / 0.6f)));
                    yield return null;
                }
            }
            finally
            {
                if (WaverFigure == waver) WaverFigure = null;
                Retire(waver, 1.2f);
            }
        }
    }
}
