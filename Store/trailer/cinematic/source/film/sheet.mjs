// node sheet.mjs <dir> <out.jpg> <width> <cols> shot...
import fs from 'node:fs';import path from 'node:path';import {execFileSync} from 'node:child_process';
const [d,o,w,c,...s]=process.argv.slice(2),W=process.env.LOCALAPPDATA+'/RasulFilm/film',f=s.flatMap(x=>fs.readdirSync(path.join(W,d)).filter(n=>n.startsWith(x+'-')&&/^\d+\.jpg$/.test(n.slice(x.length+1))).sort().map(n=>path.join(W,d,n)));
const L=path.join(W,'list.txt');fs.writeFileSync(L,f.map(x=>`file '${x.replaceAll('\\','/')}'`).join('\n'));
execFileSync(process.env.LOCALAPPDATA+'/Microsoft/WinGet/Links/ffmpeg.exe',['-v','error','-y','-r','1','-f','concat','-safe','0','-i',L,'-vf',`scale=${w}:-1,tile=${c}x${Math.ceil(f.length/c)}:padding=4`,'-frames:v','1',path.join(W,o)],{stdio:'inherit'});console.log(f.length);
