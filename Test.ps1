[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$env:PYTHONUTF8 = '1'
$tests = Join-Path $PSScriptRoot 'tests'
$out = Join-Path $PSScriptRoot 'dist\offline-tests'
$src = Join-Path $PSScriptRoot 'skills\skydive\scripts\src'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Get-Command python -ErrorAction SilentlyContinue)) { throw 'Tests require Python 3.9+.' }
New-Item -ItemType Directory -Path $out -Force | Out-Null
$options = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/r:System.Web.Extensions.dll')
& $csc /target:exe @options "/out:$out\Fake.exe" "$tests\Fake.cs"
if ($LASTEXITCODE) { throw 'Fake client build failed.' }
& $csc /target:exe @options "/out:$out\test.exe" "$src\Launch.cs" "$tests\MockPath.cs" "$src\Wire.cs"
if ($LASTEXITCODE) { throw 'Test launcher build failed.' }
python "$tests\check_feedback.py"
if ($LASTEXITCODE) { throw 'Offline feedback checks failed.' }
foreach ($mode in 'codex','dual') {
    $flags = @('/r:System.Management.dll')
    if ($mode -eq 'dual') { $flags += '/define:WITH_ANTIGRAVITY' }
    $program = Join-Path $out "callers-$mode.exe"
    & $csc /target:exe @options @flags "/out:$program" "$src\Caller.cs" "$src\Native.cs" "$src\Wire.cs" "$tests\CallerTests.cs"
    if ($LASTEXITCODE) { throw "Caller tests failed to compile ($mode)." }
    & $program $mode
    if ($LASTEXITCODE) { throw "Caller tests failed ($mode)." }
}
