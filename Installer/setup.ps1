# Packs an app folder into one setup program. Usage: setup.ps1 <app folder> <setup file>
param([string]$App,[string]$Out)
$ErrorActionPreference='Stop'; $s=$PSScriptRoot; $csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
@'
<?xml version="1.0" encoding="utf-8"?><assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1"><assemblyIdentity version="1.0.0.0" name="RasulCampusSetup"/><trustInfo xmlns="urn:schemas-microsoft-com:asm.v2"><security><requestedPrivileges xmlns="urn:schemas-microsoft-com:asm.v3"><requestedExecutionLevel level="asInvoker" uiAccess="false"/></requestedPrivileges></security></trustInfo><compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1"><application><supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}"/></application></compatibility><application xmlns="urn:schemas-microsoft-com:asm.v3"><windowsSettings><dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true</dpiAware></windowsSettings></application><dependency><dependentAssembly><assemblyIdentity type="win32" name="Microsoft.Windows.Common-Controls" version="6.0.0.0" processorArchitecture="*" publicKeyToken="6595b64144ccf1df" language="*"/></dependentAssembly></dependency></assembly>
'@ | Set-Content "$s\app.manifest" -Encoding utf8
& $csc /nologo /target:winexe /optimize+ "/out:$s\Uninstall.exe" "/win32icon:$s\app.ico" "/win32manifest:$s\app.manifest" "/resource:$s\app.ico,app.ico" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:Microsoft.CSharp.dll "$s\Setup.cs"
if ($LASTEXITCODE) { exit 1 }
if (-not $App) { 'setup program compiles'; exit }
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$App=(Resolve-Path $App).Path; $zip="$s\app.zip"; if (Test-Path $zip) { Remove-Item $zip }
$z=[IO.Compression.ZipFile]::Open($zip,'Create'); $n=0
Get-ChildItem $App -Recurse -File | Where-Object { $_.FullName -notmatch 'DoNotShip|BackUpThisFolder' } | ForEach-Object { $null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z,$_.FullName,$_.FullName.Substring($App.Length+1).Replace('\','/'),'Optimal'); $n++ }
$null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z,"$s\Uninstall.exe",'Uninstall.exe','Optimal'); $z.Dispose()
$o=[IO.File]::Create($Out); foreach ($f in "$s\Uninstall.exe",$zip) { $i=[IO.File]::OpenRead($f); $i.CopyTo($o); $i.Dispose() }
$t=[BitConverter]::GetBytes([long](Get-Item $zip).Length)+[Text.Encoding]::ASCII.GetBytes('RASULPK1'); $o.Write($t,0,16); $o.Dispose()
"packed $n files, setup $([math]::Round((Get-Item $Out).Length/1MB)) MB"
