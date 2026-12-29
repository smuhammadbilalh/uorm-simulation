# Guide for AI assistants

Rasul Campus Explorer: a public 3D model of the University of Rasul campus. Unity 6000.3.31f1, C#, URP, UI Toolkit, for Windows and (as a test) Android. People should read [README.md](README.md) first.

## Before you change anything

- Read [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) to find the right file. It has a table of common changes.
- Read the whole file you will edit, and match its style.

## Rules

1. **Never hand-edit `RasulCampus/Assets/Generated` or `Assets/Scenes/Campus.unity`.** `CampusBuilder.Build()` deletes and remakes them. Change the builder in `Assets/Editor` and rebuild.
2. **Keep every `.meta` file with its asset.** Move, rename and delete them together. Never invent or change a `guid`.
3. **Send all input through `GameInput`.** Don't read `Input` in new places. A second finger must not count as a mouse button.
4. **Editor code stays in `Assets/Editor`.** Code in `Assets/Scripts` must compile without `UnityEditor`.
5. **Don't add packages, services, analytics or network calls** unless the person asks for it. The app works offline.
6. **Public app only.** Never add camera feeds, camera positions, face recognition, security details, or student and staff data.
7. **Don't change the Vice Chancellor's message or use the crest in new ways.** See [NOTICE](NOTICE).
8. **No secrets, audio, video, app builds or files over 25 MB** in the repository.
9. **Don't upgrade Unity or change project settings** as a side effect.
10. **Never push to `main`.** Work on a branch and open a pull request.

## Conventions

- Units are metres. In the world, y is up. `CampusBuilder.W(x, y)` converts a point on the campus plan.
- Builders use `Kit` for meshes and materials, and a fixed random seed so that every build is the same.
- Generated models and furniture face +Z.
- Interface looks belong in `Assets/UI/CampusUI.uss`, and helpers in `UIParts.cs`. The style follows Windows 11.
- Code is compact. Each class starts with a `///` comment that says what it is for.
- Text shown to visitors is short, plain English, and never promises something the app doesn't have.

## Check your work

| Check | How |
|---|---|
| Repository rules | `bash tools/check.sh` |
| Code compiles | A batch build from [docs/BUILDING.md](docs/BUILDING.md), then search the log for `error CS` |
| Campus rebuilds | Look for `CAMPUS BUILT` in the log |
| App works | Run the built app with `-selftest <folder>` and look for `TEST … FAIL` |

- Unity can't open a project that is already open in the editor. Ask the person to close it; don't end their Unity process.
- Building, rebuilding and first import are slow and use a lot of memory. Say so before you start, and run one at a time.
- Rebuilding changes many generated files. Commit them only if a builder, model or texture changed.
- Say plainly what you tested and what you could not test.
