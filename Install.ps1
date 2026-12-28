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
$product = (Get-Item -LiteralPath "$source\scripts\SkydiveSetup.exe").VersionInfo.ProductName
if ($product -notin 'Codex Skydive On Demand Setup','Codex and Antigravity Skydive Setup') { throw 'Unrecognized setup build.' }
$dual = $product -eq 'Codex and Antigravity Skydive Setup'
$destinations = $target
if ($dual) {
    $agSource = Join-Path $PSScriptRoot 'dist\antigravity\skydive'
    $agParent = Join-Path $env:USERPROFILE '.gemini\config\skills'
    $agTarget = Join-Path $agParent 'skydive'
    $destinations += " and $agTarget"
    if (!(Test-Path -LiteralPath "$agSource\SKILL.md") -or
        (Get-FileHash -LiteralPath "$source\scripts\sd.exe").Hash -ne (Get-FileHash -LiteralPath "$agSource\scripts\sd.exe").Hash -or
        (Get-Content -LiteralPath "$source\scripts\setup.sha256" -Raw).Trim() -ne (Get-Content -LiteralPath "$agSource\scripts\agents-hand.sha256" -Raw).Trim()) {
        throw 'Inconsistent Antigravity package. Rebuild in a fresh checkout.'
    }
    Write-Output 'This build also permits signed Antigravity Desktop and agy to dispatch to Skydive.'
}
if (!$PSCmdlet.ShouldProcess($destinations, 'Install skills and register the shared elevated on-demand helper')) { return }
if ($dual -and (Test-Path -LiteralPath $agTarget)) {
    throw 'Antigravity already has a skydive skill. No installations changed.'
}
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
if ($dual) {
    New-Item -ItemType Directory -Path $agParent -Force | Out-Null
    if (Test-Path -LiteralPath $agTarget) { throw 'Antigravity skill appeared during setup. Left it untouched.' }
    Copy-Item -LiteralPath $agSource -Destination $agTarget -Recurse
    Write-Output "Installed at $agTarget. Use /skydive in a new Antigravity session."
}
