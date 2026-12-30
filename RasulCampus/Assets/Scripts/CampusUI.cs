using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

/// The whole interface, in the manner of a WinUI 3 app: this part holds the frame around the pages, home, pause, settings and dialogs.
/// CampusUIPages has the other pages, CampusUIHud what shows while exploring, CampusUIExtras titles, loading, route and photo mode.
[RequireComponent(typeof(UIDocument)), DefaultExecutionOrder(50)]
public partial class CampusUI : MonoBehaviour
{
    public Explorer explorer;
    public DayNight dayNight;

    enum Page { None, Home, Pause, Places, Map, Controls, Chancellor, Developer, Settings }
    class PageView { public VisualElement box, first; public Action open; }

    Camera cam; Place[] places; bool hasCar; float sceneHour; UILook look; PanelSettings panel;
    VisualElement root, shell, mica, micaTint, pane, paneBack, paneBlur, content, ring, curtain, hud; UIShade shade;
    readonly Dictionary<Page, PageView> pages = new(); Page page; VisualElement last;
    bool? wasWide; float hudAlpha, shellAlpha, curtainAlpha = 1, enter = 1; bool keyboard;
    bool InMenu => explorer.mode == Explorer.Mode.Menu;

    // while paused
    bool paused, wasBlocked; float wasScale = 1;

    void OnEnable()
    {
        cam = explorer.cam.GetComponent<Camera>(); hasCar = FindFirstObjectByType<CarController>();
        places = FindObjectsByType<Place>(FindObjectsSortMode.None); Array.Sort(places, (a, b) => string.CompareOrdinal(a.title, b.title));
        sceneHour = dayNight.hour; if (GameSettings.Hour >= 0) dayNight.hour = GameSettings.Hour;
        Ui.LoadFonts(); DeveloperInfo.Load(); ChancellorInfo.Load(); SetSky(testing ? 0 : GameSettings.Sky);
        look = gameObject.GetComponent<UILook>(); if (!look) look = gameObject.AddComponent<UILook>();
        CampusMap.SetArea(places.SelectMany(p => new[] { p.transform.position, p.viewPoint }).Concat(explorer.tourPoints ?? new Vector3[0]));

        var document = GetComponent<UIDocument>(); panel = document.panelSettings; scaledFor = default; Scale();
        var doc = document.rootVisualElement; doc.Clear(); doc.pickingMode = PickingMode.Ignore; doc.style.flexGrow = 1;
        root = Ui.Box(doc, "campus"); if (Ui.Regular) root.style.unityFontDefinition = FontDefinition.FromSDFFont(Ui.Regular);
        pages.Clear(); holds.Clear(); tags.Clear(); modeButtons.Clear(); navItems.Clear(); hinted.Clear(); page = Page.None; last = null; flyout = dialog = null; hudAlpha = shellAlpha = 0; curtainAlpha = 1; shownMode = null; blurWanted = false;
        wasWide = null; edge = -1; root.RegisterCallback<GeometryChangedEvent>(e =>
        {
            float w = e.newRect.width, h = e.newRect.height; if (!(w > 1)) return;
            root.EnableInClassList("narrow", w < 1180); root.EnableInClassList("mid", w < 1500); root.EnableInClassList("short", h < 780); if (wasWide != w >= 1180) { wasWide = w >= 1180; SetPane(w >= 1180); }
        });
        UICombo.Open = OpenFlyout;

        BuildHud(); BuildShell();
        BuildHome(); BuildPause(); BuildPlaces(); BuildMap(); BuildControls(); BuildChancellor(); BuildDeveloper(); BuildSettings(); BuildPhoto(); BuildLoading();
        curtain = Ui.Box(root, "fill curtain"); BuildIntro(); toast = Ui.Text(Ui.Box(root, "toast-line"), "", "toast"); Ui.Show(toast.parent, false); BuildSetup(); BuildUpdates(); BuildWindowBar(); ring = Ui.Box(root, "ring"); Ui.Show(ring, false); Ui.Show(hud, false); Ui.Show(shell, false);
        // keys do nothing behind the titles and the loading page
        root.RegisterCallback<NavigationSubmitEvent>(e => { if (loadAt >= 0 || introAt >= 0) e.StopImmediatePropagation(); }, TrickleDown.TrickleDown);
        root.RegisterCallback<FocusInEvent>(e => { if (keyboard && Time.unscaledTime > quietUntil) UISound.Tick(); if (keyboard && e.target is VisualElement v) v.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(v); });
        if (InMenu) { if (testing || introDone) Open(Page.Home); else introAt = 0; }
    }

    IEnumerator Start()
    {
        yield return null; yield return null;
        var hide = new List<GameObject> { GameObject.Find("Trees") }; if (explorer.person) hide.Add(explorer.person.gameObject);
        foreach (var c in FindObjectsByType<CarController>(FindObjectsSortMode.None)) hide.Add(c.gameObject);
        try { CampusMap.Take(dayNight, hide); } catch (Exception e) { Debug.LogWarning("Map picture not taken: " + e.Message); }
        mini.SetPicture(); atlas.SetPicture(); if (CampusMap.Picture) placeMap.style.backgroundImage = CampusMap.Picture;
    }

    void OnDisable()
    {
        loadAct = null; LeavePhoto(); EndLoading(); Unpause(); LetGo(); PlayerPrefs.Save(); UICombo.Open = null;
        if (panel) { panel.scaleMode = PanelScaleMode.ScaleWithScreenSize; panel.scale = 1; }
    }
    void OnDestroy() { CampusMap.Clear(); if (blur) Destroy(blur); if (noise) Destroy(noise); }
    void OnApplicationFocus(bool on) { if (!on) LetGo(); }

    // ---------- size of everything ----------

    (int w, int h, int size) scaledFor;
    static readonly string[] sizeNames = { "Automatic", "100%", "125%", "150%", "175%", "200%" };
    /// One unit is one screen pixel up to 1600 x 900 and grows with larger screens, so text never gets smaller than Windows' own.
    void Scale()
    {
        var now = (Screen.width, Screen.height, GameSettings.MenuSize); if (now == scaledFor || !panel || Screen.width < 1) return;
        scaledFor = now; float room = Mathf.Min(Screen.width / 1024f, Screen.height / 640f), auto = Mathf.Max(1, Mathf.Min(Screen.width / 1600f, Screen.height / 900f));
        panel.scaleMode = PanelScaleMode.ConstantPixelSize; panel.scale = Mathf.Max(.5f, Mathf.Min(room, GameSettings.MenuSize == 0 ? auto : .75f + GameSettings.MenuSize * .25f));
    }

    // ---------- automatic checks ----------

    /// For automatic checks: "home", "settings", "pause", "places", "controls", "map", "chancellor", "developer" or "about", "quit", "photo", "title", "loading", "hud", "hud-foot", "hud-drive" or "hud-drone".
    /// Outside the home screen, every page except the "hud" ones stops game time, so wait in real time after it.
    public void OpenForTest(string name)
    {
        StoreUpdates.Preview(StoreUpdates.Stage.Unsupported, false); EndSetup(); EndIntro(); EndLoading(); CloseDialog(); CloseFlyout(); showControls = false; if (name != "photo") LeavePhoto(); if (name == "home") { GoHome(); return; }
        if (name is "hud" or "pause" or "map" or "photo" && InMenu) Play(Explorer.Mode.Walk);
        void Hud(Explorer.Mode m) { Close(); if (explorer.mode != m) Play(m); showControls = true; hinted.Clear(); shownMode = null; }
        switch (name)
        {
            case "hud": Close(); break;
            case "hud-foot": Hud(Explorer.Mode.Walk); break;
            case "hud-drive": Hud(Explorer.Mode.Drive); break;
            case "hud-drone": Hud(Explorer.Mode.Drone); break;
            case "pause": Open(Page.Pause); break;
            case "settings": Open(Page.Settings); break;
            case "places": Open(Page.Places); break;
            case "controls": Open(Page.Controls); break;
            case "map": Open(Page.Map); break;
            case "chancellor": Open(Page.Chancellor); break;
            case "about": case "developer": Open(Page.Developer); break;
            case "setup0": case "setup1": case "setup2": case "setup3": case "setup4": case "setup5": ShowSetup(name[5] - '0'); break;
            case "updatebar": GoHome(); StoreUpdates.Preview(StoreUpdates.Stage.Ready, false); break;
            case "updatemust": GoHome(); StoreUpdates.Preview(StoreUpdates.Stage.Available, true); break;
            case "quit": if (page == Page.None) Open(InMenu ? Page.Home : Page.Pause); AskQuit(); break;
            case "photo": EnterPhoto(); break;
            case "title": GoHome(); Close(); introAt = 0; break;                              // plays once more, about 8 seconds
            case "loading": StartLoading("Campus map", null); break;
            default: Debug.LogWarning("No page called " + name); break;
        }
    }
    bool showControls;
    /// The page in front has a pointer to click with: the world is not using the mouse.
    public bool HasPointerForTest => InMenu || GameInput.blocked;
    public bool PlayingForTest => page == Page.None && !photo && dialog == null && !paused;
    /// The same step as the Esc key.
    public void EscForTest() => Back();
    /// Presses or lets go of an on-screen control the way a finger does: "up", "down", "left", "right" on the pad, or a button's name such as "run", "go", "brake", "steer left".
    public bool PressForTest(string name, bool on)
    {
        var way = name switch { "up" => Vector2.up, "down" => Vector2.down, "left" => Vector2.left, "right" => Vector2.right, _ => Vector2.zero };
        if (way != Vector2.zero) { if (on) movePad.Press(way); else movePad.Release(); return true; }
        if (!named.TryGetValue(name, out var h)) return false;
        if (on) h.Press(); else h.Release(); return true;
    }

    // ---------- moving between pages ----------

    void Open(Page p)
    {
        if (!pages.TryGetValue(p, out var v)) return;
        CloseFlyout(); CloseDialog(); if (!InMenu) Freeze();
        if (page != p && introAt < 0 && Time.unscaledTime > 3) UISound.Page(); quietUntil = Time.unscaledTime + .2f; LetGo(); Blur(); if (page == Page.Settings) PlayerPrefs.Save();
        if (page == Page.None) blurWanted = true;
        page = p; foreach (var s in pages) Ui.Show(s.Value.box, s.Key == p); bool hero = p is Page.Home or Page.Pause; Ui.Show(shade, hero); Ui.Show(mica, !hero); Ui.Show(micaTint, !hero); Ui.Show(paneBack, hero); content.EnableInClassList("layer", !hero);
        foreach (var (b, at, when) in navItems) { Ui.Show(b, when == 0 || when == 1 == InMenu); b.EnableInClassList("on", at == p); }
        Ui.Show(shell, true); last = v.first; enter = 0; v.open?.Invoke();
    }
    void Close()
    {
        CloseFlyout(); CloseDialog(); Unpause(); Blur(); LetGo(); page = Page.None; last = null; PlayerPrefs.Save(); shellAlpha = 0; Ui.Show(shell, false);
    }
    void Freeze() { if (paused) return; paused = true; wasScale = Time.timeScale; wasBlocked = GameInput.blocked; Time.timeScale = 0; GameInput.blocked = true; }
    void Unpause()
    {
        if (!paused) return;
        paused = false; Time.timeScale = wasScale; GameInput.blocked = wasBlocked; AudioListener.pause = false;
    }
    /// Esc: closes what is in front; from any page it goes straight back to playing, or home when nothing is being played.
    void Back()
    {
        if (MustUpdate) return;
        if (flyout != null) { CloseFlyout(); return; }
        if (dialog != null) { CloseDialog(); return; }
        if (SetupOpen) { if (setupAt > 0) ShowSetup(setupAt - 1); return; }
        if (photo) { LeavePhoto(); return; }
        if (page == Page.None) { if (!InMenu) Open(Page.Pause); return; }
        if (InMenu) { if (page != Page.Home) Open(Page.Home); } else Close();
    }
    /// From the home screen a loading page hides the jump; between ways of moving a short fade does.
    void Play(Explorer.Mode m)
    {
        void Go() { Ui.Show(card, false); if (explorer.mode != m) explorer.SetMode(m); Close(); }
        if (InMenu && !testing) StartLoading(m switch { Explorer.Mode.Walk => "On foot", Explorer.Mode.Drive => "Drive", Explorer.Mode.Drone => "Drone", _ => "Tour" }, Go); else { curtainAlpha = 1; Go(); }
    }
    void Visit(Place p)
    {
        void Go() { explorer.GoTo(p); Close(); ShowCard(p); }
        if (testing) { curtainAlpha = 1; Go(); } else StartLoading(p.title, Go);
    }
    void GoHome() { Close(); curtainAlpha = 1; Ui.Show(card, false); explorer.SetMode(Explorer.Mode.Menu); Open(Page.Home); }
    void AskQuit() => Ask("Quit the campus explorer?", "Your settings are saved.", "Quit", Quit);
    void Quit()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
    void Blur() => (root?.panel?.focusController?.focusedElement as VisualElement)?.Blur();
    /// Lets go of every on-screen button and drag, so nothing stays pressed.
    void LetGo()
    {
        foreach (var h in holds) h.Release(); movePad?.Release(); photoPad?.Release();
        photoRise = photoFall = false; padSteer = padWalk = Vector2.zero; GameInput.padMove = Vector2.zero; GameInput.padRun = GameInput.padBrake = GameInput.padUp = GameInput.padDown = false;
        if (dragging >= 0 && lookArea != null && lookArea.HasPointerCapture(dragging)) lookArea.ReleasePointer(dragging);
        dragging = -1; if (look) look.Clear();
    }

    void Update()
    {
        if (root?.panel == null) return;
        Scale(); KeepClearOfCamera(); float dt = Mathf.Min(Time.unscaledDeltaTime, .05f); bool busy = introAt >= 0 || loadAt >= 0;
        if (introAt >= 0) StepIntro(dt); if (loadAt >= 0) StepLoading(dt); if (photo) StepPhoto(dt); StepToast(dt); StepWindowBar(dt); StepSetup(); StepWorld(dt); StepUpdates();
        if (!busy)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Back();
            else if (page == Page.None && !photo && !GameInput.blocked && !InMenu) { if (Input.GetKeyDown(KeyCode.M)) Open(Page.Map); else if (Input.GetKeyDown(KeyCode.P)) EnterPhoto(); }
            else if (page == Page.Map && !InMenu && Input.GetKeyDown(KeyCode.M)) Close();
        }
        // something else moved the visitor to or from the home screen: follow it
        if (introAt >= 0) { if (!InMenu) EndIntro(); }
        else if (InMenu) { if (paused || page == Page.None) { Unpause(); Open(Page.Home); } }
        else if (page != Page.None && !paused) Close();
        AudioListener.pause = paused && page != Page.Settings;   // the volume slider can be heard while it is set

        if (blurWanted && Time.frameCount > 3) { blurWanted = false; TakeBlur(); }
        if (page != Page.None)
        {
            Fade(shell, ref shellAlpha, true, 6, dt);
            if (enter < 1) { enter = Mathf.Min(1, enter + dt / .25f); float t = Ui.Ease(enter); content.style.opacity = t; content.style.translate = new Translate(0, 28 * (1 - t)); }
        }
        Fade(hud, ref hudAlpha, page == Page.None && !photo && introAt < 0 && !InMenu, 6, dt); Fade(curtain, ref curtainAlpha, false, 2, dt);
        KeepFocus(); Fps(); if (displayAt > 0 && Time.unscaledTime > displayAt) { displayAt = 0; Screen.SetResolution(wantW, wantH, wantFull ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed); }
    }
    static void Fade(VisualElement e, ref float a, bool on, float speed, float dt)
    { float b = Mathf.MoveTowards(a, on ? 1 : 0, speed * dt); if (b == a && e.style.display == (a > 0 ? DisplayStyle.Flex : DisplayStyle.None)) return; a = b; e.style.opacity = a; Ui.Show(e, a > 0); }

    /// The front layer always has one selected item, so the arrow keys and Enter work at once. Its outline shows only while the keyboard is used.
    void KeepFocus()
    {
        if (Input.GetMouseButtonDown(0) || Input.touchCount > 0) keyboard = false;
        else if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow)) keyboard = true;
        var front = MustUpdate ? updatePage : flyout ?? dialog ?? (SetupOpen ? setup : null) ?? (page == Page.None ? null : shell); if (front == null || loadAt >= 0) { Ui.Show(ring, false); return; }
        var f = root.panel.focusController.focusedElement as VisualElement;
        if (f != null && front.Contains(f)) last = f; else { f = last != null && last.panel != null && front.Contains(last) ? last : front == shell ? pages[page].first : front.Q<Button>(); f?.Focus(); }
        bool see = keyboard && f != null; Ui.Show(ring, see); if (!see) return;
        var r = root.WorldToLocal(f.worldBound); r = new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6); if (r == ringAt || float.IsNaN(r.width)) return;
        ringAt = r; ring.style.left = r.x; ring.style.top = r.y; ring.style.width = r.width; ring.style.height = r.height;
    }
    Rect ringAt;

    // ---------- blurred copy of the scene ----------

    RenderTexture blur; Texture2D noise; bool blurWanted;
    /// Taken once when a menu opens. Low quality uses a plain colour instead.
    void TakeBlur()
    {
        bool plain = GameSettings.Quality == 0; root.EnableInClassList("plain", plain); if (plain) return;
        static RenderTexture Temp(int w, int h, int depth) { var t = RenderTexture.GetTemporary(w, h, depth, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); t.filterMode = FilterMode.Bilinear; t.wrapMode = TextureWrapMode.Clamp; return t; }
        var active = RenderTexture.active; var from = Temp(512, 288, 24);
        try
        {
            if (!blur) { blur = new RenderTexture(256, 144, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Menu background", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; mica.style.backgroundImage = paneBlur.style.backgroundImage = Background.FromRenderTexture(blur); }
            var was = cam.targetTexture; cam.targetTexture = from; cam.Render(); cam.targetTexture = was;
            foreach (var (w, h) in new[] { (256, 144), (128, 72), (64, 36), (32, 18), (64, 36), (128, 72) }) { var to = Temp(w, h, 0); Graphics.Blit(from, to); RenderTexture.ReleaseTemporary(from); from = to; }
            Graphics.Blit(from, blur);
        }
        catch (Exception e) { Debug.LogWarning("Menu background not taken: " + e.Message); root.AddToClassList("plain"); }
        finally { RenderTexture.active = active; RenderTexture.ReleaseTemporary(from); }
    }
    void Grain(VisualElement e)
    {
        if (!noise)
        {
            const int N = 128; noise = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave }; var r = new System.Random(3); var px = new Color32[N * N];
            for (int i = 0; i < px.Length; i++) { byte v = (byte)(r.Next(2) * 255); px[i] = new Color32(v, v, v, (byte)r.Next(6)); }
            noise.SetPixels32(px); noise.Apply(false, true);
        }
        var g = Ui.Box(e, "fill"); g.style.backgroundImage = noise; g.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat); g.style.backgroundSize = new BackgroundSize(128, 128);
    }

    // ---------- navigation pane ----------

    readonly List<(Button b, Page at, int when)> navItems = new();      // when: 0 always, 1 on the home screen, 2 while playing

    void BuildShell()
    {
        shell = Ui.Box(root, "fill shell", true); shade = Ui.Put(shell, new UIShade(), "fill"); mica = Ui.Box(shell, "fill mica"); micaTint = Ui.Box(shell, "fill mica-tint"); Grain(micaTint);
        content = Ui.Box(shell, "content"); pane = Ui.Box(shell, "pane", true); paneBack = Ui.Box(pane, "fill pane-back"); paneBlur = Ui.Box(paneBack, "pane-blur"); Grain(Ui.Box(paneBack, "fill pane-tint"));
        shell.RegisterCallback<GeometryChangedEvent>(e => { paneBlur.style.width = e.newRect.width; paneBlur.style.height = e.newRect.height; });

        var top = Ui.Box(pane, "pane-top"); Ui.Btn(top, "", "burger", () => SetPane(shell.ClassListContains("compact")), true, "menu"); Ui.Text(top, "Campus explorer", "nav-text");
        var list = Scroll(pane); list.AddToClassList("pane-list");
        Nav(list, "play", "Resume", Page.None, 2, Close); Nav(list, "home", "Home", Page.Home, 1); Nav(list, "home", "Overview", Page.Pause, 2); Nav(list, "pin", "Places", Page.Places); Nav(list, "map", "Map", Page.Map); Nav(list, "keys", "Controls", Page.Controls);
        if (ChancellorInfo.Ready) Nav(list, "message", "Vice Chancellor's message", Page.Chancellor); Nav(list, "info", "About", Page.Developer);
        Nav(pane, "gear", "Settings", Page.Settings); Nav(pane, "exit", "Exit to home", Page.None, 2, GoHome); Nav(pane, "quit", "Quit", Page.None, 0, AskQuit);
        if (!DeveloperInfo.Ready) return;
        Ui.Box(pane, "divider"); var who = Ui.Btn(pane, "", "ni person", () => Open(Page.Developer)); who.Add(new UIPhoto(DeveloperInfo.Photo, 36, 36, DeveloperInfo.HeadAndShoulders, 18)); var w = Ui.Box(who, "nav-text"); Ui.Text(w, DeveloperInfo.Name); Ui.Text(w, "Developer", "cap t2");
    }
    Button Nav(VisualElement parent, string icon, string text, Page to, int when = 0, Action act = null)
    { var b = Ui.Btn(parent, "", "ni", act ?? (() => { if (page != to) Open(to); })); Ui.Box(b, "ni-bar"); b.Add(new UIIcon(icon)); Ui.Text(b, text, "nav-text"); b.tooltip = text; navItems.Add((b, act == null ? to : (Page)(-1), when)); return b; }
    void SetPane(bool wide) { shell?.EnableInClassList("compact", !wide); edge = -1; }

    float edge = -1;
    /// On phones the menu panel and the welcome setup start to the right of the front camera; the panel's background still reaches the edge.
    void KeepClearOfCamera()
    {
        if (!Application.isMobilePlatform || shell == null || setupBox == null) return;
        float e = Mathf.Max(24, Screen.safeArea.x / Mathf.Max(.1f, panel.scale) + 8); if (Mathf.Approximately(e, edge)) return;
        edge = e; float wide = e + (shell.ClassListContains("compact") ? 48 : 320);
        pane.style.paddingLeft = e; pane.style.width = wide; content.style.left = wide; setupBox.style.left = e + 20;
    }

    PageView AddPage(Page p, string title, string classes = "page")
    { var b = Ui.Box(content, classes); Ui.Show(b, false); if (title != null) Ui.Text(b, title, "tt strong"); return pages[p] = new PageView { box = b }; }
    static ScrollView Scroll(VisualElement parent)
    {
        var s = Ui.Put(parent, new ScrollView(ScrollViewMode.Vertical), "body", true); s.focusable = false; s.horizontalScrollerVisibility = ScrollerVisibility.Hidden; s.mouseWheelScrollSize = 300;
        s.verticalScroller.Query<VisualElement>().ForEach(e => e.focusable = false); return s;
    }
    /// Lets the up and down keys scroll a page that has nothing to choose.
    static void ScrollByKeys(ScrollView s)
    {
        s.focusable = true;
        s.RegisterCallback<NavigationMoveEvent>(e =>
        {
            int d = e.direction == NavigationMoveEvent.Direction.Up ? -1 : e.direction == NavigationMoveEvent.Direction.Down ? 1 : 0; if (d == 0 || e.target != s) return;
            s.scrollOffset += new Vector2(0, d * 80); e.StopPropagation(); s.focusController?.IgnoreEvent(e);
        });
    }

    // ---------- home and pause ----------

    static Texture2D Picture(string name) => Resources.Load<Texture2D>("Menu/" + name);
    static readonly (Explorer.Mode mode, string icon, string name, string note, string picture)[] ways =
    {
        (Explorer.Mode.Walk, "walk", "On foot", "Walk the grounds and go inside", "Main gate"), (Explorer.Mode.Drive, "car", "Drive", "Take a car along the campus roads", "Car"),
        (Explorer.Mode.Drone, "drone", "Drone", "See the whole campus from above", "Overview"), (Explorer.Mode.Tour, "tour", "Tour", "Watch a trip of the main sights", "Avenue")
    };
    Button ModeCards(VisualElement parent)
    {
        Button first = null; var row = Ui.Box(parent, "modes");
        foreach (var (m, icon, name, note, picture) in ways)
        {
            var b = Ui.Btn(row, "", "mode", () => Play(m)); if (m == ways[^1].mode) b.AddToClassList("final"); var p = Ui.Box(b, "mode-pic"); var t = Picture(picture); if (t) p.style.backgroundImage = t;
            var w = Ui.Box(b, "mode-words"); w.Add(new UIIcon(icon, 20)); var c = Ui.Box(w, "mode-text"); Ui.Text(c, name, "strong"); Ui.Text(c, note, "cap t2 wrap"); if (m == Explorer.Mode.Drive) b.SetEnabled(hasCar); first ??= b;
        }
        return first;
    }
    void BuildHome()
    {
        var v = AddPage(Page.Home, null, "hero"); Ui.Text(v.box, "University of Rasul", "tl strong"); Ui.Text(v.box, "Choose how to explore the campus", "t2 hero-note"); v.first = ModeCards(v.box);
    }
    void BuildPause()
    {
        var v = AddPage(Page.Pause, null, "hero"); Ui.Text(v.box, "Paused", "tl strong"); var where = Ui.Text(v.box, "", "t2 hero-note");
        var row = Ui.Box(v.box, "row hero-buttons"); v.first = Ui.Btn(row, "Resume", "btn acc", Close); Ui.Btn(row, "Photo mode", "btn", EnterPhoto, true, "camera"); ModeCards(v.box);
        v.open = () => where.text = $"{(Doorway.Inside ? Doorway.CurrentRoom : Where())}, {Ui.Clock(dayNight.hour)}";
    }

    // ---------- settings ----------

    static readonly string[] levels = { "Low", "Medium", "High" }, showNames = { "Automatic", "Always", "Never" }, buttonSizes = { "Small", "Medium", "Large" };
    static readonly (string name, float hour)[] times = { ("Morning", 8), ("Midday", 12), ("Evening", 17.5f), ("Night", 20) };
    ScrollView settingsBody; int wantW, wantH; bool wantFull, openDisplay, openTouch = true, openTime; float displayAt;

    void BuildSettings() { var v = AddPage(Page.Settings, "Settings"); settingsBody = Scroll(v.box); v.open = () => { settingsBody.scrollOffset = Vector2.zero; FillSettings(); }; }
    void SetDisplay(int w, int h, bool full) { winTries = 0; wantW = w; wantH = h; wantFull = full; displayAt = Time.unscaledTime + .5f; }
    static (int, int) WindowSize() { var s = Monitor; return s.width > 1600 && s.height > 900 ? (1600, 900) : (1280, 720); }

    void FillSettings()
    {
        var b = settingsBody; b.Clear(); if (displayAt <= 0) { wantW = Screen.width; wantH = Screen.height; wantFull = Screen.fullScreen; }
        void Head(string s) => Ui.Text(b, s, "gh strong"); void Use() => GameSettings.Apply();
        VisualElement Card(string icon, string name, string note = null) { var c = new UICard(icon, name, note); b.Add(c); return c.side; }
        UIExpander More(string icon, string name, string note, bool open, Action<bool> remember) { var x = new UIExpander(icon, name, note, open, remember); b.Add(x); return x; }
        VisualElement Kid(UIExpander x, string name, string note = null) { var c = new UICard(null, name, note); x.kids.Add(c); return c.side; }

        Head("Graphics");
        var quality = new UICombo(Card("screen", "Quality", "Lower settings run faster on older computers"), () => levels, () => GameSettings.Quality, i => { GameSettings.Quality = i; Use(); TakeBlur(); }); pages[Page.Settings].first = quality;
        var display = More("expand", "Display", "", openDisplay, on => openDisplay = on); UICombo size = null; void Said() { display.head.Note = $"{wantW} x {wantH}, {(wantFull ? "full screen" : "in a window")}"; size?.Refresh(); }
        new UIToggle(Kid(display, "Full screen"), () => wantFull, on => { var s = Monitor; var (w, h) = WindowSize(); if (on) SetDisplay(s.width, s.height, true); else SetDisplay(w, h, false); Said(); });
        (int w, int h)[] All() => Screen.resolutions.Select(r => (r.width, r.height)).Concat(new[] { (1280, 720), (1600, 900) }).Where(r => r.Item1 >= 1280 && r.Item2 >= 720).Distinct().OrderBy(r => r.Item1).ThenBy(r => r.Item2).ToArray();
        size = new UICombo(Kid(display, "Resolution"), () => All().Select(r => $"{r.w} x {r.h}").ToArray(), () => Array.IndexOf(All(), (wantW, wantH)), i => { var r = All()[i]; SetDisplay(r.w, r.h, wantFull); Said(); }, () => $"{wantW} x {wantH}"); Said();
        new UIToggle(Card("swap", "V-sync", "Prevents tearing in the picture"), () => GameSettings.VSync, on => { GameSettings.VSync = on; Use(); });
        new UISlider(Card("wide", "Field of view", "How wide the camera sees"), 45, 90, 1, () => GameSettings.FieldOfView, v => { GameSettings.FieldOfView = v; Use(); }, v => v.ToString("0") + "\u00B0");
        new UICombo(Card("text", "Text and button size"), () => sizeNames, () => GameSettings.MenuSize, i => { GameSettings.MenuSize = i; Use(); });
        new UIToggle(Card("speed", "Show frame rate"), () => GameSettings.ShowFps, on => { GameSettings.ShowFps = on; Use(); });

        Head("Controls");
        var touch = More("touch", "On-screen controls", "Automatic shows them for touch, while you hold Alt, or when Mouse look is off", openTouch, on => openTouch = on);
        new UICombo(touch.head.side, () => showNames, () => GameSettings.OnScreen, i => { GameSettings.OnScreen = i; Use(); });
        new UICombo(Kid(touch, "Size"), () => buttonSizes, () => GameSettings.ControlSize, i => { GameSettings.ControlSize = i; Use(); shownMode = null; });
        new UIToggle(Card("mouse", "Mouse look", "Move the mouse to look around. Hold Alt to show the pointer"), () => GameSettings.MouseLook, on => { GameSettings.MouseLook = on; Use(); });
        new UISlider(Card("view", "Look sensitivity"), .2f, 3, .1f, () => GameSettings.LookSensitivity, v => { GameSettings.LookSensitivity = v; Use(); }, v => v.ToString("0.0"));
        new UIToggle(Card("undo", "Invert look", "Moving up looks down"), () => GameSettings.InvertY, on => { GameSettings.InvertY = on; Use(); });

        Head("Sound");
        new UISlider(Card("volume", "Volume"), 0, 1, .05f, () => GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; Use(); }, v => Mathf.RoundToInt(v * 100).ToString());
        new UIToggle(Card("sounds", "Menu sounds"), () => GameSettings.MenuSounds, on => { GameSettings.MenuSounds = on; Use(); });

        Head("Time and weather");
        void Hour(float h) { dayNight.hour = h; GameSettings.Hour = h; GameSettings.TimeMode = 0; Use(); } UISlider clock = null;
        var time = More("clock", "Time of day", "Moving passes a whole day in about 40 minutes of play", openTime, on => openTime = on); var part = new UICombo(time.head.side, () => timeNames, TimeChoice, i => { ChooseTime(i); Use(); clock?.Refresh(); }, () => TimeChoice() < 0 ? Ui.Clock(dayNight.hour) : timeNames[TimeChoice()]);
        clock = new UISlider(Kid(time, "Clock"), 0, 23.75f, .25f, () => dayNight.hour, v => { Hour(v); part.Refresh(); }, Ui.Clock);
        if (UIWeather.Available) new UICombo(Card("weather", "Weather", "Automatic changes with how you explore"), () => skyNames, () => GameSettings.Sky, i => { SetSky(i); Use(); });

        if (!Application.isMobilePlatform) { Head("Updates"); FillUpdates(b); }   // Google Play updates the phone app by itself

        Head("Setup and reset");
        Ui.Btn(Card("home", "Welcome setup", "Goes to the home page and asks the first questions again"), "Open", "btn", () => ShowSetup(0));
        Ui.Btn(Card("reset", "Reset settings", "Puts every setting on this page back as it was at first"), "Reset", "btn", () => Ask("Reset all settings?", "Every setting goes back as it was at first.", "Reset", () =>
        { GameSettings.Reset(); dayNight.hour = sceneHour; SetSky(GameSettings.Sky); var (w, h) = WindowSize(); SetDisplay(w, h, false); shownMode = null; TakeBlur(); last = null; FillSettings(); }));
        Ui.Box(b, "page-foot");
    }

    // ---------- open lists and dialogs ----------

    VisualElement flyout, dialog, dialogReturn, flyoutReturn;

    void OpenFlyout(VisualElement at, string[] options, int chosen, Action<int> pick)
    {
        CloseFlyout(); flyoutReturn = at; var layer = flyout = Ui.Box(root, "fill", true); ring.BringToFront(); layer.RegisterCallback<PointerDownEvent>(e => { if (e.target == layer) CloseFlyout(); });
        var r = root.WorldToLocal(at.worldBound); float tall = Mathf.Min(options.Length * 40 + 6, 326), all = root.layout.height, y = r.yMax + 4; if (y + tall > all - 8) y = Mathf.Max(8, r.y - 4 - tall);
        var box = Ui.Box(layer, "fly", true); box.style.left = r.x; box.style.top = y; box.style.width = Mathf.Max(r.width, 120); box.style.height = tall; var list = Scroll(box); Button on = null;
        for (int i = 0; i < options.Length; i++) { int k = i; var b = Ui.Btn(list, "", i == chosen ? "ni on" : "ni", () => { CloseFlyout(); pick(k); }); Ui.Box(b, "ni-bar"); Ui.Text(b, options[i], "fly-text"); if (i == chosen) on = b; }
        last = on ?? list.Q<Button>(); var show = last; if (show != null) list.schedule.Execute(() => list.ScrollTo(show));
    }
    void CloseFlyout() { if (flyout == null) return; flyout.RemoveFromHierarchy(); flyout = null; last = flyoutReturn; }

    void Ask(string title, string text, string yes, Action act)
    {
        CloseFlyout(); CloseDialog(); dialogReturn = last; dialog = Ui.Box(root, "fill smoke", true); ring.BringToFront(); var box = Ui.Box(dialog, "dialog", true); var words = Ui.Box(box, "dialog-words"); Ui.Text(words, title, "sub strong wrap"); Ui.Text(words, text, "wrap dialog-text");
        var row = Ui.Box(box, "dialog-buttons"); last = Ui.Btn(row, yes, "btn acc", () => { CloseDialog(); act(); }); Ui.Btn(row, "Cancel", "btn final", CloseDialog);
        box.schedule.Execute(() => box.AddToClassList("shown"));      // grows and fades in
    }
    void CloseDialog() { if (dialog == null) return; dialog.RemoveFromHierarchy(); dialog = null; last = dialogReturn; }
}
