using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// Mesh builder. Everything is in metres; faces are oriented by an outward hint, so winding is never a worry.
public class MB
{
    class Sub { public List<Vector3> v = new(), n = new(); public List<Vector2> u = new(); public List<int> t = new(); }
    readonly Dictionary<string, Sub> subs = new();
    public Matrix4x4 m = Matrix4x4.identity;
    Sub S(string k) { if (!subs.TryGetValue(k, out var s)) subs[k] = s = new Sub(); return s; }

    public void Poly(string mat, Vector3 hint, params Vector3[] p)
    {
        var n = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
        bool flip = Vector3.Dot(n, hint) < 0; if (flip) n = -n;
        var s = S(mat); int b = s.v.Count; var tan = new Vector3(n.z, 0, -n.x).normalized;
        foreach (var q in p)
        {
            s.v.Add(m.MultiplyPoint3x4(q)); s.n.Add(m.MultiplyVector(n).normalized);
            s.u.Add(Mathf.Abs(n.y) > .7f ? new Vector2(q.x, q.z) : new Vector2(Vector3.Dot(q, tan), q.y));
        }
        for (int i = 1; i < p.Length - 1; i++) { s.t.Add(b); s.t.Add(b + (flip ? i + 1 : i)); s.t.Add(b + (flip ? i : i + 1)); }
    }

    /// Polygon with explicit normals and UVs (ribbons, leaves, cylinders).
    public void Raw(string mat, Vector3[] p, Vector3[] n, Vector2[] u)
    {
        var s = S(mat); int b = s.v.Count;
        bool flip = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), n[0]) < 0;
        for (int i = 0; i < p.Length; i++) { s.v.Add(m.MultiplyPoint3x4(p[i])); s.n.Add(m.MultiplyVector(n[i]).normalized); s.u.Add(u[i]); }
        for (int i = 1; i < p.Length - 1; i++) { s.t.Add(b); s.t.Add(b + (flip ? i + 1 : i)); s.t.Add(b + (flip ? i : i + 1)); }
    }

    public void Box(string mat, float x0, float x1, float y0, float y1, float z0, float z1)
    {
        Vector3 V(float x, float y, float z) => new(x, y, z);
        Poly(mat, Vector3.forward, V(x0, y0, z1), V(x1, y0, z1), V(x1, y1, z1), V(x0, y1, z1));
        Poly(mat, Vector3.back, V(x0, y0, z0), V(x1, y0, z0), V(x1, y1, z0), V(x0, y1, z0));
        Poly(mat, Vector3.right, V(x1, y0, z0), V(x1, y0, z1), V(x1, y1, z1), V(x1, y1, z0));
        Poly(mat, Vector3.left, V(x0, y0, z0), V(x0, y0, z1), V(x0, y1, z1), V(x0, y1, z0));
        Poly(mat, Vector3.up, V(x0, y1, z0), V(x1, y1, z0), V(x1, y1, z1), V(x0, y1, z1));
        Poly(mat, Vector3.down, V(x0, y0, z0), V(x1, y0, z0), V(x1, y0, z1), V(x0, y0, z1));
    }

    public void Cyl(string mat, float x, float z, float y0, float y1, float r0, float r1, int seg = 14)
    {
        var c = new Vector3(x, 0, z);
        for (int i = 0; i < seg; i++)
        {
            float a = i * Mathf.PI * 2 / seg, b = (i + 1) * Mathf.PI * 2 / seg;
            Vector3 d = new(Mathf.Cos(a), 0, Mathf.Sin(a)), e = new(Mathf.Cos(b), 0, Mathf.Sin(b));
            Raw(mat, new[] { c + d * r0 + Vector3.up * y0, c + e * r0 + Vector3.up * y0, c + e * r1 + Vector3.up * y1, c + d * r1 + Vector3.up * y1 },
                new[] { d, e, e, d }, new[] { new Vector2(a * r0, y0), new Vector2(b * r0, y0), new Vector2(b * r0, y1), new Vector2(a * r0, y1) });
        }
    }

    /// Flat-sided prism, used for the eight-sided towers.
    public void Prism(string mat, float x, float z, float y0, float y1, float r, int seg)
    {
        var top = new Vector3[seg]; var c = new Vector3(x, y0, z); var up = Vector3.up * (y1 - y0);
        for (int i = 0; i < seg; i++)
        {
            float a = (i + .5f) * Mathf.PI * 2 / seg, b = (i + 1.5f) * Mathf.PI * 2 / seg;
            Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r, q = c + new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * r;
            Poly(mat, p + q - 2 * c, p, q, q + up, p + up); top[i] = p + up;
        }
        Poly(mat, Vector3.up, top);
    }

    static Vector2[] Arch(float w, float h, bool round)
    {
        if (!round) return new[] { new Vector2(-w / 2, 0), new Vector2(-w / 2, h), new Vector2(w / 2, h), new Vector2(w / 2, 0) };
        var l = new List<Vector2> { new(-w / 2, 0) };
        for (int i = 0; i <= 10; i++) { float a = Mathf.PI * (1 - i / 10f); l.Add(new(Mathf.Cos(a) * w / 2, h - w / 2 + Mathf.Sin(a) * w / 2)); }
        l.Add(new(w / 2, 0)); return l.ToArray();
    }

    /// Framed window on a wall facing +Z.
    public void Window(float x, float y, float z, float w, float h, bool round, string frame = "White", float fw = .13f)
    {
        var a = Arch(w, h, round); var o = Arch(w + fw * 2, h + fw, round); int n = a.Length; float f = z + .16f;
        Vector3 P(Vector2 p, float d) => new(x + p.x, y + p.y, d);
        var g = new Vector3[n]; var gn = new Vector3[n]; var gu = new Vector2[n]; int room = (int)(Mathf.Repeat(Mathf.Sin(x * 12.9f + y * 78.2f + z * 3.7f + m.m03 * .37f + m.m23 * .71f + m.m00 * 5.1f) * 4375.5f, 1) * 15.99f);
        // room size and a random number for the glass shader, see RasulGlass.shader
        for (int i = 0; i < n; i++) { g[i] = P(a[i], z + .03f); gn[i] = Vector3.forward; gu[i] = new(16 * (Mathf.Min(63, Mathf.RoundToInt(w * 8)) + 64 * room) + 8 + a[i].x, a[i].y + 32 * Mathf.CeilToInt(h * 4)); }
        Raw("Glass", g, gn, gu);
        var mid = new Vector2(0, h / 2);
        for (int i = 0; i < n - 1; i++)
        {
            Poly(frame, Vector3.forward, P(a[i], f), P(a[i + 1], f), P(o[i + 1], f), P(o[i], f));
            Vector3 away = (a[i] + a[i + 1]) / 2 - mid;
            Poly(frame, -away, P(a[i], f), P(a[i + 1], f), P(a[i + 1], z), P(a[i], z));
            Poly(frame, away, P(o[i], f), P(o[i + 1], f), P(o[i + 1], z), P(o[i], z));
        }
        Box(frame, x - w / 2 - fw - .05f, x + w / 2 + fw + .05f, y - .12f, y, z, z + .24f);
        Box("DarkFrame", x - .03f, x + .03f, y, y + h - .02f, z, z + .07f);
        Box("DarkFrame", x - w / 2, x + w / 2, y + h * .55f, y + h * .55f + .06f, z, z + .07f);
    }

    /// Wall section with a real arched opening; front at z, going back by thick.
    public void ArchWall(string mat, float x, float w, float h, float aw, float ah, float z, float thick)
    {
        Box(mat, x - w / 2, x - aw / 2, 0, h, z - thick, z); Box(mat, x + aw / 2, x + w / 2, 0, h, z - thick, z);
        var a = Arch(aw, ah, true); var b = Vector3.back * thick;
        for (int i = 1; i < a.Length - 2; i++)
        {
            Vector3 p = new(x + a[i].x, a[i].y, z), q = new(x + a[i + 1].x, a[i + 1].y, z), P = new(p.x, h, z), Q = new(q.x, h, z);
            Poly(mat, Vector3.forward, p, q, Q, P); Poly(mat, Vector3.back, p + b, q + b, Q + b, P + b);
            Poly(mat, new Vector3(x, ah - aw / 2, z) - (p + q) / 2, p, q, q + b, p + b); Poly(mat, Vector3.up, P, Q, Q + b, P + b);
        }
    }

    public void Pediment(string mat, float x, float half, float y, float rise, float z0, float z1)
    {
        Vector3 L(float z) => new(x - half, y, z); Vector3 R(float z) => new(x + half, y, z); Vector3 T(float z) => new(x, y + rise, z);
        Poly(mat, Vector3.forward, L(z1), R(z1), T(z1)); Poly(mat, Vector3.back, L(z0), R(z0), T(z0));
        Poly(mat, new(-1, 2, 0), L(z0), L(z1), T(z1), T(z0)); Poly(mat, new(1, 2, 0), R(z0), R(z1), T(z1), T(z0)); Poly(mat, Vector3.down, L(z0), R(z0), R(z1), L(z1));
    }

    /// Strip following a path between two sideways offsets (metres, right is positive).
    public void Ribbon(string mat, IList<Vector3> path, float o0, float o1, float y, float height = 0, bool closed = false)
    {
        float run = 0; int n = path.Count, count = closed ? n : n - 1; var U = Vector3.up;
        Vector3 Side(int i)
        {
            var from = path[closed ? (i - 1 + n) % n : Mathf.Max(i - 1, 0)]; var to = path[closed ? (i + 1) % n : Mathf.Min(i + 1, n - 1)];
            var dir = (to - from).normalized; return new(dir.z, 0, -dir.x);
        }
        for (int i = 0; i < count; i++)
        {
            int j = (i + 1) % n; Vector3 p = path[i], q = path[j], s = Side(i), t = Side(j), up = U * y; float end = run + (q - p).magnitude;
            Vector3 a = p + s * o0 + up, b = p + s * o1 + up, d = q + t * o1 + up, e = q + t * o0 + up;
            Raw(mat, new[] { a, b, d, e }, new[] { U, U, U, U }, new[] { new Vector2(o0, run), new Vector2(o1, run), new Vector2(o1, end), new Vector2(o0, end) });
            if (height > 0)
            {
                var h = Vector3.down * height; var uv = new[] { new Vector2(0, run), new Vector2(0, end), new Vector2(height, end), new Vector2(height, run) };
                Raw(mat, new[] { a, e, e + h, a + h }, new[] { -s, -t, -t, -s }, uv); Raw(mat, new[] { b, d, d + h, b + h }, new[] { s, t, t, s }, uv);
            }
            run = end;
        }
    }

    public void Disc(string mat, float r, float y, int seg = 64)
    {
        var p = new Vector3[seg]; for (int i = 0; i < seg; i++) { float a = i * Mathf.PI * 2 / seg; p[i] = new(r * Mathf.Cos(a), y, r * Mathf.Sin(a)); }
        Poly(mat, Vector3.up, p);
    }

    /// Dirt gathered along the foot of a rectangular building: darkens the join on the ground and on the wall. y is the ground height.
    public void Stains(float x0, float x1, float z0, float z1, float y = .02f, float wide = 1.1f, float high = .8f)
    {
        var c = new[] { new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1) };
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = c[i], b = c[(i + 1) % 4], d = (b - a).normalized, o = new(d.z, 0, -d.x), U = Vector3.up; float len = (b - a).magnitude; var uv = new[] { new Vector2(0, 0), new Vector2(len, 0), new Vector2(len + wide, 1), new Vector2(-wide, 1) };
            Raw("Grime", new[] { a, b, b + (o + d) * wide, a + (o - d) * wide }, new[] { U, U, U, U }, uv);
            var w = o * .012f; uv[2].x = len; uv[3].x = 0; if (high > 0) Raw("Grime", new[] { a + w, b + w, b + w + U * high, a + w + U * high }, new[] { o, o, o, o }, uv);
        }
    }

    public GameObject Make(string name, Transform parent, bool collide = true, bool isStatic = true)
    {
        var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var mats = new List<Material>(); var tris = new List<List<int>>();
        foreach (var kv in subs) { int b = v.Count; v.AddRange(kv.Value.v); n.AddRange(kv.Value.n); u.AddRange(kv.Value.u); tris.Add(kv.Value.t.ConvertAll(i => i + b)); mats.Add(Kit.M(kv.Key)); }
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, u); mesh.subMeshCount = tris.Count;
        for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh, $"Assets/Generated/Meshes/{name}.asset");
        var g = new GameObject(name); g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
        if (collide) g.AddComponent<MeshCollider>().sharedMesh = mesh;
        g.isStatic = isStatic; return g;
    }
}

/// Generated textures and materials.
public static class Kit
{
    // Each of our own shaders can be switched off here; the materials then use plain URP Lit (the sky: Unity's panoramic skybox).
    // They also fall back by themselves if a shader is missing or does not compile.
    public static bool SurfaceShader = true, LeafShader = true, GlassShader = true, SkyShader = true, WaterShader = true;

    const string T = "Assets/Generated/Textures/", MP = "Assets/Generated/Materials/";
    static readonly Dictionary<string, Material> mats = new();
    public static Material M(string n) => mats.TryGetValue(n, out var m) ? m : throw new Exception("No material " + n);
    public static Texture2D Load(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(T + n + ".png");
    static Color C(float r, float g, float b) => new(r, g, b);

    /// Our shader if it is wanted and works on this machine, else null.
    public static Shader Own(string name, bool wanted)
    {
        if (!wanted) return null; var s = Shader.Find(name);
        if (s && s.isSupported && !ShaderUtil.ShaderHasError(s)) return s;
        Debug.LogWarning($"{name} is not usable, a plain Unity shader is used instead"); return null;
    }
    static Shader surface, leaf, glass; static Texture2D macro;

    /// Weathering per texture: broad colour change, rain streaks, dust near the ground. Only these textures use Rasul/Surface.
    static readonly Dictionary<string, (float broad, float streak, float dust)> weather = new()
    {
        ["brick"] = (.18f, .10f, .55f), ["buff"] = (.18f, .10f, .45f), ["plaster"] = (.09f, .12f, .45f), ["paver"] = (.20f, 0, .22f), ["asphalt"] = (.32f, 0, .16f),
        ["grass"] = (.50f, 0, .10f), ["dry"] = (.45f, 0, .20f), ["dirt"] = (.40f, .1f, 0), ["hedge"] = (.30f, 0, .25f), ["kerb"] = (.20f, .1f, .5f),
    };
    /// How a picture may be shifted to hide repetition (steps per picture that keep the pattern whole), joint depth in metres, and how readily puddles stand on it.
    static readonly Dictionary<string, (float sx, float sy, float relief, float puddles)> build = new()
    {
        ["brick"] = (16, 24, .012f, 0), ["buff"] = (8, 12, .012f, 0), ["paver"] = (12, 8, .007f, .7f), ["asphalt"] = (512, 512, 0, 1), ["plaster"] = (512, 512, 0, .4f), ["grass"] = (512, 512, 0, 0), ["dry"] = (512, 512, 0, 0), ["dirt"] = (512, 512, 0, .8f), ["hedge"] = (512, 512, 0, 0),
    };
    /// Average colour of each picture in linear light, so grass blades can match the ground under them.
    static readonly Dictionary<string, Color> mean = new();
    public static Color MeanOf(string tex) => mean[tex];
    static Color Mean(LookTex.Pic p) { double r = 0, g = 0, b = 0, w = 1e-6; bool cut = p.height == null; foreach (var c in p.c) { if (cut && c.a <= .4f) continue; var q = c.linear; r += q.r; g += q.g; b += q.b; w++; } return new Color((float)(r / w), (float)(g / w), (float)(b / w)); }
    /// Real size of a picture against the size its materials ask for, so bricks and slabs keep their true size.
    /// Painted brick covers 16 x 48 bricks, twice the usual 8 x 24. Photos cover about one metre of brick and two of paving.
    static Vector2 Stretch(string tex) => LookPhoto.Has(tex) ? tex switch { "brick" => new(.533f, .544f), "buff" => new(.543f, .556f), "paver" => new(.833f, 1.25f), "plaster" => new(.66f, .66f), "palebark" => new(1, .6f), _ => Vector2.one } : tex == "brick" ? Vector2.one * 2 : Vector2.one;
    /// Photographed walls only shift by two whole courses; rubble-like stone not at all.
    static (float sx, float sy, float relief, float puddles) Steps(string tex, (float sx, float sy, float relief, float puddles) h) => !LookPhoto.Has(tex) ? h : tex switch { "brick" => (1, 6, .008f, h.puddles), "buff" => (1, 1, .010f, h.puddles), "paver" => (1, 6, .006f, h.puddles), _ => h };

    static void Write(string name, int w, int h, Color[] px, bool alpha)
    {
        var t = new Texture2D(w, h, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false); t.SetPixels(px);
        File.WriteAllBytes(T + name + ".png", t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
    }

    public static Material Add(string name, string tex, float tx, float ty, float smooth, Color? col = null, float metal = 0, float bump = 1)
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit"); (float broad, float streak, float dust) age = default;
        bool aged = tex != null && surface && !name.StartsWith("Int") && weather.TryGetValue(tex, out age);
        var m = new Material(aged ? surface : lit) { name = name, enableInstancing = true };
        m.SetColor("_BaseColor", col ?? Color.white); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        if (tex != null)
        {
            var k = Stretch(tex); m.SetTexture("_BaseMap", Load(tex)); m.SetTextureScale("_BaseMap", new Vector2(1 / (tx * k.x), 1 / (ty * k.y)));
            var n = Load(tex + "_n"); if (n) { m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
            if (weather.ContainsKey(tex)) { m.SetFloat("_SmoothnessTextureChannel", 1); m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"); m.SetFloat("_Smoothness", Mathf.Min(1, smooth * 1.7f)); }
        }
        if (aged) { m.SetTexture("_Macro", macro); m.SetFloat("_DetailAlbedoMapScale", age.broad); m.SetFloat("_DetailNormalMapScale", age.streak); m.SetFloat("_Parallax", age.dust); if (build.TryGetValue(tex, out var h)) { h = Steps(tex, h); m.SetFloat("_ClearCoatMask", h.sx * h.sy > 1 ? 1 : 0); m.SetTextureScale("_DetailAlbedoMap", new Vector2(h.sx, h.sy)); m.SetFloat("_ClearCoatSmoothness", h.relief); m.SetFloat("_Cutoff", h.puddles); } }
        AssetDatabase.CreateAsset(m, MP + name + ".mat"); mats[name] = m; return m;
    }

    public const float GrassDistance = 22; public static readonly Color LawnTint = new(.94f, .92f, .86f);
    /// Cut-out leaves, seen from both sides.
    static Material Foliage(string name, string tex, Color c, bool grass = false)
    {
        var m = Add(name, tex, 1, 1, .12f, c); if (leaf) m.shader = leaf;
        m.SetFloat("_Smoothness", .16f); m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .4f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_AlphaToMask", 1); m.SetFloat("_Cull", 0); m.doubleSidedGI = true;
        if (leaf) { m.SetFloat("_DetailAlbedoMapScale", grass ? .35f : .28f); m.SetFloat("_DetailNormalMapScale", grass ? .25f : .42f); m.SetFloat("_Parallax", 1); m.SetFloat("_ClearCoatMask", grass ? 1 : 0); m.SetFloat("_ClearCoatSmoothness", GrassDistance - 4); }
        if (leaf) m.SetTexture("_Macro", macro);
        m.renderQueue = 2450; m.SetOverrideTag("RenderType", "TransparentCutout"); return m;
    }

    /// Blades in the colour of the ground picture they stand on, drawn right after the contact shading, which would turn close-set cards black.
    static void Blades(string name, string tex, string ground, Color tint, Color tip)
    {
        var g = mean[ground] * tint.linear; g.a = 1; var m = Foliage(name, tex, g.gamma, true); if (!leaf) { m.SetColor("_BaseColor", tint); return; }
        var b = mean[tex]; m.SetFloat("_BumpScale", 1 / Mathf.Max(.02f, .2126f * b.r + .7152f * b.g + .0722f * b.b)); m.SetFloat("_DetailAlbedoMapScale", weather[ground].broad); m.SetFloat("_DetailNormalMapScale", .30f); m.SetColor("_SpecColor", tip); m.renderQueue = 2505;
    }

    /// Thin stain laid just above a surface; soft edges come from the picture's alpha.
    static void Stain(string name, string tex, float tx = 1, float ty = 1)
    {
        var m = Add(name, tex, tx, ty, .08f); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", 10); m.SetFloat("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_SpecularHighlights", 0); m.SetFloat("_EnvironmentReflections", 0);
        m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 2950; m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false);
    }

    public static void Build()
    {
        mats.Clear(); mean.Clear(); var clock = System.Diagnostics.Stopwatch.StartNew(); macro = null;
        surface = Own("Rasul/Surface", SurfaceShader); leaf = Own("Rasul/Leaf", LeafShader); glass = Own("Rasul/Glass", GlassShader);
        foreach (var (name, make) in LookTex.All)
        {
            var p = make(); mean[name] = Mean(p); if (name == "grass") mean[name] *= new Color(.95f, 1.25f, 1.6f);      // fresher than painted
            Color[] relief = null;
            var photo = name switch { "blades" => LookPhoto.Grass(false), "straw" => LookPhoto.Grass(true), "broad" => LookPhoto.Shoot(mean[name]), _ => LookPhoto.Make(name, mean[name], out relief) }; if (photo != null) { p = photo; mean[name] = Mean(p); }
            Write(name, p.w, p.h, p.c, true); if (relief != null) Write(name + "_n", p.w, p.h, relief, false); else if (p.bump > 0) Write(name + "_n", p.w, p.h, LookTex.Normals(p), false);
        }
        foreach (var name in LookPhoto.Extra) { var p = LookPhoto.Make(name, null, out var relief); if (p == null) continue; Write(name, p.w, p.h, p.c, true); if (relief != null) Write(name + "_n", p.w, p.h, relief, false); if (name == "wood") { var up = new Color[p.c.Length]; for (int i = 0; i < up.Length; i++) up[i] = p.c[i % p.w * p.w + i / p.w]; Write("wood_up", p.w, p.h, up, true); } }
        if (!Own("Rasul/Sky", SkyShader)) Sky();
        AssetDatabase.Refresh();
        foreach (var f in Directory.GetFiles(T, "*.png"))
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(f.Replace('\\', '/')); string n = Path.GetFileNameWithoutExtension(f);
            if (n.EndsWith("_n")) ti.textureType = TextureImporterType.NormalMap;
            ti.anisoLevel = n is "asphalt" or "paver" or "brick" or "kerb" or "grass" ? 8 : 4; ti.wrapMode = TextureWrapMode.Repeat; ti.maxTextureSize = 2048;
            if (n is "macro" or "clouds") { ti.sRGBTexture = false; ti.anisoLevel = 1; ti.alphaSource = TextureImporterAlphaSource.None; }
            if (LookTex.SeeThrough(n))
            {
                ti.alphaIsTransparency = true;
                if (n is "soft" or "decals") ti.wrapMode = TextureWrapMode.Clamp;
                else if (n is "wear" or "silt") { ti.wrapModeU = TextureWrapMode.Clamp; ti.wrapModeV = TextureWrapMode.Repeat; }
                else if (n == "grime") { ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp; }
                else { ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = .4f; ti.anisoLevel = 2; }     // leaves repeat, because uv.x also carries shade
                if (n is "blades" or "straw" or "treeline") { ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp; }
            }
            if (n == "sky") { ti.mipmapEnabled = false; ti.wrapModeV = TextureWrapMode.Clamp; }
            ti.SaveAndReimport();
        }
        macro = Load("macro");

        Add("Brick", "brick", 1.84f, 1.8f, .14f); Add("BrickDark", "brick", 1.84f, 1.8f, .14f, C(.70f, .62f, .62f)); Add("Buff", "buff", 1.84f, 1.8f, .12f);
        Add("White", "plaster", 3, 3, .2f, C(.93f, .91f, .86f)); Add("Cream", "plaster", 3, 3, .2f, C(.86f, .78f, .64f)); Add("RoofCream", "plaster", 2, 2, .25f, C(.90f, .86f, .76f));
        Tune(Add("Marble", "plaster", 2, 2, .55f, C(.95f, .94f, .91f), 0, .2f), .10f, .08f, .35f); Tune(Add("Roof", "plaster", 4, 4, .1f, C(.60f, .57f, .52f)), .45f, .1f, .5f); Tune(Add("BlackStone", "plaster", 2, 2, .62f, C(.085f, .085f, .09f), 0, .1f), .2f, 0, .35f);
        Add("Paver", "paver", 2.4f, 1.6f, .18f); Add("PaverPink", "paver", 2.4f, 1.6f, .18f, C(.92f, .66f, .60f)); Add("PaverGrey", "paver", 2.4f, 1.6f, .22f, C(.62f, .63f, .65f)); Add("PaverRed", "paver", 2.4f, 1.6f, .2f, C(.80f, .42f, .36f));
        Add("Asphalt", "asphalt", 3, 3, .14f, null, 0, .6f); Add("Lawn", "grass", 3.4f, 3.4f, .05f, LawnTint); Add("Kerb", "kerb", 1, 2.4f, .22f);
        Tune(Add("RoadWhite", "plaster", 2, 2, .2f, C(.84f, .84f, .81f)), .7f, 0, .7f); Tune(Add("RoadYellow", "plaster", 2, 2, .2f, C(.88f, .66f, .14f)), .7f, 0, .7f);
        var g = Add("Glass", null, 1, 1, .94f, C(.10f, .14f, .17f)); if (glass) { g.shader = glass; g.SetColor("_SpecColor", C(.60f, .65f, .67f)); Tune(g, 1.6f, .02f, .42f); }
        Add("DarkFrame", null, 1, 1, .4f, C(.09f, .08f, .08f)); Add("Bronze", null, 1, 1, .45f, C(.20f, .145f, .10f), .35f);
        if (LookPhoto.Has("wood")) Add("DarkWood", "wood_up", .9f, .9f, .42f, C(.80f, .74f, .70f)); else Add("DarkWood", "bark", .5f, 2, .3f, C(.42f, .26f, .17f), 0, .25f); Add("BlackMetal", null, 1, 1, .5f, C(.035f, .035f, .04f), .5f); Add("Steel", null, 1, 1, .5f, C(.55f, .57f, .59f), .7f);
        Add("SignDark", null, 1, 1, .4f, C(.09f, .09f, .10f)); Add("SignGrey", null, 1, 1, .4f, C(.24f, .25f, .27f)); Add("SignWhite", null, 1, 1, .4f, Color.white);
        Add("Navy", null, 1, 1, .5f, C(.04f, .10f, .30f)); Add("SignBlue", null, 1, 1, .5f, C(.03f, .25f, .60f));
        Water("Water", false); Water("WaterFall", true);
        Add("Bark", "bark", .8f, 1.6f, .1f); Add("PalmBark", "palmbark", .8f, 1.1f, .1f); Add("PaleBark", "palebark", .8f, 2.2f, .15f);
        Add("Plastic", null, 1, 1, .35f, C(.80f, .80f, .77f)); Add("TankBlue", null, 1, 1, .4f, C(.10f, .22f, .42f)); Add("Concrete", "plaster", 2.5f, 2.5f, .1f, C(.62f, .60f, .56f)); Add("Hedge", "hedge", 1, 1, .15f, C(1, 1, .92f));
        Add("FarLand", null, 1, 1, .02f, C(.47f, .45f, .28f)); Add("VillageBrick", null, 1, 1, .1f, C(.62f, .42f, .33f)); Add("VillageCream", null, 1, 1, .1f, C(.84f, .78f, .66f)); Add("VillageWhite", null, 1, 1, .1f, C(.88f, .87f, .83f)); Add("VillagePink", null, 1, 1, .1f, C(.82f, .64f, .52f)); Add("VillageRoof", null, 1, 1, .05f, C(.58f, .53f, .46f));
        var lamp = Add("LampGlow", null, 1, 1, .5f, C(.95f, .92f, .82f)); lamp.EnableKeyword("_EMISSION"); lamp.SetColor("_EmissionColor", Color.black); lamp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        Foliage("Leaf", "leaf", C(.86f, .84f, .78f)); Foliage("LeafDark", "leaf", C(.60f, .64f, .56f)); Foliage("LeafGrey", "euca", C(.78f, .80f, .76f)); Foliage("LeafNeem", "neem", C(.76f, .76f, .70f)); Foliage("LeafBroad", "broad", C(.80f, .80f, .74f));
        Foliage("Flower", "flower", C(.95f, .95f, .92f)); Foliage("Frond", "frond", C(.84f, .84f, .78f)); Blades("Tuft", "blades", "grass", LawnTint, C(.44f, .55f, .20f)); Blades("Straw", "straw", "dry", Color.white, C(.68f, .62f, .37f));
        var line = Foliage("TreeLine", "treeline", C(.75f, .76f, .70f)); if (leaf) Tune(line, 0, 0, 0);
        Stain("Grime", "grime", 2.5f); Stain("Wear", "wear", 1, 9); Stain("Silt", "silt", 1, 7); Stain("Decals", "decals");
        var spray = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Spray" };
        spray.SetTexture("_BaseMap", Load("soft")); spray.SetColor("_BaseColor", new Color(.9f, .96f, 1, .5f)); spray.SetFloat("_Surface", 1); spray.SetFloat("_ZWrite", 0); spray.SetFloat("_SrcBlend", 5); spray.SetFloat("_DstBlend", 10);
        spray.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); spray.SetOverrideTag("RenderType", "Transparent"); spray.renderQueue = 3000; AssetDatabase.CreateAsset(spray, MP + "Spray.mat"); mats["Spray"] = spray;
        var rain = new Material(spray) { name = "Rain" }; rain.SetColor("_BaseColor", new Color(.74f, .80f, .86f, .34f)); AssetDatabase.CreateAsset(rain, MP + "Rain.mat"); mats["Rain"] = rain;
        var pool = new Material(spray) { name = "LampPool" }; Glow(pool); pool.SetColor("_BaseColor", new Color(0, 0, 0, 0)); AssetDatabase.CreateAsset(pool, MP + "LampPool.mat"); mats["LampPool"] = pool;
        Debug.Log($"LOOK textures and materials: {clock.Elapsed.TotalSeconds:0} s");
    }
    static void Water(string name, bool falls)
    {
        var m = Add(name, null, 1, 1, .96f, falls ? C(.75f, .85f, .88f) : C(.10f, .30f, .36f)); var s = Own("Rasul/Water", WaterShader); if (!s) return;
        m.shader = s; m.SetTexture("_Macro", macro); m.SetColor("_BaseColor", C(.13f, .40f, .42f)); m.SetColor("_Shallow", C(.40f, .66f, .67f)); m.SetFloat("_Falls", falls ? 1 : 0); m.SetFloat("_ZWrite", falls ? 0 : 1); m.SetFloat("_Ring", 3.9f); m.SetVector("_Centre", CampusBuilder.Garden); m.renderQueue = falls ? 2920 : 2910;
    }
    /// Light added to the ground round a lamp post. DayNight switches it by its colour.
    static void Glow(Material m) { m.SetTexture("_BaseMap", Load("soft")); m.SetFloat("_Surface", 1); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 1); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 2960; }
    /// The three numbers our shaders read. See the property names in each shader. Plain URP Lit ignores them.
    static void Tune(Material m, float a, float b, float c) { m.SetFloat("_DetailAlbedoMapScale", a); m.SetFloat("_DetailNormalMapScale", b); m.SetFloat("_Parallax", c); }

    /// Hazy Punjab sky with thin cloud, as a 360-degree picture. Only for the fallback skybox.
    static void Sky()
    {
        const int X = 2048, Y = 1024; var px = new Color[X * Y]; Color haze = DayNight.Haze, blue = C(.36f, .57f, .82f);
        for (int y = 0; y < Y; y++) for (int x = 0; x < X; x++)
        {
            float el = ((y + .5f) / Y - .5f) * Mathf.PI, az = x * Mathf.PI * 2 / X, up = Mathf.Max(0, Mathf.Sin(el)); var c = Color.Lerp(haze, blue, Mathf.Pow(up, .55f));
            if (up > .02f)
            {
                float k = Mathf.Cos(el) / (up + .12f), u = Mathf.Cos(az) * k * .035f, v = Mathf.Sin(az) * k * .05f;
                float n = LookTex.N(u, v, 64, 64) * .45f + LookTex.N(u, v, 128, 128, 1) * .25f + LookTex.N(u, v, 256, 256, 2) * .16f + LookTex.N(u, v, 512, 512, 3) * .14f;
                c = Color.Lerp(c, C(.97f, .97f, .98f), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.46f, .78f, n)) * .75f * Mathf.InverseLerp(.02f, .2f, up));
            }
            px[y * X + x] = c;
        }
        Write("sky", X, Y, px, false);
    }
}
