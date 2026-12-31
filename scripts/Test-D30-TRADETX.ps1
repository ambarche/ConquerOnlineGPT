# D30-TRADETX (T61): builds the compiled regression scripts\Test-D30-TRADETX.cs against the built Game server, as
# scripts\phase6 builds its layout tests, runs it, and adds source checks for CommitNativeExchange in Player.cs.
# What the checks cover is written at the top of Test-D30-TRADETX.cs. Starts no server, client or database.
# Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D30-TRADETX.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$bin = (Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native" | Resolve-Path).Path
$out = Join-Path ([IO.Path]::GetTempPath()) ('d30-trade-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
try {
    foreach ($dll in Get-ChildItem -LiteralPath $bin -File | ? { $_.Extension -eq '.dll' -or $_.Name -eq 'Albetros.Game.exe' }) { Copy-Item -LiteralPath $dll.FullName -Destination $out }
    $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $exe = Join-Path $out 'TradeTxTest.exe'
    & $csc /nologo /platform:x86 /target:exe ('/out:' + $exe) ('/reference:' + (Join-Path $out 'Albetros.Game.exe')) ('/reference:' + (Join-Path $out 'Albetros.Core.dll')) (Join-Path $PSScriptRoot 'Test-D30-TRADETX.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test-D30-TRADETX.cs did not compile' }
    & $exe
    $code = $LASTEXITCODE
    $src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Objects\Player.cs'))
    $ex = $src.Substring($src.IndexOf('private static Database.ItemMoveResult CommitNativeExchange(')); $ex = $ex.Substring(0, $ex.IndexOf('internal bool TryConsumeNativeArrows('))
    $flat = ($ex -replace '//[^\r\n]*','') -replace '\s+', ' '
    $locks = 'var first = a.UID < b.UID ? a : b; var second = a.UID < b.UID ? b : a; lock (first.persistenceGate) lock (second.persistenceGate) {'
    $guard = 'if (result == Database.ItemMoveResult.Committed) { try { if (!owns() || !same(a, sa) || !same(b, sb) || !offered(a, giveA) || !offered(b, giveB)) throw new InvalidOperationException("Trade publication state changed"); '
    $publish = [regex]::Match($flat, [regex]::Escape($guard) + '(?<body>[^{}]+)\}')
    $writes = '[ab]\.(?:Inventory\.(?:Remove|Add)\(|_(?:money|cp) = )'
    $body = $publish.Groups['body'].Value
    $checks = [ordered]@{
        'both players are locked in UID order' = $flat.Contains($locks)
        'bag and balance writes follow settlement and the committed state check' = (
            $publish.Success -and $flat.Substring(0,$publish.Index).Contains('result = Database.ExecuteTradeSettlement(connection, sa, sb, owns);') -and
            [regex]::Matches($flat,$writes).Count -eq 8 -and [regex]::Matches($body,$writes).Count -eq 8 -and
            $body -cmatch 'a\.Inventory\.Remove.*b\.Inventory\.Remove.*b\.Inventory\.Add.*a\.Inventory\.Add.*a\._money = am; a\._cp = ac; b\._money = bm; b\._cp = bc;')
        'an uncertain commit quarantines both sessions' = ($ex.Contains('System.Threading.Interlocked.Exchange(ref a.itemPositionUncertain, 1);') -and $ex.Contains('System.Threading.Interlocked.Exchange(ref b.itemPositionUncertain, 1);'))
        'free, locked and suspicious items are never offered' = $ex.Contains('!i.Free && !i.Locked && !i.Suspicious')
    }
    foreach ($name in $checks.Keys) { if ($checks[$name]) { "PASS D30-TRADETX $name" } else { "FAIL D30-TRADETX $name"; $code = 1 } }
}
finally { Remove-Item -LiteralPath $out -Recurse -Force -ErrorAction SilentlyContinue }
if ($code) { exit 1 }
