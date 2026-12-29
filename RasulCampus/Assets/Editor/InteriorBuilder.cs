using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Rooms visitors can walk into. They stand 200 m below their building, turned the same way, and are reached through Doorway.
/// This file: shared parts. InteriorDetails.cs: soft shade, daylight, small things. InteriorMaterials.cs: textures and materials. InteriorFurniture.cs: furniture.
/// InteriorAcademic.cs: Academic Block. InteriorHall.cs: multipurpose hall.
public static partial class InteriorBuilder
{
    /// Where the hall's front door is (ground level, middle of the opening) and which way it faces. Set before Build if the outside model differs.
    public static Vector3 HallDoor = CampusBuilder.W(1070, 385);
    public static float HallDoorYaw = 180;
    const float Depth = -200;
    static readonly Color Warm = new(1, .89f, .74f), Cool = new(1, .955f, .88f);
    static System.Random rnd;
    static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

    public static void Build(Transform root)
    {
        rnd = new System.Random(7); pieces.Clear(); under.Clear(); shade = new MB(); extra = new MB(); extraUsed = false; peopleCount = 0; Materials();
        Academic(root); Hall(root);
    }

    // ---------------------------------------------------------------- walls and openings

    struct Hole { public float pos, w, y0, y1; public Hole(float pos, float w, float y1, float y0 = 0) { this.pos = pos; this.w = w; this.y0 = y0; this.y1 = y1; } }

    /// Box given along a wall: a..c along it, t0..t1 through it.
    static void Bar(MB b, string mat, bool alongX, float a, float c, float y0, float y1, float t0, float t1)
    { if (alongX) b.Box(mat, a, c, y0, y1, t0, t1); else b.Box(mat, t0, t1, y0, y1, a, c); }

    /// Straight wall with openings, centred on "at", with a black skirting on both sides if asked.
    static void Wall(MB b, string mat, bool alongX, float from, float to, float at, float h, float thick, bool skirt, params Hole[] holes)
    {
        float t = thick / 2, x = from;
        void Skirt(float a, float c) { if (skirt) Bar(b, "IntBlack", alongX, a, c, 0, .14f, at - t - .015f, at + t + .015f); }
        void Solid(float a, float c) { if (c - a < .01f) return; Bar(b, mat, alongX, a, c, 0, h, at - t, at + t); Skirt(a, c); Foot(b, alongX, a, c, at, t, h); }
        foreach (var o in holes.OrderBy(o => o.pos))
        {
            float a = o.pos - o.w / 2, c = o.pos + o.w / 2; Solid(x, a); x = c;
            if (o.y0 > 0) { Bar(b, mat, alongX, a, c, 0, o.y0, at - t, at + t); Skirt(a, c); Foot(b, alongX, a, c, at, t, o.y0); }
            if (o.y1 < h) Bar(b, mat, alongX, a, c, o.y1, h, at - t, at + t);
        }
        Solid(x, to);
    }

    /// Bronze-framed glazing. A gap from gapA to gapB is left open as a doorway, 2.5 m high.
    static void Glaze(MB b, MB glass, bool alongX, float a, float c, float y0, float y1, float at, int panes, float gapA = 0, float gapB = 0)
    {
        const float f = .035f; bool door = gapB > gapA;
        void F(float p, float q, float u, float v) => Bar(b, "IntBronze", alongX, p, q, u, v, at - f, at + f);
        F(a, c, y1 - .08f, y1); if (y0 > 0) F(a, c, y0, y0 + .08f);
        var cuts = Enumerable.Range(0, panes + 1).Select(i => Mathf.Lerp(a, c, i / (float)panes)).ToList();
        if (door) { cuts.RemoveAll(k => k > gapA - .25f && k < gapB + .25f && k > a + .01f && k < c - .01f); cuts.Add(gapA); cuts.Add(gapB); cuts.Sort(); }
        for (int i = 0; i < cuts.Count; i++)
        {
            float k = Mathf.Clamp(cuts[i], a + f, c - f); F(k - f, k + f, y0, y1); if (i == cuts.Count - 1) break;
            bool open = door && cuts[i] >= gapA - .01f && cuts[i + 1] <= gapB + .01f;
            if (open) F(cuts[i], cuts[i + 1], 2.5f, 2.58f);
            Bar(glass, "IntGlass", alongX, cuts[i], cuts[i + 1], open ? 2.58f : y0, y1, at - .01f, at + .01f);
        }
    }

    /// Window in an opening of an outside wall: frame, sill, and a bright view behind it. "inward" is +1 or -1 along the wall's normal.
    static void Outlook(MB b, bool alongX, float pos, float w, float y0, float y1, float at, int inward, int panes = 2, string frame = "IntBronze", string view = "IntView")
    {
        float a = pos - w / 2, c = pos + w / 2, back = at - inward * .13f; const float f = .035f;
        Panel(b, view, alongX, a, c, y0, y1, back, -inward, .02f);
        for (int i = 0; i <= panes; i++) { float k = Mathf.Clamp(Mathf.Lerp(a, c, i / (float)panes), a + f, c - f); Bar(b, frame, alongX, k - f, k + f, y0, y1, at - .04f, at + .04f); }
        foreach (float y in new[] { y0, y0 + (y1 - y0) * .68f, y1 - .07f }) Bar(b, frame, alongX, a, c, y, y + .07f, at - .04f, at + .04f);
        if (y0 > .2f) Panel(b, "Marble", alongX, a - .05f, c + .05f, y0 - .05f, y0, at, inward, .2f); Spill(b, alongX, pos, w, y0, y1, at + inward * .15f, inward);
    }

    /// Wooden trim round a door opening; "leaf" adds an open door on that side of the wall (+1 or -1), clear of the opening.
    static void DoorTrim(MB b, bool alongX, float pos, float w, float h, float at, int leaf)
    {
        foreach (int s in new[] { -1, 1 }) { float e = pos + s * w / 2; Bar(b, "IntDoor", alongX, Mathf.Min(e, e - s * .06f), Mathf.Max(e, e - s * .06f), 0, h, at - .18f, at + .18f); }
        Bar(b, "IntDoor", alongX, pos - w / 2, pos + w / 2, h - .06f, h, at - .18f, at + .18f);
        if (leaf != 0) Panel(b, "IntDoor", alongX, pos + w / 2, pos + w / 2 + .05f, .01f, h - .08f, at + leaf * .2f, leaf, w * .55f);
        foreach (int s in new[] { -1, 1 }) { float e = pos - w / 2 - .28f, f = at + s * .172f; Bar(b, "SignGrey", alongX, e - .10f, e + .10f, 1.21f, 1.29f, Mathf.Min(at + s * .15f, f), Mathf.Max(at + s * .15f, f)); Switches(b, alongX ? new(e, 1.25f, f) : new(f, 1.25f, e), alongX ? new(0, 0, s) : new(s, 0, 0)); }
    }

    /// Closed door on a wall face, with a small blank name plate beside it.
    static void ShutDoor(MB b, bool alongX, float pos, float face, int side)
    {
        Panel(b, "IntDoorDark", alongX, pos - .62f, pos + .62f, 0, 2.3f, face, side, .04f); Panel(b, "IntDoor", alongX, pos - .52f, pos + .52f, .01f, 2.2f, face, side, .06f);
        Panel(b, "Steel", alongX, pos + .38f, pos + .42f, .95f, 1.15f, face, side, .10f); Panel(b, "Navy", alongX, pos + .8f, pos + 1.1f, 1.5f, 1.65f, face, side, .02f);
    }

    /// Flat panel standing off a wall face.
    static void Panel(MB b, string mat, bool alongX, float a, float c, float y0, float y1, float face, int side, float thick = .03f)
        => Bar(b, mat, alongX, a, c, y0, y1, Mathf.Min(face, face + side * thick), Mathf.Max(face, face + side * thick));

    /// Picture filling a rectangle exactly, facing +Z or -Z; w and h must match the material's tile size.
    static void Picture(MB b, string mat, float x, float y, float z, float w, float h, int facing)
    {
        var n = Vector3.forward * facing; float l = -facing * w / 2;     // left edge as the viewer sees it
        b.Raw(mat, new Vector3[] { new(x - l, y, z), new(x + l, y, z), new(x + l, y + h, z), new(x - l, y + h, z) }, new[] { n, n, n, n }, new Vector2[] { new(0, 0), new(w, 0), new(w, h), new(0, h) });
    }

    /// Thin box between two points.
    static void Beam(MB b, string mat, Vector3 p, Vector3 q, float w, float d)
    {
        var keep = b.m; var dir = (q - p).normalized; b.m = keep * Matrix4x4.TRS(p, Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > .98f ? Vector3.forward : Vector3.up), Vector3.one);
        b.Box(mat, -w / 2, w / 2, -d / 2, d / 2, 0, (q - p).magnitude); b.m = keep;
    }

    /// Hand rail with posts and bars.
    static void Rail(MB b, string mat, Vector3 p, Vector3 q, float h = 1, float spacing = 1.2f, int bars = 2)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt((q - p).magnitude / spacing)); var up = Vector3.up * h;
        for (int i = 0; i <= n; i++) { var f = Vector3.Lerp(p, q, i / (float)n); b.Cyl(mat, f.x, f.z, f.y, f.y + h, .022f, .022f, 6); }
        Beam(b, mat, p + up, q + up, .055f, .055f); for (int i = 1; i <= bars; i++) Beam(b, mat, p + up * (i / (bars + 1f)), q + up * (i / (bars + 1f)), .025f, .025f);
    }

    static void CeilingLight(MB b, float x, float z, float y, float w = .6f, float d = .6f)
    { b.Box("White", x - w / 2 - .04f, x + w / 2 + .04f, y - .03f, y, z - d / 2 - .04f, z + d / 2 + .04f); b.Box("IntPanelLight", x - w / 2, x + w / 2, y - .045f, y - .03f, z - d / 2, z + d / 2); }

    static void Lamp(Transform o, Vector3 p, float power, float range, Color c)
    { var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(o, false); l.transform.localPosition = p; l.type = LightType.Point; l.intensity = power; l.range = range; l.color = c; l.shadows = LightShadows.None; }

    // ---------------------------------------------------------------- lettering, only for words seen on the real signs

    static readonly Dictionary<char, string> strokes = new()
    {
        ['A'] = "00 26 40|12 32", ['B'] = "00 06 36 45 44 33 03|33 42 41 30 00", ['C'] = "45 36 16 05 01 10 30 41", ['E'] = "46 06 00 40|03 33", ['I'] = "20 26", ['L'] = "06 00 40", ['M'] = "00 06 23 46 40",
        ['N'] = "00 06 40 46", ['O'] = "10 01 05 16 36 45 41 30 10", ['R'] = "00 06 36 45 44 33 03|23 40", ['S'] = "45 36 16 05 04 13 33 42 41 30 10 01", ['T'] = "06 46|20 26", ['V'] = "06 20 46", ['Y'] = "06 23 46|23 20"
    };
    static void Text(MB b, string mat, string s, Vector3 centre, Vector3 normal, float height)
    {
        float k = height / 6, step = 5.6f * k, w = .42f * k; var right = Vector3.Cross(Vector3.up, -normal); var start = centre - right * (step * s.Length / 2 - .8f * k) - Vector3.up * (height / 2);
        for (int i = 0; i < s.Length; i++) if (strokes.TryGetValue(s[i], out var glyph)) foreach (var line in glyph.Split('|'))
        {
            var pts = line.Split(' ').Select(c => start + right * (i * step + (c[0] - '0') * k) + Vector3.up * ((c[1] - '0') * k)).ToArray();
            for (int j = 0; j < pts.Length - 1; j++) { var d = (pts[j + 1] - pts[j]).normalized * w; var n = Vector3.Cross(d, normal); b.Poly(mat, normal, pts[j] - d - n, pts[j + 1] + d - n, pts[j + 1] + d + n, pts[j] - d + n); }
        }
    }

    // ---------------------------------------------------------------- doors between outside and inside

    static Doorway.Room Area(string name, float x0, float x1, float y0, float y1, float z0, float z1)
    { var r = new Doorway.Room { name = name }; r.area.SetMinMax(new(x0, y0, z0), new(x1, y1, z1)); return r; }

    /// Makes the interior's root (origin just inside the front door, +Z towards the door) and the pair of doorways.
    static Transform Shell(Transform root, string name, Vector3 door, float yaw, Vector3 inside, Doorway.Room[] rooms, Vector3 probeCentre, Vector3 probeSize)
    {
        var turn = Quaternion.Euler(0, yaw, 0); var hold = new GameObject(name + " (doors and rooms)").transform; hold.SetParent(root, false);
        var o = new GameObject(name).transform; o.SetParent(hold, false); o.position = new(door.x, Depth, door.z); o.rotation = turn;
        details = new GameObject("Details").transform; details.SetParent(o, false); people = new GameObject("People").transform; people.SetParent(o, false);
        Doorway Door(string n, Vector3 p, Vector3 arrive, float r) { var d = new GameObject(n).AddComponent<Doorway>(); d.transform.SetParent(hold, false); d.transform.position = p; d.arrival = arrive; d.radius = r; return d; }
        var outer = Door("Door from outside", door, door + turn * Vector3.forward * 3.5f, 2);
        var inner = Door("Door to outside", o.position, o.position + turn * inside, 1.6f);
        outer.target = inner; inner.target = outer; inner.interior = o.gameObject; inner.rooms = rooms;
        inner.daylight = glows.Select(g => g.m).ToArray(); inner.daylightPower = glows.Select(g => g.power).ToArray();
        var probe = new GameObject("Indoor reflections").AddComponent<ReflectionProbe>(); probe.transform.SetParent(o, false); probe.transform.localPosition = probeCentre; probe.size = probeSize;
        probe.mode = ReflectionProbeMode.Custom; probe.customBakedTexture = RoomCube(); probe.importance = 50; probe.intensity = .85f;
        return o;
    }

    /// Menu Rasul > Check interiors: walks a visitor-sized capsule from the front doors in 25 cm steps and reports any room that cannot be reached.
    [MenuItem("Rasul/Check interiors")]
    static void Check()
    {
        foreach (var d in UnityEngine.Object.FindObjectsByType<Doorway>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (d.interior)
        {
            bool was = d.interior.activeSelf; d.interior.SetActive(true); Physics.SyncTransforms(); const float G = .25f;
            var seen = new Dictionary<Vector3Int, float>(); var open = new Queue<Vector3Int>(); var found = new HashSet<string>(); var s = d.interior.transform; var a = s.InverseTransformPoint(d.arrival);
            var first = new Vector3Int(Mathf.RoundToInt(a.x / G), 0, Mathf.RoundToInt(a.z / G)); seen[first] = a.y; open.Enqueue(first);
            while (open.Count > 0)
            {
                var c = open.Dequeue(); float y = seen[c]; foreach (var r in d.rooms) if (r.area.Contains(new Vector3(c.x * G, y + 1, c.z * G))) { found.Add(r.name); break; }
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    float x = (c.x + dx) * G, z = (c.z + dz) * G; if (!Physics.Raycast(s.TransformPoint(new(x, y + .5f, z)), Vector3.down, out var hit, 1)) continue;
                    float ny = s.InverseTransformPoint(hit.point).y; if (Mathf.Abs(ny - y) > .35f) continue; var n = new Vector3Int(c.x + dx, Mathf.RoundToInt(ny / 1.5f), c.z + dz); if (seen.ContainsKey(n)) continue;
                    if (Physics.CheckCapsule(s.TransformPoint(new(x, ny + .72f, z)), s.TransformPoint(new(x, ny + 1.5f, z)), .33f, ~0, QueryTriggerInteraction.Ignore)) continue; seen[n] = ny; open.Enqueue(n);
                }
            }
            foreach (var r in d.rooms.Select(r => r.name).Distinct()) Debug.Log($"INTERIOR {d.interior.name}, {r}: {(found.Contains(r) ? "PASS" : "FAIL, cannot be reached")}");
            long tris = d.interior.GetComponentsInChildren<MeshFilter>(true).Sum(f => (long)f.sharedMesh.triangles.Length / 3); Debug.Log($"INTERIOR {d.interior.name}: {tris} triangles, {d.interior.GetComponentsInChildren<Light>(true).Length} lights"); d.interior.SetActive(was);
        }
    }
}
