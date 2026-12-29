using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static CampusBuilder;

/// Sound and small life: bird flocks, butterflies, falling leaves, dust and resting animals. Birds.cs moves them, Ambience.cs is heard.
/// Must run after the trees are planted, because it looks for trees, flower beds and free level ground. The shapes come from BlenderSource/make_life.py.
public static class LifeBuilder
{
    const string Shapes = "Assets/Models/Life.txt", Picture = "Assets/Models/Life.png";
    static System.Random rnd; static float Rn(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
    static readonly Dictionary<Collider, (string[] mat, int[] end)> known = new();

    public static void Build(Transform root)
    {
        rnd = new System.Random(515); known.Clear(); Physics.SyncTransforms();
        var o = new GameObject("Life").transform; o.SetParent(root, false); var birds = o.gameObject.AddComponent<Birds>(); var sound = o.gameObject.AddComponent<Ambience>();
        var plants = root.GetComponentsInChildren<LODGroup>().Select(g => g.transform).ToArray();
        var trees = new List<Vector4>();
        foreach (var (kind, high, wide) in new[] { ("Tree1", 8.4f, 3.4f), ("Tree2", 7f, 2.2f), ("Kikar", 6.3f, 3.9f), ("Eucalyptus", 15f, 2.7f) })
            foreach (var t in plants) if (t.name.StartsWith(kind)) { float s = t.lossyScale.y; trees.Add(new(t.position.x, high * s, t.position.z, wide * s)); }
        birds.trees = trees.ToArray(); sound.trees = trees.Select(t => new Vector3(t.x, t.y, t.z)).ToArray(); sound.fountain = Garden + Vector3.up * 2;
        birds.flowers = plants.Where(t => t.name.StartsWith("Marigold")).Select(t => t.position).ToArray();

        var parts = ReadShapes(out var joints); if (parts == null) { Debug.LogWarning("LIFE: no " + Shapes + ", so sound only"); Object.DestroyImmediate(birds); return; }
        var coat = birds.coat = Kit.Add("LifeCoat", null, 1, 1, .2f); coat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Picture)); coat.enableInstancing = true;
        birds.butterflyA = parts["ButterflyA"]; birds.butterflyB = parts["ButterflyB"]; birds.leaf = parts["Leaf"];
        Birds.Kind Kind(string n, float flap, float speed, float shy, float radius, float height, bool hops) => new()
        {
            name = n, perched = parts[n + "Perched"], flying = parts[n + "Flying"], arm = parts[n + "Arm"], hand = parts[n + "Hand"], elbow = joints[n][0], shoulder = new(joints[n][1], joints[n][2], joints[n][3]),
            flap = flap, speed = speed, shy = shy, radius = radius, height = height, hops = hops
        };
        birds.kinds = new[] { Kind("Crow", 4.2f, 9, 7.5f, 26, 15, false), Kind("Pigeon", 6.5f, 12, 5, 34, 18, false), Kind("Myna", 8, 9, 5, 17, 10, false), Kind("Sparrow", 14, 8, 4.5f, 11, 6, true) };

        const int Crow = 0, Pigeon = 1, Myna = 2, Sparrow = 3; var star = W(750, 345); var flocks = new List<Birds.Flock>();
        void Flock(int kind, int count, Vector3 home, float reach, bool roofs = false)
        {
            var k = birds.kinds[kind]; float apart = kind == Crow ? 1.3f : kind == Pigeon ? .55f : kind == Myna ? .7f : .3f, clear = k.height;
            // the circle in the air stays above whatever stands there
            for (int i = 0; i < 60; i++) { var p = home + Polar(k.radius * 1.2f * Mathf.Sqrt((i + .5f) / 60), i * 137.5f); if (Look(p, out var hit, out _)) clear = Mathf.Max(clear, hit.point.y + 3.5f); }
            var spots = new List<Birds.Spot>();
            for (int i = 0; i < 400 && spots.Count < 7; i++) { bool roof = roofs && spots.Count % 2 == 0; var s = Spot(home + Polar(reach * Mathf.Sqrt(Rn(0, 1)), Rn(0, 360)), count, apart, roof, kind is Pigeon or Sparrow); if (s != null) spots.Add(s); }
            if (spots.Count == 0) { Debug.LogWarning($"LIFE: no landing place for {k.name} at {home}"); return; }
            flocks.Add(new Birds.Flock { kind = kind, count = count, home = home, height = clear, spots = spots.ToArray() });
        }
        // the order matters: Low quality keeps the first, third, fifth ...
        Flock(Pigeon, 14, Garden, 48); Flock(Sparrow, 12, Garden + Polar(38, 200), 14); Flock(Crow, 6, Cross + new Vector3(-24, 0, 30), 30); Flock(Pigeon, 16, Vector3.Lerp(Admin, Garden, .25f), 52, true);
        Flock(Myna, 7, new Vector3(-22, 0, 62), 24); Flock(Crow, 7, star, 45); Flock(Myna, 8, W(745, 600), 26); Flock(Sparrow, 10, W(790, 655), 16); Flock(Pigeon, 12, W(746, 480), 50, true); Flock(Crow, 5, GroundsBuilder.OpenGround, 40); Flock(Myna, 6, Admin + new Vector3(0, 0, 58), 28);
        birds.flocks = flocks.ToArray();

        // village dogs and a cat, asleep in the shade of the old campus trees
        var asleep = new List<Transform>();
        foreach (var (what, x, y) in new[] { ("DogResting", 738, 612), ("CatResting", 706, 596), ("DogAsleep", 845, 575), ("CatResting", 724, 582), ("DogAsleep", 900, 590) })
        {
            var want = W(x, y); bool done = false;
            foreach (var t in trees.OrderBy(t => (new Vector3(t.x, 0, t.z) - want).sqrMagnitude).Take(6))
            {
                for (int i = 0; i < 10 && !done; i++)
                {
                    var p = new Vector3(t.x, 0, t.z) + Polar(Rn(1.3f, 2.2f), Rn(0, 360)); if (asleep.Any(a => (a.position - p).sqrMagnitude < 25) || !Look(p, out var hit, out var on) || hit.point.y > .3f || !Soft(hit, on)) continue;
                    if (Enumerable.Range(0, 6).Any(k => !Look(p + Polar(.6f, k * 60), out var h, out _) || Mathf.Abs(h.point.y - hit.point.y) > .05f)) continue;
                    var g = new GameObject(what); g.transform.SetParent(o, false); g.transform.SetPositionAndRotation(hit.point - Vector3.up * .008f, Quaternion.Euler(0, Rn(0, 360), 0)); g.AddComponent<MeshFilter>().sharedMesh = parts[what]; g.AddComponent<MeshRenderer>().sharedMaterial = coat;
                    var c = g.AddComponent<CapsuleCollider>(); c.radius = what == "CatResting" ? .22f : .34f; c.height = 1.4f; c.center = Vector3.up * .7f; asleep.Add(g.transform); done = true;     // tall enough that nobody steps up on it
                }
                if (done) break;
            }
        }
        birds.sleepers = asleep.ToArray(); birds.dust = new[] { DustCloud(o, GroundsBuilder.OpenGround, new Vector3(80, 1, 60), 5) };
        known.Clear(); Debug.Log($"LIFE: {flocks.Count} flocks, {flocks.Sum(f => f.count)} birds, {trees.Count} trees, {birds.flowers.Length} flower beds, {asleep.Count} resting animals");
    }

    // ---------------------------------------------------------------- free ground

    static bool Look(Vector3 p, out RaycastHit hit, out string on)
    {
        on = ""; if (!Physics.Raycast(new Vector3(p.x, 120, p.z), Vector3.down, out hit, 130, ~0, QueryTriggerInteraction.Ignore)) return false; if (hit.collider is TerrainCollider) return true;
        if (!known.TryGetValue(hit.collider, out var k))
        {
            k = (new string[0], new int[0]); var r = hit.collider.GetComponent<MeshRenderer>();
            if (hit.collider is MeshCollider mc && mc.sharedMesh && r) k = (r.sharedMaterials.Select(m => m ? m.name : "").ToArray(), Enumerable.Range(0, mc.sharedMesh.subMeshCount).Select(i => mc.sharedMesh.GetSubMesh(i)).Select(s => s.indexStart + s.indexCount).ToArray());
            known[hit.collider] = k;
        }
        for (int i = 0; i < k.end.Length && i < k.mat.Length; i++) if (hit.triangleIndex * 3 < k.end[i]) { on = k.mat[i]; break; }
        return true;
    }
    static bool Soft(RaycastHit hit, string on) => hit.collider is TerrainCollider || on.Contains("Lawn") || on.Contains("Turf") || on.Contains("Dirt");

    /// A level patch open to the sky with room for the whole flock, or null.
    static Birds.Spot Spot(Vector3 at, int count, float apart, bool roof, bool paving)
    {
        bool Good(Vector3 p, out Vector3 q) { q = p; if (!Look(p, out var hit, out var on) || hit.normal.y < .985f) return false; q = hit.point; return roof ? q.y > 3 && on.Contains("Roof") : q.y < .4f && (Soft(hit, on) || paving && on.StartsWith("Paver")); }
        if (!Good(at, out var mid)) return null; var o = new List<Vector3> { mid }; float reach = apart * Mathf.Sqrt(count) * 1.15f;
        for (int i = 0; i < count * 14 && o.Count < count; i++) { var p = mid + Polar(reach * Mathf.Sqrt(Rn(0, 1)), Rn(0, 360)); if (Good(p, out var q) && Mathf.Abs(q.y - mid.y) < .06f && o.All(e => (e - q).sqrMagnitude > apart * apart)) o.Add(q); }
        return o.Count >= count ? new Birds.Spot { at = o.ToArray() } : null;
    }

    // ---------------------------------------------------------------- shapes and dust

    static Dictionary<string, Mesh> ReadShapes(out Dictionary<string, float[]> joints)
    {
        joints = new(); if (!File.Exists(Shapes) || !File.Exists(Picture)) return null; AssetDatabase.ImportAsset(Picture);
        if (AssetImporter.GetAtPath(Picture) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize != 1024)) { ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 1024; ti.anisoLevel = 2; ti.alphaSource = TextureImporterAlphaSource.None; ti.SaveAndReimport(); }
        var o = new Dictionary<string, Mesh>(); var lines = File.ReadAllLines(Shapes); float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        for (int i = 0; i < lines.Length;)
        {
            var h = lines[i++].Split(' '); if (h[0] == "kind") { joints[h[1]] = h.Skip(2).Select(F).ToArray(); continue; } if (h[0] != "mesh") continue;
            int nv = int.Parse(h[2]), nt = int.Parse(h[3]); var v = new Vector3[nv]; var n = new Vector3[nv]; var u = new Vector2[nv]; var t = new int[nt * 3];
            for (int k = 0; k < nv; k++) { var c = lines[i++].Split(' ').Select(F).ToArray(); v[k] = new(c[0], c[1], c[2]); n[k] = new(c[3], c[4], c[5]); u[k] = new(c[6], c[7]); }
            for (int k = 0; k < nt; k++) { var c = lines[i++].Split(' '); for (int e = 0; e < 3; e++) t[k * 3 + e] = int.Parse(c[e]); }
            var m = new Mesh { name = "Life " + h[1], vertices = v, normals = n, uv = u, triangles = t }; m.RecalculateBounds(); AssetDatabase.CreateAsset(m, $"Assets/Generated/Meshes/Life {h[1]}.asset"); o[h[1]] = m;
        }
        return o;
    }

    /// Thin, slow haze of dust just above dry ground.
    static ParticleSystem DustCloud(Transform o, Vector3 at, Vector3 size, float rate)
    {
        var mat = new Material(Kit.M("Spray")) { name = "LifeDust" }; mat.SetColor("_BaseColor", new Color(.80f, .68f, .52f, .11f)); AssetDatabase.CreateAsset(mat, "Assets/Generated/Materials/LifeDust.mat");
        var g = new GameObject("Drifting dust"); g.transform.SetParent(o, false); g.transform.position = at + Vector3.up * .7f; var ps = g.AddComponent<ParticleSystem>();
        var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(7, 11); m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(2.5f, 6); m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.maxParticles = 60; m.simulationSpace = ParticleSystemSimulationSpace.World; m.prewarm = true; m.cullingMode = ParticleSystemCullingMode.Pause;
        var e = ps.emission; e.rateOverTime = rate; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = size;
        // all three axes must use the same kind of curve
        var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(.5f, 1.4f); v.y = new ParticleSystem.MinMaxCurve(.02f, .12f); v.z = new ParticleSystem.MinMaxCurve(.1f, .6f);
        var c = ps.colorOverLifetime; c.enabled = true; var fade = new Gradient(); fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .35f), new GradientAlphaKey(1, .6f), new GradientAlphaKey(0, 1) }); c.color = fade;
        var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.maxParticleSize = .6f; return ps;
    }
}
