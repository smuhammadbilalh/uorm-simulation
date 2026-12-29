using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UIElements;

/// The window buttons in full screen: a title bar that slides in when the pointer rests on the top edge and hides again by itself.
/// In a window Windows' own title bar is there instead; its maximise button leads to full screen. F11 changes between the two.
public partial class CampusUI
{
    const float BarHeight = 40;
    VisualElement winBar; Button winMin, winFull, winClose; float winShown, winRest, winAway; bool winOpen, wasFull; float winTip = -1, winCheck, winFullIn = -1, winFixIn; int winTries, winFixes; bool wasZoomed, winShrink;

    void BuildWindowBar()
    {
        winBar = Ui.Box(root, "winbar", true); winShown = 0; winOpen = false; wasFull = Screen.fullScreen; Ui.Show(winBar, false); winTip = -1;
        CrestPicture(winBar, 24); Ui.Text(winBar, "University of Rasul - Campus explorer", "cap win-title grow");
        winMin = Ui.Btn(winBar, "", "win-btn", Minimise, false, "minimise"); winFull = Ui.Btn(winBar, "", "win-btn", ToggleFull, false, "restore"); winClose = Ui.Btn(winBar, "", "win-btn win-close", Quit, false, "close");
        winMin.tooltip = "Minimise"; winFull.tooltip = "Leave full screen"; winClose.tooltip = "Close"; if (Array.IndexOf(Environment.GetCommandLineArgs(), "-fulltest") >= 0) StartCoroutine(FullTest());
        // earlier versions could leave a maximised window behind: begin once in full screen, then keep the visitor's own choice
        if (!testing && !Application.isEditor && !Application.isMobilePlatform && PlayerPrefs.GetInt("filledScreen", 0) == 0) { winCheck = .6f; winTries = 5; }
    }

    /// Windows' maximise button means full screen here. The window is first put back to its ordinary size, so that is what Windows remembers
    /// and returns to; a window still maximised after leaving full screen is put right as well, and never sends the visitor back.
    void MaximiseStep(bool full, float dt)
    {
        if (winFullIn >= 0 && (winFullIn -= dt) < 0) { winFullIn = -1; GoFull(); return; }
        if (full) { wasZoomed = false; return; }
        bool zoomed = Maximised();
        if (winFixes > 0 && (winFixIn -= dt) <= 0)
        {
            winFixIn = .25f; winFixes--; var (w, h) = WindowSize();
            if (zoomed) { Unmaximise(); winShrink = true; } else if (winShrink) { winShrink = false; Screen.SetResolution(w, h, FullScreenMode.Windowed); } else if (winFixes < 2) winFixes = 0;
        }
        else if (zoomed && !wasZoomed && winFixes == 0 && winFullIn < 0) { Unmaximise(); winFullIn = .3f; }
        wasZoomed = zoomed && winFixes == 0;
    }

    void StepWindowBar(float dt)
    {
        if (Input.GetKeyDown(KeyCode.F11)) ToggleFull();
        bool full = Screen.fullScreen; if (full != wasFull) { wasFull = full; winOpen = false; winFixes = full ? 0 : 5; winFixIn = .1f; winFullIn = -1; if (page == Page.Settings && displayAt <= 0) FillSettings(); }
        MaximiseStep(full, dt);
        // Windows may still be moving the window when full screen is asked for: look again until the picture fills the whole screen
        if (winTries > 0 && displayAt <= 0 && Application.isFocused && (winCheck -= dt) <= 0)
        {
            var s = Monitor; if (full && Screen.width == s.width && Screen.height == s.height) { winTries = 0; PlayerPrefs.SetInt("filledScreen", 1); PlayerPrefs.Save(); }
            else { winTries--; winCheck = .8f; Screen.SetResolution(s.width, s.height, FullScreenMode.FullScreenWindow); }
        }
        // told the first few times on the home page
        if (winTip < 0 && full && !Application.isMobilePlatform && !testing && !SetupOpen && !setupWanted && page == Page.Home && introAt < 0 && loadAt < 0) { winTip = 1; int told = PlayerPrefs.GetInt("barTold", 0); if (told < 3) { PlayerPrefs.SetInt("barTold", told + 1); Say("Move the pointer to the top edge for the window buttons, or press F11"); toastUntil += 3; } }
        float fromTop = Screen.height - Input.mousePosition.y, tall = BarHeight * Mathf.Max(.1f, panel.scale);
        bool can = full && Application.isFocused && !GameInput.Captured && Input.mousePosition.x >= 0 && Input.mousePosition.x <= Screen.width;
        bool pressed = Input.GetMouseButton(0) || Input.GetMouseButton(1);      // not while turning the view or moving a slider
        winRest = can && !pressed && fromTop <= 5 ? winRest + dt : 0; if (winRest > .12f) winOpen = true;
        winAway = can && fromTop <= tall + 6 ? 0 : winAway + dt; if (winAway > .45f || !full) winOpen = false;
        GameInput.keepFree = winOpen;
        float to = Mathf.MoveTowards(winShown, winOpen ? 1 : 0, dt * 6); if (to == winShown) return;
        winShown = to; Ui.Show(winBar, to > 0); winBar.style.translate = new Translate(0, -BarHeight * (1 - Ui.Ease(to)));
    }

    /// The real size of the screen. Screen.currentResolution is not used: in full screen it answers with the size of the picture.
    static (int width, int height) Monitor => (Display.main.systemWidth, Display.main.systemHeight);
    /// Started with -fulltest: goes out of and back to full screen by itself, writes the sizes to the log and quits. Uses no mouse or keyboard.
    System.Collections.IEnumerator FullTest()
    {
        void Say(string when) => Debug.Log($"FULL {when}: full {Screen.fullScreen}, picture {Screen.width} x {Screen.height}, screen {Monitor.width} x {Monitor.height}, maximised {Maximised()}");
        yield return new WaitForSecondsRealtime(6); Say("start");
        for (int i = 1; i < 4; i++) { if (Screen.fullScreen) { ToggleFull(); yield return new WaitForSecondsRealtime(3); Say("left full screen " + i); } Maximise(); yield return new WaitForSecondsRealtime(3); Say("maximise button " + i); }
        ToggleFull(); yield return new WaitForSecondsRealtime(3); Say("left"); ToggleFull(); yield return new WaitForSecondsRealtime(3); Say("F11 way");
        Quit();
    }
    void GoFull() { winTries = 4; winCheck = .8f; var s = Monitor; displayAt = 0; Screen.SetResolution(s.width, s.height, FullScreenMode.FullScreenWindow); }
    void ToggleFull()
    {
        if (!Screen.fullScreen) { GoFull(); return; }
        winTries = 0; displayAt = 0; var (w, h) = WindowSize(); Screen.SetResolution(w, h, FullScreenMode.Windowed);
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int how);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
    static IntPtr own;      // kept, because Windows only tells it while the app is in front
    static IntPtr Own() { var w = GetActiveWindow(); if (w != IntPtr.Zero) own = w; return own; }
    static bool Maximised() { var w = Own(); return w != IntPtr.Zero && IsZoomed(w); }
    static void Maximise() { var w = Own(); if (w != IntPtr.Zero) ShowWindow(w, 3); }
    static void Unmaximise() { var w = Own(); if (w != IntPtr.Zero) ShowWindow(w, 9); }
    void Minimise() { winOpen = false; PlayerPrefs.Save(); var w = Own(); if (w != IntPtr.Zero) ShowWindow(w, 6); }
#else
    void Minimise() { winOpen = false; }
    static bool Maximised() => false;
    static void Maximise() { }
    static void Unmaximise() { }
#endif

    public bool WindowBarForTest => winShown > .99f;
    /// Middle of the minimise, full screen and close buttons in screen pixels from the top left.
    public string WindowButtonsForTest()
    {
        string At(int fromRight) => $"{Mathf.RoundToInt(Screen.width - (46 * fromRight + 23) * panel.scale)} {Mathf.RoundToInt(BarHeight / 2 * panel.scale)}";      // also right while the bar is hidden
        return $"{At(2)} {At(1)} {At(0)}";
    }
}
