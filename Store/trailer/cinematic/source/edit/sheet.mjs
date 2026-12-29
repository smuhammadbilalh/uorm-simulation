// node sheet.mjs <out> <cols> <beat...>: stills in order
import fs from 'node:fs';import {execFileSync} from 'node:child_process';const [o,c,...b]=process.argv.slice(2);const F=30*60/129.96;
fs.writeFileSync('chk/l.txt',b.map(x=>`file 'Trailer-${Math.round(+x*F)}.jpg'`).join('\n'));
execFileSync(process.env.LOCALAPPDATA+'/Microsoft/WinGet/Links/ffmpeg.exe',['-v','error','-y','-r','1','-f','concat','-safe','0','-i','chk/l.txt','-vf',`scale=800:-1,tile=${c}x${Math.ceil(b.length/c)}:padding=4`,'-frames:v','1',o]);
