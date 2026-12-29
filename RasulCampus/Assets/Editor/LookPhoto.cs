using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

/// Photographed surfaces (Poly Haven, CC0) in place of the painted ones. The photo gives grain and relief, the painted picture gives the colour:
/// every photo is tinted to the average colour of the painting it replaces, which was matched to footage of the campus.
/// Without the source files everything falls back to the painted pictures.
public static class LookPhoto
{
    const string Dir = "Assets/Textures/PolyHaven/";
    class Source { public string file; public int size; public float contrast = 1, flatten, plain; public char relief = ' '; public bool lawn, matt; }
    static readonly Dictionary<string, Source> sources = new()
    {
        ["brick"] = new() { file = "large_red_bricks/large_red_bricks_{0}_2k", size = 1024, contrast = .85f, relief = 'r' },
        ["buff"] = new() { file = "white_sandstone_bricks_03/white_sandstone_bricks_03_{0}_2k", size = 1024, contrast = .8f, relief = 'd' },
        ["plaster"] = new() { file = "white_stucco/white_stucco_{0}_1k", size = 1024, flatten = .8f },
        ["asphalt"] = new() { file = "clean_asphalt/clean_asphalt_{0}_2k", size = 2048, contrast = .9f, flatten = .8f },
        ["paver"] = new() { file = "concrete_pavers/concrete_pavers_{0}_2k", size = 2048, contrast = .75f, flatten = .4f, relief = 'd' },
        ["grass"] = new() { file = "leafy_grass/leafy_grass_{0}_2k", size = 2048, contrast = 1.15f, flatten = .9f, lawn = true, matt = true },
        ["dry"] = new() { file = "withered_grass/withered_grass_{0}_1k", size = 1024, contrast = .8f, flatten = .9f, matt = true },
        ["dirt"] = new() { file = "dirt_floor/dirt_floor_{0}_1k", size = 1024, contrast = .9f, flatten = .8f, matt = true },
        ["palebark"] = new() { file = "eucalyptus_bark/eucalyptus_bark_{0}_1k", size = 1024, contrast = .7f, flatten = .6f, plain = .75f },
        // for the rooms, in their own colours
        ["tiles"] = new() { file = "interior_tiles/interior_tiles_{0}_1k", size = 1024, flatten = .5f },
        ["wood"] = new() { file = "dark_wood/dark_wood_{0}_1k", size = 1024, flatten = .3f },
    };
    public static readonly string[] Extra = { "tiles", "wood" };

    static string Find(Source s, string kind) => Dir + string.Format(s.file, kind) + ".jpg";
    public static bool Has(string name) => sources.TryGetValue(name, out var s) && File.Exists(Find(s, "diff"));

    /// Pixels of a picture, bottom row first, reduced to the wanted size by averaging.
    static Color32[] Read(string path, int size)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); if (!t.LoadImage(File.ReadAllBytes(path))) throw new Exception("Cannot read " + path);
        var a = t.GetPixels32(); int w = t.width, k = Mathf.Max(1, w / size); UnityEngine.Object.DestroyImmediate(t); if (k == 1) return a;
        int n = w / k; var o = new Color32[n * n];
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++) { int r = 0, g = 0, b = 0; for (int j = 0; j < k; j++) for (int i = 0; i < k; i++) { var c = a[(y * k + j) * w + x * k + i]; r += c.r; g += c.g; b += c.b; } o[y * n + x] = new Color32((byte)(r / (k * k)), (byte)(g / (k * k)), (byte)(b / (k * k)), 255); }
        });
        return o;
    }

    /// Photo version of a painted picture, or null. normal receives the photo's own normal map.
    public static LookTex.Pic Make(string name, Color? mean, out Color[] normal)
    {
        normal = null; if (!Has(name)) return null; var s = sources[name]; int n = s.size;
        var pic = Tint(Read(Find(s, "diff"), n), File.Exists(Find(s, "arm")) ? Read(Find(s, "arm"), n) : null, n, mean, s.contrast, s.flatten, s.relief, s.lawn, s.plain);
        // the terrain takes alpha as shine: open ground must stay matt, or it mirrors the sky and turns pale blue
        if (s.matt) for (int i = 0; i < pic.c.Length; i++) pic.c[i].a *= .1f;
        if (File.Exists(Find(s, "nor_gl"))) { var q = Read(Find(s, "nor_gl"), n); normal = new Color[q.Length]; for (int i = 0; i < q.Length; i++) normal[i] = q[i]; }
        return pic;
    }

    static float Step(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }

    /// Recolours a photo. wanted is the average colour in linear light, null keeps the photo's own. plain 0..1 takes out colour differences within the photo. flatten evens out big light and dark patches, which would show the repetition.
    /// Alpha becomes shine, and is low in the joints: relief 'r' finds pale mortar between red bricks, 'd' dark joints.
    public static LookTex.Pic Tint(Color32[] d, Color32[] arm, int n, Color? wanted, float contrast, float flatten, char relief, bool lawn, float plain = 0)
    {
        var lin = new float[256]; for (int i = 0; i < 256; i++) lin[i] = Mathf.Pow(i / 255f, 2.2f);
        const int G = 8; var cell = new float[G, G]; double sr = 0, sg = 0, sb = 0, rough = 0; int per = n / G;
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            var c = d[y * n + x]; float r = lin[c.r], g = lin[c.g], b = lin[c.b]; sr += r; sg += g; sb += b; cell[y / per, x / per] += .2126f * r + .7152f * g + .0722f * b; if (arm != null) rough += arm[y * n + x].g;
        }
        double all = (double)n * n; float mr = (float)(sr / all), mg = (float)(sg / all), mb = (float)(sb / all), ml = .2126f * mr + .7152f * mg + .0722f * mb, mRough = (float)(rough / all) / 255; var mean = wanted ?? new Color(mr, mg, mb); for (int y = 0; y < G; y++) for (int x = 0; x < G; x++) cell[y, x] /= per * per * ml;
        var p = new LookTex.Pic { w = n, h = n, c = new Color[n * n], height = new float[n * n], bump = 1 };
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                var c = d[y * n + x]; float r = lin[c.r] / mr, g = lin[c.g] / mg, b = lin[c.b] / mb;
                float fx = x / (float)per - .5f, fy = y / (float)per - .5f; int i = Mathf.FloorToInt(fx), j = Mathf.FloorToInt(fy); fx -= i; fy -= j; int i0 = (i + G) % G, i1 = (i + 1) % G, j0 = (j + G) % G, j1 = (j + 1) % G;
                float patch = Mathf.Lerp(Mathf.Lerp(cell[j0, i0], cell[j0, i1], fx), Mathf.Lerp(cell[j1, i0], cell[j1, i1], fx), fy), even = 1 / Mathf.Lerp(1, Mathf.Max(.2f, patch), flatten); r *= even; g *= even; b *= even;
                float light = (.2126f * mr * r + .7152f * mg * g + .0722f * mb * b) / ml, h = 1;
                r = Mathf.Lerp(r, light, plain); g = Mathf.Lerp(g, light, plain); b = Mathf.Lerp(b, light, plain);
                if (lawn)
                {   // only the light and dark of the photo is kept, so its fallen leaves turn green too
                    float leaf = 1 - Step(.92f, 1.06f, (c.g + 1f) / (c.r + 1f)); light = Mathf.Lerp(light, Mathf.Min(light, .95f), leaf); r = light * (1 + .10f * leaf); g = light; b = light * (1 - .05f * leaf);
                }
                else if (relief == 'r') h = Step(.36f, .56f, (c.r - c.b) / (c.r + 1f)); else if (relief == 'd') h = Step(.30f, .70f, light);
                float K(float v, float m) => Mathf.Pow(Mathf.Clamp01(m * Mathf.Pow(Mathf.Max(v, .001f), contrast)), 1 / 2.2f);
                float shine = .46f; if (arm != null) { var a = arm[y * n + x]; shine = Mathf.Clamp(.46f - (a.g / 255f - mRough) * .9f, .2f, .7f) * Mathf.Lerp(.7f, 1, a.r / 255f); }
                p.c[y * n + x] = new Color(K(r, mean.r), K(g, mean.g), K(b, mean.b), Mathf.Lerp(.20f, shine, h)); p.height[y * n + x] = h;
            }
        });
        return p;
    }

    // ---------- plants: photographed sprigs and leaves stuck onto our own cards ----------
    /// A cut-out in a 1024 picture: box, and the point where it grows from. Pixels from the top left.
    readonly struct Cut { public readonly int x0, y0, x1, y1, bx, by; public Cut(int x0, int y0, int x1, int y1, int bx, int by) { this.x0 = x0; this.y0 = y0; this.x1 = x1; this.y1 = y1; this.bx = bx; this.by = by; } }
    static readonly Cut[] sprigs = { new(374, 28, 484, 322, 402, 316), new(548, 30, 682, 238, 630, 234), new(48, 428, 192, 555, 108, 548), new(284, 414, 474, 552, 374, 546), new(550, 368, 728, 560, 670, 553), new(794, 325, 962, 566, 914, 558) };
    static readonly Cut[] leaves = { new(238, 655, 338, 942, 309, 936), new(380, 714, 492, 950, 463, 946), new(562, 700, 654, 902, 627, 897), new(620, 393, 714, 598, 684, 594) };

    /// Sticks one cut-out into the picture with its base at (x, y), pointing along angle (0 = up), sx and sy pixels per source pixel.
    static void Stick(Color[] to, int W, int H, Color32[] from, Func<Color32, int, float> alpha, Cut c, float x, float y, float angle, float sx, float sy, float tone, int lo, int hi)
    {
        float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle), far = Mathf.Max((c.x1 - c.x0) * Mathf.Abs(sx), (c.by - c.y0) * sy) * 1.3f + 2;
        for (int py = Mathf.Max(0, (int)(y - far)); py < Mathf.Min(H, y + far); py++) for (int px = Mathf.Max(lo, (int)(x - far)); px < Mathf.Min(hi, x + far); px++)
        {
            float dx = px + .5f - x, dy = py + .5f - y, u = c.bx + (dx * cos - dy * sin) / sx, v = c.by - (dx * sin + dy * cos) / sy; if (u < c.x0 || u >= c.x1 || v < c.y0 || v >= c.y1) continue;
            int at = (1023 - (int)v) * 1024 + (int)u; var q = from[at]; float a = alpha(q, at); if (a < .5f) continue; int o = py * W + px; to[o] = new Color(q.r / 255f * tone, q.g / 255f * tone, q.b / 255f * tone, 1);
        }
    }
    static Color Lin(Color c) => new(Mathf.Pow(c.r, 2.2f), Mathf.Pow(c.g, 2.2f), Mathf.Pow(c.b, 2.2f));
    static Color Gam(Color c) => new(Mathf.Pow(c.r, 1 / 2.2f), Mathf.Pow(c.g, 1 / 2.2f), Mathf.Pow(c.b, 1 / 2.2f));
    static Color[] Blank(int n, Color c) { var o = new Color[n]; c.a = 0; for (int i = 0; i < n; i++) o[i] = c; return o; }

    /// Bermuda grass for the terrain blades: eight separate small tufts in a row, each whole inside its own square, so no card shows a cropped one.
    public static LookTex.Pic Grass(bool dry)
    {
        string f = Dir + "grass_bermuda_01/grass_bermuda_01_diff_1k.jpg"; return File.Exists(f) ? Grass(Read(f, 1024), dry) : null;
    }
    public static LookTex.Pic Grass(Color32[] src, bool dry)
    {
        const int W = 2048, H = 256; var r = new System.Random(dry ? 8 : 6); float R(float a, float b) => a + (float)r.NextDouble() * (b - a); var c = Blank(W * H, new Color(.26f, .30f, .14f)); int n = dry ? 9 : 13;
        for (int k = 0; k < W / H; k++) for (int i = 0; i < n; i++)
        {
            var s = sprigs[r.Next(sprigs.Length)]; float off = R(-1, 1), sy = H * R(.45f, .93f) / (s.by - s.y0), sx = sy * R(.36f, .56f) * (r.Next(2) == 0 ? 1 : -1);
            Stick(c, W, H, src, (q, _) => Mathf.Max(q.r, Mathf.Max(q.g, q.b)) > 46 ? 1 : 0, s, (k + .5f) * H + off * 52, -2, off * .38f + R(-.12f, .12f), sx, sy, 1.0f + .7f * i / n, k * H + 2, (k + 1) * H - 2);
        }
        if (dry) for (int i = 0; i < c.Length; i++) { float g = c[i].g; c[i] = new Color(Mathf.Min(1, g * 1.42f), g * 1.18f, g * .72f, c[i].a); }
        return new LookTex.Pic { w = W, h = H, c = c, bump = 0 };
    }

    /// Leafy shoot of the photographed shrub, for bushes and broad-leaved trees. mean is the wanted average colour in linear light.
    public static LookTex.Pic Shoot(Color mean)
    {
        string d = Dir + "shrub_04/shrub_04_diff_1k.jpg", a = Dir + "shrub_04/shrub_04_alpha_1k.png"; return File.Exists(d) && File.Exists(a) ? Shoot(Read(d, 1024), Read(a, 1024), mean) : null;
    }
    public static LookTex.Pic Shoot(Color32[] src, Color32[] mask, Color mean)
    {
        const int N = 1024; var r = new System.Random(12); float R(float a, float b) => a + (float)r.NextDouble() * (b - a); var c = Blank(N * N, new Color(.36f, .42f, .22f));
        void Leaf(float x, float y, float angle, float size, float tone) { var s = leaves[r.Next(leaves.Length)]; float k = size / (s.by - s.y0); Stick(c, N, N, src, (_, at) => mask[at].r > 128 ? 1 : 0, s, x, y, angle, k * (r.Next(2) == 0 ? 1 : -1), k, tone, 0, N); }
        void Stem(Vector2 p, Vector2 q, float w) { int m = (int)(q - p).magnitude; for (int i = 0; i < m; i++) { var o = Vector2.Lerp(p, q, i / (float)m); for (int y = -(int)w; y <= w; y++) for (int x = -(int)w; x <= w; x++) { int X = (int)o.x + x, Y = (int)o.y + y; if (X >= 0 && Y >= 0 && X < N && Y < N && x * x + y * y <= w * w) c[Y * N + X] = new Color(.36f, .27f, .19f, 1); } } }
        // side shoots first, the leader last so that it lies on top
        for (int b = 0; b <= 12; b++)
        {
            bool lead = b == 12; float t = b / 12f, side = b % 2 == 0 ? 1 : -1, turn = lead ? 0 : side * R(.65f, 1.0f), len = lead ? 700 : Mathf.Lerp(400, 200, t); var p = lead ? new Vector2(512, 0) : new Vector2(512 + R(-5, 5), 90 + t * 560); var dir = new Vector2(Mathf.Sin(turn), Mathf.Cos(turn)); if (lead) Stem(p, p + dir * len, 7); else Stem(p, p + dir * len, 4);
            for (int i = 0; i < (lead ? 13 : 9); i++) { float k = (i + 1) / (lead ? 13f : 9f), s = i % 2 == 0 ? 1 : -1; var o = p + dir * (len * k); Leaf(o.x, o.y, turn + (k > .95f ? 0 : s * R(.6f, 1.1f)), R(135, 190) * (lead && k < .3f ? .8f : 1), R(.75f, 1.1f)); }
        }
        // to the wanted colour
        double r0 = 0, g0 = 0, b0 = 0, w0 = 1e-6; foreach (var q in c) if (q.a > .5f) { var l = Lin(q); r0 += l.r; g0 += l.g; b0 += l.b; w0++; }
        float kr = mean.r / (float)(r0 / w0), kg = mean.g / (float)(g0 / w0), kb = mean.b / (float)(b0 / w0);
        for (int i = 0; i < c.Length; i++) { var l = Lin(c[i]); var o = Gam(new Color(Mathf.Min(1, l.r * kr), Mathf.Min(1, l.g * kg), Mathf.Min(1, l.b * kb))); o.a = c[i].a; c[i] = o; }
        return new LookTex.Pic { w = N, h = N, c = c, bump = 0 };
    }

    /// Photographed clear sky as a 360-degree picture with full brightness range, or null.
    public static Texture2D Sky(string name)
    {
        string f = Dir + name + "/" + name + "_2k.hdr"; if (AssetImporter.GetAtPath(f) is not TextureImporter ti) return null;
        ti.textureShape = TextureImporterShape.Texture2D; ti.mipmapEnabled = false; ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp; ti.maxTextureSize = 2048; ti.npotScale = TextureImporterNPOTScale.None; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(f);
    }
}
