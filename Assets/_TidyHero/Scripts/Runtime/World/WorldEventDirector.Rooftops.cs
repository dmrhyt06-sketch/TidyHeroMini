using System.Collections.Generic;
using TidyHero.Environment;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.World
{
    public partial class WorldEventDirector
    {
        // =====================================================================
        // Rooftop life (always on): red aviation beacons blinking on the tallest towers and steam plumes from
        // rooftop vents, drifting with the wind. Built once from the rooftops the HQ can see (incidentSpots), so
        // no scene rebuild is needed. No lights.
        // Every glow and plume has a visible source (owner photo review: a red glow floated in the middle of a roof,
        // steam came out of nothing): each beacon is a striped mast with a lamp housing on the roof corner that faces
        // the HQ, the glow sits on its red lens; each plume rises from an HVAC unit's exhaust stack. All masts and
        // units are ONE runtime mesh (3 submeshes: the helicopter's steel + plum materials and a red lens), no colliders,
        // no shadows: one renderer, 3 draw calls for the whole skyline.
        // =====================================================================

        const int MaxBeacons = 22, MaxSteam = 9;
        const float BeaconMastH = 6f, BeaconLensY = BeaconMastH + 0.3f + 0.35f + 0.35f; // lens center above the roof

        ParticleSystem beaconPs;
        ParticleSystem.Particle[] beaconParticles;
        float[] beaconPhase;
        Color[] beaconBase;
        readonly List<ParticleSystem> steamSystems = new();
        float steamTint = -1f;

        /// <summary>Test hooks: roof positions of the beacon lenses and the steam stack tops, and the fixtures mesh.</summary>
        public readonly List<Vector3> BeaconLensPoints = new();
        public readonly List<Vector3> SteamStackTops = new();
        public MeshRenderer RooftopFixtures { get; private set; }

        void BuildRooftops()
        {
            EnsureExplosionAssets();
            if (incidentSpots.Length == 0 || !additiveMat || !smokeMat) return;
            var root = new GameObject("Rooftop Life").transform;
            root.SetParent(transform, false);
            BeaconLensPoints.Clear();
            SteamStackTops.Clear();

            // Tallest visible roofs get beacons (real cities light the highest ones), spread so no two share a block.
            var spots = new List<Vector3>(incidentSpots);
            spots.Sort((a, b) => b.y.CompareTo(a.y));
            var beacons = new List<Vector3>();
            foreach (Vector3 s in spots)
            {
                if (beacons.Count >= MaxBeacons) break;
                bool crowded = false;
                foreach (Vector3 b in beacons)
                    if ((new Vector2(b.x, b.z) - new Vector2(s.x, s.z)).sqrMagnitude < 45f * 45f) { crowded = true; break; }
                if (!crowded) beacons.Add(s);
            }

            var geo = new RoofGeo();
            var rng = new System.Random(88);

            // Beacon masts on the roof corner facing the HQ (visible from the windows, and real masts sit at the edge).
            var lenses = new List<Vector3>();
            foreach (Vector3 s in beacons)
            {
                RoofBox(s, out Vector3 mn, out Vector3 mx);
                Vector3 toHq = new Vector3(hqCenter.x - s.x, 0f, hqCenter.z - s.z);
                const float inset = 1.6f;
                float cx = toHq.x > 0f ? mx.x - inset : mn.x + inset;
                float cz = toHq.z > 0f ? mx.z - inset : mn.z + inset;
                Vector3 foot = new(cx, mx.y, cz);
                geo.Beacon(foot);
                Vector3 lens = foot + Vector3.up * BeaconLensY;
                lenses.Add(lens);
                BeaconLensPoints.Add(lens);
            }

            // Two dots per beacon: the lamp glow on the lens (only while it flashes, the lens itself is the lamp when off)
            // and a soft halo. Alpha-blended (an additive red only turned the pale sky pink).
            // Particle colors are 8-bit, so the HDR gain (above the bloom threshold) lives in the material.
            var beaconMat = new Material(debrisMat) { name = "WorldFx_Beacon" };
            beaconMat.SetColor("_BaseColor", new Color(2.6f, 2.6f, 2.6f, 1f));
            beaconPs = MakeParticles("Aviation Beacons", root, beaconMat, Mathf.Max(1, lenses.Count * 2));
            var main = beaconPs.main;
            main.startLifetime = 1e6f;
            main.startSpeed = 0f;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var rend = beaconPs.GetComponent<ParticleSystemRenderer>();
            rend.maxParticleSize = 1f;
            beaconParticles = new ParticleSystem.Particle[lenses.Count * 2];
            beaconPhase = new float[lenses.Count];
            beaconBase = new Color[lenses.Count * 2];
            for (int i = 0; i < lenses.Count; i++)
            {
                Vector3 p = lenses[i];
                float dist = Vector3.Distance(p, hqCenter);
                float size = Mathf.Clamp(dist * 0.0075f, 2f, 7f); // a lens-sized glow far away, never a blob bigger than the mast
                beaconPhase[i] = (float)rng.NextDouble();
                for (int k = 0; k < 2; k++)
                {
                    beaconParticles[i * 2 + k] = new ParticleSystem.Particle
                    {
                        position = p,
                        startSize = k == 0 ? size : size * 2.4f,
                        remainingLifetime = 1e6f,
                        startLifetime = 1e6f,
                        startColor = Color.clear,
                    };
                    beaconBase[i * 2 + k] = k == 0 ? new Color(1f, 0.16f, 0.12f, 1f) : new Color(1f, 0.3f, 0.22f, 0.35f);
                }
            }
            beaconPs.Play();
            beaconPs.SetParticles(beaconParticles, beaconParticles.Length);

            // Steam from HVAC units on a few roofs that are NOT beacon roofs, a bit lower down the skyline.
            var steamSpots = new List<Vector3>();
            for (int i = spots.Count - 1; i >= 0 && steamSpots.Count < MaxSteam; i -= 3)
            {
                Vector3 s = spots[i];
                bool clash = false;
                foreach (Vector3 b in beacons) if ((b - s).sqrMagnitude < 30f * 30f) { clash = true; break; }
                foreach (Vector3 o in steamSpots) if ((o - s).sqrMagnitude < 120f * 120f) { clash = true; break; }
                if (!clash) steamSpots.Add(s);
            }
            Vector3 wind = RainOnGlass.Wind;
            foreach (Vector3 s in steamSpots)
            {
                RoofBox(s, out Vector3 mn, out Vector3 mx);
                float hx = Mathf.Max(0f, (mx.x - mn.x) * 0.5f - 6f), hz = Mathf.Max(0f, (mx.z - mn.z) * 0.5f - 6f);
                Vector3 c = new((mn.x + mx.x) * 0.5f, mx.y, (mn.z + mx.z) * 0.5f);
                Vector3 unit = c;
                for (int tries = 0; tries < 12; tries++) // clear of the rooftop plant room
                {
                    unit = c + new Vector3(((float)rng.NextDouble() * 2f - 1f) * hx, 0f, ((float)rng.NextDouble() * 2f - 1f) * hz);
                    if (RoofClear(unit, 4.5f)) break;
                }
                bool alongX = rng.NextDouble() < 0.5;
                Vector3 stackTop = geo.Vent(unit, alongX);
                SteamStackTops.Add(stackTop);

                ParticleSystem ps = MakeParticles("Roof Steam", root, smokeMat, 40);
                ps.transform.position = stackTop + Vector3.up * 0.4f;
                var m = ps.main;
                m.loop = true;
                m.duration = 10f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(13f, 19f);
                m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(2.4f, 3.6f); // starts as wide as the stack, swells as it rises
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new Color(0.96f, 0.96f, 1f, 1f);
                var em = ps.emission;
                em.rateOverTime = 1.3f + (float)rng.NextDouble() * 0.6f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.5f;
                // Rises, slows down, and leans with the wind higher up (all three curves in the same mode).
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(wind.x * 0.6f, wind.x * 1.1f);
                vel.y = new ParticleSystem.MinMaxCurve(2.2f, 3.2f);
                vel.z = new ParticleSystem.MinMaxCurve(wind.z * 0.6f, wind.z * 1.1f);
                var size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.15f, 1.3f), new Keyframe(1f, 7f)));
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
                var col = ps.colorOverLifetime;
                col.enabled = true;
                col.color = Fade(Color.white, new Color(0.9f, 0.9f, 0.95f), 0.5f, 0.04f);
                ps.Simulate(16f, true, true); // already steaming when the doors open
                ps.Play();
                steamSystems.Add(ps);
            }

            RooftopFixtures = geo.Build(root, VehiclePartMaterial("metal"), VehiclePartMaterial("dark"));
            Debug.Log($"[TidyHero] Rooftop life: {lenses.Count} aviation beacons on masts, {steamSystems.Count} steam vents on HVAC units " +
                      $"({geo.Triangles} tris in one mesh).");
        }

        /// <summary>A material of the news helicopter's parts ("metal", "dark"...), so rooftop fixtures match the vehicles.</summary>
        Material VehiclePartMaterial(string part)
        {
            if (helicopter)
                foreach (Renderer r in helicopter.GetComponentsInChildren<Renderer>(true))
                    if (r.gameObject.name == part && r.sharedMaterial) return r.sharedMaterial;
            return null;
        }

        /// <summary>Beacons blink (a quick soft flash every ~1.6 s, each on its own beat); steam takes the sky's tint.</summary>
        void UpdateRooftops()
        {
            if (beaconPs && beaconParticles != null)
            {
                float t = Time.time;
                for (int i = 0; i < beaconPhase.Length; i++)
                {
                    float ph = Mathf.Repeat(t / 1.6f + beaconPhase[i], 1f);
                    float flash = Mathf.Exp(-Mathf.Pow((ph - 0.25f) / 0.15f, 2f)); // soft on/off, never a hard pop
                    for (int k = 0; k < 2; k++)
                    {
                        Color c = beaconBase[i * 2 + k];
                        // Glow: x2.6 (material) above the bloom threshold at the peak; gone when off (the red lens shows).
                        float gain = k == 0 ? Mathf.Lerp(0.5f, 1f, flash) : 0.5f;
                        beaconParticles[i * 2 + k].startColor = new Color(c.r * gain, c.g * gain, c.b * gain, c.a * Mathf.Clamp01(flash * 1.25f));
                    }
                }
                beaconPs.SetParticles(beaconParticles, beaconParticles.Length);
            }

            // Steam color: a white puff on a clear day, greyer under a storm sky (once the tint moved noticeably).
            if (steamSystems.Count > 0)
            {
                Color fog = RenderSettings.fogColor;
                float lum = fog.r * 0.3f + fog.g * 0.59f + fog.b * 0.11f;
                if (Mathf.Abs(lum - steamTint) > 0.01f)
                {
                    steamTint = lum;
                    Color c = Color.Lerp(fog, Color.white, 0.55f);
                    foreach (ParticleSystem ps in steamSystems)
                    {
                        if (!ps) continue;
                        var m = ps.main;
                        m.startColor = c;
                    }
                }
            }
        }

        /// <summary>
        /// Flat-shaded box/cylinder mesh builder for the rooftop fixtures. Submesh 0 = steel (helicopter "metal"),
        /// 1 = plum ("dark"), 2 = red (beacon lenses and mast bands). Sizes are generous: they are seen from 230-1000 m.
        /// </summary>
        sealed class RoofGeo
        {
            readonly List<Vector3> v = new();
            readonly List<Vector3> n = new();
            readonly List<int>[] tris = { new(), new(), new() };
            public int Triangles => (tris[0].Count + tris[1].Count + tris[2].Count) / 3;

            void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                for (int k = 0; k < 4; k++) n.Add(normal);
                tris[sub].Add(i); tris[sub].Add(i + 1); tris[sub].Add(i + 2);
                tris[sub].Add(i); tris[sub].Add(i + 2); tris[sub].Add(i + 3);
            }

            /// <summary>Axis-aligned box standing on <paramref name="bottom"/> (center of its base).</summary>
            public void Box(int sub, Vector3 bottom, Vector3 size)
            {
                Vector3 h = size * 0.5f;
                Vector3 c = bottom + Vector3.up * h.y;
                Vector3 P(float x, float y, float z) => c + new Vector3(x * h.x, y * h.y, z * h.z);
                Quad(sub, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));     // top
                Quad(sub, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1)); // bottom
                Quad(sub, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1)); // -z
                Quad(sub, P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1));     // +z
                Quad(sub, P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1)); // -x
                Quad(sub, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));     // +x
            }

            /// <summary>Upright 10-sided prism (never 8 = 45° facets: the ink pass dashes those).</summary>
            public void Cylinder(int sub, Vector3 bottom, float r, float h, int sides = 10)
            {
                Vector3 top = bottom + Vector3.up * h;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 d0 = new(Mathf.Cos(a0) * r, 0f, Mathf.Sin(a0) * r), d1 = new(Mathf.Cos(a1) * r, 0f, Mathf.Sin(a1) * r);
                    Quad(sub, bottom + d0, top + d0, top + d1, bottom + d1);
                    // caps as thin triangles fanned into a quad with a repeated center
                    Quad(sub, top, top + d1, top + d0, top);
                    Quad(sub, bottom, bottom + d0, bottom + d1, bottom);
                }
            }

            /// <summary>Aviation beacon: plum base plate, red/white striped steel mast, plum lamp housing, red lens, plum cap.</summary>
            public void Beacon(Vector3 foot)
            {
                Box(1, foot, new Vector3(2.2f, 0.3f, 2.2f));
                Vector3 b = foot + Vector3.up * 0.3f;
                const int bands = 4;
                float seg = BeaconMastH / bands;
                for (int i = 0; i < bands; i++)                                    // alternating steel / red bands
                    Box(i % 2 == 0 ? 0 : 2, b + Vector3.up * (i * seg), new Vector3(0.6f, seg, 0.6f));
                Vector3 h = b + Vector3.up * BeaconMastH;
                Cylinder(1, h, 0.85f, 0.35f);                                      // lamp housing
                Cylinder(2, h + Vector3.up * 0.35f, 0.68f, 0.7f);                  // red lens (the glow sits on it)
                Cylinder(1, h + Vector3.up * 1.05f, 0.78f, 0.16f);                 // cap
            }

            /// <summary>HVAC unit with louvre bands and an exhaust stack; returns the stack's top center.</summary>
            public Vector3 Vent(Vector3 foot, bool alongX)
            {
                Vector3 size = alongX ? new Vector3(6f, 2.6f, 3.8f) : new Vector3(3.8f, 2.6f, 6f);
                Box(1, foot, size);                                                // unit body (plum)
                for (int i = 0; i < 3; i++)                                        // steel louvre bands on the sides
                    Box(0, foot + Vector3.up * (0.5f + i * 0.6f), new Vector3(size.x + 0.12f, 0.22f, size.z + 0.12f));
                Box(0, foot + Vector3.up * size.y, new Vector3(size.x - 0.6f, 0.25f, size.z - 0.6f)); // lid
                Vector3 stack = foot + (alongX ? Vector3.right : Vector3.forward) * ((alongX ? size.x : size.z) * 0.5f - 1.3f)
                                     + Vector3.up * (size.y + 0.25f);
                Cylinder(0, stack, 0.85f, 4.2f);                                   // exhaust stack (steel)
                Cylinder(1, stack + Vector3.up * 4.2f, 1.0f, 0.35f);               // plum rain collar
                return stack + Vector3.up * 4.55f;
            }

            public MeshRenderer Build(Transform parent, Material steel, Material plum)
            {
                var go = new GameObject("Rooftop Fixtures");
                go.transform.SetParent(parent, false);
                var mesh = new Mesh { name = "RooftopFixtures" };
                if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.subMeshCount = 3;
                for (int s = 0; s < 3; s++) mesh.SetTriangles(tris[s], s);
                mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                Material fallback = steel ? steel : plum;
                if (!fallback)
                {
                    Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                    fallback = lit ? new Material(lit) : null;
                }
                var red = fallback ? new Material(fallback) { name = "WorldFx_BeaconRed" } : null;
                if (red)
                {
                    red.SetColor("_BaseColor", new Color(0.78f, 0.2f, 0.22f));
                    red.SetColor("_Color", new Color(0.78f, 0.2f, 0.22f));
                }
                mr.sharedMaterials = new[] { steel ? steel : fallback, plum ? plum : fallback, red };
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                return mr;
            }
        }
    }
}
