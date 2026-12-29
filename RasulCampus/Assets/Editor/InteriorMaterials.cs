using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// Generated textures and materials for the interiors. All names start with Int.
public static partial class InteriorBuilder
{
    static readonly List<(Material m, float power)> glows = new();     // daylight panels, dimmed at night by Doorway

    static float Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
    /// Tiling noise with its own cell count each way.
    static float N(float u, float v, int cu, int cv, int seed = 0)
    {
        float x = u * cu, y = v * cv; int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); float a = x - i, b = y - j; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b);
        float H(int p, int q) => Hash((p % cu + cu) % cu + seed * 57, (q % cv + cv) % cv + seed * 131);
        return Mathf.Lerp(Mathf.Lerp(H(i, j), H(i + 1, j), a), Mathf.Lerp(H(i, j + 1), H(i + 1, j + 1), a), b);
    }
    /// Stone chips: distance to the nearest point of a tiling scatter, and a random number for that point.
    static (float d, float id) Chip(float u, float v, int cells, int seed)
    {
        float x = u * cells, y = v * cells, best = 9, id = 0; int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
        for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
        {
            int p = ((i + a) % cells + cells) % cells + seed * 71, q = ((j + b) % cells + cells) % cells + seed * 37; float dx = i + a + Hash(p, q) - x, dy = j + b + Hash(q + 911, p) - y, d = dx * dx + dy * dy; if (d < best) { best = d; id = Hash(p + 77, q + 5); }
        }
        return (Mathf.Sqrt(best), id);
    }
    static Color C(float r, float g, float b) => new(r, g, b);
    static Color Grey(float k) => new(k, k, k);
    /// Colour with a height (kept in alpha) for the normal map.
    static Color H(Color c, float height) { c.a = height; return c; }

    /// Writes a picture. With bump above 0 the alpha channel is taken as height and a second picture, name_n, is made from it.
    static void Tex(string name, int w, int h, Func<float, float, Color> f, float bump = 0, bool seeThrough = false)
    {
        var px = new Color[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f((x + .5f) / w, (y + .5f) / h);
        Save(name, w, h, px, seeThrough, false); if (bump <= 0) return; var nm = new Color[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            float A(int p, int q) => px[(q + h) % h * w + (p + w) % w].a; var n = new Vector3((A(x - 1, y) - A(x + 1, y)) * bump, (A(x, y - 1) - A(x, y + 1)) * bump, 1).normalized; nm[y * w + x] = C(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f);
        }
        Save(name + "_n", w, h, nm, false, true);
    }
    static void Save(string name, int w, int h, Color[] px, bool seeThrough, bool normal)
    {
        var t = new Texture2D(w, h, seeThrough ? TextureFormat.RGBA32 : TextureFormat.RGB24, false); t.SetPixels(px); string path = $"Assets/Generated/Textures/{name}.png"; File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path); var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.anisoLevel = 6; ti.wrapMode = seeThrough ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; if (normal) ti.textureType = TextureImporterType.NormalMap; if (seeThrough) ti.alphaIsTransparency = true; ti.SaveAndReimport();
    }

    static Material Glow(string name, Color c, float power, string tex = null, float tx = 1, float ty = 1, bool daylight = false)
    {
        var m = Kit.Add(name, tex, tx, ty, .1f, Grey(.02f)); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * power); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        if (tex != null) m.SetTexture("_EmissionMap", Kit.Load(tex));
        if (daylight) glows.Add((m, power)); return m;
    }

    /// Unlit see-through sheet: shade (covers what is below) or light (adds to it).
    static Material Film(string name, string tex, Color c, bool adds, int queue)
    {
        var m = Kit.Add(name, tex, 1, 1, 0, c); m.shader = Shader.Find("Universal Render Pipeline/Unlit"); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", adds ? 2 : 0); m.SetFloat("_ZWrite", 0);
        m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", adds ? 1 : 10); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", adds ? 1 : 10); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = queue; m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false); return m;
    }

    static void Textures()
    {
        // glossy beige tiles, 80 cm, with thin joints; every tile lies a hair out of level, so reflections break from tile to tile
        Tex("int_tile", 512, 512, (u, v) =>
        {
            float a = u * 2, b = v * 2, x = a - Mathf.Floor(a), y = b - Mathf.Floor(b), edge = Mathf.Min(Mathf.Min(x, 1 - x), Mathf.Min(y, 1 - y)), cloud = N(u, v, 6, 6) * .5f + N(u, v, 24, 24, 1) * .3f + N(u, v, 128, 128, 2) * .2f; int i = (int)a, j = (int)b;
            float vein = Mathf.Pow(1 - Mathf.Abs(Mathf.Sin((cloud * 2.4f + x * .6f + y * .3f + Hash(i, j) * 3) * Mathf.PI)), 12), level = .5f + (Hash(i, j + 3) - .5f) * x * .30f + (Hash(i + 5, j) - .5f) * y * .30f;
            return edge < .005f ? H(C(.44f, .40f, .35f), .42f) : H(C(.84f, .78f, .69f) * (.90f + .11f * cloud + .05f * (Hash(i, j) - .5f) - .035f * vein), level + (edge < .010f ? -.03f : 0));
        }, 6);
        // polished cast terrazzo: chips of three sizes in pale grey cement, 1.2 m bays divided by thin metal strips
        Tex("int_terrazzo", 1024, 1024, (u, v) =>
        {
            float cement = .60f + .05f * N(u, v, 5, 5) + .04f * N(u, v, 90, 90, 1); var c = C(1, .985f, .95f) * cement;
            void Lay(int cells, int seed, float size, float share) { var (d, id) = Chip(u, v, cells, seed); if (id > share || d > size * (.55f + .45f * Mathf.Repeat(id * 17, 1))) return; float k = Mathf.Repeat(id * 91, 1); c = k < .40f ? C(.80f, .79f, .75f) : k < .65f ? C(.40f, .40f, .39f) : k < .82f ? C(.60f, .52f, .43f) : k < .94f ? C(.24f, .25f, .25f) : C(.52f, .37f, .31f); }
            Lay(210, 1, .42f, .50f); Lay(110, 2, .40f, .36f); Lay(58, 3, .38f, .22f); float a = Mathf.Repeat(u * 2, 1), b = Mathf.Repeat(v * 2, 1), edge = Mathf.Min(Mathf.Min(a, 1 - a), Mathf.Min(b, 1 - b)); if (edge < .0026f) c = C(.42f, .36f, .24f);
            return edge < .0026f ? c : Color.Lerp(C(1, .985f, .95f) * (.60f + .06f * N(u, v, 5, 5)), c, .48f);
        });
        // wood with the grain along u: growth rings drawn out into long flames, and fine pores
        Color Wood(float u, float v)
        { float ring = v * 7 + 1.5f * N(u, v, 2, 3) + .5f * N(u, v, 5, 12, 1), saw = ring - Mathf.Floor(ring), pore = N(u, v, 10, 256, 2), broad = N(u, v, 3, 9, 3); return C(1, .97f, .93f) * (.70f + .16f * Mathf.Sqrt(saw) + .10f * broad - (pore > .80f ? .09f : 0) * (.4f + saw) + .05f * N(u, v, 24, 128, 4)); }
        Tex("int_wood", 512, 512, Wood); Tex("int_wood_up", 512, 512, (u, v) => Wood(v, u));
        Tex("int_planks", 512, 512, (u, v) =>
        {
            int row = (int)(v * 8); float s = Mathf.Repeat(u + Hash(row, 3), 1), y = v * 8 - row; var w = Wood(Mathf.Repeat(u + Hash(row, 5), 1), v) * (.80f + .24f * Hash(row, 9)); bool gap = y < .025f || y > .985f || s < .0025f;
            return gap ? H(w * .45f, 0) : H(w, .5f + .10f * (Hash(row, 12) - .5f) * y);
        }, 3);
        // painted plaster: faint roller marks and a few soft scuffs, no cracks
        Tex("int_paint", 512, 512, (u, v) => { float fine = N(u, v, 170, 170) * .6f + N(u, v, 256, 256, 1) * .4f, broad = N(u, v, 4, 4, 2) * .6f + N(u, v, 11, 11, 3) * .4f; return H(Grey(.945f + .035f * broad + .02f * fine), fine); }, .55f);
        // ceiling of 60 cm mineral-fibre tiles in a white metal grid
        Tex("int_ceiling", 512, 512, (u, v) =>
        {
            float a = Mathf.Repeat(u * 2, 1), b = Mathf.Repeat(v * 2, 1), edge = Mathf.Min(Mathf.Min(a, 1 - a), Mathf.Min(b, 1 - b)); if (edge < .017f) return H(Grey(.99f), 1); if (edge < .027f) return H(Grey(.70f), .3f);
            float hole = N(u, v, 100, 160, 1) * .7f + N(u, v, 230, 230, 2) * .3f, shadeOf = .90f + .035f * Hash((int)(u * 2), (int)(v * 2) + 8) + .03f * N(u, v, 6, 6, 4); return hole > .79f ? H(Grey(shadeOf * .86f), .35f) : H(Grey(shadeOf + .02f * N(u, v, 256, 256, 3)), .6f);
        }, 1.6f);
        // painted boards of the hall's roof, 30 cm wide, with butt joints
        Tex("int_boards", 512, 512, (u, v) => { int i = (int)(v * 8); float y = v * 8 - i, s = Mathf.Repeat(u + Hash(i, 4), 1); float k = .90f + .05f * Hash(i, 6) + .03f * N(u, v, 9, 60); return y < .035f || s < .003f ? H(Grey(k * .62f), 0) : H(Grey(k), .8f - .25f * Mathf.Abs(y - .5f)); }, 2);
        // cloth, leather
        Tex("int_fabric", 256, 256, (u, v) => { float x = Mathf.Repeat(u * 32, 1), y = Mathf.Repeat(v * 32, 1); bool over = ((int)(u * 32) + (int)(v * 32)) % 2 == 0; float t = over ? Mathf.Sin(y * Mathf.PI) : Mathf.Sin(x * Mathf.PI); return H(Grey((.74f + .22f * t) * (.92f + .12f * N(u, v, 40, 40))), t); }, 1.1f);
        Tex("int_leather", 256, 256, (u, v) => { var (d, id) = Chip(u, v, 30, 4); float t = 1 - Mathf.Clamp01(d * 1.3f); return H(Grey(.84f + .10f * t + .06f * N(u, v, 6, 6)), t * .8f + .2f * id); }, 1.3f);
        // wavy white wall boards of the conference room
        Tex("int_ribs", 512, 512, (u, v) => { float w = Mathf.Repeat(v * 8 + .10f * Mathf.Sin(u * Mathf.PI * 4 + (int)(v * 8) * 1.7f), 1); return H(C(.93f, .91f, .87f) * (w < .16f ? .80f : .90f + .08f * Mathf.Sin(w * Mathf.PI)), w < .16f ? .3f : Mathf.Sin(w * Mathf.PI)); }, 2.4f);
        Tex("int_marble", 512, 512, (u, v) => { float n = N(u, v, 4, 4) * .6f + N(u, v, 10, 10, 1) * .3f + N(u, v, 30, 30, 2) * .1f, vein = Mathf.Abs(Mathf.Sin((n * 3 + u + v) * Mathf.PI * 2)); return Grey(.93f - .45f * Mathf.Pow(1 - vein, 9) - .05f * n); });
        // 31 book spines side by side, each used for single books; the last cell is paper
        Tex("int_books", 1024, 256, (u, v) =>
        {
            int i = Mathf.Min(31, (int)(u * 32)); float x = u * 32 - i; if (i == 31) return C(.88f, .84f, .74f) * (.86f + .14f * N(u, v, 32, 200)); float hue = Hash(i, 2), k = .75f + .6f * Hash(i, 4);
            var c = hue < .22f ? C(.10f, .18f, .38f) : hue < .36f ? C(.74f, .70f, .62f) : hue < .48f ? C(.10f, .29f, .23f) : hue < .62f ? C(.46f, .10f, .10f) : hue < .74f ? C(.20f, .38f, .54f) : hue < .84f ? C(.66f, .42f, .12f) : hue < .93f ? C(.16f, .15f, .16f) : C(.40f, .24f, .42f); c *= k;
            float light = c.r + c.g + c.b; var ink = light > 1.2f ? C(.16f, .13f, .12f) : Hash(i, 7) > .5f ? C(.82f, .68f, .36f) : C(.90f, .88f, .82f); float top = .62f + .18f * Hash(i, 9);
            bool lines = Mathf.Abs(v - top - .10f) < .006f || Mathf.Abs(v - .24f) < .006f, title = v > .30f && v < top && Mathf.Abs(x - .5f) < .17f && Hash((int)(v * 60), i) > .28f && Mathf.Repeat(v * 60, 1) > .18f;
            if (lines || title) c = Color.Lerp(c, ink, .8f); if (v > .06f && v < .16f && x > .12f && x < .88f) c = Mathf.Abs(v - .11f) < .014f && x > .3f && x < .7f ? Grey(.3f) : C(.90f, .89f, .84f);      // shelf-mark label
            return c * (.62f + .38f * Mathf.Sin(Mathf.Clamp01(x) * Mathf.PI)) * (.94f + .1f * N(u, v, 256, 60));
        });
        // eight computer screens: made-up desktops, documents, program text, a table, a chart, and one that is off
        Tex("int_screens", 1024, 512, (u, v) =>
        {
            int cell = (int)(u * 4) + (int)(v * 2) * 4; float x = u * 4 % 1, y = v * 2 % 1; int row = (int)(y * 34), col = (int)(x * 90); bool bar = y < .05f; if (cell == 7) return Grey(.010f + .012f * y);
            var desk = Color.Lerp(C(.03f, .10f, .28f), C(.12f, .42f, .66f), Mathf.Clamp01(y * .7f + .4f * N(x, y, 3, 2, cell))); if (bar) return Mathf.Abs(x - .5f) < .14f && (int)(x * 50) % 2 == 0 && y > .012f && y < .038f ? C(.55f, .70f, .85f) : C(.09f, .11f, .15f);
            if (cell == 0 || cell == 5) return x < .10f && y > .2f && (int)(y * 14) % 2 == 0 && x > .03f && x < .075f ? C(.85f, .80f, .55f) : desk;
            bool window = x > .06f && x < .94f && y > .09f && y < .95f; if (!window) return desk * .8f; if (y > .90f) return cell == 2 ? C(.16f, .17f, .20f) : C(.22f, .38f, .58f); float wx = (x - .06f) / .88f; int len = 8 + (int)(Hash(row, cell) * 50);
            if (cell == 2) { int indent = 6 + (int)(Hash(row / 3, 4) * 4) * 4; float k = Hash(col / 5 + row * 7, 3); return row % 2 == 0 && col > indent + 4 && col < indent + len && k > .2f ? (k > .75f ? C(.85f, .55f, .30f) : k > .5f ? C(.40f, .72f, .85f) : C(.70f, .78f, .70f)) : C(.07f, .08f, .10f); }
            if (cell == 3) return Mathf.Repeat(wx * 9, 1) < .03f || Mathf.Repeat(y * 22, 1) < .08f ? Grey(.62f) : (int)(y * 22) == 19 ? C(.25f, .55f, .38f) : Hash((int)(wx * 9), (int)(y * 22)) > .35f && Mathf.Repeat(wx * 9, 1) > .3f && Mathf.Abs(Mathf.Repeat(y * 22, 1) - .5f) < .16f ? Grey(.28f) : Grey(.93f);
            if (cell == 4) { int bi = (int)(wx * 10); float hh = .15f + .55f * Hash(bi, 31); return Mathf.Repeat(wx * 10, 1) > .25f && y < .14f + hh && y > .14f && wx > .1f && wx < .9f ? (bi % 2 == 0 ? C(.20f, .45f, .80f) : C(.90f, .50f, .18f)) : Grey(.94f); }
            if (cell == 6 && wx > .55f && wx < .92f && y > .45f && y < .8f) return Color.Lerp(C(.30f, .50f, .22f), C(.65f, .82f, .95f), Mathf.Clamp01((y - .55f) * 9));      // picture in a page
            bool page = wx > .20f && wx < .80f || cell == 6; return !page ? Grey(.55f) : row % 2 == 0 && wx > (cell == 6 ? .06f : .27f) && wx < (cell == 6 ? .50f : .73f) - (Hash(row, 5) > .7f ? .15f : 0) && Hash(col, row) > .15f ? Grey(.35f) : Grey(.95f);
        });
        // sixteen sheets for desks and notice boards: rows of grey strokes instead of words, tables, charts, a few on coloured paper
        Tex("int_paper", 1024, 1024, (u, v) =>
        {
            int i = (int)(u * 4), j = (int)(v * 4), k = j * 4 + i; float x = u * 4 - i, y = v * 4 - j, tint = Hash(k, 41); var paper = tint > .86f ? C(.95f, .86f, .52f) : tint > .74f ? C(.66f, .82f, .92f) : tint > .66f ? C(.93f, .70f, .72f) : C(.94f, .935f, .91f); paper *= .97f + .03f * N(u, v, 40, 40);
            var ink = Color.Lerp(C(.16f, .17f, .20f), paper, .25f); int kind = k % 4; if (y > .86f && y < .92f && Mathf.Abs(x - .5f) < .16f + .16f * Hash(k, 2)) return kind == 1 ? C(.62f, .14f, .12f) : ink; if (x < .11f || x > .89f || y < .08f || y > .82f) return paper;
            int row = (int)(y * 40); if (kind == 2 && y < .62f) return Mathf.Repeat((x - .11f) * 6.4f, 1) < .035f || Mathf.Repeat(y * 17, 1) < .07f ? ink : Hash((int)((x - .11f) * 6.4f) + k, (int)(y * 17)) > .4f && Mathf.Abs(Mathf.Repeat(y * 17, 1) - .5f) < .14f && Mathf.Repeat((x - .11f) * 6.4f, 1) > .3f ? Color.Lerp(ink, paper, .3f) : paper;
            if (kind == 3 && y > .40f) return Color.Lerp(Color.Lerp(C(.15f, .30f, .55f), C(.80f, .55f, .25f), Hash(k, 8)), C(.80f, .86f, .90f), N(x, y, 4, 3, k)); return row % 2 == 0 && x < .89f - (Hash(row, k) > .75f ? .3f : .03f) && Hash((int)(x * 60), row + k * 50) > .18f ? Color.Lerp(ink, paper, .25f) : paper;
        });
        // bright, blurred outdoor view for windows: lawn, tree line, sky
        Tex("int_view", 512, 256, (u, v) =>
        {
            float line = .38f + .10f * N(u, 0, 6, 1) + .05f * N(u, 0, 17, 1, 2) + .02f * N(u, 0, 61, 1, 3); if (v < .27f) return Color.Lerp(C(.42f, .47f, .29f), C(.62f, .64f, .48f), v * 3) * (.94f + .08f * N(u, v, 24, 60));
            var tree = Color.Lerp(C(.25f, .32f, .20f), C(.46f, .53f, .36f), N(u, v, 30, 15) * .6f + N(u, v, 80, 40, 1) * .4f); var sky = Color.Lerp(C(.95f, .96f, .96f), C(.72f, .84f, .95f), (v - line) * 1.4f); return Color.Lerp(tree, sky, Mathf.SmoothStep(0, 1, (v - line) * 45 + .5f));
        });
        // abstract garden picture for the hall's LED wall
        Tex("int_led", 1024, 512, (u, v) =>
        {
            float sweep = .34f + .10f * Mathf.Sin(u * 3 + .6f), n = N(u, v, 90, 45); var c = Color.Lerp(C(.05f, .42f, .40f), C(.12f, .55f, .85f), v);
            if (v < sweep) c = Color.Lerp(C(.10f, .42f, .08f), C(.32f, .68f, .14f), n); if (Mathf.Abs(v - sweep) < .012f) c = C(1, .55f, .10f);
            if (v < sweep - .06f && v > .10f && N(u, v, 60, 30, 4) > .62f) c = Color.Lerp(C(.95f, .16f, .10f), C(1, .72f, .1f), N(u, v, 40, 20, 6)); if (v < .10f) c = C(.50f, .10f, .16f) * (.8f + .4f * u);
            return c * ((int)(u * 256) % 4 == 0 ? .92f : 1);
        });
        // computer-lab wall print: circuits and glow on dark blue
        Tex("int_circuit", 1024, 512, (u, v) =>
        {
            var c = Color.Lerp(C(.02f, .06f, .22f), C(.04f, .16f, .46f), N(u, v, 6, 3)); int row = (int)(v * 32), cell = (int)(u * 64);
            if (u < .42f && v > .25f && v < .9f && row % 2 == 0 && cell > 3 && cell < 6 + Hash(row, 5) * 18 && Hash(cell, row) > .22f) c = C(.45f, .70f, .95f);
            float r = new Vector2((u - .72f) * 2, v - .52f).magnitude; if (Mathf.Abs(r - .30f) < .008f || Mathf.Abs(r - .22f) < .004f) c = C(.60f, .85f, 1); if (r < .16f) c = Color.Lerp(C(.9f, .3f, .7f), C(.1f, .4f, .9f), r * 6);
            return Hash((int)(u * 512) + 7, (int)(v * 256)) > .997f ? C(.8f, .9f, 1) : c;
        });
        // see-through sheets: shade fading away from an edge, a soft patch, and daylight through a window with bars
        float S(float t) => Mathf.SmoothStep(0, 1, t); Color A(Color c, float a) { c.a = a; return c; }
        Tex("int_edge", 128, 8, (u, v) => A(C(.10f, .075f, .05f), .52f * Mathf.Pow(1 - u, 2.2f)), 0, true);
        Tex("int_blob", 128, 128, (u, v) => A(C(.07f, .05f, .035f), .74f * S(Mathf.Min(u, 1 - u) * 3.2f) * S(Mathf.Min(v, 1 - v) * 3.2f)), 0, true);
        Tex("int_spill", 128, 128, (u, v) => A(C(1, .92f, .78f), S(Mathf.Min(u, 1 - u) * 6) * S(v * 6) * S((1 - v) * 2.2f) * (1 - .45f * S(1 - Mathf.Abs(u - .5f) * 22)) * (1 - .40f * S(1 - Mathf.Abs(v - .55f) * 18)) * .9f), 0, true);
    }

    static void Materials()
    {
        glows.Clear(); Textures();
        // walls, ceilings and floors
        Kit.Add("IntCream", "int_paint", 2.4f, 2.4f, .30f, C(.93f, .86f, .72f)); Kit.Add("IntWhite", "int_paint", 2.4f, 2.4f, .30f, C(.92f, .90f, .85f)); Kit.Add("IntGreyWall", "int_paint", 2.4f, 2.4f, .42f, C(.50f, .51f, .50f)); Kit.Add("IntBalcony", "int_paint", 2.4f, 2.4f, .34f, C(.66f, .74f, .78f)); Kit.Add("IntPanelGrey", "int_paint", 2.4f, 2.4f, .3f, C(.38f, .39f, .42f));
        Kit.Add("IntCeiling", "int_paint", 2.4f, 2.4f, .12f, C(.91f, .90f, .87f)); Kit.Add("IntCeilingTile", "int_ceiling", 1.2f, 1.2f, .10f, C(.94f, .93f, .90f)); Kit.Add("IntRoofBoards", "int_boards", 2.4f, 2.4f, .28f, C(.92f, .91f, .88f));
        Kit.Add("IntTile", "tiles", 1.6f, 1.6f, .84f); Kit.Add("IntBlack", null, 1, 1, .82f, Grey(.035f)); Kit.Add("IntTerrazzo", "int_terrazzo", 2.4f, 2.4f, .80f, C(.97f, .97f, .95f)); Kit.Add("IntPlanks", "int_planks", 1.6f, 1.2f, .50f, C(.72f, .55f, .42f));
        Kit.Add("IntTurf", "grass", 1.2f, 1.2f, .04f, C(.85f, 1.10f, .66f)); Kit.Add("IntBrickRed", "brick", 1.84f, 1.8f, .12f, C(.98f, .66f, .60f)); Kit.Add("IntBrick", "brick", 1.84f, 1.8f, .12f, C(1.12f, 1.10f, 1.04f));
        Kit.Add("IntRibs", "int_ribs", 1.4f, 1.4f, .30f); Kit.Add("IntMarble", "int_marble", 2.4f, 2.4f, .85f); Kit.Add("IntStage", "int_fabric", .22f, .22f, .12f, C(.62f, .08f, .05f));
        // wood: "Up" and the doors have upright grain
        Kit.Add("IntDoor", "wood", 1, 1, .45f, C(.95f, .92f, .88f)); Kit.Add("IntDoorDark", "int_wood_up", 1, 1, .45f, C(.29f, .18f, .14f)); Kit.Add("IntShelfWood", "int_wood", 1, 1, .45f, C(.86f, .63f, .40f)); Kit.Add("IntShelfUp", "int_wood_up", 1, 1, .45f, C(.86f, .63f, .40f)); Kit.Add("IntDesk", "int_wood", 1, 1, .55f, C(.72f, .43f, .27f)); Kit.Add("IntDeskDark", "int_wood", 1, 1, .5f, C(.52f, .32f, .22f));
        Kit.Add("IntWalnut", "wood", 1.2f, 1.2f, .60f, C(.95f, .92f, .88f)); Kit.Add("IntWalnutUp", "int_wood_up", 1.2f, 1.2f, .60f, C(.45f, .33f, .26f)); Kit.Add("IntPodium", "int_wood_up", 1, 1, .5f, C(.86f, .55f, .24f)); Kit.Add("IntTableTop", "int_wood", 1, 1, .66f, C(.84f, .64f, .50f)); Kit.Add("IntCladding", "int_wood", 1, 1, .35f, C(.27f, .185f, .165f));
        // cloth, leather and fittings
        Kit.Add("IntPurple", "int_fabric", .16f, .16f, .16f, C(.42f, .18f, .31f)); Kit.Add("IntPurpleDark", null, 1, 1, .2f, C(.17f, .07f, .12f)); Kit.Add("IntLeather", "int_leather", .22f, .22f, .52f, C(.56f, .30f, .21f)); Kit.Add("IntLeatherDark", null, 1, 1, .35f, C(.24f, .12f, .08f)); Kit.Add("IntGreyCloth", "int_fabric", .16f, .16f, .10f, Grey(.20f)); Kit.Add("IntCurtain", "int_fabric", .14f, .14f, .12f, C(.40f, .27f, .23f));
        Kit.Add("IntBagNavy", "int_fabric", .12f, .12f, .2f, C(.10f, .15f, .30f)); Kit.Add("IntBagRed", "int_fabric", .12f, .12f, .2f, C(.45f, .10f, .10f)); Kit.Add("IntBagGreen", "int_fabric", .12f, .12f, .2f, C(.20f, .27f, .20f)); Kit.Add("IntSafety", null, 1, 1, .6f, C(.68f, .04f, .03f));
        Kit.Add("IntBooks", "int_books", 1, 1, .32f); Kit.Add("IntPaper", "int_paper", 1, 1, .12f); Kit.Add("IntBronze", null, 1, 1, .5f, C(.12f, .085f, .05f)); Kit.Add("IntPlastic", null, 1, 1, .42f, Grey(.05f)); Kit.Add("IntCork", "int_paint", .5f, .5f, .05f, C(.66f, .47f, .29f));
        // signs and wall art
        Kit.Add("IntSignBlue", null, 1, 1, .4f, C(.13f, .24f, .56f)); Kit.Add("IntSignNavy", null, 1, 1, .4f, C(.10f, .11f, .29f)); Kit.Add("IntSignSky", null, 1, 1, .4f, C(.30f, .55f, .70f)); Kit.Add("IntGold", null, 1, 1, .5f, C(.85f, .58f, .14f));
        Kit.Add("IntBoard", null, 1, 1, .7f, C(.92f, .93f, .95f)); Kit.Add("IntPoster", "int_circuit", 6, 2.6f, .5f); Kit.Add("IntMuralLeaf", null, 1, 1, .15f, C(.05f, .30f, .19f)); Kit.Add("IntMuralPale", null, 1, 1, .15f, C(.36f, .60f, .45f)); Kit.Add("IntMuralBark", null, 1, 1, .15f, C(.09f, .11f, .10f));
        // campus model and plants
        Kit.Add("IntPlantLeaf", null, 1, 1, .4f, C(.13f, .36f, .08f)); Kit.Add("IntPlot", null, 1, 1, .2f, C(.05f, .26f, .07f)); Kit.Add("IntField", null, 1, 1, .2f, C(.28f, .75f, .22f)); Kit.Add("IntGlassBlue", null, 1, 1, .8f, C(.12f, .32f, .75f)); Kit.Add("IntPool", null, 1, 1, .7f, C(.10f, .55f, .78f));
        // things that shine
        Glow("IntPanelLight", C(1, .94f, .84f), 2.4f); Glow("IntStrip", C(1, .74f, .28f), 2); Glow("IntScreen", C(.62f, .78f, 1), .75f); Glow("IntScreens", Color.white, .95f, "int_screens", 1, 1); Glow("IntLED", Color.white, 1.25f, "int_led", 13, 5.2f);
        Glow("IntView", Color.white, 1.35f, "int_view", 7, 3.4f, true); Glow("IntSheer", Color.white, .95f, null, 1, 1, true); Glow("IntSky", Color.white, 1.4f, null, 1, 1, true);
        // shade and daylight
        Film("IntEdge", "int_edge", Color.white, false, 2940); Film("IntBlob", "int_blob", Color.white, false, 2950); const float sun = .60f; glows.Add((Film("IntSpill", "int_spill", Color.white * sun, true, 2960), sun));

        var g = Kit.Add("IntGlass", null, 1, 1, .92f, new Color(.30f, .33f, .32f, .22f)); g.SetFloat("_Surface", 1); g.SetFloat("_Blend", 0); g.SetFloat("_ZWrite", 0); g.SetFloat("_SrcBlend", 5); g.SetFloat("_DstBlend", 10); g.SetFloat("_SrcBlendAlpha", 1); g.SetFloat("_DstBlendAlpha", 10);
        g.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); g.SetOverrideTag("RenderType", "Transparent"); g.renderQueue = 3000;
    }

    /// Small made-up picture of a room for reflections: ceiling with lamps, cream walls with bright windows on two sides, darker floor. Keeps the outdoor sky out of the shiny floors.
    static Cubemap RoomCube()
    {
        const string path = "Assets/Generated/InteriorReflections.asset"; var old = AssetDatabase.LoadAssetAtPath<Cubemap>(path); if (old) return old;
        const int S = 64; var cube = new Cubemap(S, TextureFormat.RGBAHalf, true);
        for (int face = 0; face < 6; face++)
        {
            var px = new Color[S * S]; bool windows = face == (int)CubemapFace.PositiveX || face == (int)CubemapFace.NegativeX;
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                float u = (x + .5f) / S * 2 - 1, v = 1 - (y + .5f) / S * 2; Color c;
                if (face == (int)CubemapFace.PositiveY) { float a = Mathf.Repeat(u * 2.5f, 1), b = Mathf.Repeat(v * 2.5f, 1); c = a > .3f && a < .7f && b > .3f && b < .7f ? C(2.2f, 2.0f, 1.75f) : C(.46f, .44f, .40f); }
                else if (face == (int)CubemapFace.NegativeY) c = C(.24f, .21f, .17f);
                else { c = Color.Lerp(C(.20f, .17f, .13f), C(.52f, .46f, .36f), Mathf.SmoothStep(0, 1, v * 1.2f + .5f)); float a = Mathf.Repeat(u * 1.5f + .25f, 1); if (windows && v > .02f && v < .45f && a > .25f && a < .75f && Mathf.Abs(a - .5f) > .02f) c = C(1.55f, 1.6f, 1.6f); }
                px[y * S + x] = c;
            }
            cube.SetPixels(px, (CubemapFace)face);
        }
        cube.Apply(true); AssetDatabase.CreateAsset(cube, path); return cube;
    }
}
