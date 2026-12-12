# Android test (2026-12-11): serves an android_test build's downloads from this PC on the home Wi-Fi (port 8765,
# Updater.TestServer): the content pack and, when given, a patch with its patch.txt. Ctrl+C stops it.
#   .\game\tools\android_test_server.ps1 -Base builds\android\2.6.90-test [-Patch builds\android\2.6.91-test]
param([Parameter(Mandatory)] [string] $Base, [string] $Patch)
$serve = Join-Path $PSScriptRoot "..\..\builds\android\serve"
Remove-Item $serve -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $serve | Out-Null
New-Item -ItemType HardLink -Path (Join-Path $serve "ChaosRift-Android-Content.pck") -Target (Resolve-Path (Join-Path $Base "ChaosRift-Android-Content.pck")) | Out-Null
if ($Patch) {
    $zip = Get-ChildItem $Patch -Filter "ChaosRift-*-Patch-Android.zip" | Select-Object -First 1
    $v = $zip.Name -replace '^ChaosRift-(.+)-Patch-Android\.zip$', '$1'
    $bv = (Split-Path (Resolve-Path $Base) -Leaf) -replace '-test$', ''
    Copy-Item $zip.FullName (Join-Path $serve "ChaosRift-Patch-Android.zip")
    [IO.File]::WriteAllText((Join-Path $serve "patch.txt"), "$v base $bv")
}
Get-ChildItem $serve | Select-Object Name, @{n='MB';e={[math]::Round($_.Length/1MB, 1)}}
python -m http.server 8765 --directory $serve
