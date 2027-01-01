# Android build (2026-12-06; split + patches 2026-12-11). Writes a release folder builds/android/<version>/:
#   ChaosRift-<v>.apk                 code + small files (the "Android" preset leaves the art and audio out)
#   apk.pck                           the same files as a plain pack: the base a later patch is made against
#   ChaosRift-Android-Addon.pck       with -Content: the art and audio ("Android Content" preset) made or changed since
#                                     the content pack phones have (builds/android/content-<n>/, exactly as uploaded to
#                                     GitHub release android-content-<n>), by pck_addon.py. The game downloads it from
#                                     GitHub release android-addon-<Updater.AddonVersion>: bump that number first when
#                                     the one online has been released, then, before the APK goes out:
#                                     gh release create android-addon-<n> -R 3-good5-you/chaos-rift --latest=false <the pack>
#   ChaosRift-Android-Content.pck     with -Content and no builds/android/content-<n>/: a whole new content pack
#                                     (after Updater.ContentVersion was bumped; every phone downloads it all again),
#                                     made smaller by pck_shrink.py (WebP cards, 96 kbps music)
#   ChaosRift-Android-Content-full.pck  the same as exported: the base later patches are made against (never uploaded)
#   ChaosRift-<v>-Patch-Android.zip   with -Base <earlier release folder>: patch.pck (what changed since that base,
#                                     art and code alike) + patch.json; the game unpacks it into its storage
#   .\game\tools\android_apk.ps1 -Content
#   .\game\tools\android_apk.ps1 -Base builds\android\2.6.0 -NoApk      # a small update only
# Needs (one-time, outside the repo): Android SDK at C:\Android\Sdk, .NET 9 SDK at C:\Android\dotnet9,
# Godot 4.7.2 mono Android templates. PC builds are untouched (.NET 8, package.py).
param(
    [switch] $Content,   # also export the art and audio: the add-on pack (see above)
    [string] $Base,      # an earlier release folder made by this script: also make a patch against it
    [switch] $NoApk,     # skip the APK (patch only)
    [switch] $Test,      # internal test build: feature "android_test" (patches from GitHub release android-test), folder <v>-test
    [string] $Feature    # with -Test: one more custom feature, e.g. world_bisect (DuelField.WorldBisect.cs)
)
$ErrorActionPreference = 'Continue'   # Godot logs to stderr; PS 5.1 'Stop' aborts on the first line
$Godot = "C:\Users\norma\tools\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe"   # not _console: its wrapper hung after Godot had exited (2026-12-11)
$Proj = Resolve-Path (Join-Path $PSScriptRoot "..\Godot")
$Version = (Select-String -Path (Join-Path $Proj "project.godot") -Pattern '^config/version="(.+)"').Matches[0].Groups[1].Value
$Out = Join-Path $PSScriptRoot "..\..\builds\android\$Version$(if ($Test) { '-test' })"
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = Resolve-Path $Out

$env:DOTNET_ROOT = "C:\Android\dotnet9"
$env:PATH = "C:\Android\dotnet9;$env:PATH"
$env:GODOT_ANDROID_KEYSTORE_RELEASE_PATH = "$env:APPDATA\Godot\keystores\debug.keystore"
$env:GODOT_ANDROID_KEYSTORE_RELEASE_USER = "androiddebugkey"
$env:GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD = "android"

function Export([string] $mode, [string] $preset, [string] $file, [string[]] $more = @(), [switch] $MayBeEmpty) {
    Write-Host "> $mode $preset -> $file"
    # Not `& godot | Out-File`: the export starts an adb server that inherits the pipe and keeps it open, so the call
    # never returned (2026-12-11, hung 15 min after the pack was done). Wait for Godot itself only.
    $q = { param($a) '"' + $a + '"' }
    $args2 = @("--headless", "--path", (& $q $Proj), $mode, (& $q $preset), (& $q $file)) + ($more | ForEach-Object { & $q $_ })
    $p = Start-Process $Godot -ArgumentList $args2 -NoNewWindow -PassThru -RedirectStandardOutput (Join-Path $Out "export.log") -RedirectStandardError (Join-Path $Out "export.err.log")
    $null = $p.Handle   # PS 5.1: keeps the exit code readable
    $p.WaitForExit()
    if ($MayBeEmpty -and (Select-String -Path (Join-Path $Out "export.log"), (Join-Path $Out "export.err.log") -Pattern "No files or changes to export" -Quiet)) { return }
    if ($p.ExitCode -ne 0) { throw "$mode $preset failed ($($p.ExitCode)), see export.log" }
}

$presets = Join-Path $Proj "export_presets.cfg"
$keep = [IO.File]::ReadAllText($presets)
if ($Test) { [IO.File]::WriteAllText($presets, [regex]::Replace($keep, '(name="Android"\r?\n(?:[^\[\r\n]*\r?\n){3})custom_features=""', '$1custom_features="android_test' + $(if ($Feature) { ",$Feature" }) + '"')) }
try {
if (-not $NoApk) {
    # Godot's Android engine with one fault mended (graphics crash on Mali phones, 2026-12-27): see android_engine_patch.py
    $mended = Join-Path $Out "engine-template.apk"
    python (Join-Path $PSScriptRoot "android_engine_patch.py") -o $mended
    if ($LASTEXITCODE) { throw "android_engine_patch failed" }
    $now = [IO.File]::ReadAllText($presets)
    [IO.File]::WriteAllText($presets, [regex]::Replace($now, '(name="Android"\r?\n[\s\S]*?\[preset\.\d+\.options\]\r?\n)', "`$1`ncustom_template/release=`"$($mended -replace '\\', '/')`"`n"))
    Export --export-release "Android" (Join-Path $Out "ChaosRift-$Version.apk")
    python (Join-Path $PSScriptRoot "android_engine_patch.py") --check (Join-Path $Out "ChaosRift-$Version.apk")
    if ($LASTEXITCODE) { throw "the APK has Godot's stock engine" }
    Export --export-pack "Android" (Join-Path $Out "apk.pck")
    Remove-Item $mended
}
if ($Content) {
    $full = Join-Path $Out "ChaosRift-Android-Content-full.pck"
    Export --export-pack "Android Content" $full
    $updater = [IO.File]::ReadAllText((Join-Path $Proj "ui\Updater.cs"))
    $n = [regex]::Match($updater, 'int ContentVersion = (\d+)').Groups[1].Value
    $shipped = Join-Path $PSScriptRoot "..\..\builds\android\content-$n\ChaosRift-Android-Content.pck"
    if (Test-Path $shipped) {
        $addon = Join-Path $Out "ChaosRift-Android-Addon.pck"
        python (Join-Path $PSScriptRoot "pck_addon.py") $full $shipped $addon
        if ($LASTEXITCODE) { throw "pck_addon failed" }
        # the first screen says how much it downloads
        $mb = [math]::Round((Get-Item $addon).Length / 1MB); $said = [int][regex]::Match($updater, 'AddonMB = (\d+)').Groups[1].Value
        if ([math]::Abs($mb - $said) -gt 5) { throw "the add-on is $mb MB, Updater.AddonMB says $said`: correct it and build again" }
    } else {
        Write-Host "no $shipped`: a whole new content pack"
        python (Join-Path $PSScriptRoot "pck_shrink.py") $full (Join-Path $Out "ChaosRift-Android-Content.pck")
        if ($LASTEXITCODE) { throw "pck_shrink failed" }
    }
}

if ($Base) {
    $Base = Resolve-Path $Base
    $bv = (Split-Path $Base -Leaf) -replace '-test$', ''   # the folder is named after the base's version
    # the pack as exported (-full: the shipped one is re-encoded, so every card would look changed against it)
    $cpck = foreach ($n in "ChaosRift-Android-Content-full.pck", "ChaosRift-Android-Content.pck") { Get-ChildItem $Base, (Join-Path $Base "..\*") -Filter $n -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1 }
    $cpck = @($cpck)[0]
    if (-not $cpck) { throw "no ChaosRift-Android-Content.pck in or beside $Base" }
    $stage = Join-Path $Out "patch"
    Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory $stage | Out-Null
    # Two patches, each against its own base: one preset against both bases saw every content file as deleted
    # (2026-12-11 test: 9,256 removals that would have hidden all the art). The game loads patch-content.pck first.
    Export --export-patch "Android" (Join-Path $stage "patch.pck") @("--patches", (Join-Path $Base 'apk.pck')) -MayBeEmpty
    Export --export-patch "Android Content" (Join-Path $stage "patch-content.pck") @("--patches", $cpck.FullName) -MayBeEmpty
    # the content preset also packs the code and project files (Godot adds them): no real art change = no art patch
    $art = Join-Path $stage "patch-content.pck"
    if ((Test-Path $art) -and -not (python (Join-Path $PSScriptRoot "pck_list.py") $art | Where-Object { $_ -notmatch "\.godot/mono/|project\.binary|uid_cache\.bin|global_script_class_cache\.cfg" })) { Remove-Item $art }
    if (Test-Path $art) {   # a changed card as .webp too, or the shipped .webp would still win (CardArt.Scan)
        python (Join-Path $PSScriptRoot "pck_shrink.py") $art "$art.tmp"
        if ($LASTEXITCODE) { throw "pck_shrink failed" }
        Move-Item "$art.tmp" $art -Force
    }
    $parts = @(Get-ChildItem $stage -Filter "*.pck" | ForEach-Object FullName)
    foreach ($f in $parts) {
        $gone = @(python (Join-Path $PSScriptRoot "pck_list.py") $f | Where-Object { $_ -match "^0 " }).Count
        if ($gone -gt 20) { throw "$f removes $gone files: wrong base?" }
    }
    [IO.File]::WriteAllText((Join-Path $stage "patch.json"), "{`"version`": `"$Version`", `"base`": `"$bv`"}")
    $zip = Join-Path $Out "ChaosRift-$Version-Patch-Android.zip"
    Remove-Item $zip -ErrorAction SilentlyContinue
    Compress-Archive -Path ($parts + (Join-Path $stage "patch.json")) -DestinationPath $zip
    $code = $parts | Where-Object { $_ -like "*\patch.pck" } | ForEach-Object { python (Join-Path $PSScriptRoot "pck_list.py") $_ } | Select-String "\.godot/mono/"
    # code in a patch ran old and new code side by side on a phone (2026-12-12 test): code changes ship as an APK
    if ($code) { Remove-Item $zip; throw "the code changed since $bv`: Android needs a new APK (build without -Base, push it to the android channel); no patch made" }
}
} finally { [IO.File]::WriteAllText($presets, $keep) }
Get-ChildItem $Out -File | Select-Object Name, @{n='MB';e={[math]::Round($_.Length/1MB, 1)}}, LastWriteTime
