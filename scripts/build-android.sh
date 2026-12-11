#!/usr/bin/env bash
# Builds the Android APK in batchmode.
# Usage: UNITY=/path/to/Unity scripts/build-android.sh [--dev]
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
: "${UNITY:?Set UNITY to the Unity 6 editor binary}"
mkdir -p "$root/build"
log="$root/build/android-build.log"
args=(-batchmode -quit -projectPath "$root/unity"
      -executeMethod PinballRpg.EditorTools.AndroidBuild.BuildFromCommandLine
      -apkPath "$root/build/android/pinball-rpg.apk" -logFile "$log")
[[ "${1:-}" == "--dev" ]] && args+=(-devBuild)
status=0
"$UNITY" "${args[@]}" || status=$?
grep -E "\[build\]|error CS" "$log" || true
[[ $status -eq 0 ]] || { echo "Build failed (exit $status). See $log" >&2; exit $status; }
echo "Install with: adb install -r \"$root/build/android/pinball-rpg.apk\""
