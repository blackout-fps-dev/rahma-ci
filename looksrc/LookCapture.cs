using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Runs in PLAY mode: URP only renders cameras through the pipeline, so we let it
// render every frame into a RenderTexture and read that back.
public class LookCapture : MonoBehaviour
{
    const int W = 1280, H = 720;
    const string OutDir = "/ci/out";

    IEnumerator Start()
    {
        Directory.CreateDirectory(OutDir + "/shots");
        var cam = Camera.main;
        var data = cam.GetUniversalAdditionalCameraData();
        var vol = Object.FindFirstObjectByType<Volume>();
        var probe = Object.FindFirstObjectByType<ReflectionProbe>();
        var lights = new List<Light>();
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type != LightType.Directional) lights.Add(l);

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.Create();
        cam.targetTexture = rt;
        cam.aspect = W / (float)H;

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

            for (int i = 0; i < 6; i++) yield return null;
            File.WriteAllText(OutDir + "/progress.txt", "capturing " + variant + " frame=" + Time.frameCount);
            Save(rt, variant);

            var recB = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 1);
            var recS = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 1);
            var recT = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 1);
            var sw = Stopwatch.StartNew();
            int n = 20;
            var guard = Stopwatch.StartNew();
            for (int i = 0; i < n; i++)
            {
                yield return null;
                if (guard.Elapsed.TotalSeconds > 180) { UnityEngine.Debug.Log("LOOKDEV watchdog: frame loop slow, stopping at " + i); n = i + 1; break; }
            }
            sw.Stop();
            double ms = sw.Elapsed.TotalMilliseconds / n;
            long b = recB.Valid ? recB.LastValue : -1, sp = recS.Valid ? recS.LastValue : -1, tr = recT.Valid ? recT.LastValue : -1;
            recB.Dispose(); recS.Dispose(); recT.Dispose();
            UnityEngine.Debug.Log("LOOKDEV frames=" + Time.frameCount + " " + variant + " ms=" + ms.ToString("F1") + " batches=" + b + " setpass=" + sp + " tris=" + tr);
            sb.Append("  \"").Append(variant).Append("\": {\"ms_per_frame\": ").Append(ms.ToString("F1"))
              .Append(", \"batches\": ").Append(b).Append(", \"setpass_calls\": ").Append(sp)
              .Append(", \"triangles\": ").Append(tr).Append("},\n");
        }
        sb.Append("  \"resolution\": \"" + W + "x" + H + "\",\n  \"renderer\": \"llvmpipe (software GL 4.5) on GitHub Actions runner\"\n}\n");
        File.WriteAllText(OutDir + "/metrics.json", sb.ToString());
        UnityEngine.Debug.Log("LOOKDEV metrics:\n" + sb);
        cam.targetTexture = null;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(0);
#else
        Application.Quit();
#endif
    }

    public ScriptableRendererFeature ssao;

    void SetSSAO(bool on)
    {
        if (ssao != null) ssao.SetActive(on);
    }

    void Save(RenderTexture rt, string name)
    {
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(OutDir + "/shots/" + name + ".png", tex.EncodeToPNG());
        UnityEngine.Debug.Log("LOOKDEV saved " + name);
    }
}
