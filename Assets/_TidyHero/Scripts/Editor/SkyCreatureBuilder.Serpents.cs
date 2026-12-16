using System.Collections.Generic;
using System.IO;
using TidyHero.World;
using UnityEditor;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// The two newer sky creatures, built with the same loft / skin tools as the Hexfin Leviathan:
    /// <list type="bullet">
    /// <item>Sickleclaw (kind 1, replaced the Marrowhelm serpent, the Scorchmaw and the Gearjaw): the red mecha serpent with two scythe arms, see BuildSickleclaw.</item>
    /// <item>Glimmerwhip Eel (kind 2): a slim teal ribbon eel with pale chevron bands, soft dorsal / ventral frills,
    /// two swept ear fins and four long trailing streamers (own bone chains) that end in glowing hexagon lanterns.</item>
    /// </list>
    /// Part ids added for them (uv1.x): 5 sheet (sail / frill; uv0 = scallop coordinate, height 0..1),
    /// 6 streamer (uv0 = t along, angle from top), 7 lantern (uv0 = local hex coordinates, -1..1).
    /// The shader picks the look from the material's <c>_Style</c> (0 Hexfin, 1 Sickleclaw, 2 Glimmerwhip).
    /// </summary>
    public static partial class SkyCreatureBuilder
    {
        const string SicklePath = Folder + "/SkyCreature_Sickleclaw.asset";
        const string OldGearPath = Folder + "/SkyCreature_Gearjaw.asset";
        const string OldScorchPath = Folder + "/SkyCreature_Scorchmaw.asset";
        const string OldMarrowPath = Folder + "/SkyCreature_Marrowhelm.asset";
        const string GlimmerPath = Folder + "/SkyCreature_Glimmerwhip.asset";
        const float PartSheet = 5f, PartStreamer = 6f, PartLantern = 7f;


        // ---------------- Generic loft (profile of the creature being built) ----------------

        static float[] pS, pW, pH, pC;
        static float pEnd, pMouthEnd, pLowerJaw = 0.93f, pBelly = 0.86f;
        static float pSquare = 1f; // cross-section exponent: 1 = ellipse, < 1 = boxy (the machine's hull)
        static System.Func<float, float, float> pBump; // (s, angle from top) -> radial multiplier
        static bool pHex; // flat-topped hexagon cross-section (hard shoulders, a ridge down each flank) instead of the superellipse
        static System.Func<float, float> pJoint; // s -> 0..1 written to the body's uv1.y (Sickleclaw: glow lines in the joints)

        static float PK(float[] ys, float s)
        {
            s = Mathf.Clamp(s, pS[0], pS[pS.Length - 1]);
            int k = 0;
            while (k < pS.Length - 2 && s > pS[k + 1]) k++;
            float s0 = pS[k], s1 = pS[k + 1];
            float t = (s - s0) / (s1 - s0);
            float m0 = PSlope(ys, k) * (s1 - s0), m1 = PSlope(ys, k + 1) * (s1 - s0);
            float t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * ys[k] + (t3 - 2 * t2 + t) * m0 + (-2 * t3 + 3 * t2) * ys[k + 1] + (t3 - t2) * m1;
        }

        static float PSlope(float[] ys, int k)
        {
            int a = Mathf.Max(0, k - 1), b = Mathf.Min(ys.Length - 1, k + 1);
            return (ys[b] - ys[a]) / (pS[b] - pS[a]);
        }

        /// <summary>Loft surface: theta 0 = right flank (+X), 90 = top, 180 = left, 270 = belly.</summary>
        static Vector3 LoftPoint(float s, float thetaDeg)
        {
            float wx = PK(pW, s), hy = PK(pH, s), cy = PK(pC, s);
            float th = thetaDeg * Mathf.Deg2Rad;
            float c = Mathf.Cos(th), sn = Mathf.Sin(th);
            if (pHex)
            {
                // r = 1 at the corners (0, 60, 120 ... deg): flat top / bottom, a ridge on each flank; y rescaled so the top stays at H.
                float m = Mathf.Repeat(thetaDeg, 60f) - 30f;
                float hr = 0.8660254f / Mathf.Cos(m * Mathf.Deg2Rad);
                c *= hr;
                sn *= hr / 0.8660254f;
            }
            else if (pSquare != 1f)
            {
                c = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), pSquare);
                sn = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), pSquare);
            }
            float a = AngleFromTop(thetaDeg);
            float bump = pBump != null ? pBump(s, a) : 1f;
            float y = sn * hy * (sn < 0f ? pBelly : 1f);
            if (sn < 0f && s < pMouthEnd + 1f) c *= pLowerJaw;
            return new Vector3(c * wx * bump, cy + y * bump, -s);
        }

        static float LoftR(float s) => 0.5f * (PK(pW, s) + PK(pH, s));
        static float LoftTop(float s) => LoftPoint(s, 90f).y;
        static float LoftBottom(float s) => LoftPoint(s, 270f).y;

        /// <summary>The body tube (same layout as the Hexfin's: upper arc and lower jaw arc meet on the mouth line).</summary>
        static void LoftBody(List<float> stations, int nu, int nl, float snoutTip)
        {
            var rings = new int[stations.Count][];
            for (int r = 0; r < stations.Count; r++)
            {
                float s = stations[r];
                var ring = new int[nu + nl];
                for (int j = 0; j < nu + nl; j++)
                {
                    bool lower = j >= nu;
                    float th = lower ? Mathf.Lerp(200f, 340f, (j - nu) / (float)(nl - 1)) : Mathf.Lerp(-20f, 200f, j / (float)(nu - 1));
                    Vector3 p = LoftPoint(s, th);
                    const float ds = 0.3f;
                    Vector3 dS = LoftPoint(Mathf.Min(pEnd, s + ds), th) - LoftPoint(Mathf.Max(0f, s - ds), th);
                    Vector3 dT = LoftPoint(s, th + 1f) - LoftPoint(s, th - 1f);
                    Vector3 n = Vector3.Cross(dS, dT).normalized;
                    if (Vector3.Dot(n, new Vector3(p.x, p.y - PK(pC, s), 0f)) < 0f) n = -n;

                    float a = AngleFromTop(th);
                    float R = LoftR(s);
                    BoneWeight bw;
                    bool edge = j == 0 || j == nu - 1 || j == nu || j == nu + nl - 1;
                    if (lower && s <= pMouthEnd + 4f)
                    {
                        // The whole chin rides the jaw (see Body: a chin left on the head stretched into a lid over the open mouth).
                        float jaw = s <= pMouthEnd ? 1f : 1f - Smooth(pMouthEnd, pMouthEnd + 4f, s);
                        if (edge && s > pMouthEnd) jaw = 0f;
                        Spine(scratch, s, 1f - jaw);
                        AddWeight(scratch, JawBoneOf, jaw);
                        bw = Pack();
                    }
                    else bw = SpineWeight(s);
                    ring[j] = Vert(p, n, new Vector2(s, a), PartBody, pJoint != null ? pJoint(s) : 0f, new Vector2(a * Mathf.Deg2Rad * R, R), bw);
                }
                rings[r] = ring;
            }
            for (int r = 0; r + 1 < stations.Count; r++)
            {
                int[] a = rings[r], b = rings[r + 1];
                for (int j = 0; j + 1 < nu; j++) QuadOut(a[j], a[j + 1], b[j + 1], b[j]);
                for (int j = nu; j + 1 < nu + nl; j++) QuadOut(a[j], a[j + 1], b[j + 1], b[j]);
            }
            SnoutCaps(rings[0], nu, new Vector3(0f, PK(pC, 0f), snoutTip), JawBoneOf);
            LoftCap(rings[stations.Count - 1], new Vector3(0f, 0f, -pEnd - 0.4f), Vector3.back, pEnd);
        }

        static int JawBoneOf = JawBone;

        static void LoftCap(int[] ring, Vector3 tip, Vector3 n, float s)
        {
            int t = Vert(tip, n, new Vector2(s, 90f), PartBody, 0f, new Vector2(0f, 0.2f), SpineWeight(s));
            for (int j = 0; j < ring.Length; j++) Tri(ring[j], ring[(j + 1) % ring.Length], t, n);
        }

        static void LoftTeeth(float s0, float s1, float step, float len0, float len1, float rad, float inset)
        {
            for (int sideSign = -1; sideSign <= 1; sideSign += 2)
            {
                float th = sideSign > 0 ? -20f : 200f;
                for (float s = s0; s <= s1; s += step)
                {
                    float len = Mathf.Lerp(len0, len1, (s - s0) / Mathf.Max(0.01f, s1 - s0));
                    Vector3 p = LoftPoint(s, th) + new Vector3(-sideSign * inset, 0f, 0f);
                    Spine(scratch, s, 1f);
                    Tooth(p, Vector3.down, len, rad, Pack());
                    AddWeight(scratch, JawBoneOf, 1f);
                    Tooth(p + new Vector3(0f, 0f, -step * 0.5f), Vector3.up, len * 0.85f, rad * 0.9f, Pack());
                }
            }
        }

        /// <summary>A tapered tube skinned to the spine (sail spines, cheek bones). The far end lags <paramref name="lag"/> m.</summary>
        static void SpineTube(Vector3 a, Vector3 b, float ra, float rb, float lag, float part, int sides = 6, int segs = 6)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 n1 = Vector3.Cross(axis, Vector3.right);
            if (n1.sqrMagnitude < 1e-4f) n1 = Vector3.Cross(axis, Vector3.up);
            n1.Normalize();
            Vector3 n2 = Vector3.Cross(axis, n1).normalized;
            int vStart = V.Count, tStart = T.Count;
            var rings = new int[segs + 1, sides];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector3 c = Vector3.Lerp(a, b, t);
                float r = Mathf.Lerp(ra, rb, Mathf.Pow(t, 0.9f));
                for (int j = 0; j < sides; j++)
                {
                    float ang = j / (float)sides * Mathf.PI * 2f;
                    Vector3 off = (n1 * Mathf.Cos(ang) + n2 * Mathf.Sin(ang)) * r;
                    rings[i, j] = Vert(c + off, off.normalized, new Vector2(t, 0f), part, 0f, Vector2.zero, SpineWeight(-c.z + t * lag));
                }
            }
            for (int i = 0; i < segs; i++)
            for (int j = 0; j < sides; j++)
            {
                int k = (j + 1) % sides;
                Quad(rings[i, j], rings[i, k], rings[i + 1, k], rings[i + 1, j], N[rings[i, j]] + N[rings[i, k]]);
            }
            int tip = Vert(b + axis * rb, axis, new Vector2(1f, 0f), part, 0f, Vector2.zero, SpineWeight(-b.z + lag));
            for (int j = 0; j < sides; j++) Tri(rings[segs, j], rings[segs, (j + 1) % sides], tip, axis);
            SmoothNormals(vStart, tStart);
        }

        /// <summary>
        /// A thin sheet on the dorsal (or ventral) line between <paramref name="s0"/> and <paramref name="s1"/>: <paramref name="n"/>
        /// round scallops (peaks at the spines), swept back, hump-shaped overall. Optional spines are tubes along the peaks.
        /// </summary>
        static void Sheet(float s0, float s1, float hMax, int n, float sweep, float lag, float baseDrop, bool down, float spineR,
                          float ripple = 0f)
        {
            int nu = n * 8, nv = 8;
            int vStart = V.Count, tStart = T.Count;
            var grid = new int[nu + 1, nv + 1];
            float dir = down ? -1f : 1f;
            for (int i = 0; i <= nu; i++)
            {
                float u = i / (float)nu;
                float s = Mathf.Lerp(s0, s1, u);
                float env = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * u)), 0.55f);
                float local = u * n - Mathf.Floor(u * n);
                float sn = Mathf.Sin(Mathf.PI * local);
                float scal = 0.68f + 0.32f * sn * sn;
                float hEdge = hMax * env * scal;
                float baseY = (down ? LoftBottom(s) : LoftTop(s)) - dir * baseDrop;
                for (int k = 0; k <= nv; k++)
                {
                    float v = k / (float)nv;
                    float h = v * hEdge;
                    float x = ripple * v * v * Mathf.Sin(s * 0.55f);
                    var p = new Vector3(x, baseY + dir * h, -s - h * sweep);
                    grid[i, k] = Vert(p, Vector3.right, new Vector2(u * n, v), PartSheet, scal, new Vector2(s, h),
                        SpineWeight(s + h * sweep + v * lag));
                }
            }
            for (int i = 0; i < nu; i++)
            for (int k = 0; k < nv; k++)
                Quad(grid[i, k], grid[i + 1, k], grid[i + 1, k + 1], grid[i, k + 1], Vector3.right);
            SmoothNormals(vStart, tStart);
            // A sheet's normal is its side: keep them pointing +X (the shader flips them for the back face).
            for (int i = vStart; i < V.Count; i++)
            {
                Vector3 nn = N[i];
                if (nn.x < 0f) nn = -nn;
                N[i] = nn.sqrMagnitude > 1e-6f ? nn.normalized : Vector3.right;
            }

            if (spineR <= 0f) return;
            for (int k = 0; k < n; k++)
            {
                float u = (k + 0.5f) / n;
                float s = Mathf.Lerp(s0, s1, u);
                float hEdge = hMax * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * u)), 0.55f);
                float baseY = (down ? LoftBottom(s) : LoftTop(s)) - dir * (baseDrop + 0.6f);
                var a = new Vector3(0f, baseY, -s);
                var b = new Vector3(0f, baseY + dir * (hEdge + 0.4f), -s - hEdge * sweep);
                SpineTube(a, b, spineR, spineR * 0.45f, lag, PartBone);
            }
        }

        /// <summary>
        /// A trailing streamer: a tapered ribbon (wide in the body's up direction, so it reads from the side) along the rest
        /// curve from the attachment point back along -Z, skinned to its own chain of <paramref name="nb"/> bones (bone j at
        /// t = j/(nb-1)), ending in a glowing hexagon lantern. Returns the rest positions of its bones.
        /// </summary>
        static Vector3[] Streamer(int firstBone, int nb, float sAttach, float len, float x0, float y0, float spreadX, float riseY,
                                  float sign, float w0, float w1, float thick, float lanternR)
        {
            Vector3 C(float t) => new(sign * (x0 + spreadX * Mathf.Pow(t, 1.3f)), y0 + riseY * t, -(sAttach + len * t));
            var rest = new Vector3[nb];
            for (int j = 0; j < nb; j++) rest[j] = C(j / (float)(nb - 1));

            BoneWeight Wt(float t)
            {
                float f = Mathf.Clamp(t, 0f, 1f) * (nb - 1);
                int i0 = Mathf.Min(nb - 2, Mathf.FloorToInt(f));
                float k = f - i0;
                k = k * k * (3f - 2f * k);
                AddWeight(scratch, firstBone + i0, 1f - k);
                AddWeight(scratch, firstBone + i0 + 1, k);
                return Pack();
            }

            const int rings = 64, sides = 8;
            int vStart = V.Count, tStart = T.Count;
            var grid = new int[rings + 1, sides];
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                Vector3 c = C(t);
                Vector3 tan = (C(Mathf.Min(1f, t + 0.01f)) - C(Mathf.Max(0f, t - 0.01f))).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, tan).normalized;
                Vector3 up = Vector3.Cross(tan, side).normalized;
                float w = Mathf.Lerp(w0, w1, Mathf.Pow(t, 0.8f)) * (1f + 0.12f * Mathf.Sin(t * 38f) * t); // soft beads toward the end
                for (int j = 0; j < sides; j++)
                {
                    float ang = j / (float)sides * Mathf.PI * 2f;
                    Vector3 off = up * (Mathf.Sin(ang) * w) + side * (Mathf.Cos(ang) * w * thick);
                    float fromTop = Mathf.Abs(Mathf.Repeat(ang * Mathf.Rad2Deg - 90f + 180f, 360f) - 180f); // 0 top .. 180 bottom
                    grid[i, j] = Vert(c + off, off.normalized, new Vector2(t, fromTop), PartStreamer, t, new Vector2(len * t, w), Wt(t));
                }
            }
            for (int i = 0; i < rings; i++)
            for (int j = 0; j < sides; j++)
            {
                int k = (j + 1) % sides;
                Quad(grid[i, j], grid[i, k], grid[i + 1, k], grid[i + 1, j], N[grid[i, j]] + N[grid[i, k]]);
            }
            Vector3 endTan = (C(1f) - C(0.98f)).normalized;
            int cap = Vert(C(1f) + endTan * 0.3f, endTan, new Vector2(1f, 90f), PartStreamer, 1f, new Vector2(len, 0f), Wt(1f));
            for (int j = 0; j < sides; j++) Tri(grid[rings, j], grid[rings, (j + 1) % sides], cap, endTan);
            SmoothNormals(vStart, tStart);

            // Hexagon lantern: a flat vertical plate (faces the side, so it reads from the windows), slightly cupped.
            {
                Vector3 tan = endTan;
                Vector3 side = Vector3.Cross(Vector3.up, tan).normalized;
                Vector3 up = Vector3.Cross(tan, side).normalized;
                Vector3 center = C(1f) + tan * (lanternR * 0.75f);
                BoneWeight bw = Wt(1f);
                int c0 = Vert(center + side * 0.25f, side, Vector2.zero, PartLantern, 0f, Vector2.zero, bw);
                var ringIdx = new int[2, 6];
                for (int r = 0; r < 2; r++)
                for (int k = 0; k < 6; k++)
                {
                    float rr = r == 0 ? 0.55f : 1f;
                    float ang = (k / 6f) * Mathf.PI * 2f; // a corner points along the streamer (front and back)
                    var l = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rr;
                    Vector3 p = center + tan * (l.x * lanternR) + up * (l.y * lanternR) + side * (0.25f - 0.25f * rr * rr);
                    ringIdx[r, k] = Vert(p, side, l, PartLantern, rr, Vector2.zero, bw);
                }
                for (int k = 0; k < 6; k++)
                {
                    int k2 = (k + 1) % 6;
                    Tri(c0, ringIdx[0, k], ringIdx[0, k2], side);
                    Quad(ringIdx[0, k], ringIdx[1, k], ringIdx[1, k2], ringIdx[0, k2], side);
                }
            }
            return rest;
        }

        // ---------------- Shared bones / asset ----------------

        static void SpineBones(int count, float start, float step, string[] names, int[] parents, Vector3[] restPos, float[] dist)
        {
            for (int i = 0; i < count; i++)
            {
                dist[i] = start + step * i;
                restPos[i] = new Vector3(0f, 0f, -dist[i]);
                names[i] = i == 0 ? "Head" : i < 3 ? $"Neck{i}" : $"Spine{i}";
                parents[i] = -1;
            }
        }

        static void SaveCreature(string path, string name, Shader shader, System.Action<Material> colors, string[] names, int[] parents,
                                 Vector3[] restPos, float[] spineDist, int jawBone, int boundsBone, float bodyLen, float planSpan,
                                 int[] streamerFirst, int streamerBones, System.Diagnostics.Stopwatch watch, int wingL = -1, int wingR = -1,
                                 int armL = -1, int armR = -1, int arm2L = -1, int arm2R = -1)
        {
            var mesh = new Mesh { name = name };
            mesh.indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(V);
            mesh.SetNormals(N);
            mesh.SetUVs(0, U0);
            mesh.SetUVs(1, U1);
            mesh.SetUVs(2, U2);
            mesh.SetTriangles(T, 0);
            mesh.boneWeights = W.ToArray();
            var bind = new Matrix4x4[restPos.Length];
            for (int i = 0; i < restPos.Length; i++) bind[i] = Matrix4x4.Translate(-restPos[i]);
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);

            if (!Directory.Exists(Folder)) Directory.CreateDirectory(Folder);
            AssetDatabase.DeleteAsset(path);
            var data = ScriptableObject.CreateInstance<SkyCreatureData>();
            data.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(data, path);
            AssetDatabase.AddObjectToAsset(mesh, data);

            var mat = new Material(shader) { name = name, enableInstancing = false };
            colors(mat);
            AssetDatabase.AddObjectToAsset(mat, data);

            data.mesh = mesh;
            data.material = mat;
            data.boneNames = names;
            data.boneParents = parents;
            data.boneRest = restPos;
            data.spineCount = spineDist.Length;
            data.spineRestDistance = spineDist;
            data.jawBone = jawBone;
            data.wingLeftRoot = wingL;
            data.wingRightRoot = wingR;
            data.armLeftRoot = armL;
            data.armRightRoot = armR;
            data.arm2LeftRoot = arm2L;
            data.arm2RightRoot = arm2R;
            data.boundsBone = boundsBone;
            data.bodyLength = bodyLen;
            data.planSpan = planSpan;
            data.streamerFirst = streamerFirst;
            data.streamerBones = streamerBones;
            data.triangles = T.Count / 3;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path);
            Debug.Log($"[TidyHero] Sky creature ({name}): {V.Count} vertices, {T.Count / 3} triangles, {restPos.Length} bones, " +
                      $"span {mesh.bounds.size.x:0} m, height {mesh.bounds.size.y:0} m, length {mesh.bounds.size.z:0} m, built in {watch.Elapsed.TotalSeconds:0.0} s");
        }

        static void ClearMesh()
        {
            V.Clear(); N.Clear(); U0.Clear(); U1.Clear(); U2.Clear(); W.Clear(); T.Clear(); scratch.Clear();
        }

        static Color HexColor(string h) { ColorUtility.TryParseHtmlString(h, out Color c); return c; }

        // ---------------- Sickleclaw (kind 1): the red mecha serpent ----------------
        // Our own design (replaced the Gearjaw; owner ref 106 = a mecha serpent concept: only the archetype "segmented armoured
        // machine serpent with bladed arms" is used, never its head, plate pattern, arm count / layout or crystal blades).
        // An angular machine serpent (flat-topped hexagon section, hard shoulders): a big armoured head (crest with a raised brow
        // edge, brow plates over amber visor slits, a flared armour collar, a large glowing HEXAGON core on the crest - team touch -,
        // a split jaw with mandible plates and steel fangs: the whole chin rides the jaw), a thick armoured chest, a slimmer waist,
        // hips and a long tapering tail ending in a fan of three stinger blades. The body is a dark plum-navy under-frame; over it
        // big stepped crimson shingles of varying length whose rear edges stand up (a saw-tooth top line) with a red-orange rim,
        // and in every joint a dark gap with pistons and a glowing amber line. Underneath: a dark keel of vertebra blocks. Two
        // pairs of scythe arms (shoulder -> elbow -> sickle blade, 3 bones each): a heavy front pair under the chest and a smaller
        // pair at the waist. Rigid pieces ride one bone each. Space as everywhere: head toward +Z, snout tip at the origin.

        // Segment boundaries (m behind the snout): chest segments long, waist / hips medium, tail short.
        static readonly float[] SkSeg = { 46f, 62f, 77f, 91f, 103f, 114f, 125f, 137f, 150f, 162f, 172f, 181f, 190f, 198f, 205f, 212f, 218f };
        const float PartPlate = 8f, PartShell = 9f, PartGear = 10f, PartBlade = 11f;
        static int shellBone = -1; // >= 0: Shell() rides this one bone (the jaw's mandible plates)

        static float SickleBump(float s, float a)
        {
            float b = 1f;
            b += 0.10f * Mathf.Exp(-((a - 52f) / 14f) * ((a - 52f) / 14f)) * Bell(s, 6f, 30f); // brow ridges
            b += 0.07f * Mathf.Exp(-((a - 112f) / 14f) * ((a - 112f) / 14f)) * Bell(s, 10f, 34f); // jaw hinge
            // The under-frame pinches in at every joint, so the gaps read as deep dark slots.
            for (int k = 0; k < SkSeg.Length; k++)
            {
                float d = (s - SkSeg[k]) / 1.6f;
                if (d > -2f && d < 2f) b -= 0.12f * Mathf.Exp(-d * d);
            }
            return b;
        }

        /// <summary>1 in the middle of each joint (the glowing line), 0 elsewhere (stations are placed on it).</summary>
        static float SickleJoint(float s)
        {
            for (int k = 0; k < SkSeg.Length; k++)
                if (Mathf.Abs(s - SkSeg[k]) < 0.05f) return 1f;
            return 0f;
        }

        static Vector3 LoftNormal(float s, float th)
        {
            Vector3 p = LoftPoint(s, th);
            var n = new Vector3(p.x, p.y - PK(pC, s), 0f);
            return n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.up;
        }

        /// <summary>A thick armour shell over the loft between s0..s1 and theta th0..th1, standing off0 -> off1 (front -> rear)
        /// above the surface (so each shell's rear edge overhangs the next with a gap). Part 9 (uv0 = along, around 0..1).</summary>
        static void Shell(float s0, float s1, float th0, float th1, float off0, float off1, float thick, float value, int nu = 8, int nv = 14)
        {
            var outer = new Vector3[nu + 1, nv + 1];
            var inner = new Vector3[nu + 1, nv + 1];
            var nrm = new Vector3[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++)
            for (int k = 0; k <= nv; k++)
            {
                float u = i / (float)nu, v = k / (float)nv;
                float s = Mathf.Lerp(s0, s1, u), th = Mathf.Lerp(th0, th1, v);
                Vector3 p = LoftPoint(s, th), n = LoftNormal(s, th);
                float off = Mathf.Lerp(off0, off1, u);
                inner[i, k] = p + n * off;
                outer[i, k] = p + n * (off + thick);
                nrm[i, k] = n;
            }
            BoneWeight Wt(Vector3 q) => shellBone >= 0 ? OneBone(shellBone) : SpineWeight(-q.z);
            void Grid(Vector3[,] g, bool flip)
            {
                int vStart = V.Count, tStart = T.Count;
                var idx = new int[nu + 1, nv + 1];
                for (int i = 0; i <= nu; i++)
                for (int k = 0; k <= nv; k++)
                    idx[i, k] = Vert(g[i, k], flip ? -nrm[i, k] : nrm[i, k], new Vector2(i / (float)nu, k / (float)nv), PartShell, value, Vector2.zero, Wt(g[i, k]));
                for (int i = 0; i < nu; i++)
                for (int k = 0; k < nv; k++)
                    Quad(idx[i, k], idx[i + 1, k], idx[i + 1, k + 1], idx[i, k + 1], flip ? -nrm[i, k] : nrm[i, k]);
                SmoothNormals(vStart, tStart);
            }
            Grid(outer, false);
            Grid(inner, true);
            void Edge(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, Vector3 hint)
            {
                int i0 = Vert(a0, hint, new Vector2(0f, 0f), PartShell, -1f, Vector2.zero, Wt(a0));
                int i1 = Vert(a1, hint, new Vector2(0f, 1f), PartShell, -1f, Vector2.zero, Wt(a1));
                int i2 = Vert(b1, hint, new Vector2(1f, 1f), PartShell, -1f, Vector2.zero, Wt(b1));
                int i3 = Vert(b0, hint, new Vector2(1f, 0f), PartShell, -1f, Vector2.zero, Wt(b0));
                Quad(i0, i1, i2, i3, hint);
            }
            for (int i = 0; i < nu; i++)
            {
                Vector3 h0 = Vector3.Cross(outer[i + 1, 0] - outer[i, 0], nrm[i, 0]).normalized;
                if (Vector3.Dot(h0, outer[i, 0] - outer[i, 1]) < 0f) h0 = -h0;
                Edge(inner[i, 0], outer[i, 0], inner[i + 1, 0], outer[i + 1, 0], h0);
                Vector3 h1 = Vector3.Cross(outer[i + 1, nv] - outer[i, nv], nrm[i, nv]).normalized;
                if (Vector3.Dot(h1, outer[i, nv] - outer[i, nv - 1]) < 0f) h1 = -h1;
                Edge(inner[i, nv], outer[i, nv], inner[i + 1, nv], outer[i + 1, nv], h1);
            }
            for (int k = 0; k < nv; k++)
            {
                Edge(inner[0, k], outer[0, k], inner[0, k + 1], outer[0, k + 1], Vector3.forward);
                Edge(inner[nu, k], outer[nu, k], inner[nu, k + 1], outer[nu, k + 1], Vector3.back);
            }
        }

        /// <summary>A box with half-axes ax / ay / az around c, flat-shaded, one weight.</summary>
        static void OBox(Vector3 c, Vector3 ax, Vector3 ay, Vector3 az, BoneWeight w, float part, float value)
        {
            Vector3[] p =
            {
                c - ax - ay - az, c + ax - ay - az, c + ax + ay - az, c - ax + ay - az,
                c - ax - ay + az, c + ax - ay + az, c + ax + ay + az, c - ax + ay + az,
            };
            int[][] faces = { new[] { 0, 1, 2, 3 }, new[] { 5, 4, 7, 6 }, new[] { 4, 0, 3, 7 }, new[] { 1, 5, 6, 2 }, new[] { 3, 2, 6, 7 }, new[] { 4, 5, 1, 0 } };
            foreach (int[] f in faces)
            {
                Vector3 fc = (p[f[0]] + p[f[1]] + p[f[2]] + p[f[3]]) * 0.25f;
                Vector3 n = (fc - c).normalized;
                int i0 = Vert(p[f[0]], n, new Vector2(0f, 0f), part, value, Vector2.zero, w);
                int i1 = Vert(p[f[1]], n, new Vector2(1f, 0f), part, value, Vector2.zero, w);
                int i2 = Vert(p[f[2]], n, new Vector2(1f, 1f), part, value, Vector2.zero, w);
                int i3 = Vert(p[f[3]], n, new Vector2(0f, 1f), part, value, Vector2.zero, w);
                Quad(i0, i1, i2, i3, n);
            }
        }

        /// <summary>An armoured beam from a to b (chamfered box: an octagon section), one weight. Part 9 like the shells.</summary>
        static void Beam(Vector3 a, Vector3 b, float halfW, float halfH, Vector3 upHint, BoneWeight w, float value)
        {
            Vector3 along = (b - a).normalized;
            Vector3 side = Vector3.Cross(upHint, along).normalized;
            Vector3 up = Vector3.Cross(along, side).normalized;
            const int sides = 8;
            var ra = new int[sides];
            var rb = new int[sides];
            for (int j = 0; j < sides; j++)
            {
                float ang = (j + 0.5f) / sides * Mathf.PI * 2f;
                Vector3 off = side * (Mathf.Cos(ang) * halfW * 1.08f) + up * (Mathf.Sin(ang) * halfH * 1.08f);
                ra[j] = Vert(a + off - along * 0.4f, off.normalized, new Vector2(0f, j / (float)sides), PartShell, value, Vector2.zero, w);
                rb[j] = Vert(b + off * 0.86f + along * 0.4f, off.normalized, new Vector2(1f, j / (float)sides), PartShell, value, Vector2.zero, w);
            }
            for (int j = 0; j < sides; j++)
            {
                int k = (j + 1) % sides;
                Quad(ra[j], ra[k], rb[k], rb[j], N[ra[j]] + N[ra[k]]);
            }
            int ca = Vert(a - along * 0.9f, -along, new Vector2(0f, 0.5f), PartShell, -1f, Vector2.zero, w);
            int cb = Vert(b + along * 0.9f, along, new Vector2(1f, 0.5f), PartShell, -1f, Vector2.zero, w);
            for (int j = 0; j < sides; j++)
            {
                int k = (j + 1) % sides;
                Tri(ra[j], ra[k], ca, -along);
                Tri(rb[j], rb[k], cb, along);
            }
        }

        static BoneWeight OneBone(int bone) => new() { boneIndex0 = bone, weight0 = 1f };

        /// <summary>A flat disc facing <paramref name="normal"/>, part 7, uv0 = local -1..1, uv2.x = kind (2 joint face,
        /// 3 hexagon core).</summary>
        static void Disc(Vector3 center, Vector3 normal, float radius, BoneWeight w, float kind = 0f)
        {
            Vector3 t1 = Vector3.Cross(normal, Vector3.up);
            if (t1.sqrMagnitude < 1e-4f) t1 = Vector3.Cross(normal, Vector3.right);
            t1.Normalize();
            Vector3 t2 = Vector3.Cross(normal, t1).normalized;
            var kv = new Vector2(kind, 0f);
            int c0 = Vert(center, normal, Vector2.zero, PartLantern, 0f, kv, w);
            const int seg = 24;
            var ring = new int[seg];
            for (int k = 0; k < seg; k++)
            {
                float ang = k / (float)seg * Mathf.PI * 2f;
                var l = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                ring[k] = Vert(center + (t1 * l.x + t2 * l.y) * radius, normal, l, PartLantern, 1f, kv, w);
            }
            for (int k = 0; k < seg; k++) Tri(c0, ring[k], ring[(k + 1) % seg], normal);
        }

        /// <summary>A telescoping piston: the first half rides one weight, the second half another.</summary>
        static void Piston(Vector3 a, Vector3 b, float r, BoneWeight top, BoneWeight bottom, bool alongSpine = false)
        {
            const int sides = 8, segs = 4;
            Vector3 axis = (b - a).normalized;
            Vector3 n1 = Vector3.Cross(axis, Vector3.right);
            if (n1.sqrMagnitude < 1e-4f) n1 = Vector3.Cross(axis, Vector3.up);
            n1.Normalize();
            Vector3 n2 = Vector3.Cross(axis, n1).normalized;
            int vStart = V.Count, tStart = T.Count;
            var rings = new int[segs + 1, sides];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float rr = t < 0.5f ? r : r * 0.6f;
                for (int j = 0; j < sides; j++)
                {
                    float ang = j / (float)sides * Mathf.PI * 2f;
                    Vector3 off = (n1 * Mathf.Cos(ang) + n2 * Mathf.Sin(ang)) * rr;
                    Vector3 rp = Vector3.Lerp(a, b, t) + off;
                    rings[i, j] = Vert(rp, off.normalized, new Vector2(t, 0f), PartBone, 0f, Vector2.zero, alongSpine ? SpineWeight(-rp.z) : t < 0.5f ? top : bottom);
                }
            }
            for (int i = 0; i < segs; i++)
            for (int j = 0; j < sides; j++)
            {
                int k = (j + 1) % sides;
                Quad(rings[i, j], rings[i, k], rings[i + 1, k], rings[i + 1, j], N[rings[i, j]] + N[rings[i, k]]);
            }
            SmoothNormals(vStart, tStart);
        }

        /// <summary>
        /// A sickle blade hanging from the wrist: it leaves forward, curves down and sweeps back toward the body (an arc of
        /// radius <paramref name="R"/> in the arm's vertical plane, tilted out by <paramref name="tiltOut"/>). Diamond section:
        /// the cutting edge on the inner (concave) side, a thick back. Part 11, uv0 = (along 0..1, 0 edge .. 1 back).
        /// </summary>
        static void SickleBlade(Vector3 wrist, float sign, float tiltOut, float R, float width0, float thick0, BoneWeight w)
        {
            const int n = 20;
            Vector3 down = Quaternion.AngleAxis(sign * tiltOut * Mathf.Rad2Deg, Vector3.forward) * Vector3.down;
            Vector3 center = wrist + down * R;
            var pts = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float th = Mathf.Lerp(-14f, 150f, i / (float)n) * Mathf.Deg2Rad;
                pts[i] = center - down * (R * Mathf.Cos(th)) + Vector3.forward * (R * Mathf.Sin(th) * 1.15f);
            }
            int vStart = V.Count, tStart = T.Count;
            var ring = new int[n + 1, 4];
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n;
                Vector3 tan = (pts[Mathf.Min(n, i + 1)] - pts[Mathf.Max(0, i - 1)]).normalized;
                Vector3 inward = center - pts[i];
                inward = (inward - tan * Vector3.Dot(inward, tan)).normalized;
                Vector3 thick = Vector3.Cross(tan, inward).normalized;
                float width = Mathf.Lerp(width0, 0.15f, Mathf.Pow(u, 1.2f)) * (1f + 0.35f * Mathf.Exp(-u * 9f)); // wide heel at the wrist
                float th = Mathf.Lerp(thick0, 0.1f, u);
                Vector3 p = pts[i];
                Vector3 edge = p + inward * (width * 0.45f), back = p - inward * (width * 0.55f), mid = p - inward * (width * 0.12f);
                ring[i, 0] = Vert(edge, inward, new Vector2(u, 0f), PartBlade, 0f, Vector2.zero, w);
                ring[i, 1] = Vert(mid + thick * th, thick, new Vector2(u, 0.5f), PartBlade, 0f, Vector2.zero, w);
                ring[i, 2] = Vert(back, -inward, new Vector2(u, 1f), PartBlade, 0f, Vector2.zero, w);
                ring[i, 3] = Vert(mid - thick * th, -thick, new Vector2(u, 0.5f), PartBlade, 0f, Vector2.zero, w);
            }
            for (int i = 0; i < n; i++)
            for (int j = 0; j < 4; j++)
            {
                int k = (j + 1) % 4;
                Quad(ring[i, j], ring[i, k], ring[i + 1, k], ring[i + 1, j], N[ring[i, j]] + N[ring[i, k]]);
            }
            Vector3 tipDir = (pts[n] - pts[n - 1]).normalized;
            int tip = Vert(pts[n] + tipDir * 1.2f, tipDir, new Vector2(1f, 0.3f), PartBlade, 0f, Vector2.zero, w);
            for (int j = 0; j < 4; j++) Tri(ring[n, j], ring[n, (j + 1) % 4], tip, tipDir);
            Vector3 heelDir = (pts[0] - pts[1]).normalized;
            int heel = Vert(pts[0] + heelDir * 0.8f, heelDir, new Vector2(0f, 0.5f), PartBlade, 0f, Vector2.zero, w);
            for (int j = 0; j < 4; j++) Tri(ring[0, j], ring[0, (j + 1) % 4], heel, heelDir);
            SmoothNormals(vStart, tStart);
        }

        /// <summary>One scythe arm (right side positions, mirrored by <paramref name="sign"/>; <paramref name="k"/> = size):
        /// a two-layer shoulder pauldron over a joint face, a thick armoured upper arm, an elbow housing with joint faces, the
        /// forearm, a hydraulic piston, a wrist hub with a hexagon core and the sickle blade. Each piece rides one of the 3 bones.</summary>
        static void ScytheArm(float sign, int root, Vector3 shoulder, Vector3 elbow, Vector3 wrist, float k, float bladeR)
        {
            BoneWeight sh = OneBone(root), el = OneBone(root + 1), wr = OneBone(root + 2);
            Vector3 S = Mirror(shoulder, sign), E = Mirror(elbow, sign), Wp = Mirror(wrist, sign);
            Vector3 outV = new(sign, 0f, 0f);
            Vector3 slope = new Vector3(sign, -0.35f, 0f).normalized;
            // Shoulder: two stacked angular plates (the lower one wider), a joint face on the outside.
            OBox(S + new Vector3(sign * 2.6f, 3.4f, 0.5f) * k, slope * (5.2f * k), Vector3.Cross(Vector3.forward, slope).normalized * (-sign) * (1.1f * k), Vector3.forward * (7.5f * k), sh, PartShell, 0.15f);
            OBox(S + new Vector3(sign * 1.6f, 5.4f, -1.5f) * k, slope * (3.8f * k), Vector3.Cross(Vector3.forward, slope).normalized * (-sign) * (1.0f * k), Vector3.forward * (5.5f * k), sh, PartShell, 0.45f);
            Disc(S + outV * (4.2f * k), outV, 3.6f * k, sh, 2f);
            Beam(S, E, 3.0f * k, 3.8f * k, Vector3.up, sh, 0.55f);
            // Elbow housing with joint faces on both sides.
            OBox(E, outV * (3.0f * k), Vector3.up * (3.4f * k), Vector3.forward * (3.4f * k), el, PartGear, 0f);
            Disc(E + outV * (3.1f * k), outV, 3.6f * k, el, 2f);
            Disc(E - outV * (3.1f * k), -outV, 3.6f * k, el, 2f);
            Beam(E, Wp, 2.5f * k, 3.2f * k, Vector3.up, el, 0.75f);
            Piston(Vector3.Lerp(S, E, 0.3f) + Vector3.down * (3.4f * k), Vector3.Lerp(E, Wp, 0.45f) + Vector3.down * (2.8f * k), 1.1f * k, sh, el);
            // Wrist hub (hexagon core face out) and the blade.
            OBox(Wp, outV * (2.6f * k), Vector3.up * (2.6f * k), Vector3.forward * (2.8f * k), wr, PartGear, 0f);
            Disc(Wp + outV * (2.7f * k), outV, 2.8f * k, wr, 3f);
            SickleBlade(Wp + Vector3.down * (1.0f * k), sign, 0.18f, bladeR, 6f * k, 1.3f * k, wr);
        }

        static void BuildSickleclaw()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            ClearMesh();
            const int count = 20;
            spCount = count; spStart = 6f; spStep = 11.5f;
            // Big wedge head, a short neck under the collar, a thick chest, slimmer waist, hips, a long tapering tail.
            pS = new[] { 0f, 5f, 12f, 20f, 28f, 36f, 44f, 52f, 66f, 84f, 100f, 118f, 140f, 165f, 190f, 212f, 226f, 232f };
            pW = new[] { 3f, 7f, 11f, 14f, 15.5f, 14f, 12f, 16f, 18f, 17f, 12.5f, 11.5f, 13f, 10f, 6.5f, 3.5f, 1.6f, 0.6f };
            pH = new[] { 2f, 4.5f, 7f, 9f, 10f, 10f, 10f, 13f, 15f, 14f, 11f, 10.5f, 11f, 8.5f, 5.5f, 3f, 1.5f, 0.6f };
            pC = new[] { 0.5f, 0.8f, 1f, 1f, 0.8f, 0.4f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };
            pEnd = 232f; pMouthEnd = 28f; pLowerJaw = 0.92f; pBelly = 0.9f; pSquare = 1f; pHex = true;
            pBump = SickleBump;
            pJoint = SickleJoint;

            int jaw = count, armL = count + 1, armR = count + 4, arm2L = count + 7, arm2R = count + 10, boneCount = count + 13;
            JawBoneOf = jaw;
            var names = new string[boneCount];
            var parents = new int[boneCount];
            var restPos = new Vector3[boneCount];
            var dist = new float[count];
            SpineBones(count, spStart, spStep, names, parents, restPos, dist);
            names[jaw] = "Jaw"; parents[jaw] = 0; restPos[jaw] = new Vector3(0f, -4f, -31f);
            // Front pair under the chest (heavy), rear pair at the waist (smaller).
            var front = (sh: new Vector3(12f, -9f, -60f), el: new Vector3(32f, -13f, -42f), wr: new Vector3(30f, -22f, -14f), k: 1f, R: 13f, parent: 5);
            var rear = (sh: new Vector3(9f, -8f, -108f), el: new Vector3(21f, -12f, -97f), wr: new Vector3(20f, -18f, -83f), k: 0.62f, R: 8f, parent: 9);
            void ArmBones(int b, string n, float sign, (Vector3 sh, Vector3 el, Vector3 wr, float k, float R, int parent) a)
            {
                restPos[b] = Mirror(a.sh, sign); restPos[b + 1] = Mirror(a.el, sign); restPos[b + 2] = Mirror(a.wr, sign);
                names[b] = n + "_Shoulder"; names[b + 1] = n + "_Elbow"; names[b + 2] = n + "_Blade";
                parents[b] = a.parent; parents[b + 1] = b; parents[b + 2] = b + 1;
            }
            ArmBones(armL, "ArmL", -1f, front); ArmBones(armR, "ArmR", 1f, front);
            ArmBones(arm2L, "Arm2L", -1f, rear); ArmBones(arm2R, "Arm2R", 1f, rear);

            // Rings: dense on the head, coarser on the body, plus three rings at every joint (the glow line on the middle one).
            var jointRings = new List<float>();
            foreach (float b in SkSeg) { jointRings.Add(b - 0.55f); jointRings.Add(b); jointRings.Add(b + 0.55f); }
            var stations = new List<float>(jointRings);
            bool FarFromJoints(float s) { foreach (float j in jointRings) if (Mathf.Abs(s - j) < 0.35f) return false; return true; }
            for (float s = 0f; s < 46f; s += 0.8f) if (FarFromJoints(s)) stations.Add(s);
            for (float s = 46f; s < pEnd; s += 1.6f) if (FarFromJoints(s)) stations.Add(s);
            stations.Add(pEnd);
            stations.Sort();
            LoftBody(stations, 24, 12, 1.4f);

            // Armour: per segment a big top shingle whose rear edge stands up (the saw-tooth outline), flank plates, a belly
            // plate, a keel block underneath and pistons across every joint.
            for (int i = 0; i + 1 < SkSeg.Length; i++)
            {
                float b0 = SkSeg[i], b1 = SkSeg[i + 1], L = b1 - b0, f = i / (float)(SkSeg.Length - 2);
                float s0 = b0 + 1.5f, s1 = b1 - 0.5f; // ~2 m dark joint between shingles (the raised rear edge hangs over it)
                float raise = 1.0f + 0.13f * L;
                Shell(s0, s1, 14f, 166f, 0.3f, raise, Mathf.Lerp(1.8f, 1.0f, f), i * 0.37f % 1f, 3, 9);
                Shell(s0 + 0.6f, s1 - 0.6f, -32f, 10f, 0.2f, 0.4f + 0.06f * L, 1.2f, 0.5f, 3, 4);
                Shell(s0 + 0.6f, s1 - 0.6f, 170f, 212f, 0.2f, 0.4f + 0.06f * L, 1.2f, 0.5f, 3, 4);
                Shell(s0 + 1.2f, s1 - 1.0f, 238f, 302f, 0.2f, 0.6f, 0.9f, 2.5f, 2, 4); // belly plate (value > 1.5 = dark crimson)
                float mid = 0.5f * (b0 + b1);
                Spine(scratch, mid, 1f);
                BoneWeight mw = Pack();
                OBox(LoftPoint(mid, 270f) + Vector3.down * 0.9f, Vector3.right * Mathf.Lerp(2.6f, 1.0f, f), Vector3.up * Mathf.Lerp(1.4f, 0.6f, f), Vector3.forward * (L * 0.28f), mw, PartGear, 0f);
            }
            for (int i = 1; i + 1 < SkSeg.Length; i++)
            {
                float b = SkSeg[i], r = Mathf.Lerp(1.0f, 0.45f, i / (float)SkSeg.Length);
                foreach (float th in new[] { 34f, 146f, 236f, 304f })
                {
                    float sa = b - 2.4f, sb = b + 2.4f;
                    Spine(scratch, sa, 1f); BoneWeight wa = Pack();
                    Spine(scratch, sb, 1f); BoneWeight wb = Pack();
                    // Skinned along the spine like the body under it: halves on two bones sheared apart in every bend.
                    Piston(LoftPoint(sa, th) + LoftNormal(sa, th) * 0.7f, LoftPoint(sb, th) + LoftNormal(sb, th) * 0.7f, r, wa, wb, true);
                }
            }

            // Head: a crest with a raised brow edge, brow plates over the visor, cheek plates, a flared armour collar, swept
            // horn blades, mandible plates on the jaw.
            Shell(2f, 32f, 32f, 148f, 0.4f, 2.4f, 2.0f, 0.35f, 5, 9);
            Shell(9f, 27f, 36f, 70f, 1.6f, 2.8f, 1.3f, 0.6f, 3, 4);
            Shell(9f, 27f, 110f, 144f, 1.6f, 2.8f, 1.3f, 0.6f, 3, 4);
            Shell(12f, 32f, -24f, 18f, 0.3f, 1.2f, 1.3f, 0.15f, 3, 5);
            Shell(12f, 32f, 162f, 204f, 0.3f, 1.2f, 1.3f, 0.15f, 3, 5);
            Shell(33f, 47f, -40f, 220f, 1.0f, 4.2f, 2.2f, 0.9f, 3, 16);
            shellBone = jaw;
            Shell(4f, 28f, 206f, 250f, 0.3f, 1.2f, 1.4f, 0.8f, 4, 5);
            Shell(4f, 28f, 290f, 334f, 0.3f, 1.2f, 1.4f, 0.8f, 4, 5);
            shellBone = -1;
            for (int sideSign = -1; sideSign <= 1; sideSign += 2)
            {
                Vector3 horn = LoftPoint(28f, sideSign > 0 ? 62f : 118f);
                Fin(horn + new Vector3(-sideSign * 0.6f, 1.8f, 0f), Vector3.back, new Vector3(sideSign * 0.4f, 0.75f, -1.1f), 10f, 18f, 1.3f, 1.25f, 0f);
            }
            // The hexagon core on the crest, facing up and forward.
            {
                Vector3 n = new Vector3(0f, 0.7f, 0.71f).normalized;
                Vector3 c = LoftPoint(11f, 90f) + Vector3.up * 3.2f;
                Spine(scratch, 11f, 1f);
                Disc(c, n, 5f, Pack(), 3f);
            }

            ScytheArm(-1f, armL, front.sh, front.el, front.wr, front.k, front.R);
            ScytheArm(1f, armR, front.sh, front.el, front.wr, front.k, front.R);
            ScytheArm(-1f, arm2L, rear.sh, rear.el, rear.wr, rear.k, rear.R);
            ScytheArm(1f, arm2R, rear.sh, rear.el, rear.wr, rear.k, rear.R);

            // Tail: a fan of three stinger blades and a hexagon lantern on each side.
            Vector3 tb = new(0f, 0f, -214f);
            Fin(tb + Vector3.up * (LoftTop(214f) - 0.6f), Vector3.back, new Vector3(0f, 1f, -1.2f), 16f, 20f, 1.5f, 1.3f, 0f);
            for (int sideSign = -1; sideSign <= 1; sideSign += 2)
            {
                Fin(tb + new Vector3(sideSign * 1.2f, -1.2f, 0f), Vector3.back, new Vector3(sideSign * 0.85f, -0.6f, -1.2f), 14f, 17f, 1.4f, 1.3f, 0f);
                var o = new Vector3(sideSign, 0f, 0f);
                Spine(scratch, 206f, 1f);
                Disc(LoftPoint(206f, sideSign > 0 ? 0f : 180f) + o * 0.6f, o, 2.4f, Pack(), 3f);
            }

            LoftTeeth(3f, 26f, 2.6f, 3.8f, 2.4f, 1.15f, 0.9f);

            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            foreach (string old in new[] { OldMarrowPath, OldScorchPath, OldGearPath })
                if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(old)) AssetDatabase.DeleteAsset(old); // the creatures it replaced
            SaveCreature(SicklePath, "Sickleclaw", shader, mat =>
            {
                mat.SetFloat("_Style", 1f);
                mat.SetColor("_BodyTop", HexColor("#9E2433"));     // deep crimson armour
                mat.SetColor("_BodyFlank", HexColor("#B4303A"));   // a step lighter toward the flanks
                mat.SetColor("_Fin", HexColor("#33284A"));         // plum-navy under-frame and machinery
                mat.SetColor("_FinPanel", HexColor("#E8603A"));    // bright red-orange accent (raised rims, blade backs)
                mat.SetColor("_Belly", HexColor("#3A2C4A"));       // dark underside
                mat.SetColor("_BellyLine", HexColor("#EBD9B0"));   // cream marks
                mat.SetColor("_Membrane", HexColor("#4A3A66"));    // blade steel (plum-navy)
                mat.SetColor("_MembraneBack", HexColor("#FFC060"));
                mat.SetColor("_GlowColor", HexColor("#FFB437"));   // amber-gold: joints, cores, visor, blade edges
                mat.SetColor("_GlowViolet", HexColor("#FF7A22"));  // hot orange: the throat's core
                mat.SetColor("_Ink", HexColor("#241830"));
                mat.SetFloat("_GlowStrength", 2.3f);
                mat.SetFloat("_BodyFogKeep", 0.8f);
                mat.SetFloat("_GlowFogKeep", 0.88f);
                mat.SetFloat("_RimInk", 0.5f);
            }, names, parents, restPos, dist, jaw, 8, pEnd, 130f, new int[0], 0, watch, -1, -1, armL, armR, arm2L, arm2R);
            JawBoneOf = JawBone;
            pSquare = 1f; pHex = false; pJoint = null;
        }

        // ---------------- Glimmerwhip Eel ----------------

        static float RibbonBump(float s, float a)
        {
            float b = 1f;
            b += 0.10f * Mathf.Exp(-((a - 50f) / 16f) * ((a - 50f) / 16f)) * Bell(s, 2.5f, 11f); // soft brows
            b += 0.06f * Mathf.Exp(-(a / 14f) * (a / 14f)) * Smooth(14f, 22f, s);                // dorsal ridge under the frill
            return b;
        }

        static void BuildGlimmerwhip()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            ClearMesh();
            const int count = 25, nStreamers = 4, sb = 8;
            spCount = count; spStart = 5f; spStep = 7f;
            pS = new[] { 0f, 2f, 5f, 9f, 13f, 18f, 30f, 60f, 100f, 135f, 160f, 172f, 178f };
            pW = new[] { 0.45f, 2.3f, 3.8f, 4.5f, 4.0f, 3.6f, 4.8f, 5.5f, 5.0f, 3.6f, 2.0f, 0.8f, 0.15f };
            pH = new[] { 0.4f, 1.9f, 3.2f, 3.9f, 3.6f, 3.5f, 4.6f, 5.2f, 4.7f, 3.4f, 1.9f, 0.8f, 0.15f };
            pC = new[] { 0.3f, 0.2f, 0.05f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };
            pEnd = 178f; pMouthEnd = 10f; pLowerJaw = 0.93f; pBelly = 0.9f;
            pBump = RibbonBump;

            int jaw = count, first = count + 1, boneCount = first + nStreamers * sb;
            JawBoneOf = jaw;
            var names = new string[boneCount];
            var parents = new int[boneCount];
            var restPos = new Vector3[boneCount];
            var dist = new float[count];
            SpineBones(count, spStart, spStep, names, parents, restPos, dist);
            names[jaw] = "Jaw"; parents[jaw] = 0; restPos[jaw] = new Vector3(0f, -1.3f, -11.5f); // behind the mouth corner (s 10)

            var stations = new List<float>();
            for (float s = 0f; s < 16f; s += 0.35f) stations.Add(s);
            for (float s = 16f; s < pEnd; s += 0.9f) stations.Add(s);
            stations.Add(pEnd);
            LoftBody(stations, 24, 11, 0.3f);

            // Soft frills: a long dorsal one with gentle scallops and a rippled edge, a ventral one on the tail.
            Sheet(24f, 162f, 4.2f, 23, 0.6f, 3f, 0.3f, false, 0f, 0.6f);
            Sheet(100f, 168f, 3.2f, 11, 0.6f, 3f, 0.3f, true, 0f, 0.5f);
            for (int sideSign = -1; sideSign <= 1; sideSign += 2)
            {
                float x = sideSign;
                Vector3 ear = LoftPoint(9f, sideSign > 0 ? 40f : 140f);
                Fin(ear + new Vector3(-x * 0.4f, -0.2f, 0f), Vector3.back, new Vector3(x * 0.75f, 0.55f, -0.9f), 6f, 8f, 0.55f, 0.95f, 0f);
            }
            Fin(new Vector3(0f, LoftTop(160f) - 0.2f, -160f), Vector3.back, new Vector3(0f, 1f, -1f), 12f, 6f, 0.5f, 0.75f, 0f);
            Fin(new Vector3(0f, LoftBottom(163f) + 0.2f, -163f), Vector3.back, new Vector3(0f, -1f, -1f), 10f, 4f, 0.45f, 0.75f, 0f);
            LoftTeeth(2f, 9f, 0.9f, 0.8f, 0.5f, 0.24f, 0.3f);

            // Streamers: a long pair from behind the head, a shorter pair from the middle of the body.
            (float attach, float len, float x0, float y0, float spread, float rise, float w0, float w1)[] defs =
            {
                (15f, 112f, 2.6f, 2.0f, 16f, 5f, 2.3f, 1.2f),
                (52f, 92f, 3.4f, -1.4f, 12f, -6f, 2.0f, 1.0f),
            };
            var firsts = new int[nStreamers];
            int idx = 0;
            foreach (var d in defs)
            for (int sideSign = 1; sideSign >= -1; sideSign -= 2)
            {
                int b0 = first + idx * sb;
                firsts[idx] = b0;
                Vector3[] r = Streamer(b0, sb, d.attach, d.len, d.x0, d.y0, d.spread, d.rise, sideSign, d.w0, d.w1, 0.45f, 4.6f);
                for (int j = 0; j < sb; j++)
                {
                    restPos[b0 + j] = r[j];
                    parents[b0 + j] = -1;
                    names[b0 + j] = $"Streamer{idx}_{j}";
                }
                idx++;
            }

            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            SaveCreature(GlimmerPath, "Glimmerwhip Eel", shader, mat =>
            {
                mat.SetFloat("_Style", 2f);
                mat.SetColor("_BodyTop", HexColor("#1F4C56"));     // dark teal back
                mat.SetColor("_BodyFlank", HexColor("#2C6470"));
                mat.SetColor("_Fin", HexColor("#173C46"));
                mat.SetColor("_FinPanel", HexColor("#3E8A8E"));    // frills: lighter teal
                mat.SetColor("_Belly", HexColor("#B4DDD2"));       // pale bands and belly
                mat.SetColor("_BellyLine", HexColor("#8CC2B8"));
                mat.SetColor("_Membrane", HexColor("#2F7279"));
                mat.SetColor("_MembraneBack", HexColor("#FF8CC0")); // rose light through the frills
                mat.SetColor("_GlowColor", HexColor("#FF64A8"));   // rose bioluminescence
                mat.SetColor("_GlowViolet", HexColor("#FF9AD6"));  // pale pink (mouth, lantern cores)
                mat.SetColor("_Ink", HexColor("#12303A"));
                mat.SetFloat("_GlowStrength", 2.4f);
                mat.SetFloat("_BodyFogKeep", 0.76f);
                mat.SetFloat("_GlowFogKeep", 0.9f);
                mat.SetFloat("_RimInk", 0.5f);
            }, names, parents, restPos, dist, jaw, 12, pEnd, 72f, firsts, sb, watch);
            JawBoneOf = JawBone;
        }
    }
}
