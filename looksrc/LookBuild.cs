using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LookBuild
{
    public static void Run()
    {
        LookSetup.SetupScene();
        Directory.CreateDirectory("/ci/proj/Build");
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Look/Look.unity" },
            locationPathName = "/ci/proj/Build/look.x86_64",
            target = BuildTarget.StandaloneLinux64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("LOOKDEV build result=" + report.summary.result + " errors=" + report.summary.totalErrors + " size=" + report.summary.totalSize);
    }
}
