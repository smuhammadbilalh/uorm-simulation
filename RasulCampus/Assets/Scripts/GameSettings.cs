using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Player settings, kept between visits.
public static class GameSettings
{
    public static float LookSensitivity = 1, FieldOfView = 62, MasterVolume = .8f;
    public static bool InvertY;
    /// The mouse turns the view without holding a button.
    public static bool MouseLook = true;
    /// 0 low, 1 medium, 2 high. High is the look the campus was built with.
    public static int Quality = 2;
    public static bool VSync = true, ShowFps, MenuSounds = true;
    /// On-screen controls: 0 automatic (touch, Alt held, or mouse look off), 1 always, 2 never.
    public static int OnScreen;
    /// Size of the on-screen controls: 0 small, 1 medium, 2 large.
    public static int ControlSize = 1;
    /// Size of text and buttons: 0 automatic, 1 to 5 for 100% to 200%.
    public static int MenuSize;
    /// 0 clear, 1 hazy, 2 rain, 3 automatic (AutoWeather).
    public static int Sky = 3;
    /// 0 stays at Hour, 1 follows the computer's clock, 2 moves on while playing.
    public static int TimeMode = 2;
    /// Chosen time of day, or below 0 for the scene's own time.
    public static float Hour = -1;

    // working copy of the render settings, so the project's own asset is never written to
    static UniversalRenderPipelineAsset copy;
    static RenderPipelineAsset ownPipeline; static int ownVSync; static float ownLod;

    static void Defaults()
    {
        LookSensitivity = 1; FieldOfView = 62; MasterVolume = .8f; InvertY = false; MouseLook = true;
        Quality = 2; VSync = true; ShowFps = false; OnScreen = 0; ControlSize = 1; MenuSize = 0; MenuSounds = true; Hour = -1; Sky = 3; TimeMode = 2;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Begin()
    {
        Load();

        ownPipeline = QualitySettings.renderPipeline; ownVSync = QualitySettings.vSyncCount; ownLod = QualitySettings.lodBias; copy = null;
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
        { copy = Object.Instantiate(asset); copy.name = "Render settings in use"; copy.hideFlags = HideFlags.HideAndDontSave; QualitySettings.renderPipeline = copy; }
        Application.quitting -= End; Application.quitting += End; Use();
    }

    /// Reads every setting as it was last saved.
    public static void Load()
    {
        Defaults();
        LookSensitivity = PlayerPrefs.GetFloat("look", LookSensitivity); FieldOfView = PlayerPrefs.GetFloat("fov", FieldOfView); MasterVolume = PlayerPrefs.GetFloat("volume", MasterVolume); Hour = PlayerPrefs.GetFloat("hour", Hour);
        Quality = Mathf.Clamp(PlayerPrefs.GetInt("quality", Quality), 0, 2);
        InvertY = Flag("invertY", InvertY); MouseLook = Flag("mouseLook", MouseLook); VSync = Flag("vsync", VSync); ShowFps = Flag("fps", ShowFps); MenuSounds = Flag("menuSounds", MenuSounds); Sky = Mathf.Clamp(PlayerPrefs.GetInt("sky", Sky), 0, 3); TimeMode = Mathf.Clamp(PlayerPrefs.GetInt("timeMode", Hour >= 0 ? 0 : TimeMode), 0, 2);
        OnScreen = Mathf.Clamp(PlayerPrefs.GetInt("onScreen", Flag("buttons", true) ? 0 : 2), 0, 2); ControlSize = Mathf.Clamp(PlayerPrefs.GetInt("controlSize", ControlSize), 0, 2); MenuSize = Mathf.Clamp(PlayerPrefs.GetInt("menuSize", MenuSize), 0, 5);
    }
    static bool Flag(string key, bool other) => PlayerPrefs.GetInt(key, other ? 1 : 0) == 1;

    /// Gives the editor its own settings back when play stops.
    static void End()
    {
        Application.quitting -= End; PlayerPrefs.Save();
        if (!Application.isEditor) return;
        QualitySettings.renderPipeline = ownPipeline; QualitySettings.vSyncCount = ownVSync; QualitySettings.lodBias = ownLod; AudioListener.volume = 1; AudioListener.pause = false;
        if (copy) Object.DestroyImmediate(copy);
    }

    static void Use()
    {
        if (copy)
        {
            // cascade count and shadow kind stay as built: other values may be missing from the built app
            copy.renderScale = Quality == 0 ? .7f : Quality == 1 ? .85f : 1;
            copy.shadowDistance = Quality == 0 ? 60 : Quality == 1 ? 110 : 170;
            copy.msaaSampleCount = Quality == 0 ? 1 : 2;
        }
        QualitySettings.lodBias = Quality == 0 ? .7f : Quality == 1 ? 1.25f : 2;
        QualitySettings.vSyncCount = VSync ? 1 : 0; AudioListener.volume = MasterVolume;
    }

    /// Puts changed settings to work and remembers them.
    public static void Apply()
    {
        Use();
        PlayerPrefs.SetFloat("look", LookSensitivity); PlayerPrefs.SetFloat("fov", FieldOfView); PlayerPrefs.SetFloat("volume", MasterVolume); PlayerPrefs.SetFloat("hour", Hour); PlayerPrefs.SetInt("timeMode", TimeMode);
        PlayerPrefs.SetInt("quality", Quality); PlayerPrefs.SetInt("invertY", InvertY ? 1 : 0); PlayerPrefs.SetInt("mouseLook", MouseLook ? 1 : 0); PlayerPrefs.SetInt("vsync", VSync ? 1 : 0); PlayerPrefs.SetInt("fps", ShowFps ? 1 : 0); PlayerPrefs.SetInt("onScreen", OnScreen); PlayerPrefs.SetInt("controlSize", ControlSize); PlayerPrefs.SetInt("menuSize", MenuSize); PlayerPrefs.SetInt("menuSounds", MenuSounds ? 1 : 0); PlayerPrefs.SetInt("sky", Sky);
    }
    public static void Reset() { Defaults(); Apply(); }
}
