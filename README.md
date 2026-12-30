# Rasul Campus Explorer

Explore the University of Rasul campus in Mandi Bahauddin, Pakistan, in 3D. Walk the grounds, drive through the main gate, fly a drone or take the guided tour, by day or night, in sun, haze or rain.

![The main gate](Store/screenshots/01-main-gate.png)

| | |
|---|---|
| ![Drone view of the garden](Store/screenshots/02-drone.png) | ![Driving](Store/screenshots/04-drive.png) |
| ![The multipurpose hall](Store/screenshots/05-multipurpose-hall.png) | ![The garden at night](Store/screenshots/09-night.png) |

Made with Unity 6 and C#. Almost everything on the campus is built by code, so you can change a building by changing a script.

## What is in it

- Four ways to explore: on foot, by car, by drone, or on a guided tour
- The main gate, fountain garden, academic blocks, Administration Block, sports area and old campus
- Rooms to walk into: lobby, classroom, computer lab, lecture theatre, library, auditorium and the Abdur Rehman Multipurpose Hall
- Students, traffic, birds, a moving sun, weather, a map with routes, and photo mode
- No account, no ads and no tracking. The Windows app goes online only to check the Microsoft Store for updates.

This is a model for exploring. Rooms, distances and details can differ from the real campus.

## Open it in Unity

You need Windows 10 or 11, [Git](https://git-scm.com), [Unity Hub](https://unity.com/download), and Unity **6000.3.31f1**.

```
git clone https://github.com/smuhammadbilalh/uorm-simulation.git
```

1. In Unity Hub choose **Add project from disk** and pick the `RasulCampus` folder inside the clone.
2. Open it. The first time takes a while, because Unity imports every asset.
3. Open `Assets/Scenes/Campus.unity` and press Play.

To build the Windows or Android app, see [docs/BUILDING.md](docs/BUILDING.md).

## Controls

| On foot | | Driving | | Drone | |
|---|---|---|---|---|---|
| Walk | W A S D | Go and steer | W A S D | Fly | W A S D |
| Run | Shift | Handbrake | Space | Up, down | E, Q |
| Jump | Space | Horn | H | Faster | Shift |
| Get in a car | F | Get out | F | Look around | Mouse |

Everywhere: **V** changes the view, **M** opens the map, **P** opens photo mode, **Alt** shows the pointer, **Esc** pauses and **F11** switches full screen. On a touch screen, controls appear on the screen.

## Find your way around

| Folder | What it holds |
|---|---|
| `RasulCampus/` | The Unity project |
| `BlenderSource/` | Python scripts that make the custom models |
| `Installer/` | The Windows setup program |
| `Store/` | Microsoft Store listing, pictures, packaging and update code |
| `Previews/` | Pictures of the campus and the app |
| `docs/` | Handbooks |
| `tools/` | The check that runs on every pull request |

| Handbook | Read it to |
|---|---|
| [Building](docs/BUILDING.md) | build and test the app |
| [Architecture](docs/ARCHITECTURE.md) | learn how the code fits together |
| [Assets](docs/ASSETS.md) | see where pictures and models come from, and add your own |
| [Privacy](docs/PRIVACY.md) | see what the app does with your data (nothing) |
| [Contributing](CONTRIBUTING.md) | send a change |
| [AGENTS.md](AGENTS.md) | work on the project with an AI assistant |
| [Security](SECURITY.md) | report a security problem privately |

## Licence

The code and the original models are under the [Apache License 2.0](LICENSE). You may use, change and share them if you keep the licence and the [NOTICE](NOTICE) file.

The university's name and crest, the Vice Chancellor's photo and message, and the developer's photo are **not** covered. Replace them in your own version. [NOTICE](NOTICE) lists the files.

Developed by [Muhammad Bilal](https://www.linkedin.com/in/muhammadbilaltech).
