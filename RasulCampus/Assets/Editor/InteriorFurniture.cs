using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// Furniture. Each piece is one shared mesh and prefab with simple box colliders. Pieces face +Z.
public static partial class InteriorBuilder
{
    static readonly Dictionary<string, GameObject> pieces = new();
    static readonly Dictionary<string, Bounds[]> under = new();      // what a piece shades on the floor

    static Bounds Solid(float x0, float x1, float y0, float y1, float z0, float z1) { var b = new Bounds(); b.SetMinMax(new(x0, y0, z0), new(x1, y1, z1)); return b; }

    static GameObject Piece(string name, Action<MB> draw, params Bounds[] solid)
    {
        if (pieces.TryGetValue(name, out var pf) && pf) return pf;
        var b = new MB(); draw(b); var g = b.Make("Int " + name, null, false, false);
        foreach (var s in solid) { var c = g.AddComponent<BoxCollider>(); c.center = s.center; c.size = s.size; }
        pf = PrefabUtility.SaveAsPrefabAsset(g, $"Assets/Generated/Prefabs/Int {name}.prefab"); UnityEngine.Object.DestroyImmediate(g); under["Int " + name] = solid; return pieces[name] = pf;
    }
    static void Set(Transform o, GameObject piece, float x, float y, float z, float yaw = 0)
    {
        CampusBuilder.Put(piece, new(x, y, z), yaw, o); var m = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, yaw, 0), Vector3.one);
        if (under.TryGetValue(piece.name, out var boxes)) foreach (var s in boxes) if (s.min.y < .1f) Blob(m, s.min.x, s.max.x, s.min.z, s.max.z);
    }

    static void Legs(MB b, string mat, float x, float z, float h, float r = .025f)
    { foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 }) b.Box(mat, i * x - r, i * x + r, 0, h, j * z - r, j * z + r); }

    static void Star(MB b, float reach)
    {
        for (int i = 0; i < 5; i++) { float a = i * 1.2566f; Vector3 tip = new(Mathf.Sin(a) * reach, .065f, Mathf.Cos(a) * reach); Beam(b, "IntPlastic", new(0, .10f, 0), tip, .045f, .03f); b.Cyl("IntPlastic", tip.x, tip.z, 0, .06f, .024f, .024f, 7); }
    }

    // ---- seats

    static void PurpleChairShape(MB b)
    {
        Legs(b, "IntDoorDark", .20f, .20f, .44f); foreach (int i in new[] { -1, 1 }) b.Box("IntDoorDark", i * .2f - .025f, i * .2f + .025f, .44f, .95f, -.225f, -.175f); b.Box("IntDoorDark", -.18f, .18f, .36f, .41f, .185f, .215f); b.Box("IntDoorDark", -.18f, .18f, .36f, .41f, -.215f, -.185f);
        Cushion(b, "IntPurple", -.23f, .23f, .42f, .50f, -.215f, .24f, .032f); Piping(b, "IntPurpleDark", -.231f, .231f, -.216f, .241f, .46f, .032f, false);
        Cushion(b, "IntPurple", -.185f, .185f, .60f, .94f, -.235f, -.165f, .03f); Piping(b, "IntPurpleDark", -.184f, .184f, .601f, .939f, -.180f, .03f, true);
    }
    static GameObject ConferenceChair => Piece("conference chair", b =>
    {
        Cushion(b, "IntLeather", -.29f, .29f, .40f, .54f, -.26f, .30f, .055f); Piping(b, "IntLeatherDark", -.291f, .291f, -.262f, .302f, .47f, .055f, false);
        // back in three padded bands, a head rest on top
        var keep = b.m; b.m = keep * Matrix4x4.TRS(new Vector3(0, .56f, -.275f), Quaternion.Euler(-7, 0, 0), Vector3.one);
        for (int i = 0; i < 3; i++) Cushion(b, "IntLeather", -.27f + i * .01f, .27f - i * .01f, .02f + i * .165f, .19f + i * .165f, -.055f, .055f, .045f); Round(b, "IntPlastic", -.25f, .25f, .04f, .66f, -.075f, -.045f, .015f);
        Cushion(b, "IntLeather", -.225f, .225f, .515f, .72f, -.045f, .075f, .055f); Piping(b, "IntLeatherDark", -.224f, .224f, .517f, .718f, .045f, .055f, true); b.m = keep;
        foreach (int s in new[] { -1, 1 }) { Round(b, "IntLeather", s * .33f - .04f, s * .33f + .04f, .65f, .71f, -.22f, .20f, .028f); Beam(b, "IntPlastic", new(s * .33f, .66f, .10f), new(s * .31f, .45f, 0), .035f, .03f); Beam(b, "IntPlastic", new(s * .33f, .66f, -.17f), new(s * .31f, .45f, -.10f), .035f, .03f); }
        b.Cyl("Steel", 0, 0, .09f, .41f, .025f, .025f, 10); b.Cyl("IntPlastic", 0, 0, .08f, .26f, .04f, .036f, 10); Star(b, .30f);
    }, Solid(-.33f, .33f, 0, 1.2f, -.36f, .30f));
    static GameObject StudentChair => Piece("student chair", b =>
    {
        foreach (int i in new[] { -1, 1 })
        {
            foreach (int j in new[] { -1, 1 }) { b.Cyl("Steel", i * .20f, j * .20f, 0, .44f, .014f, .014f, 7); b.Cyl("IntPlastic", i * .20f, j * .20f, 0, .025f, .019f, .019f, 7); }
            Beam(b, "Steel", new(i * .20f, .16f, -.20f), new(i * .20f, .16f, .20f), .016f, .016f); Beam(b, "Steel", new(i * .20f, .44f, -.20f), new(i * .19f, .86f, -.235f), .026f, .026f); b.Box("IntPlastic", i * .15f - .008f, i * .15f + .008f, .725f, .741f, -.194f, -.190f);
        }
        Beam(b, "Steel", new(-.20f, .16f, -.20f), new(.20f, .16f, -.20f), .016f, .016f); Round(b, "IntDesk", -.22f, .22f, .435f, .462f, -.21f, .22f, .012f); Round(b, "IntDesk", -.21f, .21f, .60f, .85f, -.215f, -.193f, .010f);
        Beam(b, "Steel", new(.21f, .44f, .03f), new(.255f, .68f, .03f), .024f, .024f); Beam(b, "Steel", new(.255f, .675f, .03f), new(.10f, .675f, .30f), .02f, .02f); Round(b, "IntTableTop", .02f, .31f, .68f, .702f, .02f, .42f, .010f);
    }, Solid(-.24f, .30f, 0, .85f, -.22f, .30f));
    /// Nine purple auditorium seats in a row, 0.6 m each, centred.
    static GameObject SeatRow => Piece("auditorium seat row", b =>
    {
        for (int i = 0; i < 9; i++)
        {
            float x = (i - 4) * .6f; Round(b, "IntPurple", x - .25f, x + .25f, .38f, .50f, -.18f, .32f, .045f, .014f); Round(b, "IntPurple", x - .255f, x + .255f, .44f, 1.06f, -.30f, -.19f, .045f); b.Box("IntPlastic", x - .235f, x + .235f, .40f, 1.02f, -.32f, -.295f);
            Beam(b, "IntPurpleDark", new(x - .21f, .84f, -.1885f), new(x + .21f, .84f, -.1885f), .008f, .008f); Beam(b, "IntPurpleDark", new(x - .21f, .435f, .3205f), new(x + .21f, .435f, .3205f), .008f, .008f); b.Box("Steel", x - .025f, x + .025f, .97f, 1.0f, -.323f, -.319f);
        }
        for (int i = 0; i <= 9; i++) { float x = (i - 4.5f) * .6f; b.Box("IntPlastic", x - .025f, x + .025f, 0, .60f, -.22f, .16f); b.Box("IntDoor", x - .035f, x + .035f, .60f, .64f, -.24f, .22f); }
    }, Solid(-2.75f, 2.75f, 0, 1.05f, -.32f, .30f));
    /// Six-metre lecture bench: writing top in front (+Z), seat and slatted back behind it.
    static GameObject LectureBench => Piece("lecture bench", b =>
    {
        Round(b, "IntDesk", -3, 3, .74f, .78f, .16f, .50f, .012f); Round(b, "IntDesk", -3, 3, .42f, .46f, -.34f, 0, .014f); Round(b, "IntDesk", -3, 3, .60f, .71f, -.40f, -.37f, .010f); Round(b, "IntDesk", -3, 3, .78f, .89f, -.42f, -.39f, .010f);
        b.Box("IntDeskDark", -2.95f, 2.95f, .60f, .615f, .18f, .46f);     // book shelf under the top
        for (int i = 0; i < 4; i++)
        {
            float x = -2.9f + i * 1.933f; b.Box("IntPlastic", x - .02f, x + .02f, 0, .74f, .30f, .35f); b.Box("IntPlastic", x - .02f, x + .02f, .68f, .74f, .16f, .48f); b.Box("IntPlastic", x - .05f, x + .05f, 0, .01f, .26f, .39f);
            b.Box("IntPlastic", x - .02f, x + .02f, 0, .42f, -.20f, -.15f); b.Box("IntPlastic", x - .02f, x + .02f, .36f, .42f, -.38f, 0); b.Box("IntPlastic", x - .02f, x + .02f, .36f, .89f, -.375f, -.345f); b.Box("IntPlastic", x - .05f, x + .05f, 0, .01f, -.24f, -.11f);
        }
    }, Solid(-3, 3, 0, .78f, .16f, .50f), Solid(-3, 3, 0, .88f, -.42f, -.05f));
    static GameObject GardenBench => Piece("courtyard bench", b =>
    {
        for (int i = 0; i < 4; i++) { Round(b, "IntDesk", -.85f, .85f, .42f, .46f, -.24f + i * .13f, -.13f + i * .13f, .010f); Round(b, "IntDesk", -.85f, .85f, .52f + i * .11f, .61f + i * .11f, -.30f - i * .02f, -.27f - i * .02f, .010f); }
        foreach (int s in new[] { -1, 1 }) { b.Box("White", s * .72f - .03f, s * .72f + .03f, 0, .42f, .16f, .22f); b.Box("White", s * .72f - .03f, s * .72f + .03f, 0, .94f, -.40f, -.37f); b.Box("White", s * .72f - .03f, s * .72f + .03f, .38f, .42f, -.38f, .26f); }
    }, Solid(-.85f, .85f, 0, .5f, -.38f, .26f));

    // ---- tables, shelves, equipment

    /// Round library table with six purple chairs.
    static GameObject LibraryTable => Piece("library table", b =>
    {
        b.Cyl("IntDoorDark", 0, 0, .722f, .752f, .845f, .85f, 32); b.Cyl("IntTableTop", 0, 0, .752f, .764f, .85f, .838f, 32); b.Disc("IntTableTop", .838f, .764f, 32); b.Cyl("IntPlastic", 0, 0, .04f, .722f, .06f, .06f, 12); b.Cyl("IntPlastic", 0, 0, .66f, .722f, .07f, .30f, 12); b.Cyl("IntPlastic", 0, 0, 0, .04f, .40f, .37f, 20); b.Disc("IntPlastic", .37f, .04f, 20);
        for (int i = 0; i < 6; i++) { b.m = Matrix4x4.Rotate(Quaternion.Euler(0, i * 60 + 30, 0)) * Matrix4x4.TRS(new Vector3(0, 0, -1.08f - .04f * (i * 5 % 3)), Quaternion.Euler(0, (i * 37 % 5 - 2) * 7, 0), Vector3.one); PurpleChairShape(b); }
        b.m = Matrix4x4.identity;
    }, Solid(-.72f, .72f, 0, .78f, -.72f, .72f), Solid(-.45f, .45f, 0, .78f, -.98f, .98f), Solid(-.98f, .98f, 0, .78f, -.45f, .45f));

    /// One metre of shelving, five shelves of separate books, open side +Z. Three different fillings.
    static GameObject BookShelf(int kind) => Piece("book shelf " + kind, b =>
    {
        foreach (int s in new[] { -1, 1 }) b.Box("IntShelfUp", s * .485f - .015f, s * .485f + .015f, 0, 2.12f, .02f, .32f);
        b.Box("IntShelfWood", -.5f, .5f, 0, 2.12f, 0, .02f); b.Box("IntShelfWood", -.51f, .51f, 2.10f, 2.14f, 0, .345f); b.Box("IntShelfWood", -.47f, .47f, 0, .14f, .02f, .31f);
        b.Box("SignWhite", -.2f, .2f, 2.14f, 2.30f, .16f, .175f); b.Box("SignGrey", -.14f, .14f, 2.20f, 2.215f, .175f, .177f); b.Box("SignGrey", -.14f, .06f, 2.24f, 2.255f, .175f, .177f);
        void Book(float x0, float x1, float y0, float y1, float z, int cell)
        {
            float u = cell / 32f + .001f, v = u + 1 / 32f - .002f; Vector3 U = Vector3.up, F = Vector3.forward, R = Vector3.right; Vector2 c = new((u + v) / 2, .5f), p = new(31.5f / 32, .5f);
            b.Raw("IntBooks", new Vector3[] { new(x1, y0, z), new(x0, y0, z), new(x0, y1, z), new(x1, y1, z) }, new[] { F, F, F, F }, new Vector2[] { new(u, .01f), new(v, .01f), new(v, .99f), new(u, .99f) });
            b.Raw("IntBooks", new Vector3[] { new(x0, y1, .06f), new(x1, y1, .06f), new(x1, y1, z - .004f), new(x0, y1, z - .004f) }, new[] { U, U, U, U }, new[] { p, p, p, p });
            foreach (int s in new[] { -1, 1 }) { float x = s < 0 ? x0 : x1; b.Raw("IntBooks", new Vector3[] { new(x, y0, .10f), new(x, y0, z), new(x, y1, z), new(x, y1, .10f) }, new[] { R * s, R * s, R * s, R * s }, new[] { c, c, c, c }); }
        }
        for (int i = 0; i < 5; i++)
        {
            float y = .14f + i * .39f, x = -.465f, end = .465f - (Hash(kind * 7 + i, 77) > .55f ? .10f + .16f * Hash(kind, i + 40) : .01f); if (i > 0) b.Box("IntShelfWood", -.47f, .47f, y - .03f, y, .02f, .31f);
            for (int n = 0; ; n++)      // some books belong to a set: same size and colour
            {
                int k = kind * 400 + i * 60 + n, group = kind * 50 + i * 9 + n / 4, like = Hash(group, 3) > .55f ? group + 5000 : k; float w = .022f + .034f * Hash(like, 11), h = .20f + .12f * Hash(like, 12), front = .245f + .045f * Hash(k, 13); int cell = (int)(Hash(like, 14) * 30.9f);
                if (x + w <= end) { Book(x, x + w - .0015f, y, y + h, front, cell); x += w; continue; }
                if (end < .44f) { b.m = Matrix4x4.TRS(new Vector3(x + h * .22f, y, 0), Quaternion.Euler(0, 0, 13), Vector3.one); Book(0, w, 0, h, front, cell); b.m = Matrix4x4.identity; }      // the last one leans
                break;
            }
        }
    }, Solid(-.5f, .5f, 0, 2.14f, 0, .34f));

    /// Three computer desks side by side; users sit on the +Z side. Every kind shows other things on its screens.
    static GameObject ComputerRow(int kind) => Piece("computer desks " + kind, b =>
    {
        for (int i = 0; i < 3; i++)
        {
            int k = kind * 3 + i; float a = (Hash(k, 21) - .5f) * 14, t = Hash(k, 25) - .5f; var desk = Matrix4x4.Translate(new Vector3((i - 1) * 1.2f, 0, 0)); b.m = desk;
            Round(b, "IntDesk", -.59f, .59f, .72f, .75f, -.34f, .34f, .010f); Legs(b, "Steel", .54f, .30f, .72f, .02f); b.Box("IntDesk", -.54f, .54f, .30f, .70f, -.31f, -.29f);
            b.m = desk * Matrix4x4.TRS(new Vector3(-.02f, 0, -.10f), Quaternion.Euler(0, a, 0), Vector3.one);      // monitor, turned a little
            Round(b, "IntPlastic", -.285f, .285f, .875f, 1.225f, -.035f, 0, .012f); Decal(b, "IntScreens", new(0, 1.055f, .0015f), Vector3.forward, Vector3.up, .53f, .30f, Hash(k, 22) > .80f ? 7 : (int)(Hash(k, 23) * 6.99f), 4, 2);
            b.Box("IntPlastic", -.03f, .03f, .76f, .95f, -.065f, -.035f); Round(b, "IntPlastic", -.12f, .12f, .75f, .765f, -.12f, .07f, .007f); b.Box("IntStrip", .235f, .243f, .884f, .888f, 0, .002f);
            b.m = desk; Round(b, "IntPlastic", -.24f, .20f, .75f, .772f, .09f, .23f, .008f); for (int r = 0; r < 4; r++) b.Box("SignGrey", -.225f, .185f, .772f, .7745f, .103f + r * .030f, .125f + r * .030f);
            b.Box("IntGreyCloth", .22f, .40f, .75f, .752f, .06f, .27f); Round(b, "IntPlastic", .27f, .33f, .752f, .78f, .11f, .21f, .013f); Round(b, "IntPlastic", .30f, .48f, .06f, .46f, -.22f, .20f, .010f); b.Box("Steel", .28f, .50f, .03f, .06f, -.24f, .22f); b.Box("SignGrey", .33f, .45f, .38f, .42f, .20f, .203f); b.Box("IntStrip", .385f, .395f, .30f, .31f, .20f, .203f);
            Beam(b, "IntPlastic", new(0, .80f, -.20f), new(.25f, .74f, -.33f), .012f, .012f); Beam(b, "IntPlastic", new(.25f, .74f, -.33f), new(.39f, .40f, -.25f), .012f, .012f);
            if (Hash(k, 24) > .5f) { b.m = desk * Matrix4x4.TRS(new Vector3(-.43f, .75f, .14f), Quaternion.Euler(0, 200, 0), Vector3.one); Papers(b, k, 2); }
            b.m = desk * Matrix4x4.TRS(new Vector3(t * .12f, 0, .70f + .10f * Hash(k, 26)), Quaternion.Euler(0, 180 + t * 60, 0), Vector3.one);     // chair facing the desk
            Cushion(b, "IntGreyCloth", -.24f, .24f, .43f, .51f, -.22f, .24f, .035f); Cushion(b, "IntGreyCloth", -.21f, .21f, .62f, 1.02f, -.28f, -.22f, .028f); Beam(b, "IntPlastic", new(0, .41f, -.10f), new(0, .41f, -.29f), .06f, .02f); b.Box("IntPlastic", -.03f, .03f, .40f, .75f, -.30f, -.27f); b.Cyl("IntPlastic", 0, 0, .08f, .43f, .028f, .028f, 8); Star(b, .27f);
        }
        b.m = Matrix4x4.identity;
    }, Solid(-1.78f, 1.78f, 0, 1.2f, -.34f, .34f), Solid(-1.5f, 1.5f, 0, .9f, .45f, .98f));
    static GameObject Podium => Piece("podium", b =>
    {
        Round(b, "IntPodium", -.38f, .38f, 0, .06f, -.30f, .30f, .012f); b.Box("IntPodium", -.34f, .34f, .06f, 1.05f, -.22f, .26f); foreach (int s in new[] { -1, 1 }) b.Box("IntPodium", s * .32f - .03f, s * .32f + .03f, .06f, 1.05f, .26f, .275f);
        Round(b, "IntPodium", -.40f, .40f, 1.05f, 1.10f, -.30f, .30f, .015f); Round(b, "IntPodium", -.40f, .40f, 1.10f, 1.18f, .27f, .30f, .010f); b.Box("IntSignNavy", -.13f, .13f, .62f, .92f, .26f, .27f);
        Beam(b, "IntPlastic", new(0, 1.10f, .20f), new(0, 1.42f, .06f), .012f, .012f); Round(b, "IntPlastic", -.018f, .018f, 1.40f, 1.45f, .03f, .07f, .016f); b.m = Matrix4x4.TRS(new Vector3(-.12f, 1.10f, -.02f), Quaternion.Euler(0, 0, 0), Vector3.one); Papers(b, 5, 2); b.m = Matrix4x4.identity;
    }, Solid(-.4f, .4f, 0, 1.15f, -.3f, .3f));
    static GameObject Desk => Piece("desk", b =>
    {
        Round(b, "IntDeskDark", -.8f, .8f, .73f, .78f, -.36f, .36f, .014f); b.Box("IntDeskDark", -.72f, .72f, .10f, .73f, .30f, .33f); foreach (int s in new[] { -1, 1 }) b.Box("IntDoor", s * .75f - .03f, s * .75f + .03f, 0, .73f, -.34f, .34f);
        for (int i = 0; i < 3; i++) { b.Box("IntDeskDark", .34f, .72f, .14f + i * .195f, .325f + i * .195f, -.33f, -.31f); b.Box("Steel", .48f, .58f, .225f + i * .195f, .237f + i * .195f, -.35f, -.33f); } b.Box("IntDoor", .32f, .34f, .12f, .73f, -.31f, .30f);
        b.m = Matrix4x4.TRS(new Vector3(-.42f, .78f, -.05f), Quaternion.Euler(0, 15, 0), Vector3.one); Papers(b, 3, 4); b.m = Matrix4x4.TRS(new Vector3(.55f, .78f, .12f), Quaternion.Euler(0, 12, 0), Vector3.one); Pile(b, 4); b.m = Matrix4x4.identity;
    }, Solid(-.8f, .8f, 0, .78f, -.36f, .36f));
    static GameObject AirCon => Piece("air conditioner", b =>
    {
        Round(b, "SignWhite", -.27f, .27f, 0, 1.85f, -.2f, .2f, .02f); for (int i = 0; i < 6; i++) b.Box("IntPlastic", -.21f, .21f, 1.42f + i * .055f, 1.445f + i * .055f, .2f, .205f);
        b.Box("IntSignNavy", -.10f, .10f, 1.05f, 1.15f, .2f, .205f); b.Box("SignGrey", -.23f, .23f, .10f, .55f, .2f, .203f); b.Box("SignGrey", -.265f, .265f, .82f, .824f, .2f, .202f);
    }, Solid(-.27f, .27f, 0, 1.85f, -.2f, .2f));

    /// Ceiling fan in two parts, so that Doorway can turn the blades; the origin of both is on the ceiling.
    static GameObject FanRod => Piece("ceiling fan rod", b => { b.Cyl("White", 0, 0, -.75f, 0, .014f, .014f, 8); b.Cyl("White", 0, 0, -.09f, 0, .02f, .065f, 14); b.Cyl("White", 0, 0, -.72f, -.65f, .055f, .02f, 14); });
    static GameObject FanBlades => Piece("ceiling fan blades", b =>
    {
        b.Cyl("White", 0, 0, -.86f, -.83f, .06f, .115f, 18); b.Cyl("White", 0, 0, -.83f, -.76f, .115f, .115f, 18); b.Cyl("White", 0, 0, -.76f, -.72f, .115f, .05f, 18);
        for (int i = 0; i < 3; i++) { b.m = Matrix4x4.TRS(new Vector3(0, -.79f, 0), Quaternion.Euler(0, i * 120, 0), Vector3.one) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, 9)); b.Box("White", -.025f, .025f, -.004f, .004f, .1f, .22f); Round(b, "White", -.070f, .070f, -.004f, .004f, .19f, .70f, .0035f); }
        b.m = Matrix4x4.identity;
    });

    /// Potted palm like the ones in the lobby.
    static GameObject Potted => Piece("potted palm", b =>
    {
        b.Cyl("IntPlastic", 0, 0, 0, .36f, .15f, .21f, 18); b.Cyl("IntPlastic", 0, 0, .34f, .39f, .225f, .225f, 18); b.Disc("Bark", .22f, .355f, 18); var cut = new[] { (0f, .006f), (.35f, .034f), (.7f, .026f), (1f, .002f) };
        for (int s = 0; s < 9; s++)
        {
            float a = s * 40 + 20; var dir = Quaternion.Euler(0, a, 0) * Vector3.forward; Vector3 foot = dir * .06f + Vector3.up * .34f, head = foot + dir * (.16f + .09f * (s % 3)) + Vector3.up * (.40f + .17f * (s % 4)); Beam(b, "IntMuralLeaf", foot, head, .016f, .016f);
            for (int k = 0; k < 9; k++)      // each leaf bends in three steps
            {
                var d = Quaternion.Euler(0, a + k * 40 + s * 7, 0) * new Vector3(0, .45f, .9f); var side = Vector3.Cross(Vector3.up, d).normalized; string mat = (k + s) % 3 == 0 ? "IntPlantLeaf" : "IntMuralLeaf"; float len = .40f + .12f * Hash(s, k); Vector3 L(float t) => head + d * (len * t) + Vector3.down * (.20f * t * t);
                for (int j = 0; j < 3; j++) { var (t0, w0) = cut[j]; var (t1, w1) = cut[j + 1]; foreach (int f in new[] { 1, -1 }) b.Poly(mat, Vector3.up * f, L(t0) - side * w0, L(t1) - side * w1, L(t1) + side * w1, L(t0) + side * w0); }
            }
        }
    }, Solid(-.2f, .2f, 0, 1, -.2f, .2f));
}
