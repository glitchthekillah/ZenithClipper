# [dev] Renders the control panel and the save moment for every Supporter Pack skin into .build-home/skin-shots,
# using a throwaway data folder so real settings are never touched.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $root 'src\ZenithClipper.Windows\bin\Release\net10.0-windows\ZenithClipper.Windows.exe'
$shots = Join-Path $root '.build-home\skin-shots'
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
foreach ($skin in 'Netrunner', 'Acid', 'Fighter', 'Rebel Menu', 'Adaptive') {
    $slug = $skin.Replace(' ', '-').ToLowerInvariant()
    $home2 = Join-Path $root ".build-home\skin-test\$slug"
    New-Item -ItemType Directory -Force $home2 | Out-Null
    $game = if ($skin -eq 'Adaptive') { "game=#2BB8A0`n" } else { '' }
    "accent=#FF6B4A`ntone=Graphite`nreduce_motion=0`nskin=$skin`n$game" | Set-Content (Join-Path $home2 'appearance.ini') -NoNewline
    $env:ZENITHCLIPPER_HOME = $home2
    $out = Join-Path $shots $slug
    $p = Start-Process $exe -ArgumentList '--skin-moment-frames', "`"$out`"" -PassThru; [void]$p.WaitForExit(30000)
    $p = Start-Process $exe -ArgumentList '--snapshot', "`"$out`"" -PassThru; if (-not $p.WaitForExit(60000)) { $p.Kill() }
    "$skin -> $((Get-ChildItem $out -File).Count) images"
}
