# Builds the Android APK in batchmode, or the signed Play Store bundle with -Release.
# Usage:  .\scripts\build-android.ps1 [-Dev | -Release -VersionCode 3] [-Unity "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe"]
# Release needs PINBALL_KEYSTORE, PINBALL_KEYSTORE_PASS, PINBALL_KEY_ALIAS, PINBALL_KEY_PASS (docs\release.md).
# Or set the UNITY environment variable to the editor path once.
param(
    [switch]$Dev,
    [switch]$Release,
    [int]$VersionCode = 0,
    [string]$Unity = $env:UNITY
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if (-not $Unity) {
    $version = (Select-String -Path "$root\unity\ProjectSettings\ProjectVersion.txt" -Pattern "m_EditorVersion: (.+)").Matches[0].Groups[1].Value
    $Unity = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
}
if (-not (Test-Path $Unity)) { throw "Unity editor not found at '$Unity'. Pass -Unity or set `$env:UNITY." }
$log = "$root\build\android-build.log"
New-Item -ItemType Directory -Force -Path "$root\build" | Out-Null
$out = if ($Release) { "$root\build\android\pinball-rpg.aab" } else { "$root\build\android\pinball-rpg.apk" }
$unityArgs = @("-batchmode", "-quit", "-projectPath", "$root\unity",
    "-executeMethod", "PinballRpg.EditorTools.AndroidBuild.BuildFromCommandLine",
    "-apkPath", $out, "-logFile", $log)
if ($Dev) { $unityArgs += "-devBuild" }
if ($Release) {
    if ($VersionCode -lt 1) { throw "-Release needs -VersionCode N (1, 2, 3... one higher than the last upload)." }
    $unityArgs += @("-release", "-versionCode", "$VersionCode")
}
$p = Start-Process -FilePath $Unity -ArgumentList $unityArgs -Wait -PassThru -NoNewWindow
Select-String -Path $log -Pattern "\[build\]|error CS" | ForEach-Object { $_.Line }
if ($p.ExitCode -ne 0) { throw "Build failed (exit $($p.ExitCode)). See $log" }
if ($Release) { Write-Host "Upload $out in Play Console." } else { Write-Host "Install with: adb install -r `"$out`"" }
