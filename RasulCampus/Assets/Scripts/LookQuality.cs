using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// What Low, Medium and High change in the picture. Works on the copy of the render settings that GameSettings makes, and overrides its numbers.
/// Also lights only the lamps near the viewer, because every lamp costs time on every lit pixel.
public class LookQuality : MonoBehaviour
{
    public DayNight day;
    public ScriptableRendererFeature contactShade;
    public Terrain ground;

    /// The one number to turn down if grass is too slow: .7 draws 70 % of the tufts to 70 % of the distance, about a third of the work.
    const float Lawn = 1;
    // index 0 Low, 1 Medium, 2 High; distances in metres
    static readonly float[] Scale = { .62f, .78f, 1 }, Shadow = { 35, 60, 100 }, Lod = { .7f, 1.15f, 1.7f }, Grass = { 0, 16, 22 }, Thick = { 0, .6f, 1 }, Painted = { 40, 80, 200 }, Lamps = { 45, 70, 105 };
    static readonly int[] Coarse = { 2, 1, 0 };      // how often the size of every picture is halved
    static readonly int PlainId = Shader.PropertyToID("_RasulPlain"), GrassId = Shader.PropertyToID("_RasulGrass");
    int shown = -1; float look; float[] power;

    void OnDisable()
    {   // shared assets and later scenes get the built values back
        if (contactShade) contactShade.SetActive(true); QualitySettings.globalTextureMipmapLimit = 0;
        Shader.SetGlobalFloat(PlainId, 0); Shader.SetGlobalFloat(GrassId, 0); shown = -1;
        if (power != null && day) for (int i = 0; i < day.lamps.Length && i < power.Length; i++) if (day.lamps[i]) day.lamps[i].intensity = power[i];
        power = null;
    }

    void LateUpdate()
    {
        int q = Mathf.Clamp(GameSettings.Quality, 0, 2);
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp && rp.name == "Render settings in use" && (q != shown || rp.shadowDistance != Shadow[q]))
        { rp.renderScale = Scale[q]; rp.shadowDistance = Shadow[q]; rp.msaaSampleCount = q == 0 ? 1 : 2; QualitySettings.lodBias = Lod[q]; }
        if (q != shown)
        {
            shown = q; QualitySettings.globalTextureMipmapLimit = Coarse[q]; if (contactShade) contactShade.SetActive(q == 2); Shader.SetGlobalFloat(PlainId, q == 0 ? 1 : 0); Shader.SetGlobalFloat(GrassId, Grass[q] * Lawn);
            if (ground) { ground.detailObjectDistance = Grass[q] * Lawn; ground.detailObjectDensity = Thick[q] * Lawn; ground.basemapDistance = Painted[q]; }
        }
        if (Time.unscaledTime > look) { look = Time.unscaledTime + .1f; Light(Lamps[q]); }
    }

    /// Lamps fade out over the last quarter of the distance, so none is seen switching.
    void Light(float far)
    {
        var cam = Camera.main; if (!cam || !day || day.lamps == null) return; var at = cam.transform.position; var lamps = day.lamps;
        if (power == null) { power = new float[lamps.Length]; for (int i = 0; i < lamps.Length; i++) if (lamps[i]) power[i] = lamps[i].intensity; }
        for (int i = 0; i < lamps.Length && i < power.Length; i++)
        {
            var l = lamps[i]; if (!l) continue; float share = day.Dark ? Mathf.Clamp01((far - Vector3.Distance(at, l.transform.position)) / (far * .25f)) : 0; bool on = share > 0;
            if (on) l.intensity = power[i] * share; if (l.enabled != on) l.enabled = on;
        }
    }
}
