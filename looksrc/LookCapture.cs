using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Runs in PLAY mode: URP renders through its pipeline, so we let frames tick and
// capture with three methods, then keep whichever produced a real image.
public class LookCapture : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init() { UnityEngine.Debug.Log("LOOKDEV runtime init, scene will load next"); }
    const int W = 1280, H = 720;
    const string OutDir = "/ci/out";
    public ScriptableRendererFeature ssao;

    int variantIndex;
    bool ready;

    float fps;
    static GUIStyle labelStyle;

    void OnGUI()
    {
        if (!ready) return;
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height * 0.035f), fontStyle = FontStyle.Bold };
            labelStyle.normal.textColor = Color.white;
        }
        var w = Screen.width;
        GUI.color = new Color(0, 0, 0, 0.55f);
        GUI.DrawTexture(new Rect(0, 0, w, Screen.height * 0.12f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        string mode = variantIndex == 1 ? "AFTER  (look pass ON)" : "BEFORE (look pass OFF)";
        GUI.Label(new Rect(w * 0.03f, Screen.height * 0.015f, w * 0.6f, Screen.height * 0.06f), "FPS " + fps.ToString("F0") + "   " + mode, labelStyle);
        if (GUI.Button(new Rect(w * 0.66f, Screen.height * 0.015f, w * 0.31f, Screen.height * 0.08f), variantIndex == 1 ? "SWITCH TO BEFORE" : "SWITCH TO AFTER"))
            Toggle();
    }

    void Toggle()
    {
        variantIndex = 1 - variantIndex;
        Apply(variantIndex == 1);
        UnityEngine.Debug.Log("LOOKDEV switched to " + (variantIndex == 1 ? "after" : "before"));
    }

    void Update()
    {
        fps = Mathf.Lerp(fps <= 0 ? 30f : fps, 1f / Mathf.Max(0.0001f, Time.smoothDeltaTime), 0.1f);
        if (!ready) return;
        if (Input.GetMouseButtonDown(0) || Input.touchCount > 0)
        {
            var p = Input.touchCount > 0 ? (Vector2)Input.GetTouch(0).position : (Vector2)Input.mousePosition;
            if (p.y > Screen.height * 0.88f) return; // leave the top bar for the button
            Toggle();
        }
    }

    IEnumerator Start()
    {
        if (Application.platform == RuntimePlatform.Android)
        {
            Apply(false);
            ready = true;
            UnityEngine.Debug.Log("LOOKDEV android ready, variant=before");
            float t = 0;
            while (true)
            {
                yield return new WaitForSeconds(2f);
                t += 2f;
                UnityEngine.Debug.Log("LOOKDEV fps=" + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("F1") + " variant=" + (variantIndex == 1 ? "after" : "before") + " t=" + t);
            }
        }
        Directory.CreateDirectory(OutDir + "/shots");
        var cam = Camera.main;
        var data = cam.GetUniversalAdditionalCameraData();
        var vol = Object.FindFirstObjectByType<Volume>();
        var probe = Object.FindFirstObjectByType<ReflectionProbe>();
        var lights = new List<Light>();
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type != LightType.Directional) lights.Add(l);

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.Create();

        foreach (var variant in new[] { "before", "after" })
        {
            bool look = variant == "after";
            Apply(look);
            if (lights.Count == 0)
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type != LightType.Directional) lights.Add(l);
            if (probe && look) { try { probe.RenderProbe(); } catch (System.Exception e) { UnityEngine.Debug.Log("LOOKDEV probe: " + e.Message); } }

            cam.targetTexture = null;
            for (int i = 0; i < 5; i++) yield return null;
            ScreenCapture.CaptureScreenshot(OutDir + "/shots/" + variant + "_screen.png");
            for (int i = 0; i < 3; i++) yield return null;

            UnityEngine.Debug.Log("LOOKDEV state cam=" + (cam != null) + " enabled=" + cam.enabled + " target=" + (cam.targetTexture != null) + " screen=" + Screen.width + "x" + Screen.height + " renderers=" + Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length);
            SaveScreen(variant);
            cam.targetTexture = rt;
            for (int i = 0; i < 3; i++) yield return null;
            Save(rt, variant + "_rt");

            cam.Render();
            Save(rt, variant + "_render");
            cam.targetTexture = null;
            UnityEngine.Debug.Log("LOOKDEV captured " + variant + " frame=" + Time.frameCount);
        }

        cam.targetTexture = rt;
        for (int i = 0; i < 3; i++) yield return null;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 15; i++) yield return null;
        sw.Stop();
        UnityEngine.Debug.Log("LOOKDEV after_look ms_per_frame=" + (sw.Elapsed.TotalMilliseconds / 15).ToString("F1"));
        File.WriteAllText(OutDir + "/metrics.json", "{\"note\":\"software GL (llvmpipe) frame time, after look pass, 1280x720\"}");
        cam.targetTexture = null;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(0);
#else
        Application.Quit();
#endif
    }

    void Apply(bool look)
    {
        var cam = Camera.main;
        var data = cam.GetUniversalAdditionalCameraData();
        var vol = Object.FindFirstObjectByType<Volume>();
        foreach (var s in Object.FindObjectsByType<LookSwap>(FindObjectsSortMode.None))
            s.GetComponent<Renderer>().sharedMaterial = look ? s.after : s.before;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type != LightType.Directional) l.enabled = look;
        if (vol) vol.gameObject.SetActive(look);
        data.renderPostProcessing = look;
        RenderSettings.fog = look;
        if (ssao != null) ssao.SetActive(look);
    }

    void SaveScreen(string name)
    {
        try
        {
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            if (t != null)
            {
                File.WriteAllBytes(OutDir + "/shots/" + name + "_screen.png", t.EncodeToPNG());
                UnityEngine.Debug.Log("LOOKDEV screen capture " + name + " " + t.width + "x" + t.height);
            }
        }
        catch (System.Exception e) { UnityEngine.Debug.Log("LOOKDEV screen capture failed: " + e.Message); }
    }

    void Save(RenderTexture rt, string name)
    {
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        var bytes = tex.EncodeToPNG();
        long sum = 0; var px = tex.GetPixels32();
        for (int i = 0; i < px.Length; i += 97) sum += px[i].r + px[i].g + px[i].b;
        if (sum > 0 && Mathf.Abs(px[0].r - 255) < 6 && px[0].g < 6 && Mathf.Abs(px[0].b - 255) < 6)
            UnityEngine.Debug.Log("LOOKDEV MAGENTA " + name + " (renderer could not blit)");
        File.WriteAllBytes(OutDir + "/shots/" + name + ".png", bytes);
        UnityEngine.Debug.Log("LOOKDEV saved " + name + " bytes=" + bytes.Length);
    }
}
