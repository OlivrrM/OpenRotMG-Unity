# Sign a preview with a dedicated local key. No credentials enter the source tree or the APK.
param([string]$Root=(Split-Path $PSScriptRoot),
      [string]$BuildTools="$env:LOCALAPPDATA\Android\Sdk\build-tools\36.0.0",
      [string]$Java="C:\Program Files\Android\Android Studio\jbr\bin")
$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Security
$Root=(Resolve-Path -LiteralPath $Root).Path
$apk=Join-Path $Root "Builds\Android\OpenRotMG-Unity.apk"
$align=Join-Path $Root "Builds\Android\aligned.apk"
$signed=Join-Path $Root "Builds\Android\signed.apk"
$store=Join-Path $Root "Logs\AndroidPreview.p12"
$sealed=Join-Path $Root "Logs\AndroidPreview.dpapi"
if(!(Test-Path -LiteralPath $apk)){throw "Build Android first."}
if(!(Test-Path -LiteralPath $sealed)) {
    if(Test-Path -LiteralPath $store){throw "Restore the matching protected password before signing."}
    $bytes=New-Object byte[] 32
    $rng=[Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    [IO.File]::WriteAllBytes($sealed,[Security.Cryptography.ProtectedData]::Protect($bytes,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))
}
$previous=$env:TIDE_SIGNING
try {
    $env:TIDE_SIGNING=[Convert]::ToBase64String([Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($sealed),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))
    if(!(Test-Path -LiteralPath $store)) {
        & "$Java\keytool.exe" -genkeypair -alias openrotmg-preview -dname "CN=OpenRotMG Unity Preview" -keyalg RSA -keysize 3072 -validity 10000 -storetype PKCS12 -keystore $store -storepass:env TIDE_SIGNING
        if($LASTEXITCODE){throw "Cannot create local preview signing key."}
    }
    & "$BuildTools\zipalign.exe" -f 4 $apk $align
    if($LASTEXITCODE){throw "APK alignment failed."}
    & "$Java\java.exe" -jar "$BuildTools\lib\apksigner.jar" sign --ks $store --ks-key-alias openrotmg-preview --ks-pass env:TIDE_SIGNING --v1-signing-enabled true --v2-signing-enabled true --v3-signing-enabled true --v4-signing-enabled false --out $signed $align
    if($LASTEXITCODE){throw "APK signing failed."}
    & "$Java\java.exe" -jar "$BuildTools\lib\apksigner.jar" verify --verbose $signed
    if($LASTEXITCODE){throw "APK verification failed."}
    & "$BuildTools\zipalign.exe" -c 4 $signed
    if($LASTEXITCODE){throw "Signed APK alignment failed."}
    [IO.File]::Replace($signed,$apk,[System.Management.Automation.Language.NullString]::Value)
    Remove-Item -LiteralPath $align
} finally { $env:TIDE_SIGNING=$previous }
