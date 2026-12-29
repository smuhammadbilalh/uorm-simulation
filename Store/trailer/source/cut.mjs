import {execFileSync} from 'node:child_process';
const FF=process.env.LOCALAPPDATA+'/Microsoft/WinGet/Links/ffmpeg.exe',BAR=240/130,F=b=>Math.round(b*BAR*30);
// [clip, start second, speed, first bar, last bar, caption, extra filter]; the music is 130 BPM, it lifts at bar 2 and opens up at bar 10
const T=[['gate',.9,1,0,2,'c1'],['drive',.2,1,2,4.5,'c2'],['walk',.3,1,4.5,6.5,'c3'],['in Lecture theatre',.1,1,6.5,8.25,'c4'],['in Abdur Rehman Multipurpose Hall',.1,1,8.25,10,'c5'],['overview',.2,1,10,12.5,'c6'],['garden',.5,1,12.5,14.5,'c7'],['day',0,8/((3.5)*BAR),14.5,18,'c8'],['rain',.6,1,18,20,'c9','eq=gamma=1.28:contrast=1.06'],['ui',0,1,20,22,'c10'],['night',.4,1,22,24,null],['end',0,1,24,27,null]];
const a=['-y','-v','error'],fc=[];let i=0;
T.forEach(([c,ss,sp,b0,b1,cap,x],k)=>{const n=F(b1)-F(b0),d=n/30;
 if(c==='ui'){a.push('-loop','1','-framerate','30','-t',String(d),'-i','ui weather.png');fc.push(`[${i++}:v]scale=3840:2160:flags=lanczos,zoompan=z='1.0+0.05*on/${n}':x='iw*0.12*(1-1/zoom)':y='ih*0.3*(1-1/zoom)':d=1:s=1920x1080:fps=30,setsar=1[v${k}]`)}
 else if(c==='end'){a.push('-loop','1','-framerate','30','-t',String(d),'-i','cards/end.png');fc.push(`[${i++}:v]scale=1920:1080,setsar=1,fade=t=in:st=0:d=0.5,fade=t=out:st=${d-.9}:d=0.85[v${k}]`)}
 else{a.push('-i',c+'.mp4');fc.push(`[${i++}:v]trim=start=${ss},setpts=(PTS-STARTPTS)/${sp},fps=30,trim=end_frame=${n},setpts=PTS-STARTPTS,setsar=1${x?','+x:''}${k===0?',fade=t=in:st=0:d=0.7':''}${c==='night'?`,fade=t=out:st=${d-.35}:d=0.35`:''}[v${k}]`)}
 if(cap){a.push('-loop','1','-framerate','30','-t',String(d),'-i',`cards/${cap}.png`);const s=c==='gate'?.9:.35;
  fc.push(`[${i++}:v]format=rgba,fade=t=in:st=${s}:d=0.45:alpha=1,fade=t=out:st=${d-.3}:d=0.28:alpha=1[c${k}]`,`[v${k}][c${k}]overlay=x=0:y='26*pow(1-min(1,max(0,(t-${s})/0.6)),3)':shortest=0:format=auto,trim=end_frame=${n}[o${k}]`)}else fc.push(`[v${k}]null[o${k}]`)});
const L=F(27)/30;fc.push(T.map((_,k)=>`[o${k}]`).join('')+`concat=n=${T.length}:v=1:a=0,format=yuv420p[v]`);
a.push('-ss',(0.02+6*BAR).toFixed(4),'-t',String(L),'-i','cat-walk.mp3');fc.push(`[${i}:a]aformat=sample_rates=48000:channel_layouts=stereo,afade=t=in:d=0.4,afade=t=out:st=${L-2.6}:d=2.5,loudnorm=I=-16:TP=-1.5:LRA=18,aresample=48000[a]`);
execFileSync(FF,[...a,'-filter_complex',fc.join(';'),'-map','[v]','-map','[a]','-r','30','-t',String(L),'-c:v','libx264','-preset','fast','-crf','17','-pix_fmt','yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-c:a','aac','-b:a','256k','-movflags','+faststart','../rasul-campus-trailer-1920x1080.mp4'],{stdio:'inherit'});console.log('ok',L,'s');
