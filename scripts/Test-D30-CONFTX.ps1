# D30-CONFTX (T25): builds the compiled regression scripts\Test-D30-CONFTX.cs against the built Game server, as
# scripts\phase6 builds its layout tests, runs it, and adds source checks for UseConfiscator in Player.cs.
# What the checks cover is written at the top of Test-D30-CONFTX.cs. Starts no server, client or database.
# Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D30-CONFTX.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$bin = (Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native" | Resolve-Path).Path
$out = Join-Path ([IO.Path]::GetTempPath()) ('d30-conf-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
try {
    foreach ($dll in Get-ChildItem -LiteralPath $bin -File | ? { $_.Extension -eq '.dll' -or $_.Name -eq 'Albetros.Game.exe' }) { Copy-Item -LiteralPath $dll.FullName -Destination $out }
    $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $exe = Join-Path $out 'ConfTxTest.exe'
    & $csc /nologo /platform:x86 /target:exe ('/out:' + $exe) ('/reference:' + (Join-Path $out 'Albetros.Game.exe')) ('/reference:' + (Join-Path $out 'Albetros.Core.dll')) (Join-Path $PSScriptRoot 'Test-D30-CONFTX.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test-D30-CONFTX.cs did not compile' }
    & $exe
    $code = $LASTEXITCODE
    $src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Objects\Player.cs'))
    $use = $src.Substring($src.IndexOf('internal void UseConfiscator(uint id, bool redeem)')); $use = $use.Substring(0, $use.IndexOf('internal bool TryNativeGroundDrop('))
    # Match complete nested blocks so a closing lock brace before payment cannot pass.
    $flat = $use -replace '\s+', ' '
    $read = [regex]::Escape('lock (persistenceGate) { try { kept = Database.Detentions("ID={0}", id).FirstOrDefault();')
    $pay = [regex]::Escape('if (!TryNativePayment(0, c => Database.SettleDetention(c, kept, redeem, UID, bag), cost)) return;')
    $blocks = '(?:[^{}]|\{[^{}]*\})*?'
    $scope = 'Action execute = \(\) => \{' + $blocks + $read + '[^{}]*\}' + $blocks + $pay + $blocks +
        '\} \}; if \(Kernel\.ExclusiveItemWorldBoundaryHeld\) execute\(\); else if \(!Kernel\.TryRunExclusiveItemMutation\(execute\)\)'
    $checks = [ordered]@{
        'a redeem pays the price, a claim of CPs is paid the price and a claim of the item pays nothing' = $use.Contains('long cost = redeem ? kept.Price : kept.Item == 0 ? -(long)kept.Price : 0;')
        'the CPs and the entry change in one payment transaction' = $use.Contains('if (!TryNativePayment(0, c => Database.SettleDetention(c, kept, redeem, UID, bag), cost)) return;')
        'the entry is read and settled under the persistence gate inside the item world boundary' = ($flat -cmatch $scope)
        'an item already in the bag is never added twice' = $use.Contains('if (item != null && Inventory.ContainsKey(item.UniqueID)) return;')
        'a session that ended during the payment is disconnected, not told it worked' = $use.Contains('if (!CanAcceptSessionInput()) { Disconnect(false); return; }')
    }
    foreach ($name in $checks.Keys) { if ($checks[$name]) { "PASS D30-CONFTX $name" } else { "FAIL D30-CONFTX $name"; $code = 1 } }
}
finally { Remove-Item -LiteralPath $out -Recurse -Force -ErrorAction SilentlyContinue }
if ($code) { exit 1 }
