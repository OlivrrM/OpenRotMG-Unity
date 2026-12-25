param([string]$Source="Supplied\openrotmg.swf",[switch]$SpritesOnly)
$ErrorActionPreference="Stop"
Push-Location (Split-Path $PSScriptRoot)
try {
    New-Item -ItemType Directory -Force -Path Logs | Out-Null
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:System.Drawing.dll /out:Logs\ImportArt.exe .\Tools\ImportArt.cs .\Tools\ExaltArt.cs .\Tools\ExaltPoses.cs
    if($LASTEXITCODE) { throw "Cannot compile importer" }
    $resources='.\OpenRotMG-Unity-Client\Assets\Tide\Resources'
    $exalt=Join-Path (Split-Path -Parent (Resolve-Path -LiteralPath $Source)) 'Exalt-Sprites'
    & .\Logs\ImportArt.exe $Source "$resources\SuppliedArt.bytes" $exalt "$resources\SuppliedExalt.bytes" .\Logs\ExaltAligned
    if($LASTEXITCODE) { throw "Cannot import sprite pack" }
    if($SpritesOnly) { return }
    $theme=Join-Path (Split-Path -Parent (Resolve-Path -LiteralPath $Source)) 'Realm of the Mad God Main Theme.mp3'
    if(Test-Path -LiteralPath $theme) {
        Copy-Item -LiteralPath $theme -Destination .\OpenRotMG-Unity-Client\Assets\Tide\Resources\SuppliedTheme.mp3
    }
    & "$PSScriptRoot\ImportSfx.ps1"
    $original=Join-Path (Split-Path -Parent (Resolve-Path -LiteralPath $Source)) 'original-client.swf'
    if(Test-Path -LiteralPath $original) {
        & python Tools/LegacyData.py $original $Source
        if($LASTEXITCODE) { throw "Cannot import legacy selector and sounds" }
    }
    $ffdec=Join-Path ${env:ProgramFiles(x86)} 'FFDec\ffdec-cli.exe'
    if(!(Test-Path $ffdec)) { throw "Install FFDec to import the original UI" }
    & $ffdec -selectid '4,9,15,30,33,36,37,38' -format 'sprite:png' -export 'sprite,font' 'Logs\Classic' $Source
    if($LASTEXITCODE) { throw "Cannot read original screen data" }
    & javac -d Logs Tools/ClassicFont.java
    if($LASTEXITCODE) { throw "Cannot compile UI importer" }
    & java "-Djava.awt.headless=true" -cp Logs ClassicFont Logs/Classic Logs/Interface.bin
    if($LASTEXITCODE) { throw "Cannot prepare type atlas" }
    & python Tools/ClassicData.py $Source Logs/Interface.bin OpenRotMG-Unity-Client/Assets/Tide/Resources/SuppliedUI.bytes
    if($LASTEXITCODE) { throw "Cannot import title map or models" }
} finally { Pop-Location }
