@echo off
rem Photo Frame: manage the Living Room tablet from this PC (see tablet-control.js).
where node >nul 2>nul || (echo Node.js is not installed. It is the same thing 1-deploy-worker.bat needs. & pause & exit /b 1)
start "" http://localhost:8787
node "%~dp0tablet-control.js"
pause
