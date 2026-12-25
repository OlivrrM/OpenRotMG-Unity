param([switch]$Offline)
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    if (!(Test-Path -LiteralPath 'Builds/Web/Release/Web.jsgz')) {
        throw 'Run Tools/Build.ps1 Web first.'
    }
    $buildArgs=@('--locked','--release','--manifest-path','Tools/WebBridge/Cargo.toml','--target-dir','Logs/WebBridgeTarget')
    if ($Offline) { $buildArgs+='--offline' }
    cargo +stable test @buildArgs
    if ($LASTEXITCODE) { throw 'Web launcher tests failed.' }
    cargo +stable build @buildArgs
    if ($LASTEXITCODE) { throw 'Web launcher compilation failed.' }
    Copy-Item -LiteralPath 'Logs/WebBridgeTarget/release/openrotmg-web.exe' -Destination 'Builds/OpenRotMG-Web.exe' -Force
} finally { Pop-Location }
