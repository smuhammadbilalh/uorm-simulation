using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

/// Rebuilds the whole campus scene: menu Rasul > Build campus. Hand edits to the scene and Assets/Generated are replaced.
public static class CampusBuilder
{
    // ASSUMPTION: metres per pixel of the traced campus model. Change this one number once a real measurement is known.
    public const float Scale = .7f;
    const string ScenePath = "Assets/Scenes/Campus.unity";
    public static Vector3 W(float px, float py) => new((px - 625) * Scale, 0, (1165 - py) * Scale);
    public static readonly Vector3 Garden = W(475, 885), Cross = W(685, 922), Admin = W(935, 966), BlockA = W(332, 846), BlockB = W(424, 748);
    static System.Random rnd;
    public static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
    static Transform root;
    public static readonly List<Vector3> keepOut = new();   // x, z, radius: no trees here
    /// Other builders add their roads here (centre line and half width); random trees stay off them. Cleared at the start of Build().
    public static readonly List<(Vector3 a, Vector3 b, float half)> roads = new();
    public static void AddRoad(IList<Vector3> path, float half) { for (int i = 0; i < path.Count - 1; i++) roads.Add((path[i], path[i + 1], half)); }
    /// Edge of the whole campus, new and old, traced from the model.
    public static readonly Vector3[] Outline = { W(110, 1040), W(265, 290), W(315, 55), W(620, 110), W(1270, 190), W(1430, 110), W(1330, 560), W(1245, 950), W(860, 1215), W(625, 1165), W(400, 1130) };
    static readonly Dictionary<string, GameObject> plants = new();
    static readonly List<Vector3> streetLamps = new();

    [MenuItem("Rasul/Build campus")]
    public static void Build()
    {
        rnd = new System.Random(1912); keepOut.Clear(); roads.Clear(); plants.Clear(); streetLamps.Clear();
        AssetDatabase.DeleteAsset("Assets/Generated");
        foreach (var d in new[] { "Generated/Meshes", "Generated/Textures", "Generated/Materials", "Generated/Prefabs", "Scenes" }) Directory.CreateDirectory("Assets/" + d);
        AssetDatabase.Refresh();
        Settings(); Kit.Build();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        root = new GameObject("Campus").transform;
        LookGround.Create(root); Roads(); Gate(); GardenArea();
        Academic("Academic Block A", BlockA, "SignA"); Academic("Academic Block B", BlockB, "SignB");
        Administration(); OctagonBuilding(W(590, 1075)); TwoStorey(W(604, 958)); Assemble.Sites(root);
        // Planting and Paint look at everything built before them, so other builders are called above this line
        Planting(); LookGround.Paint(); Systems();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets(); Debug.Log("CAMPUS BUILT");
    }

    static void Settings()
    {
        PlayerSettings.colorSpace = ColorSpace.Linear; PlayerSettings.companyName = "University of Rasul"; PlayerSettings.productName = "Rasul Campus Explorer";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900; PlayerSettings.resizableWindow = true;
        var rd = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(rd, "Assets/Generated/Renderer.asset");
        rd.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset"); rd.renderingMode = RenderingMode.ForwardPlus; LookLight.Renderer(rd);
        var rp = UniversalRenderPipelineAsset.Create(rd);
        rp.shadowDistance = 100; rp.shadowCascadeCount = 2; rp.cascade2Split = .24f; rp.mainLightShadowmapResolution = 2048; rp.msaaSampleCount = 2; rp.supportsHDR = true; rp.maxAdditionalLightsCount = 8;
        AssetDatabase.CreateAsset(rp, "Assets/Generated/URP.asset"); LookLight.Pipeline(rp); GraphicsSettings.defaultRenderPipeline = rp;
        int q = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = rp; QualitySettings.vSyncCount = 1; }
        QualitySettings.SetQualityLevel(q, false);
    }

    public static GameObject Model(string name, Vector3 pos, float yaw, Transform parent = null, float scale = 1)
    {
        if (name == "Crest") return Crest.Make(pos, yaw, parent, scale);
        string pre = $"Assets/Generated/Prefabs/{name}.prefab"; var pf = AssetDatabase.LoadAssetAtPath<GameObject>(pre);
        if (!pf)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/{name}.obj"); if (!src) throw new Exception("Missing model " + name);
            var t = UnityEngine.Object.Instantiate(src);
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) { r.sharedMaterials = r.sharedMaterials.Select(m => Kit.M(m.name.Split('.')[0].Replace(" (Instance)", ""))).ToArray(); r.gameObject.isStatic = true; }
            if (name is "Fountain" or "Gazebo") foreach (var f in t.GetComponentsInChildren<MeshFilter>()) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            if (name == "Bollard")
            {   // pool of light on the ground, seen only at night
                var b = new MB(); var U = Vector3.up; const float h = 2.6f; b.Raw("LampPool", new[] { new Vector3(-h, .07f, -h), new Vector3(h, .07f, -h), new Vector3(h, .07f, h), new Vector3(-h, .07f, h) }, new[] { U, U, U, U }, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                b.Make("Lamp pool", t.transform, false, false).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            pf = PrefabUtility.SaveAsPrefabAsset(t, pre); UnityEngine.Object.DestroyImmediate(t);
        }
        return Put(pf, pos, yaw, parent, scale);
    }
    public static GameObject Put(GameObject pf, Vector3 pos, float yaw, Transform parent = null, float scale = 1)
    {
        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent ? parent : root);
        g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(0, yaw, 0); g.transform.localScale = Vector3.one * scale; return g;
    }
    public static float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    public static Matrix4x4 Turn(float yaw) => Matrix4x4.Rotate(Quaternion.Euler(0, yaw, 0));

    public static List<Vector3> Smooth(params Vector3[] k)
    {
        var o = new List<Vector3>();
        for (int i = 0; i < k.Length - 1; i++)
        {
            Vector3 a = k[Mathf.Max(i - 1, 0)], b = k[i], c = k[i + 1], d = k[Mathf.Min(i + 2, k.Length - 1)]; int n = Mathf.Max(2, (int)((c - b).magnitude / 4));
            for (int j = 0; j < n; j++) { float t = (float)j / n; o.Add(.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t)); }
        }
        o.Add(k[^1]); return o;
    }

    public static float NearRoad(Vector3 p)
    {
        float best = 1e9f;
        foreach (var end in new[] { W(625, 1165), W(715, 740), Garden, Admin }) { var d = end - Cross; float t = Mathf.Clamp01(Vector3.Dot(p - Cross, d) / d.sqrMagnitude); best = Mathf.Min(best, (p - Cross - d * t).magnitude); }
        // added roads count from the same distance as the 9 m wide avenues
        foreach (var (a, b, half) in roads) best = Mathf.Min(best, FromLine(p, a, b) + 9 - half);
        return best;
    }
    static float FromLine(Vector3 p, Vector3 a, Vector3 b)
    { float x = b.x - a.x, z = b.z - a.z, q = x * x + z * z, t = q < 1e-6f ? 0 : Mathf.Clamp01(((p.x - a.x) * x + (p.z - a.z) * z) / q); x = p.x - a.x - x * t; z = p.z - a.z - z * t; return Mathf.Sqrt(x * x + z * z); }
    /// Metres to the campus edge: negative inside, positive outside.
    public static float FromOutline(Vector3 p)
    {
        float best = 1e9f; bool inside = false; int n = Outline.Length;
        for (int i = 0, j = n - 1; i < n; j = i++) { Vector3 a = Outline[i], b = Outline[j]; best = Mathf.Min(best, FromLine(p, a, b)); if (a.z > p.z != b.z > p.z && p.x < (b.x - a.x) * (p.z - a.z) / (b.z - a.z) + a.x) inside = !inside; }
        return inside ? -best : best;
    }

    static void Dashes(MB b, List<Vector3> path, float off)
    { for (int i = 0; i < path.Count - 1; i += 2) { var d = path[i + 1] - path[i]; b.Ribbon("RoadWhite", new[] { path[i], path[i] + d * .75f }, off - .08f, off + .08f, .07f); } }

    static void Dual(MB b, List<Vector3> path)
    {
        foreach (int s in new[] { -1, 1 })
        {
            void Rib(string m, float a, float c, float y, float h = 0) => b.Ribbon(m, path, Mathf.Min(a * s, c * s), Mathf.Max(a * s, c * s), y, h);
            Rib("Asphalt", 1.7f, 9, .05f); Rib("Kerb", 1.45f, 1.7f, .22f, .22f); Rib("Kerb", 9, 9.25f, .22f, .22f);
            Rib("Paver", 9.25f, 10.1f, .2f, .2f); Rib("PaverPink", 10.1f, 11.3f, .2f, .2f); Rib("Paver", 11.3f, 12.2f, .2f, .2f);
            Dashes(b, path, 5.35f * s); LookBuildings.Carriageway(b, path, 1.7f * s, 9 * s);
        }
        b.Ribbon("Lawn", path, -1.45f, 1.45f, .19f);
        float run = 0, nextLight = 10, nextPlant = 3; int k = 0;
        for (int i = 0; i < path.Count - 1; i++)
        {
            var d = path[i + 1] - path[i]; run += d.magnitude; var p = path[i] + Vector3.up * .15f;
            if (run > nextLight) { nextLight += 28; Model("StreetLight", p, Yaw(d)); streetLamps.Add(p + Vector3.up * 8.6f); }
            else if (run > nextPlant) { nextPlant += 5; bool palm = k % 4 == 0; Put(Plant(palm ? "Palm" : k % 2 == 0 ? "Ball" : "Shrub"), p, R(0, 360), null, palm ? .62f : 1); k++; }
        }
    }

    static List<Vector3> publicRoad;
    static void Roads()
    {
        var b = new MB(); const float j = 13;
        Vector3 toGarden = (Garden - Cross).normalized, toAdmin = (Admin - Cross).normalized, south = (W(655, 1040) - Cross).normalized, north = (W(712, 760) - Cross).normalized;
        Dual(b, Smooth(W(625, 1165) + Vector3.forward * 9, W(637, 1090), W(655, 1030), Cross + south * j));
        Dual(b, Smooth(Cross + north * j, W(712, 760), W(730, 700), W(770, 655)));
        Dual(b, Smooth(Cross + toGarden * j, Garden - toGarden * 65));
        Dual(b, Smooth(Cross + toAdmin * j, Admin - toAdmin * 34));
        // junction, filled out to the four road mouths
        var ring = new List<Vector3>();
        foreach (var d in new[] { north, toAdmin, south, toGarden }) { var s = new Vector3(d.z, 0, -d.x); ring.Add(Cross + d * j - s * 9.2f + Vector3.up * .045f); ring.Add(Cross + d * j + s * 9.2f + Vector3.up * .045f); }
        b.Poly("Asphalt", Vector3.up, ring.OrderBy(p => Mathf.Atan2(p.z - Cross.z, p.x - Cross.x)).ToArray());
        // public road and gate forecourt
        var pub = publicRoad = Smooth(W(-300, 960), W(60, 1080), W(330, 1165), W(625, 1235), W(960, 1330), W(1400, 1440));
        AddRoad(pub, 6); b.Ribbon("Asphalt", pub, -6, 6, .04f); for (int i = 0; i < pub.Count - 1; i += 3) b.Ribbon("RoadWhite", new[] { pub[i], pub[i + 1] }, -.08f, .08f, .06f);
        b.Poly("Asphalt", Vector3.up, new(-17, .05f, 10), new(17, .05f, 10), new(24, .05f, -50), new(-24, .05f, -43));
        for (int i = 0; i < 7; i++) b.Ribbon("RoadYellow", new[] { new Vector3(-12 + i * 1.6f, 0, -14), new Vector3(-10 + i * 1.6f, 0, -10) }, -.12f, .12f, .07f);
        LookBuildings.Forecourt(b);
        b.m = Matrix4x4.TRS(Admin, Quaternion.Euler(0, Yaw(-toAdmin), 0), Vector3.one); b.Box("Paver", -30, 30, 0, .12f, 12, 35); b.m = Matrix4x4.identity;
        b.Make("Roads", root);
        var g = new MB(); g.m = Matrix4x4.TRS(Cross + south * 15, Quaternion.Euler(0, Yaw(south), 0), Vector3.one);
        g.Cyl("Steel", 0, 0, 0, 3.4f, .05f, .05f, 8); g.Box("SignBlue", -.9f, .9f, 2.3f, 3.3f, .04f, .1f); g.Make("Direction sign", root);
    }

    public static void Roundel(MB b, float x, float y, float z)
    { var p = new Vector3[20]; for (int i = 0; i < 20; i++) { float a = i * Mathf.PI / 10; p[i] = new(x + .42f * Mathf.Cos(a), y + .42f * Mathf.Sin(a), z + .06f); } b.Poly("White", Vector3.forward, p); }

    public static void Info(Transform at, string title, string info, Vector3 view, float height)
    { var p = at.gameObject.AddComponent<Place>(); p.title = title; p.info = info; p.viewPoint = view; p.labelHeight = height; }

    static void Gate()
    {
        var o = new GameObject("Main gate").transform; o.SetParent(root); o.rotation = Quaternion.Euler(0, 180, 0);   // front faces the public road
        var b = new MB(); const float H = 8.2f;
        foreach (int s in new[] { -1, 1 })
        {
            b.ArchWall("Brick", s * 4.6f, 7.6f, H, 5.6f, 6.4f, 1.4f, 2.8f);       // vehicle arch
            b.ArchWall("Brick", s * 10.3f, 3.8f, H, 1.9f, 3.4f, 1.1f, 2.2f);      // pedestrian arch
            float t = s * 13.8f;                                                 // end tower
            b.Box("Brick", t - 1.6f, t + 1.6f, 0, 9.4f, -1.6f, 1.6f); b.Box("White", t - 1.9f, t + 1.9f, 9.4f, 9.9f, -1.9f, 1.9f); b.Box("White", t - 1.65f, t + 1.65f, 7.2f, 7.45f, -1.65f, 1.65f);
            Roundel(b, s * 8f, 7, 1.4f); Roundel(b, s * 10.3f, 5.6f, 1.1f); Roundel(b, t, 5.8f, 1.6f); b.Window(t, 1.2f, 1.6f, 1, 2.4f, true);
            foreach (int side in new[] { -1, 1 })                                // open iron gate leaves
            {
                float x = s * 4.6f + side * 2.7f;
                for (int k = 0; k < 12; k++) b.Cyl("BlackMetal", x, -1.6f - k * .22f, .1f, 3.6f + .5f * Mathf.Sin(k / 11f * 1.57f), .025f, .025f, 6);
                foreach (float y in new[] { .3f, 1.6f, 3.2f }) b.Box("BlackMetal", x - .03f, x + .03f, y, y + .08f, -4.1f, -1.5f);
            }
            b.m = Matrix4x4.TRS(new Vector3(s * 15.2f, 0, 0), Quaternion.Euler(0, s * -28, 0), Vector3.one);   // flared wing walls
            float a0 = s > 0 ? 0 : -14, a1 = s > 0 ? 14 : 0; b.Box("Brick", a0, a1, 0, 3.4f, -.25f, .25f); b.Box("White", a0, a1, 3.4f, 3.65f, -.4f, .4f);
            b.m = Matrix4x4.TRS(new Vector3(s * 4.3f, H + 4.6f, 0), Quaternion.Euler(0, 0, -s * Mathf.Atan2(4.1f, 8.4f) * Mathf.Rad2Deg), Vector3.one); b.Box("White", -4.9f, 4.9f, 0, .35f, -1.7f, 1.7f);
            b.m = Matrix4x4.identity;
        }
        b.Box("Brick", -.8f, .8f, 0, H, -1.4f, 1.4f);
        b.Box("White", -12.3f, 12.3f, H, H + .35f, -1.75f, 1.75f); b.Box("White", -8.6f, 8.6f, H + .35f, H + 2.1f, -1.45f, 1.45f); b.Box("White", -8.9f, 8.9f, H + 2.1f, H + 2.4f, -1.8f, 1.8f);
        b.Pediment("Brick", 0, 8.4f, H + 2.4f, 4.1f, -1.3f, 1.3f);
        b.Make("Gate", o);
        Model("SignGate", new(0, H + 1.2f, 1.5f), 0, o); Model("SignGate", new(0, H + 1.2f, -1.5f), 180, o); Model("Crest", new(0, H + 3.9f, 1.35f), 0, o, 1.15f);
        var w = new MB();
        foreach (var line in new[] { Smooth(new(-27.3f, 0, -6.5f), W(400, 1130), W(110, 1045)), Smooth(new(27.3f, 0, -6.5f), W(860, 1215), W(1250, 1300)) }) { w.Ribbon("Brick", line, -.15f, .15f, 2.4f, 2.4f); w.Ribbon("White", line, -.25f, .25f, 2.55f, .15f); }
        w.Make("Boundary wall", root); keepOut.Add(new(0, 0, 40));
        Info(o, "Main gate", "The red-brick entrance to the University of Rasul, with two vehicle arches, two walkways and the university crest.", new(0, 0, -38), 16);
    }

    static void Academic(string name, Vector3 pos, string sign)
    {
        var o = new GameObject(name).transform; o.SetParent(root); o.position = pos; o.rotation = Quaternion.Euler(0, Yaw(Garden - pos), 0); keepOut.Add(new(pos.x, pos.z, 44));
        var b = new MB(); const float L = 11.8f, T = 15.6f;
        void Mass(float x0, float x1, float z0, float z1)
        {
            b.Box("Brick", x0, x1, .6f, L, z0, z1); b.Box("White", x0, x1, L, T, z0, z1); b.Box("BlackStone", x0 - .1f, x1 + .1f, 0, .6f, z0 - .1f, z1 + .1f);
            b.Box("White", x0 - .15f, x1 + .15f, L - .15f, L + .2f, z0 - .15f, z1 + .15f); b.Box("White", x0 - .35f, x1 + .35f, T, T + .35f, z0 - .35f, z1 + .35f); b.Box("Roof", x0, x1, T + .35f, T + .4f, z0, z1);
        }
        void Column(float x, float z)
        {
            b.Box("Buff", x - 1.05f, x + 1.05f, .6f, L - .15f, z - .1f, z + .05f);
            b.Window(x, 1.5f, z + .05f, 1.3f, 2, false); b.Window(x, 5.2f, z + .05f, 1.3f, 2, false); b.Window(x, 8.6f, z + .05f, 1.3f, 2.4f, true); b.Window(x, 12.4f, z, 1.3f, 2.4f, true, "Cream");
        }
        Mass(-31, 31, -20, 18); Mass(15, 31, 17, 20); Mass(-31, -15, 17, 20);
        foreach (int s in new[] { -1, 1 })
        {
            foreach (float x in new[] { 17f, 19.6f, 26.4f, 29f }) Column(s * x, 20);
            foreach (float x in new[] { 9.6f, 12.6f }) Column(s * x, 18);
            b.Box("Buff", s * 23 - 1.8f, s * 23 + 1.8f, 1.2f, 11, 19.9f, 20.08f);
            for (int k = 0; k < 5; k++) b.Box("PaverRed", s * 23 - 1.3f, s * 23 + 1.3f, 2 + k * 2, 2.25f + k * 2, 20, 20.12f);
            b.m = Turn(s * 90); foreach (float x in new[] { -15f, -9, -3, 3, 9, 15 }) Column(x, 31); b.m = Matrix4x4.identity;
        }
        b.m = Turn(180); for (int i = 0; i < 12; i++) Column(-27.5f + i * 5, 20); b.m = Matrix4x4.identity;
        // entrance
        b.Box("White", -7.6f, 7.6f, 0, 17.4f, 15, 20.6f); b.Box("White", -8, 8, 17.4f, 17.8f, 14.8f, 21); b.Pediment("White", 0, 8, 17.8f, 3.6f, 15, 20.8f); b.Window(0, 18.3f, 20.8f, 1.8f, 2, true, "Cream");
        b.Window(0, 10.3f, 20.6f, 4.6f, 5.2f, true, "Cream", .3f); b.Window(0, .9f, 20.6f, 4.4f, 6.4f, true, "Cream", .3f);
        foreach (int s in new[] { -1, 1 }) { b.Window(s * 5.4f, 1.8f, 20.6f, 1.3f, 3.4f, true, "Cream"); b.Window(s * 5.4f, 11, 20.6f, 1.3f, 3, true, "Cream"); }
        for (int i = 0; i < 6; i++) b.Box("BlackStone", -8.6f - i * .3f, 8.6f + i * .3f, 0, .9f - i * .15f, 20.6f, 25.6f + i * .4f);
        foreach (float x in new[] { -6.8f, -3.7f, 3.7f, 6.8f }) { b.Box("White", x - .6f, x + .6f, .9f, 1.35f, 24, 25.2f); b.Cyl("White", x, 24.6f, 1.35f, 8.1f, .45f, .38f, 18); b.Box("White", x - .58f, x + .58f, 8.1f, 8.5f, 24, 25.2f); }
        b.Box("White", -7.6f, 7.6f, 8.5f, 9.6f, 20.6f, 25.4f); b.Box("White", -7.9f, 7.9f, 9.6f, 9.85f, 20.5f, 25.7f);
        // plaza
        b.Box("Paver", -20, 20, 0, .1f, 25, 38); for (int i = 0; i < 7; i++) b.Box(i % 2 == 0 ? "PaverRed" : "PaverGrey", -18 + i * 5.4f, -15 + i * 5.4f, .1f, .13f, 27.5f, 36);
        LookBuildings.Academic(b); foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 7; k++) Put(Plant("Hedge"), new(s * (17 + k * 2), 0, 22.6f), 0, o);
        b.Make(name, o); Model(sign, new(0, 16.5f, 20.65f), 0, o);
        foreach (int s in new[] { -1, 1 }) { Model("Bollard", new(s * 11, .1f, 28), 0, o); Model("Bench", new(s * 14, .1f, 26.5f), 180, o); }
        Info(o, name, "One of the four-storey academic blocks around the fountain garden, with a white columned entrance.", pos + o.forward * 52, 25);
    }

    static void Administration()
    {
        var o = new GameObject("Administration Block").transform; o.SetParent(root); o.position = Admin; o.rotation = Quaternion.Euler(0, Yaw(Garden - Admin), 0); keepOut.Add(new(Admin.x, Admin.z, 46));
        var b = new MB(); const float T = 12.2f; bool Wing(float x) => x > 30 || (x > 18 && x < 24); float Z(float x) => Wing(x) ? 12.4f : 11;
        b.Box("BrickDark", -36, 36, 0, T, -13, 11); b.Box("White", -36.3f, 36.3f, T, T + .4f, -13.3f, 11.3f); b.Box("Roof", -36, 36, T + .4f, T + .45f, -13, 11);
        foreach (int s in new[] { -1, 1 })
        {
            foreach (float c in new[] { 21f, 33f }) { b.Box("BrickDark", s * c - 3, s * c + 3, 0, T, 11, 12.4f); b.Box("White", s * c - 3.3f, s * c + 3.3f, T, T + .4f, 11, 12.7f); }
            for (float x = 10.5f; x < 36; x += 3)
            {
                b.Box("Buff", s * x - .35f, s * x + .35f, .5f, 11.4f, Z(x), Z(x) + .2f);
                if (x < 34) for (int f = 0; f < 3; f++) b.Window(s * (x + 1.5f), 1.2f + f * 3.7f, Z(x + 1.5f), 1.3f, 2.1f, f == 2, "DarkFrame");
            }
            b.m = Turn(s * 90); for (int k = 0; k < 6; k++) for (int f = 0; f < 3; f++) b.Window(-10 + k * 4, 1.2f + f * 3.7f, 36, 1.4f, 2.1f, f == 2, "DarkFrame"); b.m = Matrix4x4.identity;
        }
        b.m = Turn(180); for (int k = 0; k < 17; k++) for (int f = 0; f < 3; f++) b.Window(-32 + k * 4, 1.2f + f * 3.7f, 13, 1.4f, 2.1f, f == 2, "DarkFrame"); b.m = Matrix4x4.identity;
        b.Box("White", -9, 9, 0, 14.6f, 8, 13); b.Pediment("White", 0, 9.4f, 14.6f, 4.6f, 8, 13.2f); b.Window(0, 15.2f, 13.2f, 2.4f, 2.2f, true, "Cream"); b.Window(0, .6f, 13, 4.6f, 8, true, "Cream", .3f);
        b.ArchWall("White", 0, 7.6f, 10, 5.4f, 8.6f, 18, .8f);
        foreach (int s in new[] { -1, 1 })
        {
            b.Window(s * 6.4f, .8f, 13, 2, 6, true, "Cream"); b.ArchWall("White", s * 6.7f, 5.8f, 10, 3, 7, 18, .8f); Roundel(b, s * 3.5f, 8.8f, 18); b.Box("White", s * 9.2f - .4f, s * 9.2f + .4f, 0, 10, 13, 18);
            foreach (float x in new[] { 3.3f, 8.9f }) b.Cyl("White", s * x, 18.4f, .5f, 9.2f, .42f, .36f, 16);
        }
        b.Box("White", -10, 10, 10, 11, 12.8f, 19); for (int i = 0; i < 4; i++) b.Box("BlackStone", -10.4f - i * .3f, 10.4f + i * .3f, 0, .5f - i * .12f, 13, 19.4f + i * .4f);
        LookBuildings.Administration(b); foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 8; k++) Put(Plant("Hedge"), new(s * (14.5f + k * 2), .11f, 15.2f), 0, o);
        b.Make("Administration", o); Model("SignAdmin", new(0, 13.2f, 13.1f), 0, o);
        Info(o, "Administration Block", "The three-storey administration building. It faces the fountain garden along the avenue.", Admin + o.forward * 50 + o.right * 5.5f, 23);
    }

    // Two buildings whose names are not confirmed: modelled, but left without a public label.
    static void OctagonBuilding(Vector3 p)
    {
        var o = new GameObject("Building near gate (name to confirm)").transform; o.SetParent(root); p += Vector3.left * 12; o.position = p; o.rotation = Quaternion.Euler(0, 90, 0); keepOut.Add(new(p.x, p.z, 27));
        var b = new MB(); b.Box("Brick", -12, 12, 0, 8.4f, -10, 10); b.Box("White", -12.3f, 12.3f, 8.4f, 8.8f, -10.3f, 10.3f);
        foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 })
        {
            b.Prism("Brick", s * 11, t * 9, 0, 9, 4.4f, 8); b.Prism("White", s * 11, t * 9, 9, 9.4f, 4.7f, 8);
            for (int k = 0; k < 8; k++) { b.m = Matrix4x4.TRS(new Vector3(s * 11, 0, t * 9), Quaternion.Euler(0, k * 45, 0), Vector3.one); b.Window(0, 5, 4.07f, 1.1f, 2.4f, true); if (k % 2 == 0) b.Window(0, 1.2f, 4.07f, 1.2f, 1.6f, false); }
            b.m = Matrix4x4.identity;
        }
        for (int k = 1; k < 4; k++) { b.m = Turn(k * 90); foreach (float x in new[] { -3.2f, 0, 3.2f }) b.Window(x, 1.4f, k == 2 ? 10 : 12, 1.4f, 5.6f, true); }
        b.m = Matrix4x4.identity; b.Box("White", -4, 4, 4.6f, 7, 10, 13.5f); foreach (float x in new[] { -3.6f, -1.3f, 1.3f, 3.6f }) b.Cyl("White", x, 13, 0, 4.6f, .24f, .2f, 12);
        b.Window(0, .1f, 10, 2.6f, 3.4f, true); b.Box("Asphalt", -20, 20, 0, .04f, 13, 24); LookBuildings.Octagon(b); b.Make("Octagon building", o);
    }

    static void TwoStorey(Vector3 p)
    {
        var d = (Garden - Cross).normalized; var side = new Vector3(d.z, 0, -d.x); if (side.z > 0) side = -side;    // south side of the garden avenue
        float along = Vector3.Dot(p - Cross, d); p = Cross + d * along + side * 23;
        var o = new GameObject("Two-storey building (name to confirm)").transform; o.SetParent(root); o.position = p; o.rotation = Quaternion.Euler(0, Yaw(-side), 0); keepOut.Add(new(p.x, p.z, 30));
        var b = new MB(); b.Box("Brick", -20, 20, 0, 8.2f, -7, 7); b.Box("White", -20.3f, 20.3f, 8.2f, 8.7f, -7.3f, 7.3f); b.Box("White", -20.1f, 20.1f, 4, 4.25f, -7.1f, 7.1f);
        for (int i = 0; i < 2; i++) { b.m = Turn(i * 180); for (int k = 0; k < 11; k++) { b.Window(-18 + k * 3.6f, 1, 7, 1.4f, 2.1f, false); b.Window(-18 + k * 3.6f, 5, 7, 1.4f, 2.4f, true); } }
        foreach (int s in new[] { -1, 1 })
        {
            b.m = Turn(s * 90); b.Box("White", -5, 5, 7, 8.8f, 20, 24); b.Pediment("White", 0, 5.4f, 8.8f, 2.4f, 20, 24.2f); b.Window(0, .1f, 20, 2.4f, 3.6f, true);
            foreach (float x in new[] { -4.4f, -1.6f, 1.6f, 4.4f }) b.Cyl("White", x, 23.4f, 0, 7, .36f, .3f, 14);
        }
        b.m = Matrix4x4.identity; LookBuildings.TwoStorey(b); b.Make("Two storey", o);
    }

    public static Vector3 Polar(float r, float deg) => new(Mathf.Cos(deg * Mathf.Deg2Rad) * r, 0, Mathf.Sin(deg * Mathf.Deg2Rad) * r);

    static void GardenArea()
    {
        var o = new GameObject("Fountain garden").transform; o.SetParent(root); o.position = Garden; keepOut.Add(new(Garden.x, Garden.z, 68)); var b = new MB();
        List<Vector3> Arc(float r, float a0, float a1) => Enumerable.Range(0, 61).Select(i => Polar(r, Mathf.Lerp(a0, a1, i / 60f))).ToList();
        float Angle(Vector3 p) => Mathf.Repeat(Mathf.Atan2(p.z - Garden.z, p.x - Garden.x) * Mathf.Rad2Deg, 360);
        float entry = Angle(Cross); var gaps = new[] { entry, Angle(BlockA), Angle(BlockB) }.OrderBy(a => a).ToArray();
        // ring road with kerbs, open towards the avenue and the two blocks
        var ring = Enumerable.Range(0, 120).Select(i => Polar(60, i * 3)).ToList();
        b.Ribbon("Paver", ring, -5, -1.2f, .06f, 0, true); b.Ribbon("PaverPink", ring, -1.2f, 1.2f, .06f, 0, true); b.Ribbon("Paver", ring, 1.2f, 5, .06f, 0, true);
        for (int i = 0; i < 3; i++) b.Ribbon("Kerb", Arc(65.2f, gaps[i] + 11, (i == 2 ? gaps[0] + 360 : gaps[i + 1]) - 11), -.15f, .15f, .24f, .24f);
        for (int i = 0; i < 4; i++) b.Ribbon("Kerb", Arc(54.8f, entry + i * 90 + 4, entry + i * 90 + 86), -.15f, .15f, .24f, .24f);
        b.Disc("Lawn", 55, .1f, 96); b.Disc("PaverGrey", 14, .14f); b.Ribbon("PaverRed", Arc(13.2f, 0, 360), -.4f, .4f, .16f); b.Ribbon("PaverPink", Arc(9.6f, 0, 360), -.5f, .5f, .16f);
        for (int i = 0; i < 4; i++)
        {
            float a0 = entry + i * 90; Vector3 P(float r, float off) => Polar(r, a0 + off); var lift = Vector3.up * .1f;
            var path = Smooth(P(55, 0), P(46, 12), P(35, 20), P(24, 17), P(13.5f, 0));
            b.Ribbon("PaverGrey", path, -2, 2, .13f); b.Ribbon("Marble", path, -2.35f, -2, .17f, .1f); b.Ribbon("Marble", path, 2, 2.35f, .17f, .1f); b.Ribbon("PaverPink", path, -.45f, .45f, .145f);
            for (int k = 1; k < path.Count - 1; k++)
            {
                var d = (path[k + 1] - path[k]).normalized; var s = new Vector3(d.z, 0, -d.x);
                foreach (int q in new[] { -1, 1 })
                {
                    var at = path[k] + s * (3.2f * q) + lift;
                    if (k % 4 == 0) Model("Bollard", at, Yaw(d), o); else if (k % 4 == 2) Put(Plant("Cone"), at, 0, o, R(.85f, 1.1f)); else Put(Plant("Marigold"), at, R(0, 360), o);
                }
            }
            var gz = P(37, 52); b.m = Matrix4x4.Translate(gz); b.Disc("Paver", 6.2f, .13f, 32); b.m = Matrix4x4.identity; Model("Gazebo", gz + Vector3.up * .12f, Yaw(-gz), o);
            for (int k = 0; k < 16; k++) if (k != 0) Put(Plant("Marigold"), gz + Quaternion.Euler(0, k * 22.5f + Yaw(-gz), 0) * Vector3.forward * 7 + lift, R(0, 360), o);
            for (int k = 0; k < 9; k++) Put(Plant(k % 3 == 1 ? "Palm" : k % 3 == 0 ? "Ball" : "Shrub"), P(52, 8 + k * 9.2f) + lift, R(0, 360), o, k % 3 == 1 ? .8f : 1);
            foreach (float a in new[] { 30f, 60f }) Model("Bench", P(16, a) + lift, Yaw(P(1, a)) , o);
        }
        for (int i = 0; i < 26; i++) { float a = i * 360f / 26; if (gaps.All(g => Mathf.Abs(Mathf.DeltaAngle(g, a)) > 15)) Put(Plant(i % 2 == 0 ? "Palm" : "Shrub"), Polar(68.5f, a), R(0, 360), o, i % 2 == 0 ? .9f : 1.2f); }
        b.Make("Garden", o); Model("Fountain", Vector3.up * .13f, 0, o);
        // curtains of water between the bowls; heights and radii are those of the fountain model
        var fall = new MB(); void Curtain(float y0, float r0, float y1, float r1) { for (int k = 0; k < 4; k++) { float a = k / 4f, c = (k + 1) / 4f; fall.Cyl("WaterFall", 0, 0, Mathf.Lerp(y0, y1, c * c) + .13f, Mathf.Lerp(y0, y1, a * a) + .13f, Mathf.Lerp(r0, r1, c), Mathf.Lerp(r0, r1, a), 40); } }
        Curtain(5.34f, .70f, 4.38f, .92f); Curtain(4.44f, 1.30f, 3.14f, 1.62f); Curtain(3.20f, 2.05f, 1.15f, 2.45f); fall.Make("Falling water", o, false, false).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Spray(o, new(0, 6.1f, 0), -90, 0, 3.2f, 140, true); for (int i = 0; i < 8; i++) { float a = i * 45 + 22; Spray(o, Quaternion.Euler(0, a, 0) * new Vector3(0, .9f, 5.6f), -62, a + 180, 5, 50, false); Splash(o, Quaternion.Euler(0, a, 0) * new Vector3(0, 1.0f, 3.9f), 18, .25f); }
        Splash(o, new Vector3(0, 1.32f, 0), 70, 2.4f);
        Info(o, "Fountain garden", "The circular garden at the heart of the campus: a tiered white fountain, four curved paths and four gazebos.", Garden + (Cross - Garden).normalized * 40, 13);
    }

    /// Drops thrown up where water lands: on a ring of the given radius when it is wider than half a metre.
    static void Splash(Transform o, Vector3 p, float rate, float radius)
    {
        var g = new GameObject("Splash"); g.transform.SetParent(o, false); g.transform.localPosition = p; g.transform.localRotation = Quaternion.Euler(-90, 0, 0); var ps = g.AddComponent<ParticleSystem>();
        var m = ps.main; m.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 1.5f); m.startLifetime = .38f; m.startSize = new ParticleSystem.MinMaxCurve(.05f, .20f); m.startColor = new Color(1, 1, 1, .55f); m.gravityModifier = .8f; m.maxParticles = 60; m.prewarm = true;
        var e = ps.emission; e.rateOverTime = rate; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 22; s.radius = radius; s.radiusThickness = radius > .5f ? .05f : 1;
        var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Kit.M("Spray"); r.shadowCastingMode = ShadowCastingMode.Off;
    }
    static void Spray(Transform o, Vector3 p, float pitch, float yaw, float speed, float rate, bool top)
    {
        var g = new GameObject("Water jet"); g.transform.SetParent(o, false); g.transform.localPosition = p; g.transform.localRotation = Quaternion.Euler(pitch, yaw, 0); var ps = g.AddComponent<ParticleSystem>();
        var m = ps.main; m.startSpeed = new ParticleSystem.MinMaxCurve(speed * .9f, speed * 1.1f); m.startLifetime = top ? 1.3f : 1; m.startSize = new ParticleSystem.MinMaxCurve(.05f, .15f); m.gravityModifier = 1; m.maxParticles = 220; m.prewarm = true;
        var e = ps.emission; e.rateOverTime = rate; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = top ? 16 : 3; s.radius = .05f;
        var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Kit.M("Spray"); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .06f; r.lengthScale = 1.4f; r.shadowCastingMode = ShadowCastingMode.Off;
    }

    /// Prefab of one plant with its near, middle and far shapes. Kinds: see LookPlants.Kinds.
    public static GameObject Plant(string kind)
    {
        if (plants.TryGetValue(kind, out var pf) && pf) return pf;
        var g = new GameObject("Plant " + kind); int n = LookPlants.Levels(kind); bool tall = LookPlants.Tall(kind); var levels = new LOD[n];
        // share of the screen height at which each shape hands over. On High (LookQuality, lodBias 1.7) an 8 m tree changes at about 24 m and 75 m, a bush at 7 m
        var share = tall ? new[] { .50f, .16f, .024f } : new[] { .20f, .026f };
        for (int i = 0; i < n; i++)
        {
            var b = new MB(); if (!LookPlants.Build(b, kind, i)) throw new Exception("Unknown plant " + kind);
            var part = b.Make($"Plant {kind} {i}", g.transform, false, false).GetComponent<MeshRenderer>(); if (kind is "Marigold" or "Weeds" || i == n - 1) part.shadowCastingMode = ShadowCastingMode.Off;
            levels[i] = new LOD(share[i], new Renderer[] { part });
        }
        var lod = g.AddComponent<LODGroup>(); lod.SetLODs(levels); lod.RecalculateBounds();
        if (tall) { var c = g.AddComponent<CapsuleCollider>(); c.radius = .26f; c.height = 2.4f; c.center = Vector3.up * 1.1f; }   // trunk
        pf = PrefabUtility.SaveAsPrefabAsset(g, $"Assets/Generated/Prefabs/{kind}.prefab"); UnityEngine.Object.DestroyImmediate(g); return plants[kind] = pf;
    }

    static Vector3[] Tour() { var g = (Cross - Garden).normalized; Vector3 Up(float y) => Vector3.up * y; return new[] { new Vector3(4, 6, -52), new Vector3(4.6f, 3, -16), new Vector3(4.6f, 3, 14), Cross + new Vector3(-6, 16, -45), Cross + g * 6 + Up(14), Garden + g * 52 + Up(11), Garden + new Vector3(30, 9, -34), Garden + new Vector3(-8, 7, -36), Garden + new Vector3(26, 16, 18), Garden + g * 110 + Up(60) }; }
    /// Metres from the low stretches of the guided tour, so the camera does not fly through crowns: slow to draw and nothing to see.
    static float NearTour(Vector3 p)
    {
        var t = Tour(); float best = 1e3f; p.y = 0;
        for (int i = 0; i < t.Length - 1; i++) for (int k = 0; k <= 20; k++) { var q = Vector3.Lerp(t[i], t[i + 1], k / 20f); if (q.y > 17) continue; q.y = 0; best = Mathf.Min(best, (q - p).magnitude); }
        return best;
    }

    /// Trees over the whole campus and the land around it. Runs after all other builders.
    static void Planting()
    {
        var o = new GameObject("Trees").transform; o.SetParent(root); LookFar.Build(root, publicRoad); Physics.SyncTransforms();
        var trunks = root.GetComponentsInChildren<CapsuleCollider>().Where(c => c.GetComponent<LODGroup>()).Select(c => c.transform.position).ToList();
        // keepOut circles, every known road, and open sky: a ball dropped here must land on bare earth
        bool Free(Vector3 p, float road, float clear) => NearRoad(p) > road && keepOut.All(k => new Vector2(p.x - k.x, p.z - k.y).magnitude > k.z) && !GroundsBuilder.OnRoad(p, 3)
            && Physics.SphereCast(p + Vector3.up * 90, clear, Vector3.down, out var hit, 120, ~0, QueryTriggerInteraction.Ignore) && hit.collider is TerrainCollider;
        bool Apart(Vector3 p, float d) => trunks.All(t => new Vector2(p.x - t.x, p.z - t.z).sqrMagnitude > d * d);
        void Add(string kind, Vector3 p, float size) { trunks.Add(p); Put(Plant(kind), p, R(0, 360), o, size); }
        float x0 = Outline.Min(p => p.x), x1 = Outline.Max(p => p.x), z0 = Outline.Min(p => p.z), z1 = Outline.Max(p => p.z);
        for (int i = 0, n = 0; i < 9000 && n < 360; i++)
        {
            var p = new Vector3(R(x0, x1), 0, R(z0, z1)); if (Mathf.PerlinNoise(p.x * .012f + 30, p.z * .012f + 8) < .45f || FromOutline(p) > -8 || !Apart(p, 5) || NearTour(p) < 9 || !Free(p, 22, 2.6f)) continue;
            Add(n % 5 == 0 ? "Eucalyptus" : n % 5 == 3 ? "Kikar" : n % 2 == 0 ? "Tree1" : "Tree2", p, R(.8f, 1.3f)); n++;
        }
        // avenue trees behind the footpaths
        foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 9; k++) { var p = Vector3.Lerp(new(0, 0, 25), Cross, k / 9f) + Vector3.right * (s * 15.5f); if (Apart(p, 5) && Free(p, 13.5f, 1.2f)) Add("Tree2", p, R(.8f, 1)); }
        // tree belt just outside the campus edge, then thinner clumps across the fields
        for (int i = 0, n = 0; i < 6000 && n < 330; i++)
        {
            bool belt = n < 220; var p = new Vector3(R(x0 - 420, x1 + 420), 0, R(z0 - 420, z1 + 420)); float edge = FromOutline(p);
            if (edge < 25 || edge > (belt ? 110 : 420) || !belt && Mathf.PerlinNoise(p.x * .01f + 60, p.z * .01f + 4) < .5f || p.z < 0 && p.z > -110 && Mathf.Abs(p.x) < 60 || !Apart(p, 6) || !Free(p, 22, 2.6f)) continue;
            Add(n % 4 == 0 ? "Tree1" : n % 4 == 1 ? "Kikar" : "Eucalyptus", p, R(.9f, 1.4f)); n++;
        }
        // rough growth where nobody mows
        for (int i = 0, n = 0; i < 3000 && n < 130; i++) { var p = new Vector3(R(x0 - 40, x1 + 40), 0, R(z0 - 40, z1 + 40)); if (Free(p, 24, 1.2f)) { Put(Plant("Weeds"), p, R(0, 360), o, R(.7f, 1.4f)); n++; } }
    }

    static void Systems()
    {
        var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowStrength = .95f; RenderSettings.sun = sun;
        var sky = LookLight.Sky(); LookLight.Reflections();
        var pr = new GameObject("Reflections").AddComponent<ReflectionProbe>(); pr.transform.position = Garden + Vector3.up * 14; pr.size = Vector3.one * 1600; pr.mode = ReflectionProbeMode.Realtime;
        pr.refreshMode = ReflectionProbeRefreshMode.ViaScripting; pr.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces; pr.resolution = 128; pr.farClipPlane = 350; pr.shadowDistance = 0;

        var vol = new GameObject("Look").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = LookLight.Grade();

        var v = new GameObject("Visitor"); v.transform.position = new(0, 1.2f, -38); var cc = v.AddComponent<CharacterController>(); cc.height = 1.8f; cc.radius = .35f; cc.stepOffset = .45f; var ex = v.AddComponent<Explorer>();
        var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(v.transform, false); cam.transform.localPosition = Vector3.up * .72f;
        cam.nearClipPlane = .15f; cam.farClipPlane = 2200; cam.fieldOfView = 62; cam.gameObject.AddComponent<AudioListener>(); cam.GetUniversalAdditionalCameraData().renderPostProcessing = true; ex.cam = cam.transform;
        var g = (Cross - Garden).normalized; Vector3 Up(float y) => Vector3.up * y;
        ex.tourPoints = Tour();
        ex.tourTargets = new[] { new Vector3(0, 7, 0), new Vector3(3, 5, 20), W(655, 1030) + Up(4), Cross + Up(3), Garden + Up(5), Garden + Up(4), Garden + Up(5), BlockA + Up(9), BlockB + Up(9), Garden };

        Assemble.People(root, ex);
        var dn = new GameObject("Day and night").AddComponent<DayNight>(); dn.sun = sun; dn.skybox = sky; dn.lampMaterials = new[] { Kit.M("LampGlow") }; dn.poolMaterial = Kit.M("LampPool"); dn.probe = pr;
        dn.lamps = new[] { new Vector3(0, 6, -6), Garden + Up(7), Garden + g * 34 + Up(7), Garden - g * 34 + Up(7), Vector3.Lerp(BlockB, Garden, .33f) + Up(6), Vector3.Lerp(BlockA, Garden, .33f) + Up(6) }.Concat(streetLamps).Select((p, i) => LookLight.Lamp(p, i > 5, i)).ToArray();
        dn.hour = 9.5f; dn.Apply();
        var earth = root.GetComponentInChildren<Terrain>(); var we = dn.gameObject.AddComponent<WeatherView>(); we.day = dn; we.rain = Kit.M("Rain"); we.ground = earth;
        var lq = dn.gameObject.AddComponent<LookQuality>(); lq.day = dn; lq.contactShade = LookLight.ContactShade; lq.ground = earth;

        var ps = ScriptableObject.CreateInstance<PanelSettings>(); ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI/CampusTheme.tss"); ps.scaleMode = PanelScaleMode.ScaleWithScreenSize; ps.referenceResolution = new Vector2Int(1600, 900); ps.match = .5f;
        AssetDatabase.CreateAsset(ps, "Assets/Generated/Panel.asset");
        var ui = new GameObject("Interface").AddComponent<UIDocument>(); ui.panelSettings = ps; var cu = ui.gameObject.AddComponent<CampusUI>(); cu.explorer = ex; cu.dayNight = dn;
    }
}
