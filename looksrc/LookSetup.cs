using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class LookSetup
{
    const string Dir = "Assets/Look";
    public static UniversalRenderPipelineAsset urp;
    public static UniversalRendererData renderer;

    static T FindAsset<T>(string name, string[] folders) where T : Object
    {
        foreach (var g in AssetDatabase.FindAssets("t:" + name, folders))
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g));
            if (a) return a;
        }
        return null;
    }

    public static void CreatePipeline()
    {
        Directory.CreateDirectory(Dir);
        var existing = FindAsset<UniversalRenderPipelineAsset>("UniversalRenderPipelineAsset", new[] { "Assets" });
        if (existing != null)
        {
            urp = existing;
            var so0 = new SerializedObject(urp);
            var list = so0.FindProperty("m_RendererDataList");
            if (list != null && list.arraySize > 0)
                renderer = list.GetArrayElementAtIndex(0).objectReferenceValue as UniversalRendererData;
            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;
            Debug.Log("LOOKDEV reuse URP asset renderers=" + (list != null ? list.arraySize : -1));
            return;
        }

        // Create the pipeline exactly the way the editor's own menu does: it is the only
        // path that fills the renderer's shader resources, and without those URP cannot
        // blit and every frame is magenta.
        // Best source: the URP project template ships a fully wired pipeline + renderer.
        foreach (var g in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Packages/com.unity.template.universal-3d" }))
        {
            var src = AssetDatabase.GUIDToAssetPath(g);
            var dst = Dir + "/URP-FromTemplate.asset";
            if (AssetDatabase.CopyAsset(src, dst))
            {
                var copied = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(dst);
                if (copied != null)
                {
                    urp = copied;
                    var soT = new SerializedObject(urp);
                    var listT = soT.FindProperty("m_RendererDataList");
                    Debug.Log("LOOKDEV template asset copied from " + src + " renderers=" + (listT != null ? listT.arraySize : -1));
                    if (listT != null && listT.arraySize > 0)
                        renderer = listT.GetArrayElementAtIndex(0).objectReferenceValue as UniversalRendererData;
                    if (renderer != null)
                    {
                        GraphicsSettings.defaultRenderPipeline = urp;
                        for (int q = 0; q < QualitySettings.count; q++) { QualitySettings.SetQualityLevel(q, false); QualitySettings.renderPipeline = urp; }
                        AssetDatabase.SaveAssets();
                        return;
                    }
                }
            }
        }
        bool menuOk = EditorApplication.ExecuteMenuItem("Assets/Create/Rendering/URP Asset (with Universal Renderer)");
        Debug.Log("LOOKDEV menu create=" + menuOk);
        AssetDatabase.Refresh();
        foreach (var g in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(g);
            var candidate = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (candidate == null) continue;
            urp = candidate;
            var so0 = new SerializedObject(urp);
            var list = so0.FindProperty("m_RendererDataList");
            if (list != null && list.arraySize > 0)
                renderer = list.GetArrayElementAtIndex(0).objectReferenceValue as UniversalRendererData;
            if (renderer == null) continue;
            var soSh = new SerializedObject(renderer);
            var sh = soSh.FindProperty("shaders");
            Debug.Log("LOOKDEV menu asset " + path + " shaders=" + (sh != null && sh.objectReferenceValue != null ? "ok" : "NULL"));
            PersistPipeline(urp);
            Debug.Log("LOOKDEV pipeline assigned " + path);
            return;
        }
        Debug.LogError("LOOKDEV no usable URP asset was created");
    }

    // Writing GraphicsSettings.defaultRenderPipeline from script is not saved to
    // ProjectSettings unless the asset is edited directly.
    public static void PersistPipeline(UniversalRenderPipelineAsset asset)
    {
        var gsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (gsAssets != null && gsAssets.Length > 0)
        {
            var so = new SerializedObject(gsAssets[0]);
            var p = so.FindProperty("m_CustomRenderPipeline");
            if (p != null) { p.objectReferenceValue = asset; so.ApplyModifiedPropertiesWithoutUndo(); }
            Debug.Log("LOOKDEV graphics settings persisted: " + (p != null));
        }
        var qsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
        if (qsAssets != null && qsAssets.Length > 0)
        {
            var so = new SerializedObject(qsAssets[0]);
            var list = so.FindProperty("m_QualitySettings");
            if (list != null)
            {
                for (int i = 0; i < list.arraySize; i++)
                {
                    var el = list.GetArrayElementAtIndex(i);
                    var rp = el.FindPropertyRelative("customRenderPipeline");
                    if (rp != null) rp.objectReferenceValue = asset;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("LOOKDEV quality levels updated: " + list.arraySize);
            }
        }
        GraphicsSettings.defaultRenderPipeline = asset;
        AssetDatabase.SaveAssets();
    }

    // Adds a renderer feature and returns a SerializedObject on it (null on failure).
    public static ScriptableRendererFeature lastFeature;

    public static SerializedObject AddFeature(System.Type type)
    {
        var feature = ScriptableObject.CreateInstance(type) as ScriptableRendererFeature;
        if (feature == null) { Debug.Log("LOOKDEV feature type not a renderer feature: " + type); return null; }
        feature.name = type.Name;
        AssetDatabase.AddObjectToAsset(feature, renderer);
        var so = new SerializedObject(renderer);
        var feats = so.FindProperty("m_RendererFeatures");
        var map = so.FindProperty("m_RendererFeatureMap");
        int i = feats.arraySize;
        feats.arraySize = i + 1;
        feats.GetArrayElementAtIndex(i).objectReferenceValue = feature;
        if (map != null)
        {
            map.arraySize = i + 1;
            map.GetArrayElementAtIndex(i).longValue = (long)(type.Name.GetHashCode() * 31 + i);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(renderer);
        AssetDatabase.SaveAssets();
        lastFeature = feature;
        Debug.Log("LOOKDEV added feature " + type.Name);
        return new SerializedObject(feature);
    }

    public static void Set(SerializedObject so, string path, object value, bool quiet = false)
    {
        var p = so.FindProperty(path);
        if (p == null) { if (!quiet) Debug.Log("LOOKDEV missing prop " + path); return; }
        if (value is float f) p.floatValue = f;
        else if (value is int n) p.intValue = n;
        else if (value is bool b) p.boolValue = b;
        else if (value is Color c) p.colorValue = c;
        else if (value is Vector2 v2) p.vector2Value = v2;
        else if (value is Vector4 v4) p.vector4Value = v4;
        else if (value is string s) p.stringValue = s;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void Dump(SerializedObject so, string label)
    {
        var it = so.GetIterator();
        var sb = new System.Text.StringBuilder("LOOKDEV DUMP " + label + "\n");
        while (it.NextVisible(true))
            sb.Append(it.propertyPath).Append(" = ").Append(it.propertyType).Append("\n");
        Debug.Log(sb.ToString());
    }

    public static void SetupScene()
    {
        CreatePipeline();
        var s = LookAssets.Build();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.055f, 0.06f, 0.075f);
        RenderSettings.fog = false;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.035f;
        RenderSettings.fogColor = new Color(0.30f, 0.32f, 0.36f);

        // camera
        var camGo = new GameObject("Main Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.transform.position = new Vector3(1.6f, 1.65f, -4.2f);
        cam.transform.rotation = Quaternion.Euler(4f, -12f, 0f);
        cam.fieldOfView = 62f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 120f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.025f, 0.035f);
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        data.dithering = true;
        data.renderShadows = true;

        // room
        Box("Floor", new Vector3(0, -0.1f, 2f), new Vector3(10f, 0.2f, 14f), s.floorBefore, s.floor, true);
        Box("Ceiling", new Vector3(0, 4.2f, 2f), new Vector3(10f, 0.2f, 14f), s.wallBefore, s.wall, false);
        Box("WallL", new Vector3(-5f, 2f, 2f), new Vector3(0.2f, 4.2f, 14f), s.wallBefore, s.wall, true);
        Box("WallR", new Vector3(5f, 2f, 2f), new Vector3(0.2f, 4.2f, 14f), s.wallBefore, s.wall, true);
        Box("WallBack", new Vector3(0, 2f, 9f), new Vector3(10f, 4.2f, 0.2f), s.wallBefore, s.wall, true);
        // front wall with a window opening
        Box("FrontTop", new Vector3(0, 3.4f, -5f), new Vector3(10f, 1.4f, 0.2f), s.wallBefore, s.wall, true);
        Box("FrontL", new Vector3(-3.3f, 1.35f, -5f), new Vector3(3.4f, 2.7f, 0.2f), s.wallBefore, s.wall, true);
        Box("FrontR", new Vector3(3.3f, 1.35f, -5f), new Vector3(3.4f, 2.7f, 0.2f), s.wallBefore, s.wall, true);

        // pillars + props
        for (int i = 0; i < 3; i++)
        {
            Cyl("Pillar" + i, new Vector3(-3.2f, 2f, -1f + i * 3.6f), 0.42f, 4f, s.pillar, s.wallBefore);
            Cyl("PillarR" + i, new Vector3(3.2f, 2f, -1f + i * 3.6f), 0.42f, 4f, s.pillar, s.wallBefore);
        }
        BoxRot("Crate1", new Vector3(1.9f, 0.55f, 0.6f), new Vector3(1.1f, 1.1f, 1.1f), s.crateBefore, s.crate, Quaternion.Euler(0, 18, 0));
        BoxRot("Crate2", new Vector3(2.6f, 0.35f, 1.7f), new Vector3(0.7f, 0.7f, 0.7f), s.crateBefore, s.crate, Quaternion.Euler(0, -32, 0));
        BoxRot("Crate3", new Vector3(1.9f, 1.45f, 0.62f), new Vector3(0.8f, 0.8f, 0.8f), s.crateBefore, s.crate, Quaternion.Euler(0, 6, 0));
        Cyl("Barrel", new Vector3(-2.3f, 0.6f, 3.4f), 0.55f, 1.2f, s.metal, s.crateBefore);
        Cyl("Pipe", new Vector3(4.5f, 3.2f, 2f), 0.16f, 12f, s.metal, s.wallBefore, Quaternion.Euler(90, 0, 0));

        // emissive strip + fixtures
        var strip = Box("Strip", new Vector3(0, 3.75f, 2f), new Vector3(0.35f, 0.08f, 7f), s.emissive, s.emissive, false);
        strip.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // lights
        var sun = new GameObject("Sun");
        var sl = sun.AddComponent<Light>();
        sl.type = LightType.Directional;
        sl.color = new Color(1f, 0.86f, 0.68f);
        sl.intensity = 3.2f;
        sl.shadows = LightShadows.Soft;
        sl.shadowStrength = 0.92f;
        sun.transform.rotation = Quaternion.Euler(28f, 152f, 0f);
        sun.transform.position = new Vector3(-3f, 4f, -8f);

        AddSpot("SpotWarm", new Vector3(-2.4f, 3.9f, 1.4f), new Color(1f, 0.72f, 0.42f), 9f, 8f, 62f);
        AddSpot("SpotCool", new Vector3(3.4f, 3.9f, 5.2f), new Color(0.45f, 0.62f, 1f), 7f, 9f, 55f);
        AddPoint("StripFill", new Vector3(0, 3.5f, 2f), new Color(1f, 0.78f, 0.5f), 5f, 9f);

        // reflection probe for metals
        var rp = new GameObject("ReflectionProbe").AddComponent<ReflectionProbe>();
        rp.transform.position = new Vector3(0, 2f, 2f);
        rp.size = new Vector3(10f, 4.2f, 14f);
        rp.resolution = 128;
        rp.hdr = true;
        rp.mode = ReflectionProbeMode.Realtime;
        rp.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        rp.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;

        // volume
        var volGo = new GameObject("PostVolume");
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 1f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, Dir + "/Look.asset");
        vol.sharedProfile = profile;
        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(1.05f); bloom.intensity.Override(0.55f); bloom.scatter.Override(0.72f);
        bloom.tint.Override(new Color(1f, 0.93f, 0.85f)); bloom.highQualityFiltering.Override(false);
        var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
        var ca = profile.Add<ColorAdjustments>(true);
        ca.postExposure.Override(0.15f); ca.contrast.Override(14f); ca.saturation.Override(10f);
        ca.colorFilter.Override(new Color(0.98f, 1f, 1.04f));
        var wb = profile.Add<WhiteBalance>(true); wb.temperature.Override(8f); wb.tint.Override(3f);
        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.30f); vig.smoothness.Override(0.45f); vig.color.Override(Color.black);
        var grain = profile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Medium3); grain.intensity.Override(0.28f); grain.response.Override(0.75f);
        var split = profile.Add<SplitToning>(true);
        split.shadows.Override(new Color(0.15f, 0.22f, 0.35f)); split.highlights.Override(new Color(1f, 0.85f, 0.65f)); split.balance.Override(-10f);

        // SSAO renderer feature
        var ssaoType = System.Type.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion, Unity.RenderPipelines.Universal.Runtime");
        if (ssaoType == null) ssaoType = System.Type.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion, Unity.RenderPipelines.Universal.Editor");
        if (ssaoType == null)
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                foreach (var t in asm.GetTypes())
                    if (t.Name == "ScreenSpaceAmbientOcclusion" && typeof(ScriptableRendererFeature).IsAssignableFrom(t)) { ssaoType = t; break; }
        if (ssaoType != null)
        {
            var so = AddFeature(ssaoType);
            if (so != null) Dump(so, "SSAO");
        }
        else Debug.Log("LOOKDEV SSAO type not found");

        var capGo = new GameObject("Capture");
        var cap = capGo.AddComponent<LookCapture>();
        cap.ssao = lastFeature;
        EditorSceneManager.SaveScene(scene, Dir + "/Look.unity");
        AssetDatabase.SaveAssets();
        Debug.Log("LOOKDEV scene built, objects=" + Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length);
    }

    static void AddSpot(string name, Vector3 pos, Color c, float intensity, float range, float angle)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        var l = go.AddComponent<Light>();
        l.type = LightType.Spot; l.color = c; l.intensity = intensity; l.range = range; l.spotAngle = angle;
        l.shadows = LightShadows.Soft; l.shadowStrength = 0.85f;
    }

    static void AddPoint(string name, Vector3 pos, Color c, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range;
        l.shadows = LightShadows.None;
    }

    static GameObject Box(string name, Vector3 pos, Vector3 size, Material before, Material after, bool shadow)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = pos;
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = after;
        r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        var sw = go.AddComponent<LookSwap>(); sw.before = before; sw.after = after;
        return go;
    }

    static void BoxRot(string name, Vector3 pos, Vector3 size, Material before, Material after, Quaternion rot)
    {
        var go = Box(name, pos, size, before, after, true);
        go.transform.rotation = rot;
    }

    static void Cyl(string name, Vector3 pos, float radius, float height, Material after, Material before, Quaternion? rot = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.position = pos;
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        if (rot.HasValue) go.transform.rotation = rot.Value;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = after;
        var sw = go.AddComponent<LookSwap>(); sw.before = before; sw.after = after;
    }
}

