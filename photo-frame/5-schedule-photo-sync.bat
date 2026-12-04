@echo off
rem Run the photo sync every night at 3 AM (or when the PC is next on). Run 4-sync-photos-now.bat once first so album.txt exists.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0schedule-photo-sync.ps1"
pause
