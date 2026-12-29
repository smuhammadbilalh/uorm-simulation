using System.Collections.Generic;
using UnityEngine;
using static CampusBuilder;

/// The small things that make a building look used: pipes, cooling units, tanks, roof edges, doors, stains, and marks on the roads.
/// All work in the mesh builder's current frame; walls face +Z.
public static class LookBuildings
{
    static readonly int[] Sides = { -1, 1 };

    /// Rain pipe standing on a wall whose face is at z.
    public static void Pipe(MB b, float x, float z, float y0, float y1)
    {
        b.Cyl("Plastic", x, z + .09f, y0, y1, .055f, .055f, 7); b.Box("Plastic", x - .13f, x + .13f, y1 - .28f, y1, z, z + .2f); b.Box("Plastic", x - .06f, x + .06f, y0, y0 + .12f, z + .05f, z + .28f);
        for (float y = y0 + 1.5f; y < y1 - .5f; y += 2.6f) b.Box("Steel", x - .08f, x + .08f, y, y + .04f, z, z + .16f);
        // damp mark on the wall, darkest at the bottom
        var n = Vector3.forward; float f = z + .014f; b.Raw("Grime", new[] { new Vector3(x - .35f, y0, f), new Vector3(x + .35f, y0, f), new Vector3(x + .24f, y0 + 1, f), new Vector3(x - .24f, y0 + 1, f) }, new[] { n, n, n, n }, new[] { new Vector2(0, 0), new Vector2(.7f, 0), new Vector2(.7f, 1), new Vector2(0, 1) });
    }

    /// Outdoor half of a split air conditioner.
    public static void Cooler(MB b, float x, float y, float z)
    {
        b.Box("Plastic", x - .42f, x + .42f, y, y + .6f, z + .12f, z + .44f); foreach (int s in Sides) b.Box("Steel", x + s * .3f - .02f, x + s * .3f + .02f, y - .06f, y, z, z + .44f);
        var f = new Vector3[12]; for (int i = 0; i < 12; i++) f[i] = new(x - .1f + .24f * Mathf.Cos(i * .5236f), y + .3f + .24f * Mathf.Sin(i * .5236f), z + .446f); b.Poly("DarkFrame", Vector3.forward, f);
        b.Box("Plastic", x + .44f, x + .48f, y + .15f, y + 1.1f, z, z + .05f);
    }

    /// Round water tank on a stand.
    public static void Tank(MB b, float x, float z, float y, string mat = "TankBlue")
    { b.Box("Concrete", x - .8f, x + .8f, y, y + .7f, z - .8f, z + .8f); b.Cyl(mat, x, z, y + .7f, y + 2, .7f, .7f, 14); b.Cyl(mat, x, z, y + 2, y + 2.25f, .7f, .25f, 14); b.Prism(mat, x, z, y + 2.2f, y + 2.35f, .27f, 10); b.Cyl("Plastic", x + .78f, z, y, y + 1, .03f, .03f, 5); }

    /// Low wall round a roof.
    public static void Parapet(MB b, string mat, float x0, float x1, float z0, float z1, float y, float h = .8f)
    { const float t = .22f; b.Box(mat, x0, x1, y, y + h, z0, z0 + t); b.Box(mat, x0, x1, y, y + h, z1 - t, z1); b.Box(mat, x0, x0 + t, y, y + h, z0 + t, z1 - t); b.Box(mat, x1 - t, x1, y, y + h, z0 + t, z1 - t); }
    public static void StairRoom(MB b, string mat, float x, float z, float y)
    { b.Box(mat, x - 2.4f, x + 2.4f, y, y + 2.7f, z - 2, z + 2); b.Box("White", x - 2.7f, x + 2.7f, y + 2.7f, y + 2.9f, z - 2.3f, z + 2.3f); b.Box("DarkFrame", x - .5f, x + .5f, y, y + 2.1f, z + 2, z + 2.05f); b.Box("Steel", x + 1.7f, x + 1.76f, y + 2.9f, y + 5.4f, z - .03f, z + .03f); }

    /// Pair of glazed doors in dark metal frames, standing just in front of a glass opening. Sticks out 20 cm at most.
    public static void Doors(MB b, float x, float y, float z, float w, float h)
    {
        void Bar(float a, float c, float d, float e) => b.Box("Bronze", x + a, x + c, y + d, y + e, z, z + .11f); float H = w / 2;
        Bar(-H, H, h, h + .12f); Bar(-H, -H + .1f, 0, h); Bar(H - .1f, H, 0, h); Bar(-.09f, .09f, 0, h); Bar(-H, H, 0, .2f); Bar(-H, H, h * .46f, h * .46f + .08f);
        foreach (int s in Sides) { b.Cyl("Steel", x + s * .17f, z + .19f, y + .8f, y + 1.6f, .018f, .018f, 6); foreach (float k in new[] { .85f, 1.52f }) b.Box("Steel", x + s * .17f - .012f, x + s * .17f + .012f, y + k, y + k + .025f, z + .1f, z + .19f); }
    }

    public static void Academic(MB b)
    {
        const float T = 15.6f, Y = 16; const string P = "White"; var keep = b.m;
        b.Box(P, -31, 31, Y, Y + .8f, -20, -19.78f);     // roof edge follows the building outline
        foreach (int s in Sides)
        {
            void Edge(float x0, float x1, float z0, float z1) => b.Box(P, Mathf.Min(s * x0, s * x1), Mathf.Max(s * x0, s * x1), Y, Y + .8f, z0, z1);
            Edge(30.78f, 31, -19.78f, 20); Edge(15, 30.78f, 19.78f, 20); Edge(15, 15.22f, 17.78f, 19.78f); Edge(7.7f, 15, 17.78f, 18);
            Tank(b, s * 20, -12, Y); Tank(b, s * 22.2f, -12, Y, s > 0 ? "Plastic" : "TankBlue"); for (int i = 0; i < 4; i++) Cooler(b, s * (14 + i * 1.3f), Y + .1f, 4);
            Pipe(b, s * 14.4f, 18, .6f, T); Pipe(b, s * 30.6f, 20, .6f, T); Pipe(b, s * 21.0f, 20, .6f, T);
        }
        StairRoom(b, P, -10, -9, Y); StairRoom(b, P, 12, -9, Y);
        b.m = keep * Turn(180); for (int i = 0; i < 11; i++) { float x = -25 + i * 5; if (i % 2 == 0) Pipe(b, x, 20, .6f, T); else foreach (float y in new[] { 1.6f, 5.3f, 8.8f, 12.6f }) if ((i * 7 + (int)y) % 3 != 0) Cooler(b, x, y, 20); }
        foreach (int s in Sides) { b.m = keep * Turn(s * 90); foreach (float x in new[] { -12f, 0, 12 }) Pipe(b, x, 31, .6f, T); foreach (float x in new[] { -6f, 6 }) foreach (float y in new[] { 5.3f, 8.8f, 12.6f }) Cooler(b, x, y, 31); }
        b.m = keep; b.Stains(-31.12f, 31.12f, -20.12f, 20.12f, .02f, 1.2f, .55f); Doors(b, 0, .9f, 20.7f, 2.9f, 2.7f);
    }

    public static void Administration(MB b)
    {
        const float Y = 12.65f; var keep = b.m; Parapet(b, "White", -36, 36, -13, 11, Y); StairRoom(b, "BrickDark", -14, -6, Y); StairRoom(b, "BrickDark", 16, -6, Y);
        foreach (int s in Sides) { Tank(b, s * 26, -8, Y); Tank(b, s * 28.3f, -8, Y); Pipe(b, s * 17.6f, 11, .1f, 12.1f); Pipe(b, s * 29.6f, 11, .1f, 12.1f); }
        b.m = keep * Turn(180); for (int k = 0; k < 16; k++) if (k % 3 == 0) Pipe(b, -30 + k * 4, 13, .1f, 12.1f); else if (k % 3 == 1) foreach (float y in new[] { 1.4f, 5.1f, 8.8f }) Cooler(b, -30 + k * 4, y, 13);
        foreach (int s in Sides) { b.m = keep * Turn(s * 90); Pipe(b, -4, 36, .1f, 12.1f); Pipe(b, 8, 36, .1f, 12.1f); foreach (float y in new[] { 5.1f, 8.8f }) { Cooler(b, 0, y, 36); Cooler(b, -8, y, 36); } }
        b.m = keep; b.Stains(-36.02f, 36.02f, -13.02f, 12.42f, .02f, 1.2f, .7f); Doors(b, 0, .6f, 13.1f, 3.2f, 2.9f);
    }

    public static void Octagon(MB b)
    {
        var keep = b.m; Parapet(b, "White", -12, 12, -10, 10, 8.8f, .7f); Tank(b, 3, -4, 8.8f); Tank(b, 5.4f, -4, 8.8f, "Plastic"); StairRoom(b, "Brick", -4, -4, 8.8f);
        b.m = keep * Turn(180); foreach (float x in new[] { -5.6f, 5.6f }) { Pipe(b, x, 10, .1f, 8.3f); Cooler(b, x * .85f, 7.2f, 10); }
        b.m = keep; b.Stains(-12.02f, 12.02f, -10.02f, 10.02f); Doors(b, 0, .1f, 10.1f, 2.4f, 2.5f);
    }

    public static void TwoStorey(MB b)
    {
        var keep = b.m; Parapet(b, "White", -20, 20, -7, 7, 8.7f, .7f); Tank(b, -12, 0, 8.7f); Tank(b, 13, -2, 8.7f, "Plastic"); StairRoom(b, "Brick", 3, -2, 8.7f);
        for (int i = 0; i < 2; i++) { b.m = keep * Turn(i * 180); foreach (float x in new[] { -16.2f, -5.4f, 5.4f, 16.2f }) Pipe(b, x, 7, .1f, 8.1f); if (i == 1) foreach (float x in new[] { -12.6f, -1.8f, 9 }) { Cooler(b, x, 1.3f, 7); Cooler(b, x, 5.4f, 7); } }
        foreach (int s in Sides) { b.m = keep * Turn(s * 90); Doors(b, 0, .1f, 20.1f, 2.2f, 2.5f); }
        b.m = keep; b.Stains(-20.02f, 20.02f, -7.02f, 7.02f);
    }

    /// Strip along a path with the picture's left edge at offset a and right edge at offset c.
    static void Strip(MB b, string mat, IList<Vector3> path, float a, float c, float y)
    {
        float run = 0; int n = path.Count; var U = Vector3.up; Vector3 Side(int i) { var d = (path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)]).normalized; return new(d.z, 0, -d.x); }
        for (int i = 0; i < n - 1; i++)
        {
            Vector3 s = Side(i), t = Side(i + 1), p = path[i] + U * y, q = path[i + 1] + U * y; float end = run + (q - p).magnitude;
            b.Raw(mat, new[] { p + s * a, p + s * c, q + t * c, q + t * a }, new[] { U, U, U, U }, new[] { new Vector2(0, run), new Vector2(1, run), new Vector2(1, end), new Vector2(0, end) }); run = end;
        }
    }
    /// One mark from the decal sheet: 0 cracks, 1 tar patch, 2 oil stain, 3 fallen leaves.
    static void Decal(MB b, int which, Vector3 p, float size, float yaw)
    {
        float u = which % 2 * .5f, v = which / 2 * .5f, h = size / 2; var q = Quaternion.Euler(0, yaw, 0); var U = Vector3.up;
        b.Raw("Decals", new[] { p + q * new Vector3(-h, 0, -h), p + q * new Vector3(h, 0, -h), p + q * new Vector3(h, 0, h), p + q * new Vector3(-h, 0, h) }, new[] { U, U, U, U }, new[] { new Vector2(u + .01f, v + .01f), new Vector2(u + .49f, v + .01f), new Vector2(u + .49f, v + .49f), new Vector2(u + .01f, v + .49f) });
    }
    /// Laying joints, tyre tracks through the arches, cracks, patches and stains on the wide apron in front of the main gate. Fixed places, so nothing else on the campus moves.
    public static void Forecourt(MB b)
    {
        foreach (float x in new[] { -13f, -4.4f, 4.2f, 12.8f }) Strip(b, "Wear", new[] { new Vector3(x, 0, 9.5f), new Vector3(x, 0, -18), new Vector3(x, 0, -44) }, -.07f, .07f, .056f);
        foreach (float z in new[] { -7f, -19.5f, -32f }) Strip(b, "Wear", new[] { new Vector3(-17, 0, z), new Vector3(0, 0, z), new Vector3(17, 0, z) }, -.07f, .07f, .0565f);
        foreach (int s in Sides) foreach (int t in Sides)
        {
            var path = Smooth(new(s * 4.6f, 0, 9.5f), new(s * 4.6f, 0, -10), new(s * 4.6f + t * 3.5f, 0, -25), new(s * 4.6f + t * 11, 0, -37)); foreach (int w in Sides) Strip(b, "Wear", path, w * .78f - .30f, w * .78f + .30f, .058f + (t + 1) * .0004f);
        }
        void Lay(int which, float x, float z, float size, float yaw) => Decal(b, which, new Vector3(x, .061f, z), size, yaw);
        Lay(0, -9, -13, 4.2f, 20); Lay(0, 8.5f, -26, 4.8f, 130); Lay(0, 1.5f, -37, 3.6f, 250); Lay(0, 14, -10, 3.4f, 75); Lay(1, -6.5f, -29, 1.5f, 4); Lay(1, 10.5f, -16, 1.4f, 92);
        Lay(2, 4.8f, -5, 1.6f, 0); Lay(2, -4.4f, -8, 1.9f, 60); Lay(2, 7, -20, 2.2f, 140); Lay(2, -12, -22, 2.4f, 200); Lay(2, 0, -26, 1.7f, 300); Lay(3, -15.5f, -4, 2.2f, 30); Lay(3, 15, -3, 2, 170);
    }

    /// Tyre tracks, dust along the kerbs, edge lines, patches and leaves for one side of a two-lane carriageway.
    public static void Carriageway(MB b, List<Vector3> path, float inner, float outer)
    {
        float s = Mathf.Sign(outer), mid = (inner + outer) / 2, lane = Mathf.Abs(outer - inner) / 4;
        foreach (int l in Sides) foreach (int w in Sides) { float c = mid + l * lane + w * .78f; Strip(b, "Wear", path, c - .32f, c + .32f, .058f); }
        Strip(b, "Silt", path, outer, outer - s * 1.1f, .062f); Strip(b, "Silt", path, inner, inner + s * .8f, .062f);
        b.Ribbon("RoadYellow", path, outer - s * .42f - .06f, outer - s * .42f + .06f, .06f);
        for (int i = 1; i < path.Count - 1; i++)
        {
            float k = R(0, 1); var d = (path[i + 1] - path[i]).normalized; var side = new Vector3(d.z, 0, -d.x); void Lay(int which, float off, float y, float size, float yaw) => Decal(b, which, path[i] + side * off + Vector3.up * y, size, yaw);
            if (k < .16f) Lay(0, mid + R(-2.2f, 2.2f), .064f, R(1.8f, 3), R(0, 360)); else if (k < .24f) Lay(1, mid + R(-2, 2), .0645f, R(1.4f, 2.4f), Yaw(d));
            else if (k < .36f) Lay(2, mid + R(-2.4f, 2.4f), .065f, R(.8f, 1.8f), R(0, 360)); else if (k < .62f) Lay(3, outer - s * .95f, .066f, R(1.2f, 1.7f), R(0, 360));
        }
    }
}
