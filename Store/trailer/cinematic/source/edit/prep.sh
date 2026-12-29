#!/bin/bash
# turns the filmed shots into numbered pictures for the edit
cd "$LOCALAPPDATA/RasulFilm/edit"; O=../film/out
G="eq=contrast=1.04:saturation=1.06"
one(){ rm -rf public/$1; mkdir -p public/$1; ffmpeg -v error -y -i $O/$1.mp4 -vf "$G" -q:v 2 -start_number 0 public/$1/%d.jpg; echo "$1 $(ls public/$1 | wc -l)"; }
lines(){ rm -rf public/lines; mkdir -p public/lines; ffmpeg -v error -y -i $O/rise.mp4 -vf "gblur=sigma=2.2,edgedetect=mode=wires:low=0.045:high=0.11,dilation,gblur=sigma=0.7,format=gray,geq=lum='min(255,lum(X,Y)*1.5)',format=rgb24,colorchannelmixer=rr=.80:gg=.90:bb=1" -t 7.4 -q:v 3 -start_number 0 public/lines/%d.jpg; echo "lines $(ls public/lines | wc -l)"; }
for s in "$@"; do if [ $s = lines ]; then lines & else one $s & fi; [ $(jobs -r | wc -l) -ge 3 ] && wait -n; done; wait
