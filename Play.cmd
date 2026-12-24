@echo off
setlocal
set "OPENSSL_ia32cap=:~0x20000000"
start "" "%~dp0Builds\Windows\OpenRotMG-Unity.exe"
endlocal
