param([switch]$Live,[switch]$Display,[switch]$Solo,[switch]$Compact,[switch]$Win64)
if($Solo -and $Live) { throw "Use a separate run for each server" }
$ErrorActionPreference="Stop"
$root=Split-Path $PSScriptRoot
$target=if($Win64) {"Windows64"} else {"Windows"}
$exe=Join-Path $root "Builds\$target\OpenRotMG-Unity.exe"
$log=Join-Path $root "Logs\Review.log"
$old=$env:OPENSSL_ia32cap
try {
    $env:OPENSSL_ia32cap=":~0x20000000"
    if($Live) {
        $bytes=[IO.File]::ReadAllBytes((Join-Path $root "Logs\smoke.guest"))
        $env:TIDE_LIVE_GUEST=[Text.Encoding]::ASCII.GetString([Security.Cryptography.ProtectedData]::Unprotect($bytes,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))
    }
    $displayFlag=if($Display) { "-tide-display" } else { "" }
    if($Compact) { $displayFlag="-tide-compact" }
    if($Solo) { $displayFlag="-tide-solo-review" }
    $p=Start-Process -FilePath $exe -ArgumentList "-tide-review $displayFlag -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile `"$log`"" -PassThru -WindowStyle Hidden
} finally {
    $env:OPENSSL_ia32cap=$old
    $env:TIDE_LIVE_GUEST=$null
}
if(!$p.WaitForExit(190000)) {
    $p.Kill()
    throw "Automated review timed out. See $log"
}
Select-String -Path $log -Pattern "TIDE |Exception|error|failed|Unsupported" | Select-Object -First 24
if($p.ExitCode -ne 0 -or !(Select-String -Path $log -Pattern "TIDE review complete" -Quiet)) { throw "Review incomplete" }
if(Select-String -Path $log -Pattern "Exception:|Shader error|InvalidOperationException" -Quiet) { throw "Player encountered runtime errors" }
if($Live -and !(Select-String -Path $log -Pattern "TIDE live OK" -Quiet)) { throw "Nexus smoke test failed" }
if($Solo -and !(Select-String -Path $log -Pattern "TIDE solo saved" -Quiet)) { throw "Offline persistence test failed" }
