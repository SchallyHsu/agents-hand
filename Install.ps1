[CmdletBinding(SupportsShouldProcess,ConfirmImpact='Medium')]
param()
$ErrorActionPreference = 'Stop'
$principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Use a normal terminal. Only the fixed setup program should receive elevation.'
}
$base = if ($env:CODEX_HOME) { $env:CODEX_HOME } else { Join-Path $env:USERPROFILE '.codex' }
$skills = Join-Path $base 'skills'
$target = Join-Path $skills 'skydive'
$source = Join-Path $PSScriptRoot 'dist\skydive'
$protected = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'CodexSkydive'
if (!(Test-Path -LiteralPath "$source\scripts\setup.sha256")) { throw 'Run .\Build.ps1 first.' }
if (!$PSCmdlet.ShouldProcess($target, 'Install the Skydive skill and register its elevated on-demand helper')) { return }
if ((Test-Path -LiteralPath $target) -or (Test-Path -LiteralPath $protected)) {
    throw 'An existing skill or helper was found. This installer does not overwrite it.'
}
$scheduler = New-Object -ComObject Schedule.Service
$scheduler.Connect()
if (@($scheduler.GetFolder('\').GetTasks(1) | Where-Object { $_.Name -eq 'Codex Skydive On Demand' }).Count) {
    throw 'An existing Skydive task was found. Inspect it before installing.'
}
$expected = (Get-Content -LiteralPath "$source\scripts\setup.sha256" -Raw).Trim()
if ($expected -ne (Get-FileHash -Algorithm SHA256 -LiteralPath "$source\scripts\SkydiveSetup.exe").Hash) {
    throw 'Setup differs from the local build. Stop and inspect the files.'
}
New-Item -ItemType Directory -Path $skills -Force | Out-Null
Copy-Item -LiteralPath $source -Destination $target -Recurse
$setup = Join-Path $target 'scripts\SkydiveSetup.exe'
if ((Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash -ne $expected) { throw 'Installed copy failed verification.' }
Write-Output 'Windows will ask once to install the fixed helper in Program Files and register one visible, on-demand task.'
Write-Output "If canceled, the skill files remain at $target. No automatic retry."
$p = Start-Process -FilePath $setup -WorkingDirectory "$env:WINDIR\System32" -ArgumentList 'install' -Verb RunAs -WindowStyle Hidden -Wait -PassThru
if ($p.ExitCode -ne 0) { throw "Setup failed ($($p.ExitCode)). Keep the original setup file for diagnosis." }
Write-Output "Installed at $target. Open a new Codex conversation to use it."
