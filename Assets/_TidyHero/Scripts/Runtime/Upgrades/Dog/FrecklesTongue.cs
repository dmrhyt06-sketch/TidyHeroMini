using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Upgrades.Dog
{
    /// <summary>
    /// Freckles' tongue: one small soft mesh on the lower jaw, bent along a curve every frame it can be seen (no rigid pieces
    /// poking through). It lies in the jaw's bowl; when he pants it slides out over the lower lip and hangs in front of the
    /// chin with a bounce; when he licks it curls up past the nose. Rounded tip, centre groove in a second pink.
    /// Space: the "Tongue" part (its root, inside the jaw; +Z forward along the jaw, +Y up). Arrays allocated once.
    /// </summary>
    public sealed class FrecklesTongue
    {
        const int Rings = 20, Around = 14, Count = (Rings + 1) * Around + 2;
        /// <summary>Along the jaw from the root: where the lower lip is crossed. Lengths at rest, hanging and licking.</summary>
        const float LipAt = 0.112f, RestLength = 0.092f, OutLength = 0.166f, LickLength = 0.236f;
        const float HalfWidth = 0.0310f, HalfThick = 0.0070f;

        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly Vector3[] verts = new Vector3[Count], normals = new Vector3[Count], spine = new Vector3[Rings + 1];
        readonly Quaternion[] frames = new Quaternion[Rings + 1];
        float ext, lick, hang = 70f, hangVel, side, sideVel, time;

        public bool Visible { get; private set; }
        /// <summary>Tests: how far out (0..1), and the drawn points in the jaw part's space.</summary>
        public float Out => ext;
        public int DebugCount => Count;
        public Vector3 DebugPoint(int i) => verts[i];
        public int Triangles { get; }

        public FrecklesTongue(Transform part, FrecklesModelData data)
        {
            mesh = new Mesh { name = "FrecklesTongue" };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.normals = normals;
            var light = new System.Collections.Generic.List<int>();
            var dark = new System.Collections.Generic.List<int>();
            for (int r = 0; r < Rings; r++)
            for (int a = 0; a < Around; a++)
            {
                int b = (a + 1) % Around, i = r * Around + a, j = r * Around + b, k = i + Around, l = j + Around;
                // The groove: the narrow strip on the top middle (between the last and the first point of a ring).
                bool groove = a == Around - 1 && r >= 2 && r < Rings - 4;
                var t = groove ? dark : light;
                t.Add(i); t.Add(k); t.Add(l); t.Add(i); t.Add(l); t.Add(j);
            }
            int root = (Rings + 1) * Around, tip = root + 1;
            for (int a = 0; a < Around; a++)
            {
                int b = (a + 1) % Around;
                light.Add(root); light.Add(a); light.Add(b);
                light.Add(tip); light.Add(Rings * Around + b); light.Add(Rings * Around + a);
            }
            mesh.subMeshCount = 2;
            mesh.SetTriangles(light, 0, false);
            mesh.SetTriangles(dark, 1, false);
            mesh.bounds = new Bounds(new Vector3(0f, 0f, 0.07f), Vector3.one * 0.4f);
            Triangles = (light.Count + dark.Count) / 3;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[]
            {
                data.materials[FrecklesModelData.Tongue],
                data.materials[data.materials.Length > FrecklesModelData.TongueDark ? FrecklesModelData.TongueDark : FrecklesModelData.Tongue],
            };
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.enabled = false;
        }

        public void Destroy()
        {
            if (mesh) Object.Destroy(mesh);
        }

        /// <param name="open">How far the mouth is open (degrees).</param>
        /// <param name="outWant">0 = lying in the mouth, 1 = hanging out.</param>
        /// <param name="lickWant">0..1 lick up over the nose.</param>
        /// <param name="hide">Something is between the jaws.</param>
        public void Tick(float dt, float open, float outWant, float lickWant, float panting, float fly, float yawRate, bool hide)
        {
            time += dt;
            // Only as far out as the mouth lets it: a closing mouth always draws it in first.
            float room = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 11f, open));
            ext = Mathf.Min(Mathf.Lerp(ext, hide ? 0f : outWant * room, 1f - Mathf.Exp(-9f * dt)), room);
            lick = Mathf.Min(Mathf.Lerp(lick, hide ? 0f : lickWant * room, 1f - Mathf.Exp(-16f * dt)), room);
            bool show = !hide && open > 4f;
            if (show != Visible)
            {
                Visible = show;
                renderer.enabled = show;
            }
            if (!show) return;

            // The hanging part bounces with the panting and trails in a turn; in flight the air lifts it.
            float target = Mathf.Lerp(74f, 46f, fly) + Mathf.Sin(time * 11f) * 9f * panting + Mathf.Sin(time * 15f) * 7f * fly;
            float sideTarget = Mathf.Clamp(-yawRate * 0.12f, -22f, 22f) + Mathf.Sin(time * 3.1f) * (4f + 9f * fly);
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.01f), 1, 8);
            float h = Mathf.Min(dt, 0.08f) / steps;
            for (int i = 0; i < steps; i++)
            {
                hangVel += ((target - hang) * 190f - hangVel * 15f) * h;
                hang = Mathf.Clamp(hang + hangVel * h, 20f, 82f);
                sideVel += ((sideTarget - side) * 120f - sideVel * 12f) * h;
                side = Mathf.Clamp(side + sideVel * h, -34f, 34f);
            }
            Bend();
        }

        void Bend()
        {
            float length = Mathf.Lerp(Mathf.Lerp(RestLength, OutLength, ext), LickLength, lick);
            float lip = Mathf.Lerp(LipAt, LipAt + 0.030f, lick); // a lick goes further forward before it curls up
            float bend = Mathf.Lerp(hang, -93f, lick), curve = Mathf.Lerp(0.032f, 0.060f, lick);
            float beyond = Mathf.Max(ext, lick);
            float du = length / Rings;
            Vector3 p = Vector3.zero;
            for (int r = 0; r <= Rings; r++)
            {
                float u = r * du;
                float over = Mathf.SmoothStep(0f, 1f, (u - lip + curve * 0.35f) / curve);
                float along = r / (float)Rings;
                // Lying in the mouth: a slight arch, tip a little up (cupped).
                float pitch = Mathf.Lerp(-3f, bend, over) - 10f * (1f - beyond) * Mathf.SmoothStep(0.5f, 1f, along);
                float yaw = side * over * (1f - 0.7f * lick);
                Quaternion f = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, 0f);
                spine[r] = p;
                frames[r] = f;
                p += f * new Vector3(0f, 0f, du);
            }
            for (int r = 0; r <= Rings; r++)
            {
                float s = r / (float)Rings;
                float round = s > 0.74f ? Mathf.Sqrt(Mathf.Max(0f, 1f - (s - 0.74f) * (s - 0.74f) / (0.26f * 0.26f))) : 1f;
                float w = Mathf.Max(0.0015f, HalfWidth * Mathf.Lerp(0.82f, 1f, Mathf.SmoothStep(0f, 1f, s / 0.6f)) * round);
                float t = Mathf.Max(0.0010f, HalfThick * Mathf.Lerp(1.1f, 0.72f, s) * Mathf.Lerp(0.35f, 1f, round));
                for (int a = 0; a < Around; a++)
                {
                    // Clockwise from the top middle; the first and last points are pulled close to it: they bound the groove.
                    float ang = a == 0 ? 0.17f : a == Around - 1 ? Mathf.PI * 2f - 0.17f : (a + 0.5f) / Around * Mathf.PI * 2f;
                    float sx = Mathf.Sin(ang), sy = Mathf.Cos(ang);
                    float y = sy * t;
                    if (sy > 0f) y -= 0.0030f * Mathf.Exp(-(sx * sx) / 0.05f) * round * Mathf.Min(1f, s * 4f); // groove
                    int i = r * Around + a;
                    verts[i] = spine[r] + frames[r] * new Vector3(sx * w, y, 0f);
                    normals[i] = frames[r] * new Vector3(sx / w, sy / t, 0f).normalized;
                }
            }
            int root = (Rings + 1) * Around;
            verts[root] = spine[0];
            normals[root] = frames[0] * Vector3.back;
            verts[root + 1] = spine[Rings] + frames[Rings] * new Vector3(0f, 0f, 0.0006f);
            normals[root + 1] = frames[Rings] * Vector3.forward;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
        }
    }
}
