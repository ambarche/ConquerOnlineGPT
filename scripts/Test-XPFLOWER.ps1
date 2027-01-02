# Package XPTIME + XPLEARN + FLOWER1 + FLOWER2: runs the four tests of the package in this 32-bit PowerShell; exit 1 if any fails.
$bad = 0
foreach ($t in 'Test-XPTIME.ps1', 'Test-XPLEARN.ps1', 'Test-FLOWER1.ps1', 'Test-FLOWER2.ps1') {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot $t)
    if ($LASTEXITCODE) { $bad++; "PACKAGE FAIL $t" }
}
if ($bad) { "XPFLOWER=FAIL $bad"; exit 1 } else { 'XPFLOWER=PASS 4/4' }
