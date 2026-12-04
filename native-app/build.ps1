# Builds KrabbzDev-FireTabletMonitor: runs the tests, compiles with the C# compiler that ships with Windows, makes the MSI.
# Needs WiX 3.14 (on PATH via the WIX variable, or in tools\wix). Output: dist\KrabbzDev-FireTabletMonitor-<version>.msi
param([string]$Version = '1.0.0')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$repo = Split-Path $root -Parent
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wix = if ($env:WIX) { Join-Path $env:WIX 'bin' } else { Join-Path $root 'tools\wix' }
if (-not (Test-Path "$wix\candle.exe")) { throw 'WiX 3.14 not found. Install it, or extract wix314-binaries.zip into native-app\tools\wix.' }
$build = Join-Path $root 'build'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $build, $dist | Out-Null

function Invoke-Tool([string]$exe, [string[]]$arguments) {
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "$(Split-Path $exe -Leaf) failed with exit code $LASTEXITCODE" }
}

$refs = '/reference:System.Core.dll', '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll', '/reference:System.Web.Extensions.dll', '/reference:Microsoft.CSharp.dll', '/reference:System.Security.dll'
$src = Get-ChildItem "$root\src\*.cs" | ForEach-Object FullName

Write-Host 'Testing...'
Invoke-Tool $csc @('/nologo', "/out:$build\CoreTests.exe", '/reference:System.Core.dll', '/reference:System.Web.Extensions.dll', "$root\src\Core.cs", "$root\tests\CoreTests.cs")
Invoke-Tool "$build\CoreTests.exe" @()
# Reads the real Task Scheduler; run by the build's smoke test.
$noMain = $src | Where-Object { $_ -notlike '*Program.cs' }
Invoke-Tool $csc (@('/nologo', "/out:$build\TaskTest.exe") + $refs + $noMain + "$root\tests\TaskTest.cs")

@"
using System.Reflection;
[assembly: AssemblyTitle("KrabbzDev-FireTabletMonitor")]
[assembly: AssemblyProduct("KrabbzDev-FireTabletMonitor")]
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
[assembly: AssemblyInformationalVersion("$Version")]
"@ | Set-Content "$build\AssemblyInfo.cs" -Encoding utf8

Write-Host 'Compiling...'
Invoke-Tool $csc (@('/nologo', '/optimize+', '/target:winexe', "/win32icon:$root\installer\app.ico", "/out:$build\FireTabletManager.exe") + $refs + $src + "$build\AssemblyInfo.cs")

Write-Host 'Building MSI...'
Invoke-Tool "$wix\candle.exe" @('-nologo', '-arch', 'x64', '-ext', 'WixUtilExtension', "-dVersion=$Version", "-dBuildDir=$build", "-dRepoDir=$repo",
    '-out', "$build\Product.wixobj", "$root\installer\Product.wxs")
$msi = Join-Path $dist "KrabbzDev-FireTabletMonitor-$Version.msi"
Invoke-Tool "$wix\light.exe" @('-nologo', '-ext', 'WixUtilExtension', '-spdb', '-out', $msi, "$build\Product.wixobj")
Write-Host "Built $msi"
