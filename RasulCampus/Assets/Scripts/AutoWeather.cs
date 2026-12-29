using UnityEngine;

/// Chooses the weather from how the campus is being explored. Simple rules on this computer: nothing is looked up or sent anywhere.
/// Time counts only while playing. The first minutes stay clear; walking far brings rain sooner; from the air it stays clear for the view;
/// mornings and evenings are often hazy; going indoors brings the next change forward; rain stops and stays away if the computer is struggling.
public static class AutoWeather
{
    static float time, due, walked, sinceRain, frame, slow;
    static WeatherKind Now => Weather.Current;

    public static void Begin()
    {
        time = walked = slow = 0; sinceRain = 10000; frame = 1 / 60f; Weather.Current = WeatherKind.Clear;
        due = PlayerPrefs.GetInt("autoWeatherSeen", 0) == 0 ? 180 : 75;      // a first visit begins with a longer clear spell
    }

    /// Call every frame while playing. Returns a short message when the weather turns outdoors, otherwise null.
    public static string Step(float dt, Explorer.Mode mode, float speed, float hour, bool inside)
    {
        time += dt; if (Now != WeatherKind.Rain) sinceRain += dt; else sinceRain = 0; if (mode == Explorer.Mode.Walk && !inside) walked += speed * dt;
        frame = Mathf.Lerp(frame, Mathf.Min(Time.unscaledDeltaTime, .2f), .02f); slow = frame > 1 / 32f ? slow + dt : 0; bool struggling = slow > 6;
        bool high = mode is Explorer.Mode.Drone or Explorer.Mode.Tour, stop = Now == WeatherKind.Rain && struggling;
        if (!stop && time < due * (inside ? .6f : 1)) return null;

        var next = stop ? WeatherKind.Clear : Choose(Now, hour, walked, high, struggling || sinceRain < 600, Random.value);
        due = next == WeatherKind.Rain ? Random.Range(120f, 200f) : next == WeatherKind.Hazy ? Random.Range(160f, 280f) : Random.Range(240f, 420f);
        time = 0; if (walked > 0) walked = 0; PlayerPrefs.SetInt("autoWeatherSeen", 1); if (next == Now) return null;
        Weather.Current = next; return inside ? null : next switch { WeatherKind.Rain => "Rain is on the way", WeatherKind.Hazy => "Haze is settling over the campus", _ => "The sky is clearing" };
    }

    /// The rules by themselves: each kind gets a weight, and `dice` (0 to 1) picks one.
    public static WeatherKind Choose(WeatherKind now, float hour, float walked, bool high, bool noRain, float dice)
    {
        float clear = 4, hazy = 2, rain = 1.5f;
        if (hour is > 5 and < 9 or > 17 and < 19.5f) hazy += 3;
        if (walked > 250) rain += 2.5f; else if (walked < 60) rain -= 1;
        if (high) { clear += 4; hazy *= .5f; rain = 0; }
        if (noRain) rain = 0;
        if (now == WeatherKind.Clear && !high) clear = 0; else if (now == WeatherKind.Hazy) hazy = 0; else if (now == WeatherKind.Rain) rain = 0;
        float at = Mathf.Clamp01(dice) * (clear + hazy + rain); return at < clear ? WeatherKind.Clear : at < clear + hazy ? WeatherKind.Hazy : rain > 0 ? WeatherKind.Rain : hazy > 0 ? WeatherKind.Hazy : WeatherKind.Clear;
    }
}
