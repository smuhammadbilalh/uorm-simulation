using System.Linq;
using UnityEngine;

/// Academic Block interior. Origin: inside of the front door, floor level. -Z leads into the building, +X is on the visitor's left when entering.
///
///   z   0 ..  -7   entrance          x  -6 ..  6
///   z  -7 .. -19   lobby             x -16 .. 16     staircase x -22 .. -16
///   z -19 .. -34   courtyard         x  -7 ..  7     corridors on both sides, x to -11 and 11
///   z -19 .. -38   classroom, computer lab on the -X side; lecture theatre on the +X side
///   z -38 .. -54   central library x -15 .. 3, auditorium x 3 .. 21
///   upstairs (4.9 m): corridor z -11 .. -7, conference room z -19 .. -11
///
/// ASSUMPTION: the rooms are all seen in the footage, but how they connect is not, so this plan is invented.
public static partial class InteriorBuilder
{
    const float Up = 4.9f;      // upper floor level

    static void Academic(Transform root)
    {
        var block = CampusBuilder.BlockA; float yaw = CampusBuilder.Yaw(CampusBuilder.Garden - block); var door = block + Quaternion.Euler(0, yaw, 0) * new Vector3(0, .9f, 20.7f);
        var rooms = new[]
        {
            Area("Entrance", -6, 6, -1, 4.8f, -7, 1), Area("Lobby", -16, 16, -1, 4.8f, -19, -7), Area("Staircase", -22.2f, -16, -1, 9, -19, -7), Area("Courtyard", -7, 7, -1, 9, -34, -19),
            Area("Classroom", -21, -11, -1, 4.8f, -28, -19), Area("Computer lab", -23, -11, -1, 4.8f, -38, -28), Area("Lecture theatre", 11, 30, -1, 7, -35, -19), Area("Corridor", -11, 11, -1, 4.8f, -38, -19),
            Area("Central library", -15, 3, -1, 5, -52, -38), Area("Auditorium", 3, 21, -1, 5.6f, -54, -38), Area("Conference room", -4, 16, 4.8f, 9, -19, -11), Area("Upstairs corridor", -16, 16, 4.8f, 9, -11, -7)
        };
        var o = Shell(root, "Academic Block interior", door, yaw, new Vector3(0, 0, -3.2f), rooms, new Vector3(3.5f, 4, -27), new Vector3(56, 12, 58));
        Lobby(o); Stairs(o); Courtyard(o); Corridors(o); Classroom(o); ComputerLab(o); Theatre(o); Library(o); Auditorium(o); Upstairs(o);
    }

    static void Lobby(Transform o)
    {
        var b = new MB(); const float H = 4.6f;
        b.Box("IntTile", -22.2f, 16.2f, -.2f, 0, -19, .2f);
        // black bands on the tiles
        void Band(float x0, float x1, float z0, float z1) => b.Poly("IntBlack", Vector3.up, new(x0, .006f, z0), new(x1, .006f, z0), new(x1, .006f, z1), new(x0, .006f, z1));
        foreach (int s in new[] { -1, 1 }) { Band(s * 5 - .3f, s * 5 + .3f, -18.8f, -.2f); Band(s * 11 - .3f, s * 11 + .3f, -18.8f, -7.2f); }
        foreach (float z in new[] { -10.5f, -16f }) { Band(-4.7f, 4.7f, z - .3f, z + .3f); foreach (int s in new[] { -1, 1 }) { Band(s * 8 - 2.7f, s * 8 + 2.7f, z - .3f, z + .3f); Band(s * 13.6f - 2.3f, s * 13.6f + 2.3f, z - .3f, z + .3f); } }
        for (int i = 0; i < 3; i++) Band(-4.7f, 4.7f, -2 - i * 1.6f, -1.2f - i * 1.6f);
        // walls
        Wall(b, "IntCream", true, -6.15f, 6.15f, 0, H, .3f, true, new Hole(0, 4.6f, 3.2f)); Outlook(b, true, 0, 4.6f, 0, 3.2f, 0, -1, 4);
        foreach (int s in new[] { -1, 1 }) Wall(b, "IntCream", false, -7, 0, s * 6, H, .3f, true);
        Wall(b, "IntCream", true, -16, 16, -7, H, .3f, true, new Hole(0, 11.7f, 4.1f), new Hole(-11, 3.4f, 3.3f, .9f), new Hole(11, 3.4f, 3.3f, .9f));
        foreach (int s in new[] { -1, 1 }) Outlook(b, true, s * 11, 3.4f, .9f, 3.3f, -7, -1, 3);
        Wall(b, "IntWhite", true, -16, 16, -19, H, .3f, true, new Hole(0, 6.4f, 2.9f), new Hole(-9, 3.4f, 3.2f), new Hole(9, 3.4f, 3.2f));
        Wall(b, "IntCream", false, -19, -7, -16, Up, .3f, true, new Hole(-8.7f, 2.6f, 2.8f)); Wall(b, "IntCream", false, -19, -7, 16, Up, .3f, true);
        // ceiling and beams
        b.Box("IntCeiling", -6.2f, 6.2f, H, H + .2f, -7, .2f); b.Box("IntCeiling", -15.9f, 15.9f, H, Up - .02f, -19.05f, -6.85f);
        foreach (float z in new[] { -10.5f, -16f }) b.Box("IntCeiling", -15.85f, 15.85f, H - .4f, H, z - .18f, z + .18f); foreach (float x in new[] { -11f, -5, 5, 11 }) b.Box("IntCeiling", x - .18f, x + .18f, H - .4f, H, -18.85f, -7.15f);
        foreach (float x in new[] { -13.5f, -8, 0, 8, 13.5f }) foreach (float z in new[] { -8.8f, -13.2f, -17.4f }) CeilingLight(b, x, z, H, 1.2f, .3f); CeilingLight(b, -2.5f, -3.5f, H, 1.2f, .3f); CeilingLight(b, 2.5f, -3.5f, H, 1.2f, .3f);
        foreach (float x in new[] { -11f, -5, 5, 11 }) foreach (float z in new[] { -10.5f, -16f }) { b.Cyl("IntCream", x, z, .2f, H - .4f, .34f, .34f, 24); b.Cyl("IntBlack", x, z, 0, .2f, .37f, .37f, 24); }
        // blue boards on the entrance walls; only the words Vision and Mission are certain, so the rest is left blank
        void Board(string mat, float z, float y0, float y1, string word, int side) { float f = side * 5.85f; Panel(b, mat, false, z - .42f, z + .42f, y0, y1, f, -side, .04f); if (word != null) Text(b, "SignWhite", word, new(f - side * .046f, y1 - .28f, z), Vector3.left * side, .13f); }
        Board("IntSignSky", -5.8f, 1.1f, 3, "VISION", 1); Board("IntSignNavy", -4.4f, 1.35f, 3.25f, "MISSION", 1); Board("IntSignBlue", -3.0f, 1.1f, 3, null, 1); Board("IntSignNavy", -1.6f, 1.35f, 3.25f, null, 1);
        // blank display boards and framed plaques
        for (int i = 0; i < 4; i++) Panel(b, i % 2 == 0 ? "IntSignNavy" : "IntSignBlue", false, -5.9f + i * 1.25f, -4.8f + i * 1.25f, 1 + i % 2 * .25f, 2.9f + i % 2 * .25f, -5.85f, 1, .04f);
        void Plaque(float z)
        {
            const float f = 15.85f; Panel(b, "SignWhite", false, z - 1.0f, z + 1.0f, .9f, 3.5f, f, -1, .02f); Panel(b, "IntPanelGrey", false, z - .94f, z + .94f, .96f, 3.44f, f, -1, .03f);
            Panel(b, "IntPlastic", false, z - .66f, z + .66f, 1.35f, 3.1f, f, -1, .07f); Panel(b, "SignGrey", false, z - .59f, z + .59f, 1.42f, 3.03f, f, -1, .075f);
        }
        Plaque(-12.9f); Plaque(-16.2f); ShutDoor(b, false, -9.4f, 15.85f, -1);
        foreach (int s in new[] { -1, 1 }) { Panel(b, "IntPanelGrey", true, s * 13.7f - 1.1f, s * 13.7f + 1.1f, 1, 3.3f, -18.85f, 1, .03f); Panel(b, "IntCork", true, s * 13.7f - .85f, s * 13.7f + .85f, 1.25f, 3.05f, -18.85f, 1, .05f); }
        Mural(b); b.Box("IntTile", -15.85f, 15.85f, Up - .02f, Up, -19.05f, -6.85f);
        b.Make("Int lobby", o);
        foreach (var (x, z) in new[] { (-5.2f, -6.2f), (5.2f, -6.2f), (4.3f, -18.3f), (-4.3f, -18.3f), (15.2f, -18.2f), (-15.2f, -18.2f), (-15.2f, -11.2f) }) Set(o, Potted, x, 0, z, x * 31);
        foreach (float x in new[] { -8f, 0, 8 }) FanAt(o, x, H, -11.8f, x * 9);
        Lamp(o, new(0, 3, -4), 5.5f, 10, Warm); foreach (float x in new[] { -10.5f, 0, 10.5f }) Lamp(o, new(x, 3.1f, -13), 8, 13, Warm);
        Cove(-15.85f, 15.85f, -18.85f, -7.15f, 0, H); Cove(-5.85f, 5.85f, -6.85f, -.15f, 0, H);
        foreach (float x in new[] { -11f, -5, 5, 11 }) foreach (float z in new[] { -10.5f, -16f }) Blob(Matrix4x4.identity, x - .55f, x + .55f, z - .55f, z + .55f, .013f);
        foreach (int s in new[] { -1, 1 }) Notices(At(0, 0, 0), new(s * 13.7f, 2.15f, -18.80f), Vector3.forward, 1.62f, 1.70f, 3 + s);
        Clock(-15.84f, 3.3f, -13.2f, 90); Extinguisher(At(15.84f, 0, -11.2f, -90)); Bin(At(-15.5f, 0, -17.2f)); Bin(At(5.5f, 0, -5.3f)); Extinguisher(At(-5.84f, 0, -.6f, 90));
        Somebody(-8.2f, 0, -12.6f, 60, false); Somebody(-7.2f, 0, -12.1f, 240, false); Somebody(12.6f, 0, -17.2f, 160, false); Somebody(2.6f, 0, -8.6f, 200, false);
        Flush(o, "lobby");
    }

    /// Painted tree on the wall above the courtyard doors: one trunk, bare branches, green leaves thinning out to the right.
    static void Mural(MB b)
    {
        const float z = -18.84f; var n = Vector3.forward; float keep = 0;
        void Limb(Vector2 p, Vector2 q, float w0, float w1)
        { var d = (q - p).normalized; var s = new Vector2(-d.y, d.x); keep += .0002f; Vector3 V(Vector2 a) => new(a.x, a.y, z + keep); b.Poly("IntMuralBark", n, V(p - s * w0), V(q - s * w1), V(q + s * w1), V(p + s * w0)); }
        void Leaf(Vector2 p, float s, float a, string mat) { var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s; var t = new Vector2(-d.y, d.x) * .5f; b.Poly(mat, n, new(p.x - d.x, p.y - d.y, z + .012f), new(p.x + t.x, p.y + t.y, z + .012f), new(p.x + d.x, p.y + d.y, z + .012f), new(p.x - t.x, p.y - t.y, z + .012f)); }
        void Branch(Vector2 p, float a, float len, float w, int depth)
        {
            var q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * len; if (q.y > 4.3f || q.y < 2.98f || q.x < -6.9f || q.x > 6.9f) { a = -a * .4f + (a > 1.57f ? 3.4f : 0); q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * len * .6f; q.y = Mathf.Clamp(q.y, 3, 4.3f); q.x = Mathf.Clamp(q.x, -6.9f, 6.9f); }
            Limb(p, q, w, w * .6f); for (int i = 0; i < 9 - depth; i++) { var l = Vector2.Lerp(p, q, R(0, 1.2f)) + new Vector2(R(-.3f, .3f), R(-.24f, .24f)); if (l.y < 4.5f && l.y > 2.97f && Mathf.Abs(l.x) < 7.1f) Leaf(l, R(.04f, .085f), R(0, 3.1f), R(0, 1) < .72f ? "IntMuralLeaf" : "IntMuralPale"); }
            if (depth >= 4) return; Branch(q, a + R(.15f, .55f), len * R(.7f, .9f), w * .6f, depth + 1); Branch(q, a - R(.15f, .55f), len * R(.7f, .9f), w * .6f, depth + 1);
        }
        // the trunk stands beside the doors, on the left as the visitor sees it
        var c = new Vector2(4.35f, 0); foreach (var (x, y, w) in new[] { (4.30f, 1.1f, .10f), (4.42f, 2.1f, .085f), (4.28f, 3.02f, .07f) }) { var q = new Vector2(x, y); Limb(c, q, w + .02f, w); c = q; }
        Branch(c, 2.75f, 1.3f, .05f, 0); Branch(c, 2.35f, .9f, .045f, 0); Branch(c, .5f, .9f, .045f, 0); Branch(new(4.40f, 1.95f), .9f, .75f, .03f, 2); Branch(c, 3.0f, 2.1f, .04f, 1);
        for (int i = 0; i < 150; i++) { float t = R(0, 1); Leaf(new(3.2f - 9.5f * t * t, R(3.1f + .7f * t, 4.4f)), R(.035f, .07f), R(0, 3), i % 4 == 0 ? "IntMuralPale" : "IntMuralLeaf"); }
        foreach (var (x, y) in new[] { (-2.4f, 3.5f), (-2.9f, 3.66f), (-3.5f, 3.42f) }) { Limb(new(x - .10f, y + .05f), new(x, y), .012f, .02f); Limb(new(x, y), new(x + .10f, y + .06f), .02f, .012f); }
    }

    static void Stairs(Transform o)
    {
        // 32 steps of 15 cm in two flights, black treads, steel rails
        var b = new MB(); const float T = 8.3f, rise = Up / 32, run = .3f, z0 = -10.4f;
        Wall(b, "IntCream", false, -19.15f, -6.85f, -22, T, .3f, true); Wall(b, "IntCream", true, -22, -16, -7, T, .3f, true); Wall(b, "IntCream", true, -22, -16.15f, -19, T, .3f, true, new Hole(-19, 1.6f, 7.4f, 6)); Outlook(b, true, -19, 1.6f, 6, 7.4f, -19, 1, 2, "IntBronze", "IntSheer");
        Wall(b, "IntCream", false, -19, -11, -16, T, .3f, false); b.Box("IntCeiling", -22.15f, -15.85f, T, T + .2f, -19.15f, -6.85f); CeilingLight(b, -19, -9, T, 1.2f, .3f); CeilingLight(b, -19, -16, T, 1.2f, .3f);
        for (int i = 0; i < 16; i++)
        {
            float h = (i + 1) * rise, z = z0 - i * run; b.Box("IntCream", -18.8f, -16.15f, 0, h - .04f, z - run, z); b.Box("IntBlack", -18.85f, -16.15f, h - .04f, h, z - run, z + .02f);
            float k = Up / 2 + h, y = z0 - 15 * run + i * run; b.Box("IntCream", -21.85f, -19.2f, k - .38f, k - .04f, y - run, y); b.Box("IntBlack", -21.85f, -19.15f, k - .04f, k, y - run - .02f, y);
        }
        b.Box("IntCream", -21.85f, -16.15f, Up / 2 - .3f, Up / 2 - .04f, -18.85f, z0 - 16 * run); b.Box("IntBlack", -21.85f, -16.15f, Up / 2 - .04f, Up / 2, -18.85f, z0 - 16 * run + .02f);      // landing
        b.Box("IntCeiling", -21.85f, -16.15f, Up - .3f, Up - .02f, z0, -7.15f); b.Box("IntTile", -21.85f, -16.15f, Up - .02f, Up, z0, -7.15f);                                              // upper floor
        float end = z0 - 16 * run; var mid = Vector3.up * (Up / 2);
        Rail(b, "Steel", new(-18.76f, rise, z0), new Vector3(-18.76f, 0, end) + mid, .95f); Rail(b, "Steel", new Vector3(-19.24f, 0, end) + mid, new(-19.24f, Up, z0), .95f); Rail(b, "Steel", new Vector3(-19.24f, 0, end) + mid, new Vector3(-18.76f, 0, end) + mid, .95f, .5f);
        Rail(b, "Steel", new(-19.24f, Up, z0 + .05f), new(-16.2f, Up, z0 + .05f), 1); b.Make("Int stairs", o);
        // smooth blockers: nobody slips through or under the rails
        void Block(float x0, float x1, float y0, float y1, float za, float zb) { var c = new GameObject("Rail guard").AddComponent<BoxCollider>(); c.transform.SetParent(o, false); var s = Solid(x0, x1, y0, y1, za, zb); c.center = s.center; c.size = s.size; }
        Block(-19.2f, -18.8f, 0, Up + 1, end, z0); Block(-19.24f, -16.15f, Up, Up + 1, z0, z0 + .06f); Block(-21.85f, -19.2f, 0, 1.4f, end + 1.2f, end + 1.3f);
        Lamp(o, new(-19, 6.8f, -12.5f), 8, 12, Warm); Lamp(o, new(-18.4f, 3.4f, -8.6f), 4, 7, Warm);
        Cove(-21.85f, -16.15f, -18.85f, -7.15f, 0, T); Extinguisher(At(-16.16f, 0, -9.4f, -90));
        for (int i = 0; i < 16; i++) { float h = (i + 1) * rise, z = z0 - i * run; Edge(shade, new(-16.17f, h, z - run), new(-16.17f, h, z), Vector3.up, .35f, Vector3.left); Edge(shade, new(-18.8f, h + .006f, z - run + .02f), new(-16.17f, h + .006f, z - run + .02f), Vector3.forward, .22f, Vector3.up); h += Up / 2; float y = end + i * run; Edge(shade, new(-21.83f, h, y), new(-21.83f, h, y + run), Vector3.up, .35f, Vector3.right); }
        Flush(o, "stairs");
    }

    static void Courtyard(Transform o)
    {
        var b = new MB(); var g = new MB(); const float T = 9;
        b.Box("IntTurf", -6.85f, 6.85f, -.2f, 0, -33.85f, -19);
        var side = new Hole(-26.5f, 9.4f, 2.9f, .35f); var ends = new Hole(0, 6.4f, 2.9f);
        foreach (int s in new[] { -1, 1 })
        {
            Wall(b, "IntCream", false, -34, -19, s * 7, 4.6f, .3f, true, side); Wall(b, "IntBrick", false, -33.85f, -19.15f, s * 6.72f, T, .26f, false, side); Glaze(b, g, false, -31.2f, -21.8f, .35f, 2.9f, s * 6.9f, 4);
            foreach (float z in new[] { -19.6f, -33.4f }) b.Box("IntBrickRed", Mathf.Min(s * 6, s * 6.85f), Mathf.Max(s * 6, s * 6.85f), 0, T, z - .42f, z + .42f);
            Bar(b, "IntBrickRed", false, -33, -20, 2.95f, 3.2f, s * 6.55f - .02f, s * 6.55f + .02f); b.Box("White", Mathf.Min(s * 6.5f, s * 6.6f), Mathf.Max(s * 6.5f, s * 6.6f), 0, .1f, -32.9f, -20.1f);
        }
        Wall(b, "IntWhite", true, -7, 7, -34, 4.6f, .3f, true, ends); Wall(b, "IntBrick", true, -6.85f, 6.85f, -33.72f, T, .26f, false, ends); Wall(b, "IntBrick", true, -6.85f, 6.85f, -19.28f, T, .26f, false, ends);
        Glaze(b, g, true, -3.2f, 3.2f, 0, 2.9f, -34, 4, -.95f, .95f); Glaze(b, g, true, -3.2f, 3.2f, 0, 2.9f, -19.12f, 4, -.95f, .95f);
        Bar(b, "IntBrickRed", true, -6, 6, 2.95f, 3.2f, -33.59f, -33.56f); Bar(b, "IntBrickRed", true, -6, 6, 2.95f, 3.2f, -19.44f, -19.41f);
        // light roof over the court
        b.Box("IntSky", -6.9f, 6.9f, T, T + .05f, -33.9f, -19.1f); for (int i = 0; i < 6; i++) { float z = -21.3f - i * 2.1f; b.Box("IntBronze", -6.6f, 6.6f, T - .16f, T, z - .05f, z + .05f); } foreach (float x in new[] { -3.3f, 0, 3.3f }) b.Box("IntBronze", x - .05f, x + .05f, T - .16f, T, -33.6f, -19.4f);
        // glass-covered campus model on a black table
        const float W = 1.95f, D = 1.75f, Z = -26.5f; b.Box("IntBlack", -W, W, 0, .76f, Z - D, Z + D); b.Box("IntPlot", -W + .04f, W - .04f, .76f, .775f, Z - D + .04f, Z + D - .04f);
        foreach (int s in new[] { -1, 1 }) { foreach (float x in new[] { -1f, 1 }) Panel(b, "IntSignNavy", true, x - .3f, x + .3f, .2f, .6f, Z + s * D, s, .01f); g.Box("IntGlass", -W, W, .76f, 1.16f, Z + s * D - .008f, Z + s * D + .008f); g.Box("IntGlass", s * W - .008f, s * W + .008f, .76f, 1.16f, Z - D, Z + D); }
        g.Box("IntGlass", -W, W, 1.16f, 1.176f, Z - D, Z + D); b.Make("Int courtyard", o); g.Make("Int courtyard glass", o);
        var t = new MB { m = Matrix4x4.TRS(new Vector3(0, .775f, Z), Quaternion.Euler(0, 180, 0), Vector3.one) }; CampusTable(t); t.Make("Int campus model", o, false);
        foreach (int s in new[] { -1, 1 }) { Set(o, GardenBench, s * 4.9f, 0, -31.9f, s * -40); Set(o, GardenBench, s * 3.3f, 0, -32.6f, s * -12); Set(o, GardenBench, s * 5.4f, 0, -22.3f, 180 + s * 60); }
        Lamp(o, new(0, 7, -23), 16, 14, Cool); Lamp(o, new(0, 7, -30), 16, 14, Cool);
        Blob(Matrix4x4.identity, -W - .1f, W + .1f, Z - D - .1f, Z + D + .1f); foreach (int s in new[] { -1, 1 }) foreach (float z in new[] { -19.6f, -33.4f }) Blob(Matrix4x4.identity, Mathf.Min(s * 5.8f, s * 6.8f), Mathf.Max(s * 5.8f, s * 6.8f), z - .6f, z + .6f);
        foreach (int s in new[] { -1, 1 }) { Edge(shade, new(s * 6.57f, .012f, -33.5f), new(s * 6.57f, .012f, -19.5f), Vector3.left * s, 1.1f, Vector3.up); Edge(shade, new(s * 6.57f, 3.2f, -33), new(s * 6.57f, 3.2f, -20), Vector3.up, .5f, Vector3.left * s); }
        Somebody(4.9f, 0, -31.9f, -40, true); Somebody(-3.3f, 0, -32.6f, 12, true); Somebody(-2.7f, 0, -24.4f, 150, false);
        Flush(o, "courtyard");
    }

    /// The campus in miniature, traced from map.png: px and py are picture pixels, the gate side is towards the lobby.
    static void CampusTable(MB b)
    {
        const float k = .0024f; Vector3 P(float px, float py, float y) => new((px - 750) * k, y, (650 - py) * k); var turn = b.m;
        void House(string wall, string roof, float px, float py, float w, float d, float h, float yaw = 0)
        { b.m = turn * Matrix4x4.TRS(P(px, py, 0), Quaternion.Euler(0, yaw, 0), Vector3.one); w *= k / 2; d *= k / 2; b.Box(wall, -w, w, 0, h, -d, d); b.Box(roof, -w * .9f, w * .9f, h, h + .006f, -d * .9f, d * .9f); b.m = turn; }
        void Lane(float w, params (float x, float y)[] pts) => b.Ribbon("SignGrey", pts.Select(p => P(p.x, p.y, 0)).ToList(), -w * k / 2, w * k / 2, .003f);
        void Field(string mat, float px, float py, float w, float d, float y = .002f) { var c = P(px, py, y); w *= k / 2; d *= k / 2; b.Poly(mat, Vector3.up, c + new Vector3(-w, 0, -d), c + new Vector3(w, 0, -d), c + new Vector3(w, 0, d), c + new Vector3(-w, 0, d)); }
        Lane(16, (625, 1165), (637, 1090), (655, 1030), (685, 922), (712, 760), (770, 655)); Lane(14, (560, 905), (685, 922), (900, 962)); Lane(10, (0, 1055), (100, 1060), (330, 1110), (625, 1190), (830, 1280)); Lane(7, (100, 1050), (200, 600), (260, 290), (320, 55));
        Lane(7, (205, 1080), (300, 600), (390, 180)); Lane(7, (300, 600), (600, 610), (770, 655), (1040, 690), (1200, 690)); Lane(7, (1200, 690), (1155, 900), (1100, 920), (880, 875)); Lane(7, (850, 1020), (920, 660), (960, 480)); Lane(7, (640, 470), (690, 160)); Lane(7, (820, 480), (860, 290)); Lane(6, (640, 420), (820, 430)); Lane(7, (690, 260), (860, 290), (1380, 400)); Lane(7, (1200, 690), (1290, 330), (1330, 120)); Lane(6, (690, 150), (1060, 200), (1140, 270), (1300, 300));
        var ring = Enumerable.Range(0, 32).Select(i => P(475 + 85 * Mathf.Cos(i * Mathf.PI / 16), 885 + 80 * Mathf.Sin(i * Mathf.PI / 16), 0)).ToList(); b.Ribbon("SignGrey", ring, -.012f, .012f, .003f, 0, true); b.m = turn * Matrix4x4.Translate(P(475, 885, 0)); b.Cyl("White", 0, 0, 0, .02f, .02f, .008f, 8); b.m = turn;
        foreach (var (x, y, a) in new[] { (332, 846, 95), (424, 748, 160), (552, 772, 215), (376, 966, 40), (510, 994, -10) }) { House("PaverRed", "White", x, y, 92, 58, .05f, a); House("White", "White", x, y, 26, 66, .062f, a); }
        House("PaverRed", "White", 925, 966, 40, 95, .035f); House("PaverRed", "White", 600, 1162, 60, 14, .035f, 15); House("PaverRed", "White", 592, 1062, 36, 32, .026f); House("PaverRed", "White", 612, 942, 66, 24, .025f, 14);
        foreach (var (x, y, w, d) in new[] { (770, 222, 42, 78), (815, 222, 42, 78), (865, 228, 42, 78), (495, 222, 70, 60), (1010, 262, 72, 34), (905, 382, 42, 150), (950, 340, 80, 40), (938, 442, 58, 30), (352, 495, 42, 80), (586, 550, 44, 58), (590, 494, 58, 38), (792, 482, 40, 72), (715, 474, 30, 70), (970, 560, 20, 110), (995, 530, 40, 20), (995, 580, 40, 20), (1042, 555, 44, 78), (1275, 622, 60, 90), (1236, 776, 60, 38), (1228, 828, 60, 38), (1216, 880, 60, 44), (1195, 232, 70, 38) }) House("PaverRed", "White", x, y, w, d, .028f, 8);
        House("White", "Cream", 1070, 342, 108, 66, .034f, 8); House("White", "Cream", 646, 556, 58, 88, .024f, 8); House("White", "White", 1098, 790, 22, 130, .015f, 8); House("White", "Cream", 730, 116, 78, 34, .018f, 8); House("White", "White", 385, 1090, 280, 34, .016f, 17);
        for (int i = 0; i < 12; i++) House("Cream", "White", 790 + i * 21, 130 + i * 4.5f, 15, 26, .016f, 8);
        foreach (var (x, y) in new[] { (344, 104), (403, 118), (462, 130), (531, 146), (315, 178), (370, 186), (421, 194), (302, 226), (354, 252), (423, 262), (290, 276), (414, 290), (480, 292), (342, 318), (278, 328), (393, 350), (316, 376), (284, 444), (272, 476), (262, 534), (256, 562), (240, 610), (230, 660), (418, 498), (506, 520), (532, 318), (560, 286) }) House("Cream", "RoofCream", x, y, 26, 22, .014f, 10);
        foreach (var (x, y) in new[] { (412, 462), (400, 536), (455, 430) }) House("PaverRed", "PaverRed", x, y, 30, 22, .016f, 25);
        Field("IntField", 990, 805, 130, 60); Field("IntField", 955, 862, 88, 26); Field("IntField", 865, 596, 112, 58); Field("Lawn", 805, 795, 130, 240); Field("IntPool", 1176, 320, 60, 82); Field("IntPool", 1368, 165, 52, 78); Field("IntPool", 1346, 258, 56, 72); Field("IntPool", 1324, 346, 56, 76); b.m = turn * Matrix4x4.Translate(P(354, 656, 0)); b.Disc("IntPool", .09f, .003f, 14); b.m = turn;
        for (int i = 0; i < 150; i++) { float x = R(110, 1400), y = R(60, 1060); if (y > 1165 - (1500 - x) * .1f) continue; b.m = turn * Matrix4x4.Translate(P(x, y, 0)); b.Cyl(i % 3 == 0 ? "IntPlantLeaf" : "IntMuralLeaf", 0, 0, 0, .022f, .009f, .001f, 5); } b.m = turn;
    }

    static void Corridors(Transform o)
    {
        var b = new MB(); const float H = 3.6f;
        b.Box("IntTile", -11, -6.85f, -.2f, 0, -38, -19); b.Box("IntTile", 6.85f, 11, -.2f, 0, -38, -19); b.Box("IntTile", -6.85f, 6.85f, -.2f, 0, -38, -33.85f);
        foreach (int s in new[] { -1, 1 })
        {
            foreach (float e in new[] { 7.55f, 10.45f }) b.Poly("IntBlack", Vector3.up, new(s * e - .2f, .006f, -37.8f), new(s * e + .2f, .006f, -37.8f), new(s * e + .2f, .006f, -19.2f), new(s * e - .2f, .006f, -19.2f));
            b.Box("IntCeilingTile", Mathf.Min(s * 7, s * 11), Mathf.Max(s * 7, s * 11), H, H + .2f, -38, -19); for (float z = -21.5f; z > -38; z -= 4) { b.Box("IntCeiling", Mathf.Min(s * 7.15f, s * 10.85f), Mathf.Max(s * 7.15f, s * 10.85f), H - .3f, H, z - .15f, z + .15f); CeilingLight(b, s * 9, z - 2, H, .6f, .6f); }
        }
        b.Box("IntCeilingTile", -7, 7, H, H + .2f, -38, -34); foreach (float x in new[] { -4.5f, 0, 4.5f }) CeilingLight(b, x, -36, H);
        // outer walls: classroom and lab side, and the back wall with the library and auditorium doors
        Wall(b, "IntWhite", false, -38, -19.15f, -11, 4.6f, .3f, true, new Hole(-21.4f, 1.6f, 2.4f), new Hole(-30, 1.6f, 2.4f)); DoorTrim(b, false, -21.4f, 1.6f, 2.4f, -11, -1); DoorTrim(b, false, -30, 1.6f, 2.4f, -11, -1);
        Wall(b, "IntWhite", true, -23.15f, 21.15f, -38, 5.6f, .3f, true, new Hole(-5, 1.8f, 2.4f), new Hole(7, 1.8f, 2.4f)); DoorTrim(b, true, -5, 1.8f, 2.4f, -38, -1); DoorTrim(b, true, 7, 1.8f, 2.4f, -38, -1);
        ShutDoor(b, false, -25.4f, -10.85f, 1); ShutDoor(b, false, -34.6f, -10.85f, 1); ShutDoor(b, false, -26, 10.85f, -1); ShutDoor(b, false, -31.5f, 10.85f, -1); ShutDoor(b, true, 1, -37.85f, 1);
        Panel(b, "IntSignNavy", true, -6.25f, -3.75f, 2.62f, 3.02f, -37.85f, 1, .04f); Text(b, "SignWhite", "CENTRAL LIBRARY", new(-5, 2.82f, -37.805f), Vector3.forward, .16f);
        foreach (int s in new[] { -1, 1 }) { Panel(b, "IntDoor", true, s * 9 - .9f, s * 9 + .9f, 1, 2.1f, -37.85f, 1, .03f); Panel(b, "IntCork", true, s * 9 - .83f, s * 9 + .83f, 1.07f, 2.03f, -37.85f, 1, .035f); }     // notice boards
        b.Make("Int corridors", o); Set(o, Potted, -10.3f, 0, -37.3f); Set(o, Potted, 10.3f, 0, -37.3f, 70);
        foreach (int s in new[] { -1, 1 }) { Lamp(o, new(s * 9, 2.5f, -23.5f), 3.6f, 9, Warm); Lamp(o, new(s * 9, 2.5f, -33), 3.6f, 9, Warm); }
        foreach (int s in new[] { -1, 1 })
        {
            Cove(Mathf.Min(s * 7.15f, s * 10.85f), Mathf.Max(s * 7.15f, s * 10.85f), -37.85f, -19.15f, 0, H, .8f, false); Notices(At(0, 0, 0), new(s * 9, 1.55f, -37.815f), Vector3.forward, 1.58f, .92f, 11 + s);
            Panel(At(0, 0, 0), "IntDoor", false, -28.9f, -27.1f, 1.1f, 2.1f, s * 10.85f, -s, .03f); Panel(At(0, 0, 0), "IntCork", false, -28.83f, -27.17f, 1.17f, 2.03f, s * 10.85f, -s, .035f); Notices(At(0, 0, 0), new(s * 10.815f, 1.6f, -28), Vector3.left * s, 1.6f, .84f, 21 + s);
            Extinguisher(At(s * 10.84f, 0, -24.1f, s * -90)); Bin(At(s * 10.5f, 0, -33.2f));
        }
        Somebody(-9.9f, 0, -27.6f, -80, false); Somebody(9.2f, 0, -30.2f, 10, false); Somebody(9.9f, 0, -29.5f, 220, false);
        Flush(o, "corridors");
    }

    static void Classroom(Transform o)
    {
        var b = new MB(); const float H = 3.9f; b.Box("IntTile", -21.2f, -11, -.2f, 0, -28, -19);
        Wall(b, "IntWhite", false, -28, -19, -21, H, .3f, true, new Hole(-21.8f, 2.2f, 2.8f, .9f), new Hole(-25.4f, 2.2f, 2.8f, .9f)); Outlook(b, false, -21.8f, 2.2f, .9f, 2.8f, -21, 1); Outlook(b, false, -25.4f, 2.2f, .9f, 2.8f, -21, 1);
        Wall(b, "IntWhite", true, -23.15f, -11, -28, H, .3f, true); b.Box("IntCeilingTile", -21.15f, -11, H, H + .2f, -28.1f, -19); b.Box("IntWhite", -21, -11.15f, 0, H, -19.17f, -19.15f);
        Panel(b, "Steel", true, -18.3f, -14.7f, .92f, 2.28f, -19.17f, -1, .025f); Panel(b, "IntBoard", true, -18.25f, -14.75f, .97f, 2.23f, -19.17f, -1, .03f);
        foreach (float x in new[] { -18.5f, -13.5f }) foreach (float z in new[] { -21.5f, -25.5f }) CeilingLight(b, x, z, H, 1.2f, .3f); b.Make("Int classroom", o);
        for (int r = 0; r < 5; r++) for (int i = 0; i < 6; i++) Set(o, StudentChair, (i < 3 ? -20.1f : -15.6f) + i % 3 * 1.0f + (i < 3 ? 0 : .2f), 0, -23.3f - r * .95f, R(-7, 7));
        Set(o, Desk, -19.3f, 0, -20.7f, 180); FanAt(o, -18.5f, H, -23.5f); FanAt(o, -13.5f, H, -23.5f, 50);
        Lamp(o, new(-16, 2.7f, -21.6f), 4.5f, 8, Cool); Lamp(o, new(-16, 2.7f, -25.6f), 4.5f, 8, Cool);
        Cove(-20.85f, -11.15f, -27.85f, -19.17f, 0, H); Clock(-16.5f, 2.75f, -19.18f, 180); Bin(At(-11.6f, 0, -19.7f));
        for (int k = 0; k < 9; k++) { int r = k * 7 % 5, i = k * 5 % 6; float x = (i < 3 ? -20.1f : -15.6f) + i % 3 * 1.0f + (i < 3 ? 0 : .2f), z = -23.3f - r * .95f; if (k % 3 != 2) Bag(At(x - .36f, 0, z + .05f, 20 + k * 40), k); if (k % 2 == 0) Papers(At(x + .165f, .702f, z + .22f, 180), k, 1); else Pile(At(x + .165f, .702f, z + .22f), k, 2); }
        foreach (var (r, i) in new[] { (0, 1), (1, 4), (2, 0), (0, 5) }) Somebody((i < 3 ? -20.1f : -15.6f) + i % 3 * 1.0f + (i < 3 ? 0 : .2f), 0, -23.3f - r * .95f, 0, true);
        Flush(o, "classroom");
    }

    static void ComputerLab(Transform o)
    {
        var b = new MB(); const float H = 3.9f; b.Box("IntTile", -23.2f, -11, -.2f, 0, -38, -28);
        Wall(b, "IntCream", false, -38, -28, -23, H, .3f, true, new Hole(-30.5f, 2.4f, 2.8f, .9f), new Hole(-35, 2.4f, 2.8f, .9f)); foreach (float z in new[] { -30.5f, -35 }) Outlook(b, false, z, 2.4f, .9f, 2.8f, -23, 1, 2, "IntBronze", "IntSheer");      // blinds down
        b.Box("IntCeilingTile", -23.15f, -11, H, H + .2f, -38, -27.9f);
        Picture(b, "IntPoster", -17, 1.15f, -37.82f, 6, 2.6f, 1); Panel(b, "IntSignNavy", true, -17 - 3.04f, -17 + 3.04f, 1.11f, 3.79f, -37.85f, 1, .02f); ShutDoor(b, true, -12.6f, -37.85f, 1);
        Panel(b, "IntSignNavy", false, -33.1f, -32.4f, 1.6f, 2.6f, -22.85f, 1); foreach (float x in new[] { -20f, -15 }) foreach (float z in new[] { -30f, -33, -36 }) CeilingLight(b, x, z, H, 1.2f, .3f); b.Make("Int computer lab", o);
        for (int r = 0; r < 4; r++) { Set(o, ComputerRow(r % 3), -20.6f, 0, -29.9f - r * 1.95f); Set(o, ComputerRow((r + 1) % 3), -15.2f, 0, -29.9f - r * 1.95f); }
        Lamp(o, new(-20, 2.7f, -33), 5.5f, 9, Cool); Lamp(o, new(-14.5f, 2.7f, -33), 5.5f, 9, Cool);
        Cove(-22.85f, -11.15f, -37.85f, -28.15f, 0, H); Clock(-22.84f, 3.2f, -32.75f, 90); Bin(At(-11.6f, 0, -37.3f)); for (int k = 0; k < 5; k++) Bag(At((k % 2 == 0 ? -22.2f : -13.7f) + k * .1f, 0, -30.3f - k * 1.95f % 6, k * 70), k + 1);
        Flush(o, "computer lab");
    }

    static void Theatre(Transform o)
    {
        var b = new MB(); const float H = 6.4f, first = 15.5f, deep = 1.15f, rise = .3f; const int rows = 11;
        b.Box("IntPlanks", 11, 30.2f, -.2f, 0, -35.2f, -19);
        Wall(b, "IntWhite", false, -38.15f, -19, 11, H, .3f, true, new Hole(-21.3f, 1.6f, 2.4f)); DoorTrim(b, false, -21.3f, 1.6f, 2.4f, 11, 1); Wall(b, "IntWhite", true, 11, 30.15f, -35, H, .3f, true); Wall(b, "IntWhite", false, -35, -19, 30, H, .3f, false);
        b.Box("IntWhite", 11.15f, 30, 0, H, -19.27f, -19.15f); b.Box("IntCeilingTile", 11, 30.15f, H, H + .2f, -35.15f, -19);
        for (int i = 0; i < rows; i++)
        {
            float x = first + i * deep, y = (i + 1) * rise, end = i == rows - 1 ? 29.85f : x + deep; b.Box("IntPlanks", x, end, 0, y, -34.85f, -19.27f);
            b.Box("IntPlanks", x - .42f, x, 0, y - rise / 2, -27.8f, -26.2f); b.Box("IntStrip", x - .004f, x, y - .035f, y - .015f, -26.15f, -19.4f); b.Box("IntStrip", x - .004f, x, y - .035f, y - .015f, -34.7f, -27.85f);
            foreach (float z in new[] { -30.85f, -23.15f }) Set(o, LectureBench, x + .62f, y, z, -90);
        }
        // brown wall strips with warm edge light
        for (float x = 13; x < 29.5f; x += 2.4f) foreach (int s in new[] { 0, 1 }) { float f = s == 0 ? -34.85f : -19.27f; int n = s == 0 ? 1 : -1; Panel(b, "IntWalnutUp", true, x - .28f, x + .28f, 0, H, f, n, .10f); Panel(b, "IntStrip", true, x + .28f, x + .31f, .1f, H, f, n, .04f); }
        // front: low platform, dark screens, board
        b.Box("IntPlanks", 11.15f, 13.4f, 0, .18f, -34.75f, -24.6f); Panel(b, "IntPlastic", false, -33.4f, -28.2f, 1.2f, 3.9f, 11.15f, 1, .10f); Panel(b, "IntGreyCloth", false, -33.3f, -28.3f, 1.3f, 3.8f, 11.15f, 1, .105f); Panel(b, "IntPlastic", false, -30.83f, -30.77f, 1.2f, 3.9f, 11.15f, 1, .11f); Panel(b, "IntBoard", false, -27.4f, -24.9f, 1.1f, 2.4f, 11.15f, 1, .04f);
        for (float x = 13.5f; x < 29; x += 3.6f) foreach (float z in new[] { -31f, -27, -23 }) CeilingLight(b, x, z, H, 1.2f, .3f); b.Make("Int theatre", o);
        Set(o, Podium, 12.6f, .18f, -33.2f, 90); Lamp(o, new(14, 3.6f, -27), 13, 13, Cool); Lamp(o, new(20.5f, 4.4f, -27), 11, 13, Cool); Lamp(o, new(26.5f, 5.0f, -27), 6, 11, Cool);
        Cove(11.15f, 29.85f, -34.85f, -19.27f, 0, H, 1.3f); Clock(11.17f, 4.4f, -26.1f, 90);
        for (int i = 0; i < rows; i++) { float x = first + i * deep, y = (i + 1) * rise; Edge(shade, new(x - .006f, .008f + y - rise, -34.8f), new(x - .006f, .008f + y - rise, -19.3f), Vector3.left, .28f, Vector3.up); if (i % 2 == 0) Papers(At(x + .29f, y + .78f, -29.4f + i * .3f, 90), i, 2); else Pile(At(x + .29f, y + .78f, -24.6f + i * .25f, 90), i, 2); if (i % 3 == 1) Bag(At(x + .30f, y, -21.2f, 90), i); }
        foreach (var (i, z) in new[] { (1, -29.5f), (2, -24.1f), (2, -31.2f), (4, -30.3f), (5, -22.6f) }) Somebody(first + i * deep + .79f, (i + 1) * rise, z, -90, true); Somebody(12.55f, .18f, -31.6f, 90, false);
        Flush(o, "theatre");
    }

    static void Library(Transform o)
    {
        var b = new MB(); const float H = 4.2f; b.Box("IntTile", -15.2f, 21.2f, -.2f, 0, -54.2f, -38);
        var high = new[] { -12.5f, -8, -3.5f, 1 }; Wall(b, "IntCream", true, -15.15f, 3, -52, H, .3f, true, high.Select(x => new Hole(x, 1.8f, 3.8f, 2.5f)).ToArray()); Wall(b, "IntCream", false, -52, -38, -15, H, .3f, true);
        foreach (float x in high) { Outlook(b, true, x, 1.8f, 2.5f, 3.8f, -52, 1, 2, "IntBronze", "IntSheer"); foreach (int s in new[] { -1, 1 }) Curtain(b, x + s * 1.14f - .25f, x + s * 1.14f + .25f, 2.3f, 3.95f, -51.74f, 1, 5); Beam(b, "Steel", new(x - 1.45f, 3.97f, -51.74f), new(x + 1.45f, 3.97f, -51.74f), .03f, .03f); }
        b.Box("IntCeilingTile", -15.15f, 3, H, H + .2f, -52.15f, -38); foreach (float x in new[] { -9f, -3 }) b.Box("IntCeiling", x - .15f, x + .15f, H - .35f, H, -51.85f, -38.15f);
        foreach (float x in new[] { -12f, -6, 0 }) foreach (float z in new[] { -40.5f, -44.8f, -49 }) CeilingLight(b, x, z, H, 1.2f, .3f);
        // printed banner behind the librarian's desk
        Panel(b, "IntSignNavy", false, -42, -38.9f, .8f, 3.5f, 2.85f, -1, .03f); Text(b, "IntGold", "CENTRAL", new(2.815f, 3.05f, -40.45f), Vector3.left, .26f); Text(b, "IntGold", "LIBRARY", new(2.815f, 2.65f, -40.45f), Vector3.left, .26f); Panel(b, "IntPodium", false, -41.6f, -39.3f, 1.55f, 2.35f, 2.85f, -1, .035f); Panel(b, "IntBooks", false, -41.55f, -39.35f, 1.80f, 2.16f, 2.85f, -1, .04f);
        for (int i = 0; i < 3; i++) Panel(b, "IntSignBlue", false, -41.6f + i * .8f, -40.9f + i * .8f, .95f, 1.4f, 2.85f, -1, .035f); b.Make("Int library", o);
        for (int i = 0; i < 12; i++) if (i != 11) Set(o, BookShelf(i % 3), -14.84f, 0, -50.4f + i * 1.02f, 90); for (int i = 0; i < 15; i++) Set(o, BookShelf((i + 1) % 3), -13.4f + i * 1.02f, 0, -51.84f);
        for (int i = 0; i < 7; i++) { Set(o, BookShelf((i + 2) % 3), -12.4f, 0, -49 + i * 1.02f, 90); Set(o, BookShelf(i * 2 % 3), -12.4f, 0, -49 + i * 1.02f, -90); }
        foreach (float x in new[] { -9f, -4.5f, -.1f }) foreach (float z in new[] { -43.4f, -47.9f }) Set(o, LibraryTable, x, 0, z, x * 13 + z * 7);
        Set(o, Desk, 1.2f, 0, -40.2f, -90); FanAt(o, -6, H, -45.6f); FanAt(o, 0, H, -45.6f, 40); Set(o, AirCon, -14.6f, 0, -38.6f, 135);
        Lamp(o, new(-10, 2.8f, -42), 5.5f, 10, Warm); Lamp(o, new(-1.5f, 2.8f, -42), 5.5f, 10, Warm); Lamp(o, new(-6, 2.8f, -48.5f), 6, 11, Warm);
        Cove(-14.85f, 2.85f, -51.85f, -38.15f, 0, H, 1.1f); Clock(-1.5f, 3.2f, -38.16f, 180); Bin(At(2.4f, 0, -42.6f)); int seat = 0;
        foreach (float x in new[] { -9f, -4.5f, -.1f }) foreach (float z in new[] { -43.4f, -47.9f }) { seat++; Pile(At(x + .32f, .764f, z - .20f, seat * 50), seat, 2 + seat % 3); Papers(At(x - .35f, .764f, z + .18f, seat * 60), seat, 2); if (seat % 2 == 0) Bag(At(x + 1.45f, 0, z + .75f, seat * 35), seat); if (seat % 3 == 1) Bottle(At(x, .764f, z + .4f)); }
        foreach (var (x, z, k) in new[] { (-9f, -43.4f, 1), (-9f, -43.4f, 4), (-4.5f, -47.9f, 2), (-.1f, -43.4f, 3) }) { float yaw = x * 13 + z * 7 + k * 60 + 30; var p = Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, -1.10f); Somebody(x + p.x, 0, z + p.z, yaw, true); } Somebody(-11.2f, 0, -46.2f, -90, false);
        Flush(o, "library");
    }

    static void Auditorium(Transform o)
    {
        var b = new MB(); const float H = 5; Wall(b, "IntCream", false, -54.15f, -38, 3, 5.6f, .3f, true);
        var side = new[] { -42f, -46.5f, -51 }; Wall(b, "IntWhite", false, -54.15f, -38, 21, H, .3f, true, side.Select(z => new Hole(z, 1.8f, 3.4f, 1)).ToArray()); foreach (float z in side) Outlook(b, false, z, 1.8f, 1, 3.4f, 21, -1, 2, "IntBronze", "IntSheer");
        Wall(b, "IntWhite", true, 3, 21, -54, H, .3f, true); b.Box("IntCeilingTile", 3, 21.15f, H, H + .2f, -54.15f, -38); foreach (float z in new[] { -42.5f, -48 }) b.Box("IntCeiling", 3.15f, 20.85f, H - .4f, H, z - .2f, z + .2f); b.Box("IntCeiling", 3.15f, 20.85f, H - .55f, H, -39.2f, -38.15f);
        Panel(b, "IntPlastic", true, 10.2f, 14.2f, 1.75f, 4.05f, -38.15f, -1, .08f); Panel(b, "IntScreen", true, 10.28f, 14.12f, 1.83f, 3.97f, -38.15f, -1, .085f); Panel(b, "IntSignNavy", true, 4.1f, 5.1f, .1f, 2.3f, -38.15f, -1, .05f);
        for (int i = 0; i < 5; i++) Panel(b, i % 2 == 0 ? "IntPodium" : "IntSignSky", true, 15 + i * .9f, 15.24f + i * .9f, 2 + i % 3 * .3f, 2.24f + i % 3 * .3f, -38.15f, -1, .02f);      // small framed craft pictures
        foreach (float x in new[] { 7f, 12, 17 }) foreach (float z in new[] { -40.8f, -45.2f, -50.5f }) CeilingLight(b, x, z, H, 1.2f, .3f); b.Make("Int auditorium", o);
        for (int r = 0; r < 9; r++) foreach (float x in new[] { 8.5f, 15.5f }) Set(o, SeatRow, x, 0, -43.8f - r * 1.05f);
        Set(o, Podium, 16.6f, 0, -39.6f, 180); foreach (float x in new[] { 8.5f, 15.5f }) foreach (float z in new[] { -45.2f, -50.5f }) FanAt(o, x, H, z, x * 11 + z);
        Lamp(o, new(12, 3.5f, -41), 8, 12, Cool); Lamp(o, new(8, 3.5f, -48), 7, 11, Cool); Lamp(o, new(16, 3.5f, -48), 7, 11, Cool);
        Cove(3.15f, 20.85f, -53.85f, -38.15f, 0, H, 1.3f); Clock(18.2f, 3.6f, -38.16f, 180); Extinguisher(At(3.16f, 0, -40.6f, 90));
        foreach (var (r, i, x) in new[] { (0, 2, 8.5f), (0, 3, 8.5f), (1, 6, 15.5f), (2, 1, 15.5f), (3, 5, 8.5f), (4, 3, 15.5f) }) Somebody(x + (i - 4) * .6f, 0, -43.8f - r * 1.05f, 0, true);
        Flush(o, "auditorium");
    }

    static void Upstairs(Transform o)
    {
        var b = new MB { m = Matrix4x4.Translate(Vector3.up * Up) }; const float H = 3.4f;
        // corridor above the lobby, with a tall window over the entrance
        Wall(b, "IntCream", true, -16, 16, -7, H, .3f, true, new Hole(0, 6, 3, .5f), new Hole(-10, 3, 2.7f, .9f), new Hole(10, 3, 2.7f, .9f)); Outlook(b, true, 0, 6, .5f, 3, -7, -1, 5); foreach (int s in new[] { -1, 1 }) Outlook(b, true, s * 10, 3, .9f, 2.7f, -7, -1);
        Wall(b, "IntCream", false, -11, -7, -16, H, .3f, true, new Hole(-8.7f, 2.6f, 2.8f)); Wall(b, "IntCream", false, -19, -7, 16, H, .3f, true); Wall(b, "IntCream", true, -16, 16, -11, H, .3f, true, new Hole(-2.4f, 1.8f, 2.4f)); DoorTrim(b, true, -2.4f, 1.8f, 2.4f, -11, 0);
        b.Box("IntCeiling", -16.15f, 16.15f, H, H + .2f, -19.05f, -6.85f); foreach (float x in new[] { -13f, -6.5f, 0, 6.5f, 13 }) CeilingLight(b, x, -9, H); foreach (float x in new[] { -13.2f, -8.4f, 5, 11 }) ShutDoor(b, true, x, -10.85f, 1);
        // conference room: wavy white boards, dark curtains, walnut and marble screen wall
        Wall(b, "IntRibs", false, -19, -11.15f, -4, H, .3f, true); var win = new[] { 2.5f, 7, 11.5f }; Wall(b, "IntRibs", true, -4, 16, -18.9f, H, .3f, true, win.Select(x => new Hole(x, 1.7f, 2.7f, .5f)).ToArray()); b.Box("IntRibs", -3.85f, -3.3f, .15f, H, -11.17f, -11.15f); b.Box("IntRibs", -1.5f, 15.85f, .15f, H, -11.17f, -11.15f);
        foreach (float x in win)
        {
            Outlook(b, true, x, 1.7f, .5f, 2.7f, -18.9f, 1, 2, "White", "IntSheer"); foreach (int s in new[] { -1, 1 }) Curtain(b, x + s * 1.04f - .32f, x + s * 1.04f + .32f, .02f, 2.95f, -18.62f, 1, 6); b.Box("IntCurtain", x - 1.4f, x + 1.4f, 2.93f, 3.05f, -18.72f, -18.52f);
        }
        void Art(float x, float f, int n) { Panel(b, "IntGold", true, x - .2f, x + .2f, 1.4f, 2.7f, f, n, .03f); Panel(b, "SignWhite", true, x - .16f, x + .16f, 1.44f, 2.66f, f, n, .035f); Panel(b, "IntMuralBark", true, x - .09f, x + .09f, 1.55f, 2.55f, f, n, .04f); for (int i = 0; i < 6; i++) Panel(b, i % 2 == 0 ? "IntGold" : "IntMuralPale", true, x - .06f + i % 3 * .03f, x + i % 3 * .03f, 1.6f + i * .155f, 1.7f + i * .155f, f, n, .045f); }
        Art(4.75f, -18.75f, 1); Art(9.25f, -18.75f, 1); foreach (float x in new[] { 1f, 5.5f, 10 }) Art(x, -11.17f, -1);
        Panel(b, "IntWalnutUp", false, -18.7f, -11.2f, .15f, H, 15.85f, -1, .05f); Panel(b, "IntMarble", false, -16.7f, -13.3f, .15f, H, 15.85f, -1, .09f); Panel(b, "IntPlastic", false, -16.1f, -13.9f, 1.1f, 2.4f, 15.85f, -1, .14f); Panel(b, "IntScreen", false, -16.05f, -13.95f, 1.15f, 2.35f, 15.85f, -1, .145f);
        foreach (float z in new[] { -17.7f, -12.3f }) for (int i = 0; i < 4; i++) { b.Box("IntPodium", 15.5f, 15.8f, .9f + i * .5f, .93f + i * .5f, z - .45f, z + .45f); b.Cyl("IntGold", 15.65f, z - .2f + i % 2 * .4f, .93f + i * .5f, 1.15f + i * .5f, .06f, .035f, 8); }
        // stepped ceiling with a hidden light line
        foreach (var (x0, x1, z0, z1) in new[] { (-3.85f, 15.85f, -18.75f, -17.7f), (-3.85f, 15.85f, -12.2f, -11.15f), (-3.85f, -2.8f, -17.7f, -12.2f), (14.8f, 15.85f, -17.7f, -12.2f) }) b.Box("IntCeiling", x0, x1, H - .28f, H, z0, z1);
        foreach (float z in new[] { -17.66f, -12.24f }) b.Box("IntPanelLight", -2.7f, 14.7f, H - .22f, H - .16f, z - .03f, z + .03f); foreach (float x in new[] { -2.76f, 14.76f }) b.Box("IntPanelLight", x - .03f, x + .03f, H - .22f, H - .16f, -17.6f, -12.3f); for (int i = 0; i < 6; i++) foreach (float z in new[] { -16.2f, -13.7f }) CeilingLight(b, -1.2f + i * 2.9f, z, H, .22f, .22f);
        // U-shaped table, open towards the screen
        void Top(float x0, float x1, float z0, float z1) { Round(b, x1 - x0 < 1 ? "IntWalnutUp" : "IntWalnut", x0, x1, .72f, .78f, z0, z1, .014f); }
        Top(.6f, 13, -16.9f, -16.05f); Top(.6f, 13, -14.05f, -13.2f); Top(.6f, 1.45f, -16.05f, -14.05f); b.Box("IntWalnut", 1.4f, 13, .05f, .72f, -16.15f, -16.1f); b.Box("IntWalnut", 1.4f, 13, .05f, .72f, -14, -13.95f); b.Box("IntWalnut", 1.4f, 1.45f, .05f, .72f, -16.1f, -14); foreach (float z in new[] { -16.5f, -13.6f }) b.Box("IntWalnut", 12.9f, 12.95f, 0, .72f, z - .35f, z + .35f);
        for (int i = 0; i < 7; i++) foreach (float z in new[] { -16.4f, -13.7f }) { float x = 2.1f + i * 1.7f; b.m = Matrix4x4.Translate(new Vector3(x, Up + .78f, z)); Bottle(b); b.m *= Matrix4x4.Translate(new Vector3(.3f, 0, 0)); b.Cyl("SignWhite", 0, 0, 0, .075f, .026f, .038f, 12); b.Disc("Bark", .034f, .062f, 12); b.m *= Matrix4x4.TRS(new Vector3(-.62f, 0, z < -15 ? -.10f : .10f), Quaternion.Euler(0, z < -15 ? 0 : 180, 0), Vector3.one); if (i % 3 != 1) Papers(b, i + (z < -15 ? 0 : 20), 2); b.m = Matrix4x4.Translate(Vector3.up * Up); }
        b.Make("Int upstairs", o); CampusBuilder.Model("Crest", new(-3.83f, Up + 2.35f, -15.05f), 90, o, .8f);
        for (int i = 0; i < 9; i++) { float x = 1.5f + i * 1.32f; Set(o, ConferenceChair, x, Up, -17.2f, R(-9, 9)); Set(o, ConferenceChair, x, Up, -12.9f, 180 + R(-9, 9)); } for (int i = 0; i < 3; i++) Set(o, ConferenceChair, .3f, Up, -16 + i * .95f, 90);
        Set(o, AirCon, -3.4f, Up, -18.3f, 45); Set(o, AirCon, 15.2f, Up, -11.65f, -135); Set(o, Potted, 15.3f, Up, -10.4f); Set(o, Potted, -15.3f, Up, -10.4f, 40);
        Lamp(o, new(1.5f, Up + 2.2f, -15), 5, 9, Warm); Lamp(o, new(10.5f, Up + 2.2f, -15), 5, 9, Warm); foreach (int s in new[] { -1, 1 }) Lamp(o, new(s * 8, Up + 2.3f, -9), 3.6f, 10, Warm);
        Cove(-15.85f, 15.85f, -10.85f, -7.15f, Up, Up + H, .9f); Cove(-3.85f, 15.85f, -18.75f, -11.17f, Up, Up + H - .28f, .9f); Blob(Matrix4x4.identity, .5f, 13.1f, -16.9f, -13.2f, Up + .009f); Extinguisher(At(-1.0f, Up, -10.84f)); Bin(At(15.3f, Up, -18.2f));
        Somebody(1.5f + 2 * 1.32f, Up, -17.2f, 0, true); Somebody(1.5f + 4 * 1.32f, Up, -12.9f, 180, true); Somebody(1.5f + 5 * 1.32f, Up, -17.2f, 0, true); Somebody(.3f, Up, -15.05f, 90, true); Somebody(9, Up, -8, 180, false);
        Flush(o, "upstairs");
    }
}
