# Release build (Google Play)

Play takes a signed Android App Bundle (`.aab`). Debug and dev builds stay as APKs for `adb install`.

## 1. Make the upload key (once)

Use `keytool`, which ships with the JDK in Unity Hub's Android module
(`<Unity>/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK/bin/keytool`):

```
keytool -genkeypair -v -keystore pinball-upload.keystore -alias upload -keyalg RSA -keysize 2048 -validity 10000
```

Keep the file and both passwords **outside the repo** (`*.keystore` and `*.jks` are git-ignored), and back them up.
Enroll in **Play App Signing** when you create the app. Google then holds the real signing key, and this is only the
upload key, which Google can reset if it's lost.

## 2. Set the environment variables

PowerShell (current session):

```
$env:PINBALL_KEYSTORE = "C:\keys\pinball-upload.keystore"
$env:PINBALL_KEYSTORE_PASS = "..."
$env:PINBALL_KEY_ALIAS = "upload"
$env:PINBALL_KEY_PASS = "..."
```

## 3. Build

```
.\scripts\build-android.ps1 -Release -VersionCode 1
```

or `scripts/build-android.sh --release 1`. Raise the version code by one for every upload.
The output is `build/android/pinball-rpg.aab`. The build targets API 36 (Android 16), which Play requires.
Install that SDK platform through Unity Hub if the build asks for it. After the build, the key settings are cleared,
so later dev builds don't use the upload key and the keystore path isn't saved in ProjectSettings.

## 4. Play Console path for a new personal account

1. Create the app, and fill in the store listing, content rating and data safety ("no data collected").
   For the privacy policy URL, use [privacy-policy.md](privacy-policy.md). Its GitHub link works only while the repo is
   public. If the repo stays private, host the page somewhere public, such as GitHub Pages from a public repo or a Gist.
2. Upload the `.aab` to a **closed testing** track.
3. New personal accounts need **at least 12 testers opted in for 14 days in a row** before they can apply for production.
   Start this early, because it is the longest lead time in the release.
4. Apply for production access, then promote the build.

Still open before the first upload: the final app name, package id (currently `com.pinballrpg.game`) and icon.
Once the first upload goes through, the package id can never change.
