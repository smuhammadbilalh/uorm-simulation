using UnityEngine;

/// Abdur Rehman Multipurpose Hall. Origin: inside of the front door, floor level; -Z leads to the stage.
/// Main floor 24 x 37.5 m, balcony at 4 m on three sides, stage and LED wall at the far end.
public static partial class InteriorBuilder
{
    static void Hall(Transform root)
    {
        const float X = 12, L = -44, stage = -37.5f, Eave = 8.4f, Ridge = 11.8f, Bal = 4;
        var rooms = new[] { Area("Abdur Rehman Multipurpose Hall", -X, X, -1, 12, L, 1) };
        var o = Shell(root, "Multipurpose hall interior", HallDoor, HallDoorYaw, new Vector3(0, 0, -3.2f), rooms, new Vector3(0, 5.5f, -22), new Vector3(28, 14, 50));
        var b = new MB(); b.Box("IntTerrazzo", -X - .2f, X + .2f, -.2f, 0, stage, .2f);

        // side walls: grey below, tall dark-framed windows on both levels
        foreach (int s in new[] { -1, 1 })
        {
            var holes = new Hole[7]; for (int i = 0; i < 7; i++) holes[i] = new Hole(-3.5f - i * 5.2f, 1.9f, 3.1f, .9f);
            Wall(b, "IntWhite", false, stage, 0, s * X, Bal, .3f, false, holes); foreach (var h in holes) Outlook(b, false, h.pos, h.w, h.y0, h.y1, s * X, -s, 3, "IntDoorDark");
            foreach (var h in holes) Panel(b, "IntGreyWall", false, h.pos - 2.6f, h.pos + 2.6f, 0, .85f, s * (X - .15f), -s, .02f);
            b.m = Matrix4x4.Translate(Vector3.up * Bal); for (int i = 0; i < 7; i++) { holes[i].y0 = 1.4f; holes[i].y1 = 3.4f; }
            Wall(b, "IntWhite", false, stage, 0, s * X, Eave - Bal, .3f, false, holes); foreach (var h in holes) Outlook(b, false, h.pos, h.w, h.y0, h.y1, s * X, -s, 3, "IntDoorDark"); b.m = Matrix4x4.identity;
            // stage side walls and the wall closing the aisle
            b.Box("IntWhite", Mathf.Min(s * 9, s * 9.3f), Mathf.Max(s * 9, s * 9.3f), 0, Eave + 2, L, stage); b.Box("IntWhite", Mathf.Min(s * 9, s * X), Mathf.Max(s * 9, s * X), 0, Eave + 2, stage - .3f, stage); ShutDoor(b, true, s * 10.6f, stage, 1);
        }
        // end wall with the front door, round-headed windows above
        Wall(b, "IntWhite", true, -X - .15f, X + .15f, 0, Eave + 4, .3f, false, new Hole(0, 2.4f, 3)); Outlook(b, true, 0, 2.4f, 0, 3, 0, -1, 2, "IntDoorDark"); Panel(b, "IntGreyWall", true, -X, -1.25f, 0, .85f, -.15f, -1, .02f); Panel(b, "IntGreyWall", true, 1.25f, X, 0, .85f, -.15f, -1, .02f);
        void EndWindow(float x, float y, float w, float h) { Panel(b, "IntDoorDark", true, x - w / 2 - .1f, x + w / 2 + .1f, y - .1f, y + h + .1f, -.15f, -1, .05f); Panel(b, "IntSheer", true, x - w / 2, x + w / 2, y, y + h, -.15f, -1, .06f); foreach (float k in new[] { -.25f, 0, .25f }) Panel(b, "IntDoorDark", true, x + k * w - .025f, x + k * w + .025f, y, y + h, -.15f, -1, .08f); Panel(b, "IntDoorDark", true, x - w / 2, x + w / 2, y + h * .6f, y + h * .6f + .05f, -.15f, -1, .08f); }
        EndWindow(0, 5.4f, 2.2f, 2.6f); EndWindow(-5, 5.4f, 1.7f, 1.6f); EndWindow(5, 5.4f, 1.7f, 1.6f); EndWindow(0, 9.6f, 2, 1.1f);

        // white pitched roof on dark arched trusses
        foreach (int s in new[] { -1, 1 }) b.Poly("IntRoofBoards", new Vector3(-s, -3, 0), new(s * (X + .2f), Eave, .2f), new(0, Ridge, .2f), new(0, Ridge, L - .2f), new(s * (X + .2f), Eave, L - .2f));
        float Roof(float x) => Mathf.Lerp(Ridge, Eave, Mathf.Abs(x) / X) - .12f; float Bow(float x) => 7.7f + 2.5f * (1 - x * x / (X * X));
        for (int t = 0; t < 8; t++)
        {
            float z = -4 - t * 5.2f; Vector3 A(float x) => new(x, Bow(x), z); Vector3 T(float x) => new(x, Roof(x), z);
            foreach (int s in new[] { -1, 1 }) Beam(b, "IntCladding", T(0), T(s * 11.85f), .16f, .22f);
            for (int i = 0; i < 12; i++) { float x = -11.8f + i * 23.6f / 12, q = x + 23.6f / 12; Beam(b, "IntCladding", A(x), A(q), .15f, .24f); if (i > 0) Beam(b, "IntCladding", A(x), T(x), .10f, .12f); Beam(b, "IntCladding", i % 2 == 0 ? A(x) : T(x), i % 2 == 0 ? T(q) : A(q), .08f, .10f); }
            Beam(b, "IntCladding", new(-11.8f, 8.15f, z), new(11.8f, 8.15f, z), .08f, .10f); foreach (float x in new[] { -6f, 0, 6 }) { b.Cyl("IntPlastic", x, z + 2.6f, 8.6f, 9.8f, .012f, .012f, 5); b.Cyl("IntPlastic", x, z + 2.6f, 8.35f, 8.6f, .28f, .06f, 12); b.m = Matrix4x4.TRS(new Vector3(x, 8.36f, z + 2.6f), Quaternion.Euler(180, 0, 0), Vector3.one); b.Disc("IntPanelLight", .25f, 0, 12); b.m = Matrix4x4.identity; }
        }
        foreach (float x in new[] { -8f, -4, 4, 8 }) Beam(b, "IntCladding", new(x, Roof(x) + .02f, .1f), new(x, Roof(x) + .02f, L), .09f, .12f);
        b.Make("Int hall", o);

        // balcony, columns clad in dark brown boards, railings, two stairs beside the front door
        var c = new MB(); const float In = 9, back = -3.2f, gap = -1.6f;
        foreach (int s in new[] { -1, 1 })
        {
            c.Box("IntBalcony", Mathf.Min(s * In, s * (X - .15f)), Mathf.Max(s * In, s * (X - .15f)), Bal - .35f, Bal, stage, back); c.Box("IntBalcony", Mathf.Min(s * 9.85f, s * (X - .15f)), Mathf.Max(s * 9.85f, s * (X - .15f)), Bal - .35f, Bal, back, -.15f);
            c.Box("IntBalcony", Mathf.Min(s * (In - .06f), s * (In + .1f)), Mathf.Max(s * (In - .06f), s * (In + .1f)), Bal - .6f, Bal + .08f, stage, back - .1f);
            for (int i = 0; i < 7; i++)
            {
                float z = -4 - i * 5.2f, x = s * 9.55f; if (z < stage) continue;
                for (float y = 0; y < Eave - .1f; y += .42f) { c.Box("IntCladding", x - .40f, x + .40f, y, y + .39f, z - .40f, z + .40f); } c.Box("IntPlastic", x - .37f, x + .37f, 0, Eave + .4f, z - .37f, z + .37f);
            }
            BalconyRail(c, new(s * In, Bal + .08f, stage + .1f), new(s * In, Bal + .08f, back));
            // stair rising outwards along the end wall: 25 steps of 16 cm
            for (int i = 0; i < 25; i++) { float h = (i + 1) * .16f, x0 = s * (2.6f + i * .29f), x1 = x0 + s * .29f; c.Box("IntGreyWall", Mathf.Min(x0, x1), Mathf.Max(x0, x1), 0, h - .04f, -1.5f, -.15f); c.Box("IntCladding", Mathf.Min(x0, x1), Mathf.Max(x0, x1), h - .04f, h, -1.55f, -.15f); }
            Rail(c, "IntCladding", new(s * 2.7f, .16f, -1.5f), new(s * 9.75f, Bal, -1.5f), .95f, .9f, 1);
        }
        c.Box("IntBalcony", -9.85f, 9.85f, Bal - .35f, Bal, back, gap); c.Box("IntBalcony", -In, In, Bal - .6f, Bal + .08f, back - .06f, back + .1f); BalconyRail(c, new(-In, Bal + .08f, back), new(In, Bal + .08f, back)); BalconyRail(c, new(-9.4f, Bal, gap - .06f), new(9.4f, Bal, gap - .06f));

        // red stage with side steps and the LED wall in a dark surround
        c.Box("IntStage", -In, In, 0, 1, L, stage); c.Box("IntCladding", -In, In, .94f, 1.01f, stage - .02f, stage + .05f); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 5; i++) c.Box("IntCladding", Mathf.Min(s * 7, s * 8.6f), Mathf.Max(s * 7, s * 8.6f), 0, 1 - (i + 1) * .1667f, stage + i * .3f, stage + (i + 1) * .3f);
        c.Box("IntWhite", -In, In, 1, Eave + 4, L - .3f, L); for (float x = -8.4f; x < 8.4f; x += .42f) c.Box("IntCladding", x, x + .39f, 1.5f, 9.6f, L, L + .10f); c.Box("IntPlastic", -8.4f, 8.4f, 1.5f, 9.6f, L, L + .06f);
        c.Box("IntPlastic", -6.65f, 6.65f, 2.05f, 7.55f, L + .1f, L + .3f); Picture(c, "IntLED", 0, 2.2f, L + .31f, 13, 5.2f, 1); c.Make("Int hall balcony", o);

        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) FanAt(o, s * 5.5f, 8.1f, -8 - i * 8.5f, i * 40);
        Set(o, Podium, 5.6f, 1, -39, 0);
        for (int i = 0; i < 4; i++) Lamp(o, new(0, 6.6f, -5 - i * 9), 32, 22, Cool); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 2; i++) Lamp(o, new(s * 10.6f, 3, -11 - i * 16), 5, 11, Cool); Lamp(o, new(0, 5, -40), 14, 14, new Color(.8f, .95f, 1));
        // shade: under the balcony, round the columns, along the stage and the roof edges
        foreach (int s in new[] { -1, 1 })
        {
            Edge(shade, new(s * 11.82f, Bal - .36f, stage), new(s * 11.82f, Bal - .36f, back), Vector3.left * s, 2.6f, Vector3.down); Edge(shade, new(s * 11.82f, Bal - .36f, stage), new(s * 11.82f, Bal - .36f, back), Vector3.down, .8f, Vector3.left * s); Edge(shade, new(s * 11.82f, .014f, stage), new(s * 11.82f, .014f, back), Vector3.left * s, 2.6f, Vector3.up);
            Edge(shade, new(s * 11.82f, Eave, stage), new(s * 11.82f, Eave, -.2f), Vector3.down, .9f, Vector3.left * s); for (int i = 0; i < 7; i++) { float z = -4 - i * 5.2f, x = s * 9.55f; Blob(Matrix4x4.identity, x - .62f, x + .62f, z - .62f, z + .62f); }
            Extinguisher(At(s * 11.84f, 0, -7.4f, s * -90)); Bin(At(s * 11.4f, 0, -33.6f));
        }
        Edge(shade, new(-7, .012f, stage + .02f), new(7, .012f, stage + .02f), Vector3.forward, 1.1f, Vector3.up); Edge(shade, new(-9, 1.012f, L + .32f), new(9, 1.012f, L + .32f), Vector3.forward, 1.6f, Vector3.up); Edge(shade, new(-8.4f, .014f, -1.5f), new(8.4f, .014f, -1.5f), Vector3.back, 1.2f, Vector3.up); Clock(-7.4f, 3.0f, -.16f, 180);
        Somebody(5.6f, 1, -39.7f, 0, false); Somebody(-2.2f, 0, -17, 160, false); Somebody(-1.3f, 0, -17.6f, 250, false); Somebody(10.7f, 0, -21, -100, false);
        Flush(o, "hall");
    }

    /// Dark railing with close uprights; the box colliders of its mesh stop visitors, a low rail closes the gap below.
    static void BalconyRail(MB b, Vector3 p, Vector3 q)
    {
        float len = (q - p).magnitude; int n = Mathf.RoundToInt(len / .3f); var up = Vector3.up; Beam(b, "IntCladding", p + up * 1.02f, q + up * 1.02f, .09f, .07f); Beam(b, "IntCladding", p + up * .08f, q + up * .08f, .05f, .05f);
        for (int i = 0; i <= n; i++) { var f = Vector3.Lerp(p, q, i / (float)n); b.Box("IntCladding", f.x - .014f, f.x + .014f, f.y, f.y + 1, f.z - .014f, f.z + .014f); }
    }
}
