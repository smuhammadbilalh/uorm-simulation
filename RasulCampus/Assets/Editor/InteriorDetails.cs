using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Soft shade, daylight on floors, rounded shapes and the small things lying about.
/// Shade and daylight are thin see-through sheets just above the surfaces, gathered into one mesh per room.
public static partial class InteriorBuilder
{
    /// Optional people: set this before Build and it is called once for every place where somebody may sit or stand.
    /// Arguments: parent, position of the floor under the person (parent space), yaw, seated, running number. Seats are 46 to 54 cm high.
    public static Action<Transform, Vector3, float, bool, int> PlacePerson;

    static MB shade = new(), extra = new(); static bool extraUsed; static Transform details, people; static int peopleCount;

    /// Ends a room: turns the collected shade and small things into meshes.
    static void Flush(Transform o, string room)
    {
        shade.Make("Int soft " + room, o, false); if (extraUsed) extra.Make("Int details " + room, details, false);
        shade = new MB(); extra = new MB(); extraUsed = false;
    }
    /// Small things drawn next stand here.
    static MB At(float x, float y, float z, float yaw = 0) { extraUsed = true; extra.m = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, yaw, 0), Vector3.one); return extra; }
    static void Somebody(float x, float y, float z, float yaw, bool seated) => PlacePerson?.Invoke(people, new Vector3(x, y, z), yaw, seated, peopleCount++);

    // ---------------------------------------------------------------- shade and daylight

    /// Shade that is darkest along the line a-b and fades out towards "dir".
    static void Edge(MB s, Vector3 a, Vector3 b, Vector3 dir, float wide, Vector3 n)
    { float len = (b - a).magnitude; s.Raw("IntEdge", new[] { a, b, b + dir * wide, a + dir * wide }, new[] { n, n, n, n }, new Vector2[] { new(.01f, 0), new(.01f, len), new(.99f, len), new(.99f, 0) }); }

    /// Shade at the foot of both faces of a wall piece.
    static void Foot(MB b, bool alongX, float a, float c, float at, float half, float top)
    {
        if (c - a < .05f) return; shade.m = b.m;
        foreach (int s in new[] { -1, 1 })
        {
            float f = at + s * (half + .019f); Vector3 n = alongX ? new(0, 0, s) : new(s, 0, 0), p = alongX ? new(a, 0, f) : new(f, 0, a), q = alongX ? new(c, 0, f) : new(f, 0, c);
            Edge(shade, p + Vector3.up * .012f, q + Vector3.up * .012f, n, .7f, Vector3.up); Edge(shade, p, q, Vector3.up, Mathf.Min(.5f, top), n);
        }
        shade.m = Matrix4x4.identity;
    }

    /// Shade where ceiling and walls meet, and in the four upright corners of a box-shaped room.
    static void Cove(float x0, float x1, float z0, float z1, float floor, float y, float wide = 1, bool corners = true)
    {
        const float g = .02f; x0 += g; x1 -= g; z0 += g; z1 -= g; float c = y - .008f; Vector3 A = new(x0, c, z0), B = new(x1, c, z0), C = new(x1, c, z1), D = new(x0, c, z1), U = Vector3.up, X = Vector3.right, Z = Vector3.forward;
        foreach (var (p, q, n) in new[] { (A, B, Z), (B, C, -X), (C, D, -Z), (D, A, X) })
        {
            Edge(shade, p, q, n, wide, -U); Edge(shade, p, q, -U, .7f, n); if (!corners) continue; var along = (q - p).normalized; var up = U * (y - floor - .02f);
            Edge(shade, p - up, p, along, .55f, n); Edge(shade, q - up, q, -along, .55f, n);
        }
    }

    /// Soft shadow lying on the floor under something, in the space given by m.
    static void Blob(Matrix4x4 m, float x0, float x1, float z0, float z1, float y = .010f)
    {
        float gx = .10f + (x1 - x0) * .10f, gz = .10f + (z1 - z0) * .10f; x0 -= gx; x1 += gx; z0 -= gz; z1 += gz; var U = Vector3.up; shade.m = m;
        shade.Raw("IntBlob", new Vector3[] { new(x0, y, z0), new(x1, y, z0), new(x1, y, z1), new(x0, y, z1) }, new[] { U, U, U, U }, new Vector2[] { new(.01f, .01f), new(.99f, .01f), new(.99f, .99f), new(.01f, .99f) }); shade.m = Matrix4x4.identity;
    }

    /// Daylight from a window, lying on the floor in front of it.
    static void Spill(MB b, bool alongX, float pos, float w, float y0, float y1, float at, int inward)
    {
        if (y0 > 1.45f) return; float near = .2f + y0 * .35f, far = .5f + y1 * 1.05f, slip = .45f; var U = Vector3.up; shade.m = b.m;
        Vector3 P(float along, float into) => alongX ? new(pos + along, .015f, at + inward * into) : new(at + inward * into, .015f, pos + along);
        shade.Raw("IntSpill", new[] { P(-w * .55f + slip * .3f, near), P(w * .55f + slip * .3f, near), P(w * .7f + slip, far), P(-w * .7f + slip, far) }, new[] { U, U, U, U }, new Vector2[] { new(.01f, .01f), new(.99f, .01f), new(.99f, .99f), new(.01f, .99f) }); shade.m = Matrix4x4.identity;
    }

    // ---------------------------------------------------------------- rounded shapes

    /// Box with round edges and closed corners. "puff" lets every face swell a little, for upholstery.
    static void Round(MB b, string mat, float x0, float x1, float y0, float y1, float z0, float z1, float r = .04f, float puff = 0)
    {
        Vector3 lo = new(x0, y0, z0), hi = new(x1, y1, z1), mid = (lo + hi) / 2, half = (hi - lo) / 2; r = Mathf.Min(r, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * .96f); var core = half - Vector3.one * r;
        float[] Cuts(float h) => puff > 0 ? new[] { -h, -h + r, 0, h - r, h } : new[] { -h, -h + r, h - r, h };
        for (int a = 0; a < 3; a++) for (int s = -1; s <= 1; s += 2)
        {
            int p = (a + 1) % 3, q = (a + 2) % 3; float[] gp = Cuts(half[p]), gq = Cuts(half[q]); int k = gp.Length; var at = new Vector3[k, k]; var nn = new Vector3[k, k]; var uv = new Vector2[k, k];
            for (int i = 0; i < k; i++) for (int j = 0; j < k; j++)
            {
                var v = Vector3.zero; v[a] = s * half[a]; v[p] = gp[i]; v[q] = gq[j]; var c = new Vector3(Mathf.Clamp(v.x, -core.x, core.x), Mathf.Clamp(v.y, -core.y, core.y), Mathf.Clamp(v.z, -core.z, core.z)); var n = ((v - c) * (1 / r)).normalized; var e = c + n * r;
                if (puff > 0 && i > 0 && j > 0 && i < 4 && j < 4) { if (i == 2 && j == 2) e[a] += s * puff; else { if (i != 2) n[p] += (i - 2) * .30f; if (j != 2) n[q] += (j - 2) * .30f; n = n.normalized; } }
                e += mid; at[i, j] = e; nn[i, j] = n; uv[i, j] = a == 1 ? new Vector2(e.x, e.z) : a == 0 ? new Vector2(e.z, e.y) : new Vector2(e.x, e.y);
            }
            for (int i = 0; i < k - 1; i++) for (int j = 0; j < k - 1; j++)
                b.Raw(mat, new[] { at[i, j], at[i + 1, j], at[i + 1, j + 1], at[i, j + 1] }, new[] { nn[i, j], nn[i + 1, j], nn[i + 1, j + 1], nn[i, j + 1] }, new[] { uv[i, j], uv[i + 1, j], uv[i + 1, j + 1], uv[i, j + 1] });
        }
    }
    static void Cushion(MB b, string mat, float x0, float x1, float y0, float y1, float z0, float z1, float r = .04f) => Round(b, mat, x0, x1, y0, y1, z0, z1, r, .012f);

    /// Sewn edge running round a cushion: a level loop for a seat, or an upright one (facing Z) for a back.
    static void Piping(MB b, string mat, float x0, float x1, float u0, float u1, float at, float r, bool upright)
    {
        Vector3 V(float x, float u) => upright ? new(x, u, at) : new(x, at, u); float c = r * .7f; const float t = .009f;
        var p = new[] { V(x0 + c, u0), V(x1 - c, u0), V(x1, u0 + c), V(x1, u1 - c), V(x1 - c, u1), V(x0 + c, u1), V(x0, u1 - c), V(x0, u0 + c) }; for (int i = 0; i < 8; i++) Beam(b, mat, p[i], p[(i + 1) % 8], t, t);
    }

    /// Hanging cloth with real folds, facing n (+1 or -1) along Z.
    static void Curtain(MB b, float x0, float x1, float y0, float y1, float z, int n, int folds)
    {
        int k = folds * 8; Vector3 P(int i, bool top) { float t = i / (float)k, a = t * folds * Mathf.PI * 2, s = top ? .6f : 1; return new(x0 + (x1 - x0) * t + .012f * Mathf.Sin(a * .37f + 1), top ? y1 : y0, z + n * s * (.042f * Mathf.Sin(a) + .014f * Mathf.Sin(a * .5f + 2))); }
        Vector3 N(int i, bool top) { var d = P(i + 1, top) - P(i - 1, top); var v = new Vector3(-d.z, 0, d.x).normalized; return v.z * n < 0 ? -v : v; }
        for (int i = 0; i < k; i++) { float u = i * .02f, w = u + .02f; b.Raw("IntCurtain", new[] { P(i, false), P(i + 1, false), P(i + 1, true), P(i, true) }, new[] { N(i, false), N(i + 1, false), N(i + 1, true), N(i, true) }, new Vector2[] { new(u, y0), new(w, y0), new(w, y1), new(u, y1) }); }
    }

    // ---------------------------------------------------------------- pictures from a sheet of cells

    /// Upright or lying rectangle showing one cell of a picture sheet. "up" is the top edge's direction as the viewer sees it.
    static void Decal(MB b, string mat, Vector3 centre, Vector3 n, Vector3 up, float w, float h, int cell, int cols, int rows)
    {
        var right = Vector3.Cross(up, -n) * (w / 2); up *= h / 2; float u = cell % cols / (float)cols, v = cell / cols % rows / (float)rows, du = 1f / cols, dv = 1f / rows; const float e = .002f;
        b.Raw(mat, new[] { centre - right - up, centre + right - up, centre + right + up, centre - right + up }, new[] { n, n, n, n }, new Vector2[] { new(u + e, v + e), new(u + du - e, v + e), new(u + du - e, v + dv - e), new(u + e, v + dv - e) });
    }

    /// Sheets pinned to a notice board: centre of the board, its normal, size.
    static void Notices(MB b, Vector3 c, Vector3 n, float w, float h, int seed)
    {
        var right = Vector3.Cross(Vector3.up, -n); int cols = Mathf.Max(1, (int)(w / .30f)), rows = Mathf.Max(1, (int)(h / .38f));
        for (int i = 0; i < cols; i++) for (int j = 0; j < rows; j++)
        {
            int k = seed * 31 + i * 7 + j * 13; if (Hash(k, 1) > .84f) continue; float tilt = (Hash(k, 2) - .5f) * .12f; bool wide = Hash(k, 3) > .75f; var up = (Vector3.up + right * tilt).normalized;
            var p = c + right * ((i + .5f) * w / cols - w / 2 + (Hash(k, 4) - .5f) * .05f) + Vector3.up * ((j + .5f) * h / rows - h / 2 + (Hash(k, 5) - .5f) * .05f) + n * (.004f + .001f * (k % 4));
            Decal(b, "IntPaper", p, n, up, wide ? .28f : .20f, wide ? .20f : .28f, (int)(Hash(k, 6) * 15.9f), 4, 4);
        }
    }

    // ---------------------------------------------------------------- small things, drawn at the origin, standing on y = 0

    static readonly string[] Covers = { "IntBagNavy", "IntBagRed", "IntBagGreen", "IntSignSky" };

    static void Papers(MB b, int seed, int count = 3)
    {
        for (int i = 0; i < count; i++) { float a = Hash(seed, i) * 1.2f - .6f; Decal(b, "IntPaper", new((Hash(seed, i + 9) - .5f) * .25f, .002f + i * .0015f, (Hash(seed, i + 19) - .5f) * .16f), Vector3.up, new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)), .21f, .297f, (int)(Hash(seed, i + 29) * 15.9f), 4, 4); }
    }
    static void Pile(MB b, int seed, int count = 4)
    {
        var keep = b.m; float y = 0;
        for (int i = 0; i < count; i++)
        {
            float t = .018f + .025f * Hash(seed, i), w = .15f + .05f * Hash(seed, i + 5), d = .21f + .05f * Hash(seed, i + 7); b.m = keep * Matrix4x4.TRS(new Vector3(0, y, 0), Quaternion.Euler(0, (Hash(seed, i + 11) - .5f) * 40, 0), Vector3.one); string c = Covers[(int)(Hash(seed, i + 13) * 3.99f)];
            b.Box("SignWhite", -w / 2 + .004f, w / 2 - .004f, .003f, t - .003f, -d / 2 + .004f, d / 2 - .004f); b.Box(c, -w / 2, w / 2, 0, .003f, -d / 2, d / 2); b.Box(c, -w / 2, w / 2, t - .003f, t, -d / 2, d / 2); b.Box(c, -w / 2, -w / 2 + .004f, 0, t, -d / 2, d / 2); y += t;
        }
        b.m = keep;
    }

    /// School bag standing upright, pocket towards +Z.
    static void Bag(MB b, int colour)
    {
        string c = Covers[colour % 3]; Round(b, c, -.15f, .15f, 0, .42f, -.08f, .08f, .06f, .012f); Round(b, c, -.115f, .115f, .03f, .22f, .06f, .125f, .03f, .006f); Beam(b, "IntPlastic", new(-.10f, .205f, .122f), new(.10f, .205f, .122f), .008f, .008f);
        foreach (int s in new[] { -1, 1 }) { Beam(b, "IntPlastic", new(s * .09f, .37f, -.075f), new(s * .10f, .22f, -.13f), .035f, .012f); Beam(b, "IntPlastic", new(s * .10f, .22f, -.13f), new(s * .09f, .05f, -.08f), .035f, .012f); Beam(b, "IntPlastic", new(s * .04f, .42f, -.04f), new(0, .455f, -.04f), .014f, .014f); }
    }
    static void Bottle(MB b, string mat = "IntGlassBlue") { b.Cyl(mat, 0, 0, 0, .17f, .032f, .032f, 10); b.Cyl(mat, 0, 0, .17f, .20f, .032f, .014f, 10); b.Cyl("SignWhite", 0, 0, .20f, .225f, .016f, .016f, 8); b.Disc("SignWhite", .016f, .225f, 8); }
    static void Bin(MB b) { b.Cyl("IntPlastic", 0, 0, 0, .34f, .11f, .15f, 16); b.Cyl("IntPlastic", 0, 0, .34f, .355f, .158f, .158f, 16); b.Disc("IntBlack", .145f, .30f, 16); }
    /// Fire extinguisher hanging on the wall behind it (-Z).
    static void Extinguisher(MB b)
    {
        b.Cyl("IntSafety", 0, .09f, .80f, 1.20f, .075f, .075f, 14); b.Cyl("IntSafety", 0, .09f, 1.20f, 1.26f, .075f, .025f, 14); b.Cyl("IntPlastic", 0, .09f, .77f, .80f, .07f, .078f, 14); b.Box("IntPlastic", -.02f, .02f, 1.26f, 1.31f, .07f, .16f); b.Box("Steel", -.05f, .05f, .98f, 1.0f, 0, .17f);
        Beam(b, "IntPlastic", new(.02f, 1.28f, .10f), new(.10f, 1.18f, .12f), .016f, .016f); Beam(b, "IntPlastic", new(.10f, 1.18f, .12f), new(.09f, .90f, .12f), .016f, .016f); b.Box("SignWhite", -.05f, .05f, 1.02f, 1.12f, .160f, .167f);
    }
    /// Plate with switches on a wall face; centre and normal.
    static void Switches(MB b, Vector3 c, Vector3 n, int count = 3)
    {
        var keep = b.m; b.m = keep * Matrix4x4.TRS(c, Quaternion.Euler(0, Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg, 0), Vector3.one); float w = .035f + count * .028f; b.Box("SignWhite", -w, w, -.045f, .045f, 0, .010f);
        for (int i = 0; i < count; i++) { float x = (i - (count - 1) / 2f) * .052f; b.Box("SignGrey", x - .020f, x + .020f, -.030f, .030f, .010f, .0108f); b.Box("SignWhite", x - .017f, x + .017f, -.027f, .027f, .0108f, i % 2 == 0 ? .016f : .013f); }
        b.m = keep;
    }

    /// Wall clock. The two hands are separate objects, turned by Doorway to the time of day.
    static void Clock(float x, float y, float z, float yaw)
    {
        var b = At(x, y, z, yaw); var flat = b.m; b.m = flat * Matrix4x4.Rotate(Quaternion.Euler(90, 0, 0)); b.Cyl("IntPlastic", 0, 0, 0, .045f, .17f, .165f, 28); b.Disc("SignWhite", .168f, .034f, 28); b.Disc("IntPlastic", .010f, .046f, 10); b.m = flat;
        for (int i = 0; i < 12; i++) { b.m = flat * Matrix4x4.Rotate(Quaternion.Euler(0, 0, i * 30)); float w = i % 3 == 0 ? .005f : .0025f; b.Box("IntPlastic", -w, w, .118f, .140f, .034f, .037f); }
        Set(details, Piece("clock hour hand", h => h.Box("IntPlastic", -.006f, .006f, -.015f, .080f, .038f, .040f)), x, y, z, yaw); Set(details, Piece("clock minute hand", h => h.Box("IntPlastic", -.004f, .004f, -.02f, .122f, .042f, .044f)), x, y, z, yaw);
    }

    static void FanAt(Transform o, float x, float y, float z, float yaw = 0) { Set(o, FanRod, x, y, z); Set(o, FanBlades, x, y, z, yaw); }
}
