using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Builds drivable cars and parked buses from Assets/Models/Car*.obj and Traffic*.obj (made by BlenderSource/make_car.py and make_traffic.py).
/// Everything it saves goes to Assets/Generated. TrafficFactory uses the same parts and materials.
public static class CarFactory
{
    const string Pre = "Assets/Generated/Prefabs/", Mats = "Assets/Generated/Materials/";
    const float Travel = .2f;

    /// Sizes of one body shape. Unity space: +x is the car's right when it faces +z; only `hub` and `eye` decide which side the driver sits on.
    public class Shape { public string body; public Vector3 inside = Vector3.one, hub, eye, exit, low, lowSize, cabin, cabinSize; public float radius, track, front, rear, seat; }
    public static readonly Shape Sedan = new()
    {
        body = "CarBody", hub = new(.36f, .93f, .36f), eye = new(.36f, 1.19f, -.03f), exit = new(1.5f, .05f, .05f), radius = .305f, track = .735f, front = 1.17f, rear = -1.28f, seat = 0,
        low = new(0, .63f, 0), lowSize = new(1.68f, .66f, 3.72f), cabin = new(0, 1.2f, -.3f), cabinSize = new(1.22f, .5f, 1.8f),
    };
    /// Small upright hatchback, 3.45 m long.
    public static readonly Shape Hatch = new()
    {
        body = "TrafficSmall", inside = new(.89f, 1.03f, .93f), hub = new(.32f, .96f, .335f), eye = new(.32f, 1.23f, -.05f), exit = new(1.4f, .05f, .05f), radius = .275f, track = .65f, front = 1.13f, rear = -1.20f, seat = .02f,
        low = new(0, .62f, 0), lowSize = new(1.46f, .68f, 3.36f), cabin = new(0, 1.23f, -.3f), cabinSize = new(1.18f, .54f, 2.1f),
    };

    /// A complete drivable car. pos is the ground under its middle, in the parent's space; yaw 0 faces +z. small picks the hatchback.
    public static GameObject Create(Vector3 pos, float yaw, Transform parent, Color paint, bool small = false)
    {
        string path = $"{Pre}Car{(small ? "Small" : "")}_{ColorUtility.ToHtmlStringRGB(paint)}.prefab"; var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        return Place(pf ? pf : Save(BuildCar(paint, small ? Hatch : Sedan), path), pos, yaw, parent);
    }

    /// A parked campus bus, 9.2 m long. It cannot be driven.
    public static GameObject CreateBus(Vector3 pos, float yaw, Transform parent)
    {
        const string path = Pre + "CarBus.prefab"; var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!pf)
        {
            var g = new GameObject("Bus"); var r = Part("CarBus", g.transform, Paint(new Color(.90f, .91f, .92f)));
            Box(g, new(0, 1.68f, 0), new(2.4f, 2.7f, 9.1f));
            var lod = g.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.012f, new Renderer[] { r }) }); lod.RecalculateBounds();
            pf = Save(g, path);
        }
        return Place(pf, pos, yaw, parent);
    }

    static GameObject Save(GameObject g, string path) { var pf = PrefabUtility.SaveAsPrefabAsset(g, path); UnityEngine.Object.DestroyImmediate(g); return pf; }
    static GameObject Place(GameObject pf, Vector3 pos, float yaw, Transform parent)
    {
        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf); g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(0, yaw, 0); return g;
    }

    static GameObject BuildCar(Color colour, Shape shape)
    {
        var g = new GameObject("Car"); var t = g.transform; var paint = Paint(colour);
        var body = Part(shape.body, t, paint); var inside = Part("CarInterior", t, paint); inside.transform.localScale = shape.inside;
        if (SlotCentre(body, "CarHeadlight").z < 0) Debug.LogError(shape.body + ".obj faces backwards: check the OBJ export axes");

        // the steering wheel and its column are placed here, not in the model, so the import mirror cannot move them to the left
        var column = Part("CarColumn", t, paint); column.transform.localPosition = shape.hub;
        var wheelPivot = Child("Steering wheel", t, shape.hub); wheelPivot.localRotation = Quaternion.Euler(24, 0, 0); var steering = Part("CarSteer", wheelPivot, paint);

        var rb = g.AddComponent<Rigidbody>(); rb.mass = shape == Sedan ? 1150 : 900; rb.linearDamping = .02f; rb.angularDamping = .4f; rb.interpolation = RigidbodyInterpolation.Interpolate;
        var slide = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Generated/CarBody.asset");
        if (!slide) { slide = new PhysicsMaterial("CarBody") { dynamicFriction = .15f, staticFriction = .15f, bounciness = .05f, frictionCombine = PhysicsMaterialCombine.Minimum }; AssetDatabase.CreateAsset(slide, "Assets/Generated/CarBody.asset"); }
        Box(g, shape.low, shape.lowSize).sharedMaterial = slide; Box(g, shape.cabin, shape.cabinSize).sharedMaterial = slide;

        var car = g.AddComponent<CarController>(); car.wheels = new WheelCollider[4]; car.wheelModels = new Transform[4]; var near = new List<Renderer> { body, inside, column, steering }; var far = new List<Renderer> { body };
        for (int i = 0; i < 4; i++)
        {
            int side = i % 2 == 0 ? -1 : 1; string n = (i < 2 ? "Front " : "Rear ") + (side < 0 ? "left" : "right"); float z = i < 2 ? shape.front : shape.rear;
            var w = Child(n + " wheel", t, new(side * shape.track, shape.radius + Travel / 2, z)).gameObject.AddComponent<WheelCollider>();
            w.radius = shape.radius; w.mass = 22; w.wheelDampingRate = .3f; w.suspensionDistance = Travel; w.forceAppPointDistance = .12f;
            w.suspensionSpring = new JointSpring { spring = 34000, damper = 4200, targetPosition = .5f };
            w.forwardFriction = new WheelFrictionCurve { extremumSlip = .4f, extremumValue = 1, asymptoteSlip = .8f, asymptoteValue = .75f, stiffness = 2 };
            w.sidewaysFriction = new WheelFrictionCurve { extremumSlip = .2f, extremumValue = 1, asymptoteSlip = .5f, asymptoteValue = .8f, stiffness = 2.1f };
            var pivot = Child(n + " wheel model", t, new(side * shape.track, shape.radius, z)); var model = Part("CarWheel", pivot, paint); model.transform.localScale = Vector3.one * (shape.radius / Sedan.radius);
            if (side < 0 == FacesRight(model)) model.transform.localRotation = Quaternion.Euler(0, 180, 0);       // spokes outwards, whichever way the import left them
            car.wheels[i] = w; car.wheelModels[i] = pivot; near.Add(model); far.Add(model);
        }
        car.steeringWheel = wheelPivot; car.driverEye = Child("Driver eye", t, shape.eye); car.exitPoint = Child("Exit point", t, shape.exit);
        car.body = body; car.headSlot = Slot(body, "CarHeadlight"); car.tailSlot = Slot(body, "CarTail"); car.reverseSlot = Slot(body, "CarReverse");
        car.headLights = new[] { -1, 1 }.Select(s => HeadLight(t, new(s * .62f, .64f, shape.lowSize.z / 2 + .09f), s * 3)).ToArray();
        car.dust = new[] { -1, 1 }.Select(s => Dust(t, new(s * shape.track, .12f, shape.rear - .25f))).ToArray(); car.marks = new[] { -1, 1 }.Select(s => Mark(t, new(s * shape.track, .03f, shape.rear))).ToArray();

        var lod = g.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.07f, near.ToArray()), new LOD(.008f, far.ToArray()) }); lod.RecalculateBounds();
        return g;
    }

    // ---------------------------------------------------------------- dust and tyre marks

    static ParticleSystem Dust(Transform parent, Vector3 at)
    {
        var p = Child("Dust", parent, at).gameObject.AddComponent<ParticleSystem>(); p.transform.localRotation = Quaternion.Euler(-25, 180, 0);
        var m = p.main; m.playOnAwake = false; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 70; m.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.2f); m.startSize = new ParticleSystem.MinMaxCurve(.5f, 1.0f); m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.gravityModifier = -.015f;
        var e = p.emission; e.rateOverTime = 0; var s = p.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 22; s.radius = .1f;
        var size = p.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .5f), new Keyframe(1, 3)));
        var fade = p.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(.45f, .5f), new GradientAlphaKey(0, 1) }); fade.color = g;
        var slow = p.limitVelocityOverLifetime; slow.enabled = true; slow.dampen = .12f; slow.limit = .3f;
        var r = p.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Soft("CarDust", Color.white); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.maxParticleSize = .35f; return p;
    }
    static TrailRenderer Mark(Transform parent, Vector3 at)
    {
        var r = Child("Tyre mark", parent, at).gameObject.AddComponent<TrailRenderer>(); r.transform.localRotation = Quaternion.Euler(90, 0, 0); r.alignment = LineAlignment.TransformZ; r.emitting = false; r.time = 14; r.minVertexDistance = .25f; r.startWidth = r.endWidth = .15f; r.numCapVertices = 0; r.textureMode = LineTextureMode.Stretch;
        var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(.38f, 0), new GradientAlphaKey(.38f, .7f), new GradientAlphaKey(0, 1) }); r.colorGradient = g;
        r.sharedMaterial = Soft("CarTyreMark", new Color(.03f, .03f, .035f)); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return r;
    }
    /// See-through material without light; the dust one has a round, cloudy picture.
    static Material Soft(string n, Color c)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(Mats + n + ".mat"); if (m) return m; m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = n };
        if (n == "CarDust")
        {
            const int N = 64; const string file = "Assets/Generated/Textures/CarDust.png"; var t = new Texture2D(N, N, TextureFormat.RGBA32, false); var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float u = (x + .5f) / N * 2 - 1, v = (y + .5f) / N * 2 - 1, d = Mathf.Sqrt(u * u + v * v), cloud = .55f + .9f * (Mathf.PerlinNoise(x * .09f, y * .09f) * .6f + Mathf.PerlinNoise(x * .21f + 9, y * .21f) * .4f - .25f); px[y * N + x] = new Color(1, 1, 1, Mathf.Clamp01(Mathf.SmoothStep(1, 0, d) * cloud)); }
            t.SetPixels(px); Directory.CreateDirectory("Assets/Generated/Textures"); File.WriteAllBytes(file, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); AssetDatabase.ImportAsset(file);
            if (AssetImporter.GetAtPath(file) is TextureImporter i) { i.alphaIsTransparency = true; i.wrapMode = TextureWrapMode.Clamp; i.SaveAndReimport(); } m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(file));
        }
        m.SetColor("_BaseColor", c); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = n == "CarDust" ? 3010 : 2990; AssetDatabase.CreateAsset(m, Mats + n + ".mat"); return m;
    }

    // ---------------------------------------------------------------- parts, shared with TrafficFactory

    public static Transform Child(string n, Transform parent, Vector3 at) { var c = new GameObject(n).transform; c.SetParent(parent, false); c.localPosition = at; return c; }
    static BoxCollider Box(GameObject g, Vector3 centre, Vector3 size) { var b = g.AddComponent<BoxCollider>(); b.center = centre; b.size = size; return b; }
    /// Switched off; CarController and Traffic turn it on after dark.
    public static Light HeadLight(Transform parent, Vector3 at, float yaw)
    {
        var l = Child("Head light", parent, at).gameObject.AddComponent<Light>(); l.transform.localRotation = Quaternion.Euler(5, yaw, 0);
        l.type = LightType.Spot; l.range = 42; l.spotAngle = 78; l.innerSpotAngle = 28; l.intensity = 150; l.color = new Color(1, .95f, .84f); l.shadows = LightShadows.None; l.enabled = false; return l;
    }

    /// One model file as one renderer, with the campus materials. paint and shirt replace CarPaint and TrafficShirt.
    public static MeshRenderer Part(string file, Transform parent, Material paint, Material shirt = null)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/{file}.obj"); if (!src) throw new Exception($"Missing model {file}: run {(file.StartsWith("Car") ? "make_car.py" : "make_traffic.py")} in BlenderSource");
        var from = src.GetComponentInChildren<MeshRenderer>(); var g = new GameObject(file); g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = from.GetComponent<MeshFilter>().sharedMesh; var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterials = from.sharedMaterials.Select(m => { string n = m.name.Split('.')[0].Replace(" (Instance)", ""); return n == "CarPaint" ? paint : n == "TrafficShirt" && shirt ? shirt : Look(n); }).ToArray(); return r;
    }
    public static int Slot(Renderer r, string material) => Array.FindIndex(r.sharedMaterials, m => m.name == material);
    static Vector3 SlotCentre(Renderer r, string material) => r.GetComponent<MeshFilter>().sharedMesh.GetSubMesh(Slot(r, material)).bounds.center;
    /// True when the outer face of a wheel points to +x.
    public static bool FacesRight(Renderer wheel) => Slot(wheel, "CarRim") >= 0 && SlotCentre(wheel, "CarRim").x > 0;

    /// Car paint: a slightly metallic colour under clear varnish that mirrors sky and buildings.
    public static Material Paint(Color c)
    {
        string n = "CarPaint_" + ColorUtility.ToHtmlStringRGB(c); var m = AssetDatabase.LoadAssetAtPath<Material>(Mats + n + ".mat"); if (m) return m;
        var varnish = Shader.Find("Universal Render Pipeline/Complex Lit"); Color.RGBToHSV(c, out _, out float s, out float v); bool white = s < .15f && v > .8f; m = Kit.Add(n, null, 1, 1, white ? .62f : .70f, c, white ? .08f : .42f);
        if (varnish) { m.shader = varnish; m.SetFloat("_ClearCoat", 1); m.SetFloat("_ClearCoatMask", 1); m.SetFloat("_ClearCoatSmoothness", .96f); m.EnableKeyword("_CLEARCOAT"); } else m.SetFloat("_Smoothness", .9f);
        EditorUtility.SetDirty(m); return m;
    }
    public static Material Cloth(Color c) => Get("TrafficShirt_" + ColorUtility.ToHtmlStringRGB(c), c, .12f);
    static Material Get(string name, Color c, float smooth, float metal = 0) { var m = AssetDatabase.LoadAssetAtPath<Material>(Mats + name + ".mat"); return m ? m : Kit.Add(name, null, 1, 1, smooth, c, metal); }
    static Material Look(string n)
    {
        Color G(float v) => new(v, v, v * 1.03f);
        switch (n)
        {
            case "CarTrim": return Get(n, G(.045f), .35f);
            case "CarGloss": return Get(n, G(.03f), .92f);
            case "CarLining": return Get(n, G(.17f), .12f);
            case "CarSeat": return Get(n, G(.14f), .15f);
            case "CarDash": return Get(n, G(.10f), .3f);
            case "CarScreen": return Get(n, new(.05f, .16f, .24f), .85f);
            case "CarChrome": return Get(n, G(.78f), .85f, 1);
            case "CarRim": return Get(n, G(.72f), .72f, .9f);
            case "CarDisc": return Get(n, G(.45f), .55f, .8f);
            case "CarTyre": return Get(n, G(.055f), .16f);
            case "CarAmber": return Get(n, new(.95f, .45f, .05f), .9f);
            case "CarPlate": return Get(n, new(.92f, .92f, .88f), .45f);
            case "CarPlateText": return Get(n, G(.05f), .4f);
            case "CarBusBlue": return Get(n, new(.04f, .20f, .58f), .85f);
            case "CarBusGlass": return Get(n, new(.05f, .07f, .085f), .94f);
            case "CarHeadlight": return Lamp(n, new(.93f, .95f, .97f));
            case "CarTail": return Lamp(n, new(.62f, .03f, .035f));
            case "CarReverse": return Lamp(n, new(.88f, .88f, .88f));
            case "CarGlass": return Glass(n);
            case "TrafficGreen": return Get(n, new(.03f, .30f, .12f), .72f);
            case "TrafficCream": return Get(n, new(.88f, .80f, .52f), .5f);
            case "TrafficCanvas": return Get(n, new(.07f, .075f, .07f), .22f);
            case "TrafficEngine": return Get(n, G(.52f), .5f, .8f);
            case "TrafficShirt": return Cloth(new(.55f, .62f, .70f));
            case "TrafficTrouser": return Get(n, new(.17f, .17f, .20f), .1f);
            case "TrafficSkin": return Get(n, new(.60f, .42f, .31f), .32f);
            case "TrafficHair": return Get(n, G(.05f), .35f);
            case "TrafficHelmet": return Get(n, new(.60f, .05f, .05f), .85f);
            case "TrafficShoe": return Get(n, new(.09f, .07f, .06f), .4f);
        }
        throw new Exception("No look for vehicle material " + n);
    }
    /// Lens whose glow CarController and Traffic switch.
    static Material Lamp(string n, Color c)
    {
        var m = Get(n, c, .93f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; EditorUtility.SetDirty(m); return m;
    }
    /// Tinted see-through glass that keeps full reflections.
    static Material Glass(string n)
    {
        var m = Get(n, new Color(.03f, .045f, .05f, .42f), .97f); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_BlendModePreserveSpecular", 1);
        m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
        EditorUtility.SetDirty(m); return m;
    }
}
