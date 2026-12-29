using System;
using System.IO;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

/// Helpers shared by the interface, which follows the sizes, colours and states of WinUI 3. Looks live in Assets/UI/CampusUI.uss.
public static class Ui
{
    public static readonly Color Accent = new Color32(96, 205, 255, 255), Dark = new Color32(28, 28, 28, 255);

    // Windows' own fonts, read from this computer while the app runs. They are never copied into the project.
    // Where they are missing the built-in font and the drawn icons take over.
    public static FontAsset Regular, Semibold, Icons; static bool looked;
    public static void LoadFonts()
    {
        if (looked && (Regular || !Application.isPlaying)) return;
        looked = true; Regular = Load("SegUIVar.ttf", "segoeui.ttf"); Semibold = Load("seguisb.ttf", "segoeuib.ttf"); Icons = Load("SegoeIcons.ttf", "segmdl2.ttf");
    }
    static FontAsset Load(params string[] files)
    {
        string folder; try { folder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts); } catch { return null; }
        if (string.IsNullOrEmpty(folder)) return null;
        foreach (var f in files)
        {
            string path = Path.Combine(folder, f); if (!File.Exists(path)) continue;
            try { var a = FontAsset.CreateFontAsset(path, 0, 72, 7, GlyphRenderMode.SDFAA, 1024, 1024); if (a) { a.name = Path.GetFileNameWithoutExtension(f); a.hideFlags = HideFlags.HideAndDontSave; return a; } }
            catch (Exception e) { Debug.LogWarning("Font not used: " + f + ", " + e.Message); }
        }
        return null;
    }
    static void Strong(VisualElement e) { if (Semibold) e.style.unityFontDefinition = FontDefinition.FromSDFFont(Semibold); else e.style.unityFontStyleAndWeight = FontStyle.Bold; }

    public static T Put<T>(VisualElement parent, T e, string classes = "", bool pick = false) where T : VisualElement
    {
        foreach (var c in classes.Split(' ')) if (c != "") { e.AddToClassList(c); if (c == "strong") Strong(e); }
        e.pickingMode = pick ? PickingMode.Position : PickingMode.Ignore; parent?.Add(e); return e;
    }
    public static VisualElement Box(VisualElement parent, string classes = "", bool pick = false) => Put(parent, new VisualElement(), classes, pick);
    /// The class "strong" gives the semibold weight.
    public static Label Text(VisualElement parent, string s, string classes = "") => Put(parent, new Label(s) { enableRichText = false }, classes);
    public static Button Btn(VisualElement parent, string s, string classes, Action a, bool focus = true, string icon = null)
    {
        var b = Put(parent, new Button(() => { UISound.Press(); a(); }) { focusable = focus, enableRichText = false }, classes, true); b.RemoveFromClassList(Button.ussClassName);
        if (icon == null) b.text = s; else { b.Add(new UIIcon(icon)); if (s != "") Text(b, s, "btn-text"); }
        return b;
    }
    public static void Keys(VisualElement parent, string keys) { foreach (var k in keys.Split(' ')) Text(parent, k, "key"); }
    public static void Show(VisualElement e, bool on) { var d = on ? DisplayStyle.Flex : DisplayStyle.None; if (e.style.display != d) e.style.display = d; }
    public static void Repaint(VisualElement e) => e.Query<UIIcon>().ForEach(i => i.MarkDirtyRepaint());
    public static string Clock(float hour) { int min = Mathf.RoundToInt(hour * 60) % 1440; return $"{min / 60:00}:{min % 60:00}"; }
    /// The Fluent easing curve for things that arrive.
    public static float Ease(float t) { t = 1 - Mathf.Clamp01(t); return 1 - t * t * t; }
    public static void Round(VisualElement e, float r) => e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
}

/// An icon from Windows' icon font, or a drawn one where that font has none that fits or is missing. Takes the text colour.
public class UIIcon : VisualElement
{
    readonly string kind; Painter2D p; float s;

    static int Glyph(string kind) => kind switch
    {
        "walk" => 0xE805, "car" => 0xE804, "gear" => 0xE713, "keys" => 0xE765, "quit" => 0xE7E8, "home" => 0xE80F, "play" => 0xE768, "up" => 0xE70E, "down" => 0xE70D, "left" => 0xE76B, "right" => 0xE76C,
        "rise" => 0xE74A, "fall" => 0xE74B, "door" => 0xF3B1, "view" => 0xE890, "horn" => 0xE789, "camera" => 0xE722, "user" => 0xE77B, "close" => 0xE711, "menu" => 0xE700, "search" => 0xE721, "message" => 0xE8BD,
        "info" => 0xE946, "link" => 0xE8A7, "route" => 0xE816, "screen" => 0xE7F4, "expand" => 0xE740, "swap" => 0xE8AB, "speed" => 0xEC4A, "touch" => 0xEDA4, "mouse" => 0xE962, "undo" => 0xE7A7, "volume" => 0xE767,
        "sounds" => 0xE93E, "clock" => 0xE823, "weather" => 0xE706, "wide" => 0xF19D, "reset" => 0xE72C, "text" => 0xE8E9, "plus" => 0xE710, "minus" => 0xE738, "minimise" => 0xE921, "restore" => 0xE923, "goal" => 0xE7C1, "exit" => 0xE72B, _ => 0
    };

    public UIIcon(string kind, float size = 16)
    {
        this.kind = kind; style.width = style.height = size; style.flexShrink = 0; pickingMode = PickingMode.Ignore; AddToClassList("icon"); int g = Glyph(kind);
        if (g != 0 && Ui.Icons && Ui.Icons.HasCharacter((char)g, false, true))
        { var l = new Label(((char)g).ToString()) { pickingMode = PickingMode.Ignore }; l.AddToClassList("glyph"); l.style.fontSize = size; l.style.unityFontDefinition = FontDefinition.FromSDFFont(Ui.Icons); Add(l); }
        else generateVisualContent += Draw;
    }

    Vector2 V(float x, float y) => new(x * s, y * s);
    void Path(params float[] a) { p.BeginPath(); p.MoveTo(V(a[0], a[1])); for (int i = 2; i < a.Length; i += 2) p.LineTo(V(a[i], a[i + 1])); }
    void Line(params float[] a) { Path(a); p.Stroke(); }
    void Loop(params float[] a) { Path(a); p.ClosePath(); p.Stroke(); }
    void Solid(params float[] a) { Path(a); p.ClosePath(); p.Fill(); }
    void Arc(float x, float y, float r, float from, float to) { p.BeginPath(); p.Arc(V(x, y), r * s, from, to); p.Stroke(); }
    void Cloud(float y) { Bend(4.2f, 10 + y, 1, 10 + y, 1, 5.8f + y, 4.4f, 5.8f + y, 4.8f, 1.8f + y, 10.8f, 1.8f + y, 11.4f, 5.4f + y, 15, 5.4f + y, 15, 10 + y, 11.8f, 10 + y); p.ClosePath(); p.Stroke(); }
    void Ring(float x, float y, float r) => Arc(x, y, r, 0, 360);
    void Dot(float x, float y, float r) { p.BeginPath(); p.Arc(V(x, y), r * s, 0, 360); p.Fill(); }
    void Bend(float x, float y, params float[] a) { p.BeginPath(); p.MoveTo(V(x, y)); for (int i = 0; i < a.Length; i += 6) p.BezierCurveTo(V(a[i], a[i + 1]), V(a[i + 2], a[i + 3]), V(a[i + 4], a[i + 5])); }

    /// On a grid of 16 by 16.
    void Draw(MeshGenerationContext c)
    {
        s = contentRect.width / 16f; if (!(s > 0)) return;
        p = c.painter2D; p.strokeColor = p.fillColor = resolvedStyle.color; p.lineWidth = Mathf.Max(1.1f * s, 1); p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
        switch (kind)
        {
            case "pin": Bend(8, 14.6f, 1.2f, 7.6f, 2.8f, 1.6f, 8, 1.6f, 13.2f, 1.6f, 14.8f, 7.6f, 8, 14.6f); p.ClosePath(); p.Stroke(); Ring(8, 6.4f, 1.7f); break;
            case "map": Loop(1.8f, 4, 6, 2.3f, 10, 4.1f, 14.2f, 2.4f, 14.2f, 12, 10, 13.7f, 6, 11.9f, 1.8f, 13.6f); Line(6, 2.3f, 6, 11.9f); Line(10, 4.1f, 10, 13.7f); break;
            case "drone": Ring(3.4f, 3.4f, 2.2f); Ring(12.6f, 3.4f, 2.2f); Ring(3.4f, 12.6f, 2.2f); Ring(12.6f, 12.6f, 2.2f); Loop(6, 6, 10, 6, 10, 10, 6, 10); Line(3.4f, 3.4f, 6, 6); Line(12.6f, 3.4f, 10, 6); Line(3.4f, 12.6f, 6, 10); Line(12.6f, 12.6f, 10, 10); break;
            case "tour": Ring(3.2f, 12.8f, 1.7f); Ring(12.8f, 3.2f, 1.7f); Bend(5, 12.8f, 16.4f, 12.8f, 14.4f, 8, 8, 8, 1.6f, 8, .6f, 3.2f, 11, 3.2f); p.Stroke(); break;
            case "run": Line(3, 12.5f, 7.5f, 8, 3, 3.5f); Line(8.5f, 12.5f, 13, 8, 8.5f, 3.5f); break;
            case "jump": Line(8, 10.5f, 8, 2.5f); Line(4.5f, 6, 8, 2.5f, 11.5f, 6); Line(3, 13.5f, 13, 13.5f); break;
            case "rain": Cloud(0); Line(5, 12, 4, 14.4f); Line(8.4f, 12, 7.4f, 14.4f); Line(11.8f, 12, 10.8f, 14.4f); break;
            case "haze": Arc(8, 7.4f, 3, 180, 360); Line(2, 7.4f, 14, 7.4f); Line(3.6f, 10.2f, 12.4f, 10.2f); Line(2, 13, 14, 13); break;
            case "dusk": Arc(8, 10.6f, 3.4f, 180, 360); Line(1.4f, 10.6f, 14.6f, 10.6f); Line(8, 2.2f, 8, 4.4f); Line(2.6f, 5.2f, 4, 6.6f); Line(13.4f, 5.2f, 12, 6.6f); Line(4.4f, 13.4f, 11.6f, 13.4f); break;
            case "moon": Bend(10.2f, 2, 4.4f, 2.2f, 1.6f, 8.8f, 5.6f, 12.6f, 8.4f, 15, 12.6f, 14, 14, 10.8f, 9, 11.8f, 6.6f, 6.4f, 10.2f, 2); p.ClosePath(); p.Stroke(); break;
            case "arrow": p.fillColor = Color.white; Solid(8, 1.4f, 13.4f, 14, 8, 11.2f, 2.6f, 14); p.strokeColor = Ui.Dark; Loop(8, 1.4f, 13.4f, 14, 8, 11.2f, 2.6f, 14); break;
            // from here on only used without the icon font
            case "up": Line(3, 10.4f, 8, 5.4f, 13, 10.4f); break;
            case "down": Line(3, 5.6f, 8, 10.6f, 13, 5.6f); break;
            case "left": case "exit": Line(10.4f, 3, 5.4f, 8, 10.4f, 13); break;
            case "right": Line(5.6f, 3, 10.6f, 8, 5.6f, 13); break;
            case "rise": Line(8, 14, 8, 2.4f); Line(3.5f, 7, 8, 2.4f, 12.5f, 7); break;
            case "fall": Line(8, 2, 8, 13.6f); Line(3.5f, 9, 8, 13.6f, 12.5f, 9); break;
            case "walk": Dot(8.6f, 2.6f, 1.5f); Line(8.4f, 5.6f, 7.6f, 9.2f, 10, 11.4f, 10.4f, 14.4f); Line(7.6f, 9.2f, 6.4f, 12, 4.4f, 14.2f); Line(5, 9, 5.8f, 7, 8.4f, 5.6f, 10.2f, 7.6f, 12.2f, 8); break;
            case "car": Loop(1.8f, 11, 1.8f, 8.2f, 3.8f, 7.4f, 5.4f, 4.4f, 10.6f, 4.4f, 12.2f, 7.4f, 14.2f, 8.2f, 14.2f, 11); Ring(4.8f, 11.2f, 1.5f); Ring(11.2f, 11.2f, 1.5f); break;
            case "play": Loop(4.6f, 2.6f, 13, 8, 4.6f, 13.4f); break;
            case "menu": Line(2, 4, 14, 4); Line(2, 8, 14, 8); Line(2, 12, 14, 12); break;
            case "close": Line(3.4f, 3.4f, 12.6f, 12.6f); Line(12.6f, 3.4f, 3.4f, 12.6f); break;
            case "plus": Line(8, 3, 8, 13); Line(3, 8, 13, 8); break;
            case "minus": case "minimise": Line(3, 8, 13, 8); break;
            case "restore": Loop(3, 5.5f, 10.5f, 5.5f, 10.5f, 13, 3, 13); Line(5.5f, 5.5f, 5.5f, 3, 13, 3, 13, 10.5f, 10.5f, 10.5f); break;
            case "search": Ring(6.8f, 6.8f, 4.4f); Line(10, 10, 13.8f, 13.8f); break;
            case "home": Line(2, 7.8f, 8, 2.6f, 14, 7.8f); Line(3.6f, 6.6f, 3.6f, 13.4f, 12.4f, 13.4f, 12.4f, 6.6f); break;
            case "quit": Arc(8, 8.8f, 5.4f, -55, 235); Line(8, 2, 8, 7.6f); break;
            case "camera": Loop(1.8f, 5, 5, 5, 6, 3, 10, 3, 11, 5, 14.2f, 5, 14.2f, 12.8f, 1.8f, 12.8f); Ring(8, 8.8f, 2.4f); break;
            case "door": Line(8.6f, 2.6f, 13.4f, 2.6f, 13.4f, 13.4f, 8.6f, 13.4f); Line(2, 8, 9.4f, 8); Line(6.8f, 5.4f, 9.4f, 8, 6.8f, 10.6f); break;
            case "view": Bend(1.6f, 9.4f, 4, 3.6f, 12, 3.6f, 14.4f, 9.4f); p.Stroke(); Ring(8, 9, 2.4f); break;
            case "horn": Loop(2, 6.4f, 2, 9.6f, 5, 9.6f, 13, 12.6f, 13, 3.4f, 5, 6.4f); break;
            case "keys": Loop(1.6f, 4, 14.4f, 4, 14.4f, 12, 1.6f, 12); Line(5, 9.8f, 11, 9.8f); Line(4, 6.8f, 12, 6.8f); break;
            case "gear": Ring(8, 8, 3.8f); Ring(8, 8, 1.4f); for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4, x = Mathf.Cos(a), y = Mathf.Sin(a); Line(8 + 4.6f * x, 8 + 4.6f * y, 8 + 6.2f * x, 8 + 6.2f * y); } break;
            default: Ring(8, 8, 5.6f); Dot(8, 8, 1); break;
        }
    }
}

/// Clear at the top, dark at the foot, so words stay readable over the live campus.
public class UIShade : VisualElement
{
    static readonly (float y, float a)[] stops = { (.30f, 0), (.55f, .5f), (.78f, .74f), (1, .9f) };
    public UIShade() { pickingMode = PickingMode.Ignore; generateVisualContent += Draw; }
    void Draw(MeshGenerationContext c)
    {
        var r = contentRect; if (!(r.width > 1) || !(r.height > 1)) return;
        int n = stops.Length; var m = c.Allocate(n * 2, (n - 1) * 6);
        foreach (var (y, a) in stops)
        {
            Color32 t = new Color(.08f, .08f, .08f, a);
            m.SetNextVertex(new Vertex { position = new Vector3(0, y * r.height, Vertex.nearZ), tint = t }); m.SetNextVertex(new Vertex { position = new Vector3(r.width, y * r.height, Vertex.nearZ), tint = t });
        }
        // clockwise on screen
        for (int i = 0; i < n - 1; i++) { int k = i * 2; foreach (int j in new[] { k, k + 1, k + 3, k + 3, k + 2, k }) m.SetNextIndex((ushort)j); }
    }
}

// ---------------------------------------------------------------- game controls

/// An on-screen button that acts while it is held, by mouse or finger. White at the moment of pressing, accent colour while held.
public class UIHold : VisualElement
{
    readonly Action<bool> act; int finger = -1; bool down; public readonly Label label;
    public bool Held => down;

    public UIHold(string icon, string text, Action<bool> act, float size = 22)
    {
        this.act = act; AddToClassList("hold"); if (icon != null) Add(new UIIcon(icon, size)); if (text != null) label = Ui.Text(this, text, "hold-text");
        RegisterCallback<PointerDownEvent>(e => { if (down || e.button != 0) return; finger = e.pointerId; this.CapturePointer(finger); Press(); e.StopPropagation(); });
        RegisterCallback<PointerUpEvent>(e => { if (e.pointerId == finger) Release(); });
        RegisterCallback<PointerCancelEvent>(e => { if (e.pointerId == finger) Release(); });
        RegisterCallback<PointerCaptureOutEvent>(e => { if (e.pointerId == finger) Release(); });
        RegisterCallback<DetachFromPanelEvent>(_ => Release());
    }
    public void Press()
    {
        if (down) return;
        down = true; AddToClassList("press"); Ui.Repaint(this); UISound.Tick(); act(true);
        schedule.Execute(() => { RemoveFromClassList("press"); EnableInClassList("held", down); Ui.Repaint(this); }).StartingIn(110);
    }
    public void Release()
    {
        if (!down) return;
        int f = finger; finger = -1; down = false; RemoveFromClassList("press"); RemoveFromClassList("held"); Ui.Repaint(this); act(false);
        if (f >= 0 && this.HasPointerCapture(f)) this.ReleasePointer(f);
    }
}

/// Round movement pad: one disc with four directions. Between two of them both count, and the finger may slide from one to another.
public class UIPad : VisualElement
{
    const float Inner = .34f;
    static readonly string[] kinds = { "up", "right", "down", "left" }; static readonly float[] middle = { -90, 0, 90, 180 };
    readonly Action<Vector2> act; readonly UIIcon[] arrows = new UIIcon[4]; int finger = -1, hover = -1; bool down, fresh; Vector2 now;

    public UIPad(float size, Action<Vector2> act)
    {
        this.act = act; AddToClassList("disc"); pickingMode = PickingMode.Position; style.width = style.height = size; Ui.Round(this, size / 2); generateVisualContent += Draw; float z = Mathf.Round(size * .12f);
        for (int i = 0; i < 4; i++)
        {
            var a = arrows[i] = new UIIcon(kinds[i], z); float t = middle[i] * Mathf.Deg2Rad; a.style.position = Position.Absolute; Add(a);
            a.style.left = size / 2 + Mathf.Cos(t) * size * .335f - z / 2 - 1; a.style.top = size / 2 + Mathf.Sin(t) * size * .335f - z / 2 - 1;
        }
        RegisterCallback<PointerDownEvent>(e => { if (down || e.button != 0) return; finger = e.pointerId; this.CapturePointer(finger); Press(Direction(e.localPosition)); e.StopPropagation(); });
        RegisterCallback<PointerMoveEvent>(e => { if (down) { if (e.pointerId == finger) Turn(Direction(e.localPosition)); } else Hover(e.localPosition); });
        RegisterCallback<PointerLeaveEvent>(_ => { if (hover < 0) return; hover = -1; MarkDirtyRepaint(); });
        RegisterCallback<PointerUpEvent>(e => { if (e.pointerId == finger) Release(); });
        RegisterCallback<PointerCancelEvent>(e => { if (e.pointerId == finger) Release(); });
        RegisterCallback<PointerCaptureOutEvent>(e => { if (e.pointerId == finger) Release(); });
        RegisterCallback<DetachFromPanelEvent>(_ => Release());
    }
    /// x is right, y is up; each -1, 0 or 1.
    Vector2 Direction(Vector2 at)
    {
        var d = at - new Vector2(resolvedStyle.width, resolvedStyle.height) / 2; if (d.magnitude < resolvedStyle.width * .06f) return Vector2.zero;
        int k = (Mathf.RoundToInt(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg / 45) + 8) % 8; return new Vector2(k is 7 or 0 or 1 ? 1 : k is 3 or 4 or 5 ? -1 : 0, k is 1 or 2 or 3 ? -1 : k is 5 or 6 or 7 ? 1 : 0);
    }
    void Hover(Vector2 at)
    {
        var d = at - new Vector2(resolvedStyle.width, resolvedStyle.height) / 2; int h = d.magnitude > resolvedStyle.width / 2 ? -1 : (Mathf.RoundToInt(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg / 90) + 5) % 4;
        if (h != hover) { hover = h; MarkDirtyRepaint(); }
    }
    public void Press(Vector2 to) { if (down) return; down = true; fresh = true; UISound.Tick(); now = Vector2.zero; Turn(to); schedule.Execute(() => { fresh = false; Paint(); }).StartingIn(110); }
    void Turn(Vector2 to) { if (to == now) return; now = to; Paint(); act(to); }
    public void Release()
    {
        if (!down) return;
        int f = finger; finger = -1; down = fresh = false; now = Vector2.zero; Paint(); act(Vector2.zero); if (f >= 0 && this.HasPointerCapture(f)) this.ReleasePointer(f);
    }
    bool On(int i) => i switch { 0 => now.y > 0, 1 => now.x > 0, 2 => now.y < 0, _ => now.x < 0 };
    void Paint() { MarkDirtyRepaint(); for (int i = 0; i < 4; i++) { arrows[i].EnableInClassList("dark", On(i)); arrows[i].MarkDirtyRepaint(); } }

    void Draw(MeshGenerationContext c)
    {
        float r = layout.width / 2 - 1; if (!(r > 4)) return;
        var p = c.painter2D; var m = new Vector2(contentRect.x + contentRect.width / 2, contentRect.y + contentRect.height / 2); float q = r * Inner;
        for (int i = 0; i < 4; i++)
        {
            bool on = On(i); if (!on && (down || hover != i)) continue;
            p.fillColor = on ? fresh ? new Color(1, 1, 1, .92f) : Ui.Accent : new Color(1, 1, 1, .16f);
            p.BeginPath(); p.Arc(m, r, middle[i] - 45, middle[i] + 45); p.Arc(m, q, middle[i] + 45, middle[i] - 45, ArcDirection.CounterClockwise); p.ClosePath(); p.Fill();
        }
        p.strokeColor = new Color(1, 1, 1, .2f); p.lineWidth = 1; p.BeginPath(); p.Arc(m, q, 0, 360); p.Stroke();
        for (int i = 0; i < 4; i++) { float a = (45 + i * 90) * Mathf.Deg2Rad; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); p.BeginPath(); p.MoveTo(m + d * q); p.LineTo(m + d * r); p.Stroke(); }
    }
}

/// Speed in large figures with the gear beside it.
public class UISpeed : VisualElement
{
    int speed = -1, gear = -1; readonly Label number; readonly Label[] gears = new Label[4];
    public UISpeed()
    {
        var a = Ui.Box(this, "speed-words"); number = Ui.Text(a, "0", "speed-number strong"); Ui.Text(a, "km/h", "speed-unit t2"); var b = Ui.Box(this, "speed-gears"); string[] n = { "P", "R", "N", "D" };
        for (int i = 0; i < 4; i++) gears[i] = Ui.Text(b, n[i], "gear"); Set(0, 0);
    }
    /// gear: 0 parked, 1 reverse, 2 neutral, 3 drive.
    public void Set(float kmh, int g)
    {
        int v = Mathf.RoundToInt(kmh); if (v != speed) { speed = v; number.text = v.ToString(); }
        if (g != gear) { gear = g; for (int i = 0; i < 4; i++) gears[i].EnableInClassList("on", i == g); }
    }
}

// ---------------------------------------------------------------- menu controls

/// A row of the settings page: icon, name, note and room for a control on the right.
public class UICard : VisualElement
{
    public readonly VisualElement side; readonly Label note;
    public UICard(string icon, string name, string about)
    {
        AddToClassList("card"); pickingMode = PickingMode.Position; if (icon != null) Add(new UIIcon(icon, 20)); else AddToClassList("kid");
        var w = Ui.Box(this, "card-words"); Ui.Text(w, name, "wrap"); note = Ui.Text(w, about ?? "", "cap t2 wrap"); Ui.Show(note, !string.IsNullOrEmpty(about)); side = Ui.Box(this, "card-side");
    }
    public string Note { set { note.text = value; Ui.Show(note, value != ""); } }
}

/// A card that opens to show more cards.
public class UIExpander : VisualElement
{
    public readonly UICard head; public readonly VisualElement kids; readonly Button chevron; bool open;
    public UIExpander(string icon, string name, string about, bool open, Action<bool> remember)
    {
        AddToClassList("expander"); head = new UICard(icon, name, about); head.AddToClassList("head"); Add(head); kids = Ui.Box(this, "kids");
        chevron = Ui.Btn(head, "", "chevron", () => { Open(!this.open); remember(this.open); }, true, "down"); Open(open);
        head.RegisterCallback<ClickEvent>(e => { if (e.target != head) return; Open(!this.open); remember(this.open); });
    }
    void Open(bool on) { open = on; Ui.Show(kids, on); EnableInClassList("open", on); chevron.Q<UIIcon>().style.rotate = new Rotate(on ? 180 : 0); }
}

public class UIToggle : VisualElement
{
    readonly Func<bool> get; readonly Action<bool> set; readonly VisualElement box; readonly Label word;
    public UIToggle(VisualElement parent, Func<bool> get, Action<bool> set)
    {
        this.get = get; this.set = set; Ui.Put(parent, this, "toggle", true); focusable = true; word = Ui.Text(this, "", "toggle-word"); box = Ui.Box(this, "tg"); Ui.Box(box, "tg-knob"); Refresh();
        RegisterCallback<ClickEvent>(_ => Flip()); RegisterCallback<NavigationSubmitEvent>(e => { Flip(); e.StopPropagation(); });
    }
    void Flip() { UISound.Press(); set(!get()); Refresh(); }
    public void Refresh() { box.EnableInClassList("on", get()); word.text = get() ? "On" : "Off"; }
}

/// Closed list of choices. CampusUI draws the open list above everything else.
public class UICombo : VisualElement
{
    public static Action<VisualElement, string[], int, Action<int>> Open;
    readonly Func<string> text; readonly Label word;
    public UICombo(VisualElement parent, Func<string[]> options, Func<int> get, Action<int> set, Func<string> text = null)
    {
        this.text = text ?? (() => { int i = get(); var o = options(); return i >= 0 && i < o.Length ? o[i] : ""; }); Ui.Put(parent, this, "cb", true); focusable = true; word = Ui.Text(this, "", "cb-word"); Add(new UIIcon("down", 12)); Refresh();
        void Drop() { UISound.Press(); Open?.Invoke(this, options(), get(), i => { set(i); Refresh(); }); }
        RegisterCallback<ClickEvent>(_ => Drop()); RegisterCallback<NavigationSubmitEvent>(e => { Drop(); e.StopPropagation(); });
    }
    public void Refresh() => word.text = text();
}

public class UISlider : VisualElement
{
    readonly float min, max, step; readonly Func<float> get; readonly Action<float> set; readonly Func<float, string> format; readonly VisualElement bar, fill, knob, tip; readonly Label word, tipWord;
    public UISlider(VisualElement parent, float min, float max, float step, Func<float> get, Action<float> set, Func<float, string> format)
    {
        this.min = min; this.max = max; this.step = step; this.get = get; this.set = set; this.format = format; Ui.Put(parent, this, "slider", true); focusable = true;
        word = Ui.Text(this, "", "slider-word t2"); bar = Ui.Box(this, "slider-bar", true); var track = Ui.Box(bar, "slider-track"); fill = Ui.Box(track, "slider-fill"); knob = Ui.Box(track, "slider-knob"); Ui.Box(knob, "slider-dot"); tip = Ui.Box(track, "slider-tip"); tipWord = Ui.Text(tip, "", "cap");
        bar.RegisterCallback<PointerDownEvent>(e => { if (e.button != 0) return; bar.CapturePointer(e.pointerId); AddToClassList("press"); To(e.localPosition.x); });
        bar.RegisterCallback<PointerMoveEvent>(e => { if (bar.HasPointerCapture(e.pointerId)) To(e.localPosition.x); });
        bar.RegisterCallback<PointerUpEvent>(e => { if (bar.HasPointerCapture(e.pointerId)) bar.ReleasePointer(e.pointerId); }); bar.RegisterCallback<PointerCaptureOutEvent>(_ => RemoveFromClassList("press"));
        RegisterCallback<NavigationMoveEvent>(e =>
        {
            int d = e.direction == NavigationMoveEvent.Direction.Left ? -1 : e.direction == NavigationMoveEvent.Direction.Right ? 1 : 0; if (d == 0) return;
            UISound.Tick(); Set(get() + d * step); e.StopPropagation(); focusController?.IgnoreEvent(e);
        });
        Refresh();
    }
    void To(float x) { float w = bar.resolvedStyle.width; if (w > 0) Set(Mathf.Lerp(min, max, x / w)); }
    void Set(float v) { set(Mathf.Clamp(min + Mathf.Round((v - min) / step) * step, min, max)); Refresh(); }
    public void Refresh() { float v = get(); var at = Length.Percent(Mathf.InverseLerp(min, max, v) * 100); fill.style.width = at; knob.style.left = at; tip.style.left = at; word.text = tipWord.text = format(v); }
}
