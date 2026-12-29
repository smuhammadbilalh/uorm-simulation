using System;
using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine;

/// Updates through the Microsoft Store. The work is done by campusstore.dll; source in UORM/Store/updates.
/// Only a copy installed from the Store can update itself. A failed or offline check never stops the app: it is only blocked after the Store itself said an update is required.
public static class StoreUpdates
{
    public enum Stage { Unsupported, Idle, Checking, UpToDate, Available, Ready, Downloading, Installing, CheckFailed, Offline, Failed }
    public static Stage Now { get; private set; }
    public static bool Must { get; private set; }
    public static float Progress { get; private set; }
    public static bool Busy => Now is Stage.Checking or Stage.Downloading or Stage.Installing;
    public static bool Blocking => Must && !offlineOk;
    public static bool ShowBar => !Must && !dismissed && (Now is Stage.Available or Stage.Ready or Stage.Downloading or Stage.Installing or Stage.Failed);
    static int result = -1; static bool offlineOk, dismissed, preview, begun, remembered; static float nextOnline; static bool online = true;

    [DllImport("campusstore")] static extern int CampusStoreInit(IntPtr window);
    [DllImport("campusstore")] static extern int CampusStoreOnline();
    [DllImport("campusstore")] static extern void CampusStoreRead(out int stage, out int result, out int must, out double progress);
    [DllImport("campusstore")] static extern void CampusStoreCheck();
    [DllImport("campusstore")] static extern void CampusStoreInstall();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetCurrentPackageFamilyName(ref int length, System.Text.StringBuilder name);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() { Now = Stage.Unsupported; Must = offlineOk = dismissed = preview = begun = remembered = false; Progress = 0; result = -1; }

    /// Connects to the Store and looks for updates, at most every six hours unless one is waiting.
    public static void Begin(IntPtr window)
    {
        if (begun || Application.isEditor) return; begun = true;
        try { if (window == IntPtr.Zero || CampusStoreInit(window) == 0) return; Now = Stage.Idle; if (Due()) CampusStoreCheck(); }
        catch (Exception e) { Debug.LogWarning("Store updates are not available: " + e.Message); Now = Stage.Unsupported; }
    }
    static bool Due() => PlayerPrefs.GetInt("updateWaiting", 0) == 1 || !DateTime.TryParse(PlayerPrefs.GetString("updateLooked", ""), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var last) || DateTime.UtcNow - last >= TimeSpan.FromHours(6) || DateTime.UtcNow < last;

    /// Reads the present state. Call every frame.
    public static void Step()
    {
        if (preview || Now == Stage.Unsupported) return;
        CampusStoreRead(out int s, out result, out int must, out double p); Now = (Stage)s; Must = must == 1; Progress = (float)p;
        if (Busy) { remembered = false; return; }
        if (remembered || Now is Stage.Idle or Stage.CheckFailed or Stage.Offline or Stage.Failed) return;
        remembered = true; PlayerPrefs.SetInt("updateWaiting", Now == Stage.UpToDate ? 0 : 1); PlayerPrefs.SetString("updateLooked", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)); PlayerPrefs.Save();
    }
    public static void Check() { if (preview || Now == Stage.Unsupported || Busy) return; dismissed = false; CampusStoreCheck(); }
    public static void Install() { if (preview || Now == Stage.Unsupported || Busy) return; dismissed = false; CampusStoreInstall(); }
    public static void Dismiss() => dismissed = true;
    /// Offered on the required update page only without internet, so nobody is locked out.
    public static void ContinueOffline() { if (!Online) offlineOk = true; }
    public static bool Online
    {
        get
        {
            if (preview || Now == Stage.Unsupported) return true;
            if (Time.unscaledTime >= nextOnline) { nextOnline = Time.unscaledTime + 2; online = CampusStoreOnline() != 0; } return online;
        }
    }
    public static void OpenStore()
    {
        var name = new System.Text.StringBuilder(256); int n = 256; if (GetCurrentPackageFamilyName(ref n, name) == 0) Application.OpenURL("ms-windows-store://pdp/?PFN=" + name);
    }

    public static string Title => Now switch
    {
        Stage.Unsupported => "", Stage.Idle => "Not checked yet", Stage.Checking => "Checking for updates", Stage.UpToDate => result == 3 ? "Update installed" : "You are up to date",
        Stage.Available => Must ? "Update required" : "Update available", Stage.Ready => "Update ready to install", Stage.Downloading => "Downloading update", Stage.Installing => "Installing update", Stage.CheckFailed => "Could not check for updates", Stage.Offline => "You are offline",
        _ => result switch { 4 => "Update cancelled", 6 => "Battery too low", 7 => "Wi-Fi recommended", 8 => "Wi-Fi required", 100 => "You are offline", _ => "Update did not install" }
    };
    public static string Words => Now switch
    {
        Stage.Unsupported => "This copy was not installed from the Microsoft Store, so it cannot update itself.", Stage.Idle => "", Stage.Checking => "Asking the Microsoft Store", Stage.UpToDate => result == 3 ? "Restart the app to use the new version." : "This is the latest version.",
        Stage.Available => Must ? "This version is no longer supported. Update the app to keep exploring the campus." : "A new version is in the Microsoft Store.", Stage.Ready => "The app closes while the update installs. Then you can open it again.",
        Stage.Downloading => Must ? "Getting the update from the Microsoft Store." : "You can keep exploring.", Stage.Installing => "The app may close by itself.", Stage.CheckFailed => "The Microsoft Store did not answer. Everything else keeps working.", Stage.Offline => "Connect to the internet and check again. Everything else keeps working.",
        _ => result switch { 4 => "Nothing was changed. Try again when you are ready.", 6 => "Plug in your computer, then try again.", 7 => "This update is large. Connect to Wi-Fi, then try again.", 8 => "This update cannot use a metered connection. Connect to Wi-Fi, then try again.", 100 => "Connect to the internet, then try again.", _ => "Try again, or update from the Microsoft Store page." }
    };
    /// For the automatic checks and pictures only.
    public static void Preview(Stage s, bool must, float progress = 0, int code = -1) { preview = s != Stage.Unsupported; Now = s; Must = must; Progress = progress; result = code; dismissed = offlineOk = false; }
}
