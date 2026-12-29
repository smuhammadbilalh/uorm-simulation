# Contributing

Thank you for helping. Fixes, new details, better performance, translations and clearer documents are all welcome.

## Send a change

1. For anything large, open an issue first so we can agree on the idea.
2. Fork the repository and make a branch from `main`.
3. Make one kind of change per pull request.
4. Test it in Unity. If you changed a builder, rebuild the campus and commit the generated files with it. See [docs/BUILDING.md](docs/BUILDING.md).
5. Run `bash tools/check.sh` in Git Bash.
6. Open a pull request, say what changed and how you tested it, and add a picture if it can be seen.

Nobody pushes straight to `main`. Every change goes through a pull request, and the maintainer reviews it before it is merged.

## Rules

- **Public things only.** Never add camera feeds, camera positions, network details, security plans, or information about students and staff.
- **Edit builders, not the scene.** Rebuilding the campus replaces `Campus.unity` and `Assets/Generated`.
- **No secrets.** No passwords, keys, signing files or personal data.
- **Only material you may share.** See [docs/ASSETS.md](docs/ASSETS.md).
- **Leave the Vice Chancellor's message as it is.** It is quoted word for word.
- **Same Unity version.** Don't upgrade the project in the same pull request as another change.

## Code style

Follow the file you are in. The code is compact, uses plain names, and starts each class with a short `///` comment that says what it is for. Comments explain why, not what. Text shown to visitors is short, plain English.

## AI assistants

You may use them. Give the assistant [AGENTS.md](AGENTS.md), read everything it writes, and test it yourself. You are responsible for what you send.

## Licence of your work

By sending a contribution you agree that it is licensed under the [Apache License 2.0](LICENSE), as section 5 of the licence says.
