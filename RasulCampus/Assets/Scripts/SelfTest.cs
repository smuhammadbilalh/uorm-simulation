using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

/// Runs only when the app is started with -selftest <folder>: tries every page, place, mode and room, logs results, quits.
public class SelfTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin() { if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-selftest") >= 0) new GameObject("Self test").AddComponent<SelfTest>(); }

    string dir; Explorer ex; CampusUI ui; VisualElement shield;
    static void Result(string what, bool ok, string more = "") => Debug.Log($"TEST {what}: {(ok ? "PASS" : "FAIL")} {more}");
    static WaitForSecondsRealtime Wait(float s) => new(s);
    void Put(Vector3 p) { var b = ex.GetComponent<CharacterController>(); b.enabled = false; ex.transform.position = p; b.enabled = true; Physics.SyncTransforms(); }

    IEnumerator Start()
    {
        Application.runInBackground = true; GameInput.keepPointer = true; QualitySettings.vSyncCount = 0;
        var args = System.Environment.GetCommandLineArgs(); dir = args[System.Array.IndexOf(args, "-selftest") + 1]; Directory.CreateDirectory(dir);
        ex = FindFirstObjectByType<Explorer>(); ui = FindFirstObjectByType<CampusUI>(); var dn = FindFirstObjectByType<DayNight>(); dn.hour = 9.5f;
        shield = new VisualElement(); shield.style.position = Position.Absolute; shield.style.left = shield.style.top = shield.style.right = shield.style.bottom = 0;   // stray clicks stop here
        FindFirstObjectByType<UIDocument>().rootVisualElement.Add(shield);
        yield return Wait(4); Result("starts on home page", ex.mode == Explorer.Mode.Menu); yield return Fps("home"); yield return Snap("ui home");
        foreach (var page in new[] { "settings", "places", "controls", "map", "chancellor", "about", "quit", "title", "loading", "setup0", "setup1", "setup2", "setup3", "setup4", "setup5", "updatebar", "updatemust" }) { ui.OpenForTest(page); shield.BringToFront(); yield return Wait(1.2f); yield return Snap("ui " + page); }
        ex.SetMode(Explorer.Mode.Walk); ui.OpenForTest("pause"); yield return Wait(1.2f); Result("pause stops time", Time.timeScale == 0 && GameInput.blocked); yield return Snap("ui pause");
        ui.OpenForTest("hud"); yield return Wait(1); Result("resume restores time", Time.timeScale == 1 && !GameInput.blocked);

        // every page frees the pointer, and Esc goes back to playing
        foreach (var page in new[] { "pause", "settings", "places", "controls", "map", "chancellor", "about", "quit", "photo" })
        {
            ui.OpenForTest(page); shield.BringToFront(); yield return Wait(.3f); bool pointer = ui.HasPointerForTest; if (page == "photo") { yield return Wait(.7f); yield return Snap("ui photo"); }
            ui.EscForTest(); if (page == "quit") ui.EscForTest(); yield return Wait(.2f); Result("page " + page, pointer && ui.PlayingForTest && Time.timeScale == 1 && !GameInput.blocked, $"pointer {pointer}, back in play {ui.PlayingForTest}");
        }
        yield return Buttons();

        // settings, written and read back; the visitor's own choices are put back afterwards
        var (look, size, on, sky, sounds) = (GameSettings.LookSensitivity, GameSettings.ControlSize, GameSettings.OnScreen, GameSettings.Sky, GameSettings.MenuSounds);
        GameSettings.LookSensitivity = 2.4f; GameSettings.ControlSize = 2; GameSettings.OnScreen = 1; GameSettings.MenuSounds = !sounds; GameSettings.Apply(); PlayerPrefs.Save(); GameSettings.LookSensitivity = 1; GameSettings.ControlSize = 0; GameSettings.OnScreen = 2; GameSettings.MenuSounds = sounds; GameSettings.Load();
        Result("settings are kept", Mathf.Approximately(GameSettings.LookSensitivity, 2.4f) && GameSettings.ControlSize == 2 && GameSettings.OnScreen == 1 && GameSettings.MenuSounds != sounds, "saved and read back in the same run");
        GameSettings.LookSensitivity = look; GameSettings.ControlSize = size; GameSettings.OnScreen = on; GameSettings.Sky = sky; GameSettings.MenuSounds = sounds; GameSettings.Apply(); PlayerPrefs.Save(); ui.OpenForTest("hud");

        int most = 0;
        foreach (var p in FindObjectsByType<Place>(FindObjectsSortMode.None).OrderBy(p => p.title))
        {
            ex.GoTo(p); yield return Wait(1.5f); var at = ex.transform.position; float off = new Vector2(at.x - p.viewPoint.x, at.z - p.viewPoint.z).magnitude;
            Result("visit " + p.title, at.y > .5f && at.y < 2.6f && off < .6f, $"height {at.y:0.00} drift {off:0.00}"); yield return Fps("at " + p.title); yield return Snap("place " + p.title); most = Mathf.Max(most, ui.LabelsForTest);
        }
        Result("few place labels", most <= 3, $"at most {most} at once");
        var gate = FindObjectsByType<Place>(FindObjectsSortMode.None).First(p => p.title == "Main gate");

        // on foot, with the on-screen buttons
        ex.GoTo(gate); yield return Wait(1); var from = ex.transform.position; GameInput.padMove = Vector2.up; yield return Wait(2); float walked = (ex.transform.position - from).magnitude; yield return Snap("walk");
        GameInput.padRun = true; from = ex.transform.position; yield return Wait(2); float ran = (ex.transform.position - from).magnitude; yield return Snap("run"); GameInput.padMove = Vector2.zero; GameInput.padRun = false;
        Result("walk and run", walked > 2 && ran > walked * 1.8f, $"walked {walked:0.0} m, ran {ran:0.0} m in 2 s"); Result("person visible", ex.person && ex.person.GetComponentsInChildren<Renderer>().Any(r => r.enabled && r.gameObject.activeInHierarchy));

        // mouse look: the view turns at once, a standing person follows, and walking goes where you look
        ex.GoTo(gate); yield return Wait(1); float view0 = ex.cam.eulerAngles.y, body0 = ex.person.transform.eulerAngles.y; int frames = 0; while (frames++ < 45) { GameInput.testMouse = new Vector2(2, 0); yield return null; } GameInput.testMouse = Vector2.zero; yield return Wait(1.5f);
        float viewTurn = Mathf.DeltaAngle(view0, ex.cam.eulerAngles.y), bodyTurn = Mathf.DeltaAngle(body0, ex.person.transform.eulerAngles.y); Result("mouse turns view and person", viewTurn > 20 && Mathf.Abs(viewTurn - bodyTurn) < 41, $"view {viewTurn:0} deg, person {bodyTurn:0} deg"); yield return Snap("mouse look");
        from = ex.transform.position; GameInput.padMove = Vector2.up; yield return Wait(1.5f); GameInput.padMove = Vector2.zero; var went = ex.transform.position - from; went.y = 0; Result("walks where you look", went.magnitude > 1 && Vector3.Angle(went, Quaternion.Euler(0, ex.cam.eulerAngles.y, 0) * Vector3.forward) < 15);

        // car
        ex.GoTo(gate); yield return Wait(.6f); ex.SetMode(Explorer.Mode.Drive); yield return Wait(1);
        if (!ex.Car) Result("get in car", false, "no car");
        else
        {
            var car = ex.Car; from = car.transform.position; yield return Snap("car standing"); GameInput.padMove = Vector2.up; float top = 0;
            for (float t = 0; t < 4; t += Time.deltaTime) { top = Mathf.Max(top, car.SpeedKmh); yield return null; }
            yield return Snap("car driving"); GameInput.padMove = new Vector2(.6f, .4f); float yaw0 = car.transform.eulerAngles.y; yield return Wait(.8f); float turned = Mathf.DeltaAngle(yaw0, car.transform.eulerAngles.y);
            GameInput.padMove = Vector2.zero; GameInput.padBrake = true; yield return Wait(3.5f); GameInput.padBrake = false; float still = Mathf.Abs(car.SpeedKmh); bool upright = car.transform.up.y > .9f;
            Result("drive", top > 25 && turned > 4 && still < 4 && upright, $"top {top:0} km/h, moved {(car.transform.position - from).magnitude:0} m, turned right {turned:0} deg, after braking {still:0.0} km/h, upright {upright}"); yield return Fps("in car");
            GameInput.PressUse(); yield return Wait(1); Result("get out of car", ex.mode == Explorer.Mode.Walk && ex.transform.position.y < 2.6f, $"height {ex.transform.position.y:0.00}"); yield return Snap("beside car");
            GameInput.PressUse(); yield return Wait(.6f); Result("get back in", ex.mode == Explorer.Mode.Drive); GameInput.padMove = Vector2.down; yield return Wait(2.5f); Result("reverse", Vector3.Dot(car.GetComponent<Rigidbody>().linearVelocity, car.transform.forward) < -1); GameInput.padMove = Vector2.zero;
        }

        yield return Wait(3); Result("traffic", Traffic.Moving > 0 && Traffic.SmallestGap > .3f, $"{Traffic.Moving} moving, smallest gap {Traffic.SmallestGap:0.0} m"); yield return Snap("traffic");

        // doors and rooms
        foreach (var d in FindObjectsByType<Doorway>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(d => !d.interior).ToArray())
        {
            ex.GoTo(gate); yield return Wait(1); Put(d.transform.position + Vector3.up * 1.05f); yield return Wait(1.6f);
            Result("enter " + d.name, Doorway.Inside, "room " + Doorway.CurrentRoom); if (!Doorway.Inside) continue; yield return Snap("inside " + Doorway.CurrentRoom); yield return Fps("inside " + Doorway.CurrentRoom);
            var inner = d.target; foreach (var r in inner.rooms)
            {
                var p = inner.interior.transform.TransformPoint(r.area.center); if (Physics.Raycast(p, Vector3.down, out var hit, 30)) p = hit.point + Vector3.up * 1.05f;
                Put(p); yield return Wait(.7f); yield return Snap("room " + r.name);
            }
            Put(inner.arrival + Vector3.up * 1.05f + (inner.arrival - inner.transform.position).normalized * 2); yield return Wait(1); Put(inner.transform.position + Vector3.up * 1.05f); yield return Wait(1.6f); Result("leave " + d.name, !Doorway.Inside && RenderSettings.fog, $"height {ex.transform.position.y:0.00}");
        }

        ex.GoTo(gate); yield return Wait(.5f); ex.SetMode(Explorer.Mode.Drone); yield return Wait(.5f); Result("drone", ex.transform.position.y > 20); yield return Fps("drone"); yield return Snap("drone");
        Put(GameObject.Find("Academic Block B").transform.position + Vector3.up * 40); ex.SetMode(Explorer.Mode.Walk); yield return Wait(1); Result("land over roof", ex.transform.position.y < 2.6f, $"height {ex.transform.position.y:0.00}");
        ex.SetMode(Explorer.Mode.Tour); from = ex.transform.position; yield return Wait(8); Result("tour", (ex.transform.position - from).magnitude > 10); yield return Fps("tour"); yield return Snap("tour");
        dn.hour = 17.6f; yield return Wait(1); yield return Snap("dusk"); dn.hour = 20; ex.GoTo(FindObjectsByType<Place>(FindObjectsSortMode.None).First(p => p.title == "Fountain garden")); yield return Wait(1); { int near = dn.lamps.Count(l => l && Vector3.Distance(l.transform.position, ex.cam.position) < 60), lit = dn.lamps.Count(l => l && l.enabled && l.intensity > 0 && Vector3.Distance(l.transform.position, ex.cam.position) < 60); Result("night lamps", near > 0 && lit == near, $"{lit} of {near} near lamps lit"); } yield return Fps("night"); yield return Snap("night garden");
        ex.GoTo(gate); yield return Wait(1); yield return Snap("night gate");

        // the outside script holds the up arrow for a while when this file appears
        dn.hour = 9.5f; ex.GoTo(gate); yield return Wait(1); from = ex.transform.position; File.WriteAllText(Path.Combine(dir, "ready-for-keys.txt"), "ready"); yield return Wait(5);
        Debug.Log($"TEST up arrow key walks forward: moved {ex.transform.position.z - from.z:0.0} m"); yield return WindowBar(); Debug.Log("TEST finished"); Application.Quit();
    }
    /// Real pointer and clicks from the outside script: the bar slides in at the top edge, hides again, minimises, leaves full screen and closes.
    IEnumerator WindowBar()
    {
        IEnumerator Ask(string step, float time) { File.WriteAllText(Path.Combine(dir, "window.txt"), step + " " + ui.WindowButtonsForTest()); yield return Wait(time); }
        shield.RemoveFromHierarchy(); ui.OpenForTest("hud"); var s = Screen.currentResolution; Screen.SetResolution(s.width, s.height, FullScreenMode.FullScreenWindow); yield return Wait(2.5f); Result("full screen", Screen.fullScreen, $"{Screen.width} x {Screen.height}");
        yield return Ask("middle", 2); Result("window bar hidden at first", !ui.WindowBarForTest); yield return Ask("top", 2); Result("window bar slides in", ui.WindowBarForTest); yield return Snap("ui window bar");
        yield return Ask("middle", 2); Result("window bar hides itself", !ui.WindowBarForTest); yield return Ask("minimise", 7); yield return Ask("restore", 4); Result("leaves full screen", !Screen.fullScreen, $"{Screen.width} x {Screen.height}"); yield return Snap("ui in a window");
        Screen.SetResolution(s.width, s.height, FullScreenMode.FullScreenWindow); yield return Wait(2.5f); Debug.Log("TEST close button: app should end now"); yield return Ask("close", 6); Result("close button", false, "still open");
    }
    void Update() { if (Input.anyKeyDown) Debug.Log($"KEY real key or click at {Time.realtimeSinceStartup:0.0} s: {string.Join(" ", System.Enum.GetValues(typeof(KeyCode)).Cast<KeyCode>().Where(Input.GetKeyDown).Distinct())}"); }
    /// The on-screen controls in each way of moving, pressed through the same code a finger or the mouse reaches.
    IEnumerator Buttons()
    {
        var gate = FindObjectsByType<Place>(FindObjectsSortMode.None).First(p => p.title == "Main gate"); ex.GoTo(gate); yield return Wait(.6f);
        ui.OpenForTest("hud-foot"); shield.BringToFront(); yield return Wait(1.2f); yield return Snap("ui hud-foot"); var from = ex.transform.position; ui.PressForTest("up", true); ui.PressForTest("run", true); yield return Wait(1.5f); bool held = GameInput.padRun && GameInput.padMove.y > 0; yield return Snap("ui hud-foot held");
        ui.PressForTest("up", false); ui.PressForTest("run", false); yield return null; Result("buttons on foot", held && (ex.transform.position - from).magnitude > 3 && GameInput.padMove == Vector2.zero && !GameInput.padRun, $"moved {(ex.transform.position - from).magnitude:0.0} m");
        ui.OpenForTest("hud-drive"); shield.BringToFront(); yield return Wait(1.2f); yield return Snap("ui hud-drive");
        if (ex.Car) { ui.PressForTest("go", true); yield return Wait(2); float fast = ex.Car.SpeedKmh; yield return Snap("ui hud-drive held"); ui.PressForTest("go", false); ui.PressForTest("brake", true); yield return Wait(.8f); float slow = ex.Car.SpeedKmh; ui.PressForTest("brake", false); Result("buttons in car", fast > 8 && slow < fast - 4 && GameInput.padMove == Vector2.zero, $"{fast:0} km/h, then {slow:0} km/h"); }
        else Result("buttons in car", false, "no car");
        ui.OpenForTest("hud-drone"); shield.BringToFront(); yield return Wait(1.2f); yield return Snap("ui hud-drone"); float high = ex.transform.position.y; ui.PressForTest("rise", true); yield return Wait(1); ui.PressForTest("rise", false); Result("buttons in drone", ex.transform.position.y > high + 1 && !GameInput.padUp, $"rose {ex.transform.position.y - high:0.0} m");
        ui.OpenForTest("hud"); ex.SetMode(Explorer.Mode.Walk); yield return Wait(.5f);
    }
    static IEnumerator Fps(string where) { float t = Time.realtimeSinceStartup; int f = Time.frameCount; yield return Wait(1.5f); Debug.Log($"FPS {where}: {(Time.frameCount - f) / (Time.realtimeSinceStartup - t):0}"); }
    IEnumerator Snap(string n) { ScreenCapture.CaptureScreenshot(Path.Combine(dir, n.Replace("/", "-") + ".png")); yield return null; yield return null; }
}
