#if UNITY_ANDROID
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

// CI only. Builds an empty Android player that links the package plugins.
public static class CiBuild
{
    public static void Android()
    {
        const string scenePath = "Assets/Ci.unity";
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, scenePath);

        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.example.adtrackci");
        // AdTrack.androidlib declares minSdkVersion 24. A lower app minSdk fails the manifest merge.
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;

        Directory.CreateDirectory("build/Android");
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = "build/Android/adtrack-ci.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        });
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
#endif
