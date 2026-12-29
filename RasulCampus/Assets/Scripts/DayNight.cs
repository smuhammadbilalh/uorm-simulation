using UnityEngine;

/// Moves the sun, colours sky, haze and shade, and switches the lamps on after dark.
public class DayNight : MonoBehaviour
{
    public static readonly Color Haze = new(.84f, .88f, .90f);   // horizon colour of the picture used by the fallback sky
    public Light sun;
    public Material skybox;
    public Material[] lampMaterials;
    public Material poolMaterial;      // light on the ground round the low lamp posts
    public Light[] lamps;
    public ReflectionProbe probe;
    [Range(0, 24)] public float hour = 10f;
    float shown = -1, settle = .1f, probed = -9;
    /// True after dark, when the lamps are on.
    public bool Dark { get; private set; }
    static readonly int NightId = Shader.PropertyToID("_RasulNight"), WetId = Shader.PropertyToID("_RasulWet"), RainId = Shader.PropertyToID("_RasulRain");   // read by our shaders

    void Update()
    {
        if (!Mathf.Approximately(shown, hour)) { bool jump = Mathf.Abs(shown - hour) > .02f; Apply(); if (jump) settle = .3f; else if (settle <= 0 && Mathf.Abs(hour - probed) > .4f) settle = .05f; }      // a slowly moving clock renews reflections now and then
        // refresh reflections once the time slider stops moving
        if (settle > 0 && (settle -= Time.deltaTime) <= 0 && probe) { probed = hour; probe.enabled = true; probe.RenderProbe(); }
    }

    static Color C(float r, float g, float b) => new(r, g, b);
    /// Blend of night, sunset and full day.
    static Color Mix(Color night, Color dusk, Color noon, float day, float low) => Color.Lerp(night, Color.Lerp(noon, dusk, low), day);

    /// The same colour under rain cloud, by day and by night.
    static Color Dull(Color c, Color greyDay, Color greyNight, float cloud, float day) => Color.Lerp(c, Color.Lerp(greyNight, greyDay, day), cloud);

    public void Apply()
    {
        shown = hour;
        float height = Mathf.Sin((hour - 6f) / 12f * Mathf.PI);          // 1 at noon, below 0 at night
        float day = Mathf.Clamp01(height * 3f + .15f), low = 1f - Mathf.Clamp01(height * 1.8f), dark = Mathf.InverseLerp(.12f, -.10f, height);
        bool night = height < .05f; Dark = night;
        sun.transform.rotation = night ? Quaternion.Euler(50, 200, 0)
            : Quaternion.Euler(Mathf.Max(6f, height * 58f), Mathf.Lerp(275f, 445f, (hour - 6f) / 12f), 0);
        float cloud = Weather.Cloud, haze = Weather.Haze, sky = Mathf.Clamp01(height * 4 + .55f);       // 0 to 1. The sky lights the shade long after the sun is low
        // golden near the horizon, white-warm at noon; cloud takes the colour and most of the strength away
        var gold = Color.Lerp(C(1f, .72f, .42f), C(1f, .50f, .20f), Mathf.Clamp01(1 - height * 4));
        sun.color = Color.Lerp(night ? C(.58f, .68f, 1f) : Color.Lerp(C(1f, .94f, .82f), gold, low), night ? C(.6f, .65f, .8f) : C(.86f, .90f, .95f), cloud);
        sun.intensity = (night ? .95f : Mathf.Lerp(.8f, 2.5f, day) + .5f * low * day) * (1 - .82f * cloud) * (1 - .22f * haze); sun.shadowStrength = Mathf.Lerp(.95f, .55f, Mathf.Max(cloud, haze * .5f));
        RenderSettings.ambientSkyColor = Dull(Mix(C(.25f, .32f, .52f), C(.56f, .60f, .76f), C(.56f, .69f, .88f), sky, low), C(.60f, .65f, .70f), C(.16f, .19f, .27f), cloud, sky);
        RenderSettings.ambientEquatorColor = Dull(Mix(C(.21f, .25f, .38f), C(.66f, .54f, .48f), C(.54f, .57f, .59f), sky, low), C(.50f, .53f, .56f), C(.13f, .15f, .21f), cloud, sky);
        RenderSettings.ambientGroundColor = Dull(Mix(C(.09f, .095f, .13f), C(.44f, .34f, .27f), C(.44f, .39f, .30f), sky, low), C(.33f, .33f, .32f), C(.05f, .055f, .07f), cloud, sky);
        RenderSettings.reflectionIntensity = Mathf.Lerp(.14f, 1, day) * (1 - .25f * cloud); RenderSettings.fogDensity = .00108f + .0021f * haze;
        Shader.SetGlobalFloat(NightId, Mathf.Max(Mathf.InverseLerp(.2f, 0, height), cloud * .35f)); Shader.SetGlobalFloat(WetId, Weather.Wet); Shader.SetGlobalFloat(RainId, Weather.Rain);

        if (skybox && skybox.HasProperty("_Zenith"))
        {   // the sky takes its horizon from the fog colour, so land fades into sky
            RenderSettings.fogColor = Dull(Color.Lerp(Mix(C(.13f, .16f, .27f), C(.97f, .70f, .46f), C(.80f, .86f, .91f), day, low), Mix(C(.12f, .135f, .20f), C(.90f, .72f, .55f), C(.86f, .86f, .83f), day, low), haze), C(.62f, .66f, .70f), C(.09f, .105f, .15f), cloud, day);
            skybox.SetColor("_Zenith", Dull(Color.Lerp(Mix(C(.05f, .075f, .19f), C(.25f, .35f, .62f), C(.17f, .40f, .77f), day, low), Mix(C(.05f, .065f, .13f), C(.42f, .42f, .52f), C(.47f, .60f, .76f), day, low), haze), C(.46f, .51f, .57f), C(.055f, .065f, .10f), cloud, day));
            skybox.SetColor("_CloudLit", Dull(Mix(C(.13f, .15f, .24f), C(1f, .70f, .50f), C(1f, .99f, .97f), day, low), C(.56f, .60f, .65f), C(.075f, .085f, .12f), cloud, day));
            skybox.SetColor("_SunColor", night ? Color.black : Color.Lerp(C(1f, .92f, .78f), gold, low) * (1 - .97f * cloud) * (1 - .35f * haze)); skybox.SetFloat("_CloudCover", Mathf.Lerp(Mathf.Lerp(.42f, .30f, haze), 1.05f, cloud));
            // photographed skies: strongest while the sun is low, as it was when they were taken; they fade out below the horizon and under cloud
            var real = Quaternion.Euler(Mathf.Max(2, height * 58), Mathf.Lerp(275f, 445f, (hour - 6f) / 12f), 0); skybox.SetVector("_SunAt", -(real * Vector3.forward)); skybox.SetFloat("_Evening", Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, .85f, low)));
            if (skybox.HasProperty("_HasPhoto")) skybox.SetFloat("_Photo", skybox.GetFloat("_HasPhoto") * Mathf.InverseLerp(-.12f, .10f, height) * Mathf.Lerp(.9f, .4f, Mathf.InverseLerp(.4f, 1, height)) * (1 - cloud) * (1 - .5f * haze));
            Vector4 toLight = -sun.transform.forward, away = new(0, -1, 0, 0); skybox.SetVector("_SunDir", night ? away : toLight); skybox.SetVector("_MoonDir", night ? toLight : away); skybox.SetFloat("_Night", dark);
        }
        else
        {
            float exposure = Mathf.Lerp(.03f, 1.1f, day); var tint = Color.Lerp(C(.36f, .44f, .62f), Color.Lerp(C(.5f, .5f, .5f), C(.60f, .47f, .38f), low), day);
            if (skybox) { skybox.SetFloat("_Exposure", exposure); skybox.SetColor("_Tint", tint); }
            // fog takes the exact colour of the horizon, so land fades into sky
            var fog = Haze.linear * tint.linear * (4.59f * exposure); fog.a = 1; RenderSettings.fogColor = fog.gamma;
        }
        foreach (var m in lampMaterials) if (m) m.SetColor("_EmissionColor", night ? C(1f, .78f, .45f) * 4f : Color.black);
        if (poolMaterial) poolMaterial.SetColor("_BaseColor", night ? new Color(1f, .74f, .42f, .34f) : new Color(0, 0, 0, 0));
        foreach (var l in lamps) if (l) l.enabled = night && (!Application.isPlaying || l.enabled);      // in the app LookQuality lights the near ones
        // the editor never finishes a real-time probe between two stills; without it the sky picture is reflected instead of black
        if (!Application.isPlaying && probe) probe.enabled = false;
    }
}
