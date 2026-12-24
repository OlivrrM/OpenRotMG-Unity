$ErrorActionPreference="Stop"
Push-Location (Split-Path $PSScriptRoot)
$previous=$env:MONO_PATH
try {
    New-Item -ItemType Directory -Path Logs -Force | Out-Null
    $m="C:\Program Files\Unity\Editor\Data\Mono"
    $env:MONO_PATH="$m\lib\mono\2.0"
    $sources=(Get-ChildItem OpenRotMG-Unity-Client/Assets/Tide/Net -Filter *.cs).FullName
    & "$m\bin\mono.exe" "$m\lib\mono\2.0\gmcs.exe" -out:Logs/Checks.exe $sources Tests/Checks.cs
    if ($LASTEXITCODE) { throw "Compilation failed" }
    & "$m\bin\mono.exe" Logs/Checks.exe
    if ($LASTEXITCODE) { throw "Tests failed" }
} finally { $env:MONO_PATH=$previous; Pop-Location }
