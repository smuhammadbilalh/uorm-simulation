using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// The historic part of the campus: roads, water towers, courtyard buildings, the multipurpose hall, star lawn and monuments.
/// Positions come from the traced master plan; looks come from the aerial footage. Buildings and shared wall parts are in OldCampusParts.cs.
public static partial class OldCampusBuilder
{
    /// Door of the multipurpose hall in world space, for whoever links the interior. The way out is along HallOut.
    public static Vector3 HallDoor, HallOut;

    const float South = 189;                       // the old grid is turned about nine degrees
    static Transform root;
    static System.Random rnd;
    static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
    static Vector3 W(float x, float y) => CampusBuilder.W(x, y);

    class Road { public string name; public List<Vector3> path; public float half, y; }
    static readonly List<Road> roads = new();
    static readonly List<(Matrix4x4 inv, float x, float z)> solids = new();     // building footprints
    static readonly List<Vector3> courtTrees = new();
    static Vector3 junction;

    public static void Build(Transform campus)
    {
        rnd = new System.Random(1885); roads.Clear(); solids.Clear(); courtTrees.Clear();
        root = new GameObject("Old campus").transform; root.SetParent(campus, false);
        Materials(); Roads(); StarLawn();
        WaterTower(W(766, 606)); SecondTank(W(1250, 718));
        Complex("Old courtyard building", W(815, 222), South, 96, 54, 8, 3, 5.6f, "BrickDark");
        LargeComplex();
        Complex("Old row building", W(746, 480), South, 78, 50, 7, 3, 5.2f, "Brick");
        Complex("Old small court", W(583, 550), South, 30, 38, 7, 1, 5.2f, "BrickDark");
        Complex("Old west building", W(652, 553), South, 34, 50, 7, 1, 5.4f, "Brick");
        ThreeStorey(W(581, 495)); CreamBlocks(); Hall(W(1068, 345));
        Monument(W(812, 630)); Rocket(W(886, 636)); Centenary(W(861, 680));
        Greenery();
    }

    static void Materials()
    {
        Color C(float r, float g, float b) => new(r, g, b);
        Kit.Add("OldAsphalt", "asphalt", 3.4f, 3.4f, .08f, C(1.35f, 1.3f, 1.24f)); Kit.Add("OldDirt", "dirt", 3, 3, .03f, C(.95f, .92f, .86f)); Kit.Add("OldPath", "paver", 2.4f, 1.6f, .1f, C(.72f, .66f, .58f));
        Kit.Add("OldLawn", "grass", 3.4f, 3.4f, .04f, C(1.35f, 1.12f, .85f)); Kit.Add("OldRed", "brick", 1.84f, 1.8f, .16f, C(.74f, .52f, .48f)); Kit.Add("OldTrim", "plaster", 2, 2, .14f, C(.47f, .15f, .12f));
        Kit.Add("OldLime", "plaster", 1.7f, 2.3f, .08f, C(.74f, .70f, .62f)); Kit.Add("OldWhite", "plaster", 2, 2, .12f, C(.88f, .87f, .83f)); Kit.Add("OldRoof", "dirt", 4, 4, .04f, C(.86f, .72f, .66f));
        Kit.Add("OldTile", "brick", 1.2f, 2.4f, .1f, C(.72f, .5f, .46f)); Kit.Add("OldPink", "brick", 1.84f, 1.8f, .1f, C(1.12f, 1.12f, 1.08f)); Kit.Add("OldConcrete", "plaster", 3, 3, .08f, C(.55f, .54f, .51f));
        Kit.Add("OldPebble", "dirt", 1.1f, 1.1f, .1f, C(1.5f, 1.65f, 1.9f)); Kit.Add("OldRedTile", null, 1, 1, .6f, C(.55f, .03f, .05f)); Kit.Add("OldNavy", null, 1, 1, .3f, C(.10f, .10f, .33f)); Kit.Add("OldRocket", "plaster", 2, 2, .3f, C(.22f, .60f, .66f));
        Kit.Add("OldGold", null, 1, 1, .15f, C(.72f, .53f, .22f)); Kit.Add("OldRose", null, 1, 1, .15f, C(.80f, .38f, .60f)); Kit.Add("OldGreen", null, 1, 1, .15f, C(.03f, .42f, .33f)); Kit.Add("OldInk", null, 1, 1, .2f, C(.08f, .10f, .12f));
    }

    // ---------------------------------------------------------------- roads

    static float ToPath(Vector3 p, List<Vector3> path)
    {
        float best = 1e9f;
        for (int i = 0; i < path.Count - 1; i++)
        {
            var d = path[i + 1] - path[i]; float t = Mathf.Clamp01(Vector3.Dot(p - path[i], d) / Mathf.Max(d.sqrMagnitude, 1e-4f));
            best = Mathf.Min(best, new Vector2(p.x - path[i].x - d.x * t, p.z - path[i].z - d.z * t).magnitude);
        }
        return best;
    }

    static Road Add(string name, float half, float y, params Vector3[] keys) { var r = new Road { name = name, half = half, y = y, path = CampusBuilder.Smooth(keys) }; roads.Add(r); return r; }
    static Vector3 Side(List<Vector3> p, int i) { var d = (p[Mathf.Min(i + 1, p.Count - 1)] - p[Mathf.Max(i - 1, 0)]).normalized; return new(d.z, 0, -d.x); }

    static void Roads()
    {
        var b = new MB(); Vector3 end = W(770, 655), dir = (end - W(730, 700)).normalized, side = new(dir.z, 0, -dir.x);
        var west = Add("west", 4, .055f, W(748, 641), W(673, 625), W(607, 608), W(540, 606), W(405, 600), W(300, 600));
        var north = Add("north", 4, .052f, W(790, 628), W(799, 598), W(815, 515), W(832, 432), W(841, 370), W(851, 290));
        var ring = Add("ring", 3.3f, .048f, W(800, 648), W(873, 663), W(911, 668), W(957, 677), W(998, 687), W(1040, 688), W(1062, 675), W(1073, 648), W(1094, 557), W(1115, 465), W(1136, 348),
            W(1141, 292), W(1119, 261), W(1060, 219), W(1019, 213), W(915, 190), W(832, 173), W(740, 152), W(702, 150), W(686, 166), W(677, 248), W(648, 357), W(638, 432), W(623, 515), W(608, 605));
        Add("lawn lane", 2.6f, .044f, W(677, 250), W(765, 268), W(851, 290)); Add("cream lane", 2.6f, .042f, W(912, 668), W(928, 590), W(944, 494));

        // open junction at the end of the boulevard, fanned out to every road mouth
        junction = new(107, 0, 366); var rim = new List<Vector3> { end + side * 9.1f - dir * .3f, end - side * 9.1f - dir * .3f };
        foreach (var r in new[] { west, north, ring })
        {
            var s = Side(r.path, 0) * r.half; var q = (r.path[1] - r.path[0]).normalized * .3f;
            rim.Add(r.path[0] + s); rim.Add(r.path[0] - s); rim.Add(r.path[0] + q + s); rim.Add(r.path[0] + q - s);
        }
        rim = rim.OrderBy(p => Mathf.Atan2(p.z - junction.z, p.x - junction.x)).ToList(); var up = Vector3.up * .046f;
        for (int i = 0; i < rim.Count; i++) b.Poly("OldAsphalt", Vector3.up, junction + up, rim[i] + up, rim[(i + 1) % rim.Count] + up);
        void Corner(Vector3 p, Vector3 q) => b.Ribbon("Kerb", new[] { p, q }, -.13f, .13f, .18f, .18f);
        Vector3 Mouth(Road r, int s) => r.path[0] + Side(r.path, 0) * (s * (r.half + .13f));
        Corner(end - side * 9.15f, Mouth(west, -1)); Corner(Mouth(west, 1), Mouth(north, -1)); Corner(Mouth(north, 1), Mouth(ring, -1)); Corner(Mouth(ring, 1), end + side * 9.15f);

        foreach (var r in roads)
        {
            b.Ribbon("OldAsphalt", r.path, -r.half, r.half, r.y);
            bool main = r == north || r == west;
            foreach (int s in new[] { -1, 1 })
            {
                // uneven dirt shoulder: the worn edge of the old roads
                Vector3 Edge(int i, bool outer) => r.path[i] + Side(r.path, i) * (s * (r.half + (outer ? .55f + 1.1f * Mathf.PerlinNoise(i * .37f + s * 5, r.half * 9 + 3) : -.35f))) + Vector3.up * .025f;
                Vector3 Step(int j, bool outer) => j % 2 == 0 ? Edge(j / 2, outer) : (Edge(j / 2, outer) + Edge(j / 2 + 1, outer)) / 2;       // half steps, so mouths open close to their true width
                for (int j = 0; j < r.path.Count * 2 - 2; j++)
                {
                    var q = new[] { Step(j, false), Step(j + 1, false), Step(j + 1, true), Step(j, true) }; if (!q.Any(p => GroundsBuilder.OnRoad(p, .1f))) b.Poly("OldDirt", Vector3.up, q);
                }
                // kerb, left out wherever another road joins
                float off = s * (r.half + .13f), high = main ? .18f : .13f; var run = new List<Vector3>();
                void Flush() { if (run.Count > 1) b.Ribbon(main ? "Kerb" : "BrickDark", run, -.12f, .12f, high, high); run.Clear(); }
                Vector3 Line(int i) => r.path[i] + Side(r.path, i) * off;
                for (int j = 0; j < r.path.Count * 2 - 1; j++)
                {
                    var p = j % 2 == 0 ? Line(j / 2) : (Line(j / 2) + Line(j / 2 + 1)) / 2; bool parking = r == north && s < 0 && p.z > W(0, 632).z && p.z < W(0, 530).z;
                    if (parking || GroundsBuilder.OnRoad(p, .5f) || roads.Any(o => o != r && ToPath(p, o.path) < o.half + 1)) Flush(); else run.Add(p);
                }
                Flush();
                if (main) b.Ribbon("RoadYellow", r.path, s * (r.half - .3f) - .05f, s * (r.half - .3f) + .05f, r.y + .014f);
            }
            if (main) for (int i = 1; i < r.path.Count - 1; i += 2) b.Ribbon("RoadWhite", new[] { r.path[i], Vector3.Lerp(r.path[i], r.path[i + 1], .7f) }, -.07f, .07f, r.y + .014f);
        }
        // short aprons from the ring road down to the slightly lower outer roads that meet it
        foreach (var (at, to, low) in new[] { (W(921, 671), W(909, 790), .038f), (W(1070, 655), W(1130, 671), .026f), (W(679, 228), W(640, 221), .032f) })
        {
            var d = (to - at).normalized; var s = new Vector3(d.z, 0, -d.x) * 3.5f; Vector3 a = at + d * (ring.half - .8f), m = at + d * (ring.half + .3f), z = at + d * (ring.half + 4), hi = Vector3.up * .044f, lo = Vector3.up * (low + .004f);
            b.Poly("OldAsphalt", Vector3.up, a - s + hi, a + s + hi, m + s + hi, m - s + hi); b.Poly("OldAsphalt", Vector3.up, m - s + hi, m + s + hi, z + s + lo, z - s + lo);
        }
        // parking strip on the tower side of the north road, as filmed
        var park = north.path.Where(p => p.z > W(0, 630).z && p.z < W(0, 534).z).ToList(); b.Ribbon("OldAsphalt", park, -9.3f, -3.9f, .049f); b.Ribbon("BrickDark", park, -9.55f, -9.3f, .13f, .13f);
        for (int i = 0; i < park.Count - 1; i++) { var s = Side(park, i); var d = new Vector3(-s.z, 0, s.x); b.Ribbon("RoadWhite", new[] { park[i] - s * 4.2f, park[i] - s * 9f + d * 1.6f }, -.05f, .05f, .064f); }
        // zebra crossing and hatched island at the west arm
        var wd = (west.path[1] - west.path[0]).normalized; var ws = Side(west.path, 0);
        for (int i = 0; i < 8; i++) { var p = west.path[0] + wd * 3 + ws * (-3.4f + i * .97f); b.Ribbon("RoadWhite", new[] { p, p + wd * 2.6f }, -.25f, .25f, .073f); }
        for (int i = 0; i < 7; i++) { var p = junction + new Vector3(-4 + i * 1.2f, 0, 2 - i * .3f); b.Ribbon("RoadYellow", new[] { p, p + new Vector3(1.2f, 0, 1.4f + i * .35f) }, -.08f, .08f, .062f); }
        b.Make("Old roads", root);
        foreach (var r in roads) for (int i = 0; i < r.path.Count; i += 2) CampusBuilder.keepOut.Add(new(r.path[i].x, r.path[i].z, r.half + 5));
        CampusBuilder.keepOut.Add(new(junction.x, junction.z, 24));
    }

    static void StarLawn()
    {
        var o = Site("Star lawn", W(750, 345), 0, 0, 0); var b = new MB(); Vector3 c = o.position; Vector3 P(float x, float y) => W(x, y) - c;
        b.Poly("OldLawn", Vector3.up, new[] { P(686, 260), P(845, 298), P(831, 415), P(822, 434), P(646, 428), P(655, 357) }.Select(p => p + Vector3.up * .03f).ToArray());
        foreach (var e in new[] { P(690, 263), P(768, 271), P(845, 296), P(836, 366), P(790, 432), P(730, 431), P(646, 402), P(661, 330) })
        {
            var p = new[] { e.normalized * 4.2f, e * .5f, e }; b.Ribbon("OldPath", p, -1.1f, 1.1f, .07f); b.Ribbon("BrickDark", p, -1.25f, -1.1f, .11f, .11f); b.Ribbon("BrickDark", p, 1.1f, 1.25f, .11f, .11f);
        }
        b.Disc("OldPath", 5.4f, .12f, 32); b.Cyl("OldWhite", 0, 0, 0, .5f, 2.2f, 2.2f, 24); b.Disc("OldLawn", 2.2f, .5f, 24);
        b.Make("Old star lawn", o); CampusBuilder.keepOut.Add(new(c.x, c.z, 66));
        CampusBuilder.Info(o, "Old campus", "The older part of the campus: red-brick courtyard buildings, tree-lined roads and a wide lawn crossed by paths that meet in the middle.", W(741, 424), 9);
    }

    // ---------------------------------------------------------------- landmarks

    static void WaterTower(Vector3 pos)
    {
        var o = Site("Water tower", pos, South - 90, 3.6f, 3.6f); var b = new MB();
        b.Prism("OldLime", 0, 0, 0, .5f, 3.5f, 8); b.Prism("OldWhite", 0, 0, .5f, 4.4f, 3.3f, 8); b.Prism("OldWhite", 0, 0, 4.4f, 4.7f, 3.5f, 8);
        b.Prism("OldTrim", 0, 0, 4.7f, 9.4f, 1.1f, 8); b.Prism("OldRed", 0, 0, 9.4f, 11.6f, 3.15f, 8); b.Prism("OldTrim", 0, 0, 11.5f, 11.8f, 3.45f, 8);
        b.Prism("OldRed", 0, 0, 11.8f, 16.2f, 3.35f, 8); b.Prism("OldWhite", 0, 0, 16.2f, 16.6f, 3.65f, 8);
        for (int k = 0; k < 8; k++)
        {
            b.m = CampusBuilder.Turn(k * 45);
            if (k == 0) Door(b, 0, 3.05f, 1.2f, 2.5f); else if (k % 2 == 0) b.Window(0, 2, 3.05f, .8f, 1.1f, false, "DarkFrame", .08f);
            b.Box("OldRed", -1.1f, 1.1f, 4.7f, 5.5f, 2.5f, 2.8f); b.Box("OldRed", -1.1f, 1.1f, 8.3f, 9.4f, 2.5f, 2.8f); b.Box("OldWhite", -.09f, .09f, 5.5f, 8.3f, 2.55f, 2.75f);
            b.Box("OldWhite", -.75f, .75f, 17.1f, 17.7f, 3.1f, 3.35f);
            b.m = CampusBuilder.Turn(k * 45 + 22.5f);                               // white ribs on the eight corners
            b.Box("OldWhite", -.27f, .27f, 4.7f, 9.4f, 2.55f, 3.25f); b.Box("OldWhite", -.27f, .27f, 11.8f, 17.7f, 3.05f, 3.75f);
        }
        b.m = Matrix4x4.identity; foreach (int s in new[] { -1, 1 }) b.Box("OldConcrete", s * 1.4f - .15f, s * 1.4f + .15f, 16.6f, 18.5f, -.6f, .6f);
        b.Box("OldWhite", -3.4f, 2.4f, 18.5f, 18.85f, -1.3f, 1.3f);
        for (int i = 0; i < 38; i++) b.Box("BlackMetal", 1.9f, 2.4f, 4.8f + i * .3f, 4.84f + i * .3f, -3.45f, -3.4f);
        foreach (float x in new[] { 1.9f, 2.4f }) b.Box("BlackMetal", x - .03f, x + .03f, 4.7f, 16.4f, -3.47f, -3.4f);
        b.Make("Old water tower", o);
        CampusBuilder.Info(o, "Water tower", "An eight-sided water tower in red brick and white, standing at the entrance to the old campus.", W(785, 640), 21);
    }

    static void SecondTank(Vector3 pos)
    {
        var o = Site("Overhead water tank", pos, South, 5, 5); var b = new MB();
        for (int k = 0; k < 6; k++)
        {
            b.m = CampusBuilder.Turn(k * 60); b.Box("OldConcrete", -.28f, .28f, 0, 13, 2.9f, 3.45f);
            b.m = CampusBuilder.Turn(k * 60 + 30); foreach (float y in new[] { 4.2f, 8.4f, 12.6f }) b.Box("OldConcrete", -1.6f, 1.6f, y, y + .4f, 2.55f, 2.95f);
        }
        b.m = Matrix4x4.identity; b.Cyl("OldConcrete", 0, 0, 13, 13.8f, 3.4f, 4.3f, 24); b.Cyl("OldWhite", 0, 0, 13.8f, 17.2f, 4.3f, 4.3f, 24); b.Cyl("OldConcrete", 0, 0, 17.2f, 17.8f, 4.5f, .4f, 24); b.Cyl("OldConcrete", 0, 0, 0, 13.6f, .22f, .22f, 8);
        b.Make("Old water tank", o);
    }

    static void Monument(Vector3 pos)
    {
        var o = Site("Twin-curved monument", pos, South, 4.5f, 3); var b = new MB(); const int N = 14; const float H = 9.4f;
        b.Box("OldWhite", -4.4f, 4.4f, 0, .35f, -2.6f, 2.6f);
        foreach (int s in new[] { -1, 1 })
        {
            b.Box("OldTrim", s * 2.7f - 1.2f, s * 2.7f + 1.2f, .35f, 1, -1.3f, 1.3f);
            Vector3[] Ring(int i)
            {
                float t = i / (float)N, k = 1 - t, c = s * (.62f + 2.1f * k * k * k + .18f * t * t), w = .28f + .62f * k * k, d = .3f + .65f * k, y = .9f + H * t;
                return new Vector3[] { new(c - w, y, d), new(c + w, y, d), new(c + w, y, -d), new(c - w, y, -d) };
            }
            for (int i = 0; i < N; i++)
            {
                var p = Ring(i); var q = Ring(i + 1); var mid = (p[0] + p[2]) / 2;
                for (int j = 0; j < 4; j++) { int n = (j + 1) % 4; b.Poly("OldWhite", (p[j] + p[n]) / 2 - mid, p[j], p[n], q[n], q[j]); }
            }
            b.Poly("OldWhite", Vector3.up, Ring(N));
        }
        b.Make("Old twin monument", o);
    }

    static void Rocket(Vector3 pos)
    {
        var o = Site("Blue column monument", pos, South, 5, 5); var b = new MB();
        b.Prism("OldNavy", 0, 0, 0, .3f, 3, 6); b.Prism("OldNavy", 0, 0, .3f, .6f, 2.1f, 6); b.Prism("OldRocket", 0, 0, .6f, 1.25f, 1.15f, 12);
        b.Cyl("OldRocket", 0, 0, 1.25f, 4.4f, .92f, .92f, 20); b.Cyl("OldRocket", 0, 0, 2.2f, 2.35f, .98f, .98f, 20); b.Cyl("OldRocket", 0, 0, 4.4f, 5.3f, .92f, .5f, 20); b.Cyl("OldRocket", 0, 0, 5.3f, 8.8f, .5f, .5f, 18); b.Cyl("OldRocket", 0, 0, 8.8f, 10.4f, .5f, .04f, 18);
        // low white wall that comes to a point in front of the plinth, open at the back
        b.Ribbon("OldWhite", new Vector3[] { new(-13, 0, -2), new(-.6f, 0, 4.6f) }, -.2f, .2f, .5f, .5f); b.Ribbon("OldWhite", new Vector3[] { new(.6f, 0, 4.6f), new(12, 0, .5f) }, -.2f, .2f, .5f, .5f); b.Box("OldWhite", -.7f, .7f, 0, .6f, 4.35f, 4.85f);
        b.Make("Old blue monument", o);
    }

    /// Spectator terraces facing the sports ground, with the centenary letters lying on sloped beds.
    static void Centenary(Vector3 pos)
    {
        var o = Site("Centenary terraces", pos, 191, 28, 6); var b = new MB(); const float back = -5.2f;
        void Steps(float x0, float x1)
        {
            for (int i = 0; i < 4; i++) { float to = i == 3 ? back : -(i + 1) * 1.25f, h = (i + 1) * .42f; b.Box(i == 0 ? "OldTrim" : "OldWhite", x0, x1, i * .42f, h, back, -i * 1.25f); b.Box("OldPath", x0, x1, h, h + .02f, to, -i * 1.25f - .03f); }
            b.Box("OldWhite", x0, x1, 0, 2.1f, back - .4f, back);
        }
        void Bed(float x0, float x1)
        {
            for (int r = 0; r < 2; r++)
            {
                float z0 = -r * 2.4f, z1 = z0 - 2.4f, y0 = .4f + r * .8f, y1 = y0 + .45f;
                b.Box("OldWhite", x0, x1, 0, y0, z0 - .3f, z0); b.Poly("OldPebble", Vector3.up, new(x0, y0, z0 - .3f), new(x1, y0, z0 - .3f), new(x1, y1, z1), new(x0, y1, z1));
                foreach (float e in new[] { x0, x1 }) b.Poly("OldWhite", e == x0 ? Vector3.left : Vector3.right, new(e, 0, z0 - .3f), new(e, y0, z0 - .3f), new(e, y1, z1), new(e, 0, z1));
            }
            b.Box("OldWhite", x0, x1, 0, 2.1f, back - .4f, -4.8f);
        }
        void Row(int r, float left, string text, string mat, float size) { Text(b, Matrix4x4.TRS(new(left, .43f + r * .8f, -.5f - r * 2.4f), Quaternion.Euler(-78, 0, 0), Vector3.one), text, mat, "OldWhite", size, .3f, .26f); b.m = Matrix4x4.identity; }
        // seen from the field, left is +x
        Bed(16, 27); Row(1, 25.4f, "PROUD", "OldRose", 1.6f);
        Steps(8.5f, 11); Steps(3.5f, 7.6f); Bed(-24, 3.5f); Steps(-27.5f, -24);
        float at = 3; foreach (var (t, m) in new[] { ("CELEBRATING", "OldGold"), ("100", "OldRose"), ("YEARS", "OldGreen") }) { Row(1, at, t, m, 1.24f); at -= Pitch(1.24f) * (t.Length + .5f); }
        Row(0, -2.6f, "1912", "OldGreen", 1.5f); Row(0, -2.6f - Pitch(1.5f) * 4, "-2012", "OldRose", 1.5f);
        // grass bank behind
        foreach (var (x0, x1) in new[] { (27f, 16f), (11f, 8.5f), (7.6f, -27.5f) }) b.Poly("OldLawn", Vector3.up, new(x0, 2, back - .4f), new(x1, 2, back - .4f), new(x1, 0, back - 4.6f), new(x0, 0, back - 4.6f));
        b.Make("Old centenary terraces", o);
    }

    // ---------------------------------------------------------------- trees and lamps

    static readonly List<Vector3> boulevard = new() { W(715, 740), W(712, 760), W(730, 700), W(770, 655) };
    static bool Clear(Vector3 p, float r)
    {
        if (CampusBuilder.NearRoad(p) < 15 + r || ToPath(p, boulevard) < 13 + r || (p - junction).magnitude < 17 + r) return false;
        if (GroundsBuilder.OnRoad(p, r + 1.9f) || roads.Any(o => ToPath(p, o.path) < o.half + r)) return false;      // 1.9 m more also clears the outer footpaths
        return !solids.Any(s => { var q = s.inv.MultiplyPoint3x4(p); return Mathf.Abs(q.x) < s.x + r && Mathf.Abs(q.z) < s.z + r; });
    }

    static void Greenery()
    {
        var o = new GameObject("Old campus trees").transform; o.SetParent(root, false); var lime = new MB(); var placed = new List<Vector3>();
        void Tree(string kind, Vector3 p, float scale, float gap = 5)
        {
            if (placed.Any(q => (q - p).sqrMagnitude < gap * gap)) return; placed.Add(p);
            CampusBuilder.Put(CampusBuilder.Plant(kind), p, R(0, 360), o, scale); if (kind != "Eucalyptus") lime.Cyl("OldWhite", p.x, p.z, 0, 1.05f, .31f * scale, .29f * scale, 9);   // lime-washed trunk foot
        }
        foreach (var r in roads)
        {
            float run = 0, next = 9; int k = 0; bool main = r.name is "north" or "west";
            for (int i = 1; i < r.path.Count; i++)
            {
                run += (r.path[i] - r.path[i - 1]).magnitude; if (run < next) continue; next = run + (main ? 11 : 20); k++;
                foreach (int s in new[] { -1, 1 })
                {
                    bool parked = r.name == "north" && s < 0 && r.path[i].z < W(0, 530).z; var p = r.path[i] + Side(r.path, i) * (s * (r.half + (parked ? 7.6f : 2.6f) + R(0, .8f)));
                    if (Clear(p, 1.6f)) Tree(k % 5 == 4 ? "Eucalyptus" : (k + s) % 3 == 0 ? "Tree2" : "Tree1", p, R(1.25f, 1.75f));
                }
            }
        }
        // old trees round the tower lawn, along the terraces and on the open ground
        foreach (var (x, y, s) in new[] { (738, 612, 1.9f), (722, 606, 2f), (706, 596, 1.8f), (747, 588, 1.6f), (724, 582, 1.9f), (750, 628, 1.2f), (695, 575, 1.7f), (828, 640, 1.5f), (842, 643, 1.4f), (858, 646, 1.5f), (872, 648, 1.3f), (900, 650, 1.4f), (845, 575, 1.7f), (880, 570, 1.8f), (900, 590, 1.6f), (1030, 430, 1.6f), (1100, 425, 1.5f), (1000, 480, 1.8f), (1050, 470, 1.7f) })
        { var p = W(x, y); if (Clear(p, 1)) Tree("Tree1", p, s); }
        foreach (var p in courtTrees) Tree(R(0, 1) < .5f ? "Tree1" : "Tree2", p, R(.9f, 1.2f), 2);
        // rounded shrubs beside the star paths
        var c = W(750, 345); for (int i = 0; i < 24; i++) { var p = c + CampusBuilder.Polar(i % 2 == 0 ? 24 : 40, i * 15 + 7); if (Clear(p, 2)) CampusBuilder.Put(CampusBuilder.Plant("Shrub"), p, R(0, 360), o, 1.5f); }
        lime.Make("Old tree feet", o, false);

        var l = new MB(); l.Cyl("OldWhite", 0, 0, 0, .5f, .17f, .13f, 8); l.Cyl("BlackMetal", 0, 0, .5f, 4.6f, .06f, .045f, 8); l.Box("BlackMetal", -.02f, .02f, 4.56f, 4.62f, 0, .8f); l.Cyl("BlackMetal", 0, .8f, 4.42f, 4.6f, .3f, .06f, 10); l.Cyl("LampGlow", 0, .8f, 4.22f, 4.42f, .1f, .13f, 8);
        var g = l.Make("Old lamp post", null, false); var pf = PrefabUtility.SaveAsPrefabAsset(g, "Assets/Generated/Prefabs/OldLamp.prefab"); Object.DestroyImmediate(g);
        foreach (var r in roads)
        {
            float run = 0, next = 14; int s = 1;
            for (int i = 1; i < r.path.Count; i++)
            {
                run += (r.path[i] - r.path[i - 1]).magnitude; if (run < next) continue; next = run + 34; s = r.name == "north" ? 1 : -s;
                var side = Side(r.path, i) * s; var p = r.path[i] + side * (r.half + .9f); if (Clear(p, .7f)) CampusBuilder.Put(pf, p, CampusBuilder.Yaw(-side), o);
            }
        }
    }
}
