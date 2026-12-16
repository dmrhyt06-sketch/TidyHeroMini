using System;
using System.Collections.Generic;
using System.IO;
using TidyHero.World;
using UnityEditor;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Builds the "Hexfin Leviathan", our own sky wyvern for the giant-creature world event, as ONE skinned mesh:
    /// a lofted shark-like body (long snout, jaw split along the mouth line), a row of shark dorsal fins, head crest
    /// and pelvic fins, a crescent tail fin, and two tattered bat-like wings (bones + membrane panels with torn,
    /// scalloped trailing edges; the round rips are alpha-clipped in the shader). All colors and glow patterns are
    /// procedural in <c>Shaders/SkyCreature.shader</c>, driven by the part coordinates written here.
    /// Space: meters, head toward +Z, Y up, snout tip at the origin; 23 bones (16 spine, jaw, 3 per wing).
    /// Menu TidyHero → Build Sky Creature writes Resources/SkyCreature/SkyCreature.asset (no scene rebuild needed).
    /// </summary>
    public static partial class SkyCreatureBuilder
    {
        const string Folder = "Assets/_TidyHero/Resources/SkyCreature";
        const string AssetPath = Folder + "/SkyCreature.asset";
        const string ShaderPath = "Assets/_TidyHero/Shaders/SkyCreature.shader";

        const int SpineCount = 16;
        const float SpineStart = 10f, SpineStep = 12f;
        // The spine layout Spine() weights against (set per creature: the Hexfin uses the constants above).
        static int spCount = SpineCount;
        static float spStart = SpineStart, spStep = SpineStep;
        // The head is a rigid skull up to spHeadRigid m behind the snout (bone 0 only), then blends into the neck over spHeadBlend m.
        // (A head skinned to bones 0..2 bent at the mouth corner while the jaw - a child of bone 0 - did not: the corner tore open.)
        static float spHeadRigid, spHeadBlend = 10f;
        const float BodyEnd = 205f;
        const int JawBone = 16, WingL = 17, WingR = 20, BoneCount = 23;

        // Part ids (uv1.x) understood by the shader.
        const float PartBody = 0f, PartFin = 1f, PartMembrane = 2f, PartBone = 3f, PartTooth = 4f;

        static readonly List<Vector3> V = new();
        static readonly List<Vector3> N = new();
        static readonly List<Vector2> U0 = new(), U1 = new(), U2 = new();
        static readonly List<BoneWeight> W = new();
        static readonly List<int> T = new();
        static Vector3[] rest;

        // ---------------- Body profile ----------------

        // Half width, half height and center height along the body (meters behind the snout tip).
        static readonly float[] KeyS = { 0f, 5f, 11f, 18f, 25f, 36f, 50f, 64f, 82f, 105f, 130f, 155f, 180f, 198f, 205f };
        static readonly float[] KeyW = { 0.4f, 2.9f, 5.3f, 7.0f, 6.3f, 8.6f, 13.4f, 14.8f, 13.4f, 10.0f, 6.6f, 4.0f, 2.2f, 1.0f, 0.15f };
        static readonly float[] KeyH = { 0.35f, 2.1f, 3.9f, 5.4f, 5.8f, 8.0f, 12.6f, 14.0f, 12.8f, 9.4f, 6.3f, 3.8f, 2.1f, 1.0f, 0.15f };
        static readonly float[] KeyC = { 0.9f, 0.6f, 0.15f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };

        static float Key(float[] ys, float s)
        {
            s = Mathf.Clamp(s, KeyS[0], KeyS[KeyS.Length - 1]);
            int k = 0;
            while (k < KeyS.Length - 2 && s > KeyS[k + 1]) k++;
            float s0 = KeyS[k], s1 = KeyS[k + 1];
            float t = (s - s0) / (s1 - s0);
            float m0 = Slope(ys, k) * (s1 - s0), m1 = Slope(ys, k + 1) * (s1 - s0);
            float t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * ys[k] + (t3 - 2 * t2 + t) * m0 + (-2 * t3 + 3 * t2) * ys[k + 1] + (t3 - t2) * m1;
        }

        static float Slope(float[] ys, int k)
        {
            int a = Mathf.Max(0, k - 1), b = Mathf.Min(ys.Length - 1, k + 1);
            return (ys[b] - ys[a]) / (KeyS[b] - KeyS[a]);
        }

        static float Bell(float x, float a, float b) => Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01((x - a) / (b - a)) * Mathf.PI));
        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// <summary>Angle from the top of the body in degrees (0 = spine, 90 = flank, 180 = belly), same on both sides.</summary>
        static float AngleFromTop(float thetaDeg)
        {
            float t = Mathf.Repeat(thetaDeg + 90f, 360f) - 90f; // -90..270
            return Mathf.Abs(t - 90f);
        }

        /// <summary>Body surface: theta 0 = right flank (+X), 90 = top, 180 = left, 270 = belly.</summary>
        static Vector3 BodyPoint(float s, float thetaDeg)
        {
            float wx = Key(KeyW, s), hy = Key(KeyH, s), cy = Key(KeyC, s);
            float th = thetaDeg * Mathf.Deg2Rad;
            float c = Mathf.Cos(th), sn = Mathf.Sin(th);
            float a = AngleFromTop(thetaDeg);
            float bump = 1f;
            bump += 0.10f * Mathf.Exp(-(a / 16f) * (a / 16f)) * Smooth(18f, 30f, s) * (1f - Smooth(175f, 200f, s)); // dorsal ridge
            bump += 0.17f * Mathf.Exp(-((a - 52f) / 14f) * ((a - 52f) / 14f)) * Bell(s, 5.5f, 16f);             // brow ridge
            float y = sn * hy * (sn < 0f ? 0.86f : 1f);
            if (sn < 0f && s < 19f) c *= 0.93f;                                                                    // narrower lower jaw
            return new Vector3(c * wx * bump, cy + y * bump, -s);
        }

        static float MeanRadius(float s) => 0.5f * (Key(KeyW, s) + Key(KeyH, s));

        // ---------------- Weights ----------------

        static void AddWeight(List<(int bone, float w)> list, int bone, float w)
        {
            if (w <= 1e-4f) return;
            for (int i = 0; i < list.Count; i++)
                if (list[i].bone == bone) { list[i] = (bone, list[i].w + w); return; }
            list.Add((bone, w));
        }

        static readonly List<(int bone, float w)> scratch = new();

        static void Spine(List<(int bone, float w)> list, float s, float scale)
        {
            if (spHeadRigid > 0f) s = Mathf.Lerp(spStart, s, Smooth(spHeadRigid, spHeadRigid + spHeadBlend, s));
            float f = Mathf.Clamp((s - spStart) / spStep, 0f, spCount - 1);
            int i0 = Mathf.FloorToInt(f);
            int i1 = Mathf.Min(spCount - 1, i0 + 1);
            float k = f - i0;
            k = k * k * (3f - 2f * k);
            AddWeight(list, i0, (1f - k) * scale);
            AddWeight(list, i1, k * scale);
        }

        static BoneWeight Pack()
        {
            scratch.Sort((a, b) => b.w.CompareTo(a.w));
            int n = Mathf.Min(4, scratch.Count);
            float sum = 0f;
            for (int i = 0; i < n; i++) sum += scratch[i].w;
            var bw = new BoneWeight();
            for (int i = 0; i < n; i++)
            {
                float w = scratch[i].w / sum;
                switch (i)
                {
                    case 0: bw.boneIndex0 = scratch[i].bone; bw.weight0 = w; break;
                    case 1: bw.boneIndex1 = scratch[i].bone; bw.weight1 = w; break;
                    case 2: bw.boneIndex2 = scratch[i].bone; bw.weight2 = w; break;
                    default: bw.boneIndex3 = scratch[i].bone; bw.weight3 = w; break;
                }
            }
            scratch.Clear();
            return bw;
        }

        static BoneWeight SpineWeight(float s)
        {
            Spine(scratch, s, 1f);
            return Pack();
        }

        /// <summary>Wing weights by distance out from the body: shoulder, wrist, finger tips; near the flank the body.</summary>
        // Wing joint blend bands (meters out from the body); set per creature (Hexfin: 24..58 and 56..94).
        static float wmA = 24f, wmB = 58f, wtA = 56f, wtB = 94f;

        static BoneWeight WingWeight(float xAbs, float s, float bodyFactor, int wingRoot)
        {
            float wm = Smooth(wmA, wmB, xAbs), wt = Smooth(wtA, wtB, xAbs); // wide blends: joints bend, they do not crease
            float wing = 1f - bodyFactor;
            AddWeight(scratch, wingRoot, (1f - wm) * wing);
            AddWeight(scratch, wingRoot + 1, (wm - wt) * wing);
            AddWeight(scratch, wingRoot + 2, wt * wing);
            if (bodyFactor > 0f) Spine(scratch, s, bodyFactor);
            return Pack();
        }

        // ---------------- Mesh helpers ----------------

        static int Vert(Vector3 p, Vector3 n, Vector2 uv0, float part, float value, Vector2 uv2, BoneWeight w)
        {
            V.Add(p);
            N.Add(n);
            U0.Add(uv0);
            U1.Add(new Vector2(part, value));
            U2.Add(uv2);
            W.Add(w);
            return V.Count - 1;
        }

        /// <summary>Adds a triangle whose front faces <paramref name="hint"/> (Unity: clockwise = front).</summary>
        static void Tri(int a, int b, int c, Vector3 hint)
        {
            Vector3 n = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
            if (n.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(n, hint) < 0f) { T.Add(a); T.Add(c); T.Add(b); }
            else { T.Add(a); T.Add(b); T.Add(c); }
        }

        static void Quad(int a, int b, int c, int d, Vector3 hint)
        {
            Tri(a, b, c, hint);
            Tri(a, c, d, hint);
        }

        static void SmoothNormals(int vStart, int tStart)
        {
            for (int i = vStart; i < V.Count; i++) N[i] = Vector3.zero;
            for (int i = tStart; i < T.Count; i += 3)
            {
                int a = T[i], b = T[i + 1], c = T[i + 2];
                Vector3 n = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                N[a] += n; N[b] += n; N[c] += n;
            }
            for (int i = vStart; i < V.Count; i++) N[i] = N[i].sqrMagnitude > 1e-12f ? N[i].normalized : Vector3.up;
        }

        // ---------------- Body ----------------

        static void Body()
        {
            // Ring stations: dense around the head (the jaw, eyes and brows), coarser along the body.
            var stations = new List<float>();
            for (float s = 0f; s < 24f; s += 0.5f) stations.Add(s);
            for (float s = 24f; s < BodyEnd; s += 1.25f) stations.Add(s);
            stations.Add(BodyEnd);

            // Upper arc -20°..200° and lower arc 200°..340°: the two arcs meet on the mouth line with duplicated
            // vertices, so the lower jaw can open without tearing anything else.
            const int nu = 30, nl = 13;
            const float mouthEnd = 18f;
            var rings = new int[stations.Count][];
            for (int r = 0; r < stations.Count; r++)
            {
                float s = stations[r];
                var ring = new int[nu + nl];
                for (int j = 0; j < nu + nl; j++)
                {
                    bool lower = j >= nu;
                    float th = lower ? Mathf.Lerp(200f, 340f, (j - nu) / (float)(nl - 1)) : Mathf.Lerp(-20f, 200f, j / (float)(nu - 1));
                    Vector3 p = BodyPoint(s, th);
                    float ds = 0.3f;
                    Vector3 dS = BodyPoint(Mathf.Min(BodyEnd, s + ds), th) - BodyPoint(Mathf.Max(0f, s - ds), th);
                    Vector3 dT = BodyPoint(s, th + 1f) - BodyPoint(s, th - 1f);
                    Vector3 n = Vector3.Cross(dS, dT).normalized;
                    if (Vector3.Dot(n, new Vector3(p.x, p.y - Key(KeyC, s), 0f)) < 0f) n = -n;

                    float a = AngleFromTop(th);
                    float R = MeanRadius(s);
                    BoneWeight bw;
                    bool edge = j == 0 || j == nu - 1 || j == nu || j == nu + nl - 1;
                    if (lower && s <= mouthEnd + 4f)
                    {
                        // Lower jaw: fully on the jaw bone from the chin to the mouth corner, blending back to the head behind it.
                        // (It used to stay on the head for the first few meters: the chin then stretched into a curtain
                        // across the open mouth, the "closed rectangle" the owner saw on every creature.)
                        float jaw = s <= mouthEnd ? 1f : 1f - Smooth(mouthEnd, mouthEnd + 4f, s);
                        if (edge && s > mouthEnd) jaw = 0f; // mouth corner stays closed behind the jaw
                        Spine(scratch, s, 1f - jaw);
                        AddWeight(scratch, JawBone, jaw);
                        bw = Pack();
                    }
                    else bw = SpineWeight(s);

                    ring[j] = Vert(p, n, new Vector2(s, a), PartBody, 0f, new Vector2(a * Mathf.Deg2Rad * R, R), bw);
                }
                rings[r] = ring;
            }

            for (int r = 0; r + 1 < stations.Count; r++)
            {
                int[] a = rings[r], b = rings[r + 1];
                for (int j = 0; j + 1 < nu; j++) QuadOut(a[j], a[j + 1], b[j + 1], b[j]);
                for (int j = nu; j + 1 < nu + nl; j++) QuadOut(a[j], a[j + 1], b[j + 1], b[j]);
            }

            // Caps: snout tip and tail tip.
            SnoutCaps(rings[0], nu, new Vector3(0f, Key(KeyC, 0f), 0.5f), JawBone);
            Cap(rings[stations.Count - 1], new Vector3(0f, 0f, -BodyEnd - 0.4f), new Vector3(0f, 0f, -1f), BodyEnd);
        }

        /// <summary>
        /// The snout tip as two caps: the upper arc closes on the head, the lower arc (the chin) on the jaw bone, so the
        /// mouth opens all the way to the front. One cap over the whole ring tied both arcs to one tip and spanned the
        /// open mouth like a lid.
        /// </summary>
        static void SnoutCaps(int[] ring, int nu, Vector3 tip, int jawBone)
        {
            int nl = ring.Length - nu;
            Vector3 n = Vector3.forward;
            int t = Vert(tip, n, new Vector2(0f, 90f), PartBody, 0f, new Vector2(0f, 0.2f), SpineWeight(0f));
            for (int j = 0; j + 1 < nu; j++) Tri(ring[j], ring[j + 1], t, n);
            Tri(ring[nu - 1], ring[0], t, n); // the palate's front edge
            Vector3 chin = Vector3.zero;
            for (int j = nu; j < ring.Length; j++) chin += V[ring[j]];
            chin = chin / nl + new Vector3(0f, 0f, (tip.z - V[ring[0]].z) * 0.6f);
            int c = Vert(chin, n, new Vector2(0f, 150f), PartBody, 0f, new Vector2(0f, 0.2f), new BoneWeight { boneIndex0 = jawBone, weight0 = 1f });
            for (int j = nu; j + 1 < ring.Length; j++) Tri(ring[j], ring[j + 1], c, n);
            Tri(ring[ring.Length - 1], ring[nu], c, n);
        }

        static void QuadOut(int a, int b, int c, int d)
        {
            Vector3 hint = N[a] + N[b] + N[c] + N[d];
            Quad(a, b, c, d, hint);
        }

        static void Cap(int[] ring, Vector3 tip, Vector3 n, float s)
        {
            int t = Vert(tip, n, new Vector2(s, 90f), PartBody, 0f, new Vector2(0f, 0.2f), SpineWeight(s));
            for (int j = 0; j < ring.Length; j++)
            {
                int k = (j + 1) % ring.Length;
                Tri(ring[j], ring[k], t, n);
            }
        }

        // ---------------- Fins ----------------

        /// <summary>
        /// A shark fin: a swept-back leading edge, a concave trailing edge, a diamond cross-section that thins to
        /// the tip. Its base starts a little below <paramref name="basePos"/> so it grows out of the body.
        /// </summary>
        static void Fin(Vector3 basePos, Vector3 along, Vector3 up, float lb, float h, float thick, float sweep, float lag, float part = PartFin)
        {
            along.Normalize();
            up.Normalize();
            Vector3 side = Vector3.Cross(up, along).normalized;
            int vStart = V.Count, tStart = T.Count;
            const int rows = 11;
            var prev = new int[4];
            for (int k = 0; k <= rows; k++)
            {
                float hf = Mathf.Lerp(-0.1f, 1f, k / (float)rows);
                float hc = Mathf.Clamp01(hf);
                float xL = lb * sweep * Mathf.Pow(hc, 1.5f);
                float xT = Mathf.Lerp(lb, lb * sweep, hc) - lb * 0.27f * Mathf.Sin(Mathf.PI * hc) * (1f - 0.3f * hc);
                xT = Mathf.Max(xT, xL);
                if (k == rows) xT = xL;
                float th = thick * Mathf.Pow(1f - hc, 0.8f);
                float xm = Mathf.Lerp(xL, xT, 0.42f);
                Vector3 o = basePos + up * (hf * h);
                Vector3 pL = o + along * xL, pT = o + along * xT, pM = o + along * xm;
                var cur = new int[4];
                BoneWeight Wt(Vector3 p) => SpineWeight(-p.z + Mathf.Max(0f, hf) * lag);
                cur[0] = Vert(pL, Vector3.zero, new Vector2(0f, hc), part, hc, Vector2.zero, Wt(pL));
                cur[1] = Vert(pM - side * th, Vector3.zero, new Vector2(0.42f, hc), part, hc, Vector2.zero, Wt(pM));
                cur[2] = Vert(pT, Vector3.zero, new Vector2(1f, hc), part, hc, Vector2.zero, Wt(pT));
                cur[3] = Vert(pM + side * th, Vector3.zero, new Vector2(0.42f, hc), part, hc, Vector2.zero, Wt(pM));
                if (k > 0)
                {
                    Quad(prev[0], prev[1], cur[1], cur[0], -side);
                    Quad(prev[1], prev[2], cur[2], cur[1], -side);
                    Quad(prev[2], prev[3], cur[3], cur[2], side);
                    Quad(prev[3], prev[0], cur[0], cur[3], side);
                }
                prev = cur;
            }
            SmoothNormals(vStart, tStart);
        }

        static float TopY(float s) => Key(KeyC, s) + Key(KeyH, s) * (1f + 0.1f * Smooth(18f, 30f, s));

        static void Fins()
        {
            // Dorsal row: small on the neck, the big shark fins over the chest, shrinking down the tail.
            (float s, float lb, float h)[] dorsal =
            {
                (26f, 7f, 5f), (37f, 10f, 8.5f), (51f, 16f, 15.5f), (70f, 17.5f, 18f), (90f, 15f, 14f),
                (108f, 12.5f, 11f), (125f, 10f, 8.5f), (141f, 8.5f, 7f), (156f, 7f, 5.5f), (170f, 6f, 4.5f),
            };
            foreach (var f in dorsal)
                Fin(new Vector3(0f, TopY(f.s) - 0.4f, -f.s), Vector3.back, Vector3.up, f.lb, f.h, f.lb * 0.11f, 0.95f, 4f);

            // Crescent tail fin: long upper lobe, shorter lower lobe (both swept back).
            Fin(new Vector3(0f, TopY(184f) - 0.6f, -184f), Vector3.back, new Vector3(0f, 1f, -0.8f), 18f, 30f, 1.7f, 0.7f, 0f);
            Fin(new Vector3(0f, -Key(KeyH, 186f) * 0.8f + 0.5f, -186f), Vector3.back, new Vector3(0f, -1f, -0.65f), 14f, 17f, 1.4f, 0.7f, 0f);

            for (int sideSign = -1; sideSign <= 1; sideSign += 2)
            {
                float x = sideSign;
                // Head crest: a swept-back fin above each eye line.
                Vector3 crest = BodyPoint(16f, sideSign > 0 ? 48f : 132f);
                Fin(crest + new Vector3(-x * 0.5f, -0.4f, 0f), Vector3.back, new Vector3(x * 0.55f, 0.6f, -0.7f), 9f, 12f, 1.0f, 0.9f, 0f);
                // Pelvic fins under the belly.
                Vector3 pelvic = BodyPoint(116f, sideSign > 0 ? -38f : 218f);
                Fin(pelvic + new Vector3(-x * 0.5f, 0.4f, 0f), Vector3.back, new Vector3(x * 0.6f, -0.75f, -0.55f), 10f, 9f, 1.0f, 0.85f, 3f);
            }
        }

        /// <summary>Teeth along both mouth lines: upper ones on the head, lower ones on the jaw (seen when it roars).</summary>
        static void Teeth()
        {
            for (int sideSign = -1; sideSign <= 1; sideSign += 2)
            {
                float th = sideSign > 0 ? -20f : 200f;
                for (float s = 5f; s <= 17f; s += 1.5f)
                {
                    float len = Mathf.Lerp(1.5f, 0.9f, (s - 5f) / 12f);
                    Vector3 p = BodyPoint(s, th);
                    Vector3 inward = new Vector3(-sideSign * 0.45f, 0f, 0f);
                    Spine(scratch, s, 1f);
                    Tooth(p + inward, Vector3.down, len, 0.45f, Pack());
                    AddWeight(scratch, JawBone, 1f);
                    Tooth(p + inward + new Vector3(0f, 0f, -0.75f), Vector3.up, len * 0.85f, 0.4f, Pack());
                }
            }
        }

        static void Tooth(Vector3 b, Vector3 dir, float len, float rad, BoneWeight w)
        {
            int vStart = V.Count, tStart = T.Count;
            Vector3 n1 = Vector3.Cross(dir, Vector3.forward).normalized, n2 = Vector3.Cross(dir, n1).normalized;
            int tip = Vert(b + dir * len, dir, new Vector2(1f, 1f), PartTooth, 0f, Vector2.zero, w);
            var ring = new int[3];
            for (int j = 0; j < 3; j++)
            {
                float a = j / 3f * Mathf.PI * 2f;
                Vector3 off = (n1 * Mathf.Cos(a) + n2 * Mathf.Sin(a)) * rad;
                ring[j] = Vert(b + off - dir * 0.3f, off, new Vector2(0f, 0f), PartTooth, 0f, Vector2.zero, w);
            }
            for (int j = 0; j < 3; j++)
            {
                int k = (j + 1) % 3;
                Tri(ring[j], ring[k], tip, (N[ring[j]] + N[ring[k]]).normalized);
            }
            SmoothNormals(vStart, tStart);
        }

        // ---------------- Wings ----------------

        static Vector3 Mirror(Vector3 p, float sign) => new(p.x * sign, p.y, p.z);

        static void Wing(float sign, int root, int seed)
        {
            var rng = new System.Random(seed);
            float Rand() => (float)rng.NextDouble();

            // Left wing is built at +X then mirrored by sign (-1 = left side, +1 = right side).
            Vector3 sh = new(9.2f, 9.2f, -48f), wr = new(48f, 11.5f, -40f);
            Vector3[] tips = { new(118f, 9.5f, -60f), new(104f, 7.5f, -90f), new(81f, 6.5f, -108f), new(55f, 6.8f, -114f) };
            Vector3 bt = new(8.6f, 8.4f, -94f);
            float uvOffset = sign > 0f ? 300f : 0f;
            Vector3 up = Vector3.up;

            float[] Rag(int count, float scallop)
            {
                // Torn trailing edge: scallop + jagged teeth + one or two deep rips.
                var rag = new float[count];
                for (int j = 0; j < count; j++)
                {
                    float t = j / (float)(count - 1);
                    float tooth = (j % 2 == 0 ? 0.6f : 0.15f) * Rand() * 0.07f;
                    rag[j] = (scallop * Mathf.Sin(Mathf.PI * t) + tooth) * Mathf.Sin(Mathf.PI * t);
                }
                int rips = 1 + (Rand() > 0.5f ? 1 : 0);
                for (int r = 0; r < rips; r++)
                {
                    int j = 3 + rng.Next(Mathf.Max(1, count - 6));
                    rag[j] += 0.2f + 0.16f * Rand();
                    rag[j - 1] += 0.06f;
                    rag[j + 1] += 0.04f;
                }
                rag[0] = 0f;
                rag[count - 1] = 0f;
                return rag;
            }

            int vStart = V.Count, tStart = T.Count;

            // Inner panel: arm (shoulder → wrist) to the last finger, attached along the flank (shoulder → bt).
            {
                const int nu = 16, nv = 13;
                float[] rag = Rag(nu + 1, 0.16f);
                var grid = new int[nu + 1, nv + 1];
                for (int i = 0; i <= nu; i++)
                {
                    float u = i / (float)nu;
                    Vector3 lead = Vector3.Lerp(sh, wr, u);
                    Vector3 trailBase = Vector3.Lerp(bt, tips[3], u);
                    Vector3 trail = Vector3.Lerp(trailBase, lead, rag[i]);
                    for (int k = 0; k <= nv; k++)
                    {
                        float v = k / (float)nv;
                        Vector3 p = Vector3.Lerp(lead, trail, v);
                        p.y -= 2.4f * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * v * 0.8f);
                        float tear = Mathf.Sin(Mathf.PI * u) * Smooth(0.3f, 0.8f, v);
                        float bodyFactor = 1f - Smooth(0f, 0.5f, u); // a wide, soft hand-over: no shear strip at the flank
                        Vector3 pm = Mirror(p, sign);
                        grid[i, k] = Vert(pm, up, new Vector2(p.x + uvOffset, p.z), PartMembrane, tear, Vector2.zero,
                            WingWeight(p.x, -p.z, bodyFactor, root));
                    }
                }
                for (int i = 0; i < nu; i++)
                for (int k = 0; k < nv; k++)
                    Quad(grid[i, k], grid[i + 1, k], grid[i + 1, k + 1], grid[i, k + 1], up);
            }

            // Finger panels: fans from the wrist between neighboring finger bones, each with its own torn edge.
            for (int f = 0; f < 3; f++)
            {
                const int nr = 12, nt = 26;
                float[] rag = Rag(nt + 1, 0.15f);
                var grid = new int[nr + 1, nt + 1];
                for (int k = 0; k <= nt; k++)
                {
                    float t = k / (float)nt;
                    Vector3 edge = Vector3.Lerp(tips[f], tips[f + 1], t);
                    edge = Vector3.Lerp(edge, wr, rag[k]);
                    for (int i = 0; i <= nr; i++)
                    {
                        float r = Mathf.Lerp(0.03f, 1f, i / (float)nr);
                        Vector3 p = Vector3.Lerp(wr, edge, r);
                        p.y -= 2.2f * Mathf.Sin(Mathf.PI * t) * Mathf.Sin(Mathf.PI * r * 0.85f);
                        float tear = Mathf.Sin(Mathf.PI * t) * Smooth(0.3f, 0.75f, r);
                        Vector3 pm = Mirror(p, sign);
                        grid[i, k] = Vert(pm, up, new Vector2(p.x + uvOffset, p.z), PartMembrane, tear, Vector2.zero,
                            WingWeight(p.x, -p.z, 0f, root));
                    }
                }
                for (int i = 0; i < nr; i++)
                for (int k = 0; k < nt; k++)
                    Quad(grid[i, k], grid[i + 1, k], grid[i + 1, k + 1], grid[i, k + 1], up);
            }
            SmoothNormals(vStart, tStart);

            // Bones: arm, four fingers, and a hooked thumb claw at the wrist pointing forward.
            Tube(Mirror(sh, sign), Mirror(wr, sign), 2.5f, 1.7f, root, 0.6f);
            for (int f = 0; f < 4; f++)
                Tube(Mirror(wr, sign), Mirror(tips[f], sign), 1.6f, 0.25f, root, 0f);
            Tube(Mirror(wr, sign), Mirror(wr + new Vector3(5f, 2.2f, 10f), sign), 1.5f, 0.05f, root, 0f);
            Tube(Mirror(new Vector3(9f, 9.5f, -49f), sign), Mirror(new Vector3(12f, 14f, -56f), sign), 2.2f, 0.1f, root, 1f); // shoulder spike
        }

        static void Tube(Vector3 a, Vector3 b, float ra, float rb, int wingRoot, float bodyFactorAtA)
        {
            const int sides = 8, segs = 10;
            Vector3 axis = (b - a).normalized;
            Vector3 n1 = Vector3.Cross(axis, Vector3.up);
            if (n1.sqrMagnitude < 1e-4f) n1 = Vector3.Cross(axis, Vector3.right);
            n1.Normalize();
            Vector3 n2 = Vector3.Cross(axis, n1).normalized;
            int vStart = V.Count, tStart = T.Count;
            var rings = new int[segs + 1, sides];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector3 c = Vector3.Lerp(a, b, t) + Vector3.up * (0.9f * Mathf.Sin(Mathf.PI * t) * (b - a).magnitude / 60f);
                float r = Mathf.Lerp(ra, rb, Mathf.Pow(t, 0.8f));
                float bodyFactor = bodyFactorAtA * (1f - t);
                for (int j = 0; j < sides; j++)
                {
                    float ang = j / (float)sides * Mathf.PI * 2f;
                    Vector3 off = (n1 * Mathf.Cos(ang) + n2 * Mathf.Sin(ang)) * r;
                    Vector3 p = c + off;
                    rings[i, j] = Vert(p, off.normalized, new Vector2(t, 0f), PartBone, 0f, Vector2.zero,
                        WingWeight(Mathf.Abs(p.x), -p.z, bodyFactor, wingRoot));
                }
            }
            for (int i = 0; i < segs; i++)
            for (int j = 0; j < sides; j++)
            {
                int k = (j + 1) % sides;
                Vector3 hint = N[rings[i, j]] + N[rings[i, k]];
                Quad(rings[i, j], rings[i, k], rings[i + 1, k], rings[i + 1, j], hint);
            }
            SmoothNormals(vStart, tStart);
        }

        // ---------------- Build ----------------

        /// <summary>Builds all three sky creatures (Hexfin Leviathan, Marrowhelm Serpent, Glimmerwhip Eel).</summary>
        [MenuItem("TidyHero/Build Sky Creature")]
        public static void Build()
        {
            BuildHexfin();
            BuildSickleclaw();
            BuildGlimmerwhip();
            spHeadRigid = 0f;
        }

        static void BuildHexfin()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            spCount = SpineCount; spStart = SpineStart; spStep = SpineStep; spHeadRigid = 0f;
            wmA = 24f; wmB = 58f; wtA = 56f; wtB = 94f;
            V.Clear(); N.Clear(); U0.Clear(); U1.Clear(); U2.Clear(); W.Clear(); T.Clear(); scratch.Clear();

            rest = new Vector3[BoneCount];
            var names = new string[BoneCount];
            var parents = new int[BoneCount];
            var spineDist = new float[SpineCount];
            for (int i = 0; i < SpineCount; i++)
            {
                spineDist[i] = SpineStart + SpineStep * i;
                rest[i] = new Vector3(0f, 0f, -spineDist[i]);
                names[i] = i == 0 ? "Head" : i < 3 ? $"Neck{i}" : $"Spine{i}";
                parents[i] = -1; // placed in world space along the flight path every frame
            }
            rest[JawBone] = new Vector3(0f, -1.6f, -19.5f); // hinge just behind the mouth corner (in front of it the corner folded into the head)
            names[JawBone] = "Jaw";
            parents[JawBone] = 0;
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1f : 1f;
                int b = side == 0 ? WingL : WingR;
                string n = side == 0 ? "L" : "R";
                rest[b] = new Vector3(9.2f * sign, 9.2f, -48f);
                rest[b + 1] = new Vector3(48f * sign, 11.5f, -40f);
                rest[b + 2] = new Vector3(76f * sign, 10f, -58f);
                names[b] = "Wing" + n + "_Shoulder"; names[b + 1] = "Wing" + n + "_Wrist"; names[b + 2] = "Wing" + n + "_Fingers";
                parents[b] = 3; parents[b + 1] = b; parents[b + 2] = b + 1;
            }

            Body();
            Fins();
            Teeth();
            Wing(-1f, WingL, 7);
            Wing(1f, WingR, 19);

            var mesh = new Mesh { name = "SkyCreature" };
            mesh.indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(V);
            mesh.SetNormals(N);
            mesh.SetUVs(0, U0);
            mesh.SetUVs(1, U1);
            mesh.SetUVs(2, U2);
            mesh.SetTriangles(T, 0);
            mesh.boneWeights = W.ToArray();
            var bind = new Matrix4x4[BoneCount];
            for (int i = 0; i < BoneCount; i++) bind[i] = Matrix4x4.Translate(-rest[i]);
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);

            if (!Directory.Exists(Folder)) Directory.CreateDirectory(Folder);
            AssetDatabase.DeleteAsset(AssetPath);
            var data = ScriptableObject.CreateInstance<SkyCreatureData>();
            data.name = "SkyCreature";
            AssetDatabase.CreateAsset(data, AssetPath);
            AssetDatabase.AddObjectToAsset(mesh, data);

            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            var mat = new Material(shader) { name = "SkyCreature", enableInstancing = false };
            static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out Color c); return c; }
            mat.SetColor("_BodyTop", Hex("#1E2034"));     // charcoal-indigo body (hue-shifted, never pure black)
            mat.SetColor("_BodyFlank", Hex("#263258"));   // navy-tinted charcoal toward the flanks
            mat.SetColor("_Fin", Hex("#15162A"));         // darker fins and wing bones
            mat.SetColor("_FinPanel", Hex("#0F3744"));    // dark teal fin panels
            mat.SetColor("_Belly", Hex("#BCD2E2"));       // ice belly
            mat.SetColor("_BellyLine", Hex("#86A8C6"));
            mat.SetColor("_Membrane", Hex("#1E1D33"));
            mat.SetColor("_MembraneBack", Hex("#5D52B8")); // violet light through the wings
            mat.SetColor("_GlowColor", Hex("#3FF5E0"));    // aqua veins
            mat.SetColor("_GlowViolet", Hex("#8C6CFF"));   // violet-blue throat and gills
            mat.SetColor("_Ink", Hex("#1B1830"));
            mat.SetFloat("_GlowStrength", 3.2f);
            AssetDatabase.AddObjectToAsset(mat, data);

            data.mesh = mesh;
            data.material = mat;
            data.boneNames = names;
            data.boneParents = parents;
            data.boneRest = rest;
            data.spineCount = SpineCount;
            data.spineRestDistance = spineDist;
            data.jawBone = JawBone;
            data.wingLeftRoot = WingL;
            data.wingRightRoot = WingR;
            data.boundsBone = 4;
            data.bodyLength = BodyEnd;
            data.planSpan = 236f;
            data.triangles = T.Count / 3;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(AssetPath);
            Debug.Log($"[TidyHero] Sky creature (Hexfin Leviathan): {V.Count} vertices, {T.Count / 3} triangles, {BoneCount} bones, " +
                      $"span {mesh.bounds.size.x:0} m, length {mesh.bounds.size.z:0} m, built in {watch.Elapsed.TotalSeconds:0.0} s");
        }
    }
}
