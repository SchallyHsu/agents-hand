[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
if (-not [Environment]::Is64BitProcess -or $env:OS -ne 'Windows_NT') {
    throw 'Use 64-bit PowerShell on Windows x64.'
}
$user = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if ($user.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Build from a normal, non-elevated PowerShell window.'
}
$dist = Join-Path $PSScriptRoot 'dist'
$out = Join-Path $dist 'skydive'
if (Test-Path -LiteralPath $out) {
    throw 'dist\skydive exists. Keep your original setup for removal and use a fresh checkout to rebuild.'
}
$source = Join-Path $PSScriptRoot 'skills\skydive'
New-Item -ItemType Directory -Path $dist -Force | Out-Null
Copy-Item -LiteralPath $source -Destination $out -Recurse
Copy-Item -LiteralPath "$PSScriptRoot\LICENSE" -Destination "$out\scripts\src\LICENSE"
& "$out\scripts\Build.ps1"
$setup = Join-Path $out 'scripts\SkydiveSetup.exe'
$check = Start-Process -FilePath $setup -ArgumentList 'check' -WindowStyle Hidden -Wait -PassThru
if ($check.ExitCode -ne 0) { throw "Setup preflight failed ($($check.ExitCode)). Nothing was registered." }
(Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash | Set-Content -Encoding ascii -LiteralPath "$out\scripts\setup.sha256"
& "$out\scripts\sd.exe" --help
if ($LASTEXITCODE) { throw 'Launcher self-check failed.' }
Write-Output "Build ready at $out. No installation or registration performed."
