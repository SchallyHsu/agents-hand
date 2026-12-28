[CmdletBinding(SupportsShouldProcess,ConfirmImpact='Medium')]
param()
$ErrorActionPreference = 'Stop'
$base = if ($env:CODEX_HOME) { $env:CODEX_HOME } else { Join-Path $env:USERPROFILE '.codex' }
$target = Join-Path $base 'skills\skydive'
$program = Join-Path $target 'scripts\SkydiveSetup.exe'
if (!$PSCmdlet.ShouldProcess($target, 'Stop the shared helper, remove its task and back up matching Codex and Antigravity skills')) { return }
$base = (Resolve-Path -LiteralPath $base).Path
$target = (Resolve-Path -LiteralPath $target).Path
if ($target -ne (Join-Path $base 'skills\skydive')) { throw 'Unexpected skill directory.' }
foreach ($path in @((Join-Path $base 'skills'), $target, (Join-Path $target 'scripts'), $program)) {
    if ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing linked path $path" }
}
$backup = Join-Path $base ('skydive-disabled-' + [Guid]::NewGuid().ToString('N'))
if ((Split-Path -Parent $backup) -ne $base -or (Test-Path -LiteralPath $backup)) { throw 'Invalid backup destination.' }
$expected = (Get-Content -LiteralPath "$target\scripts\setup.sha256" -Raw).Trim()
if ((Get-FileHash -LiteralPath $program -Algorithm SHA256).Hash -ne $expected) { throw 'The original setup file is required.' }
$agBackup = $null
if ((Get-Item -LiteralPath $program).VersionInfo.ProductName -eq 'Codex and Antigravity Skydive Setup') {
    $agBase = Join-Path $env:USERPROFILE '.gemini\config'
    $agTarget = Join-Path $agBase 'skills\skydive'
    $marker = Join-Path $agTarget 'scripts\agents-hand.sha256'
    if (Test-Path -LiteralPath $marker -PathType Leaf) {
        foreach ($path in @((Join-Path $env:USERPROFILE '.gemini'), $agBase, (Join-Path $agBase 'skills'), $agTarget, (Join-Path $agTarget 'scripts'), $marker)) {
            if ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing linked path $path" }
        }
        if ((Get-Content -LiteralPath $marker -Raw).Trim() -eq $expected) {
            $agTarget = (Resolve-Path -LiteralPath $agTarget).Path
            $agBackup = Join-Path $agBase ('skydive-disabled-' + [Guid]::NewGuid().ToString('N'))
            if ($agTarget -ne (Join-Path $agBase 'skills\skydive') -or (Split-Path -Parent $agBackup) -ne $agBase -or
                (Test-Path -LiteralPath $agBackup)) { throw 'Unexpected Antigravity path.' }
        }
    }
    if (!$agBackup) { Write-Output 'No matching Antigravity installation marker. Leaving its directory untouched.' }
}
$stop = & "$target\scripts\sd.exe" stop | ConvertFrom-Json
if ($LASTEXITCODE -ne 0 -or $stop.state -notin 'offline','stopped') { throw 'Helper still active or unavailable. Check its tray icon.' }
$p = Start-Process -FilePath $program -WorkingDirectory "$env:WINDIR\System32" -ArgumentList 'remove' -Verb RunAs -WindowStyle Hidden -Wait -PassThru
if ($p.ExitCode -ne 0) { throw "Removal stopped ($($p.ExitCode)). Skill preserved." }
Move-Item -LiteralPath $target -Destination $backup
if ($agBackup) {
    Move-Item -LiteralPath $agTarget -Destination $agBackup
    Write-Output "Antigravity skill backup retained at $agBackup"
}
Write-Output "Registration removed. Skill backup retained at $backup. Task history and receipts were not changed."
