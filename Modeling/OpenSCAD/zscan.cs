// Build (no downloads, .NET Framework compiler that ships with Windows):
//   & C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /optimize /out:$env:TEMP\zscan.exe Modeling\OpenSCAD\zscan.cs
// Suits (pieces are exported in assembled coordinates, so pieces are tested against each other too):
//   & $env:TEMP\zscan.exe report.txt "ember=Assets\_TidyHero\Models\Items|suitpart_ember_"   (one group per suit)
// A finding = same-facing surfaces (normals within ~10 deg) of two meshes closer than 0.8 mm (env ZTIGHT, meters) over
// >= 5 mm^2 of VISIBLE area (a sample 1.8 mm out along its normal inside any closed part mesh counts as covered).
// DUPFACE = coincident same-facing triangles inside one mesh. ZDUMP=<pair text> writes the sample points of that pair.
// Z-fight scanner: finds same-facing surfaces of DIFFERENT meshes that lie closer than a tolerance over an area,
// and duplicated faces inside one mesh. Usage:
//   zscan.exe <report.txt> <group>=<dir>|<prefix>[|<prefix2>...] ...
// Every STL in <dir> whose file name starts with one of the prefixes joins the group; mesh label = file name minus ".stl".
// All meshes of a group are tested against each other in their raw STL coordinates (suit pieces are exported assembled).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

class Tri { public double[] a, b, c, n; public double area; public int mesh; }

static class Z
{
    static double Tight = Environment.GetEnvironmentVariable("ZTIGHT") != null ? double.Parse(Environment.GetEnvironmentVariable("ZTIGHT"), System.Globalization.CultureInfo.InvariantCulture) : 0.0008;
    const double Cell = 0.01, Near = 0.0015, Copl = 0.0003, Step = 0.0025;

    static List<Tri> Load(string path, int mesh)
    {
        var list = new List<Tri>();
        using (var r = new BinaryReader(File.OpenRead(path)))
        {
            r.ReadBytes(80); uint n = r.ReadUInt32();
            for (uint i = 0; i < n; i++)
            {
                for (int k = 0; k < 3; k++) r.ReadSingle();
                var v = new double[3][];
                for (int j = 0; j < 3; j++) v[j] = new double[] { r.ReadSingle(), r.ReadSingle(), r.ReadSingle() };
                r.ReadUInt16();
                var e1 = Sub(v[1], v[0]); var e2 = Sub(v[2], v[0]); var cr = Cross(e1, e2); double l = Len(cr);
                if (l < 1e-12) continue;
                list.Add(new Tri { a = v[0], b = v[1], c = v[2], n = new[] { cr[0] / l, cr[1] / l, cr[2] / l }, area = l / 2, mesh = mesh });
            }
        }
        return list;
    }
    static double[] Sub(double[] p, double[] q) { return new[] { p[0] - q[0], p[1] - q[1], p[2] - q[2] }; }
    static double Dot(double[] p, double[] q) { return p[0] * q[0] + p[1] * q[1] + p[2] * q[2]; }
    static double[] Cross(double[] p, double[] q) { return new[] { p[1] * q[2] - p[2] * q[1], p[2] * q[0] - p[0] * q[2], p[0] * q[1] - p[1] * q[0] }; }
    static double Len(double[] p) { return Math.Sqrt(Dot(p, p)); }
    static long Key(long x, long y, long z) { return ((x + 100000) << 40) ^ ((y + 100000) << 20) ^ (z + 100000); }

    // Distance along B's normal if p projects inside B (else -1).
    static double PlaneDist(double[] p, Tri t) { return PlaneDist(p, t, -1e-4); }
    static double PlaneDist(double[] p, Tri t, double e)
    {
        var w = Sub(p, t.a); double d = Dot(w, t.n);
        var q = new[] { p[0] - d * t.n[0], p[1] - d * t.n[1], p[2] - d * t.n[2] };
        var v0 = Sub(t.b, t.a); var v1 = Sub(t.c, t.a); var v2 = Sub(q, t.a);
        double d00 = Dot(v0, v0), d01 = Dot(v0, v1), d11 = Dot(v1, v1), d20 = Dot(v2, v0), d21 = Dot(v2, v1);
        double den = d00 * d11 - d01 * d01; if (Math.Abs(den) < 1e-20) return -1;
        double bv = (d11 * d20 - d01 * d21) / den, bw = (d00 * d21 - d01 * d20) / den, bu = 1 - bv - bw;
        if (bu < e || bv < e || bw < e) return -1;
        return Math.Abs(d);
    }

    class Acc { public double copl, tight, near, min = 1; public double[] lo = {9,9,9}, hi = {-9,-9,-9}; public double[] nsum = new double[3]; }

    static int Main(string[] args)
    {
        var sb = new StringBuilder();
        int grandDefects = 0;
        for (int gi = 1; gi < args.Length; gi++)
        {
            string spec = args[gi]; int eq = spec.IndexOf('=');
            string gname = spec.Substring(0, eq); var parts = spec.Substring(eq + 1).Split('|');
            string dir = parts[0];
            var files = Directory.GetFiles(dir, "*.stl").Where(f => parts.Skip(1).Any(px => Path.GetFileName(f).StartsWith(px))).OrderBy(f => f).ToList();
            var labels = files.Select(f => Path.GetFileNameWithoutExtension(f)).ToList();
            var tris = new List<Tri>();
            for (int i = 0; i < files.Count; i++) tris.AddRange(Load(files[i], i));
            var grid = new Dictionary<long, List<int>>();
            for (int ti = 0; ti < tris.Count; ti++)
            {
                var t = tris[ti]; double[] mn = new double[3], mx = new double[3];
                for (int k = 0; k < 3; k++) { mn[k] = Math.Min(t.a[k], Math.Min(t.b[k], t.c[k])) - Near; mx[k] = Math.Max(t.a[k], Math.Max(t.b[k], t.c[k])) + Near; }
                for (long x = (long)Math.Floor(mn[0] / Cell); x <= (long)Math.Floor(mx[0] / Cell); x++)
                    for (long y = (long)Math.Floor(mn[1] / Cell); y <= (long)Math.Floor(mx[1] / Cell); y++)
                        for (long z = (long)Math.Floor(mn[2] / Cell); z <= (long)Math.Floor(mx[2] / Cell); z++)
                        {
                            long key = Key(x, y, z); List<int> l; if (!grid.TryGetValue(key, out l)) grid[key] = l = new List<int>(); l.Add(ti);
                        }
            }
            var yz = new Dictionary<long, List<int>>();
            for (int ti = 0; ti < tris.Count; ti++)
            {
                var t = tris[ti];
                double y0 = Math.Min(t.a[1], Math.Min(t.b[1], t.c[1])), y1 = Math.Max(t.a[1], Math.Max(t.b[1], t.c[1]));
                double z0 = Math.Min(t.a[2], Math.Min(t.b[2], t.c[2])), z1 = Math.Max(t.a[2], Math.Max(t.b[2], t.c[2]));
                for (long y = (long)Math.Floor(y0 / Cell); y <= (long)Math.Floor(y1 / Cell); y++)
                    for (long z = (long)Math.Floor(z0 / Cell); z <= (long)Math.Floor(z1 / Cell); z++)
                    { long key = Key(0, y, z); List<int> l; if (!yz.TryGetValue(key, out l)) yz[key] = l = new List<int>(); l.Add(ti); }
            }
            Func<double[], bool> covered = (q) => {
                double py = q[1] + 1.37e-7, pz = q[2] - 2.11e-7;
                List<int> l; if (!yz.TryGetValue(Key(0, (long)Math.Floor(py / Cell), (long)Math.Floor(pz / Cell)), out l)) return false;
                var par = new Dictionary<int, int>();
                foreach (int oi in l)
                {
                    var o = tris[oi];
                    // 2D point-in-triangle in yz, then x of the plane at (py, pz)
                    double ay = o.a[1], az = o.a[2], by = o.b[1], bz = o.b[2], cy = o.c[1], cz = o.c[2];
                    double d1 = (by - ay) * (pz - az) - (bz - az) * (py - ay), d2 = (cy - by) * (pz - bz) - (cz - bz) * (py - by), d3 = (ay - cy) * (pz - cz) - (az - cz) * (py - cy);
                    if (!((d1 > 0 && d2 > 0 && d3 > 0) || (d1 < 0 && d2 < 0 && d3 < 0))) continue;
                    if (Math.Abs(o.n[0]) < 1e-12) continue;
                    double x = o.a[0] - (o.n[1] * (py - ay) + o.n[2] * (pz - az)) / o.n[0];
                    if (x <= q[0]) continue;
                    int c; par.TryGetValue(o.mesh, out c); par[o.mesh] = c + 1;
                }
                foreach (var kv in par) if ((kv.Value & 1) == 1) return true;
                return false;
            };
            var acc = new Dictionary<string, Acc>();
            string dumpKey = Environment.GetEnvironmentVariable("ZDUMP"); var dump = new StringBuilder();
            var dup = new Dictionary<int, double>();
            for (int ti = 0; ti < tris.Count; ti++)
            {
                var t = tris[ti];
                double maxEdge = Math.Max(Len(Sub(t.b, t.a)), Math.Max(Len(Sub(t.c, t.b)), Len(Sub(t.a, t.c))));
                int k = Math.Min(160, Math.Max(1, (int)Math.Ceiling(maxEdge / Step)));
                double w = t.area / (k * k);
                // centroids of the k*k sub-triangles
                for (int i = 0; i < k; i++)
                    for (int j = 0; j < k - i; j++)
                        for (int up = 0; up < 2; up++)
                        {
                            double u, v;
                            if (up == 0) { u = (i + 1.0 / 3) / k; v = (j + 1.0 / 3) / k; }
                            else { if (i + j + 1 >= k) continue; u = (i + 2.0 / 3) / k; v = (j + 2.0 / 3) / k; }
                            var p = new double[3];
                            for (int q = 0; q < 3; q++) p[q] = t.a[q] + u * (t.b[q] - t.a[q]) + v * (t.c[q] - t.a[q]);
                            List<int> cand; if (!grid.TryGetValue(Key((long)Math.Floor(p[0] / Cell), (long)Math.Floor(p[1] / Cell), (long)Math.Floor(p[2] / Cell)), out cand)) continue;
                            var best = new Dictionary<int, double>();
                            bool selfDup = false;
                            foreach (int oi in cand)
                            {
                                if (oi == ti) continue; var o = tris[oi];
                                double f = Dot(t.n, o.n);
                                if (o.mesh == t.mesh)
                                {
                                    if (f > 0.95) { double dd = PlaneDist(p, o, 0.02); if (dd >= 0 && dd < 0.00005) selfDup = true; }
                                    continue;
                                }
                                if (f < 0.5) continue;
                                double d = PlaneDist(p, o); if (d < 0 || d > Near) continue;
                                if (f < 0.985) continue;   // crossing surfaces: only exact touches count
                                double cur; if (!best.TryGetValue(o.mesh, out cur) || d < cur) best[o.mesh] = d;
                            }
                            if (selfDup && dumpKey == "DUP") dump.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.000} {1:0.000} {2:0.000} {3:0.00} {4:0.00} {5:0.00} 0 {6:0.00000} {7}", p[0], p[1], p[2], t.n[0], t.n[1], t.n[2], w * 1e4, labels[t.mesh]));
                            if (selfDup) { double c0; dup.TryGetValue(t.mesh, out c0); dup[t.mesh] = c0 + w; }
                            if (best.Count > 0 && covered(new[] { p[0] + t.n[0] * 0.0018, p[1] + t.n[1] * 0.0018, p[2] + t.n[2] * 0.0018 })) continue;
                            foreach (var kv in best)
                            {
                                string key = labels[t.mesh] + "  ON  " + labels[kv.Key];
                                Acc a; if (!acc.TryGetValue(key, out a)) acc[key] = a = new Acc();
                                if (!string.IsNullOrEmpty(dumpKey) && key.Contains(dumpKey) && kv.Value < Tight) dump.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.000} {1:0.000} {2:0.000} {3:0.00} {4:0.00} {5:0.00} {6:0.000} {7:0.00000}", p[0], p[1], p[2], t.n[0], t.n[1], t.n[2], kv.Value * 1000, w * 1e4));
                                a.near += w; if (kv.Value < Tight) { a.tight += w; for (int q = 0; q < 3; q++) { a.lo[q] = Math.Min(a.lo[q], p[q]); a.hi[q] = Math.Max(a.hi[q], p[q]); a.nsum[q] += t.n[q] * w; } } if (kv.Value < Copl) a.copl += w; a.min = Math.Min(a.min, kv.Value);
                            }
                        }
            }
            if (dump.Length > 0) File.WriteAllText(args[0] + "." + gname + ".dump.txt", dump.ToString());
            int defects = 0;
            sb.AppendLine("=== " + gname + "  (" + files.Count + " meshes, " + tris.Count + " tris)");
            foreach (var kv in acc.OrderByDescending(x => x.Value.tight))
            {
                bool def = kv.Value.tight * 1e4 >= 0.05;   // >= 5 mm^2 closer than 0.8 mm
                if (def) defects++;
                if (kv.Value.near * 1e4 < 0.05) continue;
                sb.AppendLine(string.Format("  {0} {1,-70} <0.3mm {2,8:0.00} cm2  <0.8mm {3,8:0.00} cm2  <1.5mm {4,8:0.00} cm2  min {5:0.000} mm  box [{6:0.000},{7:0.000},{8:0.000}]..[{9:0.000},{10:0.000},{11:0.000}] n({12:0.0},{13:0.0},{14:0.0})",
                    def ? "DEFECT" : "near  ", kv.Key, kv.Value.copl * 1e4, kv.Value.tight * 1e4, kv.Value.near * 1e4, kv.Value.min * 1000, kv.Value.lo[0], kv.Value.lo[1], kv.Value.lo[2], kv.Value.hi[0], kv.Value.hi[1], kv.Value.hi[2], kv.Value.nsum[0] / Math.Max(kv.Value.tight, 1e-12), kv.Value.nsum[1] / Math.Max(kv.Value.tight, 1e-12), kv.Value.nsum[2] / Math.Max(kv.Value.tight, 1e-12)));
            }
            foreach (var kv in dup) if (kv.Value * 1e4 >= 0.05) { defects++; sb.AppendLine(string.Format("  DUPFACE {0,-60} {1:0.00} cm2", labels[kv.Key], kv.Value * 1e4)); }
            sb.AppendLine("  -> defects: " + defects);
            grandDefects += defects;
            Console.WriteLine(gname + ": " + defects);
        }
        sb.AppendLine("TOTAL DEFECTS: " + grandDefects);
        File.WriteAllText(args[0], sb.ToString());
        Console.WriteLine("TOTAL " + grandDefects);
        return 0;
    }
}
