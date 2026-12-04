# One-time setup for the always-on PC: installs Node if needed, saves your details, runs the first sync, schedules it nightly at 3 AM.
$ErrorActionPreference = 'Stop'
$dest = 'C:\PhotoFrameSync'
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { Start-Process powershell -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""; exit }
try {
  # 1. Node.js
  $node = "$env:ProgramFiles\nodejs\node.exe"
  if (-not (Test-Path $node)) {
    $cmd = Get-Command node -ErrorAction SilentlyContinue
    if ($cmd) { $node = $cmd.Source }
    else {
      Write-Host 'Installing Node.js (one time)...'
      winget install -e --id OpenJS.NodeJS.LTS --silent --accept-package-agreements --accept-source-agreements
      $node = "$env:ProgramFiles\nodejs\node.exe"
      if (-not (Test-Path $node)) { throw 'Node.js did not install. Install it from https://nodejs.org (LTS), then run this again.' }
    }
  }
  # 2. Files
  New-Item -ItemType Directory -Force -Path "$dest\worker\public" | Out-Null
  Copy-Item "$PSScriptRoot\sync.js" $dest -Force
  Copy-Item "$PSScriptRoot\worker\public\frame.html" "$dest\worker\public" -Force
  # 3. Your details (typed here, saved only on this PC)
  $pwFile = "$HOME\photoframe-tablet-passwords.json"
  if (Test-Path "$PSScriptRoot\album.txt") { Copy-Item "$PSScriptRoot\album.txt" $dest -Force }
  if (-not (Test-Path "$dest\album.txt")) {
    $album = Read-Host 'Paste the iCloud shared album link'
    Set-Content -Path "$dest\album.txt" -Value $album.Trim()
  }
  if (-not (Test-Path $pwFile)) {
    $sec = Read-Host 'Living Room Remote Admin password (press Enter if it has none)' -AsSecureString
    $pw = [Net.NetworkCredential]::new('', $sec).Password
    if ($pw) { @{ living = $pw } | ConvertTo-Json | Set-Content -Path $pwFile }
  }
  # 4. Let the tablet fetch the photo zip from this PC (Windows would otherwise block it when nobody is watching)
  Remove-NetFirewallRule -DisplayName 'PhotoFrameSync' -ErrorAction SilentlyContinue
  New-NetFirewallRule -DisplayName 'PhotoFrameSync' -Direction Inbound -Action Allow -Program $node -RemoteAddress LocalSubnet | Out-Null
  # 5. First sync now
  Write-Host 'Running the first sync (a few minutes)...'
  Push-Location $dest
  & $node sync.js
  $code = $LASTEXITCODE
  Pop-Location
  if ($code -ne 0) { throw 'The first sync failed (see the message above). Nothing was scheduled.' }
  # 6. Every night at 3 AM, or when this PC is next on
  $action = New-ScheduledTaskAction -Execute $node -Argument 'sync.js' -WorkingDirectory $dest
  Register-ScheduledTask -TaskName PhotoFrameSync -Force -Action $action -Trigger (New-ScheduledTaskTrigger -Daily -At 3am) -Settings (New-ScheduledTaskSettingsSet -StartWhenAvailable) | Out-Null
  Write-Host ''
  Write-Host 'All done. Photos sync every night at 3 AM from this PC.' -ForegroundColor Green
} catch { Write-Host ''; Write-Host ('PROBLEM: ' + $_.Exception.Message) -ForegroundColor Red }
Read-Host 'Press Enter to close'
