# D30-VIPTIME (T49): builds the compiled regression scripts\Test-D30-VIPTIME.cs against the built Game server, as
# scripts\phase6 builds its layout tests, runs it, and adds source checks for Remote Repair and the Remote Warehouse.
# What the checks cover is written at the top of Test-D30-VIPTIME.cs. Starts no server, client or database.
# Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D30-VIPTIME.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$bin = (Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native" | Resolve-Path).Path
$out = Join-Path ([IO.Path]::GetTempPath()) ('d30-vip-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
try {
    foreach ($dll in Get-ChildItem -LiteralPath $bin -File | ? { $_.Extension -eq '.dll' -or $_.Name -eq 'Albetros.Game.exe' }) { Copy-Item -LiteralPath $dll.FullName -Destination $out }
    $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $exe = Join-Path $out 'VipTimeTest.exe'
    & $csc /nologo /platform:x86 /target:exe ('/out:' + $exe) ('/reference:' + (Join-Path $out 'Albetros.Game.exe')) ('/reference:' + (Join-Path $out 'Albetros.Core.dll')) (Join-Path $PSScriptRoot 'Test-D30-VIPTIME.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test-D30-VIPTIME.cs did not compile' }
    & $exe
    $code = $LASTEXITCODE
    $src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs'))
    $checks = [ordered]@{
        'Remote Repair asks VIP 2 and then repairs the worn gear, a separate answer from the warehouse' = ($src.Contains('VipLevelRefusal("Remote Repair", 2, user.VipLevel)') -and $src.Contains('user.NativeRepairAll()'))
        'the Remote Warehouse asks the VIP level of the city of its keeper and names the keeper as the other way' = ($src.Contains('VipLevelRefusal("The Remote Warehouse of this city", need, user.VipLevel)') -and $src.Contains('" Without it, go to the warehouse keeper."'))
    }
    foreach ($name in $checks.Keys) { if ($checks[$name]) { "PASS D30-VIPTIME $name" } else { "FAIL D30-VIPTIME $name"; $code = 1 } }
}
finally { Remove-Item -LiteralPath $out -Recurse -Force -ErrorAction SilentlyContinue }
if ($code) { exit 1 }
