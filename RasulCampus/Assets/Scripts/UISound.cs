using System;
using UnityEngine;

/// Quiet menu sounds, made in code.
public static class UISound
{
    static AudioSource source; static AudioClip tick, press, page, shutter, arrive; static float last;

    public static void Tick() { if (Time.unscaledTime - last < .045f) return; Play(ref tick, .05f, (t, k) => Mathf.Sin(t * 6.283f * 1900) * Mathf.Exp(-t * 120) * .5f, .22f); }
    public static void Press() => Play(ref press, .12f, (t, k) => (Mathf.Sin(t * 6.283f * 620) + .5f * Mathf.Sin(t * 6.283f * 930)) * Mathf.Exp(-t * 42) * .5f, .34f);
    public static void Page() => Play(ref page, .24f, (t, k) => k * Mathf.Sin(Mathf.PI * t / .24f) * .6f, .16f);
    public static void Shutter() => Play(ref shutter, .16f, (t, k) => k * (Mathf.Exp(-t * 90) + (t > .075f ? Mathf.Exp(-(t - .075f) * 80) : 0)), .5f);
    public static void Arrive() => Play(ref arrive, .7f, (t, k) => (Mathf.Sin(t * 6.283f * 659) * Mathf.Exp(-t * 6) + (t > .14f ? Mathf.Sin((t - .14f) * 6.283f * 988) * Mathf.Exp(-(t - .14f) * 6) : 0)) * .4f, .4f);

    /// wave gets the time in seconds and soft noise.
    static void Play(ref AudioClip clip, float seconds, Func<float, float, float> wave, float volume)
    {
        if (!GameSettings.MenuSounds) return;
        last = Time.unscaledTime;
        if (!source)
        {
            var o = new GameObject("Menu sounds"); UnityEngine.Object.DontDestroyOnLoad(o); source = o.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 0; source.ignoreListenerPause = true; source.bypassReverbZones = true;
        }
        if (!clip)
        {
            const int Rate = 44100; int n = (int)(seconds * Rate); var a = new float[n]; var r = new System.Random(5); float soft = 0;
            for (int i = 0; i < n; i++) { soft += ((float)r.NextDouble() * 2 - 1 - soft) * .22f; a[i] = Mathf.Clamp(wave(i / (float)Rate, soft) * Mathf.Min(1, (n - i) / 200f), -1, 1); }
            clip = AudioClip.Create("Menu sound", n, 1, Rate, false); clip.SetData(a, 0);
        }
        source.PlayOneShot(clip, volume);
    }
}
