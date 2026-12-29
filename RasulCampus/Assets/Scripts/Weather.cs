using System;
using UnityEngine;

public enum WeatherKind { Clear, Hazy, Rain }

/// The weather of the day. Set Weather.Current from anywhere: sky, light, haze, wet ground and rain follow within a few seconds.
[UnityEngine.Scripting.Preserve]
public static class Weather
{
    static WeatherKind current;
    /// Raised after the choice changes.
    public static event Action Changed;
    [UnityEngine.Scripting.Preserve]
    public static WeatherKind Current
    {
        get => current;
        set
        {
            if (current == value) return; current = value;
            if (Application.isPlaying) PlayerPrefs.SetInt("weather", (int)value); else Settle();
            Changed?.Invoke();
        }
    }

    /// Present state, each 0 to 1, moving towards the choice: cloud cover, haze, falling rain, water on the ground.
    public static float Cloud, Haze, Rain, Wet;
    static float CloudGoal => current == WeatherKind.Rain ? 1 : 0;
    static float HazeGoal => current == WeatherKind.Hazy ? 1 : current == WeatherKind.Rain ? .45f : 0;
    static float RainGoal => current == WeatherKind.Rain ? 1 : 0;

    /// Jumps straight to the chosen weather. Call DayNight.Apply() afterwards.
    public static void Settle() { Cloud = CloudGoal; Haze = HazeGoal; Rain = RainGoal; Wet = RainGoal; }

    /// One step towards the choice. True while something still changes. The ground dries more slowly than it gets wet.
    public static bool Step(float dt)
    {
        float a = Cloud, b = Haze, c = Rain, d = Wet;
        Cloud = Mathf.MoveTowards(Cloud, CloudGoal, dt / 4); Haze = Mathf.MoveTowards(Haze, HazeGoal, dt / 4);
        Rain = Mathf.MoveTowards(Rain, Cloud > .6f ? RainGoal : 0, dt / 3); Wet = Mathf.MoveTowards(Wet, RainGoal, RainGoal > Wet ? dt / 7 : dt / 25);
        return a != Cloud || b != Haze || c != Rain || d != Wet;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Begin() { Changed = null; current = (WeatherKind)Mathf.Clamp(PlayerPrefs.GetInt("weather", 0), 0, 2); Settle(); }
}
