using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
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
        var cam = Camera.main;
        var data = cam.GetUniversalAdditionalCameraData();
        var vol = Object.FindFirstObjectByType<Volume>();
        var probe = Object.FindFirstObjectByType<ReflectionProbe>();

        var lights = new List<Light>();
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type != LightType.Directional) lights.Add(l);

        var sb = new System.Text.StringBuilder("{\n");
        foreach (var variant in new[] { "before", "after" })
        {
            bool look = variant == "after";
            foreach (var s in Object.FindObjectsByType<LookSwap>(FindObjectsSortMode.None))
                s.GetComponent<Renderer>().sharedMaterial = look ? s.after : s.before;
            foreach (var l in lights) l.enabled = look;
            if (vol) vol.gameObject.SetActive(look);
            data.renderPostProcessing = look;
            RenderSettings.fog = look;
            SetSSAO(look);
            if (probe && look) { try { probe.RenderProbe(); } catch (System.Exception e) { UnityEngine.Debug.Log("LOOKDEV probe: " + e.Message); } }
            var m = Measure(cam, variant);
            sb.Append("  \"").Append(variant).Append("\": ").Append(m).Append(",\n");
        }
        sb.Append("  \"resolution\": \"" + W + "x" + H + "\"\n}\n");
        File.WriteAllText(OutDir + "/metrics.json", sb.ToString());
        UnityEngine.Debug.Log("LOOKDEV metrics:\n" + sb);
        EditorApplication.Exit(0);
    }

    static void SetSSAO(bool on)
    {
        var r = LookSetup.renderer;
        if (!r) return;
        foreach (var f in r.rendererFeatures)
            if (f != null && f.GetType().Name.Contains("AmbientOcclusion")) f.SetActive(on);
    }

    static string Measure(Camera cam, string variant)
    {
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.Create();
        cam.targetTexture = rt;
        for (int i = 0; i < 3; i++) cam.Render();

        var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 1);
        var setpass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 1);
        var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 1);
        var sw = Stopwatch.StartNew();
        int n = 8;
        for (int i = 0; i < n; i++) cam.Render();
        sw.Stop();
        double ms = sw.Elapsed.TotalMilliseconds / n;
        long b = batches.Valid ? batches.LastValue : -1;
        long sp = setpass.Valid ? setpass.LastValue : -1;
        long tr = tris.Valid ? tris.LastValue : -1;
        batches.Dispose(); setpass.Dispose(); tris.Dispose();

        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(OutDir + "/shots/" + variant + ".png", tex.EncodeToPNG());
        cam.targetTexture = null;
        rt.Release();
        UnityEngine.Debug.Log("LOOKDEV " + variant + " ms=" + ms.ToString("F1") + " batches=" + b + " setpass=" + sp + " tris=" + tr);
        return "{\"ms_per_frame_sw_render\": " + ms.ToString("F1") + ", \"batches\": " + b + ", \"setpass_calls\": " + sp + ", \"triangles\": " + tr + "}";
    }
}
