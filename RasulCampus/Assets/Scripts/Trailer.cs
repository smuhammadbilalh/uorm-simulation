#if CAMPUS_TRAILER
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UIElements;

/// Films the trailer and the Store pictures, frame by frame. Never part of the published app: only Shots.TrailerPlayer compiles it.
/// Start with -film <folder> -ffmpeg <exe> [-only name,name]. The window stays outside the screen.
[DefaultExecutionOrder(5000)]
public class Trailer : MonoBehaviour
{
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string kind, string title);
    static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i < 0 ? null : a[i + 1]; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Aside() { if (Arg("-film") == null) return; Away(); GameSettings.Load(); GameSettings.Sky = 0; GameSettings.TimeMode = 0; GameSettings.OnScreen = 2; PlayerPrefs.SetInt("welcomed", 1); }
    static void Away() { var w = FindWindow("UnityWndClass", Application.productName); if (w != IntPtr.Zero) SetWindowPos(w, IntPtr.Zero, -6000, 0, 0, 0, 0x15); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Begin() { if (Arg("-film") != null) new GameObject("Trailer").AddComponent<Trailer>(); }

    string dir; Explorer ex; CampusUI ui; DayNight dn; Transform cam; VisualElement root; Action<float> aim; float at; string[] only; Place[] places;
    void LateUpdate() { aim?.Invoke(at); }
    Place P(string n) => places.First(p => p.title == n);
    static float S(float t) => Mathf.SmoothStep(0, 1, t);
    void Look(Vector3 p, Vector3 to, float fov = 55) { cam.position = p; cam.LookAt(to); cam.GetComponent<Camera>().fieldOfView = fov; }
    static IEnumerator Skip(int n) { for (int i = 0; i < n; i++) yield return null; }

    IEnumerator Film(string name, float seconds, Action<float> move, int settle = 20)
    {
        if (only != null && !only.Contains(name)) yield break;
        aim = move; at = 0; yield return Skip(settle); int n = Mathf.RoundToInt(seconds * 30), w = Screen.width, h = Screen.height;
        var p = Process.Start(new ProcessStartInfo(Arg("-ffmpeg"), $"-y -v error -f rawvideo -pix_fmt rgb24 -s {w}x{h} -r 30 -i - -vf vflip,scale=1920:1080 -c:v libx264 -preset veryfast -crf 12 -pix_fmt yuv420p \"{dir}/{name}.mp4\"") { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true });
        var t = new Texture2D(w, h, TextureFormat.RGB24, false); var pipe = p.StandardInput.BaseStream;
        for (int i = 0; i < n; i++) { at = i / (float)(n - 1); yield return new WaitForEndOfFrame(); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); var b = t.GetRawTextureData(); pipe.Write(b, 0, b.Length); yield return null; }
        pipe.Close(); p.WaitForExit(); Destroy(t); aim = null; UnityEngine.Debug.Log($"FILM {name} {w}x{h} {n} frames, {Time.realtimeSinceStartup:0} s");
    }
    IEnumerator Picture(string name, int settle = 45) { if (only != null && !only.Contains("pictures")) yield break; yield return Skip(settle); yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes($"{dir}/{name}.png", t.EncodeToPNG()); Destroy(t); UnityEngine.Debug.Log("PICTURE " + name); }
    void Interface(bool on) => root.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    void Free(bool on) { ex.enabled = !on; if (on && ex.person) ex.person.Show(false); }
    void Sky(WeatherKind k) { Weather.Current = k; Weather.Settle(); dn.Apply(); }
    IEnumerator Put(Vector3 p) { var b = ex.GetComponent<CharacterController>(); b.enabled = false; ex.transform.position = p; b.enabled = true; Physics.SyncTransforms(); yield return null; }

    IEnumerator Start()
    {
        dir = Arg("-film"); Directory.CreateDirectory(dir); only = Arg("-only")?.Split(','); Application.runInBackground = true; GameInput.keepPointer = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; AudioListener.volume = 0; Away();
        ex = FindFirstObjectByType<Explorer>(); ui = FindFirstObjectByType<CampusUI>(); dn = FindFirstObjectByType<DayNight>(); cam = ex.cam; root = FindFirstObjectByType<UIDocument>().rootVisualElement; places = FindObjectsByType<Place>(FindObjectsSortMode.None);
        for (float t = 0; t < 1.5f; t += Time.unscaledDeltaTime) yield return null; Away(); Time.captureFramerate = 30;
        Vector3 G = ex.tourTargets[9], A = ex.tourTargets[7] - Vector3.up * 9, B = ex.tourTargets[8] - Vector3.up * 9, up = Vector3.up; dn.hour = 9.5f; Sky(WeatherKind.Clear);
        Vector3 Round(Vector3 c, float deg, float r, float h) => c + Quaternion.Euler(0, deg, 0) * Vector3.forward * r + up * h;
        float toA = Quaternion.LookRotation(A - G).eulerAngles.y;

        // ---- film, without the interface
        ui.OpenForTest("hud"); Interface(false); Free(true);
        dn.hour = 7.4f; yield return Film("gate", 5, t => Look(Vector3.Lerp(new(-9, 1.7f, -46), new(-1.5f, 3.4f, -23), S(t)), new(0, 7.5f, 0), 52));
        dn.hour = 9; yield return Film("garden", 5, t => Look(Round(G, toA + 180 - 28 + 46 * S(t), Mathf.Lerp(46, 34, S(t)), Mathf.Lerp(13, 7, S(t))), Vector3.Lerp(G + up * 4, G + (A - G) * .25f + up * 5, t), 52));
        var va = P("Academic Block A"); Vector3 a0 = va.viewPoint, aim0 = va.transform.position + up * 7; yield return Film("block", 4.5f, t => Look(Vector3.Lerp(a0 + up * 1.8f, a0 + (aim0 - a0) * .28f + up * 6, S(t)), aim0, 55));
        dn.hour = 9.5f; yield return Film("overview", 5, t => Look(Vector3.Lerp(new(120, 170, -120), new(70, 88, -40), S(t)), Vector3.Lerp(new(-30, 0, 170), G, S(t)), 52));
        yield return Film("day", 8, t => { dn.hour = Mathf.Lerp(5.7f, 20.4f, Mathf.Lerp(t, S(t), .5f)); Look(Round(G, toA + 180 - 16 + 12 * t, 52, 12), G + (A - G) * .45f + up * 6, 55); });
        dn.hour = 20; yield return Film("night", 4.5f, t => Look(Round(G, toA + 180 + 40 - 24 * S(t), 34, Mathf.Lerp(2.4f, 6, S(t))), G + up * 4, 52));
        dn.hour = 14; Sky(WeatherKind.Rain); yield return Film("rain", 5, t => Look(Round(G, toA + 180 + 18 - 14 * S(t), 30, Mathf.Lerp(1.9f, 3, t)), G + (A - G) * .4f + up * 5, 55), 90);
        Sky(WeatherKind.Hazy); dn.hour = 17.3f; var old = P("Old campus"); yield return Film("old", 4.5f, t => Look(Vector3.Lerp(old.viewPoint + up * 2.2f, old.viewPoint + up * 7 + (old.transform.position - old.viewPoint) * .22f, S(t)), old.transform.position + up * 5, 55)); Sky(WeatherKind.Clear);

        // on foot and in the car, with the app's own movement
        Free(false); dn.hour = 8.6f; ex.GoTo(P("Fountain garden")); yield return Skip(20); GameInput.padMove = Vector2.up; yield return Film("walk", 4.5f, null, 25); GameInput.padMove = Vector2.zero;
        ex.GoTo(P("Main gate")); yield return Skip(20); ex.SetMode(Explorer.Mode.Drive); yield return Skip(40); var car = ex.Car;
        if (car) { GameInput.padMove = Vector2.up; yield return Film("drive", 5, t => { var c = car.transform; Look(c.position + Quaternion.Euler(0, Mathf.Lerp(150, 205, S(t)), 0) * c.forward * 7.4f + up * 1.7f, c.position + up * .9f + c.forward * 1.2f, 55); }, 25); GameInput.padMove = Vector2.zero; }

        // indoors
        foreach (var d in FindObjectsByType<Doorway>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(d => !d.interior).ToArray())
        {
            ex.GoTo(P("Main gate")); yield return Skip(30); yield return Put(d.transform.position + up * 1.05f); yield return Skip(50); if (!Doorway.Inside) continue; ex.person.Show(false);
            foreach (var r in d.target.rooms) UnityEngine.Debug.Log($"ROOM {d.name} / {r.name} {r.area.size}");
            foreach (var r in d.target.rooms.OrderByDescending(r => r.area.size.x * r.area.size.z).Take(3))
            {
                var place = d.target.interior.transform; Vector3 c = place.TransformPoint(r.area.center), along = place.TransformDirection(r.area.size.x > r.area.size.z ? Vector3.right : Vector3.forward), across = Vector3.Cross(up, along); float half = Mathf.Max(r.area.size.x, r.area.size.z) / 2;
                if (Physics.Raycast(c, Vector3.down, out var hit, 30)) c = hit.point; yield return Put(c + up * 1.05f);
                string n = "in " + r.name.Replace("/", "-"); yield return Film(only != null && only.Contains("rooms") ? only[0] : n, 3.5f, t => Look(c - along * half * Mathf.Lerp(.78f, .5f, S(t)) + up * 2.1f, c + along * half * .5f + up * 1.5f, 62), 30);
            }
        }
        ex.GoTo(P("Main gate")); yield return Skip(20);

        // ---- pictures with the interface, and two short films of the menus
        Interface(true); dn.hour = 9; ui.OpenForTest("home"); yield return Picture("ui home"); yield return Film("home", 4, null, 30);
        ui.OpenForTest("setup2"); yield return Picture("ui weather"); ui.OpenForTest("setup1"); dn.hour = 17.5f; yield return Picture("ui time"); dn.hour = 9; ui.OpenForTest("home"); ui.OpenForTest("updatebar"); yield return Picture("ui update"); ui.OpenForTest("updatemust"); yield return Picture("ui update required");
        ui.OpenForTest("home"); ex.GoTo(P("Fountain garden")); ui.OpenForTest("hud"); GameInput.padMove = Vector2.up; yield return Skip(60); yield return Picture("ui walk", 1); GameInput.padMove = Vector2.zero; ui.OpenForTest("map"); yield return Picture("ui map"); ui.OpenForTest("hud");
        ex.GoTo(P("Main gate")); yield return Skip(20); ex.SetMode(Explorer.Mode.Drive); yield return Skip(30); GameInput.padMove = Vector2.up; yield return Skip(80); yield return Picture("ui drive", 1); GameInput.padMove = Vector2.zero;
        ex.GoTo(P("Fountain garden")); ex.SetMode(Explorer.Mode.Drone); yield return Picture("ui drone"); dn.hour = 20; ex.GoTo(P("Fountain garden")); yield return Picture("ui night"); dn.hour = 14; Sky(WeatherKind.Rain); yield return Picture("ui rain", 90);
        UnityEngine.Debug.Log("FILM finished"); Application.Quit();
    }
}
#endif
