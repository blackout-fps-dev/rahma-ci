using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class LookRender
{
    const int W = 1280, H = 720;
    const string OutDir = "/ci/out";

    public static void Run()
    {
        Directory.CreateDirectory(OutDir + "/shots");
        LookSetup.SetupScene();
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Look/Look.unity");
        UnityEngine.Debug.Log("LOOKDEV entering play mode to let URP render");
        UnityEditor.EditorApplication.EnterPlaymode();
    }
