using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LookRender
{
    public static void Run()
    {
        Directory.CreateDirectory("/ci/out/shots");
        if (!File.Exists("/ci/out/.setup_done"))
        {
            LookSetup.SetupScene();
            AssetDatabase.SaveAssets();
            File.WriteAllText("/ci/out/.setup_done", "1");
            Debug.Log("LOOKDEV setup pass finished, second process will render");
            return;
        }
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        Debug.Log("LOOKDEV shader lit=" + (sh != null) + " supported=" + (sh != null && sh.isSupported));
        if (sh != null)
            foreach (var m in UnityEditor.Rendering.ShaderUtil.GetShaderMessages(sh))
                Debug.Log("LOOKDEV shader message: " + m.severity + " " + m.message);
        EditorSceneManager.OpenScene("Assets/Look/Look.unity");
        Debug.Log("LOOKDEV entering play mode so URP renders the camera");
        EditorApplication.EnterPlaymode();
    }
}
