# Exports catalog item families (catalog\families\<family>.scad + .json) to binary STL for Unity,
# one file per geometry variant and part:  Assets\_TidyHero\Models\Catalog\<family>_<v>__<part>.stl
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File Modeling\OpenSCAD\catalog\export_catalog.ps1                 # all families (incremental)
#   ... -Family mug -Family book -Force                                                                    # some families, re-export
#   ... -Family mug -Preview                                                                               # PNG contact sheet only -> catalog\previews\mug.png
param(
    [string[]]$Family = @(),
    [int]$Parallel = 8,
    [switch]$Preview,
    [switch]$Force,
    [int]$TriBudget = 1500,
    [string]$OpenScad = "C:\Program Files\OpenSCAD (Nightly)\openscad.com"
)
$ErrorActionPreference = "Stop"
$root     = Split-Path -Parent $MyInvocation.MyCommand.Path
$famDir   = Join-Path $root "families"
$libFile  = Join-Path $root "..\lib\rounded.scad"
$project  = Resolve-Path (Join-Path $root "..\..\..")
$outDir   = Join-Path $project "Assets\_TidyHero\Models\Catalog"
$prevDir  = Join-Path $root "previews"
$tmpDir   = Join-Path $env:TEMP "tidyhero_catalog_export"
New-Item -ItemType Directory -Force $outDir, $tmpDir, $prevDir | Out-Null
# PowerShell 5.1 passes "-Family a,b" as one string: split it.
$Family = @($Family | ForEach-Object { $_ -split "," } | Where-Object { $_ })

$families = Get-ChildItem $famDir -Filter *.json | ForEach-Object {
    $j = [System.IO.File]::ReadAllText($_.FullName, [System.Text.Encoding]::UTF8) | ConvertFrom-Json
    if ($Family.Count -eq 0 -or $Family -contains $j.family) { $j }
}
if (-not $families) { Write-Host "No families matched." -ForegroundColor Yellow; exit 1 }
$libTime = (Get-Item $libFile).LastWriteTimeUtc

$jobs = @()
foreach ($f in $families) {
    $scad = Join-Path $famDir "$($f.family).scad"
    if (-not (Test-Path $scad)) { Write-Host "MISSING $scad" -ForegroundColor Red; continue }
    $scadFwd = $scad -replace '\\', '/'
    $srcTime = (Get-Item $scad).LastWriteTimeUtc
    if ($libTime -gt $srcTime) { $srcTime = $libTime }
    foreach ($var in $f.variants) {
        $vid = "$($f.family)_$($var.v)"
        if ($Preview) {
            $wrapper = Join-Path $tmpDir "$vid.preview.scad"
            $text = "include <$scadFwd>`r`nv = $($var.v);`r`npart = `"all`";`r`n"
            [System.IO.File]::WriteAllText($wrapper, $text, (New-Object System.Text.UTF8Encoding($false)))
            $jobs += [pscustomobject]@{ id = $vid; part = "all"; wrapper = $wrapper; out = (Join-Path $tmpDir "$vid.png"); log = (Join-Path $tmpDir "$vid.png.log"); png = $true; name = $var.name }
            continue
        }
        foreach ($p in $var.parts) {
            $out = Join-Path $outDir "$($vid)__$p.stl"
            if (-not $Force -and (Test-Path $out) -and (Get-Item $out).LastWriteTimeUtc -gt $srcTime) { continue }
            $wrapper = Join-Path $tmpDir "$($vid)__$p.scad"
            $text = "include <$scadFwd>`r`nv = $($var.v);`r`npart = `"$p`";`r`n"
            [System.IO.File]::WriteAllText($wrapper, $text, (New-Object System.Text.UTF8Encoding($false)))
            $jobs += [pscustomobject]@{ id = $vid; part = $p; wrapper = $wrapper; out = $out; log = (Join-Path $tmpDir "$($vid)__$p.log"); png = $false }
        }
    }
}

function Start-One($j) {
    if (Test-Path $j.out) { Remove-Item $j.out -Force }
    if ($j.png) {
        $args2 = "-o `"$($j.out)`" --imgsize=360,360 --viewall --autocenter --colorscheme=Tomorrow --projection=p `"$($j.wrapper)`""
    } else {
        $args2 = "--backend Manifold --export-format binstl -o `"$($j.out)`" `"$($j.wrapper)`""
    }
    $inner = "`"`"$OpenScad`" $args2 > `"$($j.log)`" 2>&1`""
    $proc = Start-Process -FilePath cmd.exe -ArgumentList "/c $inner" -WindowStyle Hidden -PassThru
    return [pscustomobject]@{ job = $j; proc = $proc }
}

$failed = @(); $running = @()
$queue = [System.Collections.Queue]::new(); $jobs | ForEach-Object { $queue.Enqueue($_) }
Write-Host "Jobs: $($jobs.Count)"
while ($queue.Count -gt 0 -or $running.Count -gt 0) {
    while ($queue.Count -gt 0 -and $running.Count -lt $Parallel) { $running += Start-One $queue.Dequeue() }
    Start-Sleep -Milliseconds 150
    $still = @()
    foreach ($r in $running) {
        if (-not $r.proc.HasExited) { $still += $r; continue }
        $j = $r.job; $r.proc.WaitForExit()
        $log = [string](Get-Content $j.log -Raw -ErrorAction SilentlyContinue)
        $ok = (Test-Path $j.out) -and ($log -cnotmatch "ERROR:")
        if (-not $j.png) { $ok = $ok -and ($log -match "Top level object is a 3D object") }
        if (-not $ok) { Write-Host ("FAIL  {0}__{1}`n{2}" -f $j.id, $j.part, $log) -ForegroundColor Red; $failed += "$($j.id)__$($j.part)" }
        elseif ($log -match "WARNING:") { Write-Host ("WARN  {0}__{1}: {2}" -f $j.id, $j.part, (($log -split "`n") | Where-Object { $_ -match "WARNING" } | Select-Object -First 2) -join " | ") -ForegroundColor Yellow }
    }
    $running = $still
}

if ($Preview) {
    Add-Type -AssemblyName System.Drawing
    foreach ($f in $families) {
        $vs = @($f.variants); $cols = [Math]::Min(4, $vs.Count); $rows = [Math]::Ceiling($vs.Count / $cols)
        $bmp = New-Object System.Drawing.Bitmap ($cols * 360), ($rows * 390)
        $g = [System.Drawing.Graphics]::FromImage($bmp); $g.Clear([System.Drawing.Color]::White)
        $font = New-Object System.Drawing.Font "Segoe UI", 11
        for ($i = 0; $i -lt $vs.Count; $i++) {
            $png = Join-Path $tmpDir "$($f.family)_$($vs[$i].v).png"
            $x = ($i % $cols) * 360; $y = [Math]::Floor($i / $cols) * 390
            if (Test-Path $png) { $img = [System.Drawing.Image]::FromFile($png); $g.DrawImage($img, $x, $y + 30, 360, 360); $img.Dispose() }
            $g.DrawString("v$($vs[$i].v)  $($vs[$i].name)", $font, [System.Drawing.Brushes]::Black, $x + 6, $y + 6)
        }
        $out = Join-Path $prevDir "$($f.family).png"; $bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose()
        Write-Host "Preview: $out"
    }
    if ($failed.Count -gt 0) { exit 1 } else { exit 0 }
}

# --- Per-variant report from the STL files (OpenSCAD X/Y/Z = Unity x/z/y) ---
Add-Type -TypeDefinition @"
using System; using System.IO;
public static class CatStl {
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
"@ -ErrorAction SilentlyContinue
$warn = 0; $total = 0
foreach ($f in $families) {
    foreach ($var in $f.variants) {
        $vid = "$($f.family)_$($var.v)"
        $mn = @(1e9, 1e9, 1e9); $mx = @(-1e9, -1e9, -1e9); $tris = 0
        foreach ($p in $var.parts) {
            $sf = Join-Path $outDir "$($vid)__$p.stl"; if (-not (Test-Path $sf)) { continue }
            $b = [CatStl]::Read($sf); $tris += [int]$b[6]
            for ($k = 0; $k -lt 3; $k++) { $mn[$k] = [Math]::Min($mn[$k], $b[$k]); $mx[$k] = [Math]::Max($mx[$k], $b[$k + 3]) }
        }
        $total += $tris
        $issues = @()
        if ($tris -gt $TriBudget) { $issues += "tris>$TriBudget" }
        if ($mn[2] -lt -0.005) { $issues += "below z=0" }
        if ([Math]::Abs($mn[2]) -gt 0.01 -and $mn[2] -gt 0) { $issues += "floating (z min $([Math]::Round($mn[2],3)))" }
        $cx = ($mn[0] + $mx[0]) / 2; $cy = ($mn[1] + $mx[1]) / 2
        if ([Math]::Abs($cx) -gt 0.25 * ($mx[0] - $mn[0]) + 0.01 -or [Math]::Abs($cy) -gt 0.25 * ($mx[1] - $mn[1]) + 0.01) { $issues += "off-center" }
        if ($issues.Count -gt 0) { $warn++ }
        $flag = if ($issues.Count -gt 0) { "CHK" } else { "ok " }
        Write-Host ("{0} {1,-22} {2:0.000} x {3:0.000} x {4:0.000} (WxHxD) tris {5,5} {6,-20} {7}" -f $flag, $vid, ($mx[0] - $mn[0]), ($mx[2] - $mn[2]), ($mx[1] - $mn[1]), $tris, $var.name, ($issues -join ", "))
    }
}
Write-Host "Total triangles: $total  |  variants needing a look: $warn  |  failed parts: $($failed.Count)"
if ($failed.Count -gt 0) { exit 1 }
