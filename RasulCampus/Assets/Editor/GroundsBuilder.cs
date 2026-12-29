using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static CampusBuilder;

/// Outer campus: side roads, open ground, courtyard blocks, small houses, boundary wall and everything beside the gate and boulevard.
/// The sports side is in GroundsSports.cs; shapes shared by several places are in GroundsParts.cs.
public static partial class GroundsBuilder
{
    const float Tilt = 11.9f;      // the sports side and the blocks on the right are turned this much on the model
    static Transform root;
    static System.Random rnd;
    static float Rn(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

    // ---------------------------------------------------------------- layout shared with the rest of the app

    static readonly Vector3 ToGarden = (Garden - Cross).normalized, ToAdmin = (Admin - Cross).normalized, South = (W(655, 1040) - Cross).normalized, North = (W(712, 760) - Cross).normalized;
    static readonly List<Vector3> BoulevardSouth = Smooth(W(625, 1165) + Vector3.forward * 9, W(637, 1090), W(655, 1030), Cross + South * 13),
        BoulevardNorth = Smooth(Cross + North * 13, W(712, 760), W(730, 700), W(770, 655)), AdminAvenue = Smooth(Cross + ToAdmin * 13, Admin - ToAdmin * 34);
    static readonly Vector3 WallStart = new(-27.3f, 0, -6.5f), WallEnd = W(400, 1130), WallWay = (WallEnd - WallStart).normalized, Inward = new(WallWay.z, 0, -WallWay.x);
    static readonly Matrix4x4 GateSide = Matrix4x4.TRS(WallStart, Quaternion.Euler(0, Yaw(Inward), 0), Vector3.one);   // x runs back towards the gate, z into the campus
    static readonly Vector3 AdminFront = (Garden - Admin).normalized, AdminRight = new(AdminFront.z, 0, -AdminFront.x);
    static Vector3 AdminAt(float x, float z, float y = 0) => Admin + AdminRight * x + AdminFront * z + Vector3.up * y;
    public static readonly Vector3 OpenGround = W(804, 800);
    const float OpenYaw = 5, OpenX = 45, OpenZ = 76;

    static readonly Vector3[] RightRoad = { W(906, 885), W(1010, 903), W(1128, 925), W(1158, 908), W(1166, 880), W(1183, 780), W(1200, 690), W(1240, 540), W(1290, 320), W(1328, 140) };
    static readonly Vector3[] CrossRoad = { AdminAt(37, 28), AdminAt(50, 28), W(909, 790), W(921, 671) };
    static readonly Vector3[] LeftRoad = { W(217, 1050), W(252, 860), W(300, 600), W(352, 370), W(395, 172) };
    static readonly Vector3[] TopRoad = { W(305, 155), W(395, 172), W(560, 200), W(640, 221), W(679, 228) };
    static readonly Vector3[] SouthRoad = { AdminAt(-37, 28), AdminAt(-43, 28), W(873, 1020), W(856, 1034) };
    static readonly Vector3[] LinkRoad = { W(1070, 655), W(1130, 671), W(1199, 692) };
    // these two belong to the old campus; they are used here only to leave the kerbs open where my roads meet them
    static readonly Vector3[] OldWest = { W(748, 641), W(673, 625), W(607, 608), W(540, 606), W(405, 600), W(300, 600) },
        OldRing = { W(873, 663), W(911, 668), W(957, 677), W(998, 687), W(1040, 688), W(1062, 675), W(1073, 648), W(1094, 557), W(1060, 219), W(832, 173), W(740, 152), W(702, 150), W(686, 166), W(677, 248), W(648, 357) };

    /// Twelve free places beside roads for cars, and the way each car faces.
    public static Vector3[] ParkingSpots => Spots().Select(s => s.at).ToArray();
    public static float[] ParkingYaws => Spots().Select(s => s.yaw).ToArray();

    static List<(Vector3 at, float yaw)> Spots()
    {
        var o = new List<(Vector3, float)>(); float gate = Yaw(Inward);
        Vector3 G(float x, float z) => GateSide.MultiplyPoint3x4(new Vector3(x, .05f, z));
        foreach (float x in new[] { -28.7f, -33.9f, -39.1f }) o.Add((G(x, 19.4f), gate + 180));                                    // open bays near the gate
        o.Add((new Vector3(-17.4f, .05f, 66), -90)); o.Add((new Vector3(-17.4f, .05f, 71), -90));                                // forecourt of the building near the gate
        var (p, d) = At(BoulevardSouth, 62); o.Add((p - Right(d) * 7.7f + Vector3.up * .05f, Yaw(d)));                             // kerb side of the boulevard, inbound (left-hand traffic)
        o.Add((Garden + Polar(63.4f, 40) + Vector3.up * .06f, Yaw(Polar(1, 130))));                                                // ring road of the garden
        o.Add((AdminAt(-22, 26.5f, .12f), Yaw(AdminFront) + 180));                                                                 // forecourt of the Administration Block
        foreach (var (road, at) in new[] { (RightRoad, W(1040, 908)), (RightRoad, W(1180, 800)), (CrossRoad, W(911, 735)), (LeftRoad, W(250, 870)) })
        { var path = Fine(road); var (q, e) = At(path, Along(path, at)); o.Add((q - Right(e) * 2.35f + Vector3.up * .05f, Yaw(e))); }
        return o;
    }

    /// Six routes for people on foot: garden ring, garden paths, both boulevard footpaths, the Administration avenue, and between the two academic plazas.
    public static Vector3[][] WalkPaths
    {
        get
        {
            float A(Vector3 p) => Mathf.Repeat(Mathf.Atan2(p.z - Garden.z, p.x - Garden.x) * Mathf.Rad2Deg, 360);
            Vector3 P(float r, float deg, float y) => Garden + Polar(r, deg) + Vector3.up * y;
            List<Vector3> Beside(List<Vector3> path, float off, float from, float to) { var l = new List<Vector3>(); for (float s = from; s < to; s += 8) { var (q, d) = At(path, s); l.Add(q + Right(d) * off + Vector3.up * .2f); } return l; }
            float entry = A(Cross), a = A(BlockA), b = A(BlockB);
            var ring = Enumerable.Range(0, 37).Select(i => P(57.6f, entry + i * 10, .06f)).ToArray();
            // along one curved path, half way round the fountain, and out along the opposite path
            var curl = Smooth(Polar(55, entry), Polar(46, entry + 12), Polar(35, entry + 20), Polar(24, entry + 17), Polar(13.5f, entry)).Select(q => Garden + q + Vector3.up * .14f).ToList();
            var inner = new List<Vector3>(curl); for (int i = 1; i < 6; i++) inner.Add(P(12.3f, entry + i * 30, .14f));
            for (int i = curl.Count - 1; i >= 0; i--) inner.Add(new Vector3(2 * Garden.x - curl[i].x, .14f, 2 * Garden.z - curl[i].z));
            var fa = (Garden - BlockA).normalized; var fb = (Garden - BlockB).normalized; var plazas = new List<Vector3>();
            foreach (var (x, z) in new[] { (-15f, 32f), (0, 33), (0, 37.5f) }) plazas.Add(BlockA + Right(fa) * x + fa * z + Vector3.up * .1f);
            for (int i = 0; i <= 6; i++) plazas.Add(P(62, Mathf.Lerp(a, b, i / 6f), .06f));
            foreach (var (x, z) in new[] { (0f, 37.5f), (0, 33), (15, 32) }) plazas.Add(BlockB + Right(fb) * x + fb * z + Vector3.up * .1f);
            var admin = Beside(AdminAvenue, -10.7f, 2, Length(AdminAvenue) - 3); admin.Add(AdminAt(10.7f, 32, .12f)); admin.Add(AdminAt(12, 24, .12f));
            return new[] { ring, inner.ToArray(), Beside(BoulevardSouth, -10.7f, 6, Length(BoulevardSouth) - 2).ToArray(), Beside(BoulevardNorth, 10.7f, 2, Length(BoulevardNorth) - 6).ToArray(), admin.ToArray(), plazas.ToArray() };
        }
    }

    // ---------------------------------------------------------------- small helpers

    static Vector3 Right(Vector3 d) => new(d.z, 0, -d.x);
    static float Length(List<Vector3> p) { float l = 0; for (int i = 1; i < p.Count; i++) l += (p[i] - p[i - 1]).magnitude; return l; }
    static (Vector3 p, Vector3 d) At(List<Vector3> path, float s)
    {
        for (int i = 0; i < path.Count - 1; i++) { var v = path[i + 1] - path[i]; float l = v.magnitude; if (s <= l || i == path.Count - 2) return (path[i] + v.normalized * s, v.normalized); s -= l; }
        return (path[0], Vector3.forward);
    }
    /// The curve through these points, cut into even steps of about 2 m.
    static List<Vector3> Fine(Vector3[] k) { var a = Smooth(k); float l = Length(a); int n = Mathf.CeilToInt(l / 2); return Enumerable.Range(0, n + 1).Select(i => At(a, l * i / n).p).ToList(); }
    static float Distance(List<Vector3> path, Vector3 p)
    {
        float best = 1e9f;
        for (int i = 0; i < path.Count - 1; i++) { var v = path[i + 1] - path[i]; float t = Mathf.Clamp01(Vector3.Dot(p - path[i], v) / v.sqrMagnitude); best = Mathf.Min(best, (p - path[i] - v * t).magnitude); }
        return best;
    }
    static float Along(List<Vector3> path, Vector3 p)
    {
        float best = 1e9f, run = 0, at = 0;
        for (int i = 0; i < path.Count - 1; i++) { float d = (path[i] - p).magnitude; if (d < best) { best = d; at = run; } run += (path[i + 1] - path[i]).magnitude; }
        return at;
    }
    /// True on, or within the margin of, a road made here. Other builders can use it to keep trees and lamps off.
    public static bool OnRoad(Vector3 p, float margin) => new[] { RightRoad, CrossRoad, LeftRoad, TopRoad, SouthRoad, LinkRoad }.Any(r => Distance(Smooth(r), new Vector3(p.x, 0, p.z)) < 3.5f + margin);
    static void Keep(Vector3 p, float r) => keepOut.Add(new(p.x, p.z, r));
    static Matrix4x4 Frame(Vector3 p, float yaw) => Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);
    static Transform Group(string name) { var t = new GameObject(name).transform; t.SetParent(root, false); return t; }
    static void Place(GameObject g, Vector3 p, float yaw) { g.transform.localPosition = p; g.transform.localRotation = Quaternion.Euler(0, yaw, 0); }
    static GameObject Copy(GameObject g, Vector3 p, float yaw, Transform parent) { var c = UnityEngine.Object.Instantiate(g, parent); c.name = g.name; Place(c, p, yaw); return c; }
    /// Stops drawing a repeated object once it is only this share of the screen height.
    public static void Far(GameObject g, float share)
    { var l = g.AddComponent<LODGroup>(); l.SetLODs(new[] { new LOD(share, new Renderer[] { g.GetComponent<MeshRenderer>() }) }); l.RecalculateBounds(); }

    public static void Build(Transform campus)
    {
        rnd = new System.Random(77); root = new GameObject("Outer grounds").transform; root.SetParent(campus, false);
        GroundsTextures.Build();
        SideRoads(); DirtGround(); Sports(); CourtyardBlocks(); Houses(); Boundary(); GateSideParking(); Street(); PowerLine(); GardenSide();
    }

    // ---------------------------------------------------------------- roads

    static void SideRoads()
    {
        var b = new MB(); var all = new List<(List<Vector3> path, float half)>();
        var mine = new[] { RightRoad, CrossRoad, LeftRoad, TopRoad, SouthRoad, LinkRoad };
        foreach (var r in mine) all.Add((Fine(r), 3.5f));
        all.Add((Fine(OldWest), 4)); all.Add((Fine(OldRing), 3.3f));
        for (int k = 0; k < mine.Length; k++)
        {
            var path = all[k].path; float y = .041f - k * .003f;
            b.Ribbon("Asphalt", path, -3.5f, 3.5f, y);
            for (int i = 2; i < path.Count - 3; i += 5) if (all.Where((_, q) => q != k).All(o => Distance(o.path, path[i]) > 8)) b.Ribbon("RoadWhite", new[] { path[i], path[i + 1] }, -.07f, .07f, .06f);
            // kerbs stay open at junctions, entrances and road ends
            bool Open(Vector3 p) => all.Where((_, q) => q != k).Any(o => Distance(o.path, p) < o.half + 1.2f) || Entrances.Any(o => (p - o.p).magnitude < o.r);
            foreach (int s in new[] { -1, 1 })
            {
                Broken(b, "Kerb", path, s * 3.5f, s * 3.75f, .2f, Open);
                if (s > 0 && k < 3) Broken(b, "Paver", path, 3.75f, 5.35f, .19f, Open);       // one footpath
            }
            for (int i = 0; i < path.Count; i += 4) Keep(path[i], 8);
        }
        // ramps up to the paved forecourt of the Administration Block, so a car can cross it from road to road
        foreach (int s in new[] { -1, 1 }) b.Poly("Asphalt", Vector3.up, AdminAt(s * 30, 24.5f, .125f), AdminAt(s * 30, 31.5f, .125f), AdminAt(s * 37.5f, 31.5f, .046f), AdminAt(s * 37.5f, 24.5f, .046f));
        // turning places where the two southern roads stop
        foreach (var p in new[] { LeftRoad[0], SouthRoad[^1] }) { b.m = Matrix4x4.Translate(p); b.Disc("Asphalt", 9, .024f, 32); b.m = Matrix4x4.identity; Keep(p, 12); }
        b.Make("Grounds roads", root);
    }

    static readonly (Vector3 p, float r)[] Entrances = { (LeftRoad[0], 9.5f), (SouthRoad[^1], 9.5f), (RoadSide(CrossRoad, W(900, 795), -3.6f), 6.5f), (RoadSide(RightRoad, W(960, 895), -3.6f), 5) };
    /// Point beside a road, right of its direction when positive.
    static Vector3 RoadSide(Vector3[] road, Vector3 near, float off) { var p = Fine(road); var (q, d) = At(p, Along(p, near)); return q + Right(d) * off; }

    /// A raised strip that stops wherever `open` says so, with closed ends.
    static void Broken(MB b, string mat, List<Vector3> path, float o0, float o1, float y, Func<Vector3, bool> open)
    {
        int from = -1; float mid = (o0 + o1) / 2, lo = Mathf.Min(o0, o1), hi = Mathf.Max(o0, o1);
        void Flush(int to)
        {
            if (from >= 0 && to - from >= 1)
            {
                var run = path.GetRange(from, to - from + 1); b.Ribbon(mat, run, lo, hi, y, y);
                foreach (bool end in new[] { false, true })
                {
                    var p = end ? run[^1] : run[0]; var d = end ? run[^1] - run[^2] : run[0] - run[1]; var s = Right((end ? d : -d).normalized);
                    b.Poly(mat, d, p + s * lo, p + s * hi, p + s * hi + Vector3.up * y, p + s * lo + Vector3.up * y);
                }
            }
            from = -1;
        }
        for (int i = 0; i < path.Count; i++)
        {
            var d = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            if (open(path[i] + Right(d) * mid)) Flush(i - 1); else if (from < 0) from = i;
        }
        Flush(path.Count - 1);
    }

    // ---------------------------------------------------------------- open ground with the tent-pegging track

    static Vector3 Oval(float deg, float grow = 0)
    {
        float c = Mathf.Cos(deg * Mathf.Deg2Rad), s = Mathf.Sin(deg * Mathf.Deg2Rad); const float e = .72f;      // between an oval and a rectangle
        return new((OpenX + grow) * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), 0, (OpenZ + grow) * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e));
    }

    static void DirtGround()
    {
        var o = Group("Open ground"); Place(o.gameObject, OpenGround, OpenYaw);
        var b = new MB(); b.Poly("GroundsDirt", Vector3.up, Enumerable.Range(0, 120).Select(i => Oval(i * 3, 1.2f) + Vector3.up * .02f).ToArray());
        const float X0 = -2, X1 = 20, L = 64;                                 // ploughed track along the length of the ground
        b.Poly("GroundsTrack", Vector3.up, new(X0, .035f, -L), new(X1, .035f, -L), new(X1, .035f, L), new(X0, .035f, L));
        foreach (float x in new[] { X0, X1 }) b.Ribbon("RoadWhite", Enumerable.Range(0, 36).Select(i => new Vector3(x + .18f * Mathf.Sin(i * 1.7f), 0, Mathf.Lerp(-L, L, i / 35f))).ToList(), -.09f, .09f, .05f);   // chalk, slightly uneven
        // way in from the side road, which runs to the right of the ground
        var wayIn = o.InverseTransformPoint(RoadSide(CrossRoad, W(900, 795), -3.3f)); float wz = wayIn.z;
        b.Poly("GroundsDirt", Vector3.up, new(OpenX - 3, .024f, wz - 5), new(OpenX - 3, .024f, wz + 5), new(wayIn.x, .024f, wz + 6), new(wayIn.x, .024f, wz - 6));
        b.Make("Grounds dirt", o);

        // low white rail with four openings
        var r = new MB(); var path = Enumerable.Range(0, 721).Select(i => Oval(i / 2f)).ToList(); float len = Length(path); int posts = Mathf.RoundToInt(len / 4);
        bool Gap(Vector3 p) => (p.x > 0 && Mathf.Abs(p.z - wz) < 6) || (Mathf.Abs(p.z) > 40 && Mathf.Abs(p.x - 9) < 7) || (p.x < 0 && Mathf.Abs(p.z) < 5);
        for (int i = 0; i < posts; i++)
        {
            Vector3 p = At(path, len * i / posts).p, q = At(path, len * (i + 1) / posts).p; if (Gap(p)) continue;
            r.Cyl("GroundsFlagWhite", p.x, p.z, 0, .72f, .05f, .05f, 6); if (Gap(q)) continue;
            r.m = Frame(p, Yaw(q - p)); r.Box("GroundsFlagWhite", -.03f, .03f, .58f, .66f, 0, (q - p).magnitude); r.m = Matrix4x4.identity;
        }
        // tent pegs
        for (int i = 0; i < 4; i++) foreach (float x in new[] { X0 + 6, X1 - 6 }) { float z = -18 + i * 14; r.Box("GroundsPlank", x - .04f, x + .04f, 0, .32f, z - .015f, z + .015f); r.Box("GroundsFlagWhite", x - .041f, x + .041f, .24f, .325f, z - .017f, z + .017f); }
        r.Make("Grounds rail", o);

        GameObject flag = null;
        foreach (float x in new[] { X0 - .7f, X1 + .7f }) for (float z = -60; z <= 60.1f; z += 12)
        { float yaw = 180 + Rn(-24, 24); if (!flag) Place(flag = GroundsParts.TrackFlag(o), new(x, 0, z), yaw); else Copy(flag, new(x, 0, z), yaw, o); }
        foreach (float z in new[] { -30f, -22, -14 }) Model("Bench", new(-OpenX + 9, .02f, z), 90, o);
        for (float z = -66; z <= 66; z += 16.5f) Keep(o.TransformPoint(new Vector3(0, 0, z)), Mathf.Abs(z) > 60 ? 38 : 50);
        Info(o, "Open ground", "A wide beaten-earth ground beside the boulevard. It is used for tent-pegging and other horse events.", RoadSide(CrossRoad, W(900, 795), -9), 9);
    }

    // ---------------------------------------------------------------- brick courtyard blocks (their use is not confirmed, so there is no public label)

    static void CourtyardBlocks()
    {
        var o = Group("Courtyard blocks (use to confirm)"); var path = Fine(RightRoad); GameObject small = null; float yaw = Tilt - 90;
        foreach (var (at, half) in new[] { (W(1237, 775), 19f), (W(1230, 826), 19), (W(1216, 879), 19), (W(1277, 620), 20) })
        {
            bool big = half > 19;
            if (big) Place(GroundsParts.Courtyard("Grounds courtyard block large", o, 60, 40, 2), at, yaw);
            else if (!small) Place(small = GroundsParts.Courtyard("Grounds courtyard block", o, 28, 38, 1), at, yaw);
            else Copy(small, at, yaw, o);
            var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var door = at + f * half; var b = new MB();
            foreach (float x in big ? new[] { -13.25f, 13.25f } : new[] { 0f })
            { var s = door + Right(f) * x; float r = 0; while (r < 40 && Distance(path, s + f * r) > 5.3f) r += .25f; b.Ribbon("Paver", new[] { s, s + f * r }, -1.6f, 1.6f, .1f, .1f); }
            b.Make("Grounds entrance path " + o.childCount, o);
            foreach (float x in new[] { -.3f, .3f })
            {
                var p = door + Right(f) * (x * (big ? 60 : 28)) + f * 4.5f; Put(Plant("Tree2"), p, Rn(0, 360), o, Rn(.6f, .75f));
                foreach (float z in new[] { -2f, 2 }) Put(Plant("Shrub"), p - f * 2.6f + Right(f) * z, Rn(0, 360), o, 1.1f);
            }
            Keep(at, big ? 38 : 25);
        }
    }

    // ---------------------------------------------------------------- small houses

    static void Houses()
    {
        var o = Group("Houses"); var roads = new[] { Fine(LeftRoad), Fine(TopRoad), Fine(OldWest) };
        // kind 0 cream with a verandah, 1 red brick, 2 narrow row house. Yaw 999 means: face the nearest road.
        var list = new List<(float x, float y, int kind, float yaw)>
        {
            (343, 102, 0, 999), (402, 114, 1, 999), (462, 127, 0, 999), (531, 143, 1, 999), (320, 187, 0, 999), (357, 205, 1, 999), (438, 208, 0, 999), (305, 226, 0, 999), (346, 251, 0, 999), (295, 277, 1, 999),
            (420, 254, 1, Tilt - 90), (415, 291, 0, Tilt - 90), (284, 327, 0, 999), (333, 312, 0, 999), (399, 345, 1, 999), (320, 372, 1, 999), (276, 392, 0, 999), (287, 440, 0, 999), (270, 477, 0, 999), (262, 520, 1, 999), (258, 562, 0, 999), (242, 610, 0, 999), (232, 658, 1, 999)
        };
        foreach (var (x, y) in new[] { (712f, 113f), (752, 121), (790, 130), (828, 138), (861, 146), (877, 149), (904, 155), (920, 158), (945, 163), (961, 167), (977, 170), (993, 173), (1009, 177), (1025, 180), (1070, 189) })
            list.Add((x, y, x > 840 && x < 1060 ? 2 : x == 790 ? 1 : 0, 180 + Tilt));
        var kinds = new GameObject[3]; int n = 0;
        foreach (var (x, y, kind, face) in list)
        {
            var p = W(x, y); float yaw = face;
            if (face > 900) { var best = p; float d = 1e9f; foreach (var r in roads) foreach (var q in r) if ((q - p).magnitude < d) { d = (q - p).magnitude; best = q; } yaw = Tilt + Mathf.Round((Yaw(best - p) - Tilt) / 90) * 90; }
            if (!kinds[kind]) { kinds[kind] = GroundsParts.House(kind, o); Far(kinds[kind], .012f); Place(kinds[kind], p, yaw); } else Copy(kinds[kind], p, yaw, o);
            Keep(p, 14); var turn = Quaternion.Euler(0, yaw, 0);
            if (kind < 2) { Put(Plant(n % 3 == 0 ? "Tree1" : "Tree2"), p + turn * new Vector3(6.3f, 0, 5.9f), Rn(0, 360), o, Rn(.5f, .65f)); Put(Plant("Shrub"), p + turn * new Vector3(-6, .03f, 6.4f), Rn(0, 360), o); }
            if (n % 2 == 0) Put(Plant("Marigold"), p + turn * new Vector3(3, .03f, 7), Rn(0, 360), o);
            n++;
        }
    }

    // ---------------------------------------------------------------- boundary wall

    static readonly Vector3[] Outline = { W(110, 1045), W(265, 290), W(315, 55), W(620, 110), W(618, 80), W(690, 78), W(1080, 158), W(1270, 190), W(1268, 122), W(1430, 110), W(1330, 560), W(1248, 950), W(1050, 948), W(1064, 1010), W(1250, 1300) };

    static void Boundary()
    {
        var o = Group("Boundary (outline approximate)"); MB b = null; int part = 0, inPart = 0;
        for (int k = 0; k < Outline.Length - 1; k++)
        {
            Vector3 a = Outline[k], c = Outline[k + 1]; float l = (c - a).magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(l / 12));
            for (int i = 0; i < n; i++)
            {
                b ??= new MB(); var p = Vector3.Lerp(a, c, (float)i / n); b.m = Frame(p, Yaw(c - a)); float s = l / n;
                b.Box("BrickDark", -.15f, .15f, 0, .5f, 0, s); b.Box("GroundsConcrete", -.1f, .1f, .5f, 2.3f, 0, s); b.Box("GroundsPlaster", -.17f, .17f, 2.3f, 2.42f, 0, s);
                b.Box("Brick", -.28f, .28f, 0, 2.6f, -.28f, .28f); b.Box("White", -.34f, .34f, 2.6f, 2.7f, -.34f, .34f);
                Keep(p, 6.5f); if (++inPart == 40) Close();
            }
        }
        Close();
        void Close() { if (b == null) return; b.m = Matrix4x4.identity; b.Make("Grounds wall " + part++, o); b = null; inPart = 0; }
    }

    // ---------------------------------------------------------------- just inside the gate

    static void GateSideParking()
    {
        var o = Group("Gate side"); var b = new MB(); Vector3 G(float x, float z) => GateSide.MultiplyPoint3x4(new Vector3(x, 0, z));
        // lane from the forecourt, parallel with the front wall, and the way up to the building near the gate
        b.Ribbon("Asphalt", Smooth(new Vector3(-9, 0, 5.8f), new Vector3(-19, 0, 6.2f), G(-13, 13), G(-24, 13), G(-88, 13)), -3.3f, 3.3f, .043f);
        b.Ribbon("Asphalt", new[] { new Vector3(-18.1f, 0, 6), new Vector3(-18.1f, 0, 44) }, -3, 3, .039f);
        b.Poly("Asphalt", Vector3.up, new(-23.1f, .036f, 42.5f), new(-14.2f, .036f, 42.5f), new(-14.2f, .036f, 83), new(-23.1f, .036f, 83));
        b.m = GateSide; b.Poly("Asphalt", Vector3.up, new(-83, .035f, 1.4f), new(-21, .035f, 1.4f), new(-21, .035f, 11), new(-83, .035f, 11));
        b.Poly("Asphalt", Vector3.up, new(-50.8f, .035f, 15), new(-26, .035f, 15), new(-26, .035f, 22.2f), new(-50.8f, .035f, 22.2f));
        for (int i = 0; i <= 23; i++) { float x = -82 + i * 2.6f; b.Box("RoadWhite", x - .05f, x + .05f, .035f, .055f, 2, 7.4f); }                      // bays under the roof
        for (int i = 0; i <= 9; i++) { float x = -50 + i * 2.6f; b.Box("RoadWhite", x - .05f, x + .05f, .035f, .055f, 16.8f, 22.2f); }                 // open bays
        b.Box("Kerb", -50.8f, -26, 0, .16f, 22.2f, 22.4f);
        // long parking roof on steel posts
        var slope = Quaternion.Euler(-3.7f, 0, 0);
        for (int i = 0; i <= 12; i++)
        {
            float x = -82 + i * 5.2f - (i == 12 ? 2.6f : 0); b.Cyl("Steel", x, 2.2f, 0, 2.8f, .06f, .06f, 8); b.Cyl("Steel", x, 7.1f, 0, 3.1f, .06f, .06f, 8);
            b.m = GateSide * Matrix4x4.TRS(new Vector3(x, 2.72f, 1.6f), slope, Vector3.one); b.Box("Steel", -.05f, .05f, 0, .12f, 0, 6.2f); b.m = GateSide;
        }
        b.m = GateSide * Matrix4x4.TRS(new Vector3(0, 2.86f, 1.4f), slope, Vector3.one); b.Box("GroundsRoofSheet", -82.6f, -21.6f, 0, .06f, 0, 6.6f); b.Box("SignGrey", -82.6f, -21.6f, -.16f, .1f, 6.6f, 6.66f); b.m = GateSide;
        // small guard room and watch tower against the wall
        b.Box("GroundsConcrete", -9.4f, -5, 0, 3.1f, 1.2f, 4.8f); b.Box("White", -9.7f, -4.7f, 3.1f, 3.3f, .9f, 5.1f); b.m = GateSide * Matrix4x4.Translate(new Vector3(-7.2f, 0, 0));
        b.Box("GroundsDoor", -1.6f, -.7f, .1f, 2.2f, 4.8f, 4.86f); b.Window(.9f, 1.1f, 4.8f, 1.2f, 1.1f, false);
        b.m = GateSide * Matrix4x4.Translate(new Vector3(-15, 0, 3)); GroundsParts.GuardTower(b);
        b.m = GateSide * Matrix4x4.Translate(new Vector3(-19.4f, 0, 8.4f)); GroundsParts.Sign(b, "P");
        b.m = Matrix4x4.identity; b.Make("Grounds gate side", o);
        for (int i = 0; i < 10; i++) Keep(G(-4 - i * 9, 7), 11); foreach (float x in new[] { -30f, -40, -48 }) Keep(G(x, 19), 7);
        foreach (float z in new[] { 14f, 22, 30, 38 }) Keep(new(-18, 0, z), 10.5f); foreach (float z in new[] { 46f, 56, 66, 76, 84 }) Keep(new(-17, 0, z), 11);

        // flagpole on a stepped base, on the right inside the gate
        var f = new MB(); var at = new Vector3(24, 0, 17); f.m = Matrix4x4.Translate(at); f.Prism("Marble", 0, 0, 0, .3f, 2.6f, 8); f.Prism("BrickDark", 0, 0, .3f, .75f, 1.7f, 8); f.Prism("Marble", 0, 0, .75f, .9f, 1.8f, 8);
        f.Cyl("GroundsFlagWhite", 0, 0, .9f, 14, .09f, .05f, 10); f.Cyl("RoadYellow", 0, 0, 14, 14.2f, .1f, .02f, 8);
        f.m = Matrix4x4.TRS(at + Vector3.up * 11, Quaternion.Euler(0, 205, 0), Vector3.one); GroundsParts.Flag(f, 4.2f, 2.8f, .28f, 18); f.m = Matrix4x4.identity; f.Make("Grounds flagpole", o); Keep(at, 12);

        // billboard beside the footpath
        var spot = new Vector3(27, 0, 46); var s = new MB(); s.m = Frame(spot, Yaw(new Vector3(-13, 0, -24))); foreach (float x in new[] { -2.4f, 2.4f }) s.Cyl("Steel", x, 0, 0, 5.2f, .11f, .11f, 10);
        s.Box("SignGrey", -3.3f, 3.3f, 2.3f, 5.5f, -.06f, .12f); s.Box("Navy", -3.15f, 3.15f, 2.45f, 5.35f, .12f, .14f); s.Box("RoadYellow", -3.15f, 3.15f, 2.75f, 2.87f, .14f, .15f); GroundsParts.Text(s, "SignWhite", "RASUL", 0, 3.4f, .14f, 1.15f, .17f, .04f);
        s.m = Matrix4x4.identity; s.Make("Grounds billboard", o); Keep(spot, 10);
    }

    // ---------------------------------------------------------------- beside the boulevard and avenues

    static void Street()
    {
        var o = Group("Street furniture"); var b = new MB(); var up = Vector3.up;
        // sentry box on the corner of the garden avenue
        var side = Right(ToGarden); if (side.z < 0) side = -side; var box = Cross + ToGarden * 15.8f + side * 14.2f; b.m = Frame(box, Yaw(-ToGarden - side)); GroundsParts.SentryBox(b); Keep(box, 9);
        // black pillar sign on the tip of the central strip, as in the footage; its wording is not readable, so it is left plain
        b.m = Frame(Cross + North * 14.2f, Yaw(-North)); b.Box("SignDark", -.45f, .45f, .19f, 2.7f, -.12f, .12f); b.Poly("RoadYellow", Vector3.forward, new(-.45f, .19f, .125f), new(.45f, .19f, .125f), new(.45f, 1.2f, .125f), new(-.45f, .75f, .125f));
        // road signs: arrows and warnings only
        foreach (var (path, s, off, kind) in new[] { (BoulevardSouth, 24f, -13f, "SPEED"), (BoulevardSouth, Length(BoulevardSouth) - 9, -13f, "CROSS"), (BoulevardNorth, 8f, 13f, "LEFT"), (AdminAvenue, 7f, -13f, "RIGHT"), (BoulevardNorth, 60f, -13f, "SPEED") })
        { var (p, d) = At(path, s); b.m = Frame(p + Right(d) * off, Yaw(-d)); GroundsParts.Sign(b, kind); Keep(p + Right(d) * off, 7.5f); }
        foreach (var (road, at, off, kind) in new[] { (RightRoad, W(945, 893), -4.8f, "CROSS"), (LeftRoad, W(268, 760), -4.8f, "SPEED"), (RightRoad, W(1195, 715), -4.8f, "SPEED") })
        { var p = Fine(road); var (q, d) = At(p, Along(p, at)); b.m = Frame(q + Right(d) * off, Yaw(-d)); GroundsParts.Sign(b, kind); }
        // benches with a bin beside them, behind the footpaths
        foreach (var (path, s, e) in new[] { (BoulevardSouth, 36f, 1), (BoulevardSouth, 84f, 1), (BoulevardSouth, 126f, -1), (BoulevardNorth, 30f, 1), (BoulevardNorth, 74f, 1), (BoulevardNorth, 104f, -1), (AdminAvenue, 40f, -1), (AdminAvenue, 78f, 1), (AdminAvenue, 100f, -1) })
        {
            var (p, d) = At(path, s); var r = Right(d) * e; var at = p + r * 13.2f; b.m = Frame(at, Yaw(-r)); b.Box("Paver", -2, 2.2f, 0, .12f, -.8f, .9f); GroundsParts.Bin(b, 1.7f, 0, .12f);
            Model("Bench", at + up * .12f - Right(-r) * .3f, Yaw(-r), o); Keep(at, 9);
        }
        b.m = Matrix4x4.identity; b.Make("Grounds street", o);
    }

    static void PowerLine()
    {
        var o = Group("Power lines"); var b = new MB(); var tower = new[] { new Vector3(-62, 0, -66), new Vector3(1, 0, 113), new Vector3(29, 0, 268) };
        // high pylons
        GameObject pylon = null; var heads = new List<Vector3[]>();
        for (int i = 0; i < 3; i++)
        {
            float yaw = Yaw(i == 0 ? tower[1] - tower[0] : i == 1 ? tower[2] - tower[0] : tower[2] - tower[1]);
            if (!pylon) Place(pylon = GroundsParts.Pylon(o), tower[i], yaw); else Copy(pylon, tower[i], yaw, o);
            var q = Quaternion.Euler(0, yaw, 0); var foot = tower[i]; heads.Add(GroundsParts.PylonHooks.Select(h => foot + q * h).ToArray()); Keep(foot, 11);
        }
        for (int i = 0; i < 2; i++) for (int k = 0; k < heads[0].Length; k++) GroundsParts.Wire(b, heads[i][k], heads[i + 1][k], 3.2f, .022f);
        // street poles along the left footpath
        GameObject pole = null; Vector3[] last = null;
        foreach (var path in new[] { BoulevardSouth, BoulevardNorth }) for (float s = path == BoulevardSouth ? 12 : 9; s < Length(path) - (path == BoulevardSouth ? 4 : 18); s += 35)
        {
            var (p, d) = At(path, s); var at = p - Right(d) * 13.6f; if (!pole) Place(pole = GroundsParts.Pole(o), at, Yaw(d)); else Copy(pole, at, Yaw(d), o);
            Keep(at, 8.2f); var hooks = new[] { -.75f, 0, .75f }.Select(x => at + Right(d) * x + Vector3.up * 8.02f).ToArray();
            if (last != null) for (int k = 0; k < 3; k++) GroundsParts.Wire(b, last[k], hooks[k], .7f, .014f);
            last = hooks;
        }
        b.Make("Grounds wires", o, false).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ---------------------------------------------------------------- beside the ring garden

    static void GardenSide()
    {
        var o = Group("Garden side"); var side = Right(ToGarden); if (side.z < 0) side = -side;
        // paved corner with two curved black slatted shelters, tables and benches, looking across the avenue
        var p = Cross + ToGarden * 56 + side * 20.6f; float yaw = Yaw(-side); var b = new MB(); b.m = Frame(p, yaw); b.Box("Paver", -8, 8, 0, .1f, -4.5f, 4.2f); b.Box("PaverPink", -8, 8, .1f, .115f, 2.6f, 3.2f); b.Box("Paver", -1.2f, 1.2f, 0, .1f, 4.2f, 8.4f);
        foreach (float x in new[] { -4.1f, 4.1f }) { b.m = Frame(p, yaw) * Matrix4x4.Translate(new Vector3(x, .1f, -3.9f)); GroundsParts.Shelter(b); }
        b.m = Frame(p, yaw); GroundsParts.Bin(b, 0, -3.4f, .1f); b.m = Matrix4x4.identity; b.Make("Grounds shelters", o); Keep(p, 13);
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) Put(Plant("Shrub"), p + Right(-side) * (s * 9.2f) - side * (3 - i * 3), Rn(0, 360), o);
        // the #RASULIAN letters on their stone bed, facing the garden
        var g = Garden + Polar(81, 42); var face = (Garden - g).normalized; var t = new MB(); t.m = Frame(g, Yaw(face));
        t.Box("BlackStone", -7.6f, 7.6f, 0, .22f, -.65f, .65f); t.Box("GroundsPebble", -7.4f, 7.4f, .22f, 1.2f, -.5f, .5f); t.Box("GroundsFlagWhite", -7.5f, 7.5f, 1.2f, 1.28f, -.56f, .56f);
        float w = GroundsParts.Text(t, "GroundsFlagWhite", "#RASULIAN", .9f, 1.28f, -.14f, 1.3f, .25f, .28f); GroundsParts.Heart(t, "GroundsRed", .9f - w / 2 - 1.05f, 1.95f, -.14f, .75f, .28f);
        t.m = Matrix4x4.identity; t.Make("Grounds letters", o); Keep(g, 13);
        for (int i = 0; i < 12; i++) Put(Plant("Marigold"), g + face * 1.7f + Right(face) * (-7.2f + i * 1.31f), Rn(0, 360), o, .8f);
    }
}
