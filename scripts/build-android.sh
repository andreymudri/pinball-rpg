#!/usr/bin/env bash
# Builds the Android APK in batchmode, or the signed Play Store bundle with --release.
# Usage: UNITY=/path/to/Unity scripts/build-android.sh [--dev | --release VERSION_CODE]
# Release needs PINBALL_KEYSTORE, PINBALL_KEYSTORE_PASS, PINBALL_KEY_ALIAS, PINBALL_KEY_PASS (docs/release.md).
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
: "${UNITY:?Set UNITY to the Unity 6 editor binary}"
mkdir -p "$root/build"
log="$root/build/android-build.log"
out="$root/build/android/pinball-rpg.apk"
[[ "${1:-}" == "--release" ]] && out="$root/build/android/pinball-rpg.aab"
args=(-batchmode -quit -projectPath "$root/unity"
      -executeMethod PinballRpg.EditorTools.AndroidBuild.BuildFromCommandLine
      -apkPath "$out" -logFile "$log")
case "${1:-}" in
  --dev) args+=(-devBuild) ;;
  --release)
    : "${2:?--release needs a version code, e.g. --release 3}"
    args+=(-release -versionCode "$2") ;;
esac
status=0
"$UNITY" "${args[@]}" || status=$?
grep -E "\[build\]|error CS" "$log" || true
[[ $status -eq 0 ]] || { echo "Build failed (exit $status). See $log" >&2; exit $status; }
if [[ "${1:-}" == "--release" ]]; then echo "Upload $out in Play Console."; else echo "Install with: adb install -r \"$out\""; fi
