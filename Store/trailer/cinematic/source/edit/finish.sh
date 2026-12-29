#!/bin/bash
# joins picture and sound, and makes the WhatsApp copy
cd "$LOCALAPPDATA/RasulFilm/edit"; mkdir -p out
for p in "mix rasul-campus-cinematic-1920x1080" "mix-nomusic rasul-campus-cinematic-no-music"; do set -- $p
ffmpeg -v error -y -i video.mp4 -i audio/$1.wav -map 0:v -map 1:a -c:v copy -af "volume=1.6dB,alimiter=limit=0.84:level=0,aresample=48000" -c:a aac -b:a 256k -movflags +faststart -shortest out/$2.mp4; done
ffmpeg -v error -y -i out/rasul-campus-cinematic-1920x1080.mp4 -vf scale=1280:-2 -c:v libx264 -preset slow -b:v 3000k -maxrate 4200k -bufsize 6000k -c:a aac -b:a 128k -movflags +faststart out/rasul-campus-cinematic-whatsapp.mp4
for f in out/*.mp4; do echo "$f $(ffprobe -v error -show_entries format=duration,size -of csv=p=0 "$f")"; done; ffmpeg -hide_banner -i out/rasul-campus-cinematic-1920x1080.mp4 -af ebur128=peak=true -f null - 2>&1 | grep -E "    I:|Peak:"
