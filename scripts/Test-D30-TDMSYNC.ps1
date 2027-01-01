# D30-TDMSYNC (T19): builds the compiled regression scripts\Test-D30-TDMSYNC.cs against the built Game server and runs it in a
# folder of its own. Starts no server, client or database.
# Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D30-TDMSYNC.ps1 [-Bin <folder of a built server>]
param([string]$Bin)
$ErrorActionPreference = 'Stop'
if (!$Bin) {
    $relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
    $Bin = (Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native" | Resolve-Path).Path
}
$out = Join-Path ([IO.Path]::GetTempPath()) ('d30-tdmsync-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
$code = 1
try {
    foreach ($dll in Get-ChildItem -LiteralPath $Bin -File | ? { $_.Extension -eq '.dll' -or $_.Name -eq 'Albetros.Game.exe' }) { Copy-Item -LiteralPath $dll.FullName -Destination $out }
    $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $exe = Join-Path $out 'TdmSyncTest.exe'
    $references = 'Albetros.Game.exe','Albetros.Core.dll','MySqlHandler.dll','DMapLoader.dll' | % { '/reference:' + (Join-Path $out $_) }
    & $csc /nologo /platform:x86 /target:exe ('/out:' + $exe) $references (Join-Path $PSScriptRoot 'Test-D30-TDMSYNC.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test-D30-TDMSYNC.cs did not compile' }
    Push-Location $out
    try { & $exe | ? { $_ -match 'D30-TDMSYNC|^\s+at |Exception|FAIL' }; $code = $LASTEXITCODE } finally { Pop-Location }
}
finally { Remove-Item -LiteralPath $out -Recurse -Force -ErrorAction SilentlyContinue }
if ($code) { exit 1 }
