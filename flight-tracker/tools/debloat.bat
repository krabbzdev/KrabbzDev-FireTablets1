@echo off
setlocal enabledelayedexpansion
rem Removes apps you do not need from a Fire tablet (Fire OS 8, model KFMAWI), for the current user only. Data is kept.
rem   debloat.bat          dry run: lists which of the apps below are installed, changes nothing
rem   debloat.bat apply    removes them; if an app is protected it tries to disable it instead
rem Run from the platform-tools folder with the tablet authorized for USB debugging.
rem Left alone on purpose: keyboards, Settings, launcher, file picker, package installer, WebView, Silk, Appstore,
rem Wi-Fi and Bluetooth, updates, and every Amazon or Android system service not listed below.
rem To bring one back, run: adb shell pm install-existing --user 0 PACKAGENAME   (a factory reset restores everything)

echo Checking for tablet...
adb get-state
if errorlevel 1 (
  echo No tablet found. Check the USB cable, File transfer mode and the Allow prompt.
  pause
  exit /b 1
)

rem Amazon apps
set PKGS=com.amazon.windowshop com.amazon.avod com.amazon.mp3 com.amazon.kindle com.amazon.imdb.tv.mobile.app com.amazon.photos com.amazon.dee.app com.amazon.csapp com.amazon.weather com.amazon.tahoe com.amazon.kindle.kso
set PKGS=%PKGS% com.amazon.youtube_apk com.audible.application.kindle com.amazon.comms.kids com.amazon.cloud9.kids com.amazon.ags.app com.amazon.tv.ottssocompanionapp
rem Pre-installed third-party apps
set PKGS=%PKGS% com.roblox.client com.hulu.plus com.discovery.discoveryplus.firemobile com.instagram.android com.tubitv.fire com.peacock.peacockfiretv com.hbo.hbonow com.netflix.mediaclient com.disney.disneyplus com.washingtonpost.rainbow com.kingsoft.office.amz
rem Old Android apps
set PKGS=%PKGS% com.android.calendar com.android.email com.android.music com.android.musicfx com.android.gallery3d com.android.camera2 com.android.calculator2 com.android.deskclock com.android.contacts com.android.htmlviewer com.android.quicksearchbox com.android.protips com.android.wallpaper.livepicker com.android.printspooler com.android.bips com.android.printservice.recommendation
set FOUND=0

for %%P in (%PKGS%) do call :check %%P %1

echo.
if "%FOUND%"=="0" echo None of the listed apps are installed.
if /i not "%1"=="apply" echo Dry run only. Run "debloat.bat apply" to remove the apps listed above.
pause
exit /b 0

:check
adb shell pm path %1 | find "package:" >nul
if errorlevel 1 goto :eof
set FOUND=1
if /i not "%2"=="apply" (
  echo Installed: %1
  goto :eof
)
echo Removing %1
adb shell pm uninstall -k --user 0 %1 | find "Success" >nul
if not errorlevel 1 (
  echo   removed
  goto :eof
)
adb shell pm disable-user --user 0 %1 2>&1 | find "new state" >nul
if not errorlevel 1 (
  echo   protected, disabled instead
) else (
  echo   protected, left as is
)
goto :eof
