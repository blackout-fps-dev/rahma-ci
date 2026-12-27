using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LookRender
{
    public static void Run()
    {
        Directory.CreateDirectory("/ci/out/shots");
        LookSetup.SetupScene();
        EditorSceneManager.OpenScene("Assets/Look/Look.unity");
        Debug.Log("LOOKDEV entering play mode so URP renders the camera");
        EditorApplication.EnterPlaymode();
    }
}
