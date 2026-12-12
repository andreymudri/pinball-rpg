using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PinballRpg.EditorTools
{
    /// One-command Android build of the game (not the old bake-off prototype).
    /// Editor: PinballRpg > Build Android APK.
    /// Command line: scripts/build-android.ps1 or scripts/build-android.sh, which call
    ///   Unity -batchmode -quit -projectPath unity -executeMethod PinballRpg.EditorTools.AndroidBuild.BuildFromCommandLine
    /// Optional arguments: -devBuild (debuggable, Profiler attachable) and -apkPath path/to/out.apk
    /// Release: -release builds a signed Play Store bundle (.aab) at -apkPath, with -versionCode N.
    /// The upload key is read from environment variables, never from the repo:
    ///   PINBALL_KEYSTORE (path to the .keystore/.jks), PINBALL_KEYSTORE_PASS, PINBALL_KEY_ALIAS, PINBALL_KEY_PASS
    public static class AndroidBuild
    {
        const string ScenePath = "Assets/Game/Scenes/Combat.unity";
        const string DefaultApk = "../build/android/pinball-rpg.apk";
        const string DefaultAab = "../build/android/pinball-rpg.aab";
        const int TargetApi = 36;

        [MenuItem("PinballRpg/Build Android APK")]
        static void BuildFromMenu() => Run(DefaultApk, development: false, exitWhenDone: false);

        [MenuItem("PinballRpg/Build Android APK (development)")]
        static void BuildDevFromMenu() => Run(DefaultApk, development: true, exitWhenDone: false);

        [MenuItem("PinballRpg/Build Play Store bundle (release AAB)")]
        static void BuildReleaseFromMenu() => RunRelease(DefaultAab, PlayerSettings.Android.bundleVersionCode, exitWhenDone: false);

        public static void BuildFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool dev = Array.IndexOf(args, "-devBuild") >= 0;
            bool release = Array.IndexOf(args, "-release") >= 0;
            int i = Array.IndexOf(args, "-apkPath");
            string outPath = i >= 0 && i + 1 < args.Length ? args[i + 1] : release ? DefaultAab : DefaultApk;
            if (release)
            {
                int v = Array.IndexOf(args, "-versionCode");
                int code = v >= 0 && v + 1 < args.Length && int.TryParse(args[v + 1], out var parsed)
                    ? parsed : PlayerSettings.Android.bundleVersionCode;
                RunRelease(outPath, code, exitWhenDone: true);
            }
            else Run(outPath, dev, exitWhenDone: true);
        }

        static void RunRelease(string aabPath, int versionCode, bool exitWhenDone)
        {
            string keystore = Environment.GetEnvironmentVariable("PINBALL_KEYSTORE");
            string storePass = Environment.GetEnvironmentVariable("PINBALL_KEYSTORE_PASS");
            string alias = Environment.GetEnvironmentVariable("PINBALL_KEY_ALIAS");
            string keyPass = Environment.GetEnvironmentVariable("PINBALL_KEY_PASS");
            if (string.IsNullOrEmpty(keystore) || !File.Exists(keystore) || string.IsNullOrEmpty(storePass) ||
                string.IsNullOrEmpty(alias) || string.IsNullOrEmpty(keyPass))
            {
                Debug.LogError("[build] Release needs PINBALL_KEYSTORE (an existing file), PINBALL_KEYSTORE_PASS, " +
                               "PINBALL_KEY_ALIAS and PINBALL_KEY_PASS. See docs/release.md.");
                if (exitWhenDone) EditorApplication.Exit(2);
                return;
            }
            // Remember what the project had, so the release build leaves ProjectSettings.asset unchanged.
            bool prevCustom = PlayerSettings.Android.useCustomKeystore;
            string prevStore = PlayerSettings.Android.keystoreName;
            string prevAlias = PlayerSettings.Android.keyaliasName;
            int prevCode = PlayerSettings.Android.bundleVersionCode;
            var prevTarget = PlayerSettings.Android.targetSdkVersion;
            bool prevBundle = EditorUserBuildSettings.buildAppBundle;

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keystorePass = storePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = keyPass;
            PlayerSettings.Android.bundleVersionCode = Math.Max(1, versionCode);
            // Play requires new apps and updates to target Android 16 (API 36). Needs that SDK
            // platform installed through Unity Hub's Android module or the SDK manager.
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)TargetApi;
            bool ok = false;
            try
            {
                ok = Run(aabPath, development: false, exitWhenDone: false, appBundle: true);
            }
            finally
            {
                // Passwords are never saved; the path, alias, version code and target SDK go back
                // to what the project had, so the build leaves no diff and later builds don't sign
                // with the upload key.
                PlayerSettings.Android.keystorePass = "";
                PlayerSettings.Android.keyaliasPass = "";
                PlayerSettings.Android.keystoreName = prevStore;
                PlayerSettings.Android.keyaliasName = prevAlias;
                PlayerSettings.Android.useCustomKeystore = prevCustom;
                PlayerSettings.Android.bundleVersionCode = prevCode;
                PlayerSettings.Android.targetSdkVersion = prevTarget;
                EditorUserBuildSettings.buildAppBundle = prevBundle;
                AssetDatabase.SaveAssets();
            }
            if (exitWhenDone) EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Run(string apkPath, bool development, bool exitWhenDone, bool appBundle = false)
        {
            EnsureScene();
            var target = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(target, "com.pinballrpg.game");
            PlayerSettings.productName = "Pinball RPG";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = appBundle;

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(apkPath)) ?? ".");
            var options = development
                ? BuildOptions.Development | BuildOptions.ConnectWithProfiler | BuildOptions.AllowDebugging
                : BuildOptions.None;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = options,
            });

            var s = report.summary;
            Debug.Log($"[build] result={s.result} dev={development} aab={appBundle} version_code={PlayerSettings.Android.bundleVersionCode} size_mb={s.totalSize / (1024f * 1024f):0.0} " +
                      $"seconds={s.totalTime.TotalSeconds:0} errors={s.totalErrors} out={Path.GetFullPath(apkPath)}");
            bool ok = s.result == BuildResult.Succeeded;
            if (exitWhenDone) EditorApplication.Exit(ok ? 0 : 1);
            return ok;
        }

        /// The game builds its scene in code (GameRoot spawns itself), so an empty scene is all a build needs.
        static void EnsureScene()
        {
            if (File.Exists(ScenePath)) return;
            if (!AssetDatabase.IsValidFolder("Assets/Game/Scenes")) AssetDatabase.CreateFolder("Assets/Game", "Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
        }
    }
}
