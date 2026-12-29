using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Puts the modelled people (BlenderSource/make_person.py) into the scene: the visitor's own person and the walking students.
public static class PersonFactory
{
    const string Models = "Assets/Models/", Mats = "Assets/Generated/Materials/";
    const float Height = 1.75f;

    /// The person the visitor controls. localPos is where the feet are, relative to the parent.
    public static Person Create(Transform parent, Vector3 localPos)
    {
        var p = Make("Casual", 0, parent, true); p.name = "Person"; p.transform.localPosition = localPos; return p;
    }

    static readonly (string, int)[] looks = { ("Shirt", 1), ("Scarf", 0), ("Kameez", 0), ("Casual", 1), ("Dupatta", 0), ("Shirt", 2), ("Scarf", 1), ("Kameez", 1), ("Casual", 2), ("Dupatta", 1), ("Shirt", 3), ("Scarf", 2), ("Kameez", 2), ("Dupatta", 2), ("Shirt", 0), ("Scarf", 3), ("Kameez", 3) };

    /// Students: most walk along the paths, some stand talking beside them, a few look at a phone or sit on the benches already in the scene.
    /// A path whose last point equals its first is walked round and round, any other back and forth.
    public static void CreateCrowd(Transform root, Vector3[][] paths, int count)
    {
        var good = (paths ?? new Vector3[0][]).Where(p => p != null && p.Length > 1).ToArray(); if (good.Length == 0 || count < 1) { Debug.LogWarning("Crowd: no usable paths"); return; }
        var rnd = new System.Random(77); float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        var crowd = new GameObject("Students").AddComponent<Crowd>(); crowd.transform.SetParent(root, false);
        crowd.paths = good.Select(p => new Crowd.Path { points = p.Select(q => root ? root.TransformPoint(q) : q).ToArray(), closed = (p[0] - p[p.Length - 1]).sqrMagnitude < .25f }).ToArray(); foreach (var p in crowd.paths) Crowd.Measure(p);
        var list = new List<Crowd.Walker>(); var taken = new List<Vector3>(); int next = 0;
        Crowd.Walker Add(Vector3 at, float yaw, bool stays, Person.Act act, bool phone)
        {
            var (style, colours) = looks[next % looks.Length]; if (act == Person.Act.Sit && style == "Casual") (style, colours) = ("Shirt", 0);      // no backpack against the bench
            var p = Make(style, colours, crowd.transform, false); p.name = "Student " + ++next; p.transform.localScale = Vector3.one * (style is "Scarf" or "Dupatta" ? R(.91f, .97f) : R(.96f, 1.04f));
            p.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); p.act = act; p.phone = phone; p.phoneProp = phone ? Phone(p) : null; p.phase = R(0, 1); p.clock = R(0, 100); p.Pose(stays ? 0 : 1.3f);
            var w = new Crowd.Walker { person = p, stays = stays, home = at, homeYaw = yaw, speed = phone ? R(1.0f, 1.15f) : R(1.2f, 1.5f) }; list.Add(w); return w;
        }

        // on benches
        var benches = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "Bench" && t.position.y < 1.5f).OrderBy(t => t.position.x * 3.7f + t.position.z).ToList(); int seats = Mathf.Min(count / 9, benches.Count);
        for (int k = 0; k < seats; k++)
        {
            var b = benches[k * benches.Count / seats]; bool two = k == 0 && count > 20;
            Add(b.TransformPoint(new Vector3(two ? .42f : R(-.4f, .4f), 0, .02f)), b.eulerAngles.y + (two ? 8 : 0), true, Person.Act.Sit, k == 1); if (two) Add(b.TransformPoint(new Vector3(-.40f, 0, .02f)), b.eulerAngles.y - 6, true, Person.Act.Sit, false);
        }

        // on level paving beside the paths (y above the road surface), clear of walls and parked cars
        Physics.SyncTransforms(); var level = crowd.paths.Where(p => p.points.Average(q => q.y) > .09f).ToArray();
        bool Spot(float radius, float apart, out Vector3 at)
        {
            at = default; if (level.Length == 0) return false;
            for (int k = 0; k < 400; k++)
            {
                var p = level[rnd.Next(level.Length)]; var q = Crowd.Sample(p, R(3, p.length - 3), out var dir); var c = q + Vector3.Cross(Vector3.up, dir) * ((rnd.Next(2) * 2 - 1) * (radius + R(.9f, 2.4f)));
                if (taken.Any(o => (o - c).sqrMagnitude < apart * apart) || Physics.CheckCapsule(c + Vector3.up * (radius + .15f), c + Vector3.up * (radius + 1.2f), radius, ~0, QueryTriggerInteraction.Ignore)) continue;
                bool flat = true; for (int a = 0; a < 9 && flat; a++) flat = Physics.Raycast(c + (a == 8 ? Vector3.zero : Quaternion.Euler(0, a * 45, 0) * Vector3.forward * radius) + Vector3.up * 1.2f, Vector3.down, out var hit, 2) && Mathf.Abs(hit.point.y - q.y) < .035f;
                if (flat) { at = c; taken.Add(c); return true; }
            }
            return false;
        }
        int groups = count >= 24 ? 3 : count >= 12 ? 2 : count >= 8 ? 1 : 0;
        for (int k = 0; k < groups; k++) if (Spot(.95f, 16, out var c))
        {
            int n = k == 1 ? 2 : 3; float turn = R(0, 360), ring = n == 2 ? .48f : .62f;
            for (int m = 0; m < n; m++) { float yaw = turn + m * 360f / n + R(-12, 12); Add(c - Quaternion.Euler(0, yaw, 0) * Vector3.forward * ring, yaw + R(-8, 8), true, Person.Act.Talk, false); }
        }
        for (int k = 0; k < count / 14; k++) if (Spot(.5f, 9, out var c)) Add(c, R(0, 360), true, Person.Act.Walk, true);

        int walking = Mathf.Max(0, count - list.Count); float total = crowd.paths.Sum(p => p.length);
        for (int i = 0; i < walking; i++)
        {
            float s = (i + R(.2f, .8f)) / walking * total; int k = 0; while (k < crowd.paths.Length - 1 && s > crowd.paths[k].length) s -= crowd.paths[k++].length;   // evenly spread over all paths
            int way = rnd.Next(2) * 2 - 1; var at = Crowd.Sample(crowd.paths[k], s, out var dir); dir *= way;
            var w = Add(at + Vector3.Cross(Vector3.up, dir) * .5f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, false, Person.Act.Walk, i % 7 == 3); w.path = k; w.along = s; w.direction = way;
        }
        crowd.walkers = list.ToArray(); Debug.Log($"STUDENTS {list.Count}: {walking} walking, {seats} benches used, {taken.Count} standing places");
    }

    /// A person who never moves, for rooms: plain meshes without bones or scripts, shared by everybody in the same pose. Fits InteriorBuilder.PlacePerson.
    public static void PlaceStill(Transform parent, Vector3 floor, float yaw, bool seated, int i)
    {
        var (style, colours) = looks[Mathf.Abs(i * 5 + 1) % looks.Length]; if (seated && style == "Casual") (style, colours) = ("Shirt", 0);
        var o = new GameObject("Still person").transform; o.SetParent(parent, false); o.localPosition = floor; o.localRotation = Quaternion.Euler(0, yaw + (i * 37 % 21 - 10) * (seated ? .4f : 1), 0); o.localScale = Vector3.one * (style is "Scarf" or "Dupatta" ? .95f : 1);
        string Asset(string part) => $"Assets/Generated/Meshes/PersonStill {style} {(seated ? "sitting" : "standing")} {part}.asset";
        if (!AssetDatabase.LoadAssetAtPath<Mesh>(Asset("LOD0")))
        {
            var p = Make(style, colours, null, false); p.act = seated ? Person.Act.Sit : Person.Act.Talk; p.seat = .49f; p.clock = seated ? 9 : 5; p.Pose(0); Directory.CreateDirectory("Assets/Generated/Meshes");
            foreach (var s in p.GetComponentsInChildren<SkinnedMeshRenderer>(true)) AssetDatabase.CreateAsset(Freeze(s), Asset(s.name)); UnityEngine.Object.DestroyImmediate(p.gameObject);
        }
        Renderer Part(string part, Material m)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Asset(part)); if (!mesh) return null; var g = new GameObject(part); g.transform.SetParent(o, false); g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; return r;
        }
        var look = Look(style, colours); var lods = o.gameObject.AddComponent<LODGroup>(); lods.SetLODs(new[] { new LOD(.22f, new[] { Part("LOD0", look), Part("Cards", Hair(style, colours)) }.Where(r => r).ToArray()), new LOD(.05f, new[] { Part("LOD1", look) }), new LOD(.01f, new[] { Part("LOD2", look) }) });
        lods.localReferencePoint = Vector3.up * .8f; lods.size = Height;
    }

    /// The skin in its present pose as an ordinary mesh, relative to the person's feet.
    static Mesh Freeze(SkinnedMeshRenderer s)
    {
        var a = s.sharedMesh; var top = s.GetComponentInParent<Person>(true).transform.worldToLocalMatrix; var w = a.boneWeights; var bind = a.bindposes; var bones = s.bones.Select((b, i) => top * b.localToWorldMatrix * bind[i]).ToArray();
        Vector3[] v = a.vertices, n = a.normals; var t = a.tangents;
        for (int i = 0; i < v.Length; i++)
        {
            var q = w[i]; var m = new Matrix4x4(); foreach (var (b, k) in new[] { (q.boneIndex0, q.weight0), (q.boneIndex1, q.weight1), (q.boneIndex2, q.weight2), (q.boneIndex3, q.weight3) }) if (k > 0) for (int e = 0; e < 16; e++) m[e] += bones[b][e] * k;
            v[i] = m.MultiplyPoint3x4(v[i]); if (n.Length > 0) n[i] = m.MultiplyVector(n[i]).normalized; if (t.Length > 0) { var d = m.MultiplyVector(t[i]).normalized; t[i] = new Vector4(d.x, d.y, d.z, t[i].w); }
        }
        var c = new Mesh { name = a.name + " still", indexFormat = a.indexFormat, vertices = v, normals = n, tangents = t, uv = a.uv, triangles = a.triangles }; c.RecalculateBounds(); c.UploadMeshData(false); return c;
    }

    /// A plain dark phone in the right hand. Call while the person is still in the modelled pose or any other: it follows the hand.
    static GameObject Phone(Person p)
    {
        Transform hand = Find(p.transform, "RightHand");
        string file = Mats + "PersonPhone.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(file); if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "PersonPhone", renderQueue = AfterContactShade }; m.SetColor("_BaseColor", new Color(.05f, .055f, .065f)); m.SetFloat("_Smoothness", .85f); Directory.CreateDirectory(Mats); AssetDatabase.CreateAsset(m, file); }
        var g = new GameObject("Phone"); g.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
        var along = p.HandAlong; var palm = p.HandPalm; g.transform.localScale = new Vector3(.074f, .150f, .009f) * p.transform.lossyScale.y; g.transform.SetPositionAndRotation(hand.position + (along * .085f + palm * .026f) * p.transform.lossyScale.y, Quaternion.LookRotation(palm, along)); g.transform.SetParent(hand, true); return g;
    }
    static Transform Find(Transform t, string n) => t.GetComponentsInChildren<Transform>(true).First(k => k.name == n);

    static Person Make(string style, int colours, Transform parent, bool visitor)
    {
        string path = Models + "Person" + style + ".fbx"; ImportModel(path);
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (!src) throw new Exception("Missing model " + path);
        var holder = new GameObject("Person " + style); var body = UnityEngine.Object.Instantiate(src, holder.transform); body.name = "Body";
        foreach (var a in body.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(a);
        foreach (var l in body.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(l);
        var all = body.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(s => s.name); if (!all.ContainsKey("LOD0")) throw new Exception(path + " has no skinned mesh LOD0"); all.TryGetValue("Cards", out var cards);
        if (visitor) foreach (var far in new[] { "LOD1", "LOD2" }) if (all.TryGetValue(far, out var s)) UnityEngine.Object.DestroyImmediate(s.gameObject);
        var skins = new[] { "LOD0", "Cards", "LOD1", "LOD2" }.Where(all.ContainsKey).Select(n => all[n]).Where(s => s).ToArray();

        // whatever axes and units the importer chose: stand upright, face +Z, 1.75 m tall, feet at y = 0
        Transform B(string n) => body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n) ?? throw new Exception(path + " has no bone " + n);
        body.transform.localPosition = Vector3.zero; Vector3 up = B("Head").position - B("Hips").position; body.transform.rotation = Quaternion.FromToRotation(up, Vector3.up) * body.transform.rotation;
        Vector3 ahead = B("LeftToe").position - B("LeftFoot").position + B("RightToe").position - B("RightFoot").position; body.transform.rotation = Quaternion.Euler(0, -Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, 0) * body.transform.rotation;
        var box = Measure(skins[0]); float k = Height / box.size.y; body.transform.localScale *= k; box = Measure(skins[0]);
        var hips = B("Hips").position; body.transform.position += new Vector3(-hips.x, -box.min.y, -hips.z); box = Measure(skins[0]);
        if (Mathf.Abs(box.size.y - Height) > .02f || Mathf.Abs(box.min.y) > .01f) Debug.LogError($"{path}: size not corrected, {box}"); else if (visitor) Debug.Log($"PERSON {style} {box.size.y:F2} m tall, feet at {box.min.y:F3}, import scale fixed by {k:F3}");

        var mat = Look(style, colours); var strands = cards ? Hair(style, colours) : null;
        foreach (var s in skins)
        {
            s.sharedMaterials = Enumerable.Repeat(s == cards ? strands : mat, s.sharedMesh.subMeshCount).ToArray(); s.updateWhenOffscreen = false; s.skinnedMotionVectors = false; s.lightProbeUsage = LightProbeUsage.Off; s.quality = visitor ? SkinQuality.Bone4 : SkinQuality.Auto;
            var lb = s.localBounds; float unit = Mathf.Max(1e-5f, (s.rootBone ? s.rootBone : s.transform).lossyScale.x); lb.Expand(1.2f / unit); s.localBounds = lb;     // room for arms and stride
        }
        if (!visitor)
        {
            if (cards) cards.shadowCastingMode = ShadowCastingMode.Off;
            var lods = new List<LOD> { new LOD(all.ContainsKey("LOD1") ? .11f : .004f, cards ? new Renderer[] { all["LOD0"], cards } : new Renderer[] { all["LOD0"] }) };
            if (all.TryGetValue("LOD1", out var mid)) lods.Add(new LOD(all.ContainsKey("LOD2") ? .038f : .004f, new Renderer[] { mid })); if (all.TryGetValue("LOD2", out var far)) lods.Add(new LOD(.004f, new Renderer[] { far }));
            var g = holder.AddComponent<LODGroup>(); g.SetLODs(lods.ToArray()); g.localReferencePoint = Vector3.up * .9f; g.size = Height;
        }
        var p = holder.AddComponent<Person>(); p.Bind(skins); p.Pose(0); if (parent) holder.transform.SetParent(parent, false); return p;
    }

    /// Bounds of the posed skin in world space, worked out here so that no importer or renderer setting can mislead it.
    static Bounds Measure(SkinnedMeshRenderer s)
    {
        var m = s.sharedMesh; var v = m.vertices; var w = m.boneWeights; var bind = m.bindposes; var mats = s.bones.Select((b, i) => b.localToWorldMatrix * bind[i]).ToArray(); var box = new Bounds();
        for (int i = 0; i < v.Length; i++)
        {
            var q = w[i]; var p = mats[q.boneIndex0].MultiplyPoint3x4(v[i]) * q.weight0; if (q.weight1 > 0) p += mats[q.boneIndex1].MultiplyPoint3x4(v[i]) * q.weight1; if (q.weight2 > 0) p += mats[q.boneIndex2].MultiplyPoint3x4(v[i]) * q.weight2; if (q.weight3 > 0) p += mats[q.boneIndex3].MultiplyPoint3x4(v[i]) * q.weight3;
            if (i == 0) box = new Bounds(p, Vector3.zero); else box.Encapsulate(p);
        }
        return box;
    }

    static void ImportModel(string path)
    {
        if (AssetImporter.GetAtPath(path) is not ModelImporter m) throw new Exception("Missing model " + path);
        if (m.animationType == ModelImporterAnimationType.Generic && !m.importAnimation && m.materialImportMode == ModelImporterMaterialImportMode.None && !m.importBlendShapes && m.isReadable) return;
        m.animationType = ModelImporterAnimationType.Generic; m.avatarSetup = ModelImporterAvatarSetup.NoAvatar; m.optimizeGameObjects = false; m.importAnimation = false; m.importBlendShapes = false; m.importCameras = false; m.importLights = false; m.isReadable = true;   // Measure reads the vertices
        m.materialImportMode = ModelImporterMaterialImportMode.None; m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.CalculateMikk; m.SaveAndReimport();
    }

    static Texture2D Picture(string path, bool normal)
    {
        if (AssetImporter.GetAtPath(path) is not TextureImporter t) throw new Exception("Missing texture " + path);
        var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (t.textureType != type || t.maxTextureSize != 1024 || t.anisoLevel != 4) { t.textureType = type; t.sRGBTexture = !normal; t.alphaSource = normal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = false; t.mipmapEnabled = true; t.maxTextureSize = 1024; t.anisoLevel = 4; t.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// Loose hair: strands cut out of a strip texture, seen from both sides.
    // People are drawn just after the solid scenery (queue above 2500): the wide screen-space contact shade is meant for walls and
    // made dark blotches on arms and faces and a dark halo round the figure. Their own soft shade is painted into the textures.
    const int AfterContactShade = 2505;
    static Material Hair(string style, int colours)
    {
        bool brown = (style, colours) is ("Shirt", 2) or ("Casual", 1) or ("Dupatta", 1) or ("Kameez", 2); string file = Mats + (brown ? "PersonHairBrown.mat" : "PersonHairBlack.mat"); var m = AssetDatabase.LoadAssetAtPath<Material>(file); if (m) return m;
        string pic = Models + "PersonHair.png"; if (AssetImporter.GetAtPath(pic) is not TextureImporter t) throw new Exception("Missing texture " + pic);
        if (!t.mipMapsPreserveCoverage) { t.textureType = TextureImporterType.Default; t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = true; t.mipmapEnabled = true; t.mipMapsPreserveCoverage = true; t.alphaTestReferenceValue = .4f; t.wrapMode = TextureWrapMode.Clamp; t.maxTextureSize = 512; t.anisoLevel = 4; t.SaveAndReimport(); }
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = brown ? "PersonHairBrown" : "PersonHairBlack", renderQueue = AfterContactShade + 1, doubleSidedGI = true }; m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(pic)); m.SetColor("_BaseColor", brown ? new Color(.20f, .15f, .115f) : new Color(.145f, .118f, .10f));
        m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .4f); m.SetFloat("_Cull", 0); m.SetFloat("_AlphaToMask", 1); m.SetFloat("_Smoothness", .34f); m.SetFloat("_Metallic", 0); m.EnableKeyword("_ALPHATEST_ON"); m.SetOverrideTag("RenderType", "TransparentCutout");
        Directory.CreateDirectory(Mats); AssetDatabase.CreateAsset(m, file); return m;
    }

    /// One material per set of clothes, shared by everybody who wears it.
    static Material Look(string style, int colours)
    {
        string file = $"{Mats}Person{style}{colours}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(file); if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = $"Person{style}{colours}", renderQueue = AfterContactShade };
        m.SetTexture("_BaseMap", Picture($"{Models}Person{style}_{colours}.png", false)); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Metallic", 0);
        m.SetFloat("_Smoothness", 1); m.SetFloat("_SmoothnessTextureChannel", 1); m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");       // alpha of the picture = how shiny
        m.SetTexture("_BumpMap", Picture($"{Models}Person{style}_n.png", true)); m.SetFloat("_BumpScale", 1); m.EnableKeyword("_NORMALMAP");
        Directory.CreateDirectory(Mats); AssetDatabase.CreateAsset(m, file); return m;
    }
}
