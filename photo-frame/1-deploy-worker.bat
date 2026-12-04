@echo off
rem Step 1: put the latest Worker online (your album link and key are already saved there).
rem This one Worker also serves the Flight tracker, so do not remove its tracker parts.
cd /d "%~dp0worker"
call npx wrangler deploy
echo.
echo If you see a line with your workers.dev address above, step 1 worked.
pause
