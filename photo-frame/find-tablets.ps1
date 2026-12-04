# Finds Fully Kiosk tablets on this PC's network: tries every address in the same /24 on port 2323 (Fully's Remote Administration).
# Then lists every device the PC can see, with its MAC address, so a tablet that has Remote Administration off can still be spotted.
param([string]$Base = '')   # e.g. 10.3.40 ; blank = this PC's own network
$ErrorActionPreference = 'SilentlyContinue'
if ($Base) { $base = $Base.TrimEnd('.') + '.'; $me = 'scanning that network' }
else {
  $mine = Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notlike '169.254*' -and $_.IPAddress -notlike '127.*' -and $_.PrefixOrigin -ne 'WellKnown' } | Select-Object -First 1
  if (-not $mine) { Write-Host 'Could not find this PC''s network address. Are you connected to Wi-Fi or a cable?'; exit 1 }
  $base = $mine.IPAddress.Substring(0, $mine.IPAddress.LastIndexOf('.') + 1)  # shortcut: assumes a /24 network, the home default
  $me = "this PC is $($mine.IPAddress)"
}
Write-Host "Scanning $($base)1 to $($base)254 ($me) ..."
$tries = foreach ($i in 1..254) {
  $c = New-Object System.Net.Sockets.TcpClient
  [pscustomobject]@{ Ip = "$base$i"; Client = $c; Task = $c.ConnectAsync("$base$i", 2323) }
}
Start-Sleep -Seconds 4
$hits = $tries | Where-Object { $_.Client.Connected }
Write-Host ''
Write-Host 'Fully tablets with Remote Administration on (port 2323):'
if (-not $hits) { Write-Host '  none found' }
foreach ($h in $hits) {
  $name = ([System.Net.Dns]::GetHostEntry($h.Ip)).HostName
  Write-Host ("  http://{0}:2323   {1}" -f $h.Ip, $name)
}
$tries | ForEach-Object { $_.Client.Close() }
Write-Host ''
Write-Host 'All devices this PC can see with a MAC address (only works for devices on the same network as this PC):'
1..254 | ForEach-Object { $null = (New-Object System.Net.NetworkInformation.Ping).SendPingAsync("$base$_", 400) }
Start-Sleep -Seconds 3
Get-NetNeighbor -AddressFamily IPv4 | Where-Object { $_.IPAddress -like "$base*" -and $_.State -ne 'Unreachable' -and $_.LinkLayerAddress -and $_.LinkLayerAddress -ne 'FF-FF-FF-FF-FF-FF' } |
  Sort-Object { [int]($_.IPAddress.Split('.')[3]) } |
  ForEach-Object { Write-Host ("  {0,-16} {1}" -f $_.IPAddress, $_.LinkLayerAddress) }
