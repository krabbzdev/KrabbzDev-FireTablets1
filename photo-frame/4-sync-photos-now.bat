@echo off
rem Download the iCloud album and send it to the Living Room tablet (the tablet must be on).
cd /d "%~dp0"
node sync.js
pause
