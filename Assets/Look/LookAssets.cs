using System.Collections.Generic;
using UnityEngine;

// Procedural PBR textures + materials so the sandbox needs no downloads.
public static class LookAssets
{
    static System.Random rng = new System.Random(1234);

    static float Hash(int x, int y, int s)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + s * 1274126177;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0x7fffffff) / (float)0x7fffffff;
        }
    }

    static float Noise(float x, float y, int s)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float xf = x - xi, yf = y - yi;
        float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
        float a = Hash(xi, yi, s), b = Hash(xi + 1, yi, s), c = Hash(xi, yi + 1, s), d = Hash(xi + 1, yi + 1, s);
        return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
    }

    static float Fbm(float x, float y, int oct, int s)
    {
        float sum = 0, amp = 0.5f, f = 1;
        for (int i = 0; i < oct; i++) { sum += amp * Noise(x * f, y * f, s + i); f *= 2; amp *= 0.5f; }
        return sum;
    }

    // height in 0..1, tiles seamlessly because we sample on a torus
    static float[] Height(int size, float scale, int oct, int seed)
    {
        var h = new float[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float a = Mathf.PI * 2;
                float nx = Mathf.Cos(u * a) * scale / 6.283f, ny = Mathf.Sin(u * a) * scale / 6.283f;
                float nz = Mathf.Cos(v * a) * scale / 6.283f, nw = Mathf.Sin(v * a) * scale / 6.283f;
                h[y * size + x] = Fbm(nx + nz * 3.1f, ny + nw * 3.1f, oct, seed);
            }
        return h;
    }

    static Texture2D MakeAlbedo(int size, float[] h, Color a, Color b, float contrast)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
        var px = new Color32[size * size];
        for (int i = 0; i < px.Length; i++)
        {
            float v = Mathf.Clamp01((h[i] - 0.5f) * contrast + 0.5f);
            var c = Color.Lerp(a, b, v);
            px[i] = c;
        }
        t.SetPixels32(px); t.Apply(true); t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 4;
        return t;
    }

    static Texture2D MakeNormal(int size, float[] h, float strength)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float hl = h[y * size + ((x - 1 + size) % size)], hr = h[y * size + ((x + 1) % size)];
                float hd = h[((y - 1 + size) % size) * size + x], hu = h[((y + 1) % size) * size + x];
                var n = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;
                px[y * size + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255), (byte)((n.z * 0.5f + 0.5f) * 255), 255);
            }
        t.SetPixels32(px); t.Apply(true); t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 4;
        return t;
    }

    static Texture2D MakeRough(int size, float[] h, float lo, float hi)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        var px = new Color32[size * size];
        for (int i = 0; i < px.Length; i++)
        {
            float v = Mathf.Lerp(lo, hi, h[i]);
            var c = new Color(v, v, v, 1f);
            px[i] = c;
        }
        t.SetPixels32(px); t.Apply(true); t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 4;
        return t;
    }

    public static Material Lit(string name, Color tint, float metallic, float smoothness,
                               Texture2D albedo, Texture2D normal, Texture2D rough, float normalScale, Vector2 tiling)
    {
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        var m = new Material(sh) { name = name };
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        if (albedo) { m.SetTexture("_BaseMap", albedo); m.SetTextureScale("_BaseMap", tiling); }
        if (normal) { m.SetTexture("_BumpMap", normal); m.SetTextureScale("_BumpMap", tiling); m.SetFloat("_BumpScale", normalScale); m.EnableKeyword("_NORMALMAP"); }
        if (rough) { m.SetTexture("_MetallicGlossMap", rough); m.SetTextureScale("_MetallicGlossMap", tiling); m.SetFloat("_SmoothnessTextureChannel", 0); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
        return m;
    }

    public static Material Flat(string name, Color tint, float metallic, float smoothness)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        return m;
    }

    public static Material Emissive(string name, Color color, float intensity)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", color);
        m.SetColor("_EmissionColor", color * intensity);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        return m;
    }

    public struct Set
    {
        public Material floor, wall, pillar, crate, metal, emissive, floorBefore, wallBefore, crateBefore;
        public Texture2D concreteA, concreteN, concreteR, metalA, metalN, metalR, crateA, crateN, crateR;
    }

    public static Set Build()
    {
        var s = new Set();
        int S = 256;
        var ch = Height(S, 9f, 5, 11);
        s.concreteA = MakeAlbedo(S, ch, new Color(0.30f, 0.30f, 0.31f), new Color(0.62f, 0.61f, 0.58f), 1.6f);
        s.concreteN = MakeNormal(S, ch, 2.2f);
        s.concreteR = MakeRough(S, ch, 0.30f, 0.85f);

        var mh = Height(S, 7f, 4, 23);
        s.metalA = MakeAlbedo(S, mh, new Color(0.22f, 0.23f, 0.25f), new Color(0.45f, 0.46f, 0.47f), 1.2f);
        s.metalN = MakeNormal(S, mh, 1.2f);
        s.metalR = MakeRough(S, mh, 0.15f, 0.45f);

        var kh = Height(S, 5f, 5, 37);
        s.crateA = MakeAlbedo(S, kh, new Color(0.34f, 0.24f, 0.14f), new Color(0.55f, 0.42f, 0.26f), 1.9f);
        s.crateN = MakeNormal(S, kh, 1.6f);
        s.crateR = MakeRough(S, kh, 0.45f, 0.80f);

        s.floor = Lit("Floor", new Color(0.72f, 0.72f, 0.74f), 0.0f, 0.45f, s.concreteA, s.concreteN, s.concreteR, 1.0f, new Vector2(6, 6));
        s.wall = Lit("Wall", new Color(0.62f, 0.61f, 0.60f), 0.0f, 0.20f, s.concreteA, s.concreteN, s.concreteR, 1.4f, new Vector2(3, 2));
        s.pillar = Lit("Pillar", new Color(0.55f, 0.55f, 0.57f), 0.0f, 0.35f, s.concreteA, s.concreteN, s.concreteR, 1.2f, new Vector2(2, 2));
        s.crate = Lit("Crate", new Color(0.85f, 0.78f, 0.70f), 0.0f, 0.30f, s.crateA, s.crateN, s.crateR, 1.2f, new Vector2(1, 1));
        s.metal = Lit("Metal", new Color(0.85f, 0.85f, 0.88f), 1.0f, 0.55f, s.metalA, s.metalN, s.metalR, 1.0f, new Vector2(2, 4));
        s.emissive = Emissive("Strip", new Color(1.0f, 0.72f, 0.38f), 6f);

        s.floorBefore = Flat("FloorBefore", new Color(0.42f, 0.42f, 0.42f), 0.0f, 0.1f);
        s.wallBefore = Flat("WallBefore", new Color(0.55f, 0.55f, 0.55f), 0.0f, 0.1f);
        s.crateBefore = Flat("CrateBefore", new Color(0.45f, 0.38f, 0.30f), 0.0f, 0.1f);
        return s;
    }
}
