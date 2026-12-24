param([string]$GameFolder=$PSScriptRoot)
$ErrorActionPreference='Stop'
if (-not (Test-Path -LiteralPath (Join-Path $GameFolder 'default.xex') -PathType Leaf)) { throw 'Select the extracted game directory containing default.xex.' }
$destination=Join-Path $GameFolder 'OpenRotMG.localkey'
if (Test-Path -LiteralPath $destination) {
    if ((Get-Item -LiteralPath $destination).Length -ne 64) { throw 'Invalid key file. Restore your original key.' }
    Write-Output 'Retaining existing private login key.'
    return
}
$bytes=New-Object byte[] 64
$rng=[System.Security.Cryptography.RandomNumberGenerator]::Create()
try {
    $rng.GetBytes($bytes)
    $stream=[System.IO.File]::Open($destination,[System.IO.FileMode]::CreateNew,[System.IO.FileAccess]::Write,[System.IO.FileShare]::None)
    try { $stream.Write($bytes,0,$bytes.Length) } finally { $stream.Dispose() }
} finally { $rng.Dispose(); [Array]::Clear($bytes,0,64) }
Write-Output 'Keep OpenRotMG.localkey private and retain it beside your XEX when updating.'
