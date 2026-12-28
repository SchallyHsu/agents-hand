[CmdletBinding()]
param([switch]$WithAntigravity)
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'src'
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$importer = "${env:ProgramFiles(x86)}\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\x64\TlbImp.exe"
if (!(Test-Path -LiteralPath $importer)) { throw 'Requires .NET Framework 4.8 SDK for x64' }
$build = Join-Path ([IO.Path]::GetTempPath()) ('sd-build-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $build | Out-Null
$interop = Join-Path $build 'UIANative.dll'
& $importer "$env:WINDIR\System32\UIAutomationCore.dll" "/out:$interop" /namespace:UIA /silent /machine:X64
if ($LASTEXITCODE) { throw 'UI Automation link failed' }
$common = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/r:Microsoft.CSharp.dll')
if ($WithAntigravity) { $common += '/define:WITH_ANTIGRAVITY' }
& $compiler /target:exe @common "/out:$build\sd.exe" /r:System.Management.dll /r:System.Security.dll /r:System.Web.Extensions.dll "$src\Native.cs" "$src\Wire.cs" "$src\ActiveStore.cs" "$src\TaskStore.cs" "$src\Ticket.cs" "$src\Cli.cs" "$src\Caller.cs" "$src\Demand.cs"
if ($LASTEXITCODE) { throw 'Client build failed' }
$digest = (Get-FileHash -Algorithm SHA256 -LiteralPath "$build\sd.exe").Hash
Set-Content -LiteralPath "$build\PeerBuild.cs" -Value ('internal static class PeerBuild { internal const string Digest="' + $digest + '"; }') -Encoding ascii
& $compiler /target:winexe @common "/out:$build\SkydiveSession.exe" "/link:$interop" /r:System.Drawing.dll /r:System.Windows.Forms.dll "$src\Native.cs" "$src\Wire.cs" "$src\Client.cs" "$src\Session.cs" "$build\PeerBuild.cs" "$src\Demand.cs"
if ($LASTEXITCODE) { throw 'Session build failed' }
$sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
Set-Content -LiteralPath "$build\Owner.cs" -Value ('internal static class Owner { internal const string Sid="' + $sid + '"; }') -Encoding ascii
& $compiler /target:winexe @common "/out:$build\SkydiveSetup.exe" "/resource:$build\sd.exe,sd.exe" "/resource:$build\SkydiveSession.exe,SkydiveSession.exe" "$src\Demand.cs" "$src\Setup.cs" "$build\Owner.cs"
if ($LASTEXITCODE) { throw 'Setup build failed' }
& $compiler /target:exe @common "/out:$PSScriptRoot\sd.exe" /r:System.Web.Extensions.dll "$src\Launch.cs" "$src\Demand.cs" "$src\Wire.cs"
if ($LASTEXITCODE) { throw 'Launcher build failed' }
Copy-Item -LiteralPath "$build\SkydiveSetup.exe" -Destination $PSScriptRoot -Force
Get-FileHash -Algorithm SHA256 -LiteralPath "$PSScriptRoot\SkydiveSetup.exe","$build\sd.exe","$build\SkydiveSession.exe"
foreach($file in 'UIANative.dll','sd.exe','PeerBuild.cs','Owner.cs','SkydiveSession.exe','SkydiveSetup.exe'){Remove-Item -LiteralPath (Join-Path $build $file)}
Remove-Item -LiteralPath $build
