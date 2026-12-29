#if CAMPUS_TRAILER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

/// Films the cinematic trailer from a shot list. Never part of the published app: only Shots.TrailerPlayer compiles it.
/// Start with -cine <shots.json> -out <folder> -ffmpeg <exe> [-only a,b] [-grab n]. The window stays outside the screen.
/// Every picture is several pictures a moment apart, joined by ffmpeg: real motion blur.
[DefaultExecutionOrder(6000)]
public class Cinema : MonoBehaviour
{
    [Serializable] public class K { public float t, f, r, h = -1, fog = -1, ap = -1, fd = -1; public float[] p, l; }
    [Serializable] public class Word { public string w, mat = "white"; public float[] p, c; public float yaw, s = 5, t0 = -9, dt = .1f, len = .7f, glow = 3; }
    [Serializable] public class Tag { public string n; public float[] p; }
    [Serializable] public class Shot { public string name, room, act, special, page, weather = "Clear"; public float sec = 4, bank, slow = 1, yaw, speed = 1, exposure; public int sub = 4, settle = 30; public float[] at; public string rel; public K[] k; public Word[] words; public Tag[] tags; public bool ui, smooth = true; }
    [Serializable] public class Reel { public Shot[] shots; }

    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string kind, string title);
    static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i < 0 ? null : a[i + 1]; }
    static void Away() { var w = FindWindow("UnityWndClass", Application.productName); if (w != IntPtr.Zero) SetWindowPos(w, IntPtr.Zero, -6000, 0, 0, 0, 0x15); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Aside() { if (Arg("-cine") == null) return; Away(); GameSettings.Load(); GameSettings.Sky = 0; GameSettings.TimeMode = 0; GameSettings.OnScreen = 2; GameSettings.Quality = 2; PlayerPrefs.SetInt("welcomed", 1); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Begin() { if (Arg("-cine") != null) new GameObject("Cinema").AddComponent<Cinema>(); }

    Explorer ex; CampusUI ui; DayNight dn; Camera view; Transform cam; VisualElement root; Place[] places; Shot shot; float now, was; int grab; string outDir; DepthOfField dof; ColorAdjustments grade; Transform frame; float bank;
    static Vector3 V(float[] a) => new(a[0], a[1], a[2]);
    static float E(float t) => Mathf.SmoothStep(0, 1, t);
    static IEnumerator Skip(int n) { for (int i = 0; i < n; i++) yield return null; }

    // ---- curves through the keys; speed follows the times of the keys
    static float Curve(K[] k, float t, Func<K, float> get, bool smooth)
    {
        int n = k.Length; if (n == 1 || t <= k[0].t) return get(k[0]); if (t >= k[n - 1].t) return get(k[n - 1]);
        int i = 0; while (t > k[i + 1].t) i++; float a = get(k[i]), b = get(k[i + 1]), d = k[i + 1].t - k[i].t, u = (t - k[i].t) / d;
        float Tan(int j) => j == 0 || j == n - 1 ? (smooth ? 0 : j == 0 ? (get(k[1]) - get(k[0])) / (k[1].t - k[0].t) : (get(k[n - 1]) - get(k[n - 2])) / (k[n - 1].t - k[n - 2].t)) : Slope((get(k[j]) - get(k[j - 1])) / (k[j].t - k[j - 1].t), (get(k[j + 1]) - get(k[j])) / (k[j + 1].t - k[j].t), k[j].t - k[j - 1].t, k[j + 1].t - k[j].t);
        static float Slope(float s0, float s1, float d0, float d1) => (s0 * d1 + s1 * d0) / (d0 + d1);
        float u2 = u * u, u3 = u2 * u; return (2 * u3 - 3 * u2 + 1) * a + (u3 - 2 * u2 + u) * d * Tan(i) + (3 * u2 - 2 * u3) * b + (u3 - u2) * d * Tan(i + 1);
    }
    Vector3 Curve3(float t, Func<K, float[]> get) => new(Curve(shot.k, t, k => get(k)[0], shot.smooth), Curve(shot.k, t, k => get(k)[1], shot.smooth), Curve(shot.k, t, k => get(k)[2], shot.smooth));

    void LateUpdate()
    {
        if (shot == null || shot.k == null || shot.k.Length == 0) return; float t = now;
        Vector3 p = Curve3(t, k => k.p), l = Curve3(t, k => k.l);
        if (frame) { var q = shot.rel.EndsWith("yaw") ? Quaternion.Euler(0, frame.eulerAngles.y, 0) : Quaternion.Euler(0, shot.yaw, 0); p = frame.position + q * p; l = frame.position + q * l; }
        else if (inRoom != null) { p = inRoom(p); l = inRoom(l); }
        float roll = Curve(shot.k, t, k => k.r, shot.smooth);
        if (shot.bank != 0)
        {   // lean into the turn, like a racing drone
            const float e = .12f; Vector3 a = Curve3(t - e, k => k.p), c = Curve3(t + e, k => k.p), d = c - a; d.y = 0; var acc = (c + a - 2 * p) / (e * e); float side = d.sqrMagnitude > .01f ? Vector3.Dot(acc, Vector3.Cross(Vector3.up, d.normalized)) : 0; roll -= Mathf.Clamp(Mathf.Atan(side / 9.8f) * Mathf.Rad2Deg * shot.bank, -24, 24);
        }
        cam.position = p; cam.rotation = Quaternion.LookRotation(l - p) * Quaternion.Euler(0, 0, roll); view.fieldOfView = Curve(shot.k, t, k => k.f, shot.smooth);
        if (shot.k[0].h >= 0) { dn.hour = Curve(shot.k, t, k => k.h, shot.smooth); dn.Apply(); }
        if (shot.k[0].fog >= 0) RenderSettings.fogDensity = Curve(shot.k, t, k => k.fog, shot.smooth) * .001f;
        dof.active = shot.k[0].ap >= 0; if (dof.active) { dof.aperture.Override(Curve(shot.k, t, k => k.ap, true)); dof.focusDistance.Override(Mathf.Max(.2f, shot.k[0].fd >= 0 ? Curve(shot.k, t, k => k.fd, true) : Vector3.Distance(p, l))); }
        special?.Invoke(t); foreach (var w in letters) w(t);
    }
    Action<float> special; readonly List<Action<float>> letters = new(); readonly List<GameObject> props = new(); Func<Vector3, Vector3> inRoom;

    // ---- words standing on the campus
    Material Find(string n) => FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).SelectMany(r => r.sharedMaterials).First(m => m && m.name == n);
    static float Pop(float x) { if (x <= 0) return 0; if (x >= 1) return 1; const float s = 1.25f; x -= 1; return x * x * ((s + 1) * x + s) + 1; }
    void Put(Word w)
    {
        using var f = new BinaryReader(File.OpenRead(Path.Combine(Path.GetDirectoryName(Arg("-cine")), "words", w.w + ".bin"))); int n = f.ReadInt32(); var o = new GameObject(w.w).transform; props.Add(o.gameObject); o.SetPositionAndRotation(V(w.p), Quaternion.Euler(0, w.yaw, 0)); o.localScale = Vector3.one * w.s;
        var m = new Material(Find(w.mat == "glow" ? "LampGlow" : "White")); var c = w.c == null || w.c.Length < 3 ? Color.white : new Color(w.c[0], w.c[1], w.c[2]); if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null); if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null); m.SetColor("_BaseColor", c); if (w.mat == "glow") { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * w.glow); }
        for (int i = 0; i < n; i++)
        {
            int v = f.ReadInt32(); var vs = new Vector3[v]; var ns = new Vector3[v]; var uv = new Vector2[v]; for (int j = 0; j < v; j++) { vs[j] = new(f.ReadSingle(), f.ReadSingle(), f.ReadSingle()); ns[j] = new(f.ReadSingle(), f.ReadSingle(), f.ReadSingle()); uv[j] = new(vs[j].x, vs[j].y); }
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32, vertices = vs, normals = ns, uv = uv, triangles = Enumerable.Range(0, v).ToArray() }; if (w.mat == "glow") { mesh.subMeshCount = 2; mesh.SetTriangles(Enumerable.Range(0, v).Where(j => ns[j - j % 3].z < -.95f).ToArray(), 0); mesh.SetTriangles(Enumerable.Range(0, v).Where(j => ns[j - j % 3].z >= -.95f).ToArray(), 1); } mesh.RecalculateTangents(); var g = new GameObject("letter", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(o, false); g.GetComponent<MeshFilter>().sharedMesh = mesh; g.GetComponent<MeshRenderer>().sharedMaterials = w.mat == "glow" ? new[] { m, m } : new[] { m };
            int k = i; var tr = g.transform; var rr = g.GetComponent<MeshRenderer>();
            letters.Add(t => { float x = Pop((t - w.t0 - k * w.dt) / w.len); tr.localPosition = new Vector3(0, -1.15f * (1 - x), 0); if (w.mat == "glow") { float on = Mathf.Clamp01((t - w.t0 - k * w.dt) / .08f); tr.localPosition = Vector3.zero; rr.enabled = true; var b = new MaterialPropertyBlock(); b.SetColor("_EmissionColor", c * w.glow * on); b.SetColor("_BaseColor", Color.Lerp(new Color(.05f, .05f, .06f), c, on)); rr.SetPropertyBlock(b, 0); b.SetColor("_EmissionColor", new Color(.85f, .36f, .10f) * .42f * on); b.SetColor("_BaseColor", new Color(.12f, .07f, .04f)); rr.SetPropertyBlock(b, 1); } });
        }
    }

    // ---- the app merges still scenery into big meshes; copy the pieces out again so that they can move
    readonly Dictionary<Renderer, GameObject> loose = new();
    void Split(IEnumerable<MeshRenderer> all)
    {
        int made = 0;
        foreach (var group in all.Where(r => r.isPartOfStaticBatch && !loose.ContainsKey(r)).GroupBy(r => r.GetComponent<MeshFilter>().sharedMesh))
        {
            var big = group.Key; var layout = big.GetVertexAttributes(); int streams = big.vertexBufferCount; var raw = new byte[streams][]; var stride = new int[streams];
            for (int i = 0; i < streams; i++) { using var b = big.GetVertexBuffer(i); stride[i] = b.stride; raw[i] = new byte[b.count * b.stride]; b.GetData(raw[i]); }
            byte[] ix; bool wide = big.indexFormat == IndexFormat.UInt32; using (var b = big.GetIndexBuffer()) { ix = new byte[b.count * b.stride]; b.GetData(ix); }
            foreach (var r in group)
            {
                int parts = r.sharedMaterials.Length, first = r.subMeshStartIndex; var subs = Enumerable.Range(first, parts).Where(k => k < big.subMeshCount).Select(k => big.GetSubMesh(k)).ToArray(); var lists = new List<int[]>(); int lo = int.MaxValue, hi = 0;
                foreach (var d in subs) { var a = new int[d.indexCount]; for (int j = 0; j < a.Length; j++) { int at = d.indexStart + j; a[j] = d.baseVertex + (wide ? BitConverter.ToInt32(ix, at * 4) : BitConverter.ToUInt16(ix, at * 2)); if (a[j] < lo) lo = a[j]; if (a[j] > hi) hi = a[j]; } lists.Add(a); }
                if (hi < lo) continue; int n = hi - lo + 1; var m = new Mesh(); m.SetVertexBufferParams(n, layout); for (int i = 0; i < streams; i++) m.SetVertexBufferData(raw[i], lo * stride[i], 0, n * stride[i], i); m.indexFormat = IndexFormat.UInt32; m.subMeshCount = lists.Count; for (int k = 0; k < lists.Count; k++) { var a = lists[k]; for (int j = 0; j < a.Length; j++) a[j] -= lo; m.SetIndices(a, subs[k].topology, k, false); } m.bounds = new Bounds(r.bounds.center, r.bounds.size);
                var g = new GameObject(r.name + " loose", typeof(MeshFilter), typeof(MeshRenderer)); g.GetComponent<MeshFilter>().sharedMesh = m; var q = g.GetComponent<MeshRenderer>(); q.sharedMaterials = r.sharedMaterials; q.shadowCastingMode = r.shadowCastingMode; loose[r] = g; made++;
            }
        }
        UnityEngine.Debug.Log("RISE pieces " + made);
    }
    // ---- the campus grows out of its plan
    void Rise(bool on)
    {
        var campus = GameObject.Find("Campus").transform; var units = new List<(Transform t, Vector3 p, Vector3 s, float tall, float wait)>(); Vector3 G = ex.tourTargets[9]; var hidden = new List<Renderer>(); var made = new List<GameObject>();
        Split(campus.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.bounds.center.y > -20));
        void Add(Transform t) { var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return; var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); if (b.min.y < -20 || b.size.y < .7f) return; float d = Vector3.Distance(new(b.center.x, 0, b.center.z), new(G.x, 0, G.z)); 
            var hold = t; if (rs.Any(r => loose.ContainsKey(r))) { hold = new GameObject(t.name).transform; hold.position = new(b.center.x, 0, b.center.z); made.Add(hold.gameObject); foreach (var r in rs) if (loose.TryGetValue(r, out var g)) { r.forceRenderingOff = true; hidden.Add(r); g.transform.SetParent(hold, true); } }
            units.Add((hold, hold.position, hold.localScale, b.max.y, Mathf.Clamp01(d / 420))); }
        foreach (Transform t in campus) { bool group = !t.GetComponent<Renderer>() && t.childCount > 12 && !t.name.StartsWith("Academic") && !t.name.StartsWith("Admin"); if (group) foreach (Transform u in t) Add(u); else if (!t.GetComponent<Terrain>()) Add(t); }
        foreach (var c in FindObjectsByType<CarController>(FindObjectsSortMode.None)) c.GetComponent<Rigidbody>().isKinematic = true;
        var rnd = new System.Random(5); var jit = units.Select(_ => (float)rnd.NextDouble()).ToArray(); UnityEngine.Debug.Log("RISE units " + units.Count);
        special = t0 => { float t = t0 - shot.yaw; for (int i = 0; i < units.Count; i++) { var u = units[i]; bool big = u.tall > 5.5f && !u.t.name.StartsWith("Palm") && !u.t.name.StartsWith("Tree"); float start = shot.speed * (u.wait * .62f + jit[i] * .06f + (big ? 0 : .22f)), x = Mathf.Clamp01((t - start) / (big ? 2.3f : .7f)); if (big) { x = 1 - Mathf.Pow(1 - x, 3.2f); u.t.position = u.p + Vector3.down * (u.tall + .6f) * (1 - x); } else u.t.localScale = u.s * Mathf.Max(.0001f, Pop(x)); } };
        undo = () => { foreach (var r in hidden) r.forceRenderingOff = false; foreach (var g in made) Destroy(g); loose.Clear(); foreach (var u in units) if (u.t) { u.t.position = u.p; u.t.localScale = u.s; } };
    }
    Action undo;

    void People(bool on) { foreach (var c in FindObjectsByType<Crowd>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { c.enabled = on; foreach (var w in c.walkers) w.person.Show(on); } }
    IEnumerator Stand(Vector3 p, float yaw) { var b = ex.GetComponent<CharacterController>(); b.enabled = false; ex.transform.position = p; b.enabled = true; Physics.SyncTransforms(); typeof(Explorer).GetField("yaw", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(ex, yaw); typeof(Explorer).GetField("lastMove", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(ex, Vector3.zero); if (ex.person) ex.person.transform.rotation = Quaternion.Euler(0, yaw, 0); yield return null; }

    IEnumerator Take(Shot s)
    {
        Time.timeScale = 1; Time.captureFramerate = 30; shot = null; frame = null; inRoom = null; special = null; undo = null; letters.Clear(); foreach (var g in props) Destroy(g); props.Clear(); GameInput.padMove = Vector2.zero; GameInput.padRun = false; ex.enabled = true;
        if (ex.mode == Explorer.Mode.Drive || Doorway.Inside || ex.mode != Explorer.Mode.Walk) { ex.GoTo(places.First(p => p.title == "Main gate")); yield return Skip(12); }
        ui.OpenForTest("hud"); root.style.display = s.ui ? DisplayStyle.Flex : DisplayStyle.None;
        Weather.Current = (WeatherKind)Enum.Parse(typeof(WeatherKind), s.weather); Weather.Settle(); if (s.k is { Length: > 0 } && s.k[0].h >= 0) dn.hour = s.k[0].h; dn.Apply(); grade.postExposure.Override(.35f + s.exposure);
        for (int i = 1; s.k != null && i < s.k.Length; i++) { K a = s.k[i - 1], b = s.k[i]; if (b.f == 0) b.f = a.f; if (b.h < 0) b.h = a.h; if (b.fog < 0) b.fog = a.fog; if (b.ap < 0) b.ap = a.ap; if (b.fd < 0) b.fd = a.fd; b.p = b.p is { Length: 3 } ? b.p : a.p; b.l = b.l is { Length: 3 } ? b.l : a.l; }
        if (s.page is { Length: > 0 }) { dn.hour = 9; dn.Apply(); ui.OpenForTest(s.page); }
        else if (s.act == "walk") { ex.person.Show(true); yield return Stand(V(s.at), s.yaw); frame = s.rel is { Length: > 0 } ? ex.person.transform : null; GameInput.padMove = Vector2.up * s.speed; if (s.speed > 1) { GameInput.padMove = Vector2.up; GameInput.padRun = true; } }
        else if (s.act == "drive")
        {
            yield return Stand(new Vector3(5.5f, 1.2f, -30), 0); ex.SetMode(Explorer.Mode.Drive); yield return Skip(10); var c = ex.Car; var rb = c.GetComponent<Rigidbody>();
            if (s.at is { Length: 3 }) { rb.position = V(s.at); rb.rotation = Quaternion.Euler(0, s.yaw, 0); c.transform.SetPositionAndRotation(V(s.at), Quaternion.Euler(0, s.yaw, 0)); rb.linearVelocity = c.transform.forward * s.speed; }
            GameInput.padMove = Vector2.up; frame = s.rel is { Length: > 0 } ? c.transform : null;
        }
        else if (s.room is { Length: > 0 })
        {
            bool found = false; foreach (var d in FindObjectsByType<Doorway>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(d => !d.interior && d.target.rooms.Any(r => r.name == s.room)).Take(1).ToArray())
            {
                yield return Stand(d.transform.position + Vector3.up * 1.05f, 0); yield return Skip(50); var r = d.target.rooms.First(r => r.name == s.room); var place = d.target.interior.transform; Vector3 c = r.area.center, h = r.area.extents; bool wide = h.x > h.z; Vector3 mid = place.TransformPoint(c); if (Physics.Raycast(mid, Vector3.down, out var hit, 30)) mid = hit.point; yield return Stand(mid + Vector3.up * 1.05f, 0); found = Doorway.Inside; float ground = mid.y;
                // rooms: x along the longer side and z across, both -1 to 1; y is metres above the floor
                inRoom = q => { var w = place.TransformPoint(c + (wide ? new Vector3(q.x * h.x, 0, q.z * h.z) : new Vector3(q.z * h.x, 0, q.x * h.z))); w.y = ground + q.y; return w; }; UnityEngine.Debug.Log($"ROOM {s.room} {r.area.size} inside {found}");
            }
            ex.person.Show(false);
        }
        if (s.act is not ("walk" or "drive") && !(s.page is { Length: > 0 }) && !(s.room is { Length: > 0 })) { ex.enabled = false; ex.person.Show(false); }
        People(s.special != "rise"); if (s.special == "rise") Rise(true); foreach (var w in s.words ?? new Word[0]) Put(w);
        shot = s.k is { Length: > 0 } ? s : null; now = 0; int sub = grab > 0 ? 1 : Mathf.Max(1, s.sub), n = Mathf.RoundToInt(s.sec * 30); yield return Skip(s.settle);
        Time.captureFramerate = 30 * sub; Time.fixedDeltaTime = Mathf.Min(.02f, 1f / (30 * sub) * s.slow); Time.timeScale = s.slow; if (s.act == "drive" && s.at is { Length: 3 }) { }
        int wide_ = Screen.width, high = Screen.height; float began = Time.realtimeSinceStartup; var tex = new Texture2D(wide_, high, TextureFormat.RGB24, false); var raw = new byte[wide_ * high * 3]; Process p = null; Stream pipe = null; var track = new StringBuilder("[");
        if (grab == 0)
        {
            string blur = sub > 1 ? $"tmix=frames={Mathf.Max(2, sub * 5 / 8)},select='eq(mod(n\\,{sub})\\,{sub - 1})'," : "";
            p = Process.Start(new ProcessStartInfo(Arg("-ffmpeg"), $"-y -v error -f rawvideo -pix_fmt rgb24 -s {wide_}x{high} -r {30 * sub} -i - -vf \"{blur}vflip,setpts=N/30/TB,scale=1920:1080\" -r 30 -c:v libx264 -preset veryfast -crf 12 -pix_fmt yuv420p \"{outDir}/{s.name}.mp4\"") { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true }); pipe = p.StandardInput.BaseStream;
        }
        for (int i = 0; i < n * sub; i++)
        {
            now = i / (30f * sub); yield return new WaitForEndOfFrame(); bool keep = grab == 0 || Enumerable.Range(0, grab).Any(g => i == Mathf.RoundToInt((n - 1) * (grab == 1 ? .5f : g / (grab - 1f))));
            if (keep)
            {
                tex.ReadPixels(new Rect(0, 0, wide_, high), 0, 0); if (grab == 0) { tex.GetRawTextureData<byte>().CopyTo(raw); for (int o = 0; o < raw.Length;) { int c = Mathf.Min(131072, raw.Length - o); for (int tries = 0; ; tries++) try { pipe.Write(raw, o, c); break; } catch (IOException) when (tries < 200) { System.Threading.Thread.Sleep(50); } o += c; } } else File.WriteAllBytes($"{outDir}/{s.name}-{i:000}.jpg", tex.EncodeToJPG(88));
            }
            if (i % sub == sub - 1 && s.tags is { Length: > 0 }) { track.Append(i < sub ? "[" : ",["); for (int j = 0; j < s.tags.Length; j++) { var w = V(s.tags[j].p); var q = view.WorldToViewportPoint(w); bool hid = Physics.Linecast(cam.position, w, out var hh) && (hh.point - w).magnitude > 6; track.Append(FormattableString.Invariant($"{(j > 0 ? "," : "")}[{q.x:0.0000},{1 - q.y:0.0000},{q.z:0.0},{(hid ? 1 : 0)}]")); } track.Append("]"); }
            yield return null;
        }
        if (p != null) { pipe.Close(); p.WaitForExit(); }
        if (s.tags is { Length: > 0 }) File.WriteAllText($"{outDir}/{s.name}.json", track.Append("]").ToString());
        Destroy(tex); undo?.Invoke(); shot = null; UnityEngine.Debug.Log($"CINE {s.name} {n} frames x{sub} in {Time.realtimeSinceStartup - began:0} s at {wide_}x{high}");
    }

    IEnumerator Start()
    {
        outDir = Arg("-out"); Directory.CreateDirectory(outDir); grab = int.Parse(Arg("-grab") ?? "0"); var only = Arg("-only")?.Split(','); Application.runInBackground = true; GameInput.keepPointer = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; AudioListener.volume = 0; Away();
        void Far(string f, float v) => ((float[])typeof(LookQuality).GetField(f, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null))[2] = v; Far("Shadow", 230); Far("Lamps", 420); Far("Lod", 3); Far("Grass", 40);
        ex = FindFirstObjectByType<Explorer>(); ui = FindFirstObjectByType<CampusUI>(); dn = FindFirstObjectByType<DayNight>(); cam = ex.cam; view = cam.GetComponent<Camera>(); root = FindFirstObjectByType<UIDocument>().rootVisualElement; places = FindObjectsByType<Place>(FindObjectsSortMode.None);
        foreach (var c in FindObjectsByType<Crowd>(FindObjectsSortMode.None)) { c.showWithin = 330; c.animateWithin = 140; }
        var profile = FindFirstObjectByType<Volume>().profile; profile.TryGet(out grade); dof = profile.Add<DepthOfField>(); dof.mode.Override(DepthOfFieldMode.Bokeh); dof.focalLength.Override(60); dof.active = false;
        for (float t = 0; t < 1.5f; t += Time.unscaledDeltaTime) yield return null; Away();
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp) { rp.msaaSampleCount = 4; rp.mainLightShadowmapResolution = 4096; }
        if (Arg("-dump") != null) { var s = new StringBuilder(); foreach (Transform t in GameObject.Find("Campus").transform) s.AppendLine($"{t.name} children {t.childCount} at {t.position}"); foreach (var p in places) s.AppendLine($"PLACE {p.title} at {p.transform.position} view {p.viewPoint}"); foreach (var d in FindObjectsByType<Doorway>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(d => !d.interior)) foreach (var r in d.target.rooms) s.AppendLine($"ROOM {d.transform.position} {r.name} {r.area.size}"); File.WriteAllText(outDir + "/dump.txt", s.ToString()); }
        foreach (var s in JsonUtility.FromJson<Reel>(File.ReadAllText(Arg("-cine"))).shots) if (only == null || only.Contains(s.name)) yield return Take(s);
        UnityEngine.Debug.Log("CINE finished"); Application.Quit();
    }
}
#endif
