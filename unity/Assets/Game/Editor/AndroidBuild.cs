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
    public static class AndroidBuild
    {
        const string ScenePath = "Assets/Game/Scenes/Combat.unity";
        const string DefaultApk = "../build/android/pinball-rpg.apk";

        [MenuItem("PinballRpg/Build Android APK")]
        static void BuildFromMenu() => Run(DefaultApk, development: false, exitWhenDone: false);

        [MenuItem("PinballRpg/Build Android APK (development)")]
        static void BuildDevFromMenu() => Run(DefaultApk, development: true, exitWhenDone: false);

        public static void BuildFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool dev = Array.IndexOf(args, "-devBuild") >= 0;
            int i = Array.IndexOf(args, "-apkPath");
            string apk = i >= 0 && i + 1 < args.Length ? args[i + 1] : DefaultApk;
            Run(apk, dev, exitWhenDone: true);
        }

        static void Run(string apkPath, bool development, bool exitWhenDone)
        {
            EnsureScene();
            var target = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(target, "com.pinballrpg.game");
            PlayerSettings.productName = "Pinball RPG";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = false;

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
            Debug.Log($"[build] result={s.result} dev={development} size_mb={s.totalSize / (1024f * 1024f):0.0} " +
                      $"seconds={s.totalTime.TotalSeconds:0} errors={s.totalErrors} apk={Path.GetFullPath(apkPath)}");
            if (exitWhenDone) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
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
