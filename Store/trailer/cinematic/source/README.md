# Rasul Campus Explorer: cinematic trailer

71 s, 154 beats at 129.96 BPM. Music: Cat Walk by Arulo (Mixkit Stock Music Free License). Six transition sounds are Mixkit too; every other sound is made by `edit/sound.py`.

- `camera/Cinema.cs`: the film camera. `film/build.sh` compiles it into a COPY of the built app (never the published one). That copy needs the full, untrimmed Unity, URP and Mono libraries in its Managed folder.
- `film/shots.mjs`: every shot (camera keys, time of day, weather, 3D words). `film/letters.py` makes the words in Blender. `film/shoot.sh <folder> 0 <shots>` films them; a number instead of 0 takes that many test pictures.
- `film/out`: the filmed shots, without titles.
- `edit`: titles and effects (Remotion, `src/index.jsx`). `prep.sh` cuts the shots into pictures, `render.mjs` renders, `sound.py` mixes, `finish.sh` joins.

Working folder: `%LOCALAPPDATA%\RasulFilm`.
