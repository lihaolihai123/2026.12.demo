@echo off
setlocal
if /i "%~1"=="-Headless" (
    powershell.exe -NoProfile -File "%~dp0Test-Network.ps1" -Headless
    exit /b
)
powershell.exe -NoProfile -File "%~dp0Test-Network.ps1"
if errorlevel 1 pause
