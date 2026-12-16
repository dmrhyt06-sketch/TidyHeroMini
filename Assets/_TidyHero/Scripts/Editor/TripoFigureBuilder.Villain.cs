using System.Collections.Generic;
using System.Text;
using TidyHero.World;
using UnityEditor;
using UnityEngine;

namespace TidyHero.EditorTools
{
    public static partial class TripoFigureBuilder
    {
        // Fixes for the owner's Tripo villain Dreadcrown (hand sparks, skirt weights, hip-to-hand bridges).

        /// <summary>Rest positions (model-root space) of a skinned mesh's vertices and of named bones.</summary>
        static Vector3[] RootSpace(Mesh mesh, SkinnedMeshRenderer smr, Transform root)
        {
            Matrix4x4 m = root.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            Vector3[] v = mesh.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
            return v;
        }

        static Vector3 BonePos(SkinnedMeshRenderer smr, Transform root, string suffix)
        {
            Matrix4x4 toRoot = root.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            Transform[] b = smr.bones;
            Matrix4x4[] bind = smr.sharedMesh.bindposes;
            for (int i = 0; i < Mathf.Min(b.Length, bind.Length); i++)
                if (b[i].name.EndsWith(suffix)) return toRoot.MultiplyPoint3x4(bind[i].inverse.MultiplyPoint3x4(Vector3.zero));
            return Vector3.zero;
        }

        /// <summary>
        /// Dreadcrown (owner: "something like a weapon under his arms"): the sculpted magenta lightning arcs and spark beads round
        /// both claws / forearms are small loose islands; their triangles are dropped (the dark-energy orb between his hands,
        /// <c>World/DarkOrb.cs</c>, replaces them). Islands under 1/50 of the mesh whose middle is within 0.2 m of a forearm / hand.
        /// </summary>
        static int RemoveHandSparks(Mesh mesh, SkinnedMeshRenderer smr, Transform root)
        {
            Vector3[] v = mesh.vertices;
            Vector3[] p = RootSpace(mesh, smr, root);
            int[] island = Islands(mesh, v);
            var count = new Dictionary<int, int>();
            var centre = new Dictionary<int, Vector3>();
            for (int i = 0; i < v.Length; i++)
            {
                count[island[i]] = (count.TryGetValue(island[i], out int c) ? c : 0) + 1;
                centre[island[i]] = (centre.TryGetValue(island[i], out Vector3 s) ? s : Vector3.zero) + p[i];
            }
            Vector3 hr = BonePos(smr, root, "RightHand"), hl = BonePos(smr, root, "LeftHand");
            Vector3 fr = BonePos(smr, root, "RightForeArm"), fl = BonePos(smr, root, "LeftForeArm");
            float Seg(Vector3 q, Vector3 a, Vector3 b) { Vector3 ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(q - a, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude)); return Vector3.Distance(q, a + ab * t); }
            var drop = new HashSet<int>();
            foreach (var kv in count)
            {
                if (kv.Value > v.Length / 50) continue;
                Vector3 cc = centre[kv.Key] / kv.Value;
                float d = Mathf.Min(Mathf.Min(Seg(cc, fr, hr), Seg(cc, fl, hl)), Mathf.Min(Vector3.Distance(cc, hr), Vector3.Distance(cc, hl)));
                if (d < 0.2f) drop.Add(kv.Key);
            }
            int[] t = mesh.triangles;
            var keep = new List<int>(t.Length);
            int removed = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                if (drop.Contains(island[t[i]])) { removed++; continue; }
                keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]);
            }
            mesh.triangles = keep.ToArray();
            return removed;
        }

        /// <summary>
        /// Round 33 (owner: "fix Dreadcrown's skirt plates too"): Tripo weighted his long skirt like trousers (57 % on the shins,
        /// 34 % thighs, 8 % hips, patchy from vertex to vertex). Wherever neighbouring cloth followed different bones the sheet
        /// folded through itself as soon as the legs moved (Menace stance, flight, tumble): its double layer turned inside out
        /// and the ink hull drew the flipped faces as flat dark plates beside the hips. Every hanging cloth island (no arm
        /// weight, top at the belt, reaching below the knees) is re-weighted smoothly: hips at the belt, blending to at most
        /// <see cref="SkirtLegShare"/> on the thighs by the knees (never the shins / feet), left / right by a soft ramp across
        /// the middle. A cloth then hangs and swings with the hips and thighs as one sheet.
        /// </summary>
        static string ReweightSkirt(Mesh mesh, SkinnedMeshRenderer smr, Transform root)
        {
            Vector3[] v = mesh.vertices;
            Vector3[] p = RootSpace(mesh, smr, root);
            BoneWeight[] w = mesh.boneWeights;
            Transform[] bones = smr.bones;
            int hipsI = -1, upR = -1, upL = -1;
            var armBone = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                string n = bones[i].name;
                armBone[i] = n.Contains("Arm") || n.Contains("Hand") || n.Contains("Shoulder");
                if (n.EndsWith("Hips")) hipsI = i;
                if (n.EndsWith("RightUpLeg")) upR = i;
                if (n.EndsWith("LeftUpLeg")) upL = i;
            }
            if (hipsI < 0 || upR < 0 || upL < 0) return "no hips / thigh bones";
            Vector3 hips = BonePos(smr, root, "Hips");
            float kneeY = (BonePos(smr, root, "RightLeg").y + BonePos(smr, root, "LeftLeg").y) * 0.5f;
            float beltY = hips.y + 0.02f;
            int[] island = Islands(mesh, v);
            var count = new Dictionary<int, int>();
            var armW = new Dictionary<int, float>();
            var minY = new Dictionary<int, float>();
            var maxY = new Dictionary<int, float>();
            for (int i = 0; i < v.Length; i++)
            {
                int id = island[i];
                BoneWeight q = w[i];
                float a = (armBone[q.boneIndex0] ? q.weight0 : 0f) + (armBone[q.boneIndex1] ? q.weight1 : 0f) + (armBone[q.boneIndex2] ? q.weight2 : 0f) + (armBone[q.boneIndex3] ? q.weight3 : 0f);
                count[id] = (count.TryGetValue(id, out int c) ? c : 0) + 1;
                armW[id] = (armW.TryGetValue(id, out float f) ? f : 0f) + a;
                minY[id] = Mathf.Min(minY.TryGetValue(id, out float lo) ? lo : float.MaxValue, p[i].y);
                maxY[id] = Mathf.Max(maxY.TryGetValue(id, out float hi) ? hi : float.MinValue, p[i].y);
            }
            var cloth = new HashSet<int>();
            foreach (var kv in count)
                if (kv.Value >= 200 && armW[kv.Key] / kv.Value < 0.05f && maxY[kv.Key] < hips.y + 0.12f && minY[kv.Key] < kneeY)
                    cloth.Add(kv.Key);
            int changed = 0;
            for (int i = 0; i < v.Length; i++)
            {
                if (!cloth.Contains(island[i])) continue;
                float leg = SkirtLegShare * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(beltY, kneeY, p[i].y));
                float right = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-SkirtSideRamp, SkirtSideRamp, p[i].x - hips.x));
                var weights = new List<(int bone, float w)> { (hipsI, 1f - leg), (upR, leg * right), (upL, leg * (1f - right)) };
                weights.Sort((x, y) => y.w.CompareTo(x.w));
                w[i] = new BoneWeight
                {
                    boneIndex0 = weights[0].bone, weight0 = weights[0].w,
                    boneIndex1 = weights[1].bone, weight1 = weights[1].w,
                    boneIndex2 = weights[2].bone, weight2 = weights[2].w,
                };
                changed++;
            }
            mesh.boneWeights = w;
            return $"{cloth.Count} hanging cloth island(s), {changed} vertices re-weighted (hips -> thighs {SkirtLegShare:0.00} by the knees, belt y {beltY:0.00}, knee y {kneeY:0.00})";
        }

        public static float SkirtLegShare = 0.7f, SkirtSideRamp = 0.1f;

        /// <summary>
        /// Round 32 (owner: "something like a weapon under the villain's arms"): Tripo welded cloth beside the hands (cape /
        /// skirt edges) to the forearms, so every arms-out pose pulled a long dark blade-like sheet from the hip to the hand.
        /// The skeleton is posed twice (arms up and out, arms forward), the mesh skinned on the CPU, and every triangle below
        /// the chest that stretches past 1.7x while it joins arm-weighted and body-weighted vertices is dropped.
        /// </summary>
        static int CutArmBridges(Mesh mesh, SkinnedMeshRenderer smr, Transform root, bool handOnly = false)
        {
            Transform[] bones = smr.bones;
            Matrix4x4[] bind = mesh.bindposes;
            BoneWeight[] w = mesh.boneWeights;
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            int nb = bones.Length;
            var arm = new bool[nb];
            Transform armR = null, armL = null;
            for (int i = 0; i < nb; i++)
            {
                string n = bones[i].name;
                arm[i] = handOnly ? n.Contains("Hand") || n.StartsWith("TH_") : n.Contains("Arm") || n.Contains("Hand") || n.Contains("Shoulder");
                if (n.EndsWith("RightArm")) armR = bones[i];
                if (n.EndsWith("LeftArm")) armL = bones[i];
            }
            if (!armR || !armL) return 0;
            float ArmW(int i) { BoneWeight b = w[i]; return (arm[b.boneIndex0] ? b.weight0 : 0f) + (arm[b.boneIndex1] ? b.weight1 : 0f) + (arm[b.boneIndex2] ? b.weight2 : 0f) + (arm[b.boneIndex3] ? b.weight3 : 0f); }
            Matrix4x4 toWorld = smr.transform.localToWorldMatrix;
            var rest = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) rest[i] = toWorld.MultiplyPoint3x4(v[i]);
            Matrix4x4 toRoot = root.worldToLocalMatrix;
            float hipsY = smr.rootBone ? toRoot.MultiplyPoint3x4(smr.rootBone.position).y : 0.5f;
            var worst = new float[t.Length / 3];
            Quaternion r0 = armR.rotation, l0 = armL.rotation;
            var skin = new Matrix4x4[nb];
            var posed = new Vector3[v.Length];
            for (int pose = 0; pose < 3; pose++)
            {
                Vector3 axis = pose == 1 ? root.right : root.forward;
                float ang = pose == 0 ? 75f : pose == 1 ? -80f : 150f;
                armR.rotation = Quaternion.AngleAxis(pose == 1 ? ang : ang, axis) * r0;
                armL.rotation = Quaternion.AngleAxis(pose == 1 ? ang : -ang, axis) * l0;
                for (int b = 0; b < nb; b++) skin[b] = bones[b].localToWorldMatrix * bind[b];
                for (int i = 0; i < v.Length; i++)
                {
                    BoneWeight bw = w[i];
                    Vector3 lp = v[i];
                    posed[i] = skin[bw.boneIndex0].MultiplyPoint3x4(lp) * bw.weight0 + skin[bw.boneIndex1].MultiplyPoint3x4(lp) * bw.weight1
                             + skin[bw.boneIndex2].MultiplyPoint3x4(lp) * bw.weight2 + skin[bw.boneIndex3].MultiplyPoint3x4(lp) * bw.weight3;
                }
                for (int i = 0; i < t.Length; i += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = t[i + e], c = t[i + (e + 1) % 3];
                        float lr = (rest[a] - rest[c]).magnitude;
                        if (lr < 1e-7f) continue;
                        worst[i / 3] = Mathf.Max(worst[i / 3], (posed[a] - posed[c]).magnitude / lr);
                    }
            }
            armR.rotation = r0; armL.rotation = l0;
            var keep = new List<int>(t.Length);
            int cut = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2];
                float wa = ArmW(a), wb = ArmW(b), wc = ArmW(c);
                float lo = Mathf.Min(wa, Mathf.Min(wb, wc)), hi = Mathf.Max(wa, Mathf.Max(wb, wc));
                float y = toRoot.MultiplyPoint3x4((rest[a] + rest[b] + rest[c]) / 3f).y;
                bool bridge = hi - lo > 0.3f || (lo > 0.12f && hi < 0.88f);
                if (worst[i / 3] > 1.7f && bridge && y < hipsY + 0.22f) { cut++; continue; }
                keep.Add(a); keep.Add(b); keep.Add(c);
            }
            mesh.triangles = keep.ToArray();
            return cut;
        }
    }
}
