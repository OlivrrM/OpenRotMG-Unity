@echo off
cd /d "%~dp0"
python -B "%~dp0SaveImages.py" %*
if errorlevel 1 pause
