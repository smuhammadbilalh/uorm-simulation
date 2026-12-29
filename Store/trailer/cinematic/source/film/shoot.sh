#!/bin/bash
# shoot.sh <out> <grab: 0 = film> <shot,shot> [-dump x]
W="$LOCALAPPDATA/RasulFilm"; cd "$W"; o=$1;g=$2;n=$3;shift 3
timeout 1500 ./app/RasulCampus.exe -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -popupwindow -cine "$(cygpath -w "$W/film/shots.json")" -out "$(cygpath -w "$W/film/$o")" -ffmpeg "$(cygpath -w "$LOCALAPPDATA/Microsoft/WinGet/Links/ffmpeg.exe")" -grab $g -only $n -logFile "$(cygpath -w "$W/$o.log")" "$@"
grep -E "^CINE|^ROOM|^RISE|Exception|  at Cinema|Error" "$W/$o.log" | head -40
