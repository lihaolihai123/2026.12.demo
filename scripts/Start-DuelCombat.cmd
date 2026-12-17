@echo off
setlocal
if /i "%~1"=="-Headless" goto automated
powershell.exe -NoProfile -File "%~dp0Test-Network.ps1" -Combat
if errorlevel 1 pause
exit /b
:automated
powershell.exe -NoProfile -File "%~dp0Test-Network.ps1" -Combat -Headless
exit /b %errorlevel%
