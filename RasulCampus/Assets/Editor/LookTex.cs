using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// Painted surfaces, worked out pixel by pixel on all processor cores. Plain arithmetic only, so it also runs outside Unity.
public static class LookTex
{
    /// One finished picture. a is alpha: cut-out for leaves and decals, shine for solid surfaces. h is height in pixels, for the normal map.
    public class Pic { public int w, h; public Color[] c; public float[] height; public float bump; }

    // ---------- noise ----------
    public static float Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
    /// Tiling value noise, u and v in 0..1.
    public static float N(float u, float v, int cu, int cv, int seed = 0)
    {
        float x = u * cu, y = v * cv; int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); float a = x - i, b = y - j; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b);
        int i0 = (i % cu + cu) % cu + seed * 57, i1 = ((i + 1) % cu + cu) % cu + seed * 57, j0 = (j % cv + cv) % cv + seed * 131, j1 = ((j + 1) % cv + cv) % cv + seed * 131;
        float p = Hash(i0, j0), q = Hash(i1, j0), r = Hash(i0, j1), s = Hash(i1, j1); p += (q - p) * a; r += (s - r) * a; return p + (r - p) * b;
    }
    public static float F(float u, float v, int c, int seed = 0) => N(u, v, c, c, seed) * .5f + N(u, v, c * 2, c * 2, seed + 1) * .3f + N(u, v, c * 4, c * 4, seed + 2) * .2f;
    /// Distance to the nearest and second nearest of scattered points: gravel, cracked earth.
    static (float d1, float d2, float id) Cells(float u, float v, int c, int seed)
    {
        float x = u * c, y = v * c; int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); float a = 9, b = 9, id = 0;
        for (int q = -1; q <= 1; q++) for (int p = -1; p <= 1; p++)
        {
            int k = ((i + p) % c + c) % c + seed * 71, l = ((j + q) % c + c) % c + seed * 37; float dx = i + p + Hash(k, l) - x, dy = j + q + Hash(k + 991, l + 77) - y, d = dx * dx + dy * dy;
            if (d < a) { b = a; a = d; id = Hash(k + 13, l + 29); } else if (d < b) b = d;
        }
        return (Mathf.Sqrt(a), Mathf.Sqrt(b), id);
    }
    static float Step(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
    static float Lerp(float a, float b, float t) => a + (b - a) * t;
    static Color C(float r, float g, float b, float a = 1) => new(r, g, b, a);
    static Color Mix(Color a, Color b, float t) => new(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t);
    static Color Mul(Color a, float k, float alpha = 1) => new(a.r * k, a.g * k, a.b * k, alpha);

    static Pic Paint(int w, int h, float bump, Func<float, float, (Color c, float h)> f)
    {
        var p = new Pic { w = w, h = h, c = new Color[w * h], height = new float[w * h], bump = bump };
        Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { var r = f((x + .5f) / w, (y + .5f) / h); p.c[y * w + x] = r.c; p.height[y * w + x] = r.h; } });
        return p;
    }
    public static Color[] Normals(Pic p)
    {
        int w = p.w, h = p.h; var o = new Color[w * h]; var H = p.height;
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                float dx = H[y * w + (x + 1) % w] - H[y * w + (x + w - 1) % w], dy = H[(y + 1) % h * w + x] - H[(y + h - 1) % h * w + x];
                var n = new Vector3(-dx * p.bump, -dy * p.bump, 1).normalized; o[y * w + x] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1);
            }
        });
        return o;
    }

    // ---------- solid surfaces ----------
    /// Hand-made bricks: uneven edges, colour from brick to brick, dark burnt ones, sunken gritty mortar, white salt marks.
    static Pic Bricks(int size, int cols, int rows, Color[] kinds, Color mortar, float bump, float burnt) => Paint(size, size, bump, (u, v) =>
    {
        float wob = (N(u, v, cols * 5, rows * 2, 3) - .5f) * .035f, wob2 = (N(u, v, cols * 4, rows * 2, 9) - .5f) * .10f;
        float y = v * rows + wob2; int row = Mathf.FloorToInt(y); float by = y - row; row = (row % rows + rows) % rows;
        float x = u * cols + (row % 2) * .5f + wob; int col = Mathf.FloorToInt(x); float bx = x - col; col = (col % cols + cols) % cols;
        float ex = Mathf.Min(bx, 1 - bx) * 3.07f, ey = Mathf.Min(by, 1 - by), edge = Mathf.Min(ex, ey);      // in brick heights
        float fine = F(u, v, size / 12, 1), grit = Hash((int)(u * size), (int)(v * size)), body = Step(.055f, .17f, edge + (fine - .5f) * .05f);
        float r = Hash(col + 11, row + 5), s = Hash(col + 71, row + 37), t = r * (kinds.Length - 1); int k = Mathf.Min((int)t, kinds.Length - 2);
        var c = Mix(kinds[k], kinds[k + 1], t - k); float tone = .84f + .24f * fine + .10f * (s - .5f);
        if (s > 1 - burnt) tone *= .60f; tone *= Lerp(.80f, 1, Step(.12f, .34f, edge));
        float pit = Step(.62f, .98f, N(u, v, cols * 31, cols * 27, 4) * .6f + N(u, v, cols * 67, cols * 59, 14) * .4f); tone *= 1 - .22f * pit;
        c = Mul(c, tone); float salt = Step(.60f, .85f, F(u, v, 5, 21)) * .20f * fine; c = Mix(c, C(.78f, .72f, .66f), salt);
        var m = Mul(mortar, .72f + .30f * fine + .12f * grit); m = Mul(m, Lerp(.70f, 1, Step(.0f, .06f, .06f - edge + .03f)));
        var o = Mix(m, c, body); o.a = Lerp(.30f, .42f + .25f * fine - .2f * pit, body);
        return (o, body * (2.6f + s * .9f) + fine * .8f - pit * .7f + grit * .25f);
    });

    static Pic Pavers() => Paint(1024, 1024, 1.1f, (u, v) =>
    {
        const int cols = 12, rows = 16; int row = Mathf.FloorToInt(v * rows); float x = u * cols + (row % 2) * .5f, by = v * rows - row; int col = Mathf.FloorToInt(x) % cols; float bx = x - Mathf.Floor(x);
        float edge = Mathf.Min(Mathf.Min(bx, 1 - bx) * 2, Mathf.Min(by, 1 - by)), g = F(u, v, 48, 2), grit = Hash((int)(u * 1024), (int)(v * 1024)), body = Step(.02f, .075f, edge + (g - .5f) * .03f);
        float r = Hash(col + 3, row + 8), dirt = Step(.45f, .8f, F(u, v, 6, 31)), dip = Hash(col + 40, row + 90);
        var c = Mul(C(.80f, .77f, .72f), .80f + .16f * r + .16f * g + .05f * grit); c = Mix(c, C(.58f, .50f, .41f), dirt * .35f + (1 - Step(.08f, .26f, edge)) * .30f);
        var o = Mix(Mul(C(.50f, .43f, .35f), .7f + .5f * grit), c, body); o.a = Lerp(.2f, .5f + .2f * g - .2f * dirt, body);
        return (o, body * (2.2f + dip * 1.2f) + g * .6f + grit * .4f);
    });

    /// Old asphalt: pale stones in worn grey binder.
    static Pic Asphalt() => Paint(1024, 1024, .5f, (u, v) =>
    {
        var a = Cells(u, v, 260, 1); float grit = Hash((int)(u * 1024), (int)(v * 1024)), f = F(u, v, 5, 3), stone = 1 - Step(.22f, .50f, a.d1), pale = stone * (a.id > .90f ? 1 : 0);
        float k = .235f + .035f * f + .035f * grit, s = .245f + .10f * a.id; var c = Mix(C(k, k, k * .985f), C(s, s * .99f, s * .965f), stone * .7f); c = Mix(c, C(.43f, .42f, .395f), pale * .55f);
        c.a = .35f + .25f * stone * a.id; return (c, stone + grit * .4f);
    });

    /// Lime plaster, painted: trowel marks, hair cracks, flaking.
    static Pic Plaster() => Paint(1024, 1024, .55f, (u, v) =>
    {
        float g = F(u, v, 7, 2), fine = F(u, v, 60, 7), grit = Hash((int)(u * 1024), (int)(v * 1024)), wx = (F(u, v, 9, 40) - .5f) * .05f, wy = (F(u, v, 9, 50) - .5f) * .05f;
        var cr = Cells(u + wx, v + wy, 5, 6); float crack = (1 - Step(.002f, .012f, cr.d2 - cr.d1)) * Step(.60f, .72f, F(u, v, 4, 60)), k = .93f + .05f * g + .03f * (fine - .5f) + .015f * grit;
        var c = Mix(C(k, k * .998f, k * .99f), C(.60f, .57f, .52f), crack * .24f + Step(.62f, .9f, g) * .07f); c.a = .55f + .3f * g - .2f * crack; return (c, g * 2.2f + fine * 1.5f + grit * .5f - crack * 1.4f);
    });

    static Pic Grass() => Strokes(1024, 42000, 8, 19, C(.25f, .29f, .11f), new[] { C(.31f, .41f, .13f), C(.42f, .52f, .18f), C(.53f, .58f, .25f) }, C(.70f, .64f, .40f), .09f, 5, 1.0f);
    static Pic Dry() => Strokes(1024, 20000, 7, 19, C(.40f, .33f, .21f), new[] { C(.50f, .43f, .25f), C(.62f, .54f, .33f), C(.72f, .64f, .42f) }, C(.36f, .39f, .16f), .16f, 11, 1.0f);

    /// Thousands of short blades over soil, wrapped round the edges so it tiles.
    static Pic Strokes(int S, int count, float l0, float l1, Color soil, Color[] ramp, Color odd, float oddShare, int seed, float bump)
    {
        var p = Paint(S, S, bump, (u, v) => { float g = F(u, v, 40, seed); return (Mul(soil, .7f + .6f * g, .15f), g); });
        var r = new System.Random(seed); float R() => (float)r.NextDouble();
        for (int i = 0; i < count; i++)
        {
            float x = R() * S, y = R() * S, a = R() * 6.283f, len = l0 + (l1 - l0) * R(), curl = (R() - .5f) * .12f, z = 1 + 3f * i / count + R(), t = R() * (ramp.Length - 1), w = .9f + R() * .8f; int k = Mathf.Min((int)t, ramp.Length - 2);
            var c = R() < oddShare ? odd : Mix(ramp[k], ramp[k + 1], t - k); c = Mul(c, .60f + .42f * i / count);
            for (float q = 0; q < len; q += .7f)
            {
                x += Mathf.Cos(a) * .7f; y += Mathf.Sin(a) * .7f; a += curl; float taper = w * (1 - q / len * .7f), lift = q / len;
                for (int m = -1; m <= 1; m++)
                {
                    float px = x - Mathf.Sin(a) * m, py = y + Mathf.Cos(a) * m, cov = Mathf.Clamp01(taper - Mathf.Abs(m) + .3f); if (cov <= 0) continue;
                    int at = (((int)py % S + S) % S) * S + ((int)px % S + S) % S; p.c[at] = Mix(p.c[at], Mul(c, .78f + .34f * lift + .06f * m, .3f), cov); p.height[at] = Lerp(p.height[at], z * .5f + lift, cov);
                }
            }
        }
        return p;
    }

    /// Bare sandy earth: silt, small stones, faint drying cracks.
    static Pic Dirt() => Paint(1024, 1024, 1.3f, (u, v) =>
    {
        float f = F(u, v, 9, 1), g = F(u, v, 50, 5), grit = Hash((int)(u * 1024), (int)(v * 1024)); var st = Cells(u, v, 64, 3); float stone = (1 - Step(.05f, .17f, st.d1 / (.5f + st.id))) * (st.id > .75f ? 1 : 0);
        var cr = Cells(u + (g - .5f) * .01f, v + (f - .5f) * .02f, 22, 8); float crack = (1 - Step(.01f, .06f, cr.d2 - cr.d1)) * Step(.58f, .75f, F(u, v, 5, 77));
        var c = Mul(Mix(C(.56f, .46f, .345f), C(.70f, .60f, .475f), f * .6f + g * .4f), .88f + .16f * grit); c = Mix(c, Mul(C(.66f, .59f, .50f), .7f + .5f * st.id), stone * .55f); c = Mul(c, 1 - .35f * crack, .2f);
        return (c, f * 2 + g * 1.6f + stone * 2.2f + grit * .4f - crack * 1.6f);
    });

    /// Rows of young wheat, for the fields outside the wall.
    static Pic Crop() => Paint(512, 512, 1.4f, (u, v) =>
    {
        float bend = (N(u, v, 8, 8, 4) - .5f) * .012f, row = Mathf.Abs(Mathf.Repeat((u + bend) * 16, 1) - .5f) * 2, g = F(u, v, 48, 2), grit = Hash((int)(u * 512), (int)(v * 512)), leaf = Step(.10f, .55f, (1 - row) + (g - .5f) * .9f);
        var c = Mix(Mul(C(.45f, .35f, .24f), .75f + .4f * g), Mul(C(.36f, .43f, .18f), .65f + .55f * g + .2f * grit), leaf); c.a = .2f; return (c, leaf * 2 + g);
    });

    static Pic Kerb() => Paint(256, 256, .8f, (u, v) =>
    {
        float g = F(u, v, 10, 3), fine = F(u, v, 48, 6), edge = Mathf.Min(Mathf.Abs(v - .5f), Mathf.Min(v, 1 - v)), chip = Step(.60f, .68f, F(u, v, 14, 9) + (edge < .02f ? .16f : 0)), gap = 1 - Step(.004f, .012f, edge);
        var c = v < .5f ? Mul(C(.90f, .67f, .11f), .82f + .22f * g) : Mul(C(.15f, .15f, .155f), .8f + .5f * g); c = Mix(c, Mul(C(.60f, .57f, .52f), .8f + .3f * fine), chip); c = Mix(c, C(.42f, .35f, .27f), Step(.5f, .9f, g) * .25f); c = Mul(c, 1 - .7f * gap);
        c.a = .5f - .3f * chip; return (c, fine - chip * 1.5f - gap * 3);
    });

    static Pic Bark(bool palm, bool pale = false) => Paint(512, 512, 1.7f, (u, v) =>
    {
        if (palm)
        {   // ring scars and fibre
            float w = (N(u, v, 6, 6, 3) - .5f) * .05f, ring = Mathf.Repeat((v + w) * 10, 1), g = F(u, v, 40, 4), fib = N(u, v, 90, 10, 6); float k = .62f + .30f * ring + .25f * (g - .5f) + .2f * (fib - .5f);
            return (Mul(C(.56f, .49f, .40f), k, .2f), ring * 4 + g * 2 + fib);
        }
        if (pale)
        {   // smooth peeling eucalyptus: cream, grey and tan strips
            float strip = N(u + (N(u, v, 5, 5, 9) - .5f) * .10f, v, 14, 3, 11) * .6f + N(u, v, 40, 8, 12) * .4f, soft = F(u, v, 24, 7), peel = Step(.52f, .60f, strip);
            return (Mul(Mix(C(.60f, .54f, .46f), C(.80f, .77f, .70f), peel), .80f + .30f * soft, .25f), peel * 1.5f + soft);
        }
        // plates of bark parted by deep upright cracks, with fine fibre, grey lichen and brown in the gaps
        float wx = (F(u, v, 7, 9) - .5f) * .10f, wy = (F(u, v, 7, 19) - .5f) * .06f, f = F(u, v, 40, 7), fibre = N(u + wx * .3f, v, 150, 16, 6), x = (u + wx) * 11, y = (v + wy) * 4; int i = Mathf.FloorToInt(x); float bx = x - i; i = (i % 11 + 11) % 11; y += Hash(i, 3); int j = Mathf.FloorToInt(y); float by = y - j; j = (j % 4 + 4) % 4;
        float ex = Mathf.Min(bx, 1 - bx), ey = Mathf.Min(by, 1 - by) * 2.6f, plate = Step(.03f, .24f, Mathf.Min(ex, ey) + (f - .5f) * .18f), tone = Hash(i + 20, j + 9), split = Step(.62f, .80f, N(u + wx, v, 34, 5, 2)) * plate;
        var o = Mix(C(.17f, .125f, .09f), Mix(C(.40f, .335f, .27f), C(.54f, .48f, .41f), tone * .6f + f * .4f), plate * (1 - .55f * split)); o = Mix(o, C(.55f, .56f, .49f), Step(.60f, .82f, F(u, v, 9, 51)) * plate * .35f);
        return (Mul(o, .70f + .30f * f + .22f * fibre, .2f), plate * 6 - split * 2.4f + f * 2 + fibre * 1.2f);
    });

    /// Close-set small leaves, solid: hedges and the inside of clipped bushes.
    static Pic Hedge()
    {
        const int S = 512; var p = Paint(S, S, 1.2f, (u, v) => (C(.055f, .085f, .03f, .15f), 0)); var r = new System.Random(44); float R() => (float)r.NextDouble();
        for (int i = 0; i < 5200; i++) Leaf(p, R() * S, R() * S, R() * 6.283f, 3.0f + R() * 2.2f, 8 + R() * 6, Mul(Mix(C(.17f, .28f, .07f), C(.40f, .50f, .17f), R()), .35f + .75f * i / 5200), 1 + 4f * i / 5200, true, .25f);
        return p;
    }

    /// World noise used by the shaders: r broad blotches, g fine for streaks, b patches, a grain. Linear.
    static Pic Macro() => Paint(512, 512, 0, (u, v) =>
    {
        float r = F(u, v, 5, 1), g = N(u, v, 32, 32, 7) * .55f + N(u, v, 64, 64, 8) * .30f + N(u, v, 128, 128, 9) * .15f, b = F(u, v, 9, 20); float S(float x) => Step(.18f, .82f, x);
        return (C(S(r), S(g), S(b), F(u, v, 40, 30)), 0);
    });

    static Pic Clouds() => Paint(1024, 1024, 0, (u, v) =>
    {
        float wx = (F(u, v, 6, 3) - .5f) * .10f, wy = (F(u, v, 6, 13) - .5f) * .10f, a = 0, k = .5f; int c = 5;
        for (int i = 0; i < 6; i++) { a += N(u + wx, v + wy, c, c, 60 + i) * k; k *= .5f; c *= 2; } a = Step(.12f, .88f, a); return (C(a, a, a), 0);
    });

    // ---------- see-through pictures ----------
    static Pic Empty(int w, int h, Color bg) { bg.a = 0; var p = new Pic { w = w, h = h, c = new Color[w * h] }; Array.Fill(p.c, bg); return p; }

    /// One leaf with a midrib, light side and dark side. Pointed at both ends; wraps only on tiling pictures.
    static void Leaf(Pic p, float cx, float cy, float a, float hw, float hl, Color c, float z, bool wrap, float shine = 1)
    {
        float ca = Mathf.Cos(a), sa = Mathf.Sin(a); int q = Mathf.CeilToInt(hl + 1);
        for (int y = -q; y <= q; y++) for (int x = -q; x <= q; x++)
        {
            float s = (x * ca + y * sa) / hl, t = -x * sa + y * ca; if (s < -1 || s > 1) continue; float half = hw * Mathf.Sqrt(1 - s * s) * (1 - .35f * s), cov = Mathf.Clamp01(half - Mathf.Abs(t) + .5f); if (cov <= 0) continue;
            int X = (int)cx + x, Y = (int)cy + y; if (wrap) { X = (X % p.w + p.w) % p.w; Y = (Y % p.h + p.h) % p.h; } else if (X < 3 || Y < 3 || X > p.w - 4 || Y > p.h - 4) continue;
            var k = Mul(c, (Mathf.Abs(t) < hw * .12f + .3f ? 1.22f : t > 0 ? 1.09f : .90f) * (.90f + .14f * s), shine); int at = Y * p.w + X;
            var old = p.c[at]; p.c[at] = old.a < .02f ? new Color(k.r, k.g, k.b, cov * shine) : new Color(Lerp(old.r, k.r, cov), Lerp(old.g, k.g, cov), Lerp(old.b, k.b, cov), Mathf.Max(old.a, cov * shine)); if (p.height != null) p.height[at] = Lerp(p.height[at], z + 1 - Mathf.Abs(t) / hw, cov);
        }
    }
    static void Line(Pic p, Vector2 a, Vector2 b, float w0, float w1, Color c)
    {
        float len = (b - a).magnitude; for (float q = 0; q <= len; q += .5f)
        {
            float t = q / Mathf.Max(len, .01f), w = Lerp(w0, w1, t); var m = a + (b - a) * t; int n = Mathf.CeilToInt(w + 1);
            for (int y = -n; y <= n; y++) for (int x = -n; x <= n; x++)
            {
                int X = (int)m.x + x, Y = (int)m.y + y; if (X < 3 || Y < 3 || X > p.w - 4 || Y > p.h - 4) continue; float cov = Mathf.Clamp01(w - Mathf.Sqrt(x * x + y * y) + .5f); if (cov <= 0) continue;
                int at = Y * p.w + X; if (cov > p.c[at].a * .6f) p.c[at] = new Color(c.r, c.g, c.b, Mathf.Max(p.c[at].a, cov));
            }
        }
    }

    /// A leafy branch seen from the side, growing from the middle of the bottom edge. The build hangs these round the crown.
    static Pic Branch(int S, int seed, int twigs, float spread, float leafW, float leafL, int perTwig, Color wood, Color lo, Color hi, float droop, bool paired)
    {
        var p = Empty(S, S, Mix(lo, hi, .4f)); var r = new System.Random(seed); float R() => (float)r.NextDouble(); float k = S / 1024f; var root = new Vector2(S * .5f, 4); float Main(float t) => Mathf.Sin(t * 3.0f + seed) * .05f * S * t;
        var ends = new List<(Vector2 a, Vector2 b, float shade)>();
        for (int i = 0; i < 24; i++) { float t = i / 24f, q = (i + 1) / 24f; Line(p, root + new Vector2(Main(t), t * S * .80f), root + new Vector2(Main(q), q * S * .80f), 5.5f * k * (1 - t * .8f), 5.5f * k * (1 - q * .8f), wood); }
        for (int i = 0; i < twigs; i++)
        {
            float t = .06f + .92f * i / twigs, side = i % 2 == 0 ? 1 : -1, len = S * spread * (.55f + .45f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * .80f + .18f))) * (.75f + .4f * R()), a = Lerp(1.25f, .45f, t) * (.8f + .4f * R()); var from = root + new Vector2(Main(t), t * S * .80f);
            var to = from + new Vector2(Mathf.Sin(a) * side, Mathf.Cos(a) - droop) * len; ends.Add((from, to, R()));
        }
        ends.Add((root + new Vector2(Main(1), S * .80f), root + new Vector2(Main(1) * 1.2f, S * .97f), .9f));
        for (int i = ends.Count - 1; i > 0; i--) { int j = r.Next(i + 1); (ends[i], ends[j]) = (ends[j], ends[i]); }
        int done = 0; foreach (var (from, to, shade) in ends)
        {
            Line(p, from, to, 2.2f * k, 1f * k, wood); var d = to - from; float al = Mathf.Atan2(d.y, d.x), depth = .58f + .42f * (++done / (float)ends.Count);
            for (int j = 0; j < perTwig; j++)
            {
                float t = .12f + .88f * (j + R() * .5f) / perTwig, side = j % 2 == 0 ? 1 : -1, ang = paired ? al + side * (1.0f + .25f * R()) : al + side * (.25f + .75f * R()); ang = Mathf.LerpAngle(ang * 57.3f, -90, droop * .75f) / 57.3f;
                float l = leafL * k * (.75f + .5f * R()) * (1.1f - .35f * t), w = leafW * k * (.8f + .4f * R()); var c = Mul(Mix(lo, hi, shade * .5f + R() * .5f), depth * (.88f + .24f * R())); if (R() < .025f) c = Mix(c, C(.62f, .55f, .22f), .7f);
                var at = from + d * t + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * l; Leaf(p, at.x, at.y, ang, w, l, c, 0, false);
            }
        }
        return p;
    }

    /// Dense round clump, for bushes and for trees far away.
    static Pic Clump(int S, int seed, int count, float w, float l, Color lo, Color hi, Color? bloom)
    {
        var p = Empty(S, S, Mix(lo, hi, .4f)); var r = new System.Random(seed); float R() => (float)r.NextDouble(); float k = S / 512f;
        for (int i = 0; i < count; i++)
        {
            float a = R() * 6.283f, lobe = .80f + .20f * Mathf.Sin(a * 3 + seed) * Mathf.Sin(a * 5 + 1), d = Mathf.Sqrt(R()) * S * .46f * lobe, x = S / 2f + d * Mathf.Cos(a), y = S / 2f + d * Mathf.Sin(a);
            float lift = .55f + .45f * i / count + .16f * (y / S - .5f); Leaf(p, x, y, a + (R() - .5f) * 2.4f, w * k * (.7f + .6f * R()), l * k * (.7f + .6f * R()), Mul(Mix(lo, hi, R()), lift), 0, false);
        }
        if (bloom is { } b) for (int i = 0; i < 64; i++)
        {
            float x = S * (.09f + .82f * R()), y = S * (.09f + .82f * R()), z = k * (.8f + .5f * R()); var c = Mix(b, C(1, .84f, .16f), R() * .8f);
            for (int ring = 0; ring < 2; ring++) for (int j = 0; j < 9; j++) { float a = j * .698f + ring * .35f, q = (ring == 0 ? 9 : 5) * z; Leaf(p, x + Mathf.Cos(a) * q, y + Mathf.Sin(a) * q, a, 4.2f * z, (ring == 0 ? 8 : 5) * z, Mul(c, ring == 0 ? .82f : 1.05f), 0, false); }
        }
        return p;
    }

    /// Palm frond, root at the bottom: narrow leaflets that thin out towards the tip, some split or browned.
    static Pic Frond()
    {
        const int S = 1024; var p = Empty(S / 2, S, C(.24f, .33f, .11f)); var r = new System.Random(5); float R() => (float)r.NextDouble(); float mid = S / 4f;
        for (int i = 0; i < 74; i++) foreach (int side in new[] { -1, 1 })
        {
            float t = .05f + .93f * i / 74, y = t * S * .97f, reach = Mathf.Sin(Mathf.Clamp01(t * .90f + .13f) * Mathf.PI), len = S * .225f * reach * (.85f + .25f * R()) + 6, a = Lerp(.25f, .95f, t) + (R() - .5f) * .16f;
            var c = Mix(Mul(C(.24f, .36f, .11f), .8f + .4f * R()), C(.50f, .56f, .24f), R() * .5f); if (R() < .07f) c = C(.60f, .50f, .28f); float hl = len * .5f; var d = new Vector2(Mathf.Cos(a) * side, Mathf.Sin(a)); Leaf(p, mid + d.x * hl, y + d.y * hl, Mathf.Atan2(d.y, d.x), 4.6f, hl, c, 0, false);
        }
        Line(p, new(mid, 4), new(mid, S * .97f), 5, 1.4f, C(.52f, .53f, .27f)); return p;
    }

    /// Tuft of blades from the bottom edge.
    static Pic Blades(int seed, Color lo, Color hi, Color tip, int n)
    {
        const int W = 512, H = 256; var p = Empty(W, H, Mix(lo, hi, .5f)); var r = new System.Random(seed); float R() => (float)r.NextDouble();
        for (int i = 0; i < n; i++)
        {
            float x = 24 + R() * (W - 48), lean = (R() - .5f) * 90, h = H * (.35f + .58f * R()), w = 2.6f + R() * 2.0f; var c = Mul(Mix(lo, hi, R()), .66f + .4f * i / n); var a = new Vector2(x, 0);
            for (int k = 1; k <= 9; k++) { float t = k / 9f; var b = new Vector2(x + lean * t * t, h * t); Line(p, a, b, w * (1 - (t - .11f) * .92f), w * (1 - t * .92f), Mix(c, tip, t * t * .6f)); a = b; }
        }
        for (int x = 3; x < W - 3; x++) for (int y = 0; y < 3; y++) p.c[y * W + x] = p.c[3 * W + x]; return p;
    }

    /// Long hazy row of tree tops for the horizon.
    static Pic TreeLine()
    {
        const int W = 2048, H = 256; var p = Empty(W, H, C(.20f, .25f, .13f)); var r = new System.Random(77); float R() => (float)r.NextDouble();
        for (int pass = 0; pass < 2; pass++) for (int i = 0; i < 120; i++)
        {
            float x = (i + R()) * W / 120, h = H * (pass == 0 ? .40f + .50f * R() * R() : .18f + .30f * R()), w = h * (.35f + .45f * R()), tone = (pass == 0 ? .70f : .95f) * (.8f + .4f * R()); bool tall = R() < .3f; if (tall) w *= .45f;
            for (int k = 0; k < 130; k++)
            {
                float a = R() * 6.283f, d = Mathf.Sqrt(R()), X = x + Mathf.Cos(a) * d * w, Y = h * .58f + Mathf.Sin(a) * d * h * .42f; X = Mathf.Repeat(X, W); if (Y > H - 8) continue; float up = Mathf.Clamp01(Y / h);
                int q = 3 + r.Next(4); var c = Mul(Mix(C(.15f, .19f, .09f), C(.33f, .38f, .18f), up * .7f + R() * .3f), tone);
                for (int yy = -q; yy <= q; yy++) for (int xx = -q; xx <= q; xx++) { if (xx * xx + yy * yy > q * q) continue; int Q = (int)Y + yy; if (Q < 0 || Q >= H) continue; c.a = 1; p.c[Q * W + (((int)X + xx) % W + W) % W] = Mul(c, .9f + .15f * yy / q); }
            }
            for (int y = 0; y < h * .3f; y++) for (int dx = -1; dx <= 1; dx++) p.c[y * W + (((int)x + dx) % W + W) % W] = C(.20f, .17f, .13f);
        }
        for (int x = 0; x < W; x++) { int top = (int)(H * (.10f + .10f * N(x / (float)W, .3f, 60, 4, 3))); for (int y = 0; y < top; y++) p.c[y * W + x] = Mul(C(.24f, .27f, .13f), .7f + .5f * Hash(x / 2, y / 2)); } return p;
    }

    /// Four road and ground decals side by side in a 2 x 2 sheet: cracks, tar patch, oil and water stain, fallen leaves.
    static Pic Decals()
    {
        const int S = 1024, H = 512; var p = Paint(S, S, 0, (u, v) =>
        {
            int q = (u < .5f ? 0 : 1) + (v < .5f ? 0 : 2); float x = Mathf.Repeat(u * 2, 1), y = Mathf.Repeat(v * 2, 1), ex = Mathf.Min(Mathf.Min(x, 1 - x), Mathf.Min(y, 1 - y)), g = F(u, v, 24, 5), grit = Hash((int)(u * S), (int)(v * S)), away = Mathf.Sqrt((x - .5f) * (x - .5f) + (y - .5f) * (y - .5f)) * 2;
            if (q == 0) { var c = Cells(u + (F(u, v, 20, 8) - .5f) * .06f, v + (F(u, v, 20, 18) - .5f) * .06f, 12, 4); float line = 1 - Step(.006f, .035f + .03f * g, c.d2 - c.d1); return (C(.09f, .085f, .08f, line * Step(1.0f, .45f, away + (g - .5f) * .7f) * .85f), 0); }
            if (q == 1) { float wob = (F(u, v, 14, 2) - .5f) * .05f, inside = Step(.04f, .13f, ex + wob), rim = inside * (1 - Step(.065f, .10f, ex + wob)); float k = .17f + .06f * grit + .03f * g - .06f * rim; return (C(k, k, k * .98f, inside * .50f), 0); }
            if (q == 2) return (C(.07f, .06f, .055f, Mathf.Clamp01(Step(.95f, .1f, away + (F(u, v, 10, 3) - .5f) * 1.1f)) * (.35f + .3f * g)), 0);
            return (C(.36f, .26f, .13f, 0), 0);
        });
        var r = new System.Random(9); float R() => (float)r.NextDouble();
        for (int i = 0; i < 300; i++) { float a = R() * 6.283f, d = R() * H * .43f; Leaf(p, H * 1.5f + Mathf.Cos(a) * d, H * 1.5f + Mathf.Sin(a) * d, R() * 6.283f, 4 + R() * 3, 10 + R() * 7, Mul(Mix(C(.42f, .28f, .12f), C(.66f, .54f, .22f), R()), .7f + .4f * R()), 0, false); }
        return p;
    }

    /// Everything the campus needs: name, and a painter run when the build gets to it.
    public static readonly (string name, Func<Pic> make)[] All =
    {
        ("brick", () => Bricks(2048, 16, 48, new[] { C(.55f, .29f, .22f), C(.64f, .35f, .26f), C(.70f, .41f, .31f), C(.66f, .45f, .35f) }, C(.62f, .55f, .47f), 1.15f, .06f)),
        ("buff", () => Bricks(1024, 8, 24, new[] { C(.70f, .57f, .42f), C(.80f, .67f, .50f), C(.86f, .76f, .60f), C(.74f, .64f, .51f) }, C(.62f, .55f, .46f), 1.0f, .03f)),
        ("paver", Pavers), ("asphalt", Asphalt), ("plaster", Plaster), ("grass", Grass), ("dry", Dry), ("dirt", Dirt), ("crop", Crop), ("kerb", Kerb), ("bark", () => Bark(false)), ("palmbark", () => Bark(true)), ("palebark", () => Bark(false, true)), ("hedge", Hedge),
        ("macro", Macro), ("clouds", Clouds), ("decals", Decals), ("treeline", TreeLine), ("frond", Frond),
        ("leaf", () => Clump(512, 3, 620, 6.5f, 14, C(.27f, .38f, .12f), C(.54f, .64f, .27f), null)),
        ("flower", () => Clump(512, 8, 460, 6, 13, C(.27f, .40f, .13f), C(.50f, .62f, .24f), C(.98f, .55f, .05f))),
        ("neem", () => Branch(1024, 21, 26, .40f, 9, 27, 24, C(.30f, .23f, .16f), C(.25f, .34f, .12f), C(.48f, .56f, .23f), .10f, true)),
        ("broad", () => Branch(1024, 34, 20, .38f, 17, 30, 13, C(.33f, .26f, .18f), C(.28f, .38f, .12f), C(.55f, .63f, .27f), .05f, false)),
        ("euca", () => Branch(1024, 47, 20, .36f, 8, 50, 13, C(.46f, .38f, .30f), C(.33f, .40f, .24f), C(.58f, .64f, .42f), .55f, false)),
        ("blades", () => Blades(3, C(.30f, .40f, .13f), C(.46f, .56f, .20f), C(.60f, .60f, .32f), 190)),
        ("straw", () => Blades(4, C(.48f, .42f, .22f), C(.68f, .59f, .36f), C(.80f, .72f, .48f), 90)),
        ("grime", () => Paint(128, 128, 0, (u, v) => (C(.13f, .105f, .08f, Mathf.Pow(1 - v, 2.2f) * (.62f + .30f * N(u, v, 8, 4, 2)) * Step(0, .04f, 1 - v)), 0))),
        ("wear", () => Paint(256, 256, 0, (u, v) => { float e = Mathf.Sin(u * Mathf.PI); return (C(.10f, .095f, .09f, e * e * (.20f + .30f * N(u, v, 5, 6, 3))), 0); })),
        ("silt", () => Paint(256, 256, 0, (u, v) => (C(.62f, .51f, .38f, Mathf.Clamp01(Mathf.Pow(1 - u, 1.6f) * (.35f + 1.0f * F(u, v, 5, 6)))), 0))),
        ("soft", () => Paint(64, 64, 0, (u, v) => { float d = Mathf.Clamp01(1 - 2 * Mathf.Sqrt((u - .5f) * (u - .5f) + (v - .5f) * (v - .5f))); return (C(1, 1, 1, d * d), 0); })),
    };
    public static bool SeeThrough(string n) => n is "leaf" or "flower" or "neem" or "broad" or "euca" or "frond" or "blades" or "straw" or "treeline" or "grime" or "wear" or "silt" or "soft" or "decals";
}
