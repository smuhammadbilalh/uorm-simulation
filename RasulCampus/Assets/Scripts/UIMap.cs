using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

/// A picture of the campus from above, taken once when the app starts.
public static class CampusMap
{
    public static Texture2D Picture { get; private set; }
    static Vector2 corner = new(-300, -100); public static float Size { get; private set; } = 600;   // metres

    /// Where a world point lies on the picture: 0..1 from its top left corner.
    public static Vector2 At(Vector3 w) => new((w.x - corner.x) / Size, 1 - (w.z - corner.y) / Size);

    /// The world point at a place on the picture, on the ground.
    public static Vector3 World(Vector2 at) => new(corner.x + at.x * Size, 0, corner.y + (1 - at.y) * Size);

    public static void SetArea(IEnumerable<Vector3> points)
    {
        Vector2 lo = Vector2.one * float.MaxValue, hi = -lo;
        foreach (var p in points) { var q = new Vector2(p.x, p.z); lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
        if (lo.x > hi.x) return;
        Size = Mathf.Max(400, Mathf.Max(hi.x - lo.x, hi.y - lo.y) + 180); corner = (lo + hi) / 2 - Vector2.one * (Size / 2);
    }

    /// Renders the map at midday without trees, people or cars. Everything it touches is put back.
    public static void Take(DayNight day, IEnumerable<GameObject> hide)
    {
        const int N = 1536; Clear();
        var off = new List<Renderer>(); foreach (var g in hide) if (g) foreach (var r in g.GetComponentsInChildren<Renderer>()) if (!r.forceRenderingOff) { r.forceRenderingOff = true; off.Add(r); }
        float hour = day.hour, fog = RenderSettings.fogDensity, lod = QualitySettings.lodBias; var before = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(N, N, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var o = new GameObject("Map camera");
        try
        {
            day.hour = 12; day.Apply(); day.sun.intensity = .8f; RenderSettings.fogDensity = 0; QualitySettings.lodBias = 50;
            var c = o.AddComponent<Camera>(); c.enabled = false; c.orthographic = true; c.orthographicSize = Size / 2; c.aspect = 1; c.nearClipPlane = 1; c.farClipPlane = 420; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.16f, .18f, .17f);
            c.transform.SetPositionAndRotation(new Vector3(corner.x + Size / 2, 400, corner.y + Size / 2), Quaternion.Euler(90, 0, 0)); var d = c.GetUniversalAdditionalCameraData(); d.renderPostProcessing = false; d.renderShadows = false;
            c.targetTexture = rt; c.Render(); c.targetTexture = null;
            RenderTexture.active = rt; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Campus map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            t.ReadPixels(new Rect(0, 0, N, N), 0, 0, false);
            // calm the colours a little, so pins and the arrow stand out
            var px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                var p = px[i]; float l = p.r * .3f + p.g * .59f + p.b * .11f;
                px[i] = new Color32((byte)((l + (p.r - l) * .8f) * .8f), (byte)((l + (p.g - l) * .8f) * .8f), (byte)((l + (p.b - l) * .8f) * .8f), 255);
            }
            t.SetPixels32(px); t.Apply(true, true); Picture = t;
        }
        finally
        {
            RenderTexture.active = before; RenderTexture.ReleaseTemporary(rt); o.SetActive(false); Object.Destroy(o);
            QualitySettings.lodBias = lod; RenderSettings.fogDensity = fog; day.hour = hour; day.Apply(); foreach (var r in off) if (r) r.forceRenderingOff = false;
        }
    }
    public static void Clear() { if (Picture) Object.Destroy(Picture); Picture = null; }
}

/// Round marker with a pin in it. The chosen one is larger and in the accent colour.
public static class UIPin
{
    public static VisualElement Put(VisualElement parent, bool on) { var p = Ui.Box(parent, "pin"); p.Add(new UIIcon("pin", 14)); On(p, on); return p; }
    public static void On(VisualElement pin, bool on) { pin.EnableInClassList("on", on); Ui.Repaint(pin); }
}

/// Round map that turns with the view. The visitor stays in the middle.
public class UIMiniMap : VisualElement
{
    const float R = 84, Base = 1f;      // Base: pixels per metre before zoom
    readonly VisualElement ground, arrow, goal; readonly UIRouteLine line; bool hasGoal; Vector3 goalAt; readonly Label north; readonly Place[] places; readonly VisualElement[] pins; float zoom = .8f;

    public UIMiniMap(Place[] places)
    {
        this.places = places; AddToClassList("minimap");
        var glass = Ui.Box(this, "minimap-glass"); ground = Ui.Box(glass); ground.usageHints = UsageHints.DynamicTransform;
        ground.style.position = Position.Absolute; ground.style.left = ground.style.top = 0;
        line = new UIRouteLine { width = 8 }; ground.Add(line);
        Ui.Box(this, "minimap-ring"); pins = new VisualElement[places.Length];
        for (int i = 0; i < pins.Length; i++) { pins[i] = Ui.Box(this, "dot"); pins[i].usageHints = UsageHints.DynamicTransform; }
        goal = UIPin.Put(this, true); goal.AddToClassList("small"); goal.usageHints = UsageHints.DynamicTransform; Ui.Show(goal, false);
        north = Ui.Text(this, "N", "north cap strong");
        arrow = new UIIcon("arrow", 22); arrow.style.position = Position.Absolute; arrow.style.left = arrow.style.top = R - 11; Add(arrow);
    }

    public void SetPicture() { ground.style.width = ground.style.height = CampusMap.Size * Base; if (CampusMap.Picture) ground.style.backgroundImage = CampusMap.Picture; }

    public void SetRoute(UIRoute route)
    {
        hasGoal = route.Active; goalAt = route.Goal; Ui.Show(goal, hasGoal); line.Set(route.path, CampusMap.Size * Base);
    }

    /// heading: where the view points, facing: where the person or car points, both clockwise from north in degrees.
    public void Set(Vector3 me, float heading, float facing, float wantZoom)
    {
        zoom = Mathf.Lerp(zoom, wantZoom, 1 - Mathf.Exp(-3 * Time.unscaledDeltaTime));
        var at = CampusMap.At(me) * (CampusMap.Size * Base);
        ground.style.transformOrigin = new TransformOrigin(at.x, at.y); ground.style.translate = new Translate(R - at.x, R - at.y);
        ground.style.rotate = new Rotate(-heading); ground.style.scale = new Scale(new Vector3(zoom, zoom, 1));
        arrow.style.rotate = new Rotate(facing - heading);
        float a = -heading * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
        Vector2 Turn(float x, float y) => new(x * cos - y * sin, x * sin + y * cos);
        for (int i = 0; i < pins.Length; i++)
        {
            var w = places[i].transform.position - me; var q = Turn(w.x, -w.z) * (Base * zoom); bool far = q.magnitude > R - 12;
            if (far) q = q.normalized * (R - 8);
            pins[i].style.opacity = far ? .6f : 1; pins[i].style.scale = new Scale(Vector3.one * (far ? .7f : 1)); pins[i].style.translate = new Translate(R + q.x, R + q.y);
        }
        if (hasGoal)
        {
            var w = goalAt - me; var q = Turn(w.x, -w.z) * (Base * zoom); bool far = q.magnitude > R - 12; if (far) q = q.normalized * (R - 8);
            goal.style.translate = new Translate(R + q.x, R + q.y);
        }
        var n = Turn(0, -1) * (R - 11); north.style.translate = new Translate(R + n.x - 12, R + n.y - 12);
    }
}

/// The way to the goal, drawn over a map picture. Only redrawn when it changes.
public class UIRouteLine : VisualElement
{
    public float width = 6; readonly List<Vector2> points = new();
    public UIRouteLine() { pickingMode = PickingMode.Ignore; style.position = Position.Absolute; style.left = style.top = style.right = style.bottom = 0; generateVisualContent += Draw; }
    /// side: length of the map picture's side in this element's units.
    public void Set(List<Vector3> path, float side) { points.Clear(); foreach (var p in path) points.Add(CampusMap.At(p) * side); MarkDirtyRepaint(); }
    void Draw(MeshGenerationContext c)
    {
        if (points.Count < 2) return;
        var p = c.painter2D; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
        foreach (bool top in new[] { false, true })
        {
            p.lineWidth = top ? width * .62f : width; p.strokeColor = top ? Ui.Accent : Ui.Dark; p.BeginPath(); p.MoveTo(points[0]);
            for (int i = 1; i < points.Count; i++) p.LineTo(points[i]);
            p.Stroke();
        }
    }
}

/// Large map: drag to move, wheel to zoom, click to choose a point.
public class UIBigMap : VisualElement
{
    float S = 640;
    readonly VisualElement ground, me; readonly VisualElement goal; readonly UIRouteLine line; readonly Place[] places; readonly VisualElement[] pins; readonly Label[] names;
    readonly System.Action<Vector3, Place> choose; float zoom = 1; Vector2 move, from; bool dragged, hasGoal; Vector3 meAt, goalAt;

    public UIBigMap(Place[] places, System.Action<Vector3, Place> choose)
    {
        this.places = places; this.choose = choose; AddToClassList("mapview");
        ground = Ui.Box(this); ground.style.position = Position.Absolute; ground.style.left = ground.style.top = 0; ground.style.transformOrigin = new TransformOrigin(0, 0); line = new UIRouteLine(); ground.Add(line);
        pins = new VisualElement[places.Length]; names = new Label[places.Length];
        for (int i = 0; i < places.Length; i++) { names[i] = Ui.Text(this, places[i].title, "mapname cap"); pins[i] = UIPin.Put(this, false); }
        goal = UIPin.Put(this, true); me = new UIIcon("arrow", 26); me.style.position = Position.Absolute; me.style.left = me.style.top = 0; Add(me); Resize(S);
        RegisterCallback<WheelEvent>(e => { Zoom(e.delta.y > 0 ? 1 / 1.2f : 1.2f, e.localMousePosition); e.StopPropagation(); });
        RegisterCallback<PointerDownEvent>(e => { if (e.button != 0 || this.HasPointerCapture(e.pointerId)) return; this.CapturePointer(e.pointerId); from = e.localPosition; dragged = false; });
        RegisterCallback<PointerMoveEvent>(e =>
        {
            if (!this.HasPointerCapture(e.pointerId)) return;
            if (!dragged && ((Vector2)e.localPosition - from).magnitude > 6) dragged = true;
            if (dragged) { move += (Vector2)e.deltaPosition; Settle(); }
        });
        RegisterCallback<PointerUpEvent>(e => { if (!this.HasPointerCapture(e.pointerId)) return; this.ReleasePointer(e.pointerId); if (!dragged) Pick(e.localPosition); });
    }
    /// Side of the square map on the page.
    public void Resize(float side)
    { if (!(side > 60) || side == style.width.value.value && side == S) return; float k = side / S; S = side; move *= k; style.width = style.height = ground.style.width = ground.style.height = S; line.Set(way, S); Settle(); }
    readonly List<Vector3> way = new();

    public void SetPicture() { if (CampusMap.Picture) ground.style.backgroundImage = CampusMap.Picture; }
    public void Zoom(float by, Vector2? around = null)
    { var at = around ?? new Vector2(S / 2, S / 2); float z = Mathf.Clamp(zoom * by, 1, 5); move = at - (at - move) * (z / zoom); zoom = z; Settle(); }

    void Pick(Vector2 at)
    {
        for (int i = 0; i < places.Length; i++) if ((On(places[i].transform.position) - at).magnitude < 20) { choose(places[i].viewPoint, places[i]); return; }
        var q = (at - move) / (zoom * S); choose(CampusMap.World(q), null);
    }
    Vector2 On(Vector3 w) => CampusMap.At(w) * (S * zoom) + move;

    public void Set(Vector3 meAt, float facing, UIRoute route)
    { this.meAt = meAt; me.style.rotate = new Rotate(facing); hasGoal = route.Active; goalAt = route.Goal; way.Clear(); way.AddRange(route.path); line.Set(way, S); Settle(); }

    void Settle()
    {
        move = Vector2.Min(Vector2.zero, Vector2.Max(Vector2.one * (S - S * zoom), move));
        ground.style.translate = new Translate(move.x, move.y); ground.style.scale = new Scale(new Vector3(zoom, zoom, 1)); float w = 8 / zoom; if (!Mathf.Approximately(line.width, w)) { line.width = w; line.MarkDirtyRepaint(); }
        for (int i = 0; i < pins.Length; i++) { var q = On(places[i].transform.position); pins[i].style.translate = new Translate(q.x, q.y); names[i].style.translate = new Translate(q.x + 17, q.y - 12); Ui.Show(names[i], zoom >= 1.7f); }
        Ui.Show(goal, hasGoal); var g = On(goalAt); goal.style.translate = new Translate(g.x, g.y); var m = On(meAt); me.style.translate = new Translate(m.x - 13, m.y - 13);
    }
}
