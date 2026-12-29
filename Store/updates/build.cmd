@echo off
call "C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat" >nul
cd /d "%~dp0"
if not exist obj mkdir obj
cl /nologo /std:c++20 /O2 /MT /EHsc /LD /DUNICODE /Foobj\ campusstore.cpp /link /OUT:obj\campusstore.dll /IMPLIB:obj\campusstore.lib WindowsApp.lib
