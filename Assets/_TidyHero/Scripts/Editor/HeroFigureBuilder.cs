using System;
using System.Collections.Generic;
using System.IO;
using TidyHero.World;
using UnityEditor;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Builds the hero figures for the world events as skinned meshes on one shared 23-bone A-pose rig (<see cref="HeroFigureData"/>):
    /// the five team heroes, the villain Cinderveil and the young hero who waves at the window. Chunky cartoon proportions
    /// (head ~1/5.7 of the height): the torso is a lofted super-ellipse, limbs are blobs, belts / cuffs / boot tops / soles /
    /// stones are hard unions with real thickness; surface nets mesh body, head, hair and two hands per side (fist and open
    /// palm: the shader shows one). Emblems are wrapped onto the chest, capes drape from two clasps. All colours, faces and
    /// markings are drawn per pixel by <c>Shaders/HeroFigure.shader</c>. Menu TidyHero -> Build Hero Figures.
    /// </summary>
    public static class HeroFigureBuilder
    {
        const string Folder = "Assets/_TidyHero/Resources/HeroFigures";
        const string AssetPath = Folder + "/HeroFigures.asset";
        const string ShaderPath = "Assets/_TidyHero/Shaders/HeroFigure.shader";

        // Part ids (uv1.x) and limb kinds (uv1.y) understood by the shader.
        const int PBody = 0, PHair = 1, PExtra = 2, PCape = 3, PPlate = 4, PSymbol = 5, PGlider = 6, PFist = 7, PHandOpen = 8, PClasp = 9;
        const int KTorso = 0, KArm = 1, KLeg = 2, KHead = 3, KNeck = 4, KFree = 5;

        // ---------------- Rest skeleton (meters, feet at 0, facing +Z, +X = the figure's right) ----------------

        static readonly Vector3 HipsP = new(0f, 0.92f, 0f), SpineP = new(0f, 1.04f, 0f), ChestP = new(0f, 1.18f, 0f);
        static readonly Vector3 NeckP = new(0f, 1.42f, -0.01f), HeadP = new(0f, 1.475f, 0f), HeadAuthor = new(0f, 1.645f, 0f);
        const float UpperLen = 0.255f, ForeLen = 0.235f;
        static Vector3 Shoulder(float s) => new(0.215f * s, 1.355f, 0f);
        static Vector3 ArmDir(float s) => new Vector3(0.616f * s, -0.788f, 0f).normalized;
        static Vector3 Elbow(float s) => Shoulder(s) + ArmDir(s) * UpperLen;
        static Vector3 Wrist(float s) => Elbow(s) + ArmDir(s) * ForeLen;
        static Vector3 Hip(float s) => new(0.094f * s, 0.86f, 0f);
        static Vector3 Knee(float s) => new(0.112f * s, 0.48f, 0.015f);
        static Vector3 Ankle(float s) => new(0.122f * s, 0.11f, -0.015f);
        const float CapeTopY = 1.39f, CapeStep = 0.36f;
        static Vector3 CapeBone(float s, int k) => new(0.09f * s, CapeTopY - k * CapeStep, -0.12f - 0.03f * k);

        static readonly string[] BoneNames =
        {
            "Hips", "Spine", "Chest", "Neck", "Head",
            "UpperArm.R", "ForeArm.R", "Hand.R", "UpperArm.L", "ForeArm.L", "Hand.L",
            "Thigh.R", "Shin.R", "Foot.R", "Thigh.L", "Shin.L", "Foot.L",
            "Cape.R0", "Cape.R1", "Cape.R2", "Cape.L0", "Cape.L1", "Cape.L2",
        };
        static readonly int[] BoneParents = { -1, 0, 1, 2, 3, 2, 5, 6, 2, 8, 9, 0, 11, 12, 0, 14, 15, 2, 17, 18, 2, 20, 21 };

        static Vector3[] RestPositions()
        {
            var r = new Vector3[HeroFigureData.BoneCount];
            r[0] = HipsP; r[1] = SpineP; r[2] = ChestP; r[3] = NeckP; r[4] = HeadP;
            r[5] = Shoulder(1); r[6] = Elbow(1); r[7] = Wrist(1);
            r[8] = Shoulder(-1); r[9] = Elbow(-1); r[10] = Wrist(-1);
            r[11] = Hip(1); r[12] = Knee(1); r[13] = Ankle(1);
            r[14] = Hip(-1); r[15] = Knee(-1); r[16] = Ankle(-1);
            for (int k = 0; k < 3; k++) { r[17 + k] = CapeBone(1, k); r[20 + k] = CapeBone(-1, k); }
            return r;
        }

        static int BoneSide(int bone) => bone switch
        {
            >= 5 and <= 7 => 1, >= 8 and <= 10 => -1, >= 11 and <= 13 => 1, >= 14 and <= 16 => -1,
            >= 17 and <= 19 => 1, >= 20 and <= 22 => -1, _ => 0,
        };

        // ---------------- SDF helpers ----------------

        delegate float Sdf(Vector3 p);

        static float Ell(Vector3 p, Vector3 c, Vector3 r)
        {
            Vector3 q = new((p.x - c.x) / r.x, (p.y - c.y) / r.y, (p.z - c.z) / r.z);
            float k = q.magnitude;
            return (k - 1f) * Mathf.Min(r.x, Mathf.Min(r.y, r.z));
        }

        static float Cone(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude - Mathf.Lerp(ra, rb, t);
        }

        static float SMin(float a, float b, float k)
        {
            if (k <= 0f) return Mathf.Min(a, b);
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        static float RoundBox(Vector3 p, Vector3 c, Vector3 half, float r, Quaternion rot)
        {
            Vector3 q = Quaternion.Inverse(rot) * (p - c);
            Vector3 d = new(Mathf.Abs(q.x) - half.x + r, Mathf.Abs(q.y) - half.y + r, Mathf.Abs(q.z) - half.z + r);
            Vector3 dm = Vector3.Max(d, Vector3.zero);
            return dm.magnitude + Mathf.Min(Mathf.Max(d.x, Mathf.Max(d.y, d.z)), 0f) - r;
        }

        static float RotEll(Vector3 p, Vector3 c, Vector3 r, Quaternion rot) => Ell(Quaternion.Inverse(rot) * (p - c), Vector3.zero, r);

        sealed class Prim
        {
            public Sdf f;
            public int bone, part, kind;
            public float k = 0.03f;
            public bool hard;
        }

        // ---------------- Styles ----------------

        sealed class Style
        {
            public HeroLook look;
            public float build = 1f, limb = 1f, head = 1.42f;
            public int hair;               // 0 none, 1 swept (Team), 2 spikes (Ember), 3 tufts (Grove), 4 quiff (waver), 5 static (Spark)
            public bool cape;
            public float capeLen = 1.0f, capeBot = 0.40f, uMin = -1f, uMax = 1f;
            public int hem;                // 0 straight, 1 leaf points, 2 torn strips (long left side)
            public bool tideFins, villain, groveLeaves, collar;
        }

        static Style[] Styles() => new[]
        {
            new Style { look = HeroLook.Team, hair = 1, cape = true, capeLen = 1.08f, capeBot = 0.44f },
            new Style { look = HeroLook.Ember, hair = 2, cape = true, capeLen = 0.92f, capeBot = 0.38f },
            new Style { look = HeroLook.Tide, tideFins = true, build = 0.97f },
            new Style { look = HeroLook.Grove, hair = 3, cape = true, capeLen = 0.58f, capeBot = 0.33f, hem = 1, groveLeaves = true, build = 1.03f },
            new Style { look = HeroLook.Spark, hair = 5, build = 0.95f, limb = 0.96f },
            new Style { look = HeroLook.Villain, villain = true, cape = true, capeLen = 1.22f, capeBot = 0.44f, uMin = -1f, uMax = 0.72f, hem = 2, build = 1.12f, limb = 1.1f },
            new Style { look = HeroLook.Waver, hair = 4, cape = true, capeLen = 0.56f, capeBot = 0.34f, uMin = -1f, uMax = 0.12f, collar = true, build = 0.9f, limb = 0.94f, head = 1.5f },
        };

        static Vector3 HeadPt(Style s, Vector3 p) => HeadP + (p - HeadAuthor) * s.head;

        // Torso cross-sections: y, half width, half depth (heroic V taper, flat-sided super-ellipse).
        static readonly float[] TY = { 0.78f, 0.83f, 0.89f, 0.96f, 1.03f, 1.12f, 1.21f, 1.29f, 1.35f, 1.40f, 1.45f };
        static readonly float[] TW = { 0.075f, 0.140f, 0.165f, 0.152f, 0.142f, 0.160f, 0.190f, 0.212f, 0.208f, 0.165f, 0.09f };
        static readonly float[] TD = { 0.075f, 0.112f, 0.122f, 0.110f, 0.104f, 0.112f, 0.128f, 0.136f, 0.126f, 0.100f, 0.07f };

        static float KeyAt(float[] ys, float y)
        {
            y = Mathf.Clamp(y, TY[0], TY[TY.Length - 1]);
            int k = 0;
            while (k < TY.Length - 2 && y > TY[k + 1]) k++;
            float S(int i) { int a = Mathf.Max(0, i - 1), b = Mathf.Min(TY.Length - 1, i + 1); return (ys[b] - ys[a]) / (TY[b] - TY[a]); }
            float h = TY[k + 1] - TY[k], t = (y - TY[k]) / h, t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * ys[k] + (t3 - 2 * t2 + t) * S(k) * h + (-2 * t3 + 3 * t2) * ys[k + 1] + (t3 - t2) * S(k + 1) * h;
        }

        static float Torso(Vector3 p, float b, float grow = 0f)
        {
            float w = KeyAt(TW, p.y) * b + grow, d = KeyAt(TD, p.y) * Mathf.Lerp(1f, b, 0.6f) + grow;
            float x = Mathf.Abs(p.x / w), z = Mathf.Abs((p.z + 0.004f) / d);
            float q = Mathf.Pow(Mathf.Pow(x, 2.6f) + Mathf.Pow(z, 2.6f), 1f / 2.6f);
            float side = (q - 1f) * Mathf.Min(w, d) * 0.92f;
            float cap = Mathf.Max(TY[0] - p.y, p.y - TY[TY.Length - 1]);
            return cap > 0f ? (side > 0f ? Mathf.Sqrt(side * side + cap * cap) : cap) : Mathf.Max(side, cap);
        }

        /// <summary>A solid ring around a straight limb (cuffs, boot tops): capped cone between two points, rounded.</summary>
        static float Band(Vector3 p, Vector3 a, Vector3 b, float ra, float rb, float round)
        {
            Vector3 ax = b - a;
            float len = ax.magnitude;
            ax /= len;
            float t = Vector3.Dot(p - a, ax);
            float r = (p - a - ax * t).magnitude;
            float dr = r - Mathf.Lerp(ra, rb, Mathf.Clamp01(t / len)) + round, dt = Mathf.Max(-t, t - len) + round;
            return Mathf.Min(Mathf.Max(dr, dt), 0f) + new Vector2(Mathf.Max(dr, 0f), Mathf.Max(dt, 0f)).magnitude - round;
        }

        const int TorsoBones = -1; // weights run Hips -> Spine -> Chest by height

        static List<Prim> BodyPrims(Style s)
        {
            float b = s.build, l = s.limb;
            var list = new List<Prim>();
            void Add(Sdf f, int bone, int kind, float k = 0.03f, int part = PBody, bool hard = false) =>
                list.Add(new Prim { f = f, bone = bone, kind = kind, k = k, part = part, hard = hard });
            void Hard(Sdf f, int bone, int kind, int part = PBody) => Add(f, bone, kind, 0f, part, true);

            Add(p => Torso(p, b), TorsoBones, KTorso);
            foreach (float sd in new[] { 1f, -1f })
            {
                // Chest planes with a readable lower edge, trapezius flowing into the shoulder, glutes.
                Quaternion pec = Quaternion.Euler(-8f, 12f * sd, 6f * sd);
                Add(p => RoundBox(p, new Vector3(0.092f * sd * b, 1.285f, 0.088f * Mathf.Lerp(1f, b, 0.6f)), new Vector3(0.088f * b, 0.068f, 0.046f), 0.04f, pec), HeroFigureData.Chest, KTorso, 0.014f);
                Add(p => Cone(p, new Vector3(0.03f * sd, 1.46f, -0.02f), new Vector3(0.19f * sd * b, 1.385f, -0.01f), 0.052f, 0.058f), HeroFigureData.Chest, KTorso, 0.045f);
                Add(p => Ell(p, new Vector3(0.072f * sd, 0.865f, -0.058f), new Vector3(0.078f, 0.078f, 0.066f)), HeroFigureData.Hips, KTorso, 0.03f);
            }
            Hard(p => Mathf.Max(Torso(p, b, 0.009f), Mathf.Abs(p.y - 0.965f) - 0.028f), HeroFigureData.Hips, KTorso); // belt

            Add(p => Cone(p, new Vector3(0f, 1.40f, -0.015f), new Vector3(0f, 1.46f, -0.008f), 0.085f * Mathf.Lerp(1f, b, 0.5f), 0.074f), HeroFigureData.Neck, KNeck, 0.035f);
            Add(p => Cone(p, new Vector3(0f, 1.46f, -0.008f), new Vector3(0f, 1.54f, 0f), 0.074f, 0.07f), HeroFigureData.Head, KNeck, 0.02f);
            foreach (float sd in new[] { 1f, -1f })
            {
                int ua = sd > 0 ? HeroFigureData.UpperArmR : HeroFigureData.UpperArmL;
                Vector3 S = Shoulder(sd), E = Elbow(sd), W = Wrist(sd), d = ArmDir(sd);
                Add(p => Ell(p, S + new Vector3(0.012f * sd * b, -0.012f, 0f), new Vector3(0.082f * b, 0.086f, 0.084f * b)), ua, KArm, 0.045f);
                Add(p => Cone(p, S, E, 0.062f * l, 0.05f * l), ua, KArm, 0.03f);
                Add(p => Cone(p, S + d * 0.10f + Vector3.forward * 0.012f, S + d * 0.18f + Vector3.forward * 0.01f, 0.058f * l, 0.052f * l), ua, KArm, 0.02f);
                Add(p => Cone(p, E, W, 0.05f * l, 0.04f * l), ua + 1, KArm, 0.025f);
                Add(p => Cone(p, E + d * 0.05f, E + d * 0.12f, 0.058f * l, 0.05f * l), ua + 1, KArm, 0.02f);
                Hard(p => Band(p, W - d * 0.105f, W + d * 0.004f, 0.068f * l, 0.052f * l, 0.008f), ua + 1, KArm); // gauntlet cuff

                int th = sd > 0 ? HeroFigureData.ThighR : HeroFigureData.ThighL;
                Vector3 H = Hip(sd), K = Knee(sd), A = Ankle(sd);
                Add(p => Cone(p, H, K, 0.098f * l, 0.062f * l), th, KLeg, 0.04f);
                Add(p => Ell(p, Vector3.Lerp(H, K, 0.42f) + new Vector3(0.012f * sd, 0f, 0.028f), new Vector3(0.07f, 0.15f, 0.065f) * l), th, KLeg, 0.03f);
                Add(p => Ell(p, K + new Vector3(0f, 0.005f, 0.03f), new Vector3(0.048f, 0.055f, 0.046f) * l), th + 1, KLeg, 0.018f);
                Add(p => Cone(p, K, A, 0.06f * l, 0.046f * l), th + 1, KLeg, 0.025f);
                Add(p => Ell(p, K + new Vector3(0.006f * sd, -0.12f, -0.034f), new Vector3(0.06f, 0.105f, 0.058f) * l), th + 1, KLeg, 0.025f);
                // Boots: thick shaft with a turned top, rounded toe, a separate sole.
                Vector3 bt = Vector3.Lerp(K, A, 0.42f);
                Hard(p => Band(p, bt, A + Vector3.up * 0.02f, 0.079f * l, 0.062f * l, 0.012f), th + 1, KLeg);
                Hard(p => Band(p, bt + Vector3.up * 0.028f, bt - Vector3.up * 0.022f, 0.089f * l, 0.085f * l, 0.01f), th + 1, KLeg);
                Add(p => Ell(p, A + new Vector3(0f, -0.035f, 0.03f), new Vector3(0.066f, 0.075f, 0.10f) * l), th + 2, KLeg, 0.02f);
                Add(p => Mathf.Max(Ell(p, A + new Vector3(0.006f * sd, -0.06f, 0.10f), new Vector3(0.064f * l, 0.056f, 0.09f)), 0.02f - p.y), th + 2, KLeg, 0.025f);
                Hard(p => RoundBox(p, new Vector3(A.x + 0.004f * sd, 0.019f, A.z + 0.052f), new Vector3(0.068f * l, 0.021f, 0.142f), 0.018f, Quaternion.identity), th + 2, KLeg);

                if (s.groveLeaves)
                {
                    Quaternion tilt = Quaternion.Euler(0f, 0f, -30f * sd);
                    Hard(p => RotEll(p, S + new Vector3(0.035f * sd, 0.07f, 0f), new Vector3(0.125f, 0.022f, 0.10f), tilt), ua, KFree, PExtra);
                }
            }

            if (s.villain) // one huge cracked stone pauldron, left side only
            {
                Vector3 S = Shoulder(-1f);
                (Vector3 c, Vector3 h, Vector3 e)[] stones =
                {
                    (new(-0.035f, 0.055f, 0f), new(0.13f, 0.055f, 0.125f), new(4f, 8f, 24f)),
                    (new(-0.095f, -0.02f, 0.01f), new(0.085f, 0.045f, 0.115f), new(-6f, -6f, 50f)),
                    (new(0.06f, 0.085f, -0.02f), new(0.06f, 0.042f, 0.09f), new(8f, 20f, -6f)),
                    (new(-0.06f, 0.095f, -0.035f), new(0.07f, 0.04f, 0.075f), new(-14f, 30f, 16f)),
                };
                foreach (var st in stones)
                    Hard(p => RoundBox(p, S + st.c, st.h, 0.014f, Quaternion.Euler(st.e)), HeroFigureData.UpperArmL, KFree, PExtra);
            }
            return list;
        }

        static List<Prim> HeadPrims(Style s)
        {
            var list = new List<Prim>();
            void Add(Sdf f, float k, bool hard = false) => list.Add(new Prim { f = f, bone = HeroFigureData.Head, kind = KHead, k = k * s.head, hard = hard });
            float h = s.head;
            Vector3 P(float x, float y, float z) => HeadPt(s, new Vector3(x, y, z));
            Add(p => Ell(p, P(0f, 1.755f, -0.004f), new Vector3(0.093f, 0.102f, 0.102f) * h), 0f);
            Add(p => RoundBox(p, P(0f, 1.706f, 0.030f), new Vector3(0.068f, 0.056f, 0.062f) * h, 0.045f * h, Quaternion.Euler(6f, 0f, 0f)), 0.04f);
            Add(p => Ell(p, P(0f, 1.662f, 0.056f), new Vector3(0.036f, 0.026f, 0.034f) * h), 0.028f); // chin
            if (s.villain) // smooth full helm: no nose, ears or brow
            {
                return list;
            }
            Add(p => Cone(p, P(0f, 1.742f, 0.094f), P(0f, 1.722f, 0.108f), 0.009f * h, 0.015f * h), 0.012f);
            foreach (float sd in new[] { 1f, -1f })
                Add(p => Ell(p, P(0.092f * sd, 1.738f, -0.006f), new Vector3(0.014f, 0.027f, 0.019f) * h), 0.006f);
            return list;
        }

        static Sdf HairSdf(Style s)
        {
            float h = s.head;
            Vector3 P(float x, float y, float z) => HeadPt(s, new Vector3(x, y, z));
            Vector3 c = P(0f, 1.762f, -0.010f);
            Vector3 cr = new Vector3(0.102f, 0.108f, 0.110f) * h;
            float Cap(Vector3 p)
            {
                Vector3 q = (p - HeadP) / h + HeadAuthor;
                float ax = Mathf.Abs(q.x);
                // High hairline on the forehead, sideburns in front of the ears, low nape.
                float edge = q.z > 0f ? 1.797f - 0.9f * Mathf.Max(0f, ax - 0.052f) : 1.765f + 0.75f * q.z;
                return Mathf.Max(Ell(p, c, cr), (edge - q.y) * h * 0.8f);
            }
            (Vector3 a, Vector3 b, float r)[] L(params float[] v)
            {
                var r = new (Vector3 a, Vector3 b, float r)[v.Length / 7];
                for (int i = 0; i < r.Length; i++) r[i] = (P(v[7 * i], v[7 * i + 1], v[7 * i + 2]), P(v[7 * i + 3], v[7 * i + 4], v[7 * i + 5]), v[7 * i + 6] * h);
                return r;
            }
            (Vector3 a, Vector3 b, float r)[] set = s.hair switch
            {
                1 => L(-0.05f, 1.835f, 0.06f, 0.07f, 1.865f, 0.085f, 0.034f, -0.05f, 1.85f, 0.0f, 0.05f, 1.875f, -0.06f, 0.04f, 0.03f, 1.85f, 0.0f, 0.085f, 1.83f, -0.08f, 0.04f, 0f, 1.80f, -0.07f, 0f, 1.75f, -0.14f, 0.05f),
                2 => L(-0.06f, 1.83f, 0.05f, -0.085f, 1.885f, 0.06f, 0.028f, -0.025f, 1.85f, 0.06f, -0.03f, 1.915f, 0.065f, 0.03f, 0.015f, 1.85f, 0.06f, 0.035f, 1.905f, 0.075f, 0.03f, 0.055f, 1.83f, 0.045f, 0.09f, 1.88f, 0.045f, 0.028f,
                    -0.04f, 1.85f, -0.02f, -0.06f, 1.905f, -0.05f, 0.032f, 0.03f, 1.86f, -0.02f, 0.045f, 1.92f, -0.05f, 0.032f, 0f, 1.82f, -0.08f, 0f, 1.85f, -0.15f, 0.034f, 0.05f, 1.79f, -0.08f, 0.07f, 1.78f, -0.14f, 0.03f, -0.05f, 1.79f, -0.08f, -0.07f, 1.78f, -0.14f, 0.03f),
                3 => L(0.04f, 1.845f, 0.05f, 0.075f, 1.855f, 0.095f, 0.032f, -0.03f, 1.85f, 0.05f, -0.06f, 1.87f, 0.09f, 0.032f, 0f, 1.855f, 0.02f, 0.01f, 1.895f, 0.045f, 0.034f, -0.07f, 1.81f, -0.01f, -0.115f, 1.815f, -0.02f, 0.03f, 0.07f, 1.81f, -0.01f, 0.115f, 1.82f, -0.03f, 0.03f, 0f, 1.77f, -0.09f, 0.01f, 1.71f, -0.135f, 0.05f),
                4 => L(-0.035f, 1.835f, 0.06f, 0.045f, 1.905f, 0.085f, 0.042f, 0.01f, 1.84f, 0.06f, 0.085f, 1.885f, 0.06f, 0.036f, -0.04f, 1.85f, 0.0f, 0.02f, 1.895f, 0.0f, 0.042f, 0f, 1.84f, -0.06f, 0.03f, 1.85f, -0.12f, 0.04f),
                5 => L(-0.06f, 1.83f, 0.03f, -0.09f, 1.895f, 0.02f, 0.03f, -0.025f, 1.85f, 0.04f, -0.02f, 1.94f, 0.04f, 0.032f, 0.02f, 1.85f, 0.03f, 0.055f, 1.955f, 0.02f, 0.032f, 0.055f, 1.83f, 0.02f, 0.115f, 1.905f, 0.0f, 0.03f, 0f, 1.85f, -0.05f, 0.03f, 1.93f, -0.08f, 0.034f, 0f, 1.80f, -0.08f, 0.02f, 1.82f, -0.15f, 0.034f),
                _ => null,
            };
            if (set == null) return null;
            float soft = (s.hair == 2 || s.hair == 5 ? 0.010f : 0.02f) * h;
            return p =>
            {
                float d = Cap(p);
                foreach (var o in set) d = SMin(d, Cone(p, o.a, o.b, o.r, 0.006f * h), soft);
                return d;
            };
        }

        // ---------------- Hands: a fist and an open palm (both in the mesh; the shader shows one) ----------------

        static Sdf HandSdf(float sd, bool open, float l)
        {
            Vector3 W = Wrist(sd), d = ArmDir(sd), n = Vector3.forward, e = new Vector3(0.788f * sd, 0.616f, 0f); // e = thumb side
            float g = 1.26f * l;
            Vector3 Q(float along, float side, float front) => W + (d * along + e * side + n * front) * g;
            Quaternion rot = Quaternion.LookRotation(n, d); // box: x = across, y = along the fingers, z = palm normal
            var caps = new List<(Vector3 a, Vector3 b, float ra, float rb)>();
            if (open)
            {
                for (int i = 0; i < 4; i++)
                {
                    float k = i - 1.5f, len = i == 0 ? 0.078f : i == 3 ? 0.062f : 0.086f;
                    caps.Add((Q(0.088f, -k * 0.0235f, 0f), Q(0.088f + len, -k * 0.034f, 0.006f), 0.0135f * g, 0.0115f * g));
                }
                caps.Add((Q(0.035f, 0.03f, 0.006f), Q(0.075f, 0.082f, 0.012f), 0.0175f * g, 0.0135f * g));
            }
            else
            {
                for (int i = 0; i < 4; i++)
                {
                    float k = i - 1.5f;
                    caps.Add((Q(0.085f, -k * 0.024f, -0.018f), Q(0.094f, -k * 0.024f, 0.022f), 0.0165f * g, 0.0165f * g));
                    caps.Add((Q(0.094f, -k * 0.024f, 0.022f), Q(0.055f, -k * 0.023f, 0.036f), 0.0165f * g, 0.0145f * g));
                }
                caps.Add((Q(0.03f, 0.045f, 0.012f), Q(0.062f, 0.028f, 0.056f), 0.018f * g, 0.016f * g));
                caps.Add((Q(0.062f, 0.028f, 0.056f), Q(0.066f, -0.012f, 0.058f), 0.016f * g, 0.0145f * g));
            }
            Vector3 c = Q(0.052f, 0f, 0f);
            Vector3 half = (open ? new Vector3(0.047f, 0.046f, 0.018f) : new Vector3(0.046f, 0.042f, 0.032f)) * g;
            return p =>
            {
                float f = SMin(RoundBox(p, c, half, (open ? 0.014f : 0.022f) * g, rot), Cone(p, W - d * 0.02f, W + d * 0.03f, 0.04f * l, 0.036f * g), 0.014f);
                foreach (var q in caps) f = SMin(f, Cone(p, q.a, q.b, q.ra, q.rb), open ? 0.006f : 0.0035f);
                return f;
            };
        }

        // ---------------- Geometry ----------------

        sealed class Geo
        {
            public readonly List<Vector3> V = new(), N = new(), U2 = new();
            public readonly List<Vector4> U0 = new(), U1 = new(), U3 = new();
            public readonly List<BoneWeight> W = new();
            public readonly List<int> T = new();

            public void Append(Geo g)
            {
                int o = V.Count;
                V.AddRange(g.V); N.AddRange(g.N); U2.AddRange(g.U2); U0.AddRange(g.U0); U1.AddRange(g.U1); U3.AddRange(g.U3); W.AddRange(g.W);
                foreach (int t in g.T) T.Add(t + o);
            }
        }

        static float Field(List<Prim> prims, Vector3 p)
        {
            float soft = float.MaxValue, hard = float.MaxValue;
            bool any = false;
            foreach (Prim pr in prims)
            {
                float v = pr.f(p);
                if (pr.hard) hard = Mathf.Min(hard, v);
                else if (!any) { soft = v; any = true; }
                else soft = SMin(soft, v, pr.k);
            }
            return Mathf.Min(soft, hard);
        }

        static Vector3 Gradient(Sdf f, Vector3 p, float e)
        {
            float dx = f(p + new Vector3(e, 0, 0)) - f(p - new Vector3(e, 0, 0));
            float dy = f(p + new Vector3(0, e, 0)) - f(p - new Vector3(0, e, 0));
            float dz = f(p + new Vector3(0, 0, e)) - f(p - new Vector3(0, 0, e));
            Vector3 g = new(dx, dy, dz);
            return g.sqrMagnitude > 1e-12f ? g.normalized : Vector3.up;
        }

        /// <summary>Surface nets (the same mesher as Freckles), positions + normals only.</summary>
        static Geo Net(Sdf f, Vector3 min, Vector3 max, float cell)
        {
            min -= Vector3.one * (cell * 2f);
            max += Vector3.one * (cell * 2f);
            int nx = Mathf.CeilToInt((max.x - min.x) / cell) + 1, ny = Mathf.CeilToInt((max.y - min.y) / cell) + 1, nz = Mathf.CeilToInt((max.z - min.z) / cell) + 1;
            var values = new float[nx * ny * nz];
            int Id(int x, int y, int z) => x + nx * (y + ny * z);
            Vector3 At(int x, int y, int z) => min + new Vector3(x, y, z) * cell;
            for (int z = 0; z < nz; z++) for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) values[Id(x, y, z)] = f(At(x, y, z));

            var geo = new Geo();
            var cellVert = new int[nx * ny * nz];
            Array.Fill(cellVert, -1);
            int[,] edges = { { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 }, { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 }, { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 } };
            var corner = new float[8];
            for (int z = 0; z < nz - 1; z++)
            for (int y = 0; y < ny - 1; y++)
            for (int x = 0; x < nx - 1; x++)
            {
                int mask = 0;
                for (int c = 0; c < 8; c++)
                {
                    corner[c] = values[Id(x + (c & 1), y + ((c >> 1) & 1), z + ((c >> 2) & 1))];
                    if (corner[c] < 0f) mask |= 1 << c;
                }
                if (mask == 0 || mask == 255) continue;
                Vector3 sum = Vector3.zero;
                int count = 0;
                for (int e = 0; e < 12; e++)
                {
                    int a = edges[e, 0], b = edges[e, 1];
                    if ((corner[a] < 0f) == (corner[b] < 0f)) continue;
                    float t = corner[a] / (corner[a] - corner[b]);
                    Vector3 pa = new(a & 1, (a >> 1) & 1, (a >> 2) & 1), pb = new(b & 1, (b >> 1) & 1, (b >> 2) & 1);
                    sum += Vector3.Lerp(pa, pb, t);
                    count++;
                }
                Vector3 p = At(x, y, z) + sum / count * cell;
                for (int k = 0; k < 2; k++) p -= Gradient(f, p, cell * 0.3f) * Mathf.Clamp(f(p), -cell, cell);
                cellVert[Id(x, y, z)] = geo.V.Count;
                geo.V.Add(p);
                geo.N.Add(Gradient(f, p, cell * 0.35f));
            }

            void Quad(int a, int b, int c, int d)
            {
                if (a < 0 || b < 0 || c < 0 || d < 0) return;
                geo.T.Add(a); geo.T.Add(b); geo.T.Add(c); geo.T.Add(a); geo.T.Add(c); geo.T.Add(d);
            }
            for (int z = 1; z < nz - 1; z++)
            for (int y = 1; y < ny - 1; y++)
            for (int x = 1; x < nx - 1; x++)
            {
                bool inside = values[Id(x, y, z)] < 0f;
                if (inside != values[Id(x + 1, y, z)] < 0f)
                    Quad(cellVert[Id(x, y - 1, z - 1)], cellVert[Id(x, y, z - 1)], cellVert[Id(x, y, z)], cellVert[Id(x, y - 1, z)]);
                if (inside != values[Id(x, y + 1, z)] < 0f)
                    Quad(cellVert[Id(x - 1, y, z - 1)], cellVert[Id(x - 1, y, z)], cellVert[Id(x, y, z)], cellVert[Id(x, y, z - 1)]);
                if (inside != values[Id(x, y, z + 1)] < 0f)
                    Quad(cellVert[Id(x - 1, y - 1, z)], cellVert[Id(x, y - 1, z)], cellVert[Id(x, y, z)], cellVert[Id(x - 1, y, z)]);
            }
            FixWinding(geo);
            return geo;
        }

        /// <summary>Unity's front faces are clockwise: makes every triangle agree with its vertex normals.</summary>
        static void FixWinding(Geo g)
        {
            for (int i = 0; i < g.T.Count; i += 3)
            {
                Vector3 a = g.V[g.T[i]], b = g.V[g.T[i + 1]], c = g.V[g.T[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, g.N[g.T[i]] + g.N[g.T[i + 1]] + g.N[g.T[i + 2]]) < 0f)
                    (g.T[i + 1], g.T[i + 2]) = (g.T[i + 2], g.T[i + 1]);
            }
        }

        static BoneWeight Pack(List<(int bone, float w)> list)
        {
            list.Sort((a, b) => b.w.CompareTo(a.w));
            int n = Mathf.Min(4, list.Count);
            float sum = 0f;
            for (int i = 0; i < n; i++) sum += list[i].w;
            var bw = new BoneWeight();
            for (int i = 0; i < n; i++)
            {
                float w = list[i].w / sum;
                switch (i)
                {
                    case 0: bw.boneIndex0 = list[i].bone; bw.weight0 = w; break;
                    case 1: bw.boneIndex1 = list[i].bone; bw.weight1 = w; break;
                    case 2: bw.boneIndex2 = list[i].bone; bw.weight2 = w; break;
                    default: bw.boneIndex3 = list[i].bone; bw.weight3 = w; break;
                }
            }
            return bw;
        }

        static BoneWeight Rigid(int bone) => new() { boneIndex0 = bone, weight0 = 1f };

        /// <summary>Weights, region, limb coordinates (uv0) and rest position (uv2) for a blob net.</summary>
        static void Annotate(Geo g, List<Prim> prims, bool head = false)
        {
            const float T = 0.024f;
            var vals = new float[prims.Count];
            var acc = new List<(int bone, float w)>();
            void Put(int bone, float w)
            {
                if (w < 1e-3f) return;
                for (int i = 0; i < acc.Count; i++) if (acc[i].bone == bone) { acc[i] = (bone, acc[i].w + w); return; }
                acc.Add((bone, w));
            }
            for (int i = 0; i < g.V.Count; i++)
            {
                Vector3 p = g.V[i];
                float best = float.MaxValue, bestSoft = float.MaxValue;
                int nearest = 0;
                for (int k = 0; k < prims.Count; k++)
                {
                    vals[k] = prims[k].f(p);
                    if (!prims[k].hard) bestSoft = Mathf.Min(bestSoft, vals[k]);
                    if (vals[k] < best) { best = vals[k]; nearest = k; }
                }
                acc.Clear();
                Prim np = prims[nearest];
                if (np.hard && np.bone >= 0) Put(np.bone, 1f); // cuffs, soles, stones, pads move rigidly
                else
                    for (int k = 0; k < prims.Count; k++)
                    {
                        Prim pr = prims[k];
                        if (pr.hard) continue;
                        int side = pr.bone < 0 ? 0 : BoneSide(pr.bone);
                        if (side != 0 && p.x * side < -0.015f) continue; // never across the midline
                        float w = Mathf.Exp(-(vals[k] - bestSoft) / T);
                        if (w < 0.03f) continue;
                        if (pr.bone >= 0) { Put(pr.bone, w); continue; }
                        float hips = 1f - Mathf.SmoothStep(0f, 1f, (p.y - 0.96f) / 0.10f), chest = Mathf.SmoothStep(0f, 1f, (p.y - 1.07f) / 0.13f);
                        Put(HeroFigureData.Hips, w * hips);
                        Put(HeroFigureData.Chest, w * chest);
                        Put(HeroFigureData.Spine, w * Mathf.Max(0f, 1f - hips - chest));
                    }
                if (acc.Count == 0) acc.Add((np.bone < 0 ? HeroFigureData.Chest : np.bone, 1f));
                g.W.Add(Pack(acc));
                Vector4 torso = LimbCoords(p, KTorso);
                g.U1.Add(new Vector4(PBody, head ? 1f : 0f, torso.x, torso.y));
                g.U2.Add(p);
                // One-hot region (torso + neck / arm / leg / hard extra): interpolates cleanly across a border, the
                // shader takes the largest. Limb coordinates use the arm frame above the waist and the leg frame below.
                bool extra = np.part == PExtra;
                g.U3.Add(head ? Vector4.zero : new Vector4(!extra && (np.kind == KTorso || np.kind == KNeck) ? 1f : 0f,
                    !extra && np.kind == KArm ? 1f : 0f, !extra && np.kind == KLeg ? 1f : 0f, extra ? 1f : 0f));
                int frame = np.kind == KArm || np.kind == KLeg ? np.kind : (p.y > 1.1f ? KArm : KLeg);
                g.U0.Add(LimbCoords(p, frame));
            }
        }

        /// <summary>(cos, sin) of the angle around the limb (cos = front, sin = outer side) and t along it.</summary>
        static Vector4 LimbCoords(Vector3 p, int kind)
        {
            float s = p.x >= 0f ? 1f : -1f;
            Vector3 axis, origin, e1 = Vector3.forward, e2;
            float len;
            switch (kind)
            {
                case KArm:
                    origin = Shoulder(s); axis = ArmDir(s); len = UpperLen + ForeLen;
                    e2 = new Vector3(0.788f * s, 0.616f, 0f);
                    break;
                case KLeg:
                    origin = Hip(s); axis = (Ankle(s) - Hip(s)).normalized; len = (Ankle(s) - Hip(s)).magnitude;
                    e1 = Vector3.ProjectOnPlane(Vector3.forward, axis).normalized;
                    e2 = new Vector3(s, 0f, 0f);
                    break;
                default:
                    origin = new Vector3(0f, 0f, 0f); axis = Vector3.up; len = 1f;
                    e2 = Vector3.right;
                    break;
            }
            Vector3 rel = p - origin;
            float t = Vector3.Dot(rel, axis) / len;
            Vector3 r = rel - axis * Vector3.Dot(rel, axis);
            if (r.sqrMagnitude < 1e-8f) r = e1;
            r.Normalize();
            return new Vector4(Vector3.Dot(r, e1), Vector3.Dot(r, e2), t, 0f);
        }

        static void Fill(Geo g, int part, int kind, int bone)
        {
            for (int i = g.W.Count; i < g.V.Count; i++)
            {
                g.W.Add(Rigid(bone));
                g.U1.Add(new Vector4(part, 0f, 0f, 0f));
                g.U3.Add(Vector4.zero);
                g.U2.Add(g.V[i]);
                g.U0.Add(Vector4.zero);
            }
        }

        // ---------------- Extruded outlines (emblems, fins, blades) ----------------

        static List<int> EarClip(IList<Vector2> poly)
        {
            var idx = new List<int>();
            for (int i = 0; i < poly.Count; i++) idx.Add(i);
            float area = 0f;
            for (int i = 0; i < poly.Count; i++) { Vector2 a = poly[i], b = poly[(i + 1) % poly.Count]; area += a.x * b.y - b.x * a.y; }
            if (area < 0f) idx.Reverse();
            var tris = new List<int>();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 5000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                    Vector2 a = poly[ia], b = poly[ib], c = poly[ic];
                    if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) <= 1e-9f) continue; // reflex
                    bool inside = false;
                    foreach (int j in idx)
                    {
                        if (j == ia || j == ib || j == ic) continue;
                        if (InTri(poly[j], a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    tris.Add(ia); tris.Add(ib); tris.Add(ic);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            return tris;
        }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float C(Vector2 u, Vector2 v, Vector2 w) => (v.x - u.x) * (w.y - u.y) - (v.y - u.y) * (w.x - u.x);
            float d1 = C(a, b, p), d2 = C(b, c, p), d3 = C(c, a, p);
            return d1 >= 0f && d2 >= 0f && d3 >= 0f;
        }

        /// <summary>Extrudes a 2D outline: point (a, b) -> origin + a*A + b*B, thickness along +/-C (front = +C).</summary>
        static Geo Prism(IList<Vector2> outline, Vector3 origin, Vector3 A, Vector3 B, Vector3 C, float front, float back, float scale = 1f)
        {
            var g = new Geo();
            List<int> tris = EarClip(outline);
            int n = outline.Count;
            Vector3 P(int i, float c) => origin + (A * outline[i].x + B * outline[i].y) * scale + C * c;
            foreach (var (c, nrm) in new[] { (front, C), (back, -C) })
            {
                int o = g.V.Count;
                for (int i = 0; i < n; i++) { g.V.Add(P(i, c)); g.N.Add(nrm); }
                foreach (int t in tris) g.T.Add(o + t);
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 a = P(i, front), b = P(j, front), c2 = P(j, back), d = P(i, back);
                Vector3 nrm = Vector3.Cross(b - a, d - a).normalized;
                Vector3 mid = (a + b) * 0.5f - (origin + C * front);
                Vector3 inPlane = Vector3.ProjectOnPlane(mid, C);
                if (Vector3.Dot(nrm, inPlane) < 0f) nrm = -nrm;
                int o = g.V.Count;
                g.V.Add(a); g.V.Add(b); g.V.Add(c2); g.V.Add(d);
                for (int k = 0; k < 4; k++) g.N.Add(nrm);
                g.T.Add(o); g.T.Add(o + 1); g.T.Add(o + 2); g.T.Add(o); g.T.Add(o + 2); g.T.Add(o + 3);
            }
            FixWinding(g);
            return g;
        }

        static Vector2[] Ngon(int n, float r, float rot = 0f)
        {
            var p = new Vector2[n];
            for (int i = 0; i < n; i++) { float a = Mathf.Deg2Rad * (rot + 360f * i / n); p[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
            return p;
        }

        static Vector2[] Pts(params float[] xy)
        {
            var p = new Vector2[xy.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xy[2 * i], xy[2 * i + 1]);
            return p;
        }

        static Vector2[] Scale(Vector2[] p, float s)
        {
            for (int i = 0; i < p.Length; i++) p[i] *= s;
            return p;
        }

        static Vector2[] LeafOutline()
        {
            var list = new List<Vector2>();
            const int n = 10;
            for (int i = 0; i <= n; i++) { float s = i / (float)n; list.Add(new Vector2(0.44f * Mathf.Sin(Mathf.PI * s) * (1f - 0.25f * s), -0.85f + 1.75f * s)); }
            for (int i = n - 1; i >= 1; i--) { float s = i / (float)n; list.Add(new Vector2(-0.44f * Mathf.Sin(Mathf.PI * s) * (1f - 0.25f * s), -0.85f + 1.75f * s)); }
            list.Add(new Vector2(-0.05f, -0.98f)); list.Add(new Vector2(0.05f, -0.98f)); // stem
            Quaternion r = Quaternion.Euler(0f, 0f, -28f);
            for (int i = 0; i < list.Count; i++) list[i] = r * list[i];
            return list.ToArray();
        }

        /// <summary>Emblem symbol outlines (unit size, y up, as seen from the front).</summary>
        static Vector2[] Symbol(int id) => id switch
        {
            0 => Pts(0f, 0.62f, 0.62f, 0.0f, 0.62f, -0.42f, 0f, 0.2f, -0.62f, -0.42f, -0.62f, 0f),                    // upward chevron
            1 => Pts(0f, -0.95f, 0.5f, -0.8f, 0.75f, -0.4f, 0.7f, 0.05f, 0.5f, 0.5f, 0.42f, 0.12f, 0.24f, 0.52f, 0.08f, 1.0f,
                     -0.06f, 0.45f, -0.26f, 0.7f, -0.34f, 0.25f, -0.6f, 0.45f, -0.72f, 0.0f, -0.7f, -0.45f, -0.45f, -0.82f),     // flame
            2 => Pts(-0.9f, -0.62f, 0.9f, -0.62f, 0.9f, -0.32f, 0.58f, -0.18f, 0.78f, 0.16f, 0.66f, 0.56f, 0.34f, 0.82f, -0.06f, 0.86f,
                     -0.42f, 0.64f, -0.56f, 0.28f, -0.3f, 0.44f, 0.02f, 0.5f, 0.26f, 0.32f, 0.3f, 0.04f, 0.0f, -0.14f, -0.46f, -0.24f, -0.9f, -0.34f), // wave curl
            3 => LeafOutline(),
            4 => Pts(0.22f, 1.0f, -0.48f, -0.06f, -0.06f, -0.06f, -0.28f, -1.0f, 0.48f, 0.16f, 0.06f, 0.16f, 0.36f, 1.0f),       // bolt
            _ => Pts(-0.1f, 0.9f, 0.4f, 0.2f, 0.12f, -0.95f, -0.42f, -0.1f),  // Cinderveil: one ember shard
        };

        /// <summary>Tide: two rolling wave bands (one curl read as the digit 2).</summary>
        static Vector2[][] Symbols(int id)
        {
            if (id != 2) return new[] { Symbol(id) };
            Vector2[] Band(float y0, float phase)
            {
                const int n = 14;
                var p = new List<Vector2>();
                for (int i = 0; i <= n; i++) { float x = -0.86f + 1.72f * i / n; p.Add(new Vector2(x, y0 + 0.17f * Mathf.Sin(x * 3.6f + phase))); }
                for (int i = n; i >= 0; i--) { float x = -0.86f + 1.72f * i / n; p.Add(new Vector2(x, y0 - 0.25f + 0.17f * Mathf.Sin(x * 3.6f + phase))); }
                return p.ToArray();
            }
            return new[] { Band(0.5f, 0.3f), Band(-0.05f, 0.3f) , Band(-0.6f, 0.3f) };
        }

        static Vector2[] Plate(int id) => id switch
        {
            0 => Ngon(6, 1f, 90f),
            3 => Scale(LeafOutline(), 1.25f),                                   // Grove: a leaf-shaped badge, no round disc
            4 => Pts(0f, 1.15f, 0.72f, 0f, 0f, -1.15f, -0.72f, 0f),              // Spark: tall rhombus
            5 => Pts(-0.25f, 1.1f, 0.62f, 0.75f, 0.9f, -0.2f, 0.15f, -1.1f, -0.75f, -0.6f, -0.85f, 0.45f), // a rough stone
            _ => Ngon(18, 1f, 90f),
        };

        const float EmblemY = 1.295f;

        /// <summary>Emblem outlines subdivided and wrapped onto the chest of this body (nothing stands proud of it).</summary>
        static Geo Emblem(int id, List<Prim> prims, float scale, bool plate)
        {
            var soft = prims.FindAll(p => !p.hard);
            Sdf f = p => Field(soft, p);
            var res = new Geo();
            void Wrap(Vector2[] outline, float size, float lift, int part)
            {
                List<int> tris = EarClip(outline);
                var pos = new List<Vector2>();
                void Split(Vector2 a, Vector2 b, Vector2 c, int n)
                {
                    if (n == 0) { pos.Add(a); pos.Add(b); pos.Add(c); return; }
                    Vector2 ab = (a + b) / 2f, bc = (b + c) / 2f, ca = (c + a) / 2f;
                    Split(a, ab, ca, n - 1); Split(ab, b, bc, n - 1); Split(ca, bc, c, n - 1); Split(ab, bc, ca, n - 1);
                }
                for (int i = 0; i < tris.Count; i += 3) Split(outline[tris[i]], outline[tris[i + 1]], outline[tris[i + 2]], 2);
                (Vector3 p, Vector3 n) On(Vector2 v)
                {
                    var at = new Vector3(-v.x * size, EmblemY + v.y * size, 0.4f); // outline x -> world -X: reads right from the front
                    while (f(at) > 0f && at.z > 0f) at.z -= 0.004f;
                    float lo = at.z, hi = at.z + 0.004f;
                    for (int k = 0; k < 8; k++) { at.z = (lo + hi) * 0.5f; if (f(at) < 0f) lo = at.z; else hi = at.z; }
                    return (at, Gradient(f, at, 0.006f));
                }
                var g = new Geo();
                foreach (Vector2 v in pos)
                {
                    (Vector3 p, Vector3 n) = On(v);
                    g.T.Add(g.V.Count);
                    g.V.Add(p + n * lift); g.N.Add(n);
                }
                int oN = outline.Length;
                for (int i = 0; i < oN; i++)
                for (int q = 0; q < 4; q++)
                {
                    Vector2 a = Vector2.Lerp(outline[i], outline[(i + 1) % oN], q / 4f), c = Vector2.Lerp(outline[i], outline[(i + 1) % oN], (q + 1) / 4f);
                    (Vector3 pa, Vector3 na) = On(a); (Vector3 pc, Vector3 nc) = On(c);
                    Vector3 side = Vector3.Cross(pc - pa, na).normalized;
                    if (Vector3.Dot(side, new Vector3(-(a.x + c.x), a.y + c.y, 0f)) < 0f) side = -side;
                    int o = g.V.Count;
                    g.V.Add(pa + na * lift); g.V.Add(pc + nc * lift); g.V.Add(pc - nc * 0.006f); g.V.Add(pa - na * 0.006f);
                    for (int k = 0; k < 4; k++) g.N.Add(side);
                    g.T.Add(o); g.T.Add(o + 1); g.T.Add(o + 2); g.T.Add(o); g.T.Add(o + 2); g.T.Add(o + 3);
                }
                FixWinding(g);
                Fill(g, part, KFree, HeroFigureData.Chest);
                res.Append(g);
            }
            if (plate) Wrap(Plate(id), 0.088f * scale, 0.0045f, PPlate);
            foreach (Vector2[] o in Symbols(id)) Wrap(o, (plate ? 0.064f : 0.092f) * scale, plate ? 0.009f : 0.006f, PSymbol);
            for (int i = 0; i < res.V.Count; i++) res.V[i] -= ChestP;
            return res;
        }

        static void AddExtra(Geo body, Geo g, int bone, int part = PExtra)
        {
            Fill(g, part, KFree, bone);
            body.Append(g);
        }

        static Geo Tube(Vector3 a, Vector3 b, float ra, float rb, int sides = 8)
        {
            var g = new Geo();
            Vector3 ax = (b - a).normalized, e1 = Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.right).normalized, e2 = Vector3.Cross(ax, e1);
            for (int i = 0; i < sides; i++)
            {
                float an = Mathf.PI * 2f * i / sides;
                Vector3 n = e1 * Mathf.Cos(an) + e2 * Mathf.Sin(an);
                g.V.Add(a + n * ra); g.N.Add(n); g.V.Add(b + n * rb); g.N.Add(n);
            }
            for (int i = 0; i < sides; i++) { int p = 2 * i, q = 2 * ((i + 1) % sides); g.T.AddRange(new[] { p, p + 1, q + 1, p, q + 1, q }); }
            FixWinding(g);
            return g;
        }

        /// <summary>Cape draped from clasps on the shoulders over the trapezius and down the back, with folds; every point is
        /// pushed out of the body. Half capes use part of the u range; the villain's hem is torn strips, long on the left.</summary>
        static Geo Cape(Style s, List<Prim> prims, Geo clasps)
        {
            const int cols = 29, rows = 24;
            var solid = prims.FindAll(p => p.hard ? p.part == PExtra : p.kind == KTorso || p.kind == KNeck || p.kind == KLeg
                || p.bone == HeroFigureData.UpperArmR || p.bone == HeroFigureData.UpperArmL);
            Sdf f = p => Field(solid, p);
            float[] strips = { 1f, 0.97f, 0.90f, 0.94f, 0.80f, 0.86f, 0.72f, 0.69f, 0.77f, 0.60f, 0.64f, 0.52f, 0.56f, 0.44f, 0.5f };
            float Len(int c)
            {
                float k = c / (cols - 1f), u = k * 2f - 1f;
                return s.hem switch
                {
                    1 => 0.84f + 0.16f * (1f - Mathf.Abs(((k * 3f) % 1f) * 2f - 1f)),
                    2 => strips[Mathf.Min(strips.Length - 1, c / 2)],
                    _ => 1f - 0.06f * u * u,
                };
            }
            var g = new Geo();
            float wide = Mathf.Lerp(1f, s.build, 0.7f);
            Vector3 Pt(float k, float v, float len)
            {
                float u = Mathf.Lerp(s.uMin, s.uMax, k), vv = v * len;
                float th = u * 88f * Mathf.Deg2Rad;
                var top = new Vector3(0.172f * Mathf.Sin(th) * wide, 1.62f, -0.012f - 0.085f * Mathf.Cos(th));
                while (f(top) > 0.012f && top.y > 1.2f) top.y -= 0.003f; // the top edge rests on the shoulders
                float a = Mathf.SmoothStep(0f, 1f, vv / 0.2f);
                float half = Mathf.Lerp(0.185f * wide, s.capeBot, Mathf.Pow(vv, 0.85f));
                float fold = Mathf.Sin(u * Mathf.PI * 3.3f + 0.6f) * 0.026f * Mathf.Pow(vv, 0.6f);
                var fall = new Vector3(u * half, Mathf.Lerp(top.y, 1.39f, a) - vv * s.capeLen, -0.135f - 0.10f * vv + 0.03f * u * u + fold);
                Vector3 p = Vector3.Lerp(top - Vector3.up * (vv * s.capeLen), fall, a);
                for (int i = 0; i < 5; i++)
                {
                    float d = 0.014f - f(p);
                    if (d <= 0f) break;
                    p += Gradient(f, p, 0.006f) * d;
                }
                return p;
            }
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                float k = c / (cols - 1f), v = r / (rows - 1f), len = Len(c);
                g.V.Add(Pt(k, v, len));
                g.U0.Add(new Vector4(Mathf.Lerp(-1f, 1f, k), v * len, v, 0f));
            }
            int Id(int r, int c) => Mathf.Clamp(r, 0, rows - 1) * cols + Mathf.Clamp(c, 0, cols - 1);
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                Vector3 at = g.V[Id(r, c)];
                Vector3 n = Vector3.Cross(g.V[Id(r, c + 1)] - g.V[Id(r, c - 1)], g.V[Id(r + 1, c)] - g.V[Id(r - 1, c)]).normalized;
                if (Vector3.Dot(n, at - new Vector3(0f, Mathf.Min(at.y, 1.2f), 0.06f)) < 0f) n = -n;
                g.N.Add(n);
            }
            for (int r = 0; r < rows - 1; r++)
            for (int c = 0; c < cols - 1; c++)
            {
                int a = Id(r, c), b = a + 1, d = a + cols, e = d + 1;
                g.T.AddRange(new[] { a, b, e, a, e, d });
            }
            FixWinding(g);
            var acc = new List<(int bone, float w)>();
            for (int i = 0; i < g.V.Count; i++)
            {
                Vector3 p = g.V[i];
                float hold = 1f - Mathf.SmoothStep(0f, 1f, (g.U0[i].y * s.capeLen - 0.02f) / 0.16f); // the shoulders hold the top edge
                float q = Mathf.Clamp((CapeTopY - p.y) / CapeStep - 0.5f, 0f, 2f);
                int i0 = Mathf.Min(1, Mathf.FloorToInt(q));
                float a = Mathf.SmoothStep(0f, 1f, q - i0), wr = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.16f, 0.16f, p.x));
                acc.Clear();
                if (hold > 0.01f) acc.Add((HeroFigureData.Chest, hold));
                acc.Add((HeroFigureData.CapeR0 + i0, (1f - a) * wr * (1f - hold)));
                acc.Add((HeroFigureData.CapeR0 + i0 + 1, a * wr * (1f - hold)));
                acc.Add((HeroFigureData.CapeL0 + i0, (1f - a) * (1f - wr) * (1f - hold)));
                acc.Add((HeroFigureData.CapeL0 + i0 + 1, a * (1f - wr) * (1f - hold)));
                acc.RemoveAll(e => e.w < 1e-4f);
                if (acc.Count == 0) acc.Add((HeroFigureData.Chest, 1f));
                g.W.Add(Pack(acc));
                g.U1.Add(new Vector4(PCape, 0f, 0f, 0f));
                g.U3.Add(Vector4.zero);
                g.U2.Add(p);
            }
            foreach (int c in new[] { 0, cols - 1 }) // two clasps
            {
                Vector3 at = g.V[Id(0, c)];
                Vector3 n = Gradient(f, at, 0.006f), e1 = Vector3.Cross(n, Vector3.forward).normalized, e2 = Vector3.Cross(n, e1);
                AddExtra(clasps, Prism(Ngon(6, 1f, 30f), at, e1, e2, n, 0.004f, -0.02f, 0.027f), HeroFigureData.Chest, PClasp);
            }
            return g;
        }

        /// <summary>Grove's leaf sail, held overhead with both hands: one big drooping leaf, midrib, two stems and a hand bar.</summary>
        static Geo Glider()
        {
            var g = new Geo();
            const int nz = 37, nx = 17;
            float Half(float t) // t 0 tail .. 1 nose: pointed leaf with a serrated edge
            {
                float w = 0.92f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.8f))), 0.85f);
                return Mathf.Max(0.006f, w * (1f - 0.12f * Mathf.Abs(((t * 9f) % 1f) - 0.2f)));
            }
            for (int i = 0; i < nz; i++) for (int j = 0; j < nx; j++)
            {
                float t = i / (nz - 1f), u = j / (nx - 1f) * 2f - 1f, x = u * Half(t);
                g.V.Add(new Vector3(x, 2.16f - 0.30f * x * x - 0.06f * Mathf.Abs(x) - 0.64f * (t - 0.6f) * (t - 0.6f), Mathf.Lerp(-1.0f, 0.95f, t)));
                g.U0.Add(new Vector4(u, t, 0f, 0f));
            }
            int Id(int i, int j) => Mathf.Clamp(i, 0, nz - 1) * nx + Mathf.Clamp(j, 0, nx - 1);
            for (int i = 0; i < nz; i++) for (int j = 0; j < nx; j++)
            {
                Vector3 n = Vector3.Cross(g.V[Id(i + 1, j)] - g.V[Id(i - 1, j)], g.V[Id(i, j + 1)] - g.V[Id(i, j - 1)]).normalized;
                g.N.Add(n.y < 0f ? -n : n);
            }
            for (int i = 0; i < nz - 1; i++) for (int j = 0; j < nx - 1; j++) { int a = Id(i, j); g.T.AddRange(new[] { a, a + 1, a + nx + 1, a, a + nx + 1, a + nx }); }
            FixWinding(g);
            for (int i = 0; i < g.V.Count; i++) { g.W.Add(Rigid(0)); g.U1.Add(new Vector4(PGlider, 0f, 0f, 0f)); g.U3.Add(Vector4.zero); g.U2.Add(g.V[i]); }
            AddExtra(g, Tube(new Vector3(0f, 1.87f, -1.08f), new Vector3(0f, 2.145f, 0.15f), 0.016f, 0.03f), 0, PClasp);
            AddExtra(g, Tube(new Vector3(0f, 2.145f, 0.15f), new Vector3(0f, 2.06f, 0.92f), 0.03f, 0.012f), 0, PClasp);
            foreach (float sd in new[] { 1f, -1f }) AddExtra(g, Tube(new Vector3(0f, 2.14f, 0.06f), new Vector3(0.24f * sd, 1.86f, 0.06f), 0.022f, 0.018f), 0, PClasp);
            AddExtra(g, Tube(new Vector3(-0.36f, 1.86f, 0.06f), new Vector3(0.36f, 1.86f, 0.06f), 0.02f, 0.02f), 0, PClasp);
            return g;
        }

        // ---------------- Assembly ----------------

        static Geo BuildBody(Style s, List<Prim> prims, System.Text.StringBuilder log)
        {
            List<Prim> main = prims.FindAll(p => p.part != PExtra);
            Geo g = Net(p => Field(main, p), new Vector3(-0.66f, 0f, -0.22f), new Vector3(0.66f, 1.6f, 0.24f), 0.0230f);
            Annotate(g, main);
            foreach (float sd in new[] { 1f, -1f }) // leaf pads, stones: their own crisper nets
            {
                List<Prim> ex = prims.FindAll(p => p.part == PExtra && BoneSide(p.bone) == (sd > 0 ? 1 : -1));
                if (ex.Count == 0) continue;
                Vector3 c = Shoulder(sd);
                AddExtra(g, Net(p => Field(ex, p), c - Vector3.one * 0.24f, c + Vector3.one * 0.24f, s.villain ? 0.022f : 0.019f), ex[0].bone);
            }
            int nb = g.T.Count / 3;

            List<Prim> head = HeadPrims(s);
            Geo hg = Net(p => Field(head, p), HeadPt(s, new Vector3(-0.12f, 1.62f, -0.125f)), HeadPt(s, new Vector3(0.12f, 1.87f, 0.135f)), 0.0158f);
            Annotate(hg, head, true);
            g.Append(hg);
            int nh = hg.T.Count / 3;

            Sdf hair = HairSdf(s);
            if (hair != null)
            {
                Geo hr = Net(hair, HeadPt(s, new Vector3(-0.16f, 1.66f, -0.22f)), HeadPt(s, new Vector3(0.16f, 1.99f, 0.16f)), 0.0150f);
                AddExtra(g, hr, HeroFigureData.Head, PHair);
                nh += hr.T.Count / 3;
            }
            if (s.collar) // rolled collar: its own smooth net
            {
                Geo roll = Net(p =>
                {
                    Vector3 q = Quaternion.Euler(-10f, 0f, 0f) * (p - new Vector3(0f, 1.43f, -0.008f));
                    return new Vector2(new Vector2(q.x, q.z).magnitude - 0.104f, q.y).magnitude - 0.027f;
                }, new Vector3(-0.14f, 1.36f, -0.15f), new Vector3(0.14f, 1.49f, 0.14f), 0.0155f);
                AddExtra(g, roll, HeroFigureData.Chest);
            }
            foreach (float sd in new[] { 1f, -1f })
            foreach (bool open in new[] { false, true })
            {
                Vector3 c = Wrist(sd) + ArmDir(sd) * 0.10f;
                Geo hand = Net(HandSdf(sd, open, s.limb), c - Vector3.one * 0.17f, c + Vector3.one * 0.19f, 0.0142f);
                Fill(hand, open ? PHandOpen : PFist, KFree, sd > 0 ? HeroFigureData.HandR : HeroFigureData.HandL);
                for (int i = 0; i < hand.U1.Count; i++) hand.U1[i] = new Vector4(hand.U1[i].x, 0f, sd, 0f);
                nh += hand.T.Count / 3;
                g.Append(hand);
            }

            if (s.tideFins)
            {
                AddExtra(g, Prism(Pts(-0.07f, -0.03f, 0.11f, -0.06f, 0.15f, -0.01f, 0.12f, 0.03f, 0.02f, 0.085f, -0.035f, 0.05f),
                    HeadPt(s, new Vector3(0f, 1.825f, 0f)), Vector3.back, Vector3.up, Vector3.right, 0.011f, -0.011f, 1.25f), HeroFigureData.Head);
                foreach (float sd in new[] { 1f, -1f })
                {
                    Vector3 d = ArmDir(sd), e2 = new Vector3(0.788f * sd, 0.616f, 0f);
                    AddExtra(g, Prism(Pts(-0.02f, -0.01f, 0.13f, -0.01f, 0.15f, 0.075f), Elbow(sd) + d * 0.2f + e2 * 0.035f, -d, e2, Vector3.forward, 0.009f, -0.009f),
                        sd > 0 ? HeroFigureData.ForeArmR : HeroFigureData.ForeArmL);
                }
            }
            if (s.cape)
            {
                var clasps = new Geo();
                g.Append(Cape(s, prims, clasps));
                g.Append(clasps);
            }
            log.Append($" {s.look} {g.T.Count / 3} (body {nb}, head+hair+hands {nh})");
            return g;
        }

        static Mesh ToMesh(string name, Geo g, Matrix4x4[] bindposes)
        {
            var m = new Mesh { name = name, indexFormat = g.V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(g.V);
            m.SetNormals(g.N);
            m.SetUVs(0, g.U0);
            m.SetUVs(1, g.U1);
            m.SetUVs(2, g.U2);
            m.SetUVs(3, g.U3);
            m.SetTriangles(g.T, 0);
            if (bindposes != null)
            {
                m.boneWeights = g.W.ToArray();
                m.bindposes = bindposes;
            }
            m.RecalculateBounds();
            m.UploadMeshData(false);
            return m;
        }

        [MenuItem("TidyHero/Build Hero Figures")]
        public static void Build()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Vector3[] rest = RestPositions();
            var bind = new Matrix4x4[rest.Length];
            for (int i = 0; i < rest.Length; i++) bind[i] = Matrix4x4.Translate(-rest[i]);

            if (!Directory.Exists(Folder)) Directory.CreateDirectory(Folder);
            AssetDatabase.DeleteAsset(AssetPath);
            var data = ScriptableObject.CreateInstance<HeroFigureData>();
            data.name = "HeroFigures";
            AssetDatabase.CreateAsset(data, AssetPath);
            data.material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath)) { name = "HeroFigure", enableInstancing = false };
            AssetDatabase.AddObjectToAsset(data.material, data);

            Style[] styles = Styles();
            data.bodies = new Mesh[styles.Length];
            data.hasCape = new bool[styles.Length];
            data.triangles = new int[styles.Length];
            data.emblems = new Mesh[HeroFigureData.EmblemWaver + 5];
            var log = new System.Text.StringBuilder();
            void AddEmblem(int slot, Geo g)
            {
                Mesh m = ToMesh("Emblem_" + slot, g, null);
                AssetDatabase.AddObjectToAsset(m, data);
                data.emblems[slot] = m;
            }
            foreach (Style s in styles)
            {
                int i = (int)s.look;
                List<Prim> prims = BodyPrims(s);
                Geo g = BuildBody(s, prims, log);
                Mesh mesh = ToMesh("Hero_" + s.look, g, bind);
                AssetDatabase.AddObjectToAsset(mesh, data);
                data.bodies[i] = mesh;
                data.hasCape[i] = s.cape;
                data.triangles[i] = g.T.Count / 3;
                if (s.look == HeroLook.Waver) for (int e = 0; e < 5; e++) AddEmblem(HeroFigureData.EmblemWaver + e, Emblem(e, prims, 0.86f, e == 0));
                else AddEmblem(i, Emblem(i, prims, 1f, i == 0 || i == 4 || i == 5));
            }
            Mesh glider = ToMesh("LeafSail", Glider(), null);
            AssetDatabase.AddObjectToAsset(glider, data);
            data.glider = glider;
            data.boneNames = (string[])BoneNames.Clone();
            data.boneParents = (int[])BoneParents.Clone();
            data.boneRest = rest;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(AssetPath);
            Debug.Log($"[TidyHero] Hero figures: triangles{log}; built in {watch.Elapsed.TotalSeconds:0.0} s");
        }
    }
}
