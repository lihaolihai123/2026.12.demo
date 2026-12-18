@echo off
setlocal
if /i "%~1"=="-Headless" goto automated
powershell.exe -NoProfile -File "%~dp0Test-Network.ps1" -Movement
if errorlevel 1 pause
exit /b
:automated
powershell.exe -NoProfile -File "%~dp0Test-Network.ps1" -Movement -Headless
exit /b %errorlevel%
