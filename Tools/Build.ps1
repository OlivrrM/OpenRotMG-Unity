param([ValidateSet("Prepare","Targets","Windows","Windows64","ConsoleBuild","Android")] [string]$Action="Prepare")
$ErrorActionPreference="Stop"
$workspace=Split-Path $PSScriptRoot
$project=Join-Path $workspace "OpenRotMG-Unity-Client"
$editor="C:\Program Files\Unity\Editor\Unity.exe"
$log=Join-Path $workspace "Logs\$Action.log"
New-Item -ItemType Directory -Force -Path (Split-Path $log) | Out-Null
$arguments="-batchmode -nographics -quit -projectPath `"$project`" -logFile `"$log`" -executeMethod Tide.TideBuild.$Action"
$previous=$env:OPENSSL_ia32cap
try {
    # Select the compatible software implementation for the Unity 5 editor process only.
    $env:OPENSSL_ia32cap=":~0x20000000"
    $process=Start-Process -FilePath $editor -ArgumentList $arguments -PassThru -WindowStyle Hidden
    $process.WaitForExit()
} finally { $env:OPENSSL_ia32cap=$previous }
Get-Content $log -Tail 30
if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -Pattern 'TIDE ready|TIDE built' -Quiet)) {
    Select-String -LiteralPath $log -Pattern 'error|exception|licen[cs]e' | Select-Object -Last 18
    throw "Unity $Action failed ($($process.ExitCode)). See $log"
}
