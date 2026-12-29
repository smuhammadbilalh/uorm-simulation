using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Renderer options, sky, reflections, colour grading and lamps for a clear Punjab winter day.
public static class LookLight
{
    static void Set(SerializedObject s, string path, float v)
    {
        var p = s.FindProperty(path); if (p == null) { Debug.LogWarning("LOOK setting not found: " + path); return; }
        if (p.propertyType == SerializedPropertyType.Float) p.floatValue = v; else if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v > 0; else p.intValue = (int)v;
    }

    public static ScriptableRendererFeature ContactShade;
    /// Soft contact shade in corners, at half resolution. LookQuality keeps it for High only.
    public static void Renderer(UniversalRendererData rd)
    {
        var f = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>(); f.name = "Contact shade"; ContactShade = f; AssetDatabase.AddObjectToAsset(f, rd); var s = new SerializedObject(f);
        Set(s, "m_Settings.AOMethod", 1); Set(s, "m_Settings.Downsample", 1); Set(s, "m_Settings.AfterOpaque", 1); Set(s, "m_Settings.Source", 0); Set(s, "m_Settings.NormalSamples", 0);
        Set(s, "m_Settings.Intensity", .7f); Set(s, "m_Settings.DirectLightingStrength", .25f); Set(s, "m_Settings.Radius", .3f); Set(s, "m_Settings.Samples", 1); Set(s, "m_Settings.BlurQuality", 0); Set(s, "m_Settings.Falloff", 40);
        s.ApplyModifiedPropertiesWithoutUndo(); rd.rendererFeatures.Add(f); rd.copyDepthMode = CopyDepthMode.AfterOpaques; EditorUtility.SetDirty(rd);
        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out _, out long id)) return;
        var r = new SerializedObject(rd); var map = r.FindProperty("m_RendererFeatureMap"); if (map != null) { map.arraySize = 1; map.GetArrayElementAtIndex(0).longValue = id; r.ApplyModifiedPropertiesWithoutUndo(); }
    }
    public static void Pipeline(UniversalRenderPipelineAsset rp)
    { var s = new SerializedObject(rp); Set(s, "m_SoftShadowsSupported", 1); Set(s, "m_SoftShadowQuality", 1); s.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(rp); }

    public static Material Sky()
    {
        Material m; var own = Kit.Own("Rasul/Sky", Kit.SkyShader);
        if (own) { m = new Material(own); m.SetTexture("_Clouds", Kit.Load("clouds")); m.SetFloat("_CloudCover", .42f); var day = LookPhoto.Sky("qwantani_morning_puresky"); var dusk = LookPhoto.Sky("qwantani_sunset_puresky"); if (day && dusk) { m.SetTexture("_Day", day); m.SetTexture("_Dusk", dusk); m.SetFloat("_HasPhoto", 1); } }
        else { m = new Material(Shader.Find("Skybox/Panoramic")); m.SetTexture("_MainTex", Kit.Load("sky")); m.SetFloat("_Mapping", 1); m.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT"); }
        AssetDatabase.CreateAsset(m, "Assets/Generated/Materials/Sky.mat"); Debug.Log("LOOK sky shader: " + m.shader.name);
        RenderSettings.skybox = m; RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; return m;      // density: DayNight, by weather
    }

    /// Small picture of sky and land for reflections. Used in editor stills, and in the app until the real probe has rendered.
    public static void Reflections()
    {
        const int N = 32; var c = new Cubemap(N, TextureFormat.RGBAHalf, true) { name = "Reflection" }; Color haze = new Color(.83f, .87f, .90f).linear, blue = new Color(.24f, .47f, .80f).linear, land = new Color(.40f, .37f, .28f).linear;
        for (int f = 0; f < 6; f++)
        {
            var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = (x + .5f) / N * 2 - 1, v = (y + .5f) / N * 2 - 1, up = (f == 2 ? 1 : f == 3 ? -1 : -v) / Mathf.Sqrt(1 + u * u + v * v);
                px[y * N + x] = up > 0 ? Color.Lerp(haze, blue, 1 - Mathf.Exp(-up * 3.4f)) : Color.Lerp(haze, land, Mathf.Clamp01(-up * 6));
            }
            c.SetPixels(px, (CubemapFace)f);
        }
        c.Apply(true); AssetDatabase.CreateAsset(c, "Assets/Generated/Reflection.asset"); RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = c;
    }

    public static VolumeProfile Grade()
    {
        var look = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(look, "Assets/Generated/Look.asset"); T Fx<T>() where T : VolumeComponent { var c = look.Add<T>(); AssetDatabase.AddObjectToAsset(c, look); return c; }
        Fx<Tonemapping>().mode.Override(TonemappingMode.ACES); var bl = Fx<Bloom>(); bl.intensity.Override(.36f); bl.threshold.Override(1.15f); bl.scatter.Override(.70f); bl.downscale.Override(BloomDownscaleMode.Quarter); bl.maxIterations.Override(4);
        var ca = Fx<ColorAdjustments>(); ca.postExposure.Override(.35f); ca.contrast.Override(8); ca.saturation.Override(3); Fx<WhiteBalance>().temperature.Override(5); Fx<Vignette>().intensity.Override(.15f);
        EditorUtility.SetDirty(look); return look;
    }

    /// Warm lamp. Street lamps shine down and leave a pool of light; the others shine all round.
    public static Light Lamp(Vector3 p, bool street, int i)
    {
        var l = new GameObject("Lamp " + i).AddComponent<Light>(); l.transform.position = p; l.color = new Color(1, .78f, .50f); l.shadows = LightShadows.None; l.enabled = false;
        if (street) { l.type = LightType.Spot; l.transform.rotation = Quaternion.Euler(90, 0, 0); l.spotAngle = 138; l.innerSpotAngle = 60; l.range = 24; l.intensity = 160; }
        else { l.type = LightType.Point; l.range = 30; l.intensity = 105; }
        return l;
    }
}
