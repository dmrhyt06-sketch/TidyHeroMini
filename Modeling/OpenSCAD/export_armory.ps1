# Exports the armory models (ids arm_* and fx_arm_*) and the room decor (tr_* training, lb_* lab, sign_* room name signs) and separates flush faces between their material parts.
# Parts of one model are separate meshes in Unity, so a plate lying flush on a body would z-fight. Each part is offset
# inward by 0.35 mm per step down $Priority (top part stays exact, at most about 3 mm), which keeps the triangle count
# and can never move geometry toward an item. Run this instead of export.ps1 for these ids.
# Usage: & .\Modeling\OpenSCAD\export_armory.ps1 [-Only @("arm_cart")] [-Parallel 6]
param([string[]]$Only = @(), [int]$Parallel = 6)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Resolve-Path (Join-Path $root "..\..")
$fur = Join-Path $project "Assets\_TidyHero\Models\Furniture"
$tmp = Join-Path $env:TEMP "tidyhero_armory_resolve"
New-Item -ItemType Directory -Force $tmp | Out-Null
$Priority = @("screen", "ledWhite", "ledCyan", "glowGreen", "glow", "heroEmber", "heroTide", "heroGrove", "heroSpark", "paintTeam", "accent", "gold", "red", "hazardYellow", "cream", "leafLight", "plant", "leafDark", "metal", "fabricTeal", "fabric", "lightWood", "paintSteel", "suitDark", "rubber")
$Step = 0.00035

# Assign first: in PowerShell 5.1 ConvertFrom-Json passes a JSON array down a pipe as one object.
$all = [IO.File]::ReadAllText((Join-Path $root "models.json")) | ConvertFrom-Json
$manifest = @($all | ForEach-Object { $_ } | Where-Object { $_.id -match "^(fx_arm|arm|tr|lb|sign|hb|rc)_" })
if ($Only.Count -gt 0) { $manifest = @($manifest | Where-Object { $Only -contains $_.id }) }
if ($manifest.Count -eq 0 -or @($manifest | Where-Object { $_.id -notmatch '^(fx_arm|arm|tr|lb|sign|hb|rc)_' }).Count -gt 0) { throw "Refusing to export: the id list is not armory-only." }

$global:LASTEXITCODE = 0
& (Join-Path $root "export.ps1") -Only @($manifest.id) -Parallel $Parallel *> (Join-Path $tmp "export.log")
if ($LASTEXITCODE -ne 0) { throw "export.ps1 failed, see $tmp\export.log" }

if (-not ("ArmoryInset" -as [type])) {
Add-Type -TypeDefinition @"
using System; using System.IO; using System.Collections.Generic;
public static class ArmoryInset {
    // Moves every face plane inward by eps: each welded vertex is solved against its distinct face normals.
    public static void Apply(string path, double eps) {
        byte[] head; int n; float[] v;
        using (var r = new BinaryReader(File.OpenRead(path))) { head = r.ReadBytes(80); n = (int)r.ReadUInt32(); v = new float[n * 12];
            for (int i = 0; i < n; i++) { for (int k = 0; k < 12; k++) v[i * 12 + k] = r.ReadSingle(); r.ReadUInt16(); } }
        var normals = new Dictionary<long, List<double[]>>(); var keys = new long[n * 3];
        for (int i = 0; i < n; i++) {
            int o = i * 12 + 3; double ax = v[o + 3] - v[o], ay = v[o + 4] - v[o + 1], az = v[o + 5] - v[o + 2], bx = v[o + 6] - v[o], by = v[o + 7] - v[o + 1], bz = v[o + 8] - v[o + 2];
            double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, l = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            for (int c = 0; c < 3; c++) { long key = Key(v[o + c * 3], v[o + c * 3 + 1], v[o + c * 3 + 2]); keys[i * 3 + c] = key; List<double[]> list; if (!normals.TryGetValue(key, out list)) normals[key] = list = new List<double[]>();
                if (l < 1e-12) continue; double[] q = { nx / l, ny / l, nz / l }; bool seen = false; foreach (var e in list) if (e[0] * q[0] + e[1] * q[1] + e[2] * q[2] > 0.999) { seen = true; break; } if (!seen) list.Add(q); }
        }
        var move = new Dictionary<long, double[]>();
        foreach (var kv in normals) { double[] d = { 0, 0, 0 };
            for (int it = 0; it < 24; it++) foreach (var q in kv.Value) { double e = -eps - (d[0] * q[0] + d[1] * q[1] + d[2] * q[2]); d[0] += q[0] * e; d[1] += q[1] * e; d[2] += q[2] * e; }
            double len = Math.Sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]), max = eps * 3; if (len > max) { d[0] *= max / len; d[1] *= max / len; d[2] *= max / len; } move[kv.Key] = d; }
        using (var w = new BinaryWriter(File.Create(path))) { w.Write(head); w.Write((uint)n);
            for (int i = 0; i < n; i++) { for (int k = 0; k < 3; k++) w.Write(v[i * 12 + k]);
                for (int c = 0; c < 3; c++) { var d = move[keys[i * 3 + c]]; for (int k = 0; k < 3; k++) w.Write((float)(v[i * 12 + 3 + c * 3 + k] + d[k])); } w.Write((ushort)0); } }
    }
    static long Key(float x, float y, float z) { long a = (long)Math.Round(x * 20000) + 1048576, b = (long)Math.Round(y * 20000) + 1048576, c = (long)Math.Round(z * 20000) + 1048576; return (a << 42) ^ (b << 21) ^ c; }
}
"@
}
$count = 0
foreach ($m in $manifest) {
    $ordered = @($Priority | Where-Object { $m.parts -contains $_ })
    foreach ($x in $m.parts) { if ($x -ne "glassClear" -and $ordered -notcontains $x) { throw "$($m.id): part $x has no priority" } }
    for ($i = 1; $i -lt $ordered.Count; $i++) { [ArmoryInset]::Apply((Join-Path $fur "$($m.id)__$($ordered[$i]).stl"), $i * $Step); $count++ }
}
Write-Host "Separated $count parts of $($manifest.Count) models."
