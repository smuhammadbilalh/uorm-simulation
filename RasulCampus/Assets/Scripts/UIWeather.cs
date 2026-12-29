using System;
using System.Reflection;
using UnityEngine;

/// Connects the settings page to Weather.Current by name, so this compiles and runs with or without that class.
/// Current may be an enum, a number (0 clear, 1 hazy, 2 rain) or a text.
public static class UIWeather
{
    public static readonly string[] Names = { "Clear", "Hazy", "Rain" };
    static readonly string[] keys = { "clear", "haz", "rain" };
    static bool looked; static PropertyInfo property; static FieldInfo field;

    static Type Kind
    {
        get
        {
            if (!looked)
            {
                looked = true; var t = typeof(UIWeather).Assembly.GetType("Weather"); const BindingFlags F = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                if (t != null) { property = t.GetProperty("Current", F); field = t.GetField("Current", F); if (property != null && (!property.CanWrite || !property.CanRead)) property = null; }
            }
            return property?.PropertyType ?? field?.FieldType;
        }
    }
    public static bool Available => Kind != null && (Kind.IsEnum || Kind == typeof(int) || Kind == typeof(string));

    public static int Get()
    {
        if (!Available) return 0;
        var v = property != null ? property.GetValue(null) : field.GetValue(null);
        return Kind == typeof(int) ? Mathf.Clamp((int)v, 0, 2) : Mathf.Max(0, Array.FindIndex(keys, k => (v?.ToString() ?? "").ToLowerInvariant().Contains(k)));
    }
    public static void Set(int i)
    {
        if (!Available) return;
        try
        {
            object v = i; if (Kind == typeof(string)) v = Names[i];
            else if (Kind.IsEnum) { var n = Array.Find(Enum.GetNames(Kind), x => x.ToLowerInvariant().Contains(keys[i])); if (n == null) return; v = Enum.Parse(Kind, n); }
            if (property != null) property.SetValue(null, v); else field.SetValue(null, v);
        }
        catch (Exception e) { Debug.LogWarning("Weather not changed: " + (e.InnerException ?? e).Message); }
    }
}
