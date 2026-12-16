# Room decor (tr_* training, lb_* laboratory, sign_* room name signs, hb_* the hall's juice bar): writes one wrapper .scad per model of tr_kit / lb_kit (every module whose
# name is a model), finds each model's material parts and size by running OpenSCAD once, and updates models.json.
# Then export with: & .\Modeling\OpenSCAD\export_armory.ps1 -Only @("tr_ring", ...)   (insets flush part faces)
# Usage: & .\Modeling\OpenSCAD\gen_rooms.ps1 [-Only @("tr_ring")]
param([string[]]$Only = @(), [string]$OpenScad = "C:\Program Files\OpenSCAD (Nightly)\openscad.com")
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$models = Join-Path $root "models"
$tmp = Join-Path $env:TEMP "tidyhero_rooms"
New-Item -ItemType Directory -Force $tmp | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)
$skip = @("tr_banner", "hb_banner", "hb_monument")
$ids = @()
foreach ($kit in "tr_kit", "lb_kit", "sign_kit", "hb_kit", "rc_kit") {
    $prefix = $kit.Substring(0, 3)
    foreach ($m in [regex]::Matches([IO.File]::ReadAllText("$models\$kit.scad"), "(?m)^module ($prefix\w+)\(")) {
        $id = $m.Groups[1].Value
        if ($skip -contains $id) { continue }
        [IO.File]::WriteAllText("$models\$id.scad", "// room decor: see $kit.scad`r`ninclude <$kit.scad>`r`npart = `"all`";`r`n$id();`r`n", $utf8)
        $ids += [pscustomobject]@{ id = $id; kit = $kit }
    }
}
$json = [IO.File]::ReadAllText("$root\models.json")
foreach ($x in $ids) {
    if ($Only.Count -gt 0 -and $Only -notcontains $x.id) { continue }
    $scad = "$tmp\$($x.id).scad"; $stl = "$tmp\$($x.id).stl"
    $kitPath = ("$models\$($x.kit).scad") -replace '\\', '/'
    [IO.File]::WriteAllText($scad, "include <$kitPath>`r`nmodule P(n) { echo(str(`"PART:`", n)); children(); }`r`n$($x.id)();`r`n", $utf8)
    if (Test-Path $stl) { Remove-Item $stl }
    $inner = "`"`"$OpenScad`" --backend Manifold --export-format binstl -o `"$stl`" `"$scad`" > `"$stl.log`" 2>&1`""
    Start-Process -FilePath cmd.exe -ArgumentList "/c $inner" -WindowStyle Hidden -Wait
    $log = [string](Get-Content "$stl.log" -Raw)
    if (-not (Test-Path $stl) -or $log -cmatch "ERROR:|WARNING:") { Write-Host "FAIL $($x.id)`n$($log.Substring(0, [Math]::Min(1200, $log.Length)))" -ForegroundColor Red; if (-not (Test-Path $stl)) { continue } }
    $parts = @([regex]::Matches($log, "PART:(\w+)") | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique)
    $b = [IO.File]::ReadAllBytes($stl); $n = [BitConverter]::ToUInt32($b, 80); $mn = @(1e9, 1e9, 1e9); $mx = @(-1e9, -1e9, -1e9)
    for ($i = 0; $i -lt $n; $i++) { for ($v = 0; $v -lt 3; $v++) { for ($k = 0; $k -lt 3; $k++) { $f = [BitConverter]::ToSingle($b, 84 + $i * 50 + 12 + $v * 12 + $k * 4); if ($f -lt $mn[$k]) { $mn[$k] = $f }; if ($f -gt $mx[$k]) { $mx[$k] = $f } } } }
    $c = [Globalization.CultureInfo]::InvariantCulture
    $size = (@(($mx[0] - $mn[0]), ($mx[2] - $mn[2]), ($mx[1] - $mn[1])) | ForEach-Object { ([Math]::Round($_, 3)).ToString($c) }) -join ", "
    $entry = "  { `"id`": `"$($x.id)`", `"parts`": [" + (($parts | ForEach-Object { "`"$_`"" }) -join ", ") + "], `"size`": [$size] }"
    $json = [regex]::Replace($json, ",\r?\n  \{ `"id`": `"$($x.id)`",[^\r\n]*?\}(?=,?\r?\n)", "")
    $json = [regex]::Replace($json, "\r?\n\]\s*$", ",`r`n$entry`r`n]`r`n")
    Write-Host ("{0,-18} {1,6} tris  [{2}]  {3}" -f $x.id, $n, $size, ($parts -join " "))
}
[IO.File]::WriteAllText("$root\models.json", $json, $utf8)
# Furn() places every <id>__<part>.stl it finds: drop exports of parts a model no longer has.
$parsed = $json | ConvertFrom-Json; $known = @{}
foreach ($m in $parsed) { foreach ($q in $m.parts) { $known["$($m.id)__$q.stl"] = 1 } }
Get-ChildItem (Join-Path $root "..\..\Assets\_TidyHero\Models\Furniture") -Filter "*.stl" | Where-Object { $_.Name -match '^(tr|lb|sign|hb|rc)_' -and -not $known.ContainsKey($_.Name) } | ForEach-Object { Write-Host "stale: $($_.Name)"; Remove-Item -LiteralPath $_.FullName; if (Test-Path "$($_.FullName).meta") { Remove-Item -LiteralPath "$($_.FullName).meta" } }