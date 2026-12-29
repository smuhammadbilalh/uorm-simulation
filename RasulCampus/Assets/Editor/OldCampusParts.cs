using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Buildings of the old campus, and the wall, veranda and block-letter parts they share.
public static partial class OldCampusBuilder
{
    static Matrix4x4 At(float x, float y, float z, float yaw = 0) => Matrix4x4.TRS(new(x, y, z), Quaternion.Euler(0, yaw, 0), Vector3.one);

    /// Empty object for one site. Half sizes above zero reserve its footprint, so no tree grows inside.
    static Transform Site(string name, Vector3 pos, float yaw, float hx, float hz)
    {
        var o = new GameObject(name).transform; o.SetParent(root, false); o.localPosition = pos; o.localRotation = Quaternion.Euler(0, yaw, 0);
        if (hx > 0) Reserve(o, 0, 0, hx, hz);
        return o;
    }
    static void Reserve(Transform o, float x, float z, float hx, float hz)
    {
        var m = o.localToWorldMatrix * Matrix4x4.Translate(new(x, 0, z)); solids.Add((m.inverse, hx, hz));
        float r = Mathf.Min(hx, hz); int nx = Mathf.CeilToInt(hx / r), nz = Mathf.CeilToInt(hz / r);     // cover the rectangle with circles
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
        {
            var p = m.MultiplyPoint3x4(new(nx == 1 ? 0 : Mathf.Lerp(r - hx, hx - r, i / (nx - 1f)), 0, nz == 1 ? 0 : Mathf.Lerp(r - hz, hz - r, j / (nz - 1f))));
            CampusBuilder.keepOut.Add(new(p.x, p.z, r * 1.42f + 4));
        }
    }

    // ---------------------------------------------------------------- parts

    /// Plain mass with stained plinth, stepped brick cornice, parapet and flat roof.
    static void Mass(MB b, Matrix4x4 at, float L, float D, float H, string wall, string trim = "OldTrim")
    {
        b.m = at; float x = L / 2, z = D / 2, P = H + .75f;
        b.Box(wall, -x, x, .45f, P, -z, -z + .3f); b.Box(wall, -x, x, .45f, P, z - .3f, z); b.Box(wall, -x, -x + .3f, .45f, P, -z + .3f, z - .3f); b.Box(wall, x - .3f, x, .45f, P, -z + .3f, z - .3f);
        b.Box("OldLime", -x - .07f, x + .07f, 0, .45f, -z - .07f, z + .07f); b.Box(trim, -x - .1f, x + .1f, H - .4f, H - .2f, -z - .1f, z + .1f); b.Box(trim, -x - .2f, x + .2f, H - .2f, H, -z - .2f, z + .2f);
        b.Box("OldRoof", -x + .3f, x - .3f, H, H + .06f, -z + .3f, z - .3f);
        foreach (int s in new[] { -1, 1 })
        {
            float ez = s * (z - .15f), ex = s * (x - .15f);
            b.Box(trim, -x - .06f, x + .06f, P, P + .12f, ez - .22f, ez + .22f); b.Box(trim, ex - .22f, ex + .22f, P, P + .12f, -z + .37f, z - .37f);
        }
    }

    static void Door(MB b, float x, float z, float w = 1.25f, float h = 2.5f, float y = .3f)
    {
        b.Box("OldTrim", x - w / 2 - .12f, x + w / 2 + .12f, y, y + h + .12f, z, z + .05f); b.Box("DarkWood", x - w / 2, x + w / 2, y, y + h, z, z + .09f);
        foreach (int s in new[] { -1, 1 }) foreach (float k in new[] { .08f, .54f }) b.Box("DarkFrame", x + s * w / 4 - w * .17f, x + s * w / 4 + w * .17f, y + h * k, y + h * (k + .38f), z, z + .11f);
    }

    /// Wall plane at z = 0 with brick piers and tall arched windows.
    static void Windows(MB b, Matrix4x4 at, float L, string trim = "OldTrim")
    {
        b.m = at; int n = Mathf.Max(1, Mathf.RoundToInt(L / 3.6f)); float w = L / n;
        for (int i = 0; i < n; i++) { float x = -L / 2 + w * (i + .5f); b.Window(x, 1.35f, 0, 1.2f, 2.4f, true, trim, .12f); if (i > 0) b.Box(trim, x - w / 2 - .22f, x - w / 2 + .22f, .45f, 4.6f, 0, .13f); }
    }

    /// Arched veranda standing in front of the wall plane at z = 0, with doors and windows behind.
    static void Arcade(MB b, Matrix4x4 at, float L, float H, string wall, float d = 2.6f)
    {
        if (L < 1.5f) return;
        b.m = at; int n = Mathf.Max(1, Mathf.RoundToInt(L / 3.3f)); float w = L / n, x0 = -L / 2, x1 = L / 2;
        b.Box("OldLime", x0, x1, 0, .3f, 0, d + .15f); b.Box("OldLime", x0, x1, 0, .15f, d + .15f, d + .55f);
        for (int i = 0; i < n; i++)
        {
            float x = x0 + w * (i + .5f); b.ArchWall(wall, x, w, 3.8f, w - .85f, 3.3f, d, .42f);
            b.Box("OldLime", x - w / 2, x - w / 2 + .48f, .3f, .75f, d - .47f, d + .05f); b.Box("OldLime", x + w / 2 - .48f, x + w / 2, .3f, .75f, d - .47f, d + .05f);
            if (i % 3 == 1 || n == 1) Door(b, x, 0); else b.Window(x, 1.25f, 0, 1.15f, 1.9f, false, "OldTrim", .1f);
            if (H > 5.1f) b.Box("DarkFrame", x - .4f, x + .4f, H - .82f, H - .47f, 0, .04f);            // ventilator above the veranda roof
        }
        b.Box("OldTrim", x0 - .05f, x1 + .05f, 3.8f, 3.98f, d - .5f, d + .14f);
        Vector3 a = new(x0, 4.4f, 0), c = new(x1, 4.4f, 0), e = new(x1, 4, d + .2f), f = new(x0, 4, d + .2f), under = Vector3.down * .1f;
        b.Poly("OldTile", Vector3.up, a, c, e, f); b.Poly("OldLime", Vector3.down, a + under, c + under, e + under, f + under); b.Poly("OldTrim", Vector3.forward, f, e, e + under, f + under);
        foreach (float g in new[] { x0, x1 }) foreach (var h in new[] { Vector3.left, Vector3.right }) b.Poly(wall, h, new Vector3(g, 3.8f, 0), new Vector3(g, 4.4f, 0), new Vector3(g, 4, d), new Vector3(g, 3.8f, d));
    }

    // ---------------------------------------------------------------- buildings

    /// Single-storey building around one or more courtyards. Its front (local +Z) has an arched way into every court.
    static Transform Complex(string name, Vector3 pos, float yaw, float width, float depth, float wing, int courts, float H, string wall)
    {
        var o = Site(name, pos, yaw, width / 2 + 1, depth / 2 + 3); var b = new MB(); const float pw = 4.4f;
        float cw = (width - (courts + 1) * wing) / courts, X = width / 2, Z = depth / 2, start = -X, inner = depth - 2 * wing;
        void Front(float to) { float len = to - start, mid = (start + to) / 2; Mass(b, At(mid, 0, Z - wing / 2), len, wing, H, wall); Arcade(b, At(mid, 0, Z), len, H, wall); }
        for (int i = 0; i < courts; i++)
        {
            float c = -X + wing + cw / 2 + i * (cw + wing), half = (cw - pw) / 2; Front(c - pw / 2); start = c + pw / 2;
            b.m = At(c, 0, 0); b.ArchWall(wall, 0, pw, H + 1, 3, 4, Z + .3f, wing + .6f); b.Box("OldTrim", -pw / 2 - .2f, pw / 2 + .2f, H + 1, H + 1.25f, Z - wing - .5f, Z + .5f); b.Pediment(wall, 0, pw / 2 + .2f, H + 1.25f, 1.25f, Z - 1.2f, Z + .4f);
            b.Box("OldPath", -1.45f, 1.45f, 0, .06f, -Z + wing + 3.2f, Z + 5);
            b.Poly("OldLawn", Vector3.up, new(-cw / 2, .03f, -Z + wing), new(cw / 2, .03f, -Z + wing), new(cw / 2, .03f, Z - wing), new(-cw / 2, .03f, Z - wing));
            Arcade(b, At(c, 0, -Z + wing), cw, H, wall);
            foreach (int s in new[] { -1, 1 })
            {
                Arcade(b, At(c + s * (pw + half) / 2, 0, Z - wing, 180), half, H, wall); Arcade(b, At(c + s * cw / 2, 0, 0, -s * 90), inner - 6.4f, H, wall);
                courtTrees.Add(o.TransformPoint(new(c + s * cw * .17f, 0, s * inner * .16f)));
            }
        }
        Front(X);
        Mass(b, At(0, 0, -Z + wing / 2), width, wing, H, wall); Windows(b, At(0, 0, -Z, 180), width);
        for (int i = 0; i <= courts; i++) Mass(b, At(-X + wing / 2 + i * (cw + wing), 0, 0, 90), inner, wing, H, wall);
        foreach (int s in new[] { -1, 1 }) Windows(b, At(s * X, 0, 0, s * 90), depth);
        b.Make(name, o); return o;
    }

    /// The big C-shaped complex: a strip of small courts facing the lawn and two long wings running east from it.
    static void LargeComplex()
    {
        var o = Complex("Old large courtyard building", W(897, 381), South + 90, 104, 34, 7, 3, 5.6f, "Brick"); var b = new MB(); const float L = 50, D = 14, H = 5.6f; float z = -17 - L / 2;
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * (52 - D / 2); Mass(b, At(x, 0, z, 90), L, D, H, "Brick"); Windows(b, At(x + s * D / 2, 0, z, s * 90), L); Arcade(b, At(x - s * D / 2, 0, z, -s * 90), L - .6f, H, "Brick"); Windows(b, At(x, 0, z - L / 2, 180), D);
            Reserve(o, x, z, D / 2 + 3, L / 2 + 1);
        }
        b.m = At(0, 0, z); b.Poly("OldLawn", Vector3.up, new(-38, .03f, -L / 2), new(38, .03f, -L / 2), new(38, .03f, L / 2), new(-38, .03f, L / 2)); b.Box("OldPath", -1.5f, 1.5f, 0, .065f, -L / 2, L / 2); b.Box("OldPath", -34, 34, 0, .055f, -1.5f, 1.5f);
        foreach (int s in new[] { -1, 1 }) foreach (float k in new[] { -13f, 13 }) foreach (float x in new[] { 11f, 26 }) courtTrees.Add(o.TransformPoint(new(s * x, 0, z + k)));
        b.Make("Old large building wings", o);
    }

    static void ThreeStorey(Vector3 pos)
    {
        var o = Site("Three-storey old block (name to confirm)", pos, South, 22, 14); var b = new MB(); const float X = 21, Z = 13, H = 11.4f, T = H + .35f;
        b.Box("OldPink", -X, X, .5f, H, -Z, Z); b.Box("OldLime", -X - .1f, X + .1f, 0, .5f, -Z - .1f, Z + .1f); b.Box("OldWhite", -X - .5f, X + .5f, H, T, -Z - .5f, Z + .5f); b.Box("Roof", -X, X, T, T + .05f, -Z, Z);
        foreach (int s in new[] { -1, 1 })
        {
            b.Box("OldWhite", -X, X, T, T + .9f, s * Z - .15f, s * Z + .15f); b.Box("OldWhite", s * X - .15f, s * X + .15f, T, T + .9f, -Z + .15f, Z - .15f);
            b.Box("OldPink", s * 13 - 4, s * 13 + 4, T, T + 2.65f, -6, 4); b.Box("OldWhite", s * 13 - 4.3f, s * 13 + 4.3f, T + 2.65f, T + 2.9f, -6.3f, 4.3f);
        }
        for (int side = 0; side < 4; side++)
        {
            b.m = At(0, 0, 0, side * 90); bool wide = side % 2 == 0; float half = wide ? X : Z, plane = wide ? Z : X; int n = wide ? 11 : 7; float w = half * 2 / n;
            for (int i = 0; i <= n; i++) { float x = Mathf.Clamp(-half + i * w, -half + .3f, half - .3f); b.Box("OldWhite", x - .3f, x + .3f, .5f, H, plane, plane + .28f); }
            for (int i = 0; i < n; i++) for (int f = 0; f < 3; f++) if (!(side == 0 && i == n / 2 && f == 0)) b.Window(-half + w * (i + .5f), 1.3f + f * 3.65f, plane, 1.5f, 1.8f, false, "OldWhite", .1f);
        }
        b.m = Matrix4x4.identity; b.Box("OldWhite", -3.4f, 3.4f, 3.7f, 4.1f, Z, Z + 3.4f); b.Box("OldLime", -3.6f, 3.6f, 0, .2f, Z, Z + 3.6f); Door(b, 0, Z, 2.2f, 2.8f, .2f);
        foreach (int s in new[] { -1, 1 }) b.Cyl("OldWhite", s * 2.9f, Z + 3, 0, 3.7f, .24f, .22f, 12);
        b.Cyl("OldWhite", 0, 6, T, T + 1, 2.1f, 2.1f, 18);                                                          // small white dome on a drum
        for (int i = 0; i < 6; i++) { float p = i * 15 * Mathf.Deg2Rad, q = (i + 1) * 15 * Mathf.Deg2Rad; b.Cyl("OldWhite", 0, 6, T + 1 + 2 * Mathf.Sin(p), T + 1 + 2 * Mathf.Sin(q), 2 * Mathf.Cos(p), 2 * Mathf.Cos(q) + .002f, 18); }
        b.Make("Old three storey", o);
    }

    static void CreamBlocks()
    {
        const float H = 7.4f;
        void Block(MB b, float cx, float cz, float yaw, float L, float D)
        {
            b.m = At(cx, 0, cz, yaw); float x = L / 2, z = D / 2; b.Box("Cream", -x, x, .6f, H, -z, z); b.Box("OldLime", -x - .06f, x + .06f, 0, .6f, -z - .06f, z + .06f); b.Box("OldTrim", -x - .04f, x + .04f, 3.6f, 3.8f, -z - .04f, z + .04f);
            b.Box("OldWhite", -x - .5f, x + .5f, H, H + .22f, -z - .5f, z + .5f); b.Box("Cream", -x, x, H + .22f, H + .9f, -z, z); b.Box("Roof", -x + .2f, x - .2f, H + .9f, H + .93f, -z + .2f, z - .2f);
            for (int s = 0; s < 2; s++)
            {
                b.m = At(cx, 0, cz, yaw + s * 180); int n = Mathf.Max(1, Mathf.RoundToInt(L / 3.4f)); float w = L / n;
                for (int i = 0; i < n; i++) for (int f = 0; f < 2; f++)
                {
                    float c = -x + w * (i + .5f); if (f == 0 && i == n / 2) Door(b, c, z + .06f, 1.5f, 2.6f, .15f); else b.Window(c, 1.3f + f * 3.5f, z, 1.5f, 1.5f, false, "OldWhite", .09f);
                    b.Box("OldWhite", c - 1, c + 1, 2.98f + f * 3.5f, 3.08f + f * 3.5f, z, z + .5f);      // sun shade
                }
            }
        }
        var o = Site("Old cream block 1", W(980, 550), South, 20, 38); var a = new MB(); Block(a, 12.6f, 0, 90, 73, 12); foreach (float k in new[] { -31f, -4, 31 }) Block(a, -5.4f, k, 0, 24, 11); a.Make("Old cream block one", o);
        o = Site("Old cream block 2", W(1042, 547), South, 16, 29); a = new MB(); Block(a, 9, 0, 90, 56, 11); foreach (int k in new[] { -1, 1 }) Block(a, -5.5f, k * 22.5f, 0, 18, 11); a.Make("Old cream block two", o);
    }

    /// Red-painted hall: tall gable with a half-round window, low arcaded verandas and front wings.
    static void Hall(Vector3 pos)
    {
        var o = Site("Abdur Rehman Multipurpose Hall", pos, South, 32, 26); var b = new MB(); const string wall = "OldRed"; const float X = 13, F = 22, B = -24, E = 8.6f, Rise = 5.4f;
        b.Box(wall, -X, X, .45f, E, B, F); b.Box("OldLime", -X - .08f, X + .08f, 0, .45f, B - .08f, F + .08f); b.Pediment(wall, 0, X, E, Rise, B, F);
        float slope = Mathf.Atan2(Rise, X) * Mathf.Rad2Deg, len = Mathf.Sqrt(X * X + Rise * Rise) / 2;
        foreach (int s in new[] { -1, 1 })
        {
            float r0 = -len - (s < 0 ? .7f : 0), r1 = len + (s > 0 ? .7f : 0);
            b.m = Matrix4x4.TRS(new(s * X / 2, E + Rise / 2, 0), Quaternion.Euler(0, 0, -s * slope), Vector3.one); b.Box("OldTile", r0, r1, .04f, .2f, B - .5f, F + .35f);
            foreach (float z in new[] { B - .3f, F + .3f }) b.Box("OldTrim", r0, r1, -.45f, .24f, z - .28f, z + .28f);
            b.m = Matrix4x4.identity; b.Box("OldTrim", s > 0 ? X : -X - .25f, s > 0 ? X + .25f : -X, E - .4f, E - .05f, B, F);
            // long sides: veranda below, gallery windows above
            Arcade(b, At(s * X, 0, -8, s * 90), 32, 5, wall); b.m = At(s * X, 0, 0, s * 90); for (int i = 0; i < 12; i++) b.Window(-20 + i * 3.6f, 5.6f, 0, 1.3f, 1.8f, false, "OldTrim", .1f);
            // low front wings
            Mass(b, At(s * 22, 0, 13), 18, 10, 4.9f, wall); Arcade(b, At(s * 22, 0, 18), 18, 4.9f, wall); Windows(b, At(s * 22, 0, 8, 180), 18); Windows(b, At(s * 31, 0, 13, s * 90), 10);
            Arcade(b, At(s * 8.2f, 0, F), 9.6f, 5, wall); b.m = Matrix4x4.identity;
            foreach (float x in new[] { 6.5f, 10.4f }) b.Window(s * x, 5.4f, F, 1.3f, 2, false, "OldTrim", .1f);
            b.Box(wall, s * 3.2f - .2f, s * 3.2f + .2f, 0, 5.6f, F, F + 2.8f);                                         // porch cheeks
        }
        b.Box("OldTrim", -X, X, 8.2f, 8.5f, F, F + .16f); b.Window(0, 9.3f, F, 3.8f, 2.05f, true, "OldWhite", .22f); b.Window(0, 5.95f, F, 1.6f, 1.9f, false, "OldTrim", .1f);
        // central porch; the door itself is closed, its position is HallDoor
        b.ArchWall(wall, 0, 6.8f, 5.6f, 3.8f, 4.5f, F + 3.4f, .6f); b.Box("OldTrim", -3.7f, 3.7f, 5.6f, 5.8f, F, F + 3.65f); b.Box("OldLime", -3, 3, 0, .3f, F, F + 3.6f); b.Box("OldLime", -3.2f, 3.2f, 0, .15f, F + 3.6f, F + 4);
        Door(b, 0, F, 3, 3.4f); foreach (int s in new[] { -1, 1 }) b.Box("Steel", s * .16f - .03f, s * .16f + .03f, 1.2f, 1.75f, F + .1f, F + .17f);
        b.Box("OldWhite", -2.9f, 2.9f, 4.68f, 5.46f, F + 3.4f, F + 3.46f);
        void Line(string t, float y, float size) => Text(b, At(Pitch(size) * t.Length / 2 - size * .1f, y, F + 3.45f), t, "OldInk", "OldInk", size, .03f, .16f);
        Line("ABDUR REHMAN", 5.1f, .28f); Line("MULTIPURPOSE HALL", 4.76f, .24f);
        b.m = At(0, 0, 0, 180); b.Window(0, 9.3f, -B, 3.8f, 2.05f, true, "OldWhite", .22f); Door(b, 0, -B, 1.8f, 2.6f);
        foreach (float x in new[] { -9f, -5.4f, 5.4f, 9 }) { b.Window(x, 5.4f, -B, 1.3f, 2, false, "OldTrim", .1f); b.Window(x, 1.3f, -B, 1.3f, 2.2f, false, "OldTrim", .1f); }
        // forecourt: pebble bed with a red tiled edge, flagpole
        b.m = Matrix4x4.identity; b.Box("OldPath", -20, 20, 0, .06f, F + 4, F + 12); b.Box("OldRedTile", -8, 8, 0, .55f, F + 14, F + 22); b.Box("OldPebble", -7.5f, 7.5f, .55f, .62f, F + 14.5f, F + 21.5f);
        b.Cyl("OldWhite", 11, F + 18, 0, 11, .07f, .05f, 10); b.Cyl("OldLime", 11, F + 18, 0, .4f, .6f, .5f, 12);
        b.Make("Old multipurpose hall", o); Reserve(o, 0, F + 13, 14, 10);
        foreach (int s in new[] { -1, 1 }) { CampusBuilder.Put(CampusBuilder.Plant("Cone"), new(s * 9.5f, 0, F + 13), 0, o, 2.8f); CampusBuilder.Put(CampusBuilder.Plant("Palm"), new(s * 14, 0, F + 7), 40, o, .7f); }
        HallDoor = o.TransformPoint(new(0, .3f, F)); HallOut = o.forward;
        CampusBuilder.Info(o, "Abdur Rehman Multipurpose Hall", "A red-brick hall with a tall gabled roof and arched verandas. The front door is under the central porch.", o.TransformPoint(new(0, 0, F + 11)), 17);
    }

    // ---------------------------------------------------------------- block letters

    /// Strokes on a grid 4 wide and 6 high; "|" starts a new stroke.
    static readonly Dictionary<char, string> strokes = new()
    {
        ['A'] = "00 26 40|12 32", ['B'] = "00 06 36 45 44 33 03|33 42 41 30 00", ['C'] = "45 36 16 05 01 10 30 41", ['D'] = "00 06 26 45 41 20 00", ['E'] = "40 00 06 46|03 33", ['G'] = "45 36 16 05 01 10 30 41 43 23",
        ['H'] = "00 06|40 46|03 43", ['I'] = "20 26", ['L'] = "06 00 40", ['M'] = "00 06 23 46 40", ['N'] = "00 06 40 46", ['O'] = "10 01 05 16 36 45 41 30 10", ['P'] = "00 06 36 45 44 33 03", ['R'] = "00 06 36 45 44 33 03|23 40",
        ['S'] = "45 36 16 05 04 13 33 42 41 30 10 01", ['T'] = "06 46|26 20", ['U'] = "06 01 10 30 41 46", ['Y'] = "06 23 46|23 20", ['0'] = "10 01 05 16 36 45 41 30 10", ['1'] = "15 26 20", ['2'] = "05 16 36 45 44 00 40", ['9'] = "10 30 41 45 36 16 05 04 13 43", ['-'] = "13 33"
    };
    static float Pitch(float size) => size * .98f;

    /// Raised letters on the local XY plane facing +Z. They read towards -X, which is left to right for someone looking at the front.
    static void Text(MB b, Matrix4x4 at, string text, string face, string body, float size, float thick, float weight)
    {
        float u = size / 6, w = size * weight * .31f;
        for (int i = 0; i < text.Length; i++)
        {
            if (!strokes.TryGetValue(text[i], out var glyph)) continue;
            foreach (var line in glyph.Split('|'))
            {
                var p = line.Split(' ').Select(k => new Vector3(-i * Pitch(size) - (k[0] - '0') * u, (k[1] - '0') * u, 0)).ToArray();
                for (int j = 0; j < p.Length - 1; j++)
                {
                    var d = p[j + 1] - p[j]; float l = d.magnitude / 2 + w * .84f, t = thick + .012f;
                    b.m = at * Matrix4x4.TRS((p[j] + p[j + 1]) / 2, Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), Vector3.one); b.Box(body, -l, l, -w, w, 0, thick);
                    if (face != body) b.Poly(face, Vector3.forward, new(-l, -w, t), new(l, -w, t), new(l, w, t), new(-l, w, t));
                }
            }
        }
    }
}
