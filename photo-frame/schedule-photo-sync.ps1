# Runs sync.js every night at 3 AM (or when the PC is next on).
$node = (Get-Command node).Source
$action = New-ScheduledTaskAction -Execute $node -Argument 'sync.js' -WorkingDirectory $PSScriptRoot
$trigger = New-ScheduledTaskTrigger -Daily -At 3am
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable
Register-ScheduledTask -TaskName PhotoFrameSync -Force -Action $action -Trigger $trigger -Settings $settings | Out-Null
Write-Host 'Done. Photos will sync every night at 3 AM (or when this PC is next on).'
