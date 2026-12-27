using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class AddUrp
{
    public static void Run()
    {
        var list = UnityEditor.PackageManager.Client.Add("com.unity.render-pipelines.universal");
        var deadline = System.DateTime.UtcNow.AddMinutes(8);
        while (!list.IsCompleted && System.DateTime.UtcNow < deadline) System.Threading.Thread.Sleep(500);
        if (list.Status == UnityEditor.PackageManager.StatusCode.Success)
            Debug.Log("ADDURP added " + (list.Result != null ? list.Result.packageId : "?"));
        else
            Debug.LogError("ADDURP add failed: " + list.Error?.message);
        var tpl = UnityEditor.PackageManager.Client.Add("com.unity.template.universal-3d");
        var deadline2 = System.DateTime.UtcNow.AddMinutes(6);
        while (!tpl.IsCompleted && System.DateTime.UtcNow < deadline2) System.Threading.Thread.Sleep(500);
        Debug.Log("ADDURP template status=" + tpl.Status + " " + (tpl.Error != null ? tpl.Error.message : ""));
        AssetDatabase.Refresh();
    }

    public static void Render()
    {
        var rt = RenderTexture.GetTemporary(640, 360, 24, RenderTextureFormat.ARGB32);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.06f, 0.08f);
        camGo.transform.position = new Vector3(0, 1.5f, -4);
        camGo.transform.LookAt(Vector3.zero);
        cam.fieldOfView = 50;

        bool urp = GraphicsSettings.currentRenderPipeline != null;
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var shaderName = urp ? "Universal Render Pipeline/Lit" : "Standard";
        var sh = Shader.Find(shaderName);
        Debug.Log("ADDURP urp=" + urp + " shader=" + (sh != null ? sh.name : "NULL"));
        if (sh != null) sphere.GetComponent<Renderer>().sharedMaterial = new Material(sh) { color = new Color(0.8f, 0.5f, 0.3f) };
        var lightGo = new GameObject("Sun");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 3f;
        lightGo.transform.rotation = Quaternion.Euler(45, 30, 0);

        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory("/ci/out");
        File.WriteAllBytes("/ci/out/smoke.png", tex.EncodeToPNG());
        Debug.Log("ADDURP wrote smoke.png");
        EditorApplication.Exit(0);
    }
}
