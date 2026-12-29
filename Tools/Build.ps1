param([ValidateSet("Prepare","Targets","Windows","Windows64","ConsoleBuild","Android","Web")] [string]$Action="Prepare",
      [string]$EditorPath="C:\Program Files\Unity\Editor\Unity.exe")
$ErrorActionPreference="Stop"
$workspace=Split-Path $PSScriptRoot
if ($Action -eq 'Android') { & (Join-Path $PSScriptRoot 'BuildAndroidLogin.ps1') }
$project=Join-Path $workspace "OpenRotMG-Unity-Client"
$editor=(Resolve-Path -LiteralPath $EditorPath).Path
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
if ($Action -eq 'Web') {
    $output=Join-Path $workspace 'Builds\Web'
    foreach($name in 'UnityLoader.js','Web.datagz','Web.jsgz','Web.memgz') {
        if (!(Test-Path -LiteralPath "$output\Release\$name")) { throw "Incomplete WebGL build. Missing $name" }
    }
    # Pages hosts only the compressed payload. Skip Unity 5.4's probe for a missing Web.mem.
    $loader=Join-Path $output 'Release\UnityLoader.js'
    $scriptText=[IO.File]::ReadAllText($loader)
    $marker='var CompressionState={Uninitialized:0,Pending:1,Unsupported:2,Supported:3,current:0,'
    if ($scriptText.Contains($marker)) {
        [IO.File]::WriteAllText($loader, $scriptText.Replace($marker,$marker.Replace('current:0','current:2')), [Text.UTF8Encoding]::new($false))
    }
    foreach($asset in 'index.html','online.js','jsencrypt.min.js','jsencrypt.LICENSE.txt') {
        Copy-Item -LiteralPath "$workspace\Web\$asset" -Destination $output -Force
    }
    Copy-Item -LiteralPath "$project\Assets\Tide\Editor\WindowsIcon.png" -Destination "$output\icon.png" -Force
    New-Item -ItemType File -Path "$output\.nojekyll" -Force | Out-Null
}
