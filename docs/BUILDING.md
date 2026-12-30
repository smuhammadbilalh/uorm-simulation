# Building and testing

Run these commands in PowerShell from the top folder of the repository. Close the project in the Unity editor first: Unity can't open the same project twice. If a command stops with a licence error, open Unity Hub, sign in, and try again.

```powershell
$unity = "C:\Program Files\Unity\Hub\Editor\6000.3.31f1\Editor\Unity.exe"
```

## Windows app

```powershell
& $unity -batchmode -quit -projectPath RasulCampus -buildTarget Win64 -executeMethod Shots.Player -logFile build.log | Out-Null
```

The app appears in `PublicApp new\RasulCampus.exe`. Look for `PLAYER Succeeded` in `build.log`.

## Android app

In Unity Hub, add these modules to Unity 6000.3.31f1: Android Build Support, Android SDK & NDK Tools, and OpenJDK.

```powershell
& $unity -batchmode -quit -projectPath RasulCampus -buildTarget Android -executeMethod AndroidBuild.Apk -logFile build.log | Out-Null
```

The app appears in `Android\RasulCampus.apk`. Look for `APK Succeeded` in the log. For Google Play, use `AndroidBuild.Bundle` instead: it makes `RasulCampus.aab`, which the publisher signs with the upload key. The first build can take an hour. It is a test build for 64-bit phones, signed with a debug key, so it can't go to Google Play as it is. It has not been tuned for speed on phones.

## Rebuild the campus

The scene is made by code. After changing a builder script in `Assets/Editor`, choose **Rasul > Build campus** in Unity, or run:

```powershell
& $unity -batchmode -quit -projectPath RasulCampus -executeMethod CampusBuilder.Build -logFile build.log | Out-Null
```

This deletes and remakes `Assets/Generated` and `Assets/Scenes/Campus.unity`. **Anything changed by hand in the scene is lost.** Look for `CAMPUS BUILT` in the log.

`Shots.BuildAndShoot` does the same and then takes new pictures into `Previews/`. Leave out `-nographics`: drawing needs the graphics card.

## Test the app

The built app can test itself. It opens every page, place, mode and room, saves pictures and closes:

```powershell
& "PublicApp new\RasulCampus.exe" -selftest "$PWD\selftest" -logFile "$PWD\selftest\player.log"
```

Search the log for `TEST` lines. Each ends in PASS or FAIL.

Before a pull request, also run the repository check in Git Bash:

```bash
bash tools/check.sh
```

## Blender models

You only need this to change a custom model. The first lines of each script in `BlenderSource/` show its command. For example:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --factory-startup --python BlenderSource\make_car.py -- RasulCampus\Assets\Models
```

Rebuild the campus afterwards.

## Setup program and Store package

- `Installer\setup.ps1 "<app folder>" "<setup file>"` packs a built app into one setup file. It is not code-signed, so Windows may show a warning.
- `Store\package\pack.ps1` makes the Microsoft Store package. It needs the Windows SDK. Only the publisher can send it to the Store.
- `Store\updates\build.cmd` builds `campusstore.dll`, which checks the Store for updates. It needs Visual Studio with C++. Copy the result to `RasulCampus\Assets\Plugins\x86_64`.
