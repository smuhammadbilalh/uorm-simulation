using System;
using System.Linq;
using UnityEngine;
using static CampusBuilder;

/// Football pitch with stand and floodlights, cricket strip and nets, basketball, volleyball and badminton courts.
public static partial class GroundsBuilder
{
    static void Sports()
    {
        var o = Group("Sports area"); Place(o.gameObject, W(1010, 806), Tilt);
        Vector3 L(Vector3 p) { var q = o.InverseTransformPoint(p); q.y = 0; return q; }
        var turf = new MB(); var m = new MB(); var net = new MB(); const string White = "GroundsFlagWhite";
        void Move(Vector3 p) => turf.m = m.m = net.m = Matrix4x4.Translate(p);
        void Patch(string mat, float x0, float x1, float z0, float z1, float y = .03f) => turf.Poly(mat, Vector3.up, new(x0, y, z0), new(x1, y, z0), new(x1, y, z1), new(x0, y, z1));
        void Line(float x0, float x1, float z0, float z1) => Patch(White, x0, x1, z0, z1, .05f);
        void Outline4(float x0, float x1, float z0, float z1, float w = .1f)
        { if (x0 > x1) (x0, x1) = (x1, x0); if (z0 > z1) (z0, z1) = (z1, z0); Line(x0, x1, z0, z0 + w); Line(x0, x1, z1 - w, z1); Line(x0, x0 + w, z0, z1); Line(x1 - w, x1, z0, z1); }
        void Arc(float x, float z, float r, float a0, float a1) => turf.Ribbon(White, Enumerable.Range(0, 25).Select(i => new Vector3(x, 0, z) + Polar(r, Mathf.Lerp(a0, a1, i / 24f))).ToList(), -.05f, .05f, .052f);
        // panel of wire netting between two points; the material shows both sides
        void Net(Vector3 a, Vector3 c, float y0, float y1)
        {
            float l = (c - a).magnitude; var n = Right((c - a).normalized); var U = Vector3.up;
            net.Raw("GroundsNet", new[] { a + U * y0, c + U * y0, c + U * y1, a + U * y1 }, new[] { n, n, n, n }, new[] { new Vector2(0, y0), new Vector2(l, y0), new Vector2(l, y1), new Vector2(0, y1) });
        }
        void Fence(Vector3 at, float hx, float hz, Func<Vector3, bool> gate)
        {
            const float h = 3; var c = new[] { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz) };
            for (int k = 0; k < 4; k++)
            {
                Vector3 a = c[k], d = c[(k + 1) % 4]; int n = Mathf.RoundToInt((d - a).magnitude / 3.4f) | 1;       // odd, so one panel is in the middle
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = Vector3.Lerp(a, d, (float)i / n), q = Vector3.Lerp(a, d, (i + 1f) / n); m.Cyl("Steel", p.x, p.z, 0, h, .045f, .045f, 6);
                    if (gate((p + q) / 2)) continue;
                    Net(p, q, .1f, h - .05f); m.m = Matrix4x4.Translate(at) * Frame(p, Yaw(q - p)); m.Box("Steel", -.02f, .02f, h - .05f, h, 0, (q - p).magnitude); m.m = Matrix4x4.Translate(at);
                }
            }
        }
        void Strip(float z)      // cricket strip with creases and stumps
        {
            Patch("GroundsClay", -11.5f, 11.5f, z - 1.5f, z + 1.5f, .04f);
            foreach (int s in new[] { -1, 1 })
            { Line(s * 10.06f - .03f, s * 10.06f + .03f, z - 1.32f, z + 1.32f); Line(s * 8.84f - .03f, s * 8.84f + .03f, z - 1.5f, z + 1.5f); for (int i = -1; i < 2; i++) m.Cyl("GroundsPlank", s * 10.06f, z + i * .11f, 0, .71f, .02f, .02f, 6); }
        }

        // football, 84 x 36 m of playing area on the model's long green rectangle
        var f = L(W(989, 807)); Move(f); const float FX = 42, FZ = 18, strip12 = (FX * 2 + 4) / 12;
        for (int i = 0; i < 12; i++) Patch(i % 2 == 0 ? "GroundsTurf" : "Lawn", -FX - 2 + i * strip12, -FX - 2 + (i + 1) * strip12, -FZ - 2, FZ + 2);
        Outline4(-FX, FX, -FZ, FZ); Line(-.05f, .05f, -FZ, FZ); Arc(0, 0, 6, 0, 360); Arc(0, 0, .15f, 0, 360);
        foreach (int s in new[] { -1, 1 })
        {
            Outline4(s * FX, s * (FX - 11), -11, 11); Outline4(s * FX, s * (FX - 4), -5.5f, 5.5f); Arc(s * (FX - 8), 0, .12f, 0, 360);
            float back = s * (FX + 1.5f);
            foreach (float z in new[] { -2.5f, 2.5f }) { m.Cyl(White, s * FX, z, 0, 2.2f, .06f, .06f, 8); Net(new(s * FX, 0, z), new(back, 0, z), 0, 1.6f); m.Cyl(White, back, z, 0, 1.6f, .03f, .03f, 6); }
            m.Box(White, s * FX - .06f, s * FX + .06f, 2.14f, 2.26f, -2.56f, 2.56f); Net(new(back, 0, -2.5f), new(back, 0, 2.5f), 0, 1.6f);
            net.Raw("GroundsNet", new[] { new Vector3(s * FX, 2.2f, -2.5f), new Vector3(s * FX, 2.2f, 2.5f), new Vector3(back, 1.6f, 2.5f), new Vector3(back, 1.6f, -2.5f) }, Enumerable.Repeat(Vector3.up, 4).ToArray(), new[] { new Vector2(0, 0), new Vector2(5, 0), new Vector2(5, 1.6f), new Vector2(0, 1.6f) });
        }
        m.m = Matrix4x4.TRS(f + new Vector3(0, 0, FZ + 3.6f), Quaternion.Euler(0, 180, 0), Vector3.one); GroundsParts.Stand(m, 12, 4);      // small stand on the far side, facing the pitch

        // cricket: a mown field with a strip and stumps beside the old road, and two practice lanes in nets
        var field = L(W(862, 607)); Move(field);
        turf.Poly("GroundsTurf", Vector3.up, Enumerable.Range(0, 40).Select(i => new Vector3(19 * Mathf.Cos(i * Mathf.PI / 20), .03f, 10.5f * Mathf.Sin(i * Mathf.PI / 20))).ToArray()); Strip(0);
        var nets = L(W(961, 863)); Move(nets); Patch("Lawn", -28, 28, -6.5f, 6.5f);
        foreach (float z in new[] { -2.2f, 2.2f }) Strip(z);
        for (int k = -1; k < 2; k++) for (int i = 0; i <= 6; i++) { float x = -12.6f + i * 3.6f; m.Cyl("Steel", x, k * 4.4f, 0, 3.4f, .04f, .04f, 6); if (i < 6) Net(new(x, 0, k * 4.4f), new(x + 3.6f, 0, k * 4.4f), 0, 3.4f); }
        Net(new(-12.6f, 0, -4.4f), new(-12.6f, 0, 4.4f), 0, 3.4f); for (int i = 0; i <= 6; i += 2) m.Box("Steel", -12.63f + i * 3.6f, -12.57f + i * 3.6f, 3.36f, 3.42f, -4.4f, 4.4f);

        // basketball
        var c1 = L(W(1112, 752)); Move(c1); Patch("GroundsCourtGreen", -10, 10, -17, 17); Patch("GroundsCourtRed", -7.5f, 7.5f, -14, 14, .038f); Outline4(-7.5f, 7.5f, -14, 14); Line(-7.5f, 7.5f, -.05f, .05f); Arc(0, 0, 1.8f, 0, 360);
        foreach (int s in new[] { -1, 1 })
        {
            Outline4(-2.45f, 2.45f, s * 14, s * 8.2f); Arc(0, s * 8.2f, 1.8f, s > 0 ? 180 : 0, s > 0 ? 360 : 180); Arc(0, s * 12.4f, 6.75f, s > 0 ? 194 : 14, s > 0 ? 346 : 166);
            m.Box("Navy", -.1f, .1f, 0, 3.6f, s * 15.3f - .1f, s * 15.3f + .1f); m.Box("Navy", -.06f, .06f, 3.3f, 3.45f, Mathf.Min(s * 12.8f, s * 15.3f), Mathf.Max(s * 12.8f, s * 15.3f));
            m.Box(White, -.9f, .9f, 2.9f, 3.95f, s * 12.8f - .025f, s * 12.8f + .025f); m.Ribbon("GroundsRed", Enumerable.Range(0, 14).Select(i => new Vector3(0, 0, s * 12.4f) + Polar(.23f, i * 360f / 14)).ToList(), -.02f, .02f, 3.05f, .04f, true);
        }
        Fence(c1, 10, 17, p => p.x < -9 && Mathf.Abs(p.z) < 1);
        // volleyball and badminton
        var c2 = L(W(1094, 825)); Move(c2); Patch("GroundsCourtGreen", -13, 13, -11.5f, 11.5f);
        Patch("GroundsCourtRed", -11, -2, -9, 9, .038f); Outline4(-11, -2, -9, 9); foreach (float z in new[] { -3f, 0, 3 }) Line(-11, -2, z - .05f, z + .05f);
        Patch("GroundsCourtRed", 3.4f, 9.5f, -6.7f, 6.7f, .038f); Outline4(3.4f, 9.5f, -6.7f, 6.7f, .04f); Outline4(3.86f, 9.04f, -6.7f, 6.7f, .04f); Line(3.4f, 9.5f, 1.96f, 2); Line(3.4f, 9.5f, -2, -1.96f); Line(6.43f, 6.47f, 2, 6.7f); Line(6.43f, 6.47f, -6.7f, -2);
        foreach (var (x0, x1, lo, hi) in new[] { (-11.5f, -1.5f, 1.4f, 2.43f), (3.4f, 9.5f, .8f, 1.55f) })
        { foreach (float x in new[] { x0, x1 }) m.Cyl("Steel", x, 0, 0, hi + .07f, .05f, .05f, 8); Net(new(x0, 0, 0), new(x1, 0, 0), lo, hi); m.Box(White, x0, x1, hi - .06f, hi, -.015f, .015f); }
        Fence(c2, 13, 11.5f, p => p.z > 11 && Mathf.Abs(p.x) < 1);

        Move(Vector3.zero); turf.Make("Grounds pitches", o);
        var lights = new[] { (f + new Vector3(-FX - 4.5f, 0, -FZ - 3), f), (f + new Vector3(FX + 4, 0, -FZ - 3), f), (f + new Vector3(-FX - 4.5f, 0, FZ + 4), f), (f + new Vector3(FX + 4, 0, FZ + 4), f), (c1 + new Vector3(11.5f, 0, 18.5f), c1), (c2 + new Vector3(-14.5f, 0, -13), c2) };
        foreach (var (at, to) in lights) { m.m = Frame(at, Yaw(to - at)); GroundsParts.Floodlight(m); }
        m.m = Matrix4x4.identity; m.Make("Grounds sports frames", o); net.Make("Grounds nets", o).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        foreach (float x in new[] { -15f, 15 }) Model("Bench", f + new Vector3(x, 0, -FZ - 3), 0, o);

        foreach (float x in new[] { -36f, -18, 0, 18, 36 }) Keep(o.TransformPoint(f + new Vector3(x, 0, 2)), 28);
        Keep(o.TransformPoint(field), 22); foreach (float x in new[] { -22f, 0, 22 }) { Keep(o.TransformPoint(nets + new Vector3(x, 0, 0)), 12); }
        Keep(o.TransformPoint(c1), 24); Keep(o.TransformPoint(c2), 21);
        Info(o, "Sports area", "Playing fields and courts: football, a cricket strip with practice nets, basketball, volleyball and badminton.", RoadSide(RightRoad, W(960, 895), -6), 14);
    }
}
