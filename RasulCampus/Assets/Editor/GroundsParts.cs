using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Shapes used by GroundsBuilder. Fronts face +Z.
public static class GroundsParts
{
    static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// Square bar between two points.
    public static void Bar(MB b, string mat, Vector3 p, Vector3 q, float w)
    {
        var d = (q - p).normalized; var s = Vector3.Cross(Mathf.Abs(d.y) > .95f ? Vector3.right : Vector3.up, d).normalized * (w / 2); var t = Vector3.Cross(d, s).normalized * (w / 2);
        foreach (var (a, c) in new[] { (s, t), (t, s), (-s, t), (-t, s) }) b.Poly(mat, a, p + a + c, p + a - c, q + a - c, q + a + c);
    }

    /// Hanging wire: three-sided, a few straight pieces.
    public static void Wire(MB b, Vector3 p, Vector3 q, float sag, float r)
    {
        const int N = 8; Vector3 At(int i) { float t = (float)i / N; return Vector3.Lerp(p, q, t) + Vector3.down * (sag * 4 * t * (1 - t)); }
        var s = Vector3.Cross(Vector3.up, q - p).normalized; var ring = new[] { Vector3.up, s * .87f - Vector3.up * .5f, -s * .87f - Vector3.up * .5f };
        for (int i = 0; i < N; i++) for (int k = 0; k < 3; k++)
        { Vector3 a = At(i), c = At(i + 1), u = ring[k], v = ring[(k + 1) % 3]; b.Raw("BlackMetal", new[] { a + u * r, c + u * r, c + v * r, a + v * r }, new[] { (u + v).normalized, (u + v).normalized, (u + v).normalized, (u + v).normalized }, new Vector2[4]); }
    }

    // ---------------------------------------------------------------- flags

    /// Flag of Pakistan, hoist at x = 0, running to +X, lower edge at y = 0. Seen from both sides.
    public static void Flag(MB b, float w, float h, float wave, int cols)
    {
        Vector3 P(float x, float y, float off) { float t = x / w; return V(x * .985f, y - t * t * h * .07f, Mathf.Sin(t * 7.5f + y / h * .8f) * wave * Mathf.Sqrt(t) + off); }
        void Quad(string mat, Vector2 a, Vector2 c, Vector2 d, Vector2 e, float off)
        {
            foreach (int s in new[] { -1, 1 }) { var p = new[] { a, c, d, e }.Select(q => P(q.x, q.y, off * s)).ToArray(); b.Poly(mat, Vector3.forward * s, p[0], p[1], p[2]); if (d != e) b.Poly(mat, Vector3.forward * s, p[0], p[2], p[3]); }
        }
        for (int i = 0; i < cols; i++)
        {
            float x0 = w * i / cols, x1 = w * (i + 1) / cols; string mat = i < Mathf.RoundToInt(cols / 4f) ? "GroundsFlagWhite" : "GroundsFlagGreen";
            for (int k = 0; k < 2; k++) Quad(mat, new(x0, h * k / 2), new(x1, h * k / 2), new(x1, h * (k + 1) / 2), new(x0, h * (k + 1) / 2), .002f);
        }
        // crescent and star on the green part, both leaning to the upper outer corner
        var c0 = new Vector2(w * .625f, h * .5f); var dir = new Vector2(.75f, .66f).normalized; float r = h * .3f, r2 = h * .275f, shift = h * .085f, turn = Mathf.Atan2(dir.y, dir.x), lift = .012f + wave * .03f; int n = cols > 10 ? 20 : 10;
        Vector2 Out(float a) => c0 + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; Vector2 In(float a) => c0 + dir * shift + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r2;
        // the two circles meet at this half angle, measured from the leaning direction
        float cut = Mathf.Acos(Mathf.Clamp((r * r + shift * shift - r2 * r2) / (2 * r * shift), -1, 1)), cut2 = Mathf.Acos(Mathf.Clamp((r * r - r2 * r2 - shift * shift) / (2 * r2 * shift), -1, 1));
        for (int i = 0; i < n; i++)
        { float a = turn + Mathf.Lerp(cut, 2 * Mathf.PI - cut, (float)i / n), c = turn + Mathf.Lerp(cut, 2 * Mathf.PI - cut, (i + 1f) / n), a2 = turn + Mathf.Lerp(cut2, 2 * Mathf.PI - cut2, (float)i / n), d2 = turn + Mathf.Lerp(cut2, 2 * Mathf.PI - cut2, (i + 1f) / n); Quad("GroundsFlagWhite", Out(a), Out(c), In(d2), In(a2), lift); }
        var star = c0 + dir * (h * .17f); Vector2 S(int i) { float a = turn + i * Mathf.PI / 5; return star + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (h * (i % 2 == 0 ? .1f : .04f)); }
        for (int i = 0; i < 10; i++) Quad("GroundsFlagWhite", star, S(i), S((i + 1) % 10), S((i + 1) % 10), lift);
    }

    /// Red and white pole with a small flag, as used along the horse track.
    public static GameObject TrackFlag(Transform parent)
    {
        var b = new MB(); for (int i = 0; i < 5; i++) b.Cyl(i % 2 == 0 ? "GroundsRed" : "GroundsFlagWhite", 0, 0, i * .6f, i * .6f + .6f, .03f, .03f, 6);
        b.m = Matrix4x4.Translate(V(.03f, 2.2f, 0)); Flag(b, 1.15f, .76f, .09f, 8); b.m = Matrix4x4.identity; var g = b.Make("Grounds track flag", parent); GroundsBuilder.Far(g, .012f); return g;
    }

    // ---------------------------------------------------------------- letters

    /// Strokes of each letter in a box one unit high; the last number is the letter's width.
    static (float[][] strokes, float width) Letter(char c) => c switch
    {
        '#' => (new[] { new[] { .2f, 0, .32f, 1 }, new[] { .52f, 0, .64f, 1 }, new[] { 0, .32f, .8f, .32f }, new[] { .04f, .68f, .84f, .68f } }, .84f),
        'R' => (new[] { new[] { .1f, 0, .1f, 1 }, new[] { .1f, .91f, .5f, .91f, .63f, .83f, .66f, .71f, .63f, .59f, .5f, .5f, .1f, .5f }, new[] { .4f, .5f, .68f, 0 } }, .76f),
        'A' => (new[] { new[] { .08f, 0, .42f, 1 }, new[] { .42f, 1, .76f, 0 }, new[] { .2f, .3f, .64f, .3f } }, .84f),
        'S' => (new[] { new[] { .66f, .8f, .55f, .9f, .4f, .92f, .22f, .9f, .11f, .79f, .12f, .65f, .24f, .55f, .52f, .46f, .64f, .36f, .65f, .22f, .55f, .11f, .37f, .08f, .2f, .1f, .08f, .21f } }, .74f),
        'U' => (new[] { new[] { .1f, 1, .1f, .3f, .17f, .15f, .3f, .08f, .46f, .08f, .59f, .15f, .66f, .3f, .66f, 1 } }, .76f),
        'L' => (new[] { new[] { .1f, 1, .1f, 0 }, new[] { .1f, .09f, .6f, .09f } }, .62f),
        'I' => (new[] { new[] { .1f, 0, .1f, 1 } }, .2f),
        'N' => (new[] { new[] { .1f, 0, .1f, 1 }, new[] { .1f, .95f, .66f, .05f }, new[] { .66f, 0, .66f, 1 } }, .76f),
        'P' => (new[] { new[] { .1f, 0, .1f, 1 }, new[] { .1f, .91f, .5f, .91f, .63f, .83f, .66f, .7f, .63f, .57f, .5f, .48f, .1f, .48f } }, .74f),
        _ => (new float[0][], .4f)
    };

    /// Solid block letters centred on x, standing on y, with their back at z. Returns the total width.
    public static float Text(MB b, string mat, string text, float x, float y, float z, float size, float stroke, float depth)
    {
        const float space = .14f; float total = (text.Sum(c => Letter(c).width) + space * (text.Length - 1)) * size, at = x + total / 2;
        // a viewer in front (+Z) sees +X on the left, so letters run from +X to -X
        foreach (char c in text)
        {
            var (strokes, width) = Letter(c);
            foreach (var s in strokes) for (int i = 0; i + 3 < s.Length; i += 2)
            {
                Vector2 p = new(at - s[i] * size, y + s[i + 1] * size), q = new(at - s[i + 2] * size, y + s[i + 3] * size), d = (q - p).normalized, n = new Vector2(-d.y, d.x) * (stroke / 2);
                if (s.Length > 4) { if (i > 0) p -= d * stroke * .2f; if (i + 4 < s.Length) q += d * stroke * .2f; }       // close the bends
                // keep feet and tops level with the line
                Vector2 Cap(Vector2 v) => new(v.x, Mathf.Clamp(v.y, y, y + size)); Slab(b, mat, z, z + depth, Cap(p + n), Cap(q + n), Cap(q - n), Cap(p - n));
            }
            at -= (width + space) * size;
        }
        return total;
    }

    static void Slab(MB b, string mat, float z0, float z1, params Vector2[] p)
    {
        Vector3 F(Vector2 v, float z) => new(v.x, v.y, z); var mid = p.Aggregate(Vector2.zero, (a, v) => a + v) / p.Length;
        b.Poly(mat, Vector3.forward, p.Select(v => F(v, z1)).ToArray()); b.Poly(mat, Vector3.back, p.Select(v => F(v, z0)).ToArray());
        for (int i = 0; i < p.Length; i++) { Vector2 a = p[i], c = p[(i + 1) % p.Length], e = c - a; if (e.sqrMagnitude < 1e-8f) continue; var o = new Vector2(e.y, -e.x); if (Vector2.Dot(o, (a + c) / 2 - mid) < 0) o = -o; b.Poly(mat, o, F(a, z0), F(c, z0), F(c, z1), F(a, z1)); }
    }

    public static void Heart(MB b, string mat, float x, float y, float z, float r, float depth)
    {
        const int N = 28; Vector2 H(int i) { float t = i * 2 * Mathf.PI / N, s = Mathf.Sin(t); return new(x + 16 * s * s * s / 16 * r, y + (13 * Mathf.Cos(t) - 5 * Mathf.Cos(2 * t) - 2 * Mathf.Cos(3 * t) - Mathf.Cos(4 * t)) / 16 * r); }
        var c = new Vector2(x, y);
        for (int i = 0; i < N; i++)
        {
            Vector2 p = H(i), q = H(i + 1), e = q - p, o = new(e.y, -e.x); if (Vector2.Dot(o, (p + q) / 2 - c) < 0) o = -o;
            b.Poly(mat, Vector3.forward, V(c.x, c.y, z + depth + .05f), V(p.x, p.y, z + depth), V(q.x, q.y, z + depth)); b.Poly(mat, Vector3.back, V(c.x, c.y, z), V(p.x, p.y, z), V(q.x, q.y, z)); b.Poly(mat, o, V(p.x, p.y, z), V(q.x, q.y, z), V(q.x, q.y, z + depth), V(p.x, p.y, z + depth));
        }
    }

    // ---------------------------------------------------------------- street pieces

    /// Sign on a post. SPEED, CROSS (warning triangle), LEFT, RIGHT or P.
    public static void Sign(MB b, string kind)
    {
        b.Cyl("Steel", 0, 0, 0, kind == "CROSS" ? 2.9f : 3, .035f, .035f, 8);
        void Round(string mat, float r, float z) => b.Poly(mat, Vector3.forward, Enumerable.Range(0, 24).Select(i => V(Mathf.Cos(i * Mathf.PI / 12) * r, 2.6f + Mathf.Sin(i * Mathf.PI / 12) * r, z)).ToArray());
        void Back(Vector3[] p) => b.Poly("SignGrey", Vector3.back, p.Select(q => V(q.x, q.y, .03f)).ToArray());
        Vector3 T(float s, float z, int i) => V((i == 0 ? -1 : i == 1 ? 1 : 0) * s, 2.5f + (i == 2 ? 1.08f : -.58f) * s, z);
        if (kind == "SPEED") { Round("GroundsRed", .36f, .05f); Round("SignWhite", .27f, .055f); foreach (int s in new[] { 0, 1 }) b.Box("SignDark", .03f - s * .24f, .17f - s * .24f, 2.47f, 2.73f, .055f, .06f); foreach (int s in new[] { 0, 1 }) b.Box("SignWhite", .07f - s * .24f, .13f - s * .24f, 2.52f, 2.68f, .06f, .065f); Back(Enumerable.Range(0, 24).Select(i => V(Mathf.Cos(i * Mathf.PI / 12) * .36f, 2.6f + Mathf.Sin(i * Mathf.PI / 12) * .36f, 0)).ToArray()); }
        else if (kind == "CROSS")
        {
            var a = Enumerable.Range(0, 3); b.Poly("GroundsRed", Vector3.forward, a.Select(i => T(.45f, .05f, i)).ToArray()); b.Poly("SignWhite", Vector3.forward, a.Select(i => T(.31f, .055f, i)).ToArray()); Back(a.Select(i => T(.45f, 0, i)).ToArray());
            b.Box("SignDark", -.025f, .025f, 2.36f, 2.66f, .055f, .06f); b.Box("SignDark", -.12f, .12f, 2.47f, 2.52f, .055f, .06f);
        }
        else
        {
            b.Box("SignWhite", -.4f, .4f, 2.2f, 3, .03f, .05f); b.Box("SignBlue", -.37f, .37f, 2.23f, 2.97f, .05f, .055f);
            if (kind == "P") { Text(b, "SignWhite", "P", 0, 2.35f, .055f, .5f, .09f, .008f); return; }
            int d = kind == "LEFT" ? 1 : -1;       // the driver's left is +X here
            b.Box("SignWhite", d > 0 ? -.24f : -.06f, d > 0 ? .06f : .24f, 2.54f, 2.66f, .055f, .062f); b.Poly("SignWhite", Vector3.forward, V(d * .05f, 2.42f, .062f), V(d * .05f, 2.78f, .062f), V(d * .28f, 2.6f, .062f));
        }
    }

    public static void Bin(MB b, float x, float z, float y)
    { b.Cyl("GroundsDoor", x, z, y + .12f, y + .85f, .2f, .24f, 10); var m = b.m; b.m = m * Matrix4x4.Translate(V(x, 0, z)); b.Disc("SignDark", .22f, y + .8f, 10); b.m = m; foreach (int s in new[] { -1, 1 }) b.Box("Steel", x + s * .27f - .02f, x + s * .27f + .02f, y, y + .95f, z - .02f, z + .02f); }

    /// Blue booth with an open front and a small pyramid roof.
    public static void SentryBox(MB b)
    {
        const string M = "GroundsBooth"; b.Box("GroundsConcrete", -.95f, .95f, 0, .15f, -.95f, 1.15f);
        b.Box(M, -.75f, .75f, .15f, 2.35f, -.75f, -.69f);
        foreach (int s in new[] { -1, 1 })
        {
            float a = s * .75f, c = s * .69f, x0 = Mathf.Min(a, c), x1 = Mathf.Max(a, c); b.Box(M, x0, x1, .15f, 1.15f, -.75f, .75f); b.Box(M, x0, x1, 1.95f, 2.35f, -.75f, .75f); b.Box(M, x0, x1, 1.15f, 1.95f, -.75f, -.5f); b.Box(M, x0, x1, 1.15f, 1.95f, .5f, .75f);
            b.Box("GroundsFlagWhite", x0, x1, 1.13f, 1.17f, -.5f, .5f); b.Box(M, s * .6f - .15f, s * .6f + .15f, .15f, 2.35f, .69f, .75f);
        }
        b.Box(M, -.75f, .75f, 2.05f, 2.35f, .69f, .75f); b.Box("GroundsFlagWhite", -.9f, .9f, 2.35f, 2.43f, -.9f, .9f); b.Box("DarkWood", -.6f, .6f, .95f, 1, -.69f, -.4f);
        var top = V(0, 3.05f, 0); var k = new[] { V(-.9f, 2.43f, -.9f), V(.9f, 2.43f, -.9f), V(.9f, 2.43f, .9f), V(-.9f, 2.43f, .9f) };
        for (int i = 0; i < 4; i++) { Vector3 p = k[i], q = k[(i + 1) % 4]; b.Poly(M, p + q - Vector3.up * 4, p, q, top); }
    }

    /// Curved shelter of black slats over a bench, with a table and a second bench. Back at z = 0, about 7 m long.
    public static void Shelter(MB b)
    {
        // side view of the curve: up from the ground behind the bench, over the table
        Vector2 C(float t) { float a = Mathf.Lerp(-28, 118, t) * Mathf.Deg2Rad; return new(1.9f - Mathf.Cos(a) * 1.8f, 1.05f + Mathf.Sin(a) * 1.95f); }
        const int N = 26; const float half = 3.5f;
        foreach (float x in new[] { -half + .15f, 0, half - .15f })
            for (int i = 0; i < N; i++) { Vector2 p = C((float)i / N), q = C((i + 1f) / N); Bar(b, "BlackMetal", V(x, p.y, p.x), V(x, q.y, q.x), .09f); }
        for (int i = 0; i <= N; i++) { var p = C((float)i / N); var q = C((float)i / N + .01f); var d = (q - p).normalized; var m = b.m; b.m = m * Matrix4x4.TRS(V(0, p.y, p.x), Quaternion.Euler(-Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 0, 0), Vector3.one); b.Box("BlackMetal", -half, half, .045f, .085f, -.045f, .045f); b.m = m; }
        foreach (float x in new[] { -half + .15f, 0, half - .15f }) { b.Box("BlackMetal", x - .05f, x + .05f, 0, .15f, .2f, 3.1f); }
        void Planks(float z, float width, float y, int n) { float w = width / n; for (int i = 0; i < n; i++) b.Box("GroundsPlank", -3, 3, y, y + .045f, z - width / 2 + i * w, z - width / 2 + i * w + w - .015f); }
        Planks(.95f, .45f, .45f, 3); Planks(1.95f, .8f, .74f, 5); Planks(2.95f, .4f, .45f, 3);
        foreach (float x in new[] { -2.5f, 2.5f }) { b.Box("BlackMetal", x - .04f, x + .04f, 0, .45f, .75f, .83f); b.Box("BlackMetal", x - .04f, x + .04f, 0, .45f, 1.05f, 1.13f); foreach (float z in new[] { 1.65f, 2.25f }) b.Box("BlackMetal", x - .04f, x + .04f, 0, .74f, z - .04f, z + .04f); Bar(b, "BlackMetal", V(x, 0, 2.75f), V(x, .45f, 3.12f), .06f); Bar(b, "BlackMetal", V(x, 0, 3.12f), V(x, .45f, 2.75f), .06f); }
    }

    public static void GuardTower(MB b)
    {
        b.Box("GroundsConcrete", -1.5f, 1.5f, 0, 4.3f, -1.5f, 1.5f); b.Box("White", -1.95f, 1.95f, 4.3f, 4.5f, -1.95f, 1.95f); b.Box("GroundsDoor", -.45f, .45f, .1f, 2.1f, 1.5f, 1.56f);
        foreach (int k in new[] { 0, 1, 2, 3 }) { var m = b.m; b.m = m * CampusBuilder.Turn(k * 90); b.Box("GroundsConcrete", -1.7f, 1.7f, 4.5f, 5.4f, 1.55f, 1.7f); b.Box("GroundsConcrete", 1.45f, 1.7f, 5.4f, 6.7f, 1.45f, 1.7f); b.m = m; }
        b.Box("White", -2.2f, 2.2f, 6.7f, 6.92f, -2.2f, 2.2f);
    }

    /// Mast with a bank of lamps looking towards +Z.
    public static void Floodlight(MB b)
    {
        b.Box("GroundsConcrete", -.4f, .4f, 0, .4f, -.4f, .4f); b.Cyl("Steel", 0, 0, .4f, 16, .17f, .09f, 10); foreach (float y in new[] { 15.1f, 16 }) b.Box("Steel", -1.5f, 1.5f, y, y + .1f, -.05f, .12f);
        var m = b.m;
        foreach (float y in new[] { 15.25f, 16.15f }) foreach (float x in new[] { -1.15f, -.38f, .38f, 1.15f }) { b.m = m * Matrix4x4.TRS(V(x, y, .15f), Quaternion.Euler(32, 0, 0), Vector3.one); b.Box("SignGrey", -.3f, .3f, 0, .5f, -.12f, .1f); b.Box("LampGlow", -.26f, .26f, .04f, .46f, .1f, .115f); }
        b.m = m;
    }

    /// Concrete steps for spectators with a light roof; the lowest step is at z = 0 and it rises backwards.
    public static void Stand(MB b, float half, int rows)
    {
        for (int i = 0; i < rows; i++) { float z = -i * .85f, y = .42f * (i + 1); b.Box("GroundsConcrete", -half, half, 0, y, z - .85f, z); b.Box("GroundsFlagWhite", -half, half, y - .06f, y + .012f, z - .12f, z + .012f); }
        float back = -rows * .85f; b.Box("Brick", -half, half, 0, .42f * rows + 1, back - .2f, back); foreach (int s in new[] { -1, 1 }) b.Box("GroundsConcrete", s * half - .1f, s * half + .1f, 0, .42f * rows + .5f, back, -.9f);
        for (int i = 0; i <= 4; i++) { float x = -half + .2f + i * (half * 2 - .4f) / 4; b.Cyl("Steel", x, back - .3f, 0, 5, .07f, .07f, 8); Bar(b, "Steel", V(x, 5, back - .3f), V(x, 5.5f, -.1f), .09f); Bar(b, "Steel", V(x, 3.6f, back - .3f), V(x, 5.25f, back + 1.8f), .06f); }
        var m = b.m; b.m = m * Matrix4x4.TRS(V(0, 5.02f, back - .5f), Quaternion.Euler(-Mathf.Atan2(.5f, -back + .2f) * Mathf.Rad2Deg, 0, 0), Vector3.one); b.Box("GroundsRoofSheet", -half - .3f, half + .3f, .04f, .1f, 0, -back + .8f); b.m = m;
    }

    // ---------------------------------------------------------------- power line

    public static readonly Vector3[] PylonHooks = { new(-3.1f, 17.1f, 0), new(3.1f, 17.1f, 0), new(-2.6f, 19.6f, 0), new(2.6f, 19.6f, 0), new(-3.1f, 14.6f, 0), new(3.1f, 14.6f, 0) };

    /// Four-legged lattice tower, 23 m; wires run along Z.
    public static GameObject Pylon(Transform parent)
    {
        var b = new MB(); const string S = "Steel"; float Half(float y) => y < 14 ? Mathf.Lerp(1.9f, .6f, y / 14) : Mathf.Lerp(.6f, .45f, (y - 14) / 7); var lv = new[] { 0f, 3.4f, 6.3f, 8.8f, 11, 12.8f, 14.6f, 16, 17.6f, 19, 20.6f };
        Vector3 K(float y, int c) { float h = Half(y); return V(c is 0 or 3 ? -h : h, y, c < 2 ? -h : h); }
        for (int c = 0; c < 4; c++)
        {
            int e = (c + 1) % 4; Bar(b, S, K(0, c), K(14, c), .13f); Bar(b, S, K(14, c), K(20.6f, c), .1f); Bar(b, S, K(20.6f, c), V(0, 23, 0), .08f); var f = K(0, c); b.Box("GroundsConcrete", f.x - .3f, f.x + .3f, 0, .35f, f.z - .3f, f.z + .3f);
            for (int i = 0; i < lv.Length - 1; i++) { Bar(b, S, K(lv[i], c), K(lv[i + 1], e), .06f); Bar(b, S, K(lv[i], e), K(lv[i + 1], c), .06f); if (i > 0) Bar(b, S, K(lv[i], c), K(lv[i], e), .06f); }
        }
        foreach (var h in PylonHooks)
        {
            float s = Mathf.Sign(h.x), y = h.y + .9f, i = Half(y); var tip = V(h.x, y, 0);
            foreach (int z in new[] { -1, 1 }) { Bar(b, S, V(s * i, y, z * i), tip, .07f); Bar(b, S, V(s * i, y + .75f, z * i), tip, .06f); }
            for (int k = 0; k < 6; k++) b.Cyl("BlackMetal", h.x, 0, h.y + .08f + k * .13f, h.y + .13f + k * .13f, .1f, .1f, 8);
        }
        var g = b.Make("Grounds pylon", parent); return g;
    }

    /// Concrete street pole with one cross-arm; wires run along Z at 8.02 m.
    public static GameObject Pole(Transform parent)
    {
        var b = new MB(); b.Cyl("GroundsConcrete", 0, 0, 0, 8.4f, .17f, .1f, 8); b.Box("Steel", -.95f, .95f, 7.65f, 7.77f, -.06f, .06f); foreach (int s in new[] { -1, 1 }) Bar(b, "Steel", V(s * .6f, 7.68f, 0), V(0, 7.1f, 0), .04f);
        foreach (float x in new[] { -.75f, .75f }) b.Cyl("White", x, 0, 7.77f, 8, .055f, .04f, 8); b.Cyl("White", 0, 0, 8.4f, 8.5f, .05f, .04f, 6); var g = b.Make("Grounds pole", parent); GroundsBuilder.Far(g, .012f); return g;
    }

    // ---------------------------------------------------------------- buildings

    /// Two-storey brick block around one or more open courts, with an arched way in to each court from the front.
    public static GameObject Courtyard(string name, Transform parent, float width, float depth, int courts)
    {
        var b = new MB(); const float F = 3.5f, H = 7.2f, wing = 7, end = 6.5f; float X = width / 2, Z = depth / 2, open = (width - end * (courts + 1)) / courts, zc = Z - wing; var mid = Enumerable.Range(0, courts).Select(i => -X + end + open / 2 + i * (open + end)).ToArray();
        void Mass(float x0, float x1, float y0, float y1, float z0, float z1) => b.Box("Brick", x0, x1, y0, y1, z0, z1);
        // front wing is cut by the ways in; the other wings are plain
        float left = -X; foreach (float c in mid.Append(X + 1.6f)) { Mass(left, Mathf.Min(c - 1.6f, X), 0, F, zc, Z); left = c + 1.6f; }
        Mass(-X, X, F, H, zc, Z); Mass(-X, X, 0, H, -Z, -zc); for (int i = 0; i <= courts; i++) { float x = -X + i * (open + end); Mass(x, x + end, 0, H, -zc, zc); }
        // roof, parapet and bands: outer ring, and a rim round each court
        void Rim(float x0, float x1, float z0, float z1, float t, float y0, float y1, string mat)
        { b.Box(mat, x0 - t, x1 + t, y0, y1, z1, z1 + t); b.Box(mat, x0 - t, x1 + t, y0, y1, z0 - t, z0); b.Box(mat, x0 - t, x0, y0, y1, z0, z1); b.Box(mat, x1, x1 + t, y0, y1, z0, z1); }
        Rim(-X, X, -Z, Z, .1f, F - .1f, F + .12f, "White"); Rim(-X, X, -Z, Z, .06f, 0, .5f, "BlackStone"); Rim(-X + .22f, X - .22f, -Z + .22f, Z - .22f, .22f, H, H + .7f, "Brick"); Rim(-X + .28f, X - .28f, -Z + .28f, Z - .28f, .34f, H + .7f, H + .85f, "White");
        b.Box("Roof", -X + .1f, X - .1f, H, H + .04f, zc, Z - .1f); b.Box("Roof", -X + .1f, X - .1f, H, H + .04f, -Z + .1f, -zc); for (int i = 0; i <= courts; i++) { float x = -X + i * (open + end); b.Box("Roof", x, x + end, H, H + .04f, -zc, zc); }
        // outside windows, and a taller centre bay over each way in
        void Windows(float half, float z, System.Func<float, bool> skip) { int n = Mathf.FloorToInt((half * 2 - 1.5f) / 3.3f); for (int i = 0; i < n; i++) { float x = (i - (n - 1) / 2f) * 3.3f; if (skip(x)) continue; b.Window(x, 1.1f, z, 1.4f, 1.5f, false); b.Window(x, F + 1, z, 1.4f, 1.6f, false); } }
        Windows(X, Z, x => mid.Any(c => Mathf.Abs(x - c) < 2.9f)); b.m = CampusBuilder.Turn(180); Windows(X, Z, _ => false); foreach (int s in new[] { -1, 1 }) { b.m = CampusBuilder.Turn(s * 90); Windows(Z, X, _ => false); } b.m = Matrix4x4.identity;
        foreach (float c in mid)
        {
            b.ArchWall("Brick", c, 5, H + 1.6f, 3.2f, 3.3f, Z + .5f, .5f); b.Box("White", c - 2.7f, c + 2.7f, H + 1.6f, H + 1.85f, Z - .1f, Z + .7f); b.Window(c, F + .9f, Z + .5f, 1.8f, 2.4f, true, "Cream", .2f); b.Box("Paver", c - 1.6f, c + 1.6f, 0, .06f, zc - .4f, Z + .5f);
            float x0 = c - open / 2, x1 = c + open / 2;
            // gallery round the court on square pillars
            Rim(x0 + 1.8f, x1 - 1.8f, -zc + 1.8f, zc - 1.8f, 1.8f, F - .15f, F, "GroundsConcrete"); Rim(x0 + 1.8f, x1 - 1.8f, -zc + 1.8f, zc - 1.8f, .1f, F, F + .9f, "White"); Rim(x0 + 1.5f, x1 - 1.5f, -zc + 1.5f, zc - 1.5f, 1.5f, 0, .1f, "Paver");
            b.Poly("Lawn", Vector3.up, V(x0 + 1.5f, .04f, -zc + 1.5f), V(x1 - 1.5f, .04f, -zc + 1.5f), V(x1 - 1.5f, .04f, zc - 1.5f), V(x0 + 1.5f, .04f, zc - 1.5f));
            void Pillar(float x, float z) => b.Box("White", x - .16f, x + .16f, 0, F - .15f, z - .16f, z + .16f); int nx = Mathf.RoundToInt((open - 3.6f) / 3.6f), nz = Mathf.RoundToInt((zc * 2 - 3.6f) / 3.6f);
            for (int i = 0; i <= nx; i++) { float x = Mathf.Lerp(x0 + 1.7f, x1 - 1.7f, (float)i / nx); Pillar(x, zc - 1.7f); Pillar(x, -zc + 1.7f); }
            for (int i = 1; i < nz; i++) { float z = Mathf.Lerp(-zc + 1.7f, zc - 1.7f, (float)i / nz); Pillar(x0 + 1.7f, z); Pillar(x1 - 1.7f, z); }
            // room doors with a small window beside each, on both floors
            foreach (float y in new[] { .1f, F }) for (int s = 0; s < 4; s++)
            {
                bool along = s < 2; float span = along ? zc * 2 : open, wall = along ? (s == 0 ? x0 : x1) : (s == 2 ? zc : -zc); int n = Mathf.FloorToInt(span / 3.6f); if (s == 2 && y < 1) continue;
                b.m = along ? Matrix4x4.TRS(V(wall, 0, 0), Quaternion.Euler(0, s == 0 ? 90 : -90, 0), Vector3.one) : Matrix4x4.TRS(V(c, 0, wall), Quaternion.Euler(0, s == 2 ? 180 : 0, 0), Vector3.one);
                for (int i = 0; i < n; i++) { float x = (i - (n - 1) / 2f) * 3.6f; b.Box("GroundsDoor", x - .95f, x - .05f, y, y + 2.1f, 0, .06f); b.Box("White", x + .3f, x + 1.4f, y + .95f, y + 2.05f, 0, .05f); b.Box("Glass", x + .38f, x + 1.32f, y + 1.03f, y + 1.97f, .05f, .06f); }
                b.m = Matrix4x4.identity;
            }
        }
        foreach (float x in new[] { -X + 3, X - 3 }) { b.Box("Brick", x - 1.6f, x + 1.6f, H, H + 2.3f, -Z + 1.6f, -Z + 5.4f); b.Box("White", x - 1.8f, x + 1.8f, H + 2.3f, H + 2.45f, -Z + 1.4f, -Z + 5.6f); }     // stair heads
        return b.Make(name, parent);
    }

    /// Low-cost house in its own walled plot. 0 cream with a verandah, 1 red brick with a sloping roof, 2 narrow house for a row.
    public static GameObject House(int kind, Transform parent)
    {
        var b = new MB(); bool row = kind == 2; float px = row ? 5 : 8.6f, back = -8, front = 8.2f; string wall = kind == 1 ? "BrickDark" : "GroundsPlaster";
        // plot: grass, path, low wall and an iron gate
        b.Poly("Lawn", Vector3.up, V(-px, .025f, back), V(px, .025f, back), V(px, .025f, front), V(-px, .025f, front)); b.Box("Paver", -.8f, .8f, 0, .05f, 3, front + .2f);
        float g = row ? 1.1f : 1.5f; void Low(float x0, float x1, float z0, float z1) { b.Box(wall, x0, x1, 0, 1.35f, z0, z1); b.Box("White", x0 - .03f, x1 + .03f, 1.35f, 1.43f, z0 - .03f, z1 + .03f); }
        Low(-px, -g, front - .12f, front + .1f); Low(g, px, front - .12f, front + .1f); Low(-px, px, back - .1f, back + .1f); Low(-px, -px + .2f, back + .1f, front - .12f); Low(px - .2f, px, back + .1f, front - .12f);
        foreach (int s in new[] { -1, 1 }) { b.Box("White", s * g - .2f, s * g + .2f, 0, 1.75f, front - .2f, front + .2f); for (int i = 0; i < 6; i++) { float x = s * (g - .1f), z = front - .25f - i * .19f; b.Box("BlackMetal", x - .015f, x + .015f, .12f, 1.4f, z - .015f, z + .015f); } b.Box("BlackMetal", s * (g - .1f) - .02f, s * (g - .1f) + .02f, .3f, .36f, front - 1.3f, front - .2f); b.Box("BlackMetal", s * (g - .1f) - .02f, s * (g - .1f) + .02f, 1.2f, 1.26f, front - 1.3f, front - .2f); }
        float X = kind == 0 ? 6 : kind == 1 ? 5.4f : 4.4f, z0 = back + 1, z1 = kind == 1 ? 2.6f : 2, H = 3.2f;
        b.Box(wall, -X, X, .3f, H, z0, z1); b.Box("GroundsConcrete", -X - .08f, X + .08f, 0, .3f, z0 - .08f, z1 + .08f);
        void Door(float x, float z) { b.Box("White", x - .58f, x + .58f, .3f, 2.55f, z, z + .05f); b.Box("DarkWood", x - .48f, x + .48f, .3f, 2.45f, z + .05f, z + .09f); }
        if (kind == 1)
        {
            // gable along the length, with the roof reaching over a small porch
            float eave = H, ridge = H + 1.75f, zm = (z0 + z1) / 2, zo = .5f;
            foreach (int s in new[] { -1, 1 }) { float xe = s * X; b.Poly(wall, Vector3.right * s, V(xe, eave, z0), V(xe, eave, z1), V(xe, ridge, zm)); float ze = s > 0 ? z1 + zo : z0 - zo, ye = eave - .18f; b.Poly("GroundsRedRoof", V(0, 2, s), V(-X - .4f, ye, ze), V(X + .4f, ye, ze), V(X + .4f, ridge + .1f, zm), V(-X - .4f, ridge + .1f, zm)); b.Poly("White", V(0, -2, -s), V(-X - .4f, ye - .1f, ze), V(X + .4f, ye - .1f, ze), V(X + .4f, ridge, zm), V(-X - .4f, ridge, zm)); b.Poly("White", Vector3.forward * s, V(-X - .4f, ye - .1f, ze), V(X + .4f, ye - .1f, ze), V(X + .4f, ye, ze), V(-X - .4f, ye, ze)); foreach (int e in new[] { -1, 1 }) b.Poly("White", Vector3.right * e, V(e * (X + .4f), ye - .1f, ze), V(e * (X + .4f), ye, ze), V(e * (X + .4f), ridge + .1f, zm), V(e * (X + .4f), ridge, zm)); }
            b.Box("GroundsRedRoof", -1.7f, 1.7f, 2.72f, 2.84f, z1, z1 + 1.9f); foreach (int s in new[] { -1, 1 }) b.Box("White", s * 1.5f - .1f, s * 1.5f + .1f, .1f, 2.72f, z1 + 1.6f, z1 + 1.8f); b.Box("GroundsConcrete", -1.8f, 1.8f, 0, .28f, z1, z1 + 1.95f); b.Box("Brick", -X + 1.2f, -X + 1.9f, H, ridge + .7f, zm - .35f, zm + .35f);
        }
        else
        {
            b.Box("White", -X - .3f, X + .3f, H, H + .2f, z0 - .3f, z1 + .3f); foreach (int s in new[] { -1, 1 }) b.Box(wall, s * X - .12f, s * X + .12f, H + .2f, H + .75f, z0, z1); b.Box(wall, -X, X, H + .2f, H + .75f, z0 - .12f, z0 + .12f); b.Box(wall, -X, X, H + .2f, H + .75f, z1 - .12f, z1 + .12f); b.Box("Roof", -X, X, H + .2f, H + .24f, z0, z1);
            b.Cyl("GroundsBooth", X - 1.4f, z0 + 1.5f, H + .55f, H + 1.6f, .55f, .55f, 12); b.Cyl("GroundsBooth", X - 1.4f, z0 + 1.5f, H + 1.6f, H + 1.75f, .55f, .18f, 12); b.Box("GroundsConcrete", X - 2, X - .8f, H + .2f, H + .55f, z0 + .9f, z0 + 2.1f);       // water tank
            if (row) { b.Box("White", -1.5f, 1.5f, 2.7f, 2.84f, z1, z1 + 1.2f); b.Box("GroundsConcrete", -1.2f, 1.2f, 0, .28f, z1, z1 + 1.2f); }
            else { b.Box("White", -X - .2f, X + .2f, 2.85f, 3.05f, z1, z1 + 2.5f); b.Box("GroundsConcrete", -X, X, 0, .28f, z1, z1 + 2.45f); for (int i = 0; i < 5; i++) { float x = -X + .3f + i * (X * 2 - .6f) / 4; b.Box("White", x - .13f, x + .13f, .28f, 2.85f, z1 + 2.05f, z1 + 2.31f); } b.Box(wall, -X, -X + 3.5f, H + .2f, H + 2.5f, z0, z0 + 2.7f); b.Box("White", -X - .2f, -X + 3.7f, H + 2.5f, H + 2.65f, z0 - .2f, z0 + 2.9f); }
        }
        Door(0, z1); foreach (float x in row ? new[] { -2.6f, 2.6f } : new[] { -3.6f, 3.6f }) b.Window(x, 1.15f, z1, 1.4f, 1.35f, false);
        b.m = CampusBuilder.Turn(180); foreach (float x in new[] { -X * .55f, X * .55f }) b.Window(x, 1.2f, -z0, 1.2f, 1.2f, false);
        if (!row) foreach (int s in new[] { -1, 1 }) { b.m = CampusBuilder.Turn(s * 90); b.Window(s * (kind == 0 ? 3.2f : 2.6f), 1.2f, X, 1.2f, 1.2f, false); }
        b.m = Matrix4x4.identity; return b.Make("Grounds house " + kind, parent);
    }
}
