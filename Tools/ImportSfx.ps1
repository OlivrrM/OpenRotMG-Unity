$ErrorActionPreference="Stop"
$root=Split-Path $PSScriptRoot
$dest=Join-Path $root 'OpenRotMG-Unity-Client\Assets\Tide\Resources\SuppliedSfx'
$count=0
foreach($folder in @('Supplied\Open-RotMG-Server-main\data\sfx','Supplied\sfx')) {
    $source=Join-Path $root $folder
    if(!(Test-Path -LiteralPath $source)) { continue }
    foreach($group in @('','weapon','monster','spell','player')) {
        $dir=Join-Path $source $group
        if(!(Test-Path -LiteralPath $dir)) { continue }
        $out=Join-Path $dest $group
        New-Item -ItemType Directory -Force -Path $out | Out-Null
        foreach($clip in (Get-ChildItem -LiteralPath $dir -File -Filter '*.mp3')) {
            Copy-Item -LiteralPath $clip.FullName -Destination $out
            $count++
        }
    }
}
Write-Output "Imported $count effect files"
