using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

/// Everything on the screen while exploring.
public partial class CampusUI
{
    const Explorer.Mode W = Explorer.Mode.Walk, D = Explorer.Mode.Drive, F = Explorer.Mode.Drone;
    readonly List<UIHold> holds = new(); readonly Dictionary<string, UIHold> named = new(); readonly Dictionary<Explorer.Mode, Button> modeButtons = new(); readonly HashSet<Explorer.Mode> hinted = new();
    readonly List<Label> tags = new(); int[] order; readonly List<Rect> shown = new(); readonly List<(VisualElement e, Explorer.Mode[] modes)> byMode = new();
    VisualElement tagLayer, lookArea, controls, leftSide, rightSide, promptBox, altHint, card, hint, hintKeys; Label hintTitle; UIPad movePad; UISpeed speed; UIHold useWalk; UIMiniMap mini; Label here, clockText, promptText, cardTitle, cardInfo, fps; Place cardPlace;
    Vector2 padWalk, padSteer; int dragging = -1; Explorer.Mode? shownMode; bool touchUsed, controlsOn; float controlsAlpha, hintAlpha, hintUntil, altUntil, altAlpha;

    void BuildHud()
    {
        hud = Ui.Box(root, "fill"); hud.style.opacity = 0; byMode.Clear(); named.Clear(); controlsAlpha = hintAlpha = altAlpha = 0; controlsOn = false;
        // with the pointer free, dragging anywhere that is not a button turns the camera
        lookArea = Ui.Box(hud, "fill", true);
        lookArea.RegisterCallback<PointerDownEvent>(e => { if (dragging >= 0 || e.button != 0) return; dragging = e.pointerId; lookArea.CapturePointer(dragging); });
        lookArea.RegisterCallback<PointerMoveEvent>(e => { if (e.pointerId == dragging) look.Add(e.deltaPosition); });
        void End(int id) { if (id != dragging) return; dragging = -1; if (lookArea.HasPointerCapture(id)) lookArea.ReleasePointer(id); }
        lookArea.RegisterCallback<PointerUpEvent>(e => End(e.pointerId)); lookArea.RegisterCallback<PointerCancelEvent>(e => End(e.pointerId)); lookArea.RegisterCallback<PointerCaptureOutEvent>(e => End(e.pointerId));

        FindSigns(); tagAlpha = null; tagLayer = Ui.Box(hud, "fill"); order = Enumerable.Range(0, places.Length).ToArray();
        foreach (var p in places) { var it = p; var l = Ui.Put(tagLayer, new Label(p.title), "tag cap", true); l.style.visibility = Visibility.Hidden; l.usageHints = UsageHints.DynamicTransform; l.RegisterCallback<ClickEvent>(_ => ShowCard(it)); tags.Add(l); }

        var tools = Ui.Box(hud, "bar tools", true); Ui.Btn(tools, "", "tool", Back, false, "menu"); Ui.Btn(tools, "", "tool", () => Open(Page.Map), false, "map"); Ui.Btn(tools, "", "tool", EnterPhoto, false, "camera"); fps = Ui.Text(hud, "", "fps cap");
        var top = Ui.Box(hud, "top"); var bar = Ui.Box(top, "bar selector", true);
        foreach (var (m, icon, name, _, _) in ways) { var b = Ui.Btn(bar, "", "sel", () => { if (explorer.mode != m) Play(m); }, false); b.Add(new UIIcon(icon)); Ui.Text(b, name, "sel-text"); Ui.Box(b, "sel-line"); modeButtons[m] = b; if (m == D) b.SetEnabled(hasCar); }
        hint = Ui.Box(hud, "tip tip-left", true); var line = Ui.Box(hint, "row"); hintTitle = Ui.Text(line, "", "strong grow"); Ui.Btn(line, "", "tip-close", () => hintUntil = 0, false, "close"); hintKeys = Ui.Box(hint, "tip-keys"); Ui.Show(hint, false);

        var corner = Ui.Box(hud, "corner"); mini = Ui.Put(corner, new UIMiniMap(places), "", true); mini.SetPicture(); mini.RegisterCallback<ClickEvent>(_ => Open(Page.Map));
        var where = Ui.Box(corner, "where"); here = Ui.Text(where, "", "strong here"); clockText = Ui.Text(where, "", "t2 clock"); goalChip = Ui.Btn(corner, "", "chip", ClearGoal, false); goalChip.Add(new UIIcon("goal", 14)); goalText = Ui.Text(goalChip, "", "chip-text"); goalChip.Add(new UIIcon("close", 10)); Ui.Show(goalChip, false);

        // controls for finger and mouse
        controls = Ui.Box(hud, "fill"); controls.style.opacity = 0; leftSide = Ui.Box(controls, "left-side"); rightSide = Ui.Box(controls, "right-side");
        T For<T>(T e, params Explorer.Mode[] modes) where T : VisualElement { byMode.Add((e, modes)); return e; }
        UIHold Hold(VisualElement parent, string id, string icon, string text, string classes, Action<bool> act, float size = 22) { var h = Ui.Put(parent, new UIHold(icon, text, act, size), classes, true); holds.Add(h); named[id] = h; return h; }
        void Move() => GameInput.padMove = shownMode == D ? padSteer : padWalk;
        leftSide.Add(For(movePad = new UIPad(192, v => { padWalk = v; Move(); }), W, F));
        var steer = For(Ui.Box(leftSide, "steer"), D); Hold(steer, "steer left", "left", null, "half", on => { padSteer.x = on ? -1 : 0; Move(); }, 26); Ui.Box(steer, "steer-line"); Hold(steer, "steer right", "right", null, "half", on => { padSteer.x = on ? 1 : 0; Move(); }, 26);

        var walk = For(Ui.Box(rightSide, "grid"), W); Hold(walk, "view", "view", "View", "round", on => { if (on) GameInput.PressView(); }); useWalk = Hold(walk, "get in", "car", "Get in", "round", on => { if (on) GameInput.PressUse(); });
        Hold(walk, "run", "run", "Run", "round", on => GameInput.padRun = on); Hold(walk, "jump", "jump", "Jump", "round", on => GameInput.padBrake = on);
        var drive = For(Ui.Box(rightSide, "drive"), D); var small = Ui.Box(drive, "drive-row"); Hold(small, "horn", "horn", "Horn", "round small", on => { if (on) GameInput.PressHorn(); }, 20); Hold(small, "view car", "view", "View", "round small", on => { if (on) GameInput.PressView(); }, 20); Hold(small, "get out", "door", "Get out", "round small", on => { if (on) GameInput.PressUse(); }, 20);
        var pedals = Ui.Box(drive, "drive-row pedals"); UIHold Pedal(string id, string text, string classes, int ribs, Action<bool> act) { var h = Hold(pedals, id, null, text, classes, act); var r = new VisualElement { pickingMode = PickingMode.Ignore }; r.AddToClassList("ribs"); h.Insert(0, r); for (int i = 0; i < ribs; i++) Ui.Box(r, "rib"); return h; }
        Pedal("brake", "Brake", "pedal", 7, on => { padSteer.y = on ? -1 : named["go"].Held ? 1 : 0; Move(); }); Pedal("go", "Go", "pedal tall", 11, on => { padSteer.y = on ? 1 : named["brake"].Held ? -1 : 0; Move(); });
        var fly = For(Ui.Box(rightSide, "fly-side"), F); Hold(fly, "faster", "run", "Faster", "round", on => GameInput.padRun = on); var lift = Ui.Box(fly, "lift"); Hold(lift, "rise", "rise", null, "half-v", on => GameInput.padUp = on, 22); Ui.Box(lift, "lift-line"); Hold(lift, "fall", "fall", null, "half-v", on => GameInput.padDown = on, 22);

        speed = Ui.Put(hud, new UISpeed(), "speed"); var low = Ui.Box(hud, "low"); promptBox = Ui.Box(low, "prompt", true); Ui.Keys(promptBox, "F"); promptText = Ui.Text(promptBox, ""); promptBox.RegisterCallback<ClickEvent>(_ => GameInput.PressUse());
        altHint = Ui.Box(low, "prompt quiet"); Ui.Keys(altHint, "Alt"); Ui.Text(altHint, "Hold for pointer"); Ui.Show(altHint, false);

        card = Ui.Box(hud, "tip place-card", true); cardTitle = Ui.Text(card, "", "strong wrap"); cardInfo = Ui.Text(card, "", "t2 wrap"); var buttons = Ui.Box(card, "row card-buttons"); Ui.Btn(buttons, "Go there", "btn acc", () => Visit(cardPlace), false); Ui.Btn(buttons, "Close", "btn", () => Ui.Show(card, false), false); Ui.Show(card, false);
    }

    float cardUntil;
    void ShowCard(Place p) { cardPlace = p; cardTitle.text = p.title; cardInfo.text = p.info; Ui.Show(card, true); cardUntil = Time.unscaledTime + 10; }

    /// Which way the visitor faces, clockwise from north.
    float Facing() => explorer.mode == D && explorer.Car ? explorer.Car.transform.eulerAngles.y : explorer.mode == W && explorer.person && !explorer.firstPerson ? explorer.person.transform.eulerAngles.y : cam.transform.eulerAngles.y;

    string Where()
    {
        string name = "Campus grounds"; float best = 75; var me = explorer.transform.position; me.y = 0;
        foreach (var p in places)
        {
            var a = p.transform.position; var b = p.viewPoint; a.y = b.y = 0; float d = Mathf.Min((a - me).magnitude, (b - me).magnitude); if (d < best) { best = d; name = p.title; }
        }
        return name;
    }

    static readonly float[] controlScale = { .92f, 1, 1.2f };
    /// Shows only what the current way of moving needs.
    void SetUpFor(Explorer.Mode m)
    {
        LetGo(); shownMode = m; foreach (var (e, modes) in byMode) Ui.Show(e, Array.IndexOf(modes, m) >= 0); Ui.Show(speed, m == D); Ui.Show(lookArea, m is W or D or F); PlaceSpeed();
        float k = controlScale[GameSettings.ControlSize]; leftSide.style.scale = rightSide.style.scale = new Scale(new Vector3(k, k, 1));
        foreach (var b in modeButtons) { b.Value.EnableInClassList("on", b.Key == m); Ui.Repaint(b.Value); }
        // the first time each way of moving is used, its keys show for a few seconds
        hintUntil = 0; if (m == Explorer.Mode.Menu || !hinted.Add(m)) return;
        hintKeys.Clear(); hintAlpha = 0; hintUntil = Time.unscaledTime + 9; altUntil = Time.unscaledTime + 14;
        var (title, say) = m switch
        {
            W => ("On foot", new[] { "W A S D", "Walk", "Mouse", "Look around", "F", "Get in a car", "Shift", "Run", "Space", "Jump", "V", "Change view" }),
            D => ("Driving", new[] { "W S", "Go and reverse", "A D", "Steer", "Space", "Handbrake", "H", "Horn", "V", "View", "F", "Get out" }),
            F => ("Drone", new[] { "W A S D", "Fly", "Mouse", "Look around", "Shift", "Faster", "E", "Up", "Q", "Down" }),
            _ => ("Tour", new[] { "Esc", "Pause the tour" })
        };
        hintTitle.text = title; for (int i = 0; i < say.Length; i += 2) { var it = Ui.Box(hintKeys, "tip-key"); Ui.Keys(it, say[i]); Ui.Text(it, say[i + 1], "tip-word"); }
    }
    void PlaceSpeed() => speed.style.bottom = controlsOn ? 24 + 238 * controlScale[GameSettings.ControlSize] : 24;

    /// Automatic: for touch, while Alt frees the pointer, or when the mouse does not steer the view.
    bool ControlsWanted()
    {
        if (Input.touchCount > 0) touchUsed = true; else if (touchUsed && Input.anyKeyDown && !Input.GetMouseButton(0) && !Input.GetMouseButton(1)) touchUsed = false;
        return showControls || GameSettings.OnScreen == 1 || GameSettings.OnScreen == 0 && (touchUsed || !GameSettings.MouseLook || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
    }

    int frames; float framesSince;
    void Fps()
    {
        frames++; float t = Time.unscaledTime - framesSince; if (t < .5f) return;
        Ui.Show(fps, GameSettings.ShowFps); if (GameSettings.ShowFps) fps.text = Mathf.RoundToInt(frames / t) + " frames per second"; frames = 0; framesSince = Time.unscaledTime;
    }

    void LateUpdate()
    {
        if (root?.panel == null || hudAlpha <= 0) return;
        var m = explorer.mode; if (m == Explorer.Mode.Menu) return;      // fading out towards the home screen
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f), now = Time.unscaledTime; if (shownMode != m) SetUpFor(m);
        bool want = ControlsWanted(); if (want != controlsOn) { controlsOn = want; if (!want) LetGo(); PlaceSpeed(); }
        Fade(controls, ref controlsAlpha, want, 6, dt); Fade(hint, ref hintAlpha, now < hintUntil, 6, dt);
        Fade(altHint, ref altAlpha, m is W or D or F && (GameInput.Captured || showControls) && (now < altUntil || GameSettings.OnScreen == 1), 6, dt); if (now > cardUntil && cardUntil > 0) { cardUntil = 0; Ui.Show(card, false); }
        Set(here, Doorway.Inside ? Doorway.CurrentRoom : Where()); Set(clockText, Ui.Clock(dayNight.hour)); string ask = explorer.Prompt ?? "";
        Ui.Show(promptBox, ask != ""); if (ask != "") Set(promptText, ask); useWalk.EnableInClassList("off", ask == "" && m == W);
        if (m == D && explorer.Car) { var c = explorer.Car; speed.Set(c.SpeedKmh, c.Gear < 0 ? 1 : c.SpeedKmh < 1 && c.Throttle < .05f ? 0 : 3); }
        mini.Set(m == Explorer.Mode.Tour ? cam.transform.position : explorer.transform.position, cam.transform.eulerAngles.y, Facing(), m == W ? .8f : .5f); Tags(); StepRoute(m);
    }
    static void Set(Label l, string s) { if (l.text != s) l.text = s; }

    // signs and boards in the scene, which name tags must leave readable
    readonly List<Bounds> signs = new(); readonly List<Rect> signRects = new(); float[] tagAlpha;
    const int MostTags = 3; const float TagNear = 60, TagFar = 320;
    /// How many name tags are on the screen.
    public int LabelsForTest => shown.Count;

    void FindSigns()
    {
        signs.Clear(); var boards = GameObject.Find("Developer boards");
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            bool sign = boards && r.transform.IsChildOf(boards.transform); for (var t = r.transform; t && !sign; t = t.parent) sign = t.name.StartsWith("Sign") || t.name is "Grounds billboard" or "Grounds letters" or "Direction sign";
            if (sign) signs.Add(r.bounds);
        }
    }

    /// The part of the screen a box covers, in the interface's units. False when it is behind the camera or far away.
    bool OnScreen(Bounds b, Vector3 eye, out Rect r)
    {
        r = default; if ((b.center - eye).sqrMagnitude > 250 * 250) return false;
        float x0 = float.MaxValue, y0 = x0, x1 = float.MinValue, y1 = x1; Vector3 lo = b.min, hi = b.max; float w = root.layout.width, h = root.layout.height;
        for (int i = 0; i < 8; i++)
        {
            var v = cam.WorldToViewportPoint(new Vector3((i & 1) == 0 ? lo.x : hi.x, (i & 2) == 0 ? lo.y : hi.y, (i & 4) == 0 ? lo.z : hi.z)); if (v.z < .1f) continue;
            float x = v.x * w, y = (1 - v.y) * h; x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
        }
        if (x1 < 0 || x0 > w || y1 < 0 || y0 > h || x0 > x1) return false;
        r = new Rect(x0, y0, x1 - x0, y1 - y0); return true;
    }

    /// The three nearest name tags that cover neither each other nor a sign; paler the further away they are.
    void Tags()
    {
        tagAlpha ??= new float[tags.Count]; shown.Clear();
        if (Doorway.Inside) { for (int i = 0; i < tags.Count; i++) { tagAlpha[i] = 0; if (tags[i].style.visibility != Visibility.Hidden) tags[i].style.visibility = Visibility.Hidden; } return; }
        var eye = cam.transform.position; Array.Sort(order, (a, b) => (places[a].LabelPosition - eye).sqrMagnitude.CompareTo((places[b].LabelPosition - eye).sqrMagnitude));
        signRects.Clear(); foreach (var b in signs) if (OnScreen(b, eye, out var q)) signRects.Add(q);
        foreach (int i in order)
        {
            var w = places[i].LabelPosition; var v = cam.WorldToViewportPoint(w); var l = tags[i]; float wide = l.resolvedStyle.width, tall = l.resolvedStyle.height;
            bool on = shown.Count < MostTags && wide > 0 && v.z > 12 && v.z < TagFar && v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1;
            if (on)
            {
                var q = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, w, cam); var r = new Rect(q.x - wide / 2, q.y - tall, wide, tall); var roomy = new Rect(r.x - 6, r.y - 6, r.width + 12, r.height + 12);
                foreach (var s in shown) if (s.Overlaps(roomy)) { on = false; break; }
                if (on) foreach (var s in signRects) if (s.Overlaps(roomy)) { on = false; break; }
                if (on) { shown.Add(r); l.style.translate = new Translate(r.x, r.y); }
            }
            float alpha = on ? Mathf.MoveTowards(tagAlpha[i], 1, Time.unscaledDeltaTime * 5) : 0; tagAlpha[i] = alpha;
            if (on) l.style.opacity = alpha * Mathf.Lerp(1, .8f, Mathf.InverseLerp(TagNear, TagFar, v.z));
            var see = on ? Visibility.Visible : Visibility.Hidden; if (l.style.visibility != see) l.style.visibility = see;
        }
    }
}
