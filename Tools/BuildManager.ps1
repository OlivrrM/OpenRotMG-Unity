$ErrorActionPreference="Stop"
$root=Split-Path $PSScriptRoot
$bin=Join-Path $root 'Builds\Windows\Singleplayer'
$other=Join-Path $root 'Builds\Windows64\Singleplayer'
New-Item -ItemType Directory -Force -Path $bin,$other | Out-Null
$name='OpenRotMG-Manager.exe'
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$iconArgs=@()
$source=Join-Path $root 'Supplied\openrotmg.swf'
if(Test-Path -LiteralPath $source) {
    $logs=Join-Path $root 'Logs'
    New-Item -ItemType Directory -Force -Path $logs | Out-Null
    & $compiler /nologo /r:System.Drawing.dll "/out:$logs\ImportArt.exe" "$PSScriptRoot\ImportArt.cs" "$PSScriptRoot\ExaltArt.cs" "$PSScriptRoot\ExaltPoses.cs"
    if($LASTEXITCODE){throw 'Cannot compile icon importer'}
    & "$logs\ImportArt.exe" $source "$logs\Manager.ico" --manager-icon
    if($LASTEXITCODE){throw 'Cannot extract Singleplayer icon'}
    $iconArgs=@("/win32icon:$logs\Manager.ico")
} else { Write-Warning 'The original client was not supplied. Building with the Windows default icon.' }
& $compiler @iconArgs /nologo /target:winexe /optimize+ /platform:anycpu /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/out:$bin\$name" "$PSScriptRoot\SoloManager.cs" "$PSScriptRoot\WorldLink.cs"
if($LASTEXITCODE){throw 'Manager compilation failed'}
Copy-Item -LiteralPath "$bin\$name" -Destination "$other\$name" -Force
