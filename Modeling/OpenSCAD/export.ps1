# Exports every model x part (from models.json) to binary STL for Unity.
# Usage:  powershell -ExecutionPolicy Bypass -File Modeling\OpenSCAD\export.ps1 [-Only id1,id2] [-Parallel 6]
# Output: Assets\_TidyHero\Models\Furniture\<id>__<part>.stl
# Part selection uses a temporary wrapper .scad per part (include model; part = "<name>";)
# to avoid PowerShell 5.1 quote-mangling of -D arguments.
# -Set items exports the tidy items instead: items\*.scad + items.json -> Models\Items.
param(
    [string[]]$Only = @(),
    [int]$Parallel = 6,
    [ValidateSet("models", "items")][string]$Set = "models",
    [string]$OpenScad = "C:\Program Files\OpenSCAD (Nightly)\openscad.com"
)
$ErrorActionPreference = "Stop"
$root    = Split-Path -Parent $MyInvocation.MyCommand.Path
$models  = Join-Path $root $Set
$project = Resolve-Path (Join-Path $root "..\..")
$outDir  = Join-Path $project ("Assets\_TidyHero\Models\" + $(if ($Set -eq "items") { "Items" } else { "Furniture" }))
$tmpDir  = Join-Path $env:TEMP "tidyhero_scad_export_$Set"
New-Item -ItemType Directory -Force $outDir, $tmpDir | Out-Null

$manifest = Get-Content (Join-Path $root "$Set.json") -Raw | ConvertFrom-Json
if ($Only.Count -gt 0) { $manifest = @($manifest | Where-Object { $Only -contains $_.id }) }

$jobs = @()
foreach ($m in $manifest) {
    foreach ($p in $m.parts) {
        $scadPath = (Join-Path $models "$($m.id).scad") -replace '\\', '/'
        $wrapper  = Join-Path $tmpDir "$($m.id)__$p.scad"
        $out      = Join-Path $outDir "$($m.id)__$p.stl"
        $summary  = Join-Path $tmpDir "$($m.id)__$p.json"
        $text = "include <$scadPath>`r`npart = `"$p`";`r`n"
        [System.IO.File]::WriteAllText($wrapper, $text, (New-Object System.Text.UTF8Encoding($false)))
        $jobs += [pscustomobject]@{ id = $m.id; part = $p; wrapper = $wrapper; out = $out; summary = $summary }
    }
}

$failed = @()
$running = @()
$queue = [System.Collections.Queue]::new()
$jobs | ForEach-Object { $queue.Enqueue($_) }
function Start-One($j) {
    if (Test-Path $j.out) { Remove-Item $j.out -Force }
    # Run through cmd /c so the whole command line (with quotes) is passed verbatim and
    # openscad's console output is reliably captured to the log file.
    $inner = "`"`"$OpenScad`" --backend Manifold --export-format binstl -o `"$($j.out)`" `"$($j.wrapper)`" > `"$($j.summary).log`" 2>&1`""
    $proc = Start-Process -FilePath cmd.exe -ArgumentList "/c $inner" -WindowStyle Hidden -PassThru
    return [pscustomobject]@{ job = $j; proc = $proc }
}
while ($queue.Count -gt 0 -or $running.Count -gt 0) {
    while ($queue.Count -gt 0 -and $running.Count -lt $Parallel) { $running += Start-One $queue.Dequeue() }
    Start-Sleep -Milliseconds 200
    $still = @()
    foreach ($r in $running) {
        if ($r.proc.HasExited) {
            $j = $r.job
            $r.proc.WaitForExit()
            $log = [string](Get-Content ($j.summary + ".log") -Raw -ErrorAction SilentlyContinue)
            $status = if ($log -match "Status:\s+(\w+)") { $Matches[1] } else { "?" }
            $facets = if ($log -match "Facets:\s+(\d+)") { $Matches[1] } else { "?" }
            if ($facets -eq "?" -and $log -match "Triangles:\s+(\d+)") { $facets = $Matches[1] }
            $is3d = $log -match "Top level object is a 3D object"
            $ok = (Test-Path $j.out) -and $is3d -and ($log -cnotmatch "ERROR:") -and ($status -eq "NoError" -or ($status -eq "?" -and $log -match "PolySet"))
            if ($ok) { Write-Host ("OK    {0,-34} {1,7} tris" -f "$($j.id)__$($j.part)", $facets) }
            else { Write-Host ("FAIL  {0}__{1}`n{2}" -f $j.id, $j.part, $log) -ForegroundColor Red; $failed += "$($j.id)__$($j.part)" }
        } else { $still += $r }
    }
    $running = $still
}
Write-Host ("Exported {0} files, {1} failed. Summaries/logs in {2}" -f ($jobs.Count - $failed.Count), $failed.Count, $tmpDir)

# --- Bounding-box verification from the STL files (OpenSCAD X/Y/Z = Unity x/z/y) ---
Add-Type -TypeDefinition @"
using System; using System.IO;
public static class StlBox {
    public static double[] Read(string path) {
        var b = new double[] { 1e9, 1e9, 1e9, -1e9, -1e9, -1e9, 0 };
        using (var r = new BinaryReader(File.OpenRead(path))) {
            r.ReadBytes(80); uint n = r.ReadUInt32(); b[6] = n;
            for (uint i = 0; i < n; i++) {
                r.ReadBytes(12);
                for (int v = 0; v < 3; v++) for (int k = 0; k < 3; k++) {
                    double x = r.ReadSingle(); if (x < b[k]) b[k] = x; if (x > b[k + 3]) b[k + 3] = x; }
                r.ReadUInt16();
            }
        }
        return b;
    }
}
"@
Write-Host "`nBounding boxes (expected origin bottom-center; ceiling_lamp top-center):"
$bad = 0; $total = 0
foreach ($m in $manifest) {
    $mn = @(1e9, 1e9, 1e9); $mx = @(-1e9, -1e9, -1e9); $tris = 0
    foreach ($p in $m.parts) {
        $sf = Join-Path $outDir "$($m.id)__$p.stl"
        if (-not (Test-Path $sf)) { continue }
        $b = [StlBox]::Read($sf); $tris += [int]$b[6]
        for ($k = 0; $k -lt 3; $k++) { $mn[$k] = [Math]::Min($mn[$k], $b[$k]); $mx[$k] = [Math]::Max($mx[$k], $b[$k + 3]) }
    }
    $total += $tris
    $W = [double]$m.size[0]; $H = [double]$m.size[1]; $D = [double]$m.size[2]
    $z0 = 0.0; $z1 = $H
    if ($m.id -eq "ceiling_lamp") { $z0 = -$H; $z1 = 0.0 }
    if ($m.id -eq "punching_bag") { $z0 = 0.5 }   # bag hangs from the ceiling; lowest point is the bag bottom at Z 0.5
    $exp = @((-$W / 2), (-$D / 2), $z0, ($W / 2), ($D / 2), $z1)
    $got = @($mn[0], $mn[1], $mn[2], $mx[0], $mx[1], $mx[2])
    $dev = 0.0
    for ($k = 0; $k -lt 6; $k++) { $dev = [Math]::Max($dev, [Math]::Abs($exp[$k] - $got[$k])) }
    $flag = if ($dev -le 0.02) { "ok " } else { $bad++; "DEV" }
    Write-Host ("{0} {1,-16} {2:0.000} x {3:0.000} x {4:0.000} (WxHxD)  X[{5:0.000},{6:0.000}] Y[{7:0.000},{8:0.000}] Z[{9:0.000},{10:0.000}]  maxdev {11:0.000}  tris {12}" -f `
        $flag, $m.id, ($mx[0] - $mn[0]), ($mx[2] - $mn[2]), ($mx[1] - $mn[1]), $mn[0], $mx[0], $mn[1], $mx[1], $mn[2], $mx[2], $dev, $tris)
}
Write-Host "Total triangles: $total"
if ($bad -gt 0) { Write-Host "$bad model(s) deviate more than 2 cm from their contract box." -ForegroundColor Yellow }
if ($failed.Count -gt 0) { exit 1 }