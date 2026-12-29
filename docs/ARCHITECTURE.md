# How the project fits together

There are two kinds of code:

- **Builders** in `RasulCampus/Assets/Editor` run in the Unity editor. They make the campus: ground, buildings, rooms, trees, people and traffic.
- **The app** in `RasulCampus/Assets/Scripts` runs when someone explores the campus.

```
BlenderSource/*.py ──> Assets/Models ──┐
Assets/Textures (photos) ──────────────┼──> Assets/Editor builders ──> Assets/Generated + Campus.unity ──> Assets/Scripts at run time
```

## Builders

`CampusBuilder.Build()` runs everything in order and saves the scene. The order matters: planting and ground paint look at what was built before them.

| Files | What they make |
|---|---|
| `CampusBuilder`, `Assemble` | The whole scene, the order of the steps, the gate, garden, academic and administration blocks |
| `Kit` | The mesh and material helper that every builder uses |
| `Grounds*` | Side roads, open ground, boundary wall and sports courts |
| `OldCampus*` | The historic part of the campus |
| `Interior*` | Rooms. They stand 200 m below their building and are reached through a `Doorway` |
| `Look*` | Ground, light, sky, plants, surfaces and small details |
| `CarFactory`, `TrafficFactory`, `PersonFactory`, `LifeBuilder` | Cars, traffic, people, birds and animals |
| `DeveloperBoards`, `Crest` | The entrance board, flags, billboard and crest |
| `Shots`, `AndroidBuild` | Commands that take pictures and build the apps |

Units are metres. `CampusBuilder.W(x, y)` turns a point on the campus plan into a place in the world.

## The app

| Files | What they do |
|---|---|
| `Explorer` | The visitor: on foot, driving, flying or on the tour |
| `GameInput` | Every control. Keyboard, mouse and touch all go through here |
| `GameSettings`, `LookQuality` | Saved settings and picture quality |
| `CampusUI*`, `UI*` | The interface, made with UI Toolkit. Its looks are in `Assets/UI/CampusUI.uss` |
| `DayNight`, `Weather*`, `AutoWeather` | Sun, sky, lamps, rain and haze |
| `Crowd`, `Person`, `Traffic`, `CarController`, `Birds` | Everything that moves |
| `Doorway`, `Place` | Doors to rooms, and named places |
| `Ambience`, `UISound` | Sounds, all made in code |
| `StoreUpdates` | Asks the Microsoft Store for updates, on Windows only |
| `SelfTest` | Runs with `-selftest <folder>` |
| `Trailer` | Films the trailer. Compiled only with `CAMPUS_TRAILER` |

## Common changes

| To change | Edit | Rebuild the campus? |
|---|---|---|
| A building, road or tree | A builder in `Assets/Editor` | Yes |
| A room | An `Interior*` file | Yes |
| A menu or button | `CampusUI*.cs` and `CampusUI.uss` | No |
| A key or touch control | `GameInput.cs`, and `keyTable` in `CampusUIPages.cs` | No |
| Weather or time of day | `Weather.cs`, `WeatherView.cs`, `DayNight.cs` | No |
| How people or cars move | `Crowd.cs`, `Person.cs`, `Traffic.cs` | No |
| Text about the university | `Assets/Resources` | Only if it also appears on a board |
