using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Minimal binary glTF (.glb) reader for the Tripo figure builder (Unity has no glTF importer in this project): one skinned
    /// mesh with POSITION / NORMAL / TEXCOORD_0 / JOINTS_0 / WEIGHTS_0, the node hierarchy, the skin and the base colour image.
    /// Builds a temporary GameObject hierarchy with a SkinnedMeshRenderer, converted to Unity's left-handed space (x mirrored,
    /// triangle winding flipped, v flipped), so <see cref="TripoFigureBuilder"/> bakes it like an imported FBX.
    /// </summary>
    public static class GlbReader
    {
        public sealed class Result
        {
            public GameObject root;
            public Texture2D baseColor;   // decoded, readable (caller destroys)
        }

        public static Result Load(byte[] glb)
        {
            if (glb.Length < 20 || BitConverter.ToUInt32(glb, 0) != 0x46546C67) throw new Exception("not a glb");
            int jsonLen = BitConverter.ToInt32(glb, 12);
            var json = (Dictionary<string, object>)new Json(Encoding.UTF8.GetString(glb, 20, jsonLen)).Parse();
            int binAt = 20 + jsonLen + 8;
            int binLen = BitConverter.ToInt32(glb, 20 + jsonLen);
            var bin = new byte[binLen];
            Buffer.BlockCopy(glb, binAt, bin, 0, binLen);

            var views = L(json, "bufferViews");
            var accessors = L(json, "accessors");
            var nodes = L(json, "nodes");

            // ---- nodes ----
            var go = new GameObject("TripoGlb");
            var ts = new Transform[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = (Dictionary<string, object>)nodes[i];
                ts[i] = new GameObject(n.TryGetValue("name", out object nm) ? (string)nm : "node" + i).transform;
            }
            var hasParent = new bool[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = (Dictionary<string, object>)nodes[i];
                if (!n.TryGetValue("children", out object ch)) continue;
                foreach (object c in (List<object>)ch) { int ci = I(c); ts[ci].SetParent(ts[i], false); hasParent[ci] = true; }
            }
            for (int i = 0; i < nodes.Count; i++)
            {
                if (!hasParent[i]) ts[i].SetParent(go.transform, false);
                var n = (Dictionary<string, object>)nodes[i];
                Vector3 p = n.TryGetValue("translation", out object t) ? V3(t) : Vector3.zero;
                Quaternion q = Quaternion.identity;
                if (n.TryGetValue("rotation", out object r)) { var rl = (List<object>)r; q = new Quaternion(F(rl[0]), F(rl[1]), F(rl[2]), F(rl[3])); }
                Vector3 s = n.TryGetValue("scale", out object sc) ? V3(sc) : Vector3.one;
                if (n.ContainsKey("matrix")) throw new Exception("glb node matrices are not supported");
                ts[i].localPosition = new Vector3(-p.x, p.y, p.z);
                ts[i].localRotation = new Quaternion(q.x, -q.y, -q.z, q.w);
                ts[i].localScale = s;
            }

            // ---- the skinned mesh ----
            int meshNode = -1;
            for (int i = 0; i < nodes.Count; i++) if (((Dictionary<string, object>)nodes[i]).ContainsKey("mesh")) { meshNode = i; break; }
            if (meshNode < 0) throw new Exception("glb has no mesh node");
            var mn = (Dictionary<string, object>)nodes[meshNode];
            var meshJ = (Dictionary<string, object>)L(json, "meshes")[I(mn["mesh"])];
            var prim = (Dictionary<string, object>)((List<object>)meshJ["primitives"])[0];
            var attr = (Dictionary<string, object>)prim["attributes"];

            float[] pos = Floats(I(attr["POSITION"]));
            float[] nor = attr.ContainsKey("NORMAL") ? Floats(I(attr["NORMAL"])) : null;
            float[] uv = attr.ContainsKey("TEXCOORD_0") ? Floats(I(attr["TEXCOORD_0"])) : null;
            int[] joints = Ints(I(attr["JOINTS_0"]));
            float[] weights = Floats(I(attr["WEIGHTS_0"]));
            int[] idx = Ints(I(prim["indices"]));
            int nv = pos.Length / 3;

            var verts = new Vector3[nv];
            var norms = new Vector3[nv];
            var uvs = new Vector2[nv];
            var bw = new BoneWeight[nv];
            for (int v = 0; v < nv; v++)
            {
                verts[v] = new Vector3(-pos[v * 3], pos[v * 3 + 1], pos[v * 3 + 2]);
                if (nor != null) norms[v] = new Vector3(-nor[v * 3], nor[v * 3 + 1], nor[v * 3 + 2]);
                if (uv != null) uvs[v] = new Vector2(uv[v * 2], 1f - uv[v * 2 + 1]);
                // 4 influences, sorted descending, normalised
                var ji = new int[4]; var wi = new float[4];
                for (int k = 0; k < 4; k++) { ji[k] = joints[v * 4 + k]; wi[k] = weights[v * 4 + k]; }
                for (int a = 0; a < 4; a++) for (int c = a + 1; c < 4; c++) if (wi[c] > wi[a]) { (wi[a], wi[c]) = (wi[c], wi[a]); (ji[a], ji[c]) = (ji[c], ji[a]); }
                float sum = wi[0] + wi[1] + wi[2] + wi[3];
                if (sum > 1e-6f) for (int k = 0; k < 4; k++) wi[k] /= sum;
                bw[v] = new BoneWeight { boneIndex0 = ji[0], weight0 = wi[0], boneIndex1 = ji[1], weight1 = wi[1], boneIndex2 = ji[2], weight2 = wi[2], boneIndex3 = ji[3], weight3 = wi[3] };
            }
            for (int t = 0; t < idx.Length; t += 3) (idx[t + 1], idx[t + 2]) = (idx[t + 2], idx[t + 1]);

            var mesh = new Mesh { name = "TripoGlbMesh", indexFormat = nv > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = verts;
            if (nor != null) mesh.normals = norms;
            if (uv != null) mesh.uv = uvs;
            mesh.boneWeights = bw;
            mesh.triangles = idx;
            if (nor == null) mesh.RecalculateNormals();

            var skin = (Dictionary<string, object>)L(json, "skins")[I(mn["skin"])];
            var jl = (List<object>)skin["joints"];
            var bones = new Transform[jl.Count];
            for (int j = 0; j < jl.Count; j++) bones[j] = ts[I(jl[j])];
            float[] ibm = Floats(I(skin["inverseBindMatrices"]));
            var bind = new Matrix4x4[jl.Count];
            for (int j = 0; j < jl.Count; j++)
            {
                var m = new Matrix4x4();
                for (int c = 0; c < 4; c++) for (int r = 0; r < 4; r++) m[r, c] = ibm[j * 16 + c * 4 + r];
                // mirror x on both sides: S M S
                for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) if ((r == 0) != (c == 0)) m[r, c] = -m[r, c];
                bind[j] = m;
            }
            mesh.bindposes = bind;
            mesh.RecalculateBounds();

            var smr = ts[meshNode].gameObject.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            Transform rootBone = null;
            foreach (Transform b in bones) { bool parentIsJoint = false; foreach (Transform o in bones) if (b.parent == o) parentIsJoint = true; if (!parentIsJoint) { rootBone = b; break; } }
            smr.rootBone = rootBone;

            // ---- base colour image ----
            Texture2D tex = null;
            var mats = L(json, "materials");
            if (prim.ContainsKey("material") && mats != null)
            {
                var mat = (Dictionary<string, object>)mats[I(prim["material"])];
                if (mat.TryGetValue("pbrMetallicRoughness", out object pbr) && ((Dictionary<string, object>)pbr).TryGetValue("baseColorTexture", out object bct))
                {
                    var texJ = (Dictionary<string, object>)L(json, "textures")[I(((Dictionary<string, object>)bct)["index"])];
                    var img = (Dictionary<string, object>)L(json, "images")[I(texJ["source"])];
                    var bv = (Dictionary<string, object>)views[I(img["bufferView"])];
                    int off = bv.TryGetValue("byteOffset", out object o) ? I(o) : 0, len = I(bv["byteLength"]);
                    var bytes = new byte[len];
                    Buffer.BlockCopy(bin, off, bytes, 0, len);
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    tex.LoadImage(bytes, false);
                }
            }
            return new Result { root = go, baseColor = tex };

            // ---- accessors ----
            int Comps(string type) => type switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, "MAT4" => 16, _ => throw new Exception("accessor type " + type) };
            void Layout(int a, out int count, out int comps, out int ct, out int start, out int stride, out bool norm)
            {
                var acc = (Dictionary<string, object>)accessors[a];
                count = I(acc["count"]);
                comps = Comps((string)acc["type"]);
                ct = I(acc["componentType"]);
                norm = acc.TryGetValue("normalized", out object nz) && (bool)nz;
                var bv = (Dictionary<string, object>)views[I(acc["bufferView"])];
                start = (bv.TryGetValue("byteOffset", out object bo) ? I(bo) : 0) + (acc.TryGetValue("byteOffset", out object ao) ? I(ao) : 0);
                int size = ct switch { 5126 or 5125 => 4, 5123 or 5122 => 2, _ => 1 };
                stride = bv.TryGetValue("byteStride", out object st) ? I(st) : size * comps;
            }
            float Comp(int at, int ct, bool norm) => ct switch
            {
                5126 => BitConverter.ToSingle(bin, at),
                5125 => BitConverter.ToUInt32(bin, at),
                5123 => norm ? BitConverter.ToUInt16(bin, at) / 65535f : BitConverter.ToUInt16(bin, at),
                5122 => norm ? Mathf.Max(BitConverter.ToInt16(bin, at) / 32767f, -1f) : BitConverter.ToInt16(bin, at),
                5121 => norm ? bin[at] / 255f : bin[at],
                _ => norm ? Mathf.Max((sbyte)bin[at] / 127f, -1f) : (sbyte)bin[at],
            };
            float[] Floats(int a)
            {
                Layout(a, out int count, out int comps, out int ct, out int start, out int stride, out bool norm);
                int size = ct switch { 5126 or 5125 => 4, 5123 or 5122 => 2, _ => 1 };
                var f = new float[count * comps];
                for (int e = 0; e < count; e++) for (int c = 0; c < comps; c++) f[e * comps + c] = Comp(start + e * stride + c * size, ct, norm);
                return f;
            }
            int[] Ints(int a)
            {
                Layout(a, out int count, out int comps, out int ct, out int start, out int stride, out _);
                int size = ct switch { 5126 or 5125 => 4, 5123 or 5122 => 2, _ => 1 };
                var r = new int[count * comps];
                for (int e = 0; e < count; e++) for (int c = 0; c < comps; c++)
                {
                    int at = start + e * stride + c * size;
                    r[e * comps + c] = ct switch { 5125 => (int)BitConverter.ToUInt32(bin, at), 5123 => BitConverter.ToUInt16(bin, at), _ => bin[at] };
                }
                return r;
            }
        }

        static List<object> L(Dictionary<string, object> j, string key) => j.TryGetValue(key, out object v) ? (List<object>)v : null;
        static int I(object o) => (int)Convert.ToDouble(o, CultureInfo.InvariantCulture);
        static float F(object o) => (float)Convert.ToDouble(o, CultureInfo.InvariantCulture);
        static Vector3 V3(object o) { var l = (List<object>)o; return new Vector3(F(l[0]), F(l[1]), F(l[2])); }

        /// <summary>Tiny JSON parser: objects -> Dictionary, arrays -> List, numbers -> double, strings, bools, null.</summary>
        sealed class Json
        {
            readonly string s;
            int i;
            public Json(string text) { s = text; }

            public object Parse() { Ws(); object v = Value(); return v; }

            void Ws() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

            object Value()
            {
                Ws();
                char c = s[i];
                if (c == '{')
                {
                    i++;
                    var d = new Dictionary<string, object>();
                    Ws();
                    if (s[i] == '}') { i++; return d; }
                    while (true)
                    {
                        Ws(); string k = Str(); Ws(); i++; // ':'
                        d[k] = Value(); Ws();
                        if (s[i] == ',') { i++; continue; }
                        i++; return d;                    // '}'
                    }
                }
                if (c == '[')
                {
                    i++;
                    var l = new List<object>();
                    Ws();
                    if (s[i] == ']') { i++; return l; }
                    while (true)
                    {
                        l.Add(Value()); Ws();
                        if (s[i] == ',') { i++; continue; }
                        i++; return l;                    // ']'
                    }
                }
                if (c == '"') return Str();
                if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
                if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
                if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
                int st = i;
                while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
            }

            string Str()
            {
                i++; // opening quote
                var sb = new StringBuilder();
                while (s[i] != '"')
                {
                    if (s[i] == '\\')
                    {
                        i++;
                        char e = s[i];
                        if (e == 'u') { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
                        else sb.Append(e switch { 'n' => '\n', 't' => '\t', 'r' => '\r', 'b' => '\b', 'f' => '\f', _ => e });
                    }
                    else sb.Append(s[i]);
                    i++;
                }
                i++;
                return sb.ToString();
            }
        }
    }
}
