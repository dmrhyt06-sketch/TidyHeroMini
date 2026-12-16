using System.Collections.Generic;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// "Gloop", our own living goo critter inside specimen_jar v4 "Gloop Jar" (moved from the old serum_vial v7 "Gloop Specimen"
    /// in the lab redesign; the jar keeps the vial's inner volume): a soft blob in the owner's hero color
    /// with darker swirls, three tendrils that swirl around the inside of the glass, two round ink-dot eyes with a
    /// highlight and a tiny lopsided smile (no teeth, no white eye shapes: cozy, never a monster).
    ///
    /// One shared mesh (built once, item space, fits the jar's inner glass: radius ≤ 44 mm of the 42-48 mm belly, between
    /// the 9 mm glass floor and the 105 mm shoulder) on one child renderer; one material per owner. All the motion is in
    /// <c>Resources/Shaders/GloopGoo.shader</c> from _Time: this component only eases <c>_GloopAmp</c> (1 held / carried /
    /// on the rack, <see cref="HeapAmount"/> on the heap) and keeps a per-copy phase seed in the renderer's property block
    /// (re-applied in LateUpdate because TidyItem's highlight / dim tint replaces the block). Rendering only: added in
    /// <see cref="ItemFactory.Create"/> after the colliders, so physics never sees it; no shadows. No allocations per frame.
    /// </summary>
    public class GloopCritter : MonoBehaviour
    {
        public const string Family = "specimen_jar";
        public const int VariantId = 4;

        const float HeapAmount = 0.3f;     // slow idle on the heap
        const float RampPerSecond = 0.8f;

        // Vessel (item space, meters)
        const float Floor = 0.0105f;       // body bottom, just over the glass floor (9.25 mm)
        const float BodyY = 0.0315f, BodyR = 0.029f, BodyLow = 0.021f, BodyUp = 0.026f;

        static readonly int AmpId = Shader.PropertyToID("_GloopAmp");
        static readonly int SeedId = Shader.PropertyToID("_GloopSeed");
        static Mesh mesh;
        static Material[] mats;
        static int built;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            if (mesh) Destroy(mesh);
            if (mats != null) foreach (Material m in mats) if (m) Destroy(m);
            if (shadowMat) Destroy(shadowMat);
            mesh = null;
            mats = null;
            shadowMat = null;
            built = 0;
        }

        MeshRenderer goo;
        TidyItem item;
        MaterialPropertyBlock block;
        float amp, seed;

        public static bool Wants(TidyItemDefinition def) => def && def.family == Family && def.Variant == VariantId;

        /// <summary>Adds the animated critter to a freshly built item (after its colliders and layer are set).</summary>
        public static void Attach(GameObject root, TidyItemDefinition def)
        {
            MeshRenderer r = AddVisual(root, def);
            if (!r) return;
            root.AddComponent<GloopCritter>().goo = r;
        }

        /// <summary>
        /// The clear glass (transparent) casts no shadow, so a glass item looked like it floated over the heap and the shelf
        /// (every item casts a shadow). A copy of the glass mesh with Resources/Shaders/ShadowProxy (only a ShadowCaster pass,
        /// never drawn) grounds it; PlayerInteractor may switch it Off while held, it stays invisible. Called by ItemFactory for
        /// EVERY item with a "__glassClear" part (creature jars, bubbling flasks, test tubes), not only the Gloop jar.
        /// </summary>
        public static void AddGlassShadow(GameObject root, TidyItemDefinition def)
        {
            Mesh glass = null;
            if (def == null || def.meshes == null) return;
            foreach (Mesh m in def.meshes) if (m && m.name.EndsWith("__glassClear")) { glass = m; break; }
            if (!glass) return;
            if (!shadowMat)
            {
                Shader sh = Resources.Load<Shader>("Shaders/ShadowProxy");
                if (!sh) return;
                shadowMat = new Material(sh) { name = "Gloop_GlassShadow", hideFlags = HideFlags.DontSave };
            }
            var go = new GameObject("Glass Shadow");
            go.layer = root.layer;
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = glass;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = shadowMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;   // its shader has only a ShadowCaster pass
            mr.receiveShadows = false;
        }

        static Material shadowMat;

        /// <summary>Just the critter renderer (album thumbnails): standing still, eyes open.</summary>
        public static MeshRenderer AddVisual(GameObject root, TidyItemDefinition def)
        {
            if (!Wants(def)) return null;
            Material mat = MaterialFor(def.owner);
            if (!mat) return null;
            var go = new GameObject("Gloop");
            go.layer = root.layer;
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = SharedMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            return mr;
        }

        void Start()
        {
            item = GetComponent<TidyItem>();
            block = new MaterialPropertyBlock();
            seed = Mathf.Repeat(++built * 0.6180339f, 1f) * 40f;   // copies never move in step
            amp = item && (item.IsHeld || item.IsPlaced) ? 1f : HeapAmount;
        }

        void LateUpdate()
        {
            if (!goo) return;
            bool active = item && (item.IsHeld || item.IsPlaced);
            amp = Mathf.MoveTowards(amp, active ? 1f : HeapAmount, Time.deltaTime * RampPerSecond);
            // After everything else this frame: TidyItem.ApplyTint replaces (or clears) the whole block.
            goo.GetPropertyBlock(block);
            block.SetFloat(AmpId, amp);
            block.SetFloat(SeedId, seed);
            goo.SetPropertyBlock(block);
        }

        // ---------------- Materials ----------------

        static Material MaterialFor(HeroId owner)
        {
            mats ??= new Material[5];
            int i = Mathf.Clamp((int)owner, 0, mats.Length - 1);
            if (mats[i]) return mats[i];
            Shader sh = Resources.Load<Shader>("Shaders/GloopGoo");
            if (!sh) { Debug.LogWarning("[TidyHero] Gloop: Resources/Shaders/GloopGoo missing, vial stays empty."); return null; }
            Color c = HeroInfo.Color(owner);
            Color.RGBToHSV(c, out float h, out float s, out float v);
            // Darker swirls: hue nudged toward violet along the short way (yellow -> amber, red -> berry), never black.
            float toViolet = Mathf.Repeat(0.78f - h + 0.5f, 1f) - 0.5f;
            Color swirl = Color.HSVToRGB(Mathf.Repeat(h + Mathf.Sign(toViolet) * 0.05f, 1f), Mathf.Clamp01(s * 1.05f + 0.05f), v * 0.56f);
            var m = new Material(sh) { name = $"Gloop_{owner}", hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", c);
            m.SetColor("_SwirlColor", swirl);
            m.SetFloat("_Floor", Floor);
            m.SetFloat("_GloopAmp", HeapAmount);
            mats[i] = m;
            return m;
        }

        // ---------------- Mesh ----------------

        enum Part { Body = 0, Tendril = 1, Eye = 2, Shine = 3, Smile = 4 }

        static List<Vector3> pos, nrm;
        static List<Vector4> uv0, uv1;
        static List<int> tris;

        static Mesh SharedMesh()
        {
            if (mesh) return mesh;
            pos = new List<Vector3>(); nrm = new List<Vector3>(); uv0 = new List<Vector4>(); uv1 = new List<Vector4>(); tris = new List<int>();

            AddBody();
            AddTendril(0, 80f, 3.4f, 0.104f, 0.0);
            AddTendril(1, 190f, 3.0f, 0.090f, 2.1);
            AddTendril(2, 290f, 3.6f, 0.078f, 4.3);
            for (int side = -1; side <= 1; side += 2) AddEye(side);
            AddSmile();

            mesh = new Mesh { name = "Gloop Critter", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            Bounds b = mesh.bounds;
            b.Expand(0.006f);   // room for the swirl, squash and the wave (stays inside the vial's bounds)
            mesh.bounds = b;
            mesh.UploadMeshData(true);
            pos = nrm = null; uv0 = uv1 = null; tris = null;
            return mesh;
        }

        static void Vert(Vector3 p, Vector3 n, Part part, float along, float phase, Vector3 pivot)
        {
            pos.Add(p);
            nrm.Add(n.normalized);
            uv0.Add(new Vector4((float)part, along, phase, 0f));
            uv1.Add(new Vector4(pivot.x, pivot.y, pivot.z, 0f));
        }

        /// <summary>Quads between consecutive rings of <paramref name="around"/> vertices (wrapped), from vertex <paramref name="start"/>.</summary>
        static void Rings(int start, int rings, int around)
        {
            for (int r = 0; r < rings - 1; r++)
                for (int k = 0; k < around; k++)
                {
                    int a = start + r * around + k, b = start + r * around + (k + 1) % around;
                    int c = a + around, d = b + around;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
        }

        /// <summary>Fan from a cap vertex to a ring (pointing out along the ring's winding side).</summary>
        static void Fan(int tip, int ring, int around, bool flip)
        {
            for (int k = 0; k < around; k++)
            {
                int a = ring + k, b = ring + (k + 1) % around;
                if (flip) { tris.Add(tip); tris.Add(a); tris.Add(b); }   // start cap (ring runs clockwise seen from outside)
                else { tris.Add(tip); tris.Add(b); tris.Add(a); }        // end cap
            }
        }

        // Body: two half ellipsoids (fuller bottom sitting on the floor, rounder top), around Y.
        static Vector3 BodyPoint(float elev, float az, out Vector3 n)
        {
            float ry = elev < 0f ? BodyLow : BodyUp;
            float ce = Mathf.Cos(elev), se = Mathf.Sin(elev);
            var dir = new Vector3(Mathf.Sin(az), 0f, -Mathf.Cos(az));   // az 0 = front (-Z)
            Vector3 p = dir * (BodyR * ce) + Vector3.up * (BodyY + ry * se);
            n = (dir * (ce / BodyR) + Vector3.up * (se / ry)).normalized;
            return p;
        }

        static Vector3 BodyAt(float y, float az, out Vector3 n)
        {
            float ry = y < BodyY ? BodyLow : BodyUp;
            float elev = Mathf.Asin(Mathf.Clamp((y - BodyY) / ry, -1f, 1f));
            return BodyPoint(elev, az, out n);
        }

        static void AddBody()
        {
            const int around = 24, rings = 15;   // rings exclude the poles
            int start = pos.Count;
            for (int r = 1; r <= rings; r++)
            {
                float elev = Mathf.Lerp(-90f, 90f, r / (float)(rings + 1)) * Mathf.Deg2Rad;
                for (int k = 0; k < around; k++)
                {
                    float az = k * Mathf.PI * 2f / around;
                    Vector3 p = BodyPoint(elev, az, out Vector3 n);
                    Vert(p, n, Part.Body, 0f, 0f, Vector3.zero);
                }
            }
            Rings(start, rings, around);
            int bottom = pos.Count;
            Vert(new Vector3(0f, BodyY - BodyLow, 0f), Vector3.down, Part.Body, 0f, 0f, Vector3.zero);
            int top = pos.Count;
            Vert(new Vector3(0f, BodyY + BodyUp, 0f), Vector3.up, Part.Body, 0f, 0f, Vector3.zero);
            Fan(bottom, start, around, true);
            Fan(top, start + (rings - 1) * around, around, false);
        }

        // Tendril: a tapering tube spiraling up from inside the body along the inner glass.
        static Vector3 Spine(float s, float az0, float spin, float top, double ph)
        {
            float az = (az0 * Mathf.Deg2Rad) + s * spin;
            float r = Mathf.Lerp(0.014f, 0.032f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s / 0.4f)))
                      + 0.0018f * Mathf.Sin(s * 9f + (float)ph);
            float y = Mathf.Lerp(0.038f, top, s);
            return new Vector3(r * Mathf.Sin(az), y, -r * Mathf.Cos(az));
        }

        static void AddTendril(int index, float az0, float spin, float top, double ph)
        {
            const int around = 8, rings = 18, capRings = 3;
            float phase = (float)ph + index * 0.9f;
            Vector3 root = Spine(0f, az0, spin, top, ph);
            int start = pos.Count;
            Vector3 lastT = Vector3.up, lastN = Vector3.right, lastC = Vector3.zero;
            float lastR = 0f;
            for (int r = 0; r < rings; r++)
            {
                float s = r / (float)(rings - 1);
                Vector3 c = Spine(s, az0, spin, top, ph);
                Vector3 T = (Spine(Mathf.Min(1f, s + 0.02f), az0, spin, top, ph) - Spine(Mathf.Max(0f, s - 0.02f), az0, spin, top, ph)).normalized;
                Vector3 radial = new Vector3(c.x, 0f, c.z);
                Vector3 N = Vector3.ProjectOnPlane(radial.sqrMagnitude > 1e-8f ? radial : Vector3.right, T).normalized;
                Vector3 B = Vector3.Cross(N, T);   // ring runs like the body's (outward winding)
                float tr = Mathf.Lerp(0.0088f, 0.0030f, Mathf.Pow(s, 0.8f)) * (1f + 0.16f * Mathf.Sin(s * 13f + phase));   // gooey bulges
                for (int k = 0; k < around; k++)
                {
                    float a = k * Mathf.PI * 2f / around;
                    Vector3 d = N * Mathf.Cos(a) + B * Mathf.Sin(a);
                    Vert(c + d * tr, d, Part.Tendril, s, phase, root);
                }
                lastT = T; lastN = N; lastC = c; lastR = tr;
            }
            // rounded tip
            Vector3 lastB = Vector3.Cross(lastN, lastT);
            for (int q = 1; q <= capRings; q++)
            {
                float al = q / (float)(capRings + 1) * Mathf.PI * 0.5f;
                for (int k = 0; k < around; k++)
                {
                    float a = k * Mathf.PI * 2f / around;
                    Vector3 d = lastN * Mathf.Cos(a) + lastB * Mathf.Sin(a);
                    Vector3 n = d * Mathf.Cos(al) + lastT * Mathf.Sin(al);
                    Vert(lastC + d * (lastR * Mathf.Cos(al)) + lastT * (lastR * Mathf.Sin(al)), n, Part.Tendril, 1f, phase, root);
                }
            }
            Rings(start, rings + capRings, around);
            int tip = pos.Count;
            Vert(lastC + lastT * lastR, lastT, Part.Tendril, 1f, phase, root);
            Fan(tip, start + (rings + capRings - 1) * around, around, false);
        }

        // Small ellipsoid with its own axes (eyes, highlights).
        static void AddEllipsoid(Vector3 c, Vector3 right, Vector3 up, Vector3 fwd, Vector3 radii, Part part, Vector3 pivot, int around, int rings)
        {
            int start = pos.Count;
            for (int r = 1; r <= rings; r++)
            {
                float lat = Mathf.Lerp(-90f, 90f, r / (float)(rings + 1)) * Mathf.Deg2Rad;
                for (int k = 0; k < around; k++)
                {
                    float lon = k * Mathf.PI * 2f / around;
                    // unit sphere with "up" as the pole axis
                    Vector3 u = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    Vector3 p = c + right * (u.x * radii.x) + up * (u.y * radii.y) + fwd * (u.z * radii.z);
                    Vector3 n = right * (u.x / radii.x) + up * (u.y / radii.y) + fwd * (u.z / radii.z);
                    Vert(p, n, part, 0f, 0f, pivot);
                }
            }
            Rings(start, rings, around);
            int bottom = pos.Count;
            Vert(c - up * radii.y, -up, part, 0f, 0f, pivot);
            int top = pos.Count;
            Vert(c + up * radii.y, up, part, 0f, 0f, pivot);
            Fan(bottom, start, around, true);
            Fan(top, start + (rings - 1) * around, around, false);
        }

        static void AddEye(int side)
        {
            float az = side * 0.36f;
            Vector3 s = BodyAt(0.0395f, az, out Vector3 n);
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n).normalized;
            Vector3 right = Vector3.Cross(up, n);
            Vector3 c = s - n * 0.0003f;   // barely sunk in: a full round eye, not a half-lidded one
            var radii = new Vector3(0.0052f, 0.0064f, 0.0030f);
            AddEllipsoid(c, right, up, n, radii, Part.Eye, c, 12, 8);
            // highlight: upper left as seen from the front
            Vector3 left = Vector3.ProjectOnPlane(Vector3.left, n).normalized;
            Vector3 h = c + n * 0.0026f + up * 0.0024f + left * 0.0016f;
            AddEllipsoid(h, right, up, n, new Vector3(0.0019f, 0.0019f, 0.0010f), Part.Shine, c, 8, 5);
        }

        static void AddSmile()
        {
            const int along = 11, around = 6;
            const float half = 0.19f, yc = 0.0315f, dip = 0.0024f, tube = 0.0011f;
            Vector3 pivot = BodyAt(yc - dip, 0f, out _);
            int start = pos.Count;
            var spine = new Vector3[along];
            for (int i = 0; i < along; i++)
            {
                float u = Mathf.Lerp(-1f, 1f, i / (float)(along - 1));
                float y = yc - dip * (1f - u * u) + (u > 0f ? 0.0006f * u : 0f);   // a little lopsided: mischievous
                spine[i] = BodyAt(y, u * half, out Vector3 n) - n * 0.0002f;
            }
            for (int i = 0; i < along; i++)
            {
                Vector3 T = (spine[Mathf.Min(along - 1, i + 1)] - spine[Mathf.Max(0, i - 1)]).normalized;
                BodyAt(spine[i].y, Mathf.Lerp(-half, half, i / (float)(along - 1)), out Vector3 n);
                Vector3 N = Vector3.ProjectOnPlane(n, T).normalized;
                Vector3 B = Vector3.Cross(N, T);   // ring runs like the body's (outward winding)
                for (int k = 0; k < around; k++)
                {
                    float a = k * Mathf.PI * 2f / around;
                    Vector3 d = N * Mathf.Cos(a) + B * Mathf.Sin(a);
                    Vert(spine[i] + d * tube, d, Part.Smile, 0f, 0f, pivot);
                }
            }
            Rings(start, along, around);
            int capA = pos.Count;
            Vert(spine[0], (spine[0] - spine[1]).normalized, Part.Smile, 0f, 0f, pivot);
            int capB = pos.Count;
            Vert(spine[along - 1], (spine[along - 1] - spine[along - 2]).normalized, Part.Smile, 0f, 0f, pivot);
            Fan(capA, start, around, true);
            Fan(capB, start + (along - 1) * around, around, false);
        }
    }
}
