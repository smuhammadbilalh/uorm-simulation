using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

/// Places, map, controls, the Vice Chancellor's message and the page about the app.
public partial class CampusUI
{
    // ---------- places ----------

    readonly List<(Place place, Button row, VisualElement pin)> rows = new(); Place chosen; TextField search; Label none, placeName, placeInfo, placeFar; VisualElement placePicture, placeMap, placeMe; Button placeGo;

    void BuildPlaces()
    {
        var v = AddPage(Page.Places, "Places"); rows.Clear(); chosen = null; var split = Ui.Box(v.box, "split"); var left = Ui.Box(split, "places-list");
        var bar = Ui.Box(left, "search"); search = new TextField { maxLength = 40, pickingMode = PickingMode.Position }; bar.Add(search); var ghost = Ui.Text(bar, "Search places", "search-ghost t2"); var glass = new UIIcon("search", 12); glass.AddToClassList("search-icon"); bar.Add(glass);
        var list = Scroll(left); none = Ui.Text(list, "No places found", "t2 none"); Ui.Show(none, false);
        search.RegisterValueChangedCallback(e => { Ui.Show(ghost, e.newValue == ""); Filter(e.newValue); });

        var panel = Scroll(split); panel.AddToClassList("detail"); placePicture = Ui.Box(panel, "detail-pic"); var under = Ui.Box(panel, "detail-row"); var words = Ui.Box(under, "detail-words");
        placeName = Ui.Text(words, "", "sub strong wrap"); placeInfo = Ui.Text(words, "", "t2 wrap detail-info"); placeFar = Ui.Text(words, "", "t2 detail-far"); var buttons = Ui.Box(words, "row detail-buttons");
        placeGo = Ui.Btn(buttons, "Go there", "btn acc", () => Visit(chosen)); Ui.Btn(buttons, "Show route", "btn", () => { SetGoal(chosen.viewPoint, chosen); Open(Page.Map); }, true, "route"); placeMap = Ui.Box(under, "detail-map");
        foreach (var place in places)
        {
            var it = place; var r = Ui.Btn(list, "", "ni", () => { if (chosen == it) placeGo.Focus(); Choose(it); }); Ui.Box(r, "ni-bar"); r.Add(new UIIcon("pin")); Ui.Text(r, it.title, "fly-text");
            r.RegisterCallback<FocusEvent>(_ => { if (keyboard) Choose(it); }); var pin = UIPin.Put(placeMap, false); var at = CampusMap.At(it.transform.position); pin.style.left = Length.Percent(at.x * 100); pin.style.top = Length.Percent(at.y * 100);
            pin.pickingMode = PickingMode.Position; pin.RegisterCallback<ClickEvent>(_ => { UISound.Press(); Choose(it); }); rows.Add((it, r, pin));
        }
        placeMe = new UIIcon("arrow", 22); placeMe.style.position = Position.Absolute; placeMe.style.marginLeft = placeMe.style.marginTop = -11; placeMap.Add(placeMe);
        v.first = rows.Count > 0 ? rows[0].row : placeGo; v.open = () => { search.value = ""; if (!chosen && places.Length > 0) Choose(places[0]); RefreshPlaces(); v.first = rows.FirstOrDefault(r => r.place == chosen).row ?? v.first; last = v.first; };
    }
    void Filter(string s)
    {
        int n = 0; foreach (var (p, row, _) in rows) { bool on = p.title.IndexOf(s.Trim(), StringComparison.OrdinalIgnoreCase) >= 0; Ui.Show(row, on); if (on) n++; }
        Ui.Show(none, n == 0); if (n > 0 && s.Trim() != "") Choose(rows.First(r => r.row.style.display == DisplayStyle.Flex).place);
    }
    void Choose(Place p)
    {
        if (chosen == p) return;
        chosen = p; placeName.text = p.title; placeInfo.text = p.info; var t = Picture(p.title); placePicture.style.backgroundImage = t; Ui.Show(placePicture, t);
        foreach (var (q, row, pin) in rows) { row.EnableInClassList("on", q == p); UIPin.On(pin, q == p); if (q == p) pin.BringToFront(); } RefreshPlaces();
    }
    void RefreshPlaces()
    {
        Ui.Show(placeMe, !InMenu); Ui.Show(placeFar, !InMenu); if (InMenu || !chosen) return;
        var me = Me; placeFar.text = Distance(new Vector2(chosen.viewPoint.x - me.x, chosen.viewPoint.z - me.z).magnitude) + " away"; var at = CampusMap.At(me); placeMe.style.left = Length.Percent(at.x * 100); placeMe.style.top = Length.Percent(at.y * 100); placeMe.style.rotate = new Rotate(Facing());
    }

    // ---------- map ----------

    void BuildMap()
    {
        var v = AddPage(Page.Map, "Map"); mapRows.Clear(); var split = Ui.Box(v.box, "split"); var room = Ui.Box(split, "map-room"); atlas = Ui.Put(room, new UIBigMap(places, SetGoal), "", true);
        room.RegisterCallback<GeometryChangedEvent>(e => atlas.Resize(Mathf.Floor(Mathf.Min(e.newRect.width, e.newRect.height))));
        var zoom = Ui.Box(atlas, "map-zoom", true); Ui.Btn(zoom, "", "tool", () => atlas.Zoom(1.4f), true, "plus"); Ui.Btn(zoom, "", "tool", () => atlas.Zoom(1 / 1.4f), true, "minus");
        zoom.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());

        var side = Ui.Box(split, "map-side"); var goal = Ui.Box(side, "panel map-goal"); mapGoal = Ui.Text(goal, "", "strong wrap"); mapFar = Ui.Text(goal, "", "cap t2 wrap"); var buttons = Ui.Box(goal, "row map-buttons");
        mapGo = Ui.Btn(buttons, "Start", "btn acc", () => { if (InMenu) Play(Explorer.Mode.Walk); else Close(); }); mapClear = Ui.Btn(buttons, "Clear route", "btn", ClearGoal);
        Ui.Text(side, "Places", "gh strong"); var list = Scroll(side);
        foreach (var place in places)
        {
            var it = place; var r = Ui.Btn(list, "", "ni", () => SetGoal(it.viewPoint, it)); Ui.Box(r, "ni-bar"); r.Add(new UIIcon("pin")); Ui.Text(r, it.title, "fly-text grow"); mapRows.Add((it, r, Ui.Text(r, "", "cap t2 far"))); v.first ??= r;
        }
        v.first ??= mapGo; v.open = RefreshMap;
    }

    // ---------- controls ----------

    static readonly (string head, string[] lines)[] keyTable =
    {
        ("On foot", new[] { "Walk", "W A S D", "Look around", "Mouse", "Run", "Shift", "Jump", "Space", "Get in a car", "F", "First or third person", "V" }),
        ("Drive", new[] { "Go and reverse", "W S", "Steer", "A D", "Look around", "Mouse", "Handbrake", "Space", "Horn", "H", "Change view", "V", "Get out", "F" }),
        ("Drone", new[] { "Fly", "W A S D", "Look around", "Mouse", "Up", "E", "Down", "Q", "Faster", "Shift" }),
        ("Everywhere", new[] { "Show the pointer", "Alt", "Pause or go back", "Esc", "Map and route", "M", "Photo mode", "P", "Full screen on or off", "F11", "Minimise or close: pointer to the top edge", "Alt" }),
    };
    void BuildControls()
    {
        var v = AddPage(Page.Controls, "Controls"); var body = Scroll(v.box); ScrollByKeys(body); v.first = body; v.open = () => body.scrollOffset = Vector2.zero;
        foreach (var (head, lines) in keyTable)
        {
            Ui.Text(body, head, "gh strong"); var block = Ui.Box(body, "panel key-panel");
            for (int i = 0; i < lines.Length; i += 2) { var l = Ui.Box(block, i == 0 ? "key-line" : "key-line ruled"); Ui.Text(l, lines[i], "grow"); if (lines[i + 1] == "Alt") Ui.Text(l, "Hold", "t2 key-note"); Ui.Keys(l, lines[i + 1]); }
        }
        Ui.Text(body, "The arrow keys work the same as W A S D. The on-screen controls can be held with a finger, or with the mouse while you hold Alt.", "t2 wrap foot-note"); Ui.Box(body, "page-foot");
    }

    // ---------- the Vice Chancellor's message ----------

    /// Picture, name, title and message exactly as supplied.
    void BuildChancellor()
    {
        if (!ChancellorInfo.Ready) return;
        var v = AddPage(Page.Chancellor, "Message of the Vice Chancellor"); var body = Scroll(v.box); ScrollByKeys(body); v.first = body; v.open = () => body.scrollOffset = Vector2.zero; var row = Ui.Box(body, "panel person-panel");
        var pic = ChancellorInfo.Photo; float k = Mathf.Min(360f / pic.width, 460f / pic.height); row.Add(new UIPhoto(pic, pic.width * k, pic.height * k, new Rect(0, 0, 1, 1), 8));
        var w = Ui.Box(row, "person-words"); Ui.Text(w, ChancellorInfo.Name, "sub strong wrap"); if (ChancellorInfo.Title != "") Ui.Text(w, ChancellorInfo.Title, "t2 wrap"); Ui.Text(w, ChancellorInfo.Message, "large wrap message"); Ui.Box(body, "page-foot");
    }

    // ---------- about ----------

    void BuildDeveloper()
    {
        var v = AddPage(Page.Developer, "About"); var body = Scroll(v.box); ScrollByKeys(body); v.first = body; CrestPicture(body, 150); Ui.Text(body, "Campus explorer", "gh strong");
        body.Add(new UICard("info", "University of Rasul in 3D", "Walk, drive and fly through the campus")); var version = new UICard("screen", "Version", null); Ui.Text(version.side, Application.version, "t2"); body.Add(version);
        if (DeveloperInfo.Ready)
        {
            Ui.Text(body, "Developed by", "gh strong"); var row = Ui.Box(body, "panel person-panel"); row.Add(new UIPhoto(DeveloperInfo.Photo, 260, 340, DeveloperInfo.WaistUp, 8)); var w = Ui.Box(row, "person-words");
            Ui.Text(w, DeveloperInfo.Name, "tt strong wrap"); Ui.Text(w, "Created this 3D campus explorer.", "t2 wrap"); string link = DeveloperInfo.Link;
            if (link != "") { v.first = Ui.Btn(w, DeveloperInfo.Contact, "btn about-link", () => Application.OpenURL(link), true, "link"); Ui.Text(w, "Opens in your web browser", "cap t2"); } else if (DeveloperInfo.Contact != "") Ui.Text(w, DeveloperInfo.Contact, "t2 wrap");
        }
        Ui.Box(body, "page-foot");
    }
}
