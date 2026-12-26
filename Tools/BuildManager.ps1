$ErrorActionPreference="Stop"
$root=Split-Path $PSScriptRoot
$bin=Join-Path $root 'Builds\Windows\Singleplayer'
$other=Join-Path $root 'Builds\Windows64\Singleplayer'
New-Item -ItemType Directory -Force -Path $bin,$other | Out-Null
$name='OpenRotMG-Manager.exe'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/out:$bin\$name" "$PSScriptRoot\SoloManager.cs" "$PSScriptRoot\WorldLink.cs"
if($LASTEXITCODE){throw 'Manager compilation failed'}
Copy-Item -LiteralPath "$bin\$name" -Destination "$other\$name" -Force
