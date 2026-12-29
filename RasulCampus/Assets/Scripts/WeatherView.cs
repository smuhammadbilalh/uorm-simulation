using UnityEngine;
using UnityEngine.Rendering;

/// Shows the weather: falling rain with sound round the camera, darker wet earth, and light that follows the clouds.
public class WeatherView : MonoBehaviour
{
    public DayNight day;
    public Material rain;
    public Terrain ground;

    ParticleSystem drops, splashes; AudioSource sound; float look, floor; bool covered, soaked; Vector4[] dry;

    void OnDisable() { if (soaked) Soak(false); }     // shared assets get their own values back

    void Update()
    {
        if (Weather.Step(Time.deltaTime) && day) day.Apply();
        if (soaked != Weather.Wet > .5f) Soak(!soaked);
        if (Weather.Rain > 0) Fall(); else if (drops && drops.gameObject.activeSelf) Show(false);
    }

    /// Earth and grass go darker when wet. Done once per change, because the terrain redraws its distant picture.
    void Soak(bool wet)
    {
        soaked = wet; if (!ground || !ground.terrainData) return; var layers = ground.terrainData.terrainLayers;
        if (dry == null) { dry = new Vector4[layers.Length]; for (int i = 0; i < layers.Length; i++) dry[i] = layers[i].diffuseRemapMax; }
        for (int i = 0; i < layers.Length && i < dry.Length; i++) { var d = dry[i]; layers[i].diffuseRemapMax = wet ? new Vector4(d.x * .62f, d.y * .62f, d.z * .62f, d.w) : d; }
    }

    void Show(bool on) { drops.gameObject.SetActive(on); splashes.gameObject.SetActive(on); if (!on) sound.Stop(); else if (!sound.isPlaying) sound.Play(); }

    void Fall()
    {
        var cam = Camera.main; if (!cam) return; if (!drops) Make(); var at = cam.transform.position;
        if (at.y < -50) { if (drops.gameObject.activeSelf) Show(false); return; }       // rooms are built far below the campus
        if (!drops.gameObject.activeSelf) Show(true);
        if (Time.time > look)
        {
            look = Time.time + .25f; covered = Physics.Raycast(at, Vector3.up, 40, ~0, QueryTriggerInteraction.Ignore);
            floor = Physics.Raycast(at, Vector3.down, out var h, 60, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : at.y - 60;
        }
        // under a roof the rain is moved out in front of the viewer
        var ahead = cam.transform.forward; ahead.y = 0; ahead = ahead.normalized * (covered ? 20 : 5);
        drops.transform.position = at + ahead + Vector3.up * 9; splashes.transform.position = new Vector3(at.x + ahead.x, floor + .05f, at.z + ahead.z);
        float share = GameSettings.Quality == 0 ? .3f : GameSettings.Quality == 1 ? .6f : 1; var e = drops.emission; e.rateOverTime = 1500 * share * Weather.Rain; var s = splashes.emission; s.rateOverTime = at.y - floor > 12 ? 0 : 420 * share * Weather.Rain;
        // lit by the sky, so it does not glow at night
        float bright = Mathf.Clamp01(RenderSettings.ambientSkyColor.grayscale * 1.5f); var m = drops.main; m.startColor = new Color(bright, bright, bright, 1); var n = splashes.main; n.startColor = new Color(bright, bright, bright, .8f);
        sound.volume = Mathf.MoveTowards(sound.volume, Weather.Rain * (covered ? .16f : .30f), Time.deltaTime * .3f);
    }

    ParticleSystem Particles(string name)
    {
        var g = new GameObject(name); g.transform.SetParent(transform, false); g.SetActive(false); var p = g.AddComponent<ParticleSystem>(); var m = p.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.loop = true;
        var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = rain; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; var s = p.shape; s.shapeType = ParticleSystemShapeType.Box; return p;
    }

    void Make()
    {
        drops = Particles("Rain"); var m = drops.main; m.startLifetime = .85f; m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(.010f, .022f); m.maxParticles = 1600;
        var s = drops.shape; s.scale = new Vector3(26, 3, 26); var v = drops.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(-1.2f, -.8f); v.y = new ParticleSystem.MinMaxCurve(-16, -13); v.z = new ParticleSystem.MinMaxCurve(-.5f, -.2f);
        var r = drops.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .045f; r.lengthScale = 1; r.maxParticleSize = 1;

        splashes = Particles("Rain on the ground"); m = splashes.main; m.startLifetime = .16f; m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(.03f, .09f); m.maxParticles = 160; s = splashes.shape; s.scale = new Vector3(16, .02f, 16);

        // steady rush of rain: filtered noise, its end blended into its start so the loop has no click
        const int Rate = 22050, N = Rate * 3, Join = 4000; var random = new System.Random(4); var d = new float[N + Join]; float low = 0, slow = 0;
        for (int i = 0; i < d.Length; i++) { float w = (float)random.NextDouble() * 2 - 1; low += (w - low) * .38f; slow += (w - slow) * .03f; d[i] = (low - slow) * .55f + slow * .6f; }
        for (int i = 0; i < Join; i++) { float t = i / (float)Join; d[i] = d[i] * Mathf.Sqrt(t) + d[N + i] * Mathf.Sqrt(1 - t); }
        var loop = new float[N]; System.Array.Copy(d, loop, N); var clip = AudioClip.Create("Rain", N, 1, Rate, false); clip.SetData(loop, 0);
        sound = gameObject.AddComponent<AudioSource>(); sound.clip = clip; sound.loop = true; sound.spatialBlend = 0; sound.volume = 0; sound.playOnAwake = false;
    }
}
