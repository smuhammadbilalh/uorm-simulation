using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// Builds the Android test app: the same campus, landscape, signed with the debug key. Run with -buildTarget Android.
public static class AndroidBuild
{
    /// The picture Android shows from the tap on the icon until the first frame. Its edges have the splash background colour (1F1F20), so it fits any screen shape.
    static void Splash()
    {
        const string path = "Assets/Icon/android_splash.png"; AssetDatabase.ImportAsset(path);
        var import = (TextureImporter)AssetImporter.GetAtPath(path); import.mipmapEnabled = false; import.npotScale = TextureImporterNPOTScale.None; import.maxTextureSize = 4096; import.textureCompression = TextureImporterCompression.Uncompressed; import.SaveAndReimport();
        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        settings.FindProperty("androidSplashScreen").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(path); settings.ApplyModifiedPropertiesWithoutUndo();
        PlayerSettings.Android.splashScreenScale = AndroidSplashScreenScale.ScaleToFit;
    }

    public static void Apk()
    {
        var at = NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(at, "com.eepit.rasulcampus");
        PlayerSettings.SetScriptingBackend(at, ScriptingImplementation.IL2CPP); PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetManagedStrippingLevel(at, ManagedStrippingLevel.Low);
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation; PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true; PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/icon_256.png"); if (icon) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        Splash();
        EditorUserBuildSettings.buildAppBundle = false; AssetDatabase.SaveAssets();
        System.IO.Directory.CreateDirectory("../Android");
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/Campus.unity" }, locationPathName = "../Android/RasulCampus.apk", target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.CompressWithLz4 }).summary;
        Debug.Log($"APK {r.result} errors {r.totalErrors} size {r.totalSize / 1048576} MB"); if (r.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
