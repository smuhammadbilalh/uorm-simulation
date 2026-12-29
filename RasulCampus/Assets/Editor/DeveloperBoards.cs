using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static CampusBuilder;

/// The entrance board outside the gate, two feather flags inside it and a lit billboard on the main avenue, with the developer's picture and name.
/// The entrance board also gives the Vice Chancellor the first place, once Assets/Resources/ViceChancellor holds a photo and a name (second line: title).
/// Reads Assets/Resources/Developer/photo and name. Builds nothing while either is missing. Call after the other sites and before planting.
public static class DeveloperBoards
{
    const string Tex = "Assets/Generated/Textures/", Mat = "Assets/Generated/Materials/";
    static readonly Color32 Navy = new(10, 26, 77, 255), Deep = new(5, 12, 40, 255), Brick = new(158, 62, 38, 255), Cream = new(246, 239, 222, 255), Gold = new(245, 194, 71, 255);

    /// The interface shows its pictures exactly as delivered: no resizing and no compression.
    static void AsDelivered()
    {
        var folders = new[] { "Assets/Resources/Developer", "Assets/Resources/ViceChancellor", "Assets/Resources/Menu" }.Where(AssetDatabase.IsValidFolder).ToArray(); if (folders.Length == 0) return;
        foreach (var file in AssetDatabase.FindAssets("t:Texture2D", folders).Select(AssetDatabase.GUIDToAssetPath))
        {
            if (AssetImporter.GetAtPath(file) is not TextureImporter ti || (ti.npotScale == TextureImporterNPOTScale.None && ti.textureCompression == TextureImporterCompression.Uncompressed)) continue;
            ti.npotScale = TextureImporterNPOTScale.None; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Trilinear; ti.SaveAndReimport();
        }
    }

    public static void Build(Transform root)
    {
        AsDelivered();
        string file = AssetDatabase.GetAssetPath(Resources.Load<Texture2D>("Developer/photo")); DeveloperInfo.Load();
        if (!DeveloperInfo.Ready || string.IsNullOrEmpty(file)) { Debug.Log("DEVELOPER boards left out: photo or name missing"); return; }
        var photo = new Texture2D(2, 2); if (!photo.LoadImage(File.ReadAllBytes(file))) { Debug.LogWarning("DEVELOPER boards left out: photo not readable"); return; }
        Physics.SyncTransforms(); var o = new GameObject("Developer boards").transform; o.SetParent(root, false);
        var cloth = Material("dev_flag", FlagPicture(photo), false); var screen = Material("dev_board", BoardPicture(photo), true); edgeGlow = Glowing("dev_edge", null, Gold); Entrance(o, photo); Object.DestroyImmediate(photo);

        // the boulevard from the gate to the crossroads, as laid by CampusBuilder
        var road = Smooth(W(625, 1165) + Vector3.forward * 9, W(637, 1090), W(655, 1030), Cross + (W(655, 1040) - Cross).normalized * 13);
        signs.Clear(); signs.Add((new(27, 0, 46), 3.4f));      // the RASUL sign beside the footpath, as placed by GroundsBuilder
        if (Find(road, 104, 80, 140, 1, new[] { 18f, 19.5f, 21 }, new Vector3(4.4f, 3.4f, 2.4f), out var at, out var way) || Find(road, 104, 80, 140, -1, new[] { 18f, 19.5f, 21 }, new Vector3(4.4f, 3.4f, 2.4f), out at, out way))
        {
            var right = new Vector3(way.z, 0, -way.x); float s = Mathf.Sign(Vector3.Dot(at - Nearest(road, at), right));
            var toRoad = Quaternion.Euler(0, s * 14, 0) * -way;                    // towards people coming from the gate, turned a little to the road
            Billboard(o, at, Yaw(toRoad), screen); keepOut.Add(new(at.x, at.z, 9)); for (int i = 1; i <= 4; i++) { var q = at + toRoad * (i * 9); keepOut.Add(new(q.x, q.z, 7)); }
            signs.Add((at, 3.7f)); Debug.Log($"DEVELOPER billboard at {at}");
        }
        else Debug.LogWarning("DEVELOPER no free place for the billboard");
        Mesh flag = FlagMesh(); int made = 0;
        foreach (float side in new[] { 1f, -1f })
        {
            if (!Find(road, 30, 16, 74, side, new[] { 14f, 14.8f, 13.6f }, new Vector3(.65f, 2.2f, .65f), out var p, out var d, true)) { Debug.LogWarning("DEVELOPER no free place for a flag"); continue; }
            Flag(o, "Developer flag " + ++made, p, Yaw(-d), flag, cloth); Debug.Log($"DEVELOPER flag {made} at {p}"); keepOut.Add(new(p.x, p.z, 7)); var ahead = p - d * 9; keepOut.Add(new(ahead.x, ahead.z, 5));
        }
    }

    // ---------------------------------------------------------------- finding room

    static Vector3 Nearest(List<Vector3> path, Vector3 p) => path.OrderBy(q => (q - p).sqrMagnitude).First();

    /// Looks along one side of the road, nearest to `want` metres first, for a spot with nothing standing in the box.
    static bool Find(List<Vector3> road, float want, float from, float to, float side, float[] offs, Vector3 half, out Vector3 spot, out Vector3 dir, bool clearOfSigns = false)
    {
        foreach (float s in Enumerable.Range(0, Mathf.CeilToInt((to - from) / 2)).Select(i => from + i * 2).OrderBy(x => Mathf.Abs(x - want)))
        {
            float run = 0; int k = 0; while (k < road.Count - 2 && run + (road[k + 1] - road[k]).magnitude < s) { run += (road[k + 1] - road[k]).magnitude; k++; }
            dir = (road[k + 1] - road[k]).normalized; var on = road[k] + dir * (s - run); var right = new Vector3(dir.z, 0, -dir.x);
            foreach (float off in offs)
            {
                spot = on + right * (off * side); spot.y = 0;
                if (Free(spot, dir, half) && !(clearOfSigns && Hides(spot, road))) return true;
            }
        }
        spot = dir = default; return false;
    }
    static readonly List<(Vector3 at, float half)> signs = new();
    /// True when something 1 m wide here stands close to a sign, or between it and people coming along the road or its footpaths.
    static bool Hides(Vector3 p, List<Vector3> road)
    {
        foreach (var (at, half) in signs)
        {
            if ((p - at).magnitude < half + 5) return true;
            for (int i = 0; i < road.Count - 1; i++) foreach (float off in new[] { -12f, -5, 5, 12 })
            {
                var d = road[i + 1] - road[i]; d.y = 0; d.Normalize(); var eye = road[i] + new Vector3(d.z, 0, -d.x) * off; eye.y = 0; var to = at - eye; if (Vector3.Dot(to, d) < 4 || to.magnitude > 45) continue;
                float t = Vector3.Dot(p - eye, to) / to.sqrMagnitude; if (t > 0 && t < 1 && (p - eye - to * t).magnitude < half * t + 1.6f) return true;
            }
        }
        return false;
    }
    static bool Free(Vector3 spot, Vector3 dir, Vector3 half) => !Physics.CheckBox(spot + Vector3.up * (half.y + .5f), half, Quaternion.LookRotation(dir), ~0, QueryTriggerInteraction.Ignore) && !GroundsBuilder.OnRoad(spot, half.x + .5f) && !Paved(spot, dir, half);

    /// True when a corner stands on a road, path or paving instead of open ground.
    static bool Paved(Vector3 p, Vector3 dir, Vector3 half)
    {
        var right = new Vector3(dir.z, 0, -dir.x); half *= .85f;
        foreach (float x in new[] { -1f, 0, 1 }) foreach (float z in new[] { -1f, 0, 1 })
            if (Physics.Raycast(p + right * (x * half.x) + dir * (z * half.z) + Vector3.up * .5f, Vector3.down, out var hit, 2) && !(hit.collider is TerrainCollider)) return true;
        return false;
    }

    // ---------------------------------------------------------------- models

    const float FlagFoot = .55f, FlagTop = 4.55f, FlagWide = 1;      // the cloth picture is 1 m by 4 m
    /// The pole bends over at the top.
    static float Bend(float y) { float t = Mathf.InverseLerp(3.45f, FlagTop, y); return t * t * .74f; }
    static float Outer(float y) { float t = Mathf.InverseLerp(4.05f, FlagTop, y); return FlagWide - .1f * t * t; }

    static Mesh FlagMesh()
    {
        const int X = 8, Y = 34; var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
        foreach (int side in new[] { 1, -1 })
        {
            int start = v.Count;
            for (int j = 0; j <= Y; j++) for (int i = 0; i <= X; i++)
            {
                float y = Mathf.Lerp(FlagFoot, FlagTop, (float)j / Y), x = Mathf.Lerp(Bend(y), Outer(y), (float)i / X);
                // seen from the front (+Z) x runs right to left, so the front picture is mirrored here and the back one is not
                v.Add(new(x, y, side * .004f)); n.Add(Vector3.forward * side); u.Add(new(side > 0 ? 1 - x / FlagWide : x / FlagWide, (y - FlagFoot) / (FlagTop - FlagFoot)));
            }
            for (int j = 0; j < Y; j++) for (int i = 0; i < X; i++)
            { int a = start + j * (X + 1) + i, b = a + 1, c = a + X + 1, e = c + 1; t.AddRange(side > 0 ? new[] { a, b, c, b, e, c } : new[] { a, c, b, b, c, e }); }
        }
        var m = new Mesh { name = "Developer flag cloth" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateBounds(); m.RecalculateTangents();
        AssetDatabase.CreateAsset(m, "Assets/Generated/Meshes/Developer flag cloth.asset"); return m;
    }

    static void Flag(Transform parent, string name, Vector3 at, float yaw, Mesh cloth, Material mat)
    {
        var o = new GameObject(name).transform; o.SetParent(parent, false); o.position = at; o.rotation = Quaternion.Euler(0, yaw, 0);
        var b = new MB(); b.Cyl("BlackMetal", 0, 0, 0, .07f, .42f, .40f, 24); b.Poly("BlackMetal", Vector3.up, Enumerable.Range(0, 24).Select(i => Polar(.40f, i * 15) + Vector3.up * .07f).ToArray());
        const int N = 12; Vector3 P(int i) { float y = i == 0 ? 0 : Mathf.Lerp(FlagFoot, FlagTop + .02f, (i - 1f) / (N - 1)); return new(Bend(y) - .012f, y, 0); }
        for (int i = 0; i < N; i++) { var d = P(i + 1 > N ? N : i + 1) - P(i); b.m = Matrix4x4.TRS(P(i), Quaternion.FromToRotation(Vector3.up, d.normalized), Vector3.one); b.Cyl("Steel", 0, 0, 0, d.magnitude + .01f, .021f, .019f, 8); }
        b.m = Matrix4x4.identity; b.Make(name + " pole", o);
        var c = new GameObject("Cloth"); c.transform.SetParent(o, false); c.AddComponent<MeshFilter>().sharedMesh = cloth; var r = c.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; c.AddComponent<DeveloperFlag>().width = FlagWide;
    }

    static void Billboard(Transform parent, Vector3 at, float yaw, Material screen)
    {
        const float X = 3.5f, Y0 = 2.5f, Y1 = 6;      // picture 7 m by 3.5 m
        var o = new GameObject("Developer billboard").transform; o.SetParent(parent, false); o.position = at; o.rotation = Quaternion.Euler(0, yaw, 0); var b = new MB();
        foreach (float x in new[] { -2.1f, 2.1f })
        {
            b.Box("Concrete", x - .45f, x + .45f, 0, .22f, -.45f, .45f); b.Box("BlackMetal", x - .13f, x + .13f, .22f, Y0 - .1f, -.13f, .13f); b.Box("Steel", x - .24f, x + .24f, .22f, .26f, -.24f, .24f);
        }
        b.Box("DarkFrame", -X - .14f, X + .14f, Y0 - .14f, Y1 + .14f, -.15f, .15f); b.Box("BlackMetal", -X - .22f, X + .22f, Y1 + .14f, Y1 + .22f, -.42f, .42f);
        b.Box("Steel", -2.1f, 2.1f, 1.5f, 1.58f, -.04f, .04f); b.Make("Developer billboard frame", o);
        Screens(o, "Developer", X, Y0, Y1, screen, true);
    }

    static Material edgeGlow;
    /// The lit picture and the thin line of light around it, on the front or on both sides of a frame 0.3 m deep.
    static void Screens(Transform o, string prefix, float X, float Y0, float Y1, Material screen, bool both)
    {
        var line = new GameObject("Light edge"); line.transform.SetParent(o, false); var lm = new Mesh { name = prefix + " light edge" }; var v = new List<Vector3>(); var t = new List<int>(); var n = new List<Vector3>();
        void Quad(float x0, float x1, float y0, float y1, float z)
        { int k = v.Count; bool f = z > 0; v.AddRange(new Vector3[] { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) }); for (int i = 0; i < 4; i++) n.Add(f ? Vector3.forward : Vector3.back); t.AddRange(f ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); }
        foreach (float z in both ? new[] { .156f, -.156f } : new[] { .156f }) { const float a = .03f, c = .075f; Quad(-X - c, X + c, Y1 + a, Y1 + c, z); Quad(-X - c, X + c, Y0 - c, Y0 - a, z); Quad(-X - c, -X - a, Y0 - a, Y1 + a, z); Quad(X + a, X + c, Y0 - a, Y1 + a, z); }
        lm.SetVertices(v); lm.SetNormals(n); lm.SetTriangles(t, 0); lm.RecalculateBounds(); AssetDatabase.CreateAsset(lm, $"Assets/Generated/Meshes/{prefix} light edge.asset");
        line.AddComponent<MeshFilter>().sharedMesh = lm; var edge = line.AddComponent<MeshRenderer>(); edge.sharedMaterial = edgeGlow; var faces = new List<Renderer>();

        var pm = new Mesh { name = prefix + " screen" }; pm.SetVertices(new List<Vector3> { new(-X, Y0, 0), new(X, Y0, 0), new(X, Y1, 0), new(-X, Y1, 0) }); pm.SetNormals(new List<Vector3> { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
        pm.SetUVs(0, new List<Vector2> { new(1, 0), new(0, 0), new(0, 1), new(1, 1) }); pm.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0); pm.RecalculateBounds(); pm.RecalculateTangents(); AssetDatabase.CreateAsset(pm, $"Assets/Generated/Meshes/{prefix} screen.asset");
        foreach (float turn in both ? new[] { 0f, 180 } : new[] { 0f })
        { var f = new GameObject(turn == 0 ? "Screen front" : "Screen back"); f.transform.SetParent(o, false); f.transform.localRotation = Quaternion.Euler(0, turn, 0); f.transform.localPosition = f.transform.localRotation * Vector3.forward * .157f; f.AddComponent<MeshFilter>().sharedMesh = pm; var r = f.AddComponent<MeshRenderer>(); r.sharedMaterial = screen; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; faces.Add(r); }
        var light = o.gameObject.AddComponent<DeveloperBoard>(); light.screens = faces.ToArray(); light.edge = edge;
    }

    // ---------------------------------------------------------------- entrance board

    static void Entrance(Transform parent, Texture2D photo)
    {
        // in front of the slanting wall beside the gate and parallel with it, off the asphalt; the right side is second choice
        var half = new Vector3(4.1f, 3.2f, .9f); var spots = new List<(Vector3 p, Vector3 face, float cost)>();
        foreach (int side in new[] { -1, 1 }) for (float along = 5.7f; along <= 14; along += .25f) for (float off = 1.8f; off <= 4; off += .4f)
        {
            var wall = Quaternion.Euler(0, side * 28, 0) * Vector3.right * side; var face = Quaternion.Euler(0, side * 28, 0) * Vector3.back; var p = new Vector3(side * 15.2f, 0, 0) + wall * along + face * off;
            var end = p + wall * 4.3f; if (Mathf.Abs(end.x) / (end.z + 37) > .925f) continue;      // whole board inside the first view from the main gate, also on 16:10 screens
            spots.Add((p, face, Mathf.Abs(along - 9.7f) + (off - 1.8f) * 2 + (side > 0 ? 100 : 0)));
        }
        foreach (var (p, face, _) in spots.OrderBy(s => s.cost))
        {
            if (!Free(p, face, half)) continue;
            var picture = Material("dev_entrance", EntrancePicture(photo, out bool two), true);
            const float X = 3.7f, Y0 = 1.25f, Y1 = 4.95f; var o = new GameObject("Entrance board").transform; o.SetParent(parent, false); o.position = p; o.rotation = Quaternion.Euler(0, Yaw(face), 0); var b = new MB();
            b.Box("Brick", -4, 4, 0, .82f, -.42f, .42f); b.Box("White", -4.1f, 4.1f, .82f, .96f, -.52f, .52f); b.Box("BlackStone", -4.08f, 4.08f, 0, .12f, -.5f, .5f);
            foreach (float x in new[] { -2.6f, 2.6f }) b.Box("BlackMetal", x - .16f, x + .16f, .96f, Y0 - .1f, -.12f, .12f);
            b.Box("DarkFrame", -X - .14f, X + .14f, Y0 - .14f, Y1 + .14f, -.15f, .15f); b.Box("BlackMetal", -X - .22f, X + .22f, Y1 + .14f, Y1 + .24f, -.24f, .46f); b.Make("Entrance board frame", o);
            Screens(o, "Entrance board", X, Y0, Y1, picture, false);
            keepOut.Add(new(p.x, p.z, 9)); for (int i = 1; i <= 3; i++) { var q = p + face * (i * 8); keepOut.Add(new(q.x, q.z, 7)); }
            Debug.Log($"DEVELOPER entrance board at {p}, {(two ? "with" : "without")} the Vice Chancellor"); return;
        }
        Debug.LogWarning("DEVELOPER no free place for the entrance board");
    }

    // ---------------------------------------------------------------- pictures

    static Material Material(string name, Texture2D made, bool glow)
    {
        string path = Tex + name + ".png"; File.WriteAllBytes(path, made.EncodeToPNG()); Object.DestroyImmediate(made); AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 8; ti.maxTextureSize = 2048; ti.alphaSource = TextureImporterAlphaSource.None; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path); if (glow) return Glowing(name, t, Color.white);
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; m.SetTexture("_BaseMap", t); m.SetFloat("_Smoothness", .12f); AssetDatabase.CreateAsset(m, Mat + name + ".mat"); return m;
    }
    static Material Glowing(string name, Texture2D t, Color glow)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; m.SetColor("_BaseColor", t ? new Color(.62f, .62f, .62f) : Color.black); m.SetFloat("_Smoothness", t ? .5f : .2f);
        if (t) { m.SetTexture("_BaseMap", t); m.SetTexture("_EmissionMap", t); }
        m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", glow * .35f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; AssetDatabase.CreateAsset(m, Mat + name + ".mat"); return m;
    }

    /// 512 by 2048. The top quarter narrows towards the pole, so it carries no words.
    static Texture2D FlagPicture(Texture2D photo)
    {
        var c = new Canvas(512, 2048); c.Fill(0, 0, 512, 2048, Navy, Deep);
        for (int i = 0; i < 3; i++) c.Slope(300 - i * 74, 44, 150, i == 1 ? Gold : Brick);
        c.Fill(30, 520, 452, 652, Cream, Cream); c.Photo(photo, DeveloperInfo.WaistUp, 38, 528, 436, 636);
        c.Text("Developed by", 256, 1278, 62, 440, Gold, false, .5f);
        int y = 1384; foreach (var w in DeveloperInfo.Name.Split(' ')) { c.Text(w, 256, y, 96, 452, Cream, true, .5f); y += 104; }
        c.Fill(176, y - 40, 160, 7, Brick, Brick); c.Text("University of Rasul", 256, y + 52, 46, 440, Cream, false, .5f); c.Text("Campus explorer", 256, y + 112, 46, 440, Gold, false, .5f);
        for (int i = 0; i < 3; i++) c.Slope(1960 - i * 74, 44, 150, i == 1 ? Gold : Brick);
        return c.Done();
    }
    /// 2048 by 1024.
    static Texture2D BoardPicture(Texture2D photo)
    {
        var c = new Canvas(2048, 1024); c.Fill(0, 0, 2048, 1024, Navy, Deep); c.Photo(photo, new Rect(.10f, .06f, .73f, .94f), 0, 0, 795, 1024); c.Fill(795, 0, 14, 1024, Gold, Gold); c.Fill(809, 0, 26, 1024, Brick, Brick);
        c.Text("Developed by", 920, 262, 86, 1040, Gold, false, 0); c.Text(DeveloperInfo.Name, 914, 442, 168, 1060, Cream, true, 0); c.Fill(920, 506, 190, 12, Brick, Brick);
        if (DeveloperInfo.Contact != "") c.Text(DeveloperInfo.Contact, 920, 624, 62, 1050, Cream, false, 0);
        c.Text("University of Rasul", 920, 838, 70, 1040, Cream, true, 0); c.Text("Campus explorer", 920, 920, 62, 1040, Gold, false, 0); return c.Done();
    }

    /// 2048 by 1024. One centred panel, or two with the Vice Chancellor first and slightly larger.
    static Texture2D EntrancePicture(Texture2D photo, out bool two)
    {
        var c = new Canvas(2048, 1024); c.Fill(0, 0, 2048, 1024, Navy, Deep); c.Text("University of Rasul", 1110, 152, 136, 1500, Cream, true, .5f); c.Fill(0, 206, 2048, 10, Gold, Gold); c.Fill(0, 216, 2048, 14, Brick, Brick);
        var crest = new Texture2D(2, 2); if (File.Exists(Crest.File) && crest.LoadImage(File.ReadAllBytes(Crest.File))) c.Stamp(crest, 262, 4, 198); Object.DestroyImmediate(crest);
        void Picture(Texture2D t, Rect part, int x, int y, int w, int h) { c.Fill(x - 8, y - 8, w + 16, h + 16, Cream, Cream); c.Photo(t, part, x, y, w, h); }
        int Lines(string s, int x, int y, int size, int fit, Color32 col, bool bold, int most)
        { List<string> l; while ((l = c.Wrap(s, size, fit, bold)).Count > most && size > 24) size -= 4; foreach (var q in l) { c.Text(q, x, y, size, fit, col, bold, 0); y += Mathf.RoundToInt(size * 1.16f); } return y; }

        var chief = Chief(out string name, out string title); two = chief;
        if (chief)
        {
            const int W = 568, H = 710; float share = (float)chief.width / chief.height, want = (float)W / H;
            Picture(chief, share > want ? new Rect(.5f - want / share / 2, 0, want / share, 1) : new Rect(0, 0, 1, share / want), 44, 272, W, H); Object.DestroyImmediate(chief);      // the frame has the shape of a 4 to 5 portrait, so all of one is shown; spare height is cut from the foot
            int y = Lines(name, 652, 500, 76, 360, Cream, true, 4); c.Fill(652, y - 44, 130, 9, Brick, Brick); if (title != "") Lines(title, 652, y + 40, 50, 360, Gold, false, 3);
            c.Fill(1022, 262, 4, 730, Gold, Gold);
            Picture(photo, DeveloperInfo.WaistUp, 1070, 288, 480, 698); c.Text("Developed by", 1590, 480, 54, 420, Gold, false, 0); y = Lines(DeveloperInfo.Name, 1590, 566, 76, 420, Cream, true, 3); c.Fill(1590, y - 44, 130, 9, Brick, Brick);
            string link = DeveloperInfo.Contact; int cut = link.LastIndexOf('/') + 1; if (cut > 0 && cut < link.Length) { c.Text(link.Substring(0, cut), 1590, y + 36, 42, 420, Cream, false, 0); c.Text(link.Substring(cut), 1590, y + 86, 42, 420, Cream, false, 0); } else if (link != "") c.Text(link, 1590, y + 36, 42, 420, Cream, false, 0);
        }
        else
        {
            Picture(photo, DeveloperInfo.WaistUp, 330, 266, 500, 727); c.Text("Developed by", 910, 520, 80, 810, Gold, false, 0); c.Text(DeveloperInfo.Name, 906, 662, 124, 810, Cream, true, 0); c.Fill(910, 716, 170, 11, Brick, Brick);
            if (DeveloperInfo.Contact != "") c.Text(DeveloperInfo.Contact, 910, 816, 54, 810, Cream, false, 0);
        }
        return c.Done();
    }
    /// The Vice Chancellor's picture, or null until both files are there.
    static Texture2D Chief(out string name, out string title)
    {
        name = title = ""; string file = AssetDatabase.GetAssetPath(Resources.Load<Texture2D>("ViceChancellor/photo")); var words = Resources.Load<TextAsset>("ViceChancellor/name"); if (string.IsNullOrEmpty(file) || !words) return null;
        var l = words.text.Split('\n'); name = l[0].Trim().Trim('\uFEFF'); if (l.Length > 1) title = l[1].Trim(); if (name == "") return null;
        var t = new Texture2D(2, 2); if (t.LoadImage(File.ReadAllBytes(file))) return t;
        Debug.LogWarning("DEVELOPER Vice Chancellor photo not readable: use JPG or PNG"); Object.DestroyImmediate(t); return null;
    }

    /// A small painter. Pixel positions run from the top left. The photo keeps its own colours.
    class Canvas
    {
        readonly int w, h; readonly Color32[] px; static bool? upsideDown;
        public Canvas(int w, int h) { this.w = w; this.h = h; px = new Color32[w * h]; }
        int At(int x, int y) => (h - 1 - y) * w + x;
        public void Fill(int x0, int y0, int ww, int hh, Color32 top, Color32 bottom)
        { for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y0 + hh); y++) { var c = Color32.Lerp(top, bottom, (y - y0) / (float)hh); for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x0 + ww); x++) px[At(x, y)] = c; } }
        /// A slanting band across the full width, falling by `drop` from left to right.
        public void Slope(int y0, int thick, int drop, Color32 c) { for (int x = 0; x < w; x++) { int s = y0 + drop * x / w; for (int y = Mathf.Max(0, s); y < Mathf.Min(h, s + thick); y++) px[At(x, y)] = c; } }
        /// A square picture with see-through parts, averaged down so fine lines stay clean.
        public void Stamp(Texture2D t, int x0, int y0, int size)
        {
            const int N = 5; for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float a = 0; var sum = Color.black; for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { var q = t.GetPixelBilinear((x + (i + .5f) / N) / size, 1 - (y + (j + .5f) / N) / size); a += q.a; sum += q * q.a; }
                if (a <= 0) continue; sum /= a; a /= N * N; int at = At(x0 + x, y0 + y); var mix = Color.Lerp(px[at], sum, a); mix.a = 1; px[at] = mix;
            }
        }
        public void Photo(Texture2D t, Rect part, int x0, int y0, int ww, int hh)
        {
            float k = Mathf.Min(part.width * t.width / ww, part.height * t.height / hh);       // photo pixels per canvas pixel; crops, never stretches
            float u0 = part.center.x * t.width - ww * k / 2, v0 = part.center.y * t.height - hh * k / 2;
            for (int y = 0; y < hh; y++) for (int x = 0; x < ww; x++) px[At(x0 + x, y0 + y)] = t.GetPixelBilinear((u0 + (x + .5f) * k) / t.width - .5f / t.width, 1 - (v0 + (y + .5f) * k) / t.height - .5f / t.height);
        }
        /// Splits words over lines no wider than `fit`.
        public List<string> Wrap(string s, int size, int fit, bool bold)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); var style = bold ? FontStyle.Bold : FontStyle.Normal; font.RequestCharactersInTexture(s + " ", size, style);
            float Wide(string q) { float a = 0; foreach (char k in q) if (font.GetCharacterInfo(k, out var i, size, style)) a += i.advance; return a; }
            var lines = new List<string>(); foreach (var word in s.Split(' ')) { if (word == "") continue; if (lines.Count > 0 && Wide(lines[^1] + " " + word) <= fit) lines[^1] += " " + word; else lines.Add(word); }
            return lines;
        }
        /// y is the line the letters stand on. Shrinks to fit `fit` pixels. anchor 0 starts at x, .5 is centred on it.
        public void Text(string s, int x, int y, int size, int fit, Color32 c, bool bold, float anchor)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); var style = bold ? FontStyle.Bold : FontStyle.Normal; float Wide(int z) { font.RequestCharactersInTexture(s, z, style); float a = 0; foreach (char q in s) if (font.GetCharacterInfo(q, out var i, z, style)) a += i.advance; return a; }
            float wide = Wide(size); if (wide > fit) { size = Mathf.FloorToInt(size * fit / wide); wide = Wide(size); }
            var mask = Mask(() =>
            {
                font.material.SetPass(0); GL.Begin(GL.QUADS); GL.Color(Color.white); float at = x - wide * anchor, low = h - y;
                foreach (char q in s)
                {
                    if (!font.GetCharacterInfo(q, out var i, size, style)) continue;
                    void P(Vector2 uv, float px, float py) { GL.TexCoord2(uv.x, uv.y); GL.Vertex3(px, py, 0); }
                    P(i.uvBottomLeft, at + i.minX, low + i.minY); P(i.uvTopLeft, at + i.minX, low + i.maxY); P(i.uvTopRight, at + i.maxX, low + i.maxY); P(i.uvBottomRight, at + i.maxX, low + i.minY); at += i.advance;
                }
                GL.End();
            });
            long sum = 0; for (int i = 0; i < px.Length; i++) { byte a = mask[i].r; if (a == 0) continue; sum += a; px[i] = Color32.Lerp(px[i], c, a / 255f); }
            if (sum == 0) Debug.LogWarning("DEVELOPER text not drawn: " + s);
        }
        /// Runs GL drawing in pixels from the bottom left and returns the picture, white on black.
        Color32[] Mask(System.Action draw)
        {
            if (upsideDown == null) { upsideDown = false; var m = new Material(Shader.Find("Hidden/Internal-Colored")); var test = Mask(() => { m.SetPass(0); GL.Begin(GL.QUADS); GL.Color(Color.white); GL.Vertex3(0, 0, 0); GL.Vertex3(0, h / 4f, 0); GL.Vertex3(w, h / 4f, 0); GL.Vertex3(w, 0, 0); GL.End(); }); upsideDown = test[w / 2 + w * (h / 8)].r < 128 && test[w / 2 + w * (h - 1 - h / 8)].r > 128; Object.DestroyImmediate(m); }
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); var old = RenderTexture.active; RenderTexture.active = rt; GL.Clear(true, true, Color.black);
            GL.PushMatrix(); GL.LoadPixelMatrix(0, w, 0, h); draw(); GL.PopMatrix();
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt); var a = t.GetPixels32(); Object.DestroyImmediate(t);
            if (upsideDown == true) for (int y = 0; y < h / 2; y++) for (int x = 0; x < w; x++) (a[y * w + x], a[(h - 1 - y) * w + x]) = (a[(h - 1 - y) * w + x], a[y * w + x]);
            return a;
        }
        public Texture2D Done() { var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.SetPixels32(px); t.Apply(); return t; }
    }
}
