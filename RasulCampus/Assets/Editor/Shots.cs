using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Command-line helpers: still pictures for checking, and the Windows build.
public static class Shots
{
    public static void BuildAndShoot() { CampusBuilder.Build(); Take(); }

    public static void Take()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Campus.unity"); const string dir = "../Previews"; Directory.CreateDirectory(dir);
        var ex = Object.FindFirstObjectByType<Explorer>(); var cam = ex.cam.GetComponent<Camera>(); var dn = Object.FindFirstObjectByType<DayNight>();
        foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) ps.Simulate(2);
        void Shot(string n, Vector3 p, Vector3 look, float hour)
        {
            dn.hour = hour; dn.Apply(); cam.transform.position = p; cam.transform.LookAt(look);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 };
            cam.targetTexture = rt; cam.Render(); cam.Render(); RenderTexture.active = rt;
            var t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); File.WriteAllBytes($"{dir}/{n}.jpg", t.EncodeToJPG(90));
            cam.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(t); Debug.Log("SHOT " + n);
        }
        foreach (var p in Object.FindObjectsByType<Place>(FindObjectsSortMode.None)) Shot(p.title, p.viewPoint + Vector3.up * 1.9f, p.transform.position + Vector3.up * (p.labelHeight * .38f), 9.5f);
        Shot("Avenue", ex.tourPoints[4], ex.tourTargets[4], 9.5f);
        Shot("Overview", new Vector3(120, 170, -120), new Vector3(-30, 0, 170), 9.5f);
        Vector3 W(float x, float y) => CampusBuilder.W(x, y);
        Shot("Old campus overview", W(760, 800) + Vector3.up * 95, W(850, 420), 9.5f);
        Shot("Water tower", W(800, 690) + Vector3.up * 2.2f, W(766, 606) + Vector3.up * 9, 9.5f);
        Shot("Old hall", OldCampusBuilder.HallDoor + OldCampusBuilder.HallOut.normalized * 48 + Vector3.up * 3, OldCampusBuilder.HallDoor + Vector3.up * 6, 9.5f);
        Shot("Sports ground", GroundsBuilder.OpenGround + new Vector3(40, 30, -90), GroundsBuilder.OpenGround, 9.5f);
        Vector3 parked = new(5.5f, 0, -27); Shot("Car", parked + new Vector3(4.6f, 1.75f, -6.4f), parked + new Vector3(-1.2f, 1.5f, 1.5f), 9.5f);
        Shot("Gate crest", new Vector3(0, 6, -17), new Vector3(0, 11, 0), 9.5f);
        var who = ex.person.transform; Shot("Walking person", who.position + new Vector3(1.6f, 1.6f, 3.4f), who.position + Vector3.up * .95f, 9.5f);
        Shot("Person close", who.position + new Vector3(-.7f, 1.62f, 1.5f), who.position + Vector3.up * 1.45f, 16.5f); Shot("Students", CampusBuilder.Garden + new Vector3(17, 1.7f, -13), CampusBuilder.Garden + new Vector3(12, 1.1f, -9), 9.5f);
        Shot("Close grass", CampusBuilder.Garden + new Vector3(24, 1.8f, -22), CampusBuilder.Garden + new Vector3(18, .1f, -14), 9.5f);
        var boards = GameObject.Find("Developer boards"); if (boards) foreach (Transform b in boards.transform) { bool big = b.name.Contains("billboard"); Shot(b.name, b.position + b.forward * (big ? 11 : 6) + b.right * 1.5f + Vector3.up * 1.8f, b.position + Vector3.up * (big ? 3.2f : 2.4f), 9.5f); if (big) Shot(b.name + " night", b.position + b.forward * 11 + b.right * 1.5f + Vector3.up * 1.8f, b.position + Vector3.up * 3.2f, 20); }
        Shot("Night garden", ex.tourPoints[5], ex.tourTargets[5], 20);
    }

    /// Name, icon, full screen at the start, and only the code that is used.
    static void AppIdentity()
    {
        var at = UnityEditor.Build.NamedBuildTarget.Standalone; var icons = new Texture2D[PlayerSettings.GetIconSizes(at, IconKind.Application).Length]; var sizes = PlayerSettings.GetIconSizes(at, IconKind.Application);
        for (int i = 0; i < icons.Length; i++)
        {
            string f = $"Assets/Icon/icon_{sizes[i]}.png"; if (AssetImporter.GetAtPath(f) is not TextureImporter t) throw new System.Exception("Missing " + f);
            t.textureCompression = TextureImporterCompression.Uncompressed; t.mipmapEnabled = false; t.alphaIsTransparency = true; t.npotScale = TextureImporterNPOTScale.None; t.SaveAndReimport(); icons[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(f);
        }
        PlayerSettings.SetIcons(at, icons, IconKind.Application); Debug.Log("PLAYER icon sizes " + string.Join(" ", sizes));
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.defaultIsNativeResolution = true; PlayerSettings.resizableWindow = true; PlayerSettings.SplashScreen.show = false;
        PlayerSettings.SetManagedStrippingLevel(at, ManagedStrippingLevel.Medium); AssetDatabase.SaveAssets();
    }
    /// The same app with the film recorder inside, only for making the trailer.
    public static void TrailerPlayer()
    {
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/Campus.unity" }, locationPathName = System.Environment.GetEnvironmentVariable("CAMPUS_FILM_APP"), target = BuildTarget.StandaloneWindows64, options = BuildOptions.CompressWithLz4, extraScriptingDefines = new[] { "CAMPUS_TRAILER" } }).summary;
        Debug.Log($"PLAYER {r.result} errors {r.totalErrors}"); if (r.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
    public static void Player()
    {
        AppIdentity();
        var r = BuildPipeline.BuildPlayer(new[] { "Assets/Scenes/Campus.unity" }, "../PublicApp new/RasulCampus.exe", BuildTarget.StandaloneWindows64, BuildOptions.CompressWithLz4HC).summary;
        Debug.Log($"PLAYER {r.result} errors {r.totalErrors} size {r.totalSize / 1048576} MB");
        if (r.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
