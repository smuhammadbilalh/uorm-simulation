using System;
using System.Collections.Generic;
using UnityEngine;

/// Trees, palms, bushes and grass tufts. Each kind is built three times: near, middle distance, far.
/// Plain arithmetic only, so the shapes can be checked outside Unity.
public static class LookPlants
{
    static System.Random rnd; static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
    static Vector3 Dir() { float z = R(-1, 1), a = R(0, 6.2832f), r = Mathf.Sqrt(1 - z * z); return new(r * Mathf.Cos(a), z, r * Mathf.Sin(a)); }
    static Vector3 Around(float a, float up) => new(Mathf.Cos(a) * Mathf.Cos(up), Mathf.Sin(up), Mathf.Sin(a) * Mathf.Cos(up));
    static Vector3 Scale(Vector3 a, Vector3 b) => new(a.x * b.x, a.y * b.y, a.z * b.z);
    static Vector3 Unit(Vector3 v) { float m = Mathf.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z); return m < 1e-5f ? new Vector3(0, 1, 0) : v / m; }

    /// Round tapered branch between two points.
    static void Limb(MB b, string mat, Vector3 p, Vector3 q, float r0, float r1, int seg, float v0 = 0)
    {
        var d = Unit(q - p); var x = Unit(Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? new Vector3(1, 0, 0) : new Vector3(0, 1, 0))); var y = Vector3.Cross(d, x); float len = (q - p).magnitude, turns = Mathf.Max(1, Mathf.Round(r0 * 6.28f / .8f));
        for (int i = 0; i < seg; i++)
        {
            float a = i * 6.2832f / seg, c = (i + 1) * 6.2832f / seg; Vector3 n = x * Mathf.Cos(a) + y * Mathf.Sin(a), m = x * Mathf.Cos(c) + y * Mathf.Sin(c); float u0 = turns * i / seg * .8f, u1 = turns * (i + 1) / seg * .8f;
            b.Raw(mat, new[] { p + n * r0, p + m * r0, q + m * r1, q + n * r1 }, new[] { n, m, m, n }, new[] { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v0 + len), new Vector2(u0, v0 + len) });
        }
    }

    /// One leaf picture. up is the way the twig grows, face roughly the way it looks. deep 0..7 darkens the inside of the crown.
    static void Card(MB b, string mat, Vector3 root, Vector3 up, Vector3 face, float w, float h, Vector3 crown, Vector3 radii, int deep, float bend = 0)
    {
        up = Unit(up); var side = Unit(Vector3.Cross(up, face)); var fwd = Vector3.Cross(side, up); float u0 = deep + .004f, u1 = deep + .996f;
        Vector3 N(Vector3 p) => Unit(Unit(Scale(p - crown, new Vector3(1 / radii.x, 1 / radii.y, 1 / radii.z))) + new Vector3(0, .3f, 0) + fwd * .25f);
        Vector3 a = root - side * (w / 2), c = root + side * (w / 2), t = up * h + fwd * bend;
        b.Raw(mat, new[] { a, c, c + t, a + t }, new[] { N(a), N(c), N(c + t), N(a + t) }, new[] { new Vector2(u0, .004f), new Vector2(u1, .004f), new Vector2(u1, .996f), new Vector2(u0, .996f) });
    }
    static int Deep(Vector3 p, Vector3 crown, Vector3 radii) { var q = Scale(p - crown, new Vector3(1 / radii.x, 1 / radii.y, 1 / radii.z)); float d = q.magnitude - .22f * q.y; return Mathf.Clamp((int)((1.0f - d) * 7.5f), 0, 6); }

    /// Solid leafy ball that fills the inside of a clipped bush.
    static void Core(MB b, Vector3 c, Vector3 r, int seg)
    {
        int rows = Mathf.Max(3, seg / 2);
        for (int j = 0; j < rows; j++) for (int i = 0; i < seg; i++)
        {
            Vector3 P(int k, int l) => Around(k * 6.2832f / seg, (l / (float)rows - .5f) * Mathf.PI); Vector3 n0 = P(i, j), n1 = P(i + 1, j), n2 = P(i + 1, j + 1), n3 = P(i, j + 1); float U = r.x * 6.2832f / seg, V = r.y * Mathf.PI / rows;
            Vector2 T(int k, int l) => new(k * U, l * V); if (j == 0) b.Raw("Hedge", new[] { c + Scale(n0, r), c + Scale(n2, r), c + Scale(n3, r) }, new[] { n0, n2, n3 }, new[] { T(i, j), T(i + 1, j + 1), T(i, j + 1) });
            else b.Raw("Hedge", new[] { c + Scale(n0, r), c + Scale(n1, r), c + Scale(n2, r), c + Scale(n3, r) }, new[] { n0, n1, n2, n3 }, new[] { T(i, j), T(i + 1, j), T(i + 1, j + 1), T(i, j + 1) });
        }
    }
    /// Leafy skin over a ball, with stray shoots.
    static void Skin(MB b, string mat, Vector3 c, Vector3 r, int n, float size)
    {
        for (int i = 0; i < n; i++)
        {
            float y = 1 - 2 * (i + .5f) / n, a = i * 2.39996f + R(-.3f, .3f), q = Mathf.Sqrt(1 - y * y); var d = new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q); if (d.y < -.85f) continue; var up = Unit(Vector3.Cross(d, Dir())); float s = size * R(.8f, 1.2f);
            Card(b, mat, c + Scale(d, r) * R(.86f, 1.02f) - up * (s / 2), up, d + Dir() * .55f, s, s, c, r, d.y < -.2f ? 2 : 0);
        }
    }

    /// Cards are written outermost first: from any side the near ones then hide the rest before they are coloured, which saves most of the drawing cost.
    static readonly List<(float far, Action draw)> queue = new();
    static void Later(Vector3 p, Vector3 crown, Vector3 radii, Action draw) => queue.Add((Scale(p - crown, new Vector3(1 / radii.x, 1 / radii.y, 1 / radii.z)).magnitude, draw));
    static void Flush() { queue.Sort((a, b) => b.far.CompareTo(a.far)); foreach (var q in queue) q.draw(); queue.Clear(); }

    class Shape { public string bark, leaf; public float trunk, thick, lean, up, clusterSize, card, droop; public int limbs, twigs, cards; public Vector3 crown, radii; }

    /// Trunk, limbs, twigs, and a cluster of leaf cards on every twig end.
    static void Grow(MB b, Shape s, int lod, int seed)
    {
        rnd = new System.Random(seed); int seg = lod == 0 ? 9 : lod == 1 ? 5 : 3; var top = new Vector3(R(-.1f, .1f) + s.lean, s.trunk, R(-.1f, .1f)); var knee = new Vector3(s.lean * .3f + R(-.06f, .06f), s.trunk * .5f, R(-.06f, .06f));
        if (lod == 0)
        {   // foot of the trunk spreads into roots
            Limb(b, s.bark, new Vector3(0, -.1f, 0), new Vector3(0, .25f, 0), s.thick * 1.45f, s.thick, seg);
            for (int i = 0; i < 5; i++) { var o = Around(i * 1.2566f + R(-.3f, .3f), 0); Limb(b, s.bark, new Vector3(0, .32f, 0) + o * (s.thick * .6f), o * (s.thick * R(2.1f, 2.8f)) + new Vector3(0, -.06f, 0), s.thick * .42f, s.thick * .12f, 4); }
        }
        Limb(b, s.bark, new Vector3(0, lod == 0 ? .25f : -.1f, 0), knee, s.thick, s.thick * .84f, seg, .25f); Limb(b, s.bark, knee, top, s.thick * .84f, s.thick * .72f, seg, s.trunk * .5f);
        var tips = new List<(Vector3 p, Vector3 d)>();
        for (int i = 0; i < s.limbs; i++)
        {
            float a = i * 6.2832f / s.limbs + R(-.35f, .35f), rise = R(.75f, 1.25f) * s.up; bool leader = i == s.limbs - 1; if (leader) rise = 1.25f;
            var aim = s.crown + Scale(Around(a, rise), s.radii) * (leader ? .55f : .52f); var from = top - new Vector3(0, i * .09f * s.trunk * .5f, 0); var mid = from + (aim - from) * .5f + new Vector3(0, .12f * s.radii.y, 0) + Dir() * .12f; float r = s.thick * (leader ? .52f : .42f);
            if (lod < 2) { Limb(b, s.bark, from, mid, r, r * .68f, lod == 0 ? 6 : 3); Limb(b, s.bark, mid, aim, r * .68f, r * .42f, lod == 0 ? 6 : 3); }
            for (int k = 0; k < s.twigs; k++)
            {
                float f = k * 6.2832f / s.twigs + a + R(-.4f, .4f); var o = Unit(Around(f, R(-.25f, .95f)) + Unit(aim - s.crown) * .9f); var tip = aim + Scale(o, s.radii) * R(.34f, .52f);
                var q = Scale(tip - s.crown, new Vector3(1 / s.radii.x, 1 / s.radii.y, 1 / s.radii.z)); float m = q.magnitude; if (m > .92f) tip = s.crown + Scale(q * (.92f / m), s.radii);
                if (lod == 0) Limb(b, s.bark, Vector3.Lerp(mid, aim, R(.35f, 1)), tip, r * .32f, r * .12f, 4); tips.Add((tip, Unit(tip - aim)));
            }
        }
        if (lod == 2) Limb(b, s.bark, top, s.crown + new Vector3(0, s.radii.y * .3f, 0), s.thick * .7f, s.thick * .3f, 3);
        int cards = lod == 0 ? s.cards : lod == 1 ? Mathf.Max(3, s.cards * 2 / 7) : 1; float grow = lod == 0 ? 1 : lod == 1 ? 1.65f : 2.55f;
        for (int t = 0; t < tips.Count; t++)
        {
            var (p, d) = tips[t];
            for (int i = 0; i < cards; i++)
            {
                var o = Unit(Dir() + d * .5f + new Vector3(0, .25f, 0)); var at = p + o * (s.clusterSize * R(0, .35f)); var up = Unit(o * 1.1f + d * .5f + new Vector3(0, .25f - s.droop, 0)); float h = s.card * grow * R(.8f, 1.2f);
                if (lod == 2) { at = p - up * (h * .4f); }
                var face = Unit(at + up * h * .5f - s.crown) + Dir() * .8f; Later(at + up * h * .5f, s.crown, s.radii, () => Card(b, s.leaf, at - up * (h * .12f), up, face, h * .86f, h, s.crown, s.radii * 1.1f, Deep(at + up * h * .4f, s.crown, s.radii), -h * .10f));
            }
        }
        Flush();
    }

    static void Eucalyptus(MB b, int lod)
    {
        rnd = new System.Random(5); const float H = 15; int seg = lod == 0 ? 8 : lod == 1 ? 5 : 3, steps = lod == 0 ? 6 : 3; var crown = new Vector3(0, 10.2f, 0); var radii = new Vector3(2.7f, 5.6f, 2.7f);
        Vector3 Stem(float t) => new(Mathf.Sin(t * 5) * .28f, t * H, Mathf.Cos(t * 4) * .22f - .22f); float Thick(float t) => Mathf.Lerp(.25f, .035f, t);
        for (int i = 0; i < steps; i++) Limb(b, "PaleBark", Stem(i / (float)steps), Stem((i + 1f) / steps), Thick(i / (float)steps), Thick((i + 1f) / steps), seg, i * H / steps);
        int n = lod == 0 ? 34 : lod == 1 ? 20 : 15;
        for (int i = 0; i < n; i++)
        {
            float t = .32f + .66f * i / n, a = i * 2.39996f + R(-.3f, .3f), reach = (1.0f + 2.0f * Mathf.Sin(Mathf.Clamp01((t - .22f) / .78f * .95f + .05f) * Mathf.PI)) * R(.65f, 1.1f); var p = Stem(t); var q = p + new Vector3(Mathf.Cos(a) * reach, reach * R(.55f, 1.0f), Mathf.Sin(a) * reach);
            if (lod < 2) Limb(b, "PaleBark", p, q, Thick(t) * .42f + .01f, .012f, lod == 0 ? 4 : 3);
            int cards = lod == 0 ? 9 : lod == 1 ? 4 : 2; float grow = lod == 0 ? 1 : lod == 1 ? 1.45f : 2.1f;
            for (int k = 0; k < cards; k++)
            {
                float f = (k + .5f) / cards; var at = p + (q - p) * (.40f + .62f * f) + Dir() * .15f; var o = Around(a + R(-1.5f, 1.5f), 0); var up = Unit(o * .8f + new Vector3(0, R(-.95f, .35f), 0)); float h = 1.30f * grow * R(.8f, 1.2f);
                var face = o + Dir() * .7f; Later(at + up * h * .5f, crown, radii, () => Card(b, "LeafGrey", at, up, face, h * .80f, h, crown, radii, Deep(at + up * h * .5f, crown, radii), -.12f * h));
            }
        }
        Flush();
        for (int k = 0; k < (lod == 0 ? 7 : 3); k++) { var o = Around(k * .9f, 0); Card(b, "LeafGrey", Stem(1) - new Vector3(0, .3f, 0), Unit(o * .6f + new Vector3(0, .8f, 0)), o, 1.1f, 1.5f, crown, radii, 0); }
    }

    static void Palm(MB b, int lod)
    {
        rnd = new System.Random(8); const float H = 5.4f; int seg = lod == 0 ? 11 : lod == 1 ? 7 : 4, n = lod == 0 ? 26 : lod == 1 ? 17 : 11, parts = lod == 0 ? 5 : lod == 1 ? 3 : 2;
        Limb(b, "PalmBark", new Vector3(0, -.05f, 0), new Vector3(0, .5f, 0), .36f, .27f, seg); Limb(b, "PalmBark", new Vector3(0, .5f, 0), new Vector3(0, H * .7f, 0), .27f, .20f, seg, .5f); Limb(b, "PalmBark", new Vector3(0, H * .7f, 0), new Vector3(0, H, 0), .20f, .27f, seg, H * .7f);
        if (lod < 2) for (int i = 0; i < 9; i++) { var o = Around(i * .698f, 0); Limb(b, "PalmBark", new Vector3(0, H - .35f, 0) + o * .18f, new Vector3(0, H + .15f, 0) + o * .46f, .06f, .035f, 3); }   // old leaf stalks
        for (int i = 0; i < n; i++)
        {
            float a = i * 2.39996f, f = i / (n - 1f), el = Mathf.Lerp(1.35f, -.35f, f) + R(-.08f, .08f), len = Mathf.Lerp(2.4f, 3.3f, Mathf.Sin(f * 2.6f)) * R(.92f, 1.08f), w = len * .20f; var p = new Vector3(0, H + .05f, 0) + Around(a, 0) * .12f; var side = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)); int deep = f > .75f ? 2 : 0;
            for (int k = 0; k < parts; k++)
            {
                var d = Around(a, el); var e = p + d * (len / parts); var n0 = Unit(Vector3.Cross(side, d)); if (n0.y < 0) n0 = -n0; float v0 = Mathf.Max(.004f, k / (float)parts), v1 = Mathf.Min(.996f, (k + 1f) / parts); var drop = n0 * (-w * .42f);
                foreach (int s in new[] { -1, 1 })     // two halves folded along the midrib
                {
                    var o = side * (s * w); var nn = Unit(n0 + side * (s * .45f) + new Vector3(0, .35f, 0)); float ue = s < 0 ? .004f : .996f;
                    b.Raw("Frond", new[] { p, p + o + drop, e + o + drop, e }, new[] { nn, nn, nn, nn }, new[] { new Vector2(deep + .5f, v0), new Vector2(deep + ue, v0), new Vector2(deep + ue, v1), new Vector2(deep + .5f, v1) });
                }
                p = e; el -= Mathf.Lerp(.30f, .52f, f) * 5 / parts * (.6f + .25f * k * 5 / parts);
            }
        }
    }

    /// Bush of upright leafy shoots.
    static void Shrub(MB b, string mat, int lod, float r, float h, int n, float size, int seed)
    {
        rnd = new System.Random(seed); if (lod > 0) { n = n * 2 / 5; size *= 1.4f; } var c = new Vector3(0, h * .42f, 0); var rad = new Vector3(r, h * .6f, r);
        for (int i = 0; i < n; i++) { float a = i * 2.39996f, q = Mathf.Sqrt((i + .5f) / n); var o = Around(a, 0); var at = o * (r * .62f * q) + new Vector3(0, h * R(-.04f, .34f), 0); float s = size * R(.8f, 1.2f); Card(b, mat, at, o * (.12f + q * .55f) + new Vector3(0, 1, 0), o + Dir() * .8f, s, s, c, rad, q < .45f ? 2 : 0, .1f * s); }
    }

    public static readonly string[] Kinds = { "Tree1", "Tree2", "Kikar", "Eucalyptus", "Palm", "Shrub", "Marigold", "Ball", "Cone", "Hedge", "Weeds" };
    public static bool Tall(string kind) => kind is "Tree1" or "Tree2" or "Kikar" or "Eucalyptus" or "Palm";
    public static int Levels(string kind) => Tall(kind) ? 3 : 2;

    /// Adds one plant to the mesh builder. lod 0 is near.
    public static bool Build(MB b, string kind, int lod)
    {
        rnd = new System.Random(kind.Length * 31 + kind[0]);
        switch (kind)
        {
            case "Tree1": Grow(b, new Shape { bark = "Bark", leaf = "LeafNeem", trunk = 2.5f, thick = .25f, limbs = 6, twigs = 5, cards = 13, up = .52f, crown = new(0, 5.7f, 0), radii = new(3.4f, 3.3f, 3.4f), clusterSize = 1.5f, card = 1.16f, droop = .10f }, lod, 21); return true;
            case "Tree2": Grow(b, new Shape { bark = "Bark", leaf = "LeafBroad", trunk = 2.0f, thick = .15f, lean = .1f, limbs = 5, twigs = 5, cards = 12, up = .60f, crown = new(0, 4.6f, 0), radii = new(2.2f, 2.8f, 2.2f), clusterSize = 1.2f, card = .94f, droop = 0 }, lod, 34); return true;
            case "Kikar": Grow(b, new Shape { bark = "Bark", leaf = "LeafNeem", trunk = 2.3f, thick = .22f, lean = .45f, limbs = 6, twigs = 5, cards = 11, up = .28f, crown = new(.45f, 4.6f, 0), radii = new(3.9f, 2.2f, 3.7f), clusterSize = 1.4f, card = 1.12f, droop = .15f }, lod, 47); return true;
            case "Eucalyptus": Eucalyptus(b, lod); return true;
            case "Palm": Palm(b, lod); return true;
            case "Shrub": Shrub(b, "LeafBroad", lod, .75f, 1.05f, 26, .82f, 3); return true;
            case "Marigold": Shrub(b, "Flower", lod, .75f, .42f, 18, .52f, 4); return true;
            case "Weeds": Shrub(b, "LeafBroad", lod, 1.0f, .8f, 16, .8f, 9); Tuft(b, "Straw", lod == 0 ? 14 : 6, .75f, .75f, 0, 10, .7f); return true;
            case "Ball":
                Limb(b, "Bark", new Vector3(0, -.05f, 0), new Vector3(0, 2.0f, 0), .055f, .045f, lod == 0 ? 7 : 3);
                foreach (var (y, r) in new[] { (.66f, .58f), (1.52f, .45f), (2.18f, .31f) }) { var c = new Vector3(0, y, 0); Core(b, c, new Vector3(r, r * .9f, r) * .93f, lod == 0 ? 10 : 6); if (lod == 0) Skin(b, "Leaf", c, new Vector3(r, r * .9f, r), 30, r * .72f); } return true;
            case "Cone":
                for (int i = 0; i < (lod == 0 ? 5 : 3); i++) { float t = i / (lod == 0 ? 5f : 3f), r = Mathf.Lerp(.60f, .14f, t); var c = new Vector3(0, .42f + t * 2.0f, 0); var q = new Vector3(r, lod == 0 ? .42f : .6f, r); Core(b, c, q * .93f, lod == 0 ? 9 : 6); if (lod == 0) Skin(b, "Leaf", c, q, 20 - i * 2, .40f - t * .16f); } return true;
            case "Hedge":     // two metres of clipped hedge along x
            {
                const float L = 1.02f, W = .32f, H = .62f; b.Box("Hedge", -L, L, 0, H, -W, W); if (lod > 0) return true;
                for (int i = 0; i < 54; i++) { float x = R(-L, L), k = R(0, 1); var n = k < .5f ? new Vector3(0, 1, 0) : new Vector3(0, .15f, i % 2 == 0 ? 1 : -1); var p = new Vector3(x, k < .5f ? H : R(.12f, H), k < .5f ? R(-W, W) : W * n.z); var up = Unit(Vector3.Cross(n, Dir())); float s = R(.24f, .36f); Card(b, "Leaf", p + n * .02f - up * (s / 2), up, n + Dir() * .5f, s, s, new Vector3(p.x * .8f, .2f, 0), new Vector3(1, 1, 1), p.y < .25f ? 2 : 0); }
                return true;
            }
        }
        return false;
    }

    /// Grass clump for the terrain: small separate tufts, each one whole picture out of eight, lit like the ground under them. lift is the ground's height above the terrain.
    public static void Tuft(MB b, string mat, int cards, float w, float h, float lift, int seed, float spread = 0)
    {
        if (spread <= 0) spread = .4f * w; rnd = new System.Random(seed); var up = new Vector3(0, 1, 0);
        for (int i = 0; i < cards; i++)
        {
            float a = R(0, 6.2832f), size = R(.6f, 1.15f), q = w * size / 2, t = h * size, u = rnd.Next(8) / 8f, u0 = u + .001f, u1 = u + .124f, d = spread * Mathf.Sqrt((i + .5f) / cards), f = i * 2.39996f; if (i % 2 == 0) (u0, u1) = (u1, u0);
            var s = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var o = new Vector3(Mathf.Cos(f) * d, lift - .008f, Mathf.Sin(f) * d); var lean = new Vector3(-s.z, 0, s.x) * R(-.35f, .35f) * t;
            b.Raw(mat, new[] { o - s * q, o + s * q, o + s * q + up * t + lean, o - s * q + up * t + lean }, new[] { up, up, up, up }, new[] { new Vector2(u0, .004f), new Vector2(u1, .004f), new Vector2(u1, .99f), new Vector2(u0, .99f) });
        }
    }
}
