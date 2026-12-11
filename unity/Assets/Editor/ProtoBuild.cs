using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batchmode Android build for the engine bake-off (not part of the prototype itself).
public static class ProtoBuild
{
    const string ScenePath = "Assets/Prototype/Main.unity";

    public static void Android()
    {
        if (!System.IO.File.Exists(ScenePath))
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        var t = NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(t, "com.pinballrpg.proto.unity");
        PlayerSettings.productName = "Pinball Proto (Unity)";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
        EditorUserBuildSettings.buildAppBundle = false;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "../build/unity/pinball-proto-unity.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None,
        });
        Debug.Log("[protobuild] result=" + report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
