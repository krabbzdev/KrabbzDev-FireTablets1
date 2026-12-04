@echo off
rem Find Fully tablets on the network (see find-tablets.ps1).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0find-tablets.ps1" -Base 10.3.40
echo.
pause
