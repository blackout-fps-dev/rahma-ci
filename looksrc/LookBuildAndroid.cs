using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class LookBuildAndroid
{
    public static void Run()
    {
        if (System.IO.File.Exists("Assets/Look/Look.unity"))
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Look/Look.unity");
            Debug.Log("LOOKDEV apk build reuses the saved scene");
        }
        else LookSetup.SetupScene();
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.sostawy.looksandbox");
        PlayerSettings.productName = "LookSandbox";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        Directory.CreateDirectory("/ci/proj/Build");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Look/Look.unity" },
            locationPathName = "/ci/proj/Build/look.apk",
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None
        });
        Debug.Log("LOOKDEV apk result=" + report.summary.result + " errors=" + report.summary.totalErrors + " size=" + report.summary.totalSize);
    }
}
