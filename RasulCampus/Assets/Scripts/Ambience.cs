using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// Everything the visitor hears apart from cars: wind, leaves, birds, crickets, far-off village, fountain, rooms and footsteps.
/// All of it is worked out by AmbienceSounds on a worker thread at the start. Placed by LifeBuilder. GameSettings holds the master volume.
public class Ambience : MonoBehaviour
{
    public Vector3 fountain;
    /// x and z of every tree on the campus, with its height in y.
    public Vector3[] trees = new Vector3[0];

    enum Bed { Wind, Leaves, Far, Crickets, Chorus, Fountain, Room }
    enum Ground { Paving, Grass, Dirt, Indoor }
    const int Beds = 7;
    readonly AudioSource[] beds = new AudioSource[Beds]; readonly float[] level = new float[Beds], want = new float[Beds];
    readonly AudioSource[] voices = new AudioSource[5]; AudioSource left, right; AudioLowPassFilter wall; float cutoff = 22000;
    readonly Dictionary<string, AudioClip[]> clips = new(); Task<List<AmbienceSounds.Sound>> work; int made;
    Explorer visitor; CharacterController body; DayNight sky; readonly System.Random rnd = new(5);
    float nextCall = 2, nextLook, leafy, phase, lastPhase, airTime; Vector3 lastAt, tree; int lastStep; bool other;
    float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

    void Awake()
    {
        visitor = FindFirstObjectByType<Explorer>(); sky = FindFirstObjectByType<DayNight>(); if (visitor) body = visitor.GetComponent<CharacterController>();
        var outside = Child("Outside sound");
        for (int i = 0; i < Beds; i++)
        {
            var bed = (Bed)i; var on = bed == Bed.Fountain || bed == Bed.Room ? Child(bed + " sound") : outside; var s = beds[i] = on.AddComponent<AudioSource>();
            s.loop = true; s.playOnAwake = false; s.volume = 0; s.dopplerLevel = 0; s.priority = 60; s.spatialBlend = 0;
        }
        wall = outside.AddComponent<AudioLowPassFilter>(); wall.enabled = false;
        var f = beds[(int)Bed.Fountain]; f.transform.position = fountain; f.spatialBlend = 1; f.rolloffMode = AudioRolloffMode.Custom; f.maxDistance = 75; f.spread = 70;
        f.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.09f, .8f), new Keyframe(.25f, .34f), new Keyframe(.55f, .09f), new Keyframe(1, 0)));
        for (int i = 0; i < voices.Length; i++)
        {
            var s = voices[i] = Child("Bird voice").AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 1; s.dopplerLevel = 0; s.minDistance = 9; s.maxDistance = 140; s.rolloffMode = AudioRolloffMode.Logarithmic; s.spread = 25;
        }
        left = Foot(); right = Foot();
        work = Task.Run(AmbienceSounds.All);
    }
    GameObject Child(string n) { var g = new GameObject(n); g.transform.SetParent(transform, false); return g; }
    AudioSource Foot() { var s = Child("Footstep").AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = .55f; s.dopplerLevel = 0; s.minDistance = 4; s.maxDistance = 40; s.priority = 90; return s; }

    void OnEnable() => Birds.Startled += OnStartled;
    void OnDisable() => Birds.Startled -= OnStartled;

    /// Turns one finished sound a frame into a clip, so nothing stutters at the start.
    void Load()
    {
        if (work == null || !work.IsCompleted) return;
        if (work.IsFaulted) { Debug.LogWarning("No ambient sound: " + work.Exception.InnerException); work = null; return; }
        var all = work.Result; if (made >= all.Count) { work = null; return; }
        var x = all[made++]; var c = AudioClip.Create(x.name, x.data.Length / x.channels, x.channels, x.rate, false); c.SetData(x.data, 0); x.data = null;
        clips.TryGetValue(x.name, out var had); var now = new AudioClip[(had == null ? 0 : had.Length) + 1]; if (had != null) had.CopyTo(now, 0); now[now.Length - 1] = c; clips[x.name] = now;
        if (Enum.TryParse(x.name, out Bed b)) beds[(int)b].clip = c;
    }

    /// 0 below a, 1 above b, soft between.
    static float Rise(float a, float b, float v) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v));

    void Update()
    {
        Load(); if (!visitor || !visitor.cam || AudioListener.pause) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, .1f), hour = sky ? sky.hour : 10, t = Time.unscaledTime; var ear = visitor.cam.position; bool inside = Doorway.Inside;
        if ((nextLook -= dt) < 0) { nextLook = .5f; LookForTrees(ear); }

        // how much of each sound belongs here and now
        float night = Mathf.Max(Rise(18.2f, 19.6f, hour), 1 - Rise(4.8f, 6f, hour)), song = Song(hour), high = inside ? 0 : Mathf.Clamp01((ear.y - 6) / 70);
        float gust = .45f + .55f * Mathf.PerlinNoise(t * .09f, 3) + .25f * (Mathf.PerlinNoise(t * .35f, 9) - .5f);     // never fully still
        bool driving = visitor.mode == Explorer.Mode.Drive, cabin = driving && visitor.firstPerson; float away = inside ? .22f : cabin ? .45f : driving ? .75f : 1, calm = visitor.mode == Explorer.Mode.Menu ? .75f : 1;
        void Want(Bed b, float v) => want[(int)b] = v * calm;
        Want(Bed.Wind, (.20f + .30f * high) * gust * Mathf.Lerp(1, .75f, night) * away);
        Want(Bed.Leaves, .34f * gust * gust * leafy * (1 - high) * away);
        Want(Bed.Far, .26f * Mathf.Lerp(1, .55f, night) * (1 - .4f * high) * away);
        Want(Bed.Crickets, .20f * night * (1 - high) * (.5f + .5f * leafy) * (inside ? .12f : away));
        Want(Bed.Chorus, .24f * song * (1 - .8f * high) * (.35f + .65f * leafy) * away);
        Want(Bed.Fountain, inside ? 0 : cabin ? .3f : .62f); Want(Bed.Room, inside ? .30f : 0);
        for (int i = 0; i < Beds; i++)
        {
            var s = beds[i]; if (!s.clip) continue; float quick = i == (int)Bed.Room || inside ? 5 : 1.6f;
            level[i] = Mathf.Lerp(level[i], want[i], 1 - Mathf.Exp(-quick * dt)); s.volume = level[i];
            bool heard = level[i] > .002f && (i != (int)Bed.Fountain || (ear - fountain).sqrMagnitude < 80 * 80);
            if (heard && !s.isPlaying) { s.time = R(0, s.clip.length * .95f); s.Play(); } else if (!heard && s.isPlaying) s.Stop();
        }
        // walls and car doors take the treble away
        float muffle = inside ? 650 : cabin ? 1500 : 22000; cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(cutoff), Mathf.Log(muffle), 1 - Mathf.Exp(-6 * dt)));
        wall.enabled = cutoff < 19000; if (wall.enabled) wall.cutoffFrequency = cutoff;

        if (Time.timeScale == 0) return;
        if (!inside && !cabin && (nextCall -= dt) < 0) { nextCall = Mathf.Min(20, R(1.2f, 7) / Mathf.Max(.15f, song)) * (GameSettings.Quality == 0 ? 2 : 1); if (R(0, 1) < song * 1.4f) Call(ear, hour); }
        Walk(inside);
    }

    /// Dawn is the loudest, noon is quiet, there is a second round before sunset, and none at night.
    static float Song(float h) => Rise(4.9f, 5.9f, h) * (1 - Rise(18.1f, 18.9f, h)) * Mathf.Min(1, .38f + .62f * (1 - Rise(7.5f, 10.5f, h)) + .35f * Rise(15.8f, 17.2f, h));

    /// How leafy this spot is, and one tree nearby, picked at random, for the next voice.
    void LookForTrees(Vector3 ear)
    {
        float sum = 0; int seen = 0;
        foreach (var p in trees)
        {
            float x = p.x - ear.x, z = p.z - ear.z, d = x * x + z * z; if (d > 60 * 60) continue;
            sum += 1 / (1 + d / 120); if (d > 64 && rnd.Next(++seen) == 0) tree = p;
        }
        leafy = Mathf.Lerp(leafy, Mathf.Clamp01(.25f + sum * .3f), .35f); if (seen == 0) tree = Vector3.zero;
    }

    AudioClip Pick(string n) => clips.TryGetValue(n, out var c) ? c[rnd.Next(c.Length)] : null;

    void Say(AudioClip c, Vector3 at, float volume, float pitch)
    {
        if (!c) return;
        foreach (var s in voices) if (!s.isPlaying) { s.transform.position = at; s.clip = c; s.volume = volume; s.pitch = pitch; s.Play(); return; }
    }

    void Call(Vector3 ear, float hour)
    {
        var at = tree != Vector3.zero ? new Vector3(tree.x, tree.y * .7f, tree.z) : ear + Quaternion.Euler(0, R(0, 360), 0) * new Vector3(0, 5, R(25, 60));
        float k = R(0, 1); bool noon = hour > 10.5f && hour < 15.5f;
        // doves carry the hot hours; crows are everywhere, but not all the time
        string who = k < (noon ? .40f : .20f) ? "Dove" : k < .55f ? "Sparrow" : k < .75f ? "Bulbul" : k < .90f ? "Myna" : "Crow";
        Say(Pick(who), at, who == "Crow" ? .30f : who == "Dove" ? .50f : .42f, R(.93f, 1.07f)); nextLook = 0;
    }

    void OnStartled(Vector3 at, string kind)
    {
        if (Doorway.Inside || !visitor || (visitor.cam.position - at).sqrMagnitude > 60 * 60) return;
        Say(Pick("Wings"), at, kind == "Sparrow" ? .35f : .6f, kind == "Sparrow" ? 1.5f : kind == "Crow" ? .85f : 1); if (kind != "Pigeon") Say(Pick(kind), at + Vector3.up * 2, .4f, R(.97f, 1.08f));
    }

    // ---------------------------------------------------------------- footsteps

    void Walk(bool inside)
    {
        if (visitor.mode != Explorer.Mode.Walk || !body) { airTime = 0; lastAt = visitor.transform.position; return; }
        float dt = Time.deltaTime; if (dt <= 0) return; var at = visitor.transform.position; var d = at - lastAt; lastAt = at; d.y = 0; float v = d.magnitude / dt; if (v > 12) return;   // moved by a door or the menu
        if (!body.isGrounded) { airTime += dt; return; }
        if (airTime > .3f) Step(at, 4.5f, inside); airTime = 0;
        // the drawn person's own step cycle: left heel lands at 0, right heel at one half. Not drawn in first person, so then it is counted here
        var p = visitor.person; if (p && p.Visible) phase = p.phase; else phase = Mathf.Repeat(phase + v * dt / (.55f + .42f * v + .5f * Rise(2.3f, 4.2f, v)), 1);
        bool strike = (phase < .5f) != (lastPhase < .5f); lastPhase = phase; if (strike && v > .45f) Step(at, v, inside);
    }

    void Step(Vector3 at, float v, bool inside)
    {
        var g = inside ? Ground.Indoor : Under(at); if (!clips.TryGetValue(g.ToString(), out var set)) return;
        int i = rnd.Next(set.Length); if (i == lastStep) i = (i + 1) % set.Length; lastStep = i; other = !other; var s = other ? left : right; float run = Mathf.InverseLerp(1, 5.6f, v);
        s.transform.position = at + Vector3.down * .95f; s.clip = set[i]; s.pitch = R(.94f, 1.05f) + run * .06f; s.volume = Mathf.Lerp(.20f, .46f, run) * R(.82f, 1) * (g == Ground.Grass ? .8f : 1); s.Play();
    }

    /// What the visitor stands on: the paint of the land, or the material of the triangle underfoot.
    static Ground Under(Vector3 at)
    {
        if (!Physics.Raycast(at, Vector3.down, out var hit, 2, ~0, QueryTriggerInteraction.Ignore)) return Ground.Paving;
        if (hit.collider is TerrainCollider)
        {
            var land = hit.collider.GetComponent<Terrain>(); if (!land) return Ground.Grass; var td = land.terrainData; var p = hit.point - land.transform.position; int n = td.alphamapResolution;
            var w = td.GetAlphamaps(Mathf.Clamp((int)(p.x / td.size.x * n), 0, n - 1), Mathf.Clamp((int)(p.z / td.size.z * n), 0, n - 1), 1, 1); return td.alphamapLayers > 2 && w[0, 0, 2] > .5f ? Ground.Dirt : Ground.Grass;   // layers: grass, dry, dirt, crop
        }
        if (hit.collider is MeshCollider mc && mc.sharedMesh && hit.triangleIndex >= 0 && hit.collider.TryGetComponent<MeshRenderer>(out var r))
        {
            var mats = r.sharedMaterials; int index = hit.triangleIndex * 3;
            for (int i = 0; i < mc.sharedMesh.subMeshCount && i < mats.Length; i++)
            {
                var sub = mc.sharedMesh.GetSubMesh(i); if (index < sub.indexStart || index >= sub.indexStart + sub.indexCount || !mats[i]) continue; string m = mats[i].name;
                bool Has(string x) => m.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0;
                return Has("lawn") || Has("grass") || Has("turf") || Has("pitch") ? Ground.Grass : Has("dirt") || Has("track") || Has("sand") || Has("clay") ? Ground.Dirt : Ground.Paving;
            }
        }
        return Ground.Paving;
    }
}

/// The sound maths. No Unity calls, so it runs on a worker thread and can be checked outside Unity.
/// Voices are built from gliding tones with uneven pitch, breath and a little echo; everything else from filtered noise and many tiny grains.
public static class AmbienceSounds
{
    public const int Rate = 24000, Low = 12000; const double Tau = Math.PI * 2;
    public class Sound { public string name; public float[] data; public int channels, rate; }

    class Dice
    {
        uint s; public Dice(int seed) { s = (uint)seed * 2654435761u | 1; }
        public float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s >> 8) / 16777216f; }
        public float White() => Next() * 2 - 1;
        public float R(float a, float b) => a + Next() * (b - a);
        /// Between a and b, evenly spread by ear (octaves).
        public float Log(float a, float b) => a * (float)Math.Pow(b / a, Next());
    }

    /// Second-order filter: low pass, high pass or band pass.
    class Filter
    {
        readonly double b0, b1, b2, a1, a2; double x1, x2, y1, y2;
        public static Filter Lo(float f, int rate, float q = .7f) => new Filter(f, rate, q, 0);
        public static Filter Hi(float f, int rate, float q = .7f) => new Filter(f, rate, q, 1);
        public static Filter Band(float f, int rate, float q) => new Filter(f, rate, q, 2);
        Filter(float f, int rate, float q, int kind)
        {
            double w = Tau * Math.Min(f, rate * .45) / rate, c = Math.Cos(w), a = Math.Sin(w) / (2 * q), n = 1 + a; a1 = -2 * c / n; a2 = (1 - a) / n;
            if (kind == 0) { b0 = b2 = (1 - c) / 2 / n; b1 = (1 - c) / n; } else if (kind == 1) { b0 = b2 = (1 + c) / 2 / n; b1 = -(1 + c) / n; } else { b0 = a / n; b2 = -b0; }
        }
        public float Run(float x) { double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2 + 1e-20; x2 = x1; x1 = x; y2 = y1; y1 = y; return (float)y; }
    }

    static float Clamp01(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
    static float Bell(float x) => x <= 0 || x >= 1 ? 0 : .5f - .5f * (float)Math.Cos(Tau * x);
    /// Soft start and end; a and b are the shares of the length they take.
    static float Edge(float x, float a, float b) { if (x <= 0 || x >= 1) return 0; float u = Clamp01(x / a), v = Clamp01((1 - x) / b); return u * u * (3 - 2 * u) * v * v * (3 - 2 * v); }
    static float Sin(double cycles) => (float)Math.Sin(Tau * cycles);

    /// Sets the average level, then rounds off rare peaks.
    static float[] Level(float[] x, float rms, float peak = .92f)
    {
        double sum = 0; foreach (float v in x) sum += v * v; float k = rms / (float)Math.Sqrt(sum / x.Length + 1e-12);
        for (int i = 0; i < x.Length; i++) { float v = x[i] * k, a = Math.Abs(v), knee = peak * .7f; if (a > knee) a = knee + (peak - knee) * (float)Math.Tanh((a - knee) / (peak - knee)); x[i] = v < 0 ? -a : a; }
        return x;
    }
    /// Sets the highest peak and cuts the silence off the end.
    static float[] Peak(float[] x, float peak) { int end = x.Length; while (end > Rate / 5 && Math.Abs(x[end - 1]) < .0015f) end--; Array.Resize(ref x, end); for (int i = 0; i < Rate / 50; i++) x[end - 1 - i] *= i / (Rate / 50f); float m = 1e-9f; foreach (float v in x) m = Math.Max(m, Math.Abs(v)); m = peak / m; for (int i = 0; i < x.Length; i++) x[i] *= m; return x; }

    /// Endless noise: the end is blended into the start at equal power, each ear on its own.
    static float[] Loop(float seconds, int rate, int channels, Func<int, Func<float, float>> ear)
    {
        int n = (int)(seconds * rate), mix = rate * 3 / 2; var o = new float[n * channels];
        for (int c = 0; c < channels; c++)
        {
            var f = ear(c); var w = new float[n + mix]; for (int i = 0; i < rate / 5; i++) f(0); for (int i = 0; i < w.Length; i++) w[i] = f(i / (float)rate);
            for (int i = 0; i < n; i++) { float k = i / (float)mix; o[i * channels + c] = i < mix ? w[i] * (float)Math.Sin(k * Math.PI / 2) + w[n + i] * (float)Math.Cos(k * Math.PI / 2) : w[i]; }
        }
        return o;
    }
    /// Slow wandering between lo and hi.
    static Func<float, float> Drift(Dice d, float speed, float lo, float hi)
    { float a = d.R(0, 9), b = d.R(0, 9), c = d.R(0, 9), mid = (lo + hi) / 2, half = (hi - lo) / 2; return t => mid + half * (.5f * Sin(a + t * speed) + .3f * Sin(b + t * speed * 1.73) + .2f * Sin(c + t * speed * 2.9)); }

    // ---------------------------------------------------------------- endless sounds

    static float[] Wind() => Level(Loop(14, Low, 2, c =>
    {
        var d = new Dice(11 + c); Filter a = Filter.Lo(170, Low, .6f), b = Filter.Band(330, Low, .6f), e = Filter.Band(760, Low, .5f), h = Filter.Hi(45, Low); Func<float, float> g = Drift(d, .11f, .35f, 1), k = Drift(d, .19f, 0, 1); float p = 0;
        return t => { float w = d.White(); p += (w - p) * .3f; float m = g(t), n = k(t); return h.Run(a.Run(p) * 1.3f * m + b.Run(p) * .9f * m * n + e.Run(p) * .5f * n * n); };
    }), .11f);

    /// Leaves: thousands of tiny taps under a light hiss, swelling with the wind.
    static float[] Leaves() => Level(Loop(11, Rate, 2, c =>
    {
        var d = new Dice(31 + c); Filter a = Filter.Hi(1100, Rate), b = Filter.Lo(5200, Rate, .6f), s = Filter.Band(2300, Rate, .35f), z = Filter.Lo(3800, Rate, .5f); Func<float, float> g = Drift(d, .16f, .25f, 1), q = Drift(d, .9f, .6f, 1); float p = 0;
        return t => { float m = g(t) * q(t), tap = d.Next() < .035f * m ? d.White() * (1 + d.Next()) * 1.6f : 0; p = p * .55f + tap; return (b.Run(a.Run(p)) + z.Run(s.Run(d.White())) * .55f) * m; };
    }), .075f);

    /// A village and a road, kilometres off: a low bed, a few vehicles that come and go, and an old well engine.
    static float[] Far()
    {
        var pass = new[] { (at: 3.5f, wide: 4.5f, f: 74f), (at: 10.4f, wide: 5.5f, f: 58f), (at: 14.6f, wide: 3.8f, f: 92f) };
        return Level(Loop(19, Low, 2, c =>
        {
            var d = new Dice(51 + c); Filter a = Filter.Lo(150, Low), b = Filter.Band(260, Low, .7f), r = Filter.Band(420, Low, .6f), e = Filter.Lo(260, Low), h = Filter.Hi(38, Low); var g = Drift(d, .13f, .6f, 1); float p = 0, thump = 0; double next = 0, ph = 0;
            return t =>
            {
                float w = d.White(), v = 0, tone = 0; p += (w - p) * .12f;
                foreach (var x in pass) { float k = Bell((t - x.at) / x.wide + .5f); k *= k; v += k; if (k > 0) { ph += x.f * (1 + .02f * Sin(t * .7)) * (1.03f - .06f * (t - x.at) / x.wide) / Low; tone += k * (Sin(ph) + .6f * Sin(ph * 2 + .2) + .35f * Sin(ph * 3 + .6)); } }
                if (t >= next) { thump = d.R(.7f, 1); next = t + d.R(.285f, .315f); }
                thump *= .9965f; return h.Run(a.Run(p) * 1.6f * g(t) + b.Run(p) * .5f + r.Run(p) * 1.7f * v + tone * .012f + e.Run(p) * thump * .28f);
            };
        }), .10f);
    }

    static float[] Room() => Level(Loop(9, Low, 2, c =>
    {
        var d = new Dice(71 + c); Filter a = Filter.Lo(190, Low, .6f), b = Filter.Band(620, Low, .5f), h = Filter.Hi(50, Low); float p = 0; var g = Drift(d, .1f, .85f, 1);
        return t => { float w = d.White(); p += (w - p) * .15f; return h.Run((a.Run(p) + b.Run(p) * .22f) * g(t)) + .0035f * Sin(t * 100.0) + .0016f * Sin(t * 200.0 + .3); };
    }), .055f);

    /// Night insects around the listener. Each one has its own pitch, rhythm and place, and none keeps perfect time.
    static float[] Crickets()
    {
        const int n = Rate * 12; var o = new float[n * 2]; var d = new Dice(91);
        for (int k = 0; k < 9; k++)
        {
            float f = d.R(3700, 4900), gain = d.R(.10f, .5f) * (k < 2 ? 1.2f : .8f), pan = d.R(.1f, .9f), beat = d.R(.42f, .85f); int pulses = 2 + (int)(d.Next() * 3); double at = d.R(0, 1), ph = 0; bool rest = false;
            while (at < 12)
            {
                if (!rest) for (int j = 0; j < pulses; j++)
                {
                    int s0 = (int)((at + j * .031 + d.R(0, .0015f)) * Rate), len = (int)(d.R(.017f, .021f) * Rate); float a = gain * (j == 0 ? .6f : 1) * d.R(.8f, 1);
                    for (int i = 0; i < len; i++) { float u = i / (float)len; ph += f * (1.012f - .03f * u) / Rate; float v = a * Edge(u, .35f, .5f) * (Sin(ph) + .06f * Sin(ph * 2)); int q = (s0 + i) % n; o[q * 2] += v * (1 - pan); o[q * 2 + 1] += v * pan; }
                }
                at += beat * d.R(.92f, 1.1f); rest = rest ? d.Next() < .6f : d.Next() < .06f;
            }
        }
        // two tree crickets: a soft, steady trill far behind, a whole number of beats long so it joins up
        for (int k = 0; k < 2; k++)
        {
            float f = k == 0 ? 2950 : 3320, rate = k == 0 ? 41 : 37; double ph = 0;
            for (int i = 0; i < n; i++) { float t = i / (float)Rate, swell = .55f + .45f * Sin((k + 1) * t / 12 + k * .4); ph += f * (1 + .003f * Sin(t * 7 / 12)) / Rate; float v = .022f * swell * Bell((t * rate) % 1) * Sin(ph); o[i * 2] += v * (k == 0 ? 1 : .5f); o[i * 2 + 1] += v * (k == 0 ? .45f : 1); }
        }
        Air(o, 2, true, d, .30f, .5f, 4200); return Level(o, .06f);
    }

    /// Fountain: falling water is mostly the ringing of tiny bubbles, thousands of them, over a soft hiss.
    static float[] Fountain()
    {
        var d = new Dice(111); var o = Loop(8, Rate, 1, c =>
        { Filter a = Filter.Band(1500, Rate, .35f), b = Filter.Lo(4200, Rate, .5f), l = Filter.Lo(380, Rate); var g = Drift(d, .7f, .75f, 1); return t => { float w = d.White(); return (b.Run(a.Run(w)) * .16f + l.Run(w) * .10f) * g(t); }; });
        for (int k = 0, n = o.Length; k < 7600; k++)
        {
            float f = d.Log(380, 4200), a = d.Next(); a = a * a * a * .5f * (float)Math.Pow(600 / f, .35); int s0 = (int)(d.Next() * n), m = (int)(Rate * d.R(7, 16) / f); double ph = 0; float up = d.R(.05f, .5f);
            for (int i = 0; i < m; i++) { float u = i / (float)m; ph += f * (1 + up * u) / Rate; o[(s0 + i) % n] += a * Clamp01(u * 25) * (float)Math.Exp(-4.5 * u) * (1 - u) * Sin(ph); }
        }
        return Level(o, .12f);
    }

    /// Echo from trees and walls: many faint, dull copies. Without it a voice sounds like a beep in an empty box.
    static void Air(float[] x, int channels, bool wrap, Dice d, float seconds, float amount, float bright)
    {
        int n = x.Length / channels; const int Taps = 26;
        for (int c = 0; c < channels; c++)
        {
            var f = Filter.Lo(bright, Rate, .5f); var soft = new float[n]; for (int i = 0; i < n; i++) soft[i] = f.Run(x[i * channels + c]);
            for (int k = 0; k < Taps; k++)
            {
                float at = .012f + seconds * (k + d.Next()) / Taps, g = amount * .32f * (float)Math.Exp(-3.2 * at / seconds) * (d.Next() < .5f ? -1 : 1) * d.R(.6f, 1); int lag = (int)(at * Rate);
                if (wrap) for (int i = 0; i < n; i++) x[(i + lag) % n * channels + c] += soft[i] * g; else for (int i = lag; i < n; i++) x[i * channels + c] += soft[i - lag] * g;
            }
        }
    }

    // ---------------------------------------------------------------- bird voices

    /// One sung note. pitch gives Hz for 0..1 along the note; rich adds overtones; breath adds air; purr is a fast flutter.
    static void Note(float[] x, Dice d, float at, float seconds, Func<float, float> pitch, float gain, float rich = .12f, float breath = .06f, float attack = .2f, float purr = 0, float purrHz = 60)
    {
        int s0 = (int)(at * Rate), n = (int)(seconds * Rate); double ph = d.Next(); float wob = 0, shim = 0, lean = d.Log(.55f, 1.8f); var air = Filter.Band(pitch(.5f), Rate, 4);
        for (int i = 0; i < n && s0 + i < x.Length; i++)
        {
            float u = i / (float)n; wob += (d.White() - wob) * .01f; shim += (d.White() - shim) * .006f; float f = pitch((float)Math.Pow(u, lean)) * (1 + wob * .09f + purr * .06f * Sin(i * purrHz / Rate)); ph += f / Rate;
            float e = Edge(u, attack, .45f) * (1 + shim * 1.6f) * (1 - purr * (.5f + .5f * Sin(i * purrHz / Rate + .3)));
            x[s0 + i] += gain * e * (Sin(ph) + rich * Sin(ph * 2 + .1) + rich * .4f * Sin(ph * 3 + .3) + breath * 6 * air.Run(d.White()));
        }
    }
    static float Arc(float u, float a, float b, float c) { float v = 1 - u; return a * v * v + 2 * b * u * v + c * u * u; }

    static float[] Sparrow(int seed)
    {
        var d = new Dice(200 + seed * 7); var x = new float[(int)(Rate * 1.9f)]; float at = .02f, home = d.R(.88f, 1.12f); int n = 3 + (int)(d.Next() * 3);
        for (int k = 0; k < n && at < 1.3f; k++)
        {
            float a = d.R(2900, 3500) * home, b = d.R(4700, 6200) * home, c = d.R(2500, 3300) * home, len = d.R(.055f, .10f), g = d.R(.55f, 1);
            Note(x, d, at, len, u => Arc(u, a, b, c), g, .22f, .10f, .15f, d.R(.1f, .45f), d.R(110, 170));
            if (d.Next() < .5f) { float e = d.R(3400, 4200) * home; Note(x, d, at + len * .8f, len * .8f, u => Arc(u, c, e, c * .9f), g * .6f, .2f, .1f, .2f, .2f, 140); }
            at += d.R(.17f, .42f);
        }
        Air(x, 1, false, d, .35f, .5f, 3600); return Peak(x, .8f);
    }

    /// Laughing dove: a soft, quick, uneven coo, the middle notes higher.
    static float[] Dove(int seed)
    {
        var d = new Dice(300 + seed * 7); var x = new float[(int)(Rate * 2.4f)]; float home = d.R(560, 660), at = .03f; float[] up = { .93f, 1, 1.12f, 1.07f, .95f, .90f }, len = { .13f, .15f, .21f, .16f, .19f, .22f }, gap = { .19f, .20f, .28f, .21f, .25f, 0 }; int n = d.Next() < .5f ? 5 : 6;
        for (int k = 0; k < n; k++) { float f = home * up[k] * d.R(.985f, 1.015f); Note(x, d, at, len[k] * d.R(.92f, 1.08f), u => f * Arc(u, .94f, 1.06f, .93f), k == 2 ? 1 : d.R(.6f, .85f), .10f, .05f, .3f, .16f, d.R(24, 30)); at += gap[k] * d.R(.94f, 1.08f); }
        Air(x, 1, false, d, .55f, .6f, 1500); return Peak(x, .75f);
    }

    /// Red-vented bulbul: a short, cheerful run of liquid notes.
    static float[] Bulbul(int seed)
    {
        var d = new Dice(400 + seed * 7); var x = new float[(int)(Rate * 1.9f)]; float at = .03f, home = d.R(.9f, 1.1f); int n = 3 + (int)(d.Next() * 2);
        for (int k = 0; k < n; k++)
        {
            float a = d.R(1700, 2300) * home, b = d.R(2200, 3100) * home, c = d.R(1500, 2300) * home, len = d.R(.10f, .19f);
            Note(x, d, at, len, u => Arc(u, a, b, c), d.R(.65f, 1), .16f, .07f, .22f, d.Next() < .4f ? .25f : .05f, d.R(45, 80)); at += len + d.R(.015f, .08f);
        }
        Air(x, 1, false, d, .45f, .55f, 2800); return Peak(x, .75f);
    }

    /// Common myna: whistles, gurgles and small creaks, each said two or three times.
    static float[] Myna(int seed)
    {
        var d = new Dice(500 + seed * 7); var x = new float[(int)(Rate * 2.6f)]; float at = .03f;
        for (int part = 0; part < 3 && at < 1.8f; part++)
        {
            int kind = (int)(d.Next() * 3), times = 2 + (int)(d.Next() * 2); float a = d.R(1100, 1900), b = d.R(1500, 3000), c = d.R(1000, 2100), len = kind == 1 ? d.R(.05f, .08f) : d.R(.10f, .17f);
            for (int k = 0; k < times && at < 1.95f; k++) { Note(x, d, at, len * d.R(.95f, 1.05f), u => Arc(u, a, b, c), d.R(.6f, .95f), kind == 0 ? .15f : .5f, kind == 2 ? .25f : .08f, .15f, kind == 0 ? .1f : .7f, kind == 1 ? 38 : 72); at += len + d.R(.04f, .10f); }
            at += d.R(.05f, .16f);
        }
        Air(x, 1, false, d, .4f, .5f, 2800); return Peak(x, .75f);
    }

    /// House crow: a flat, nasal caw. A rough source with many overtones, shaped by two broad throat resonances.
    static float[] Crow(int seed)
    {
        var d = new Dice(600 + seed * 7); var x = new float[(int)(Rate * 2.2f)]; float at = .03f, home = d.R(430, 520); int n = 1 + (int)(d.Next() * 3);
        for (int k = 0; k < n; k++)
        {
            float len = d.R(.24f, .34f), g = d.R(.8f, 1); int m = (int)(len * Rate), s0 = (int)(at * Rate); double ph = 0; float wob = 0, rough = 0; Filter a = Filter.Band(1350, Rate, 1.6f), b = Filter.Band(2500, Rate, 2), low = Filter.Lo(4200, Rate);
            for (int i = 0; i < m && s0 + i < x.Length; i++)
            {
                float u = i / (float)m; wob += (d.White() - wob) * .02f; rough += (d.White() - rough) * .10f; ph += home * Arc(u, .90f, 1.14f, .80f) * (1 + wob * .22f) / Rate; double c = ph - Math.Floor(ph);
                float puff = (float)Math.Exp(-9 * c) * (1 + 1.5f * rough) * (1 + .28f * Sin(ph * .5)) - .11f, v = puff + d.White() * .16f; x[s0 + i] += g * Edge(u, .12f, .35f) * low.Run(a.Run(v) * 1.2f + b.Run(v) * .8f + v * .12f);
            }
            at += len + d.R(.16f, .30f);
        }
        Air(x, 1, false, d, .6f, .7f, 1900); return Peak(x, .75f);
    }

    /// Many birds far off, for the bed under the near voices.
    static float[] Chorus()
    {
        int n = Rate * 15; var o = new float[n * 2]; var d = new Dice(131); var calls = new List<float[]>(); for (int s = 0; s < 4; s++) { calls.Add(Sparrow(20 + s)); calls.Add(Bulbul(20 + s)); calls.Add(Myna(20 + s)); if (s < 3) calls.Add(Dove(20 + s)); }
        calls.Add(Crow(21));
        for (int k = 0; k < 46; k++)
        {
            var c = calls[(int)(d.Next() * calls.Count)]; float far = d.Next(), g = .5f * (1 - far * .8f), pan = d.R(.08f, .92f), step = d.R(.9f, 1.1f); int s0 = (int)(d.Next() * n); var f = Filter.Lo(4600 - 3000 * far, Rate, .5f);
            for (int i = 0; i * step < c.Length - 2; i++) { float p = i * step; int q = (int)p, w = (s0 + i) % n; float v = g * f.Run(c[q] + (c[q + 1] - c[q]) * (p - q)); o[w * 2] += v * (1 - pan); o[w * 2 + 1] += v * pan; }
        }
        Air(o, 2, true, d, .8f, 1.1f, 2400); return Level(o, .06f);
    }

    /// A flock taking off: a quick run of soft beats of air, slowing and thinning out.
    static float[] Wings(int seed)
    {
        var d = new Dice(700 + seed * 7); int n = (int)(Rate * 1.5f); var x = new float[n]; Filter lo = Filter.Lo(1500, Rate, .5f), hi = Filter.Hi(170, Rate);
        for (int bird = 0; bird < 4; bird++)
        {
            float at = d.R(0, .22f), gap = d.R(.085f, .11f), g = d.R(.6f, 1);
            while (at < 1.35f) { int m = (int)(Rate * d.R(.045f, .06f)), s0 = (int)(at * Rate); for (int i = 0; i < m && s0 + i < n; i++) x[s0 + i] += d.White() * g * Edge(i / (float)m, .3f, .7f); at += gap * d.R(.92f, 1.08f); gap *= 1.012f; g *= .84f; }
        }
        for (int i = 0; i < n; i++) x[i] = hi.Run(lo.Run(x[i])); return Peak(x, .7f);
    }

    // ---------------------------------------------------------------- footsteps

    /// One step. A shoe lands on the heel, rolls, and the sole follows: a dull knock, then a softer slap and scrape.
    static float[] Step(string ground, int seed)
    {
        var d = new Dice(800 + seed * 13 + ground[0] * 97); bool room = ground == "Indoor"; int n = (int)(Rate * (room ? .55f : .34f)); var x = new float[n]; float roll = d.R(.075f, .10f);
        void Knock(float at, float f, float ms, float g)
        { double ph = 0; int s0 = (int)(at * Rate); for (int i = 0; s0 + i < n; i++) { float t = i * 1000f / Rate; if (t > ms * 7) break; ph += f * (1 + .7 * Math.Exp(-t / 6)) / Rate; x[s0 + i] += g * Clamp01(t / 1.2f) * (float)Math.Exp(-t / ms) * Sin(ph); } }
        void Scrape(float at, float seconds, float lo, float hi, float g, float attack, float grit)
        {
            Filter a = Filter.Hi(lo, Rate, .6f), b = Filter.Lo(hi, Rate, .6f); int s0 = (int)(at * Rate), m = (int)(seconds * Rate); float p = 0;
            for (int i = 0; i < m && s0 + i < n; i++) { float u = i / (float)m, grain = d.Next() < .02f + .10f * (1 - u) ? d.White() * 2.4f : 0; p = p * .6f + grain; x[s0 + i] += g * Edge(u, attack, 1 - attack) * b.Run(a.Run(d.White() * (1 - grit) + p * grit)); }
        }
        if (ground == "Grass") { Knock(0, 78, 17, .30f); Scrape(0, .13f, 700, 3600, .50f, .3f, .55f); Scrape(roll, .16f, 900, 4200, .42f, .35f, .7f); }
        else if (ground == "Dirt") { Knock(0, 92, 15, .45f); Scrape(0, .07f, 500, 3200, .55f, .12f, .75f); Scrape(roll * .8f, .15f, 700, 3800, .50f, .3f, .85f); }
        else
        {
            float bright = room ? 1.25f : 1; Knock(0, d.R(105, 125), 12, .55f); Knock(0, d.R(300, 380), 5, .30f * bright); Scrape(0, .026f, 450, 2600 * bright, 1.1f * bright, .06f, .25f);
            Knock(roll, d.R(130, 160), 9, .28f); Scrape(roll, .055f, 600, 3000, .45f, .15f, .4f); Scrape(roll + .03f, .10f, 1300, 4200, room ? .05f : .10f, .4f, .8f);
        }
        if (room) Air(x, 1, false, d, .34f, 1, 2300);
        return Peak(x, .8f);
    }

    public static List<Sound> All()
    {
        var o = new List<Sound>(); void Add(string name, float[] d, int channels = 1, int rate = Rate) => o.Add(new Sound { name = name, data = d, channels = channels, rate = rate });
        for (int s = 0; s < 6; s++) foreach (var g in new[] { "Paving", "Grass", "Dirt", "Indoor" }) Add(g, Step(g, s));
        Add("Wind", Wind(), 2, Low); Add("Leaves", Leaves(), 2); Add("Far", Far(), 2, Low); Add("Fountain", Fountain()); Add("Room", Room(), 2, Low); Add("Crickets", Crickets(), 2); Add("Chorus", Chorus(), 2);
        for (int s = 0; s < 5; s++) { Add("Sparrow", Sparrow(s)); Add("Dove", Dove(s)); Add("Bulbul", Bulbul(s)); Add("Myna", Myna(s)); Add("Crow", Crow(s)); if (s < 3) Add("Wings", Wings(s)); }
        return o;
    }
}
