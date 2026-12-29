#!/bin/bash
# compiles the film camera and adds it to the COPY of the app in RasulFilm/app
W="$LOCALAPPDATA/RasulFilm"; cd "$W/cam"; M=../app/RasulCampus_Data/Managed; rm -f $M/Cinema.dll
{ echo '-nologo -target:library -langversion:latest -nostdlib+ -noconfig -optimize+ -define:CAMPUS_TRAILER -nowarn:1701,1702 -out:Cinema.dll'; for f in $M/*.dll; do echo "-r:$(cygpath -m "$f")"; done; echo Cinema.cs; } > args.rsp
rm -f Cinema.dll; dotnet "C:/Program Files/dotnet/sdk/11.0.100/Roslyn/bincore/csc.dll" @args.rsp 2>&1 | cut -c1-240 | head -40
[ -f Cinema.dll ] && cp Cinema.dll $M/ && node -e "
const fs=require('fs'),d='../app/RasulCampus_Data/';let a=JSON.parse(fs.readFileSync(d+'ScriptingAssemblies.json'));if(!a.names.includes('Cinema.dll')){a.names.push('Cinema.dll');a.types.push(16);fs.writeFileSync(d+'ScriptingAssemblies.json',JSON.stringify(a))}
let r=JSON.parse(fs.readFileSync(d+'RuntimeInitializeOnLoads.json'));if(!r.root.some(x=>x.className==='Cinema')){for(const [m,l] of [['Aside',1],['Begin',0]])r.root.push({assemblyName:'Cinema',nameSpace:'',className:'Cinema',methodName:m,loadTypes:l,isUnityClass:false});fs.writeFileSync(d+'RuntimeInitializeOnLoads.json',JSON.stringify(r))}console.log('added')"
