using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// The first-start setup, and the choices of time and weather it shares with the settings page. The campus beside it shows each choice at once.
public partial class CampusUI
{
    // ---------- time and weather ----------

    static readonly string[] skyNames = { "Clear", "Hazy", "Rain", "Automatic" };
    static readonly string[] timeNames = { "Moving", "This computer", "Morning", "Midday", "Evening", "Night" };
    float clockLook; int savedHour = -1;

    void SetSky(int i) { GameSettings.Sky = i; if (i < 3) UIWeather.Set(i); else AutoWeather.Begin(); }
    /// 0 moves while playing, 1 follows the computer's clock, then the fixed times; -1 for a time set by hand.
    int TimeChoice() { if (GameSettings.TimeMode > 0) return 2 - GameSettings.TimeMode; int i = Array.FindIndex(times, x => Mathf.Abs(x.hour - dayNight.hour) < .01f); return i < 0 ? -1 : i + 2; }
    void ChooseTime(int i)
    {
        if (i < 2) { GameSettings.TimeMode = 2 - i; if (i == 1) FollowClock(); return; }
        GameSettings.TimeMode = 0; dayNight.hour = GameSettings.Hour = times[i - 2].hour;
    }
    void FollowClock() { var n = DateTime.Now; dayNight.hour = n.Hour + n.Minute / 60f; clockLook = 5; }

    void StepWorld(float dt)
    {
        if (testing) return;
        if (GameSettings.TimeMode == 1 && (clockLook -= dt) <= 0) FollowClock();
        if (InMenu || paused || photo || loadAt >= 0 || page != Page.None) return;
        if (GameSettings.TimeMode == 2)
        {   // half an hour a minute by day and an hour a minute at night: about 40 minutes for a whole day
            float h = dayNight.hour; h = Mathf.Repeat(h + dt / 60 * (h > 19.5f || h < 5 ? 1 : .5f), 24); dayNight.hour = GameSettings.Hour = h;
            if ((int)h != savedHour) { savedHour = (int)h; PlayerPrefs.SetFloat("hour", h); }
        }
        if (GameSettings.Sky == 3) { string s = AutoWeather.Step(dt, explorer.mode, explorer.Speed, dayNight.hour, Doorway.Inside); if (s != null) Say(s); }
    }

    // ---------- the setup ----------

    const int SetupSteps = 6;
    VisualElement setup, setupBox, setupDots; ScrollView setupBody; Button setupNext, setupBack; int setupAt = -1; bool setupWanted;
    bool SetupOpen => setupAt >= 0;

    void BuildSetup()
    {
        setup = Ui.Box(root, "fill setup", true); setupBox = Ui.Box(setup, "setup-box", true); Grain(setupBox); setupBody = Scroll(setupBox); setupBody.AddToClassList("setup-body");
        var foot = Ui.Box(setupBox, "setup-foot"); setupDots = Ui.Box(foot, "row grow"); for (int i = 0; i < SetupSteps; i++) Ui.Box(setupDots, "setup-dot");
        setupBack = Ui.Btn(foot, "Back", "btn setup-btn", () => { if (setupAt == 0) EndSetup(); else ShowSetup(setupAt - 1); }); setupNext = Ui.Btn(foot, "Next", "btn acc final setup-btn", () => { if (setupAt == SetupSteps - 1) EndSetup(); else ShowSetup(setupAt + 1); });
        setupAt = -1; Ui.Show(setup, false); setupWanted = !testing && PlayerPrefs.GetInt("welcomed", 0) == 0;
    }

    /// Opens by itself after the titles of the first start. Begins with what is recommended.
    void StepSetup()
    {
        if (!setupWanted || introAt >= 0 || loadAt >= 0 || page != Page.Home) return;
        setupWanted = false; SetSky(3); ChooseTime(0); GameSettings.Apply(); ShowSetup(0);
    }

    void ShowSetup(int step)
    {
        if (!InMenu) GoHome(); else if (page != Page.Home) Open(Page.Home);
        setupAt = step; Ui.Show(setup, true); shell.style.visibility = Visibility.Hidden; setupBody.scrollOffset = Vector2.zero; setupBody.Clear(); var b = setupBody;
        int n = 0; foreach (var d in setupDots.Children()) d.EnableInClassList("on", n++ == step);
        setupBack.text = step == 0 ? "Skip" : "Back"; setupNext.text = step == 0 ? "Set up" : step == SetupSteps - 1 ? "Start exploring" : "Next"; last = setupNext;
        void Title(string t, string note) { Ui.Text(b, t, "tt strong wrap"); Ui.Text(b, note, "t2 wrap setup-note"); } void Use() => GameSettings.Apply();
        switch (step)
        {
            case 0:
                CrestPicture(b, 132); Title("Welcome to the University of Rasul", "A few quick choices, then the campus is yours. You can change all of them later in Settings.");
                Point(b, "walk", "Four ways to explore", "Walk, drive, fly a drone or take the guided tour"); Point(b, "weather", "Living weather and daylight", "Sun, haze and rain, from morning to night");
                Point(b, "door", "Buildings you can enter", "See classrooms, the library and the multipurpose hall"); Point(b, "camera", "Photo mode and map", "Take pictures, or choose a place and follow the route"); break;
            case 1:
                Title("What time should it be?", "Lamps come on after dark."); Choices(b, new[] { ("swap", "Moves as you explore", "A whole day passes in about 40 minutes of play. Recommended"), ("screen", "Same as this computer", "Follows your own clock, day and night"), ("weather", "Morning", null), ("weather", "Midday", null), ("dusk", "Evening", null), ("moon", "Night", null) }, TimeChoice, i => { ChooseTime(i); Use(); }); break;
            case 2:
                Title("What weather would you like?", "The campus beside this shows your choice."); var order = new[] { 3, 0, 1, 2 };
                Choices(b, new[] { ("swap", "Automatic", "Changes with how you explore: rain after long walks, haze early and late, clear skies from the air. Recommended"), ("weather", "Clear", "Sunshine and sharp shadows"), ("haze", "Hazy", "Soft light, like a winter morning"), ("rain", "Rain", "Grey skies and wet roads") }, () => Array.IndexOf(order, GameSettings.Sky), i => { SetSky(order[i]); Use(); }); break;
            case 3:
                Title("How do you like to play?", "Choose what feels comfortable.");
                new UIToggle(SetupCard(b, "mouse", "Mouse look", "Move the mouse to look around. Hold Alt for the pointer"), () => GameSettings.MouseLook, on => { GameSettings.MouseLook = on; Use(); });
                new UISlider(SetupCard(b, "view", "Look sensitivity", null), .2f, 3, .1f, () => GameSettings.LookSensitivity, v => { GameSettings.LookSensitivity = v; Use(); }, v => v.ToString("0.0"));
                new UICombo(SetupCard(b, "touch", "On-screen controls", "Automatic shows them for touch"), () => showNames, () => GameSettings.OnScreen, i => { GameSettings.OnScreen = i; Use(); });
                new UICombo(SetupCard(b, "text", "Text and button size", null), () => sizeNames, () => GameSettings.MenuSize, i => { GameSettings.MenuSize = i; Use(); }); break;
            case 4:
                Title("Picture and sound", "If the campus does not move smoothly, choose Medium or Low.");
                Choices(b, new[] { ("screen", "High", "The full look, for most computers"), ("screen", "Medium", "Shorter shadows, a little faster"), ("screen", "Low", "Fastest, for older computers") }, () => 2 - GameSettings.Quality, i => { GameSettings.Quality = 2 - i; Use(); });
                new UISlider(SetupCard(b, "volume", "Volume", null), 0, 1, .05f, () => GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; Use(); }, v => Mathf.RoundToInt(v * 100).ToString());
                new UIToggle(SetupCard(b, "sounds", "Menu sounds", null), () => GameSettings.MenuSounds, on => { GameSettings.MenuSounds = on; Use(); }); break;
            default:
                Title("You are ready", "These choices are saved. Settings has more."); int t = TimeChoice();
                Point(b, "clock", "Time", t == 0 ? "Moves as you explore" : t == 1 ? "Same as this computer" : t < 0 ? Ui.Clock(dayNight.hour) : timeNames[t]); Point(b, "weather", "Weather", skyNames[GameSettings.Sky]); Point(b, "screen", "Quality", levels[GameSettings.Quality]);
                Ui.Text(b, "Good to know", "gh strong"); var keys = Ui.Box(b, "panel setup-keys"); string[] say = { "Move", "W A S D", "Look around", "Mouse", "Show the pointer", "Alt", "Pause and menu", "Esc", "Full screen", "F11" };
                for (int i = 0; i < say.Length; i += 2) { var l = Ui.Box(keys, i == 0 ? "key-line" : "key-line ruled"); Ui.Text(l, say[i], "grow"); Ui.Keys(l, say[i + 1]); }
                break;
        }
    }
    void EndSetup()
    {
        if (!SetupOpen) return;
        setupAt = -1; CloseFlyout(); Ui.Show(setup, false); shell.style.visibility = StyleKeyword.Null; PlayerPrefs.SetInt("welcomed", 1); GameSettings.Apply(); PlayerPrefs.Save(); Blur(); last = pages[Page.Home].first;
        if (page == Page.Home) { enter = 0; blurWanted = true; }
    }

    static VisualElement SetupCard(VisualElement parent, string icon, string name, string note) { var c = new UICard(icon, name, note); parent.Add(c); return c.side; }
    static void Point(VisualElement parent, string icon, string name, string note) { var r = Ui.Box(parent, "point"); r.Add(new UIIcon(icon, 20)); var w = Ui.Box(r, "point-words"); Ui.Text(w, name, "strong wrap"); Ui.Text(w, note, "t2 wrap"); }

    /// A list where one is chosen, with a round mark on the right.
    static void Choices(VisualElement parent, (string icon, string name, string note)[] all, Func<int> get, Action<int> set)
    {
        var rows = new List<Button>(); void Mark() { int on = get(); for (int i = 0; i < rows.Count; i++) rows[i].EnableInClassList("on", i == on); }
        for (int i = 0; i < all.Length; i++)
        {
            int k = i; var b = Ui.Btn(parent, "", "choice", () => { set(k); Mark(); }); b.Add(new UIIcon(all[i].icon, 20)); var w = Ui.Box(b, "point-words"); Ui.Text(w, all[i].name, "wrap"); if (all[i].note != null) Ui.Text(w, all[i].note, "cap t2 wrap");
            Ui.Box(Ui.Box(b, "radio"), "radio-dot"); rows.Add(b);
        }
        Mark();
    }
}
