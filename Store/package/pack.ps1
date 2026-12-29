# Packs the built app for the Microsoft Store: pack.ps1 -Name <Package/Identity/Name from Partner Center>
# The package is unsigned; the Store signs it.
param([string]$Name = 'MuhammadBilalTech.UniversityofRasulCampusExplorer', [string]$Title = 'University of Rasul Campus Explorer', [string]$App = "$PSScriptRoot\..\..\PublicApp new", [string]$Work = "$env:TEMP\rasul-msix")
$ErrorActionPreference = 'Stop'; Add-Type -AssemblyName System.Drawing
$kit = 'C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64'; $root = (Resolve-Path "$PSScriptRoot\..\..").Path
$version = ([regex]::Match((Get-Content "$root\RasulCampus\ProjectSettings\ProjectSettings.asset" -Raw), 'bundleVersion: (\S+)').Groups[1].Value + '.0.0.0').Split('.')[0..2] -join '.'; $version += '.0'
if (Test-Path $Work) { Remove-Item $Work -Recurse -Force }
$in = "$Work\in"; New-Item -ItemType Directory -Force "$in\Tiles", "$root\Store\packages" | Out-Null
robocopy $App $in /E /NFL /NDL /NJH /NJS /NP /XD '*DoNotShip*' '*BackUpThisFolder*' | Out-Null; if ($LASTEXITCODE -ge 8) { throw 'copy failed' }
$src = [Drawing.Image]::FromFile("$root\RasulCampus\Assets\Icon\icon_1024.png")
function New-Tile([string]$file, [int]$w, [int]$h, [double]$part) {
  $b = New-Object Drawing.Bitmap $w, $h; $g = [Drawing.Graphics]::FromImage($b); $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $s = [int]([Math]::Min($w, $h) * $part)
  $g.DrawImage($src, [int](($w - $s) / 2), [int](($h - $s) / 2), $s, $s); $g.Dispose(); $b.Save("$in\Tiles\$file.png"); $b.Dispose()
}
foreach ($s in 100, 200, 400) { $k = $s / 100
  New-Tile "StoreLogo.scale-$s" (50 * $k) (50 * $k) 1; New-Tile "Square44x44Logo.scale-$s" (44 * $k) (44 * $k) 1; New-Tile "Square71x71Logo.scale-$s" (71 * $k) (71 * $k) .8
  New-Tile "Square150x150Logo.scale-$s" (150 * $k) (150 * $k) .66; New-Tile "Square310x310Logo.scale-$s" (310 * $k) (310 * $k) .6; New-Tile "Wide310x150Logo.scale-$s" (310 * $k) (150 * $k) .72; New-Tile "SplashScreen.scale-$s" (620 * $k) (300 * $k) .6 }
foreach ($s in 16, 24, 32, 48, 256) { New-Tile "Square44x44Logo.targetsize-$s" $s $s 1; New-Tile "Square44x44Logo.targetsize-${s}_altform-unplated" $s $s 1; New-Tile "Square44x44Logo.targetsize-${s}_altform-lightunplated" $s $s 1 }
$src.Dispose()
(Get-Content "$PSScriptRoot\AppxManifest.xml" -Raw).Replace('@NAME@', $Name).Replace('@VERSION@', $version).Replace('@TITLE@', $Title) | Set-Content "$in\AppxManifest.xml" -Encoding utf8
# the index of the pictures, made from the Tiles folder only
$ErrorActionPreference = 'Continue'; $pri = "$Work\pri"; New-Item -ItemType Directory -Force $pri | Out-Null; Copy-Item "$in\Tiles" $pri -Recurse; Copy-Item "$in\AppxManifest.xml" $pri
& "$kit\makepri.exe" createconfig /cf "$Work\pri.xml" /dq en-US_scale-200 /pv 10.0.0 /o | Out-Null
$cfg = (Get-Content "$Work\pri.xml" -Raw) -replace '(?s)<packaging>.*?</packaging>', ''; Set-Content "$Work\pri.xml" $cfg -Encoding utf8
& "$kit\makepri.exe" new /pr $pri /cf "$Work\pri.xml" /mn "$in\AppxManifest.xml" /of "$in\resources.pri" /o | Select-Object -Last 1
$file = "$Work\RasulCampus_${version}_x64.msix"; & "$kit\makeappx.exe" pack /o /h SHA256 /d $in /p $file | Select-Object -Last 2; if ($LASTEXITCODE) { throw 'makeappx failed' }
Compress-Archive -Path $file -DestinationPath "$Work\up.zip" -CompressionLevel NoCompression -Force; $up = "$root\Store\packages\RasulCampus_$version.msixupload"; Move-Item "$Work\up.zip" $up -Force
"$up  $([Math]::Round((Get-Item $up).Length / 1MB)) MB, name $Name, version $version"
