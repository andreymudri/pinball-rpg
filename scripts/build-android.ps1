# Builds the Android APK in batchmode.
# Usage:  .\scripts\build-android.ps1 [-Dev] [-Unity "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe"]
# Or set the UNITY environment variable to the editor path once.
param(
    [switch]$Dev,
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
$unityArgs = @("-batchmode", "-quit", "-projectPath", "$root\unity",
    "-executeMethod", "PinballRpg.EditorTools.AndroidBuild.BuildFromCommandLine",
    "-apkPath", "$root\build\android\pinball-rpg.apk", "-logFile", $log)
if ($Dev) { $unityArgs += "-devBuild" }
$p = Start-Process -FilePath $Unity -ArgumentList $unityArgs -Wait -PassThru -NoNewWindow
Select-String -Path $log -Pattern "\[build\]|error CS" | ForEach-Object { $_.Line }
if ($p.ExitCode -ne 0) { throw "Build failed (exit $($p.ExitCode)). See $log" }
Write-Host "Install with: adb install -r `"$root\build\android\pinball-rpg.apk`""
