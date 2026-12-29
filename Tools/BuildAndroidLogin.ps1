param([string]$Sdk = "$env:LOCALAPPDATA\Android\Sdk")
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
$api = Join-Path $Sdk 'platforms\android-23\android.jar'
if (!(Test-Path -LiteralPath $api)) { throw 'Install Android SDK Platform 23 to compile the login plugin.' }
$classes = Join-Path $root 'Logs\LoginKeys'
$target = Join-Path $root 'OpenRotMG-Unity-Client\Assets\Plugins\Android\LoginKeys.jar'
New-Item -ItemType Directory -Force -Path $classes | Out-Null
& javac -source 7 -target 7 -encoding UTF-8 -classpath $api -d $classes (Join-Path $PSScriptRoot 'Android\LoginKeys.java')
if ($LASTEXITCODE) { throw "Could not compile Android login support." }
& jar cf $target -C $classes org/openrotmg/unityclient
if ($LASTEXITCODE) { throw "Could not package Android login support." }
