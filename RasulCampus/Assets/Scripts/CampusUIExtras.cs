using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

/// Opening titles, loading page, route, short messages and photo mode.
public partial class CampusUI
{
    static readonly bool testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-selftest") >= 0;   // automatic checks skip titles and loading pages
    static bool introDone; float quietUntil;

    // ---------- opening titles ----------

    VisualElement intro; float introAt = -1, introEnd; readonly List<(VisualElement e, float from, float to)> cues = new();

    /// The university crest, or null when the file is missing.
    static VisualElement CrestPicture(VisualElement parent, float size)
    {
        var t = Resources.Load<Texture2D>("Crest/crest"); if (!t) return null;
        var e = Ui.Box(parent, "crest"); e.style.width = e.style.height = size; e.style.backgroundImage = t; return e;
    }

    void BuildIntro()
    {
        cues.Clear(); introAt = -1; intro = Ui.Box(root, "fill intro"); Ui.Show(intro, false);
        var a = Ui.Box(intro, "fill middle"); var crest = CrestPicture(a, 190); if (crest != null) Cue(crest, .3f, 3.7f); var title = Ui.Text(a, "University of Rasul", "tl strong"); var sub = Ui.Text(a, "Campus explorer", "sub t2"); Cue(title, .6f, 3.7f); Cue(sub, .9f, 3.7f); introEnd = 4.1f;
        if (DeveloperInfo.Ready)
        {
            var b = Ui.Box(intro, "fill middle"); var photo = new UIPhoto(DeveloperInfo.Photo, 160, 160, DeveloperInfo.HeadAndShoulders, 80); b.Add(photo); var by = Ui.Text(b, "Developed by", "t2 intro-by"); var name = Ui.Text(b, DeveloperInfo.Name, "tt strong");
            Cue(photo, 4.2f, 7.6f); Cue(by, 4.4f, 7.6f); Cue(name, 4.5f, 7.6f); introEnd = 8;
            if (DeveloperInfo.Contact != "") Cue(Ui.Text(b, DeveloperInfo.Contact, "intro-link"), 4.7f, 7.6f);
        }
        Ui.Text(intro, "Press any key to skip", "cap t2 intro-skip");
    }
    void Cue(VisualElement e, float from, float to) { e.style.opacity = 0; cues.Add((e, from, to)); }

    void StepIntro(float dt)
    {
        introAt += dt; Ui.Show(intro, true); intro.style.opacity = 1 - Mathf.InverseLerp(introEnd - .4f, introEnd, introAt);
        foreach (var (e, from, to) in cues)
        {
            float a = Ui.Ease(Mathf.InverseLerp(from, from + .5f, introAt)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(to - .3f, to, introAt)));
            e.style.opacity = a; e.style.translate = new Translate(0, introAt < from + .5f ? 16 * (1 - a) : 0);
        }
        if (introAt > .3f && introAt < introEnd - .4f && Input.anyKeyDown) introAt = introEnd - .4f;
        if (introAt >= introEnd) EndIntro();
    }
    void EndIntro() { if (introAt < 0) return; introAt = -1; introDone = true; Ui.Show(intro, false); }

    // ---------- loading page ----------

    const float LoadTime = 2.3f, LoadSwitch = .4f;
    VisualElement loading, loadPicture, loadBar; Label loadTitle, loadFactName, loadFact; float loadAt = -1; Action loadAct; bool loadBlocks; int fact = -1;

    void BuildLoading()
    {
        loading = Ui.Box(root, "fill loading", true); Ui.Show(loading, false); loadPicture = Ui.Box(loading, "fill load-picture"); loading.Add(Ui.Put(null, new UIShade(), "fill"));
        var c = Ui.Box(loading, "load-column"); loadTitle = Ui.Text(c, "", "tl strong"); loadFactName = Ui.Text(c, "", "strong load-name"); loadFact = Ui.Text(c, "", "t2 wrap");
        loadBar = Ui.Box(Ui.Box(c, "load-track"), "load-bar"); loadAt = -1;
    }
    /// Covers the screen, does the work behind it, then shows the world once shadows and reflections have settled.
    void StartLoading(string title, Action act)
    {
        if (loadAt >= 0) return;
        CloseFlyout(); CloseDialog(); loadAt = 0; loadAct = act; loadTitle.text = title; loading.style.opacity = 0; Ui.Show(loading, true);
        // facts are the descriptions of the places, which come only from the footage
        if (places.Length == 0) return;
        fact = Array.FindIndex(places, p => p.title == title); if (fact < 0) fact = UnityEngine.Random.Range(0, places.Length);
        loadFactName.text = places[fact].title == title ? "" : places[fact].title; loadFact.text = places[fact].info; loadPicture.style.backgroundImage = Picture(places[fact].title);
    }
    void StepLoading(float dt)
    {
        loadAt += dt; loading.style.opacity = Mathf.Min(Mathf.Clamp01(loadAt / .25f), Mathf.Clamp01((LoadTime - loadAt) / .35f));
        loadBar.style.width = Length.Percent(Mathf.SmoothStep(0, 1, loadAt / (LoadTime - .4f)) * 100);
        if (loadAct != null && loadAt > LoadSwitch)
        {
            var act = loadAct; loadAct = null; act();
            if (!GameInput.blocked) { GameInput.blocked = true; loadBlocks = true; }     // nobody walks off behind the page
        }
        if (loadAt >= LoadTime) EndLoading();
    }
    void EndLoading()
    {
        if (loadAt < 0) return;
        loadAt = -1; var act = loadAct; loadAct = null; act?.Invoke(); if (loadBlocks) { loadBlocks = false; GameInput.blocked = false; }
        Ui.Show(loading, false);
    }

    // ---------- route ----------

    readonly UIRoute route = new(); UIBigMap atlas; Label mapGoal, mapFar; Button mapGo, mapClear, goalChip; Label goalText; Place goalPlace; float routeAt; readonly List<(Place place, Button row, Label far)> mapRows = new();

    Vector3 Me => explorer.mode == Explorer.Mode.Tour ? cam.transform.position : explorer.transform.position;

    void RefreshMap()
    {
        var me = Me; route.Update(me); atlas.Set(me, Facing(), route); mini.SetRoute(route);
        mapGoal.text = route.Active ? route.Title : "Choose a destination"; mapFar.text = route.Active ? Distance(route.Metres) + " by road" : "Click the map or a place. Drag to move, use the wheel to zoom.";
        mapGo.SetEnabled(route.Active); mapClear.SetEnabled(route.Active);
        foreach (var (p, row, far) in mapRows) { far.text = Distance(new Vector2(p.viewPoint.x - me.x, p.viewPoint.z - me.z).magnitude); row.EnableInClassList("on", route.Active && p == goalPlace); }
    }
    static string Distance(float m) => m < 1000 ? Mathf.RoundToInt(m / 5) * 5 + " m" : (m / 1000).ToString("0.0") + " km";

    void SetGoal(Vector3 at, Place place) { goalPlace = place; route.Set(at, place ? place.title : "Marked point"); routeAt = 0; RefreshMap(); }
    void ClearGoal() { route.Clear(); goalPlace = null; Ui.Show(goalChip, false); RefreshMap(); }

    void StepRoute(Explorer.Mode m)
    {
        if (!route.Active || Time.unscaledTime < routeAt) return;
        routeAt = Time.unscaledTime + .3f; if (Doorway.Inside) return;
        var me = Me; route.Update(me); mini.SetRoute(route); Ui.Show(goalChip, true); Set(goalText, $"{route.Title}, {Distance(route.Metres)}");
        if (new Vector2(route.Goal.x - me.x, route.Goal.z - me.z).magnitude > (m == Explorer.Mode.Walk ? 9 : 18)) return;
        Say("You have arrived: " + route.Title); UISound.Arrive(); if (goalPlace) ShowCard(goalPlace); ClearGoal();
    }

    // ---------- short messages ----------

    Label toast; float toastUntil, toastAlpha;
    void Say(string s) { toast.parent.EnableInClassList("toast-top", page == Page.Home); toast.text = s; toastUntil = Time.unscaledTime + 4; }
    void StepToast(float dt) => Fade(toast.parent, ref toastAlpha, Time.unscaledTime < toastUntil, 6, dt);

    // ---------- photo mode ----------

    VisualElement photoBox, photoControls, flash; UIPad photoPad; bool photo, photoRise, photoFall, saving; Vector3 photoAt, photoStart; float photoYaw, photoPitch, photoFov, flashAlpha; Vector2 photoDrag, photoWalk; int photoFinger = -1;

    void BuildPhoto()
    {
        photo = saving = false; photoBox = Ui.Box(root, "fill"); Ui.Show(photoBox, false); var area = Ui.Box(photoBox, "fill", true);
        area.RegisterCallback<PointerDownEvent>(e => { if (photoFinger >= 0 || e.button != 0) return; photoFinger = e.pointerId; area.CapturePointer(photoFinger); });
        area.RegisterCallback<PointerMoveEvent>(e => { if (e.pointerId == photoFinger) photoDrag += (Vector2)e.deltaPosition; });
        void End(int id) { if (id != photoFinger) return; photoFinger = -1; if (area.HasPointerCapture(id)) area.ReleasePointer(id); }
        area.RegisterCallback<PointerUpEvent>(e => End(e.pointerId)); area.RegisterCallback<PointerCancelEvent>(e => End(e.pointerId)); area.RegisterCallback<PointerCaptureOutEvent>(e => End(e.pointerId));
        area.RegisterCallback<WheelEvent>(e => photoFov = Mathf.Clamp(photoFov + (e.delta.y > 0 ? 4 : -4), 15, 90));
        foreach (var c in new[] { "guide guide-v1", "guide guide-v2", "guide guide-h1", "guide guide-h2" }) Ui.Box(photoBox, c);

        photoControls = Ui.Box(photoBox, "fill"); var side = Ui.Box(photoControls, "left-side"); photoPad = new UIPad(192, v => photoWalk = v); side.Add(photoPad);
        var lift = Ui.Box(Ui.Box(photoControls, "right-side"), "lift"); UIHold Lift(string icon, Action<bool> set) { var h = Ui.Put(lift, new UIHold(icon, null, set), "half-v", true); holds.Add(h); return h; }
        Lift("rise", on => photoRise = on); Ui.Box(lift, "lift-line"); Lift("fall", on => photoFall = on);

        var bar = Ui.Box(Ui.Box(photoBox, "low"), "bar photo-bar", true); Ui.Btn(bar, "Take picture", "btn acc", TakePhoto, false, "camera");
        void Tell(string keys, string what) { var t = Ui.Box(bar, "photo-tell"); Ui.Keys(t, keys); Ui.Text(t, what); }
        Tell("Space", "Take"); Tell("W A S D", "Move"); Tell("E Q", "Up and down"); Tell("Wheel", "Zoom"); Ui.Btn(bar, "Leave", "btn final", Back, false);
        flash = Ui.Box(root, "fill flash"); Ui.Show(flash, false); flashAlpha = 0;
    }

    void EnterPhoto()
    {
        if (photo || InMenu) return;
        CloseFlyout(); CloseDialog(); Freeze(); LetGo(); Blur(); page = Page.None; last = null; shellAlpha = 0; Ui.Show(shell, false); Ui.Show(photoControls, GameSettings.OnScreen != 2);
        photo = true; Ui.Show(photoBox, true); photoAt = photoStart = cam.transform.position; var a = cam.transform.eulerAngles; photoYaw = a.y; photoPitch = Mathf.DeltaAngle(0, a.x); photoFov = cam.fieldOfView; photoDrag = Vector2.zero;
        Application.onBeforeRender -= AimPhoto; Application.onBeforeRender += AimPhoto;
    }
    void LeavePhoto()
    {
        if (!photo) return;
        photo = false; photoFinger = -1; Application.onBeforeRender -= AimPhoto; LetGo(); Ui.Show(photoBox, false); Unpause();
    }
    /// After every other script has placed the camera, so none of them needs to know about photo mode.
    void AimPhoto() { if (!photo || !cam) return; cam.transform.SetPositionAndRotation(photoAt, Quaternion.Euler(photoPitch, photoYaw, 0)); cam.fieldOfView = photoFov; }

    void StepPhoto(float dt)
    {
        Fade(flash, ref flashAlpha, false, 3, dt); if (saving) return;
        static float Key(bool a, bool b) => (a ? 1 : 0) - (b ? 1 : 0);
        if (Input.GetMouseButton(1) && Input.touchCount == 0) photoDrag += new Vector2(Input.GetAxisRaw("Mouse X"), -Input.GetAxisRaw("Mouse Y")) * 18;
        float turn = .17f * photoFov / 62; photoYaw += photoDrag.x * turn; photoPitch = Mathf.Clamp(photoPitch + photoDrag.y * turn, -85, 85); photoDrag = Vector2.zero;
        var go = new Vector3(Key(Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow), Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) + photoWalk.x, 0, Key(Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow), Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) + photoWalk.y);
        go = Quaternion.Euler(photoPitch, photoYaw, 0) * go + Vector3.up * Key(Input.GetKey(KeyCode.E) || photoRise, Input.GetKey(KeyCode.Q) || photoFall);
        float far = (Input.GetKey(KeyCode.LeftShift) ? 14 : 4.5f) * dt;
        if (go.sqrMagnitude > .01f)
        {
            // stays out of walls and ground, and near the visitor
            go.Normalize(); if (Physics.SphereCast(photoAt, .2f, go, out var hit, far + .05f, ~0, QueryTriggerInteraction.Ignore)) far = Mathf.Max(0, hit.distance - .05f);
            photoAt = photoStart + Vector3.ClampMagnitude(photoAt + go * far - photoStart, 80);
        }
        if (Input.GetKeyDown(KeyCode.Space)) TakePhoto();
    }

    void TakePhoto() { if (!saving && photo) StartCoroutine(SavePhoto()); }
    IEnumerator SavePhoto()
    {
        saving = true; toastUntil = 0; root.style.visibility = Visibility.Hidden; Ui.Show(root, false); yield return null; yield return new WaitForEndOfFrame();
        string said;
        try
        {
            var t = ScreenCapture.CaptureScreenshotAsTexture(); byte[] png; try { png = t.EncodeToPNG(); } finally { Destroy(t); }
            string home = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures); bool pictures = !string.IsNullOrEmpty(home); if (!pictures) home = Application.persistentDataPath;
            string folder = Path.Combine(home, "Rasul Campus"); Directory.CreateDirectory(folder); string file = Path.Combine(folder, "Campus " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".png");
            for (int i = 2; File.Exists(file); i++) file = Path.Combine(folder, $"Campus {DateTime.Now:yyyy-MM-dd HH-mm-ss} ({i}).png");
            File.WriteAllBytes(file, png); said = pictures ? "Picture saved in Pictures, Rasul Campus" : "Picture saved in " + folder;
        }
        catch (Exception e) { Debug.LogWarning("Picture not saved: " + e.Message); said = "The picture could not be saved"; }
        root.style.visibility = StyleKeyword.Null; root.style.display = StyleKeyword.Null; saving = false; flashAlpha = .8f; UISound.Shutter(); Say(said);
    }
}
