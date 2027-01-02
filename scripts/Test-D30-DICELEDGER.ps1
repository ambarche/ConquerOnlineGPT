# D30-DICELEDGER (T49): builds the compiled regression scripts\Test-D30-DICELEDGER.cs against the built Game server, as
# scripts\phase6 builds its layout tests, runs it, and adds source checks for the table ledger in PacketHandler.cs.
# What the checks cover is written at the top of Test-D30-DICELEDGER.cs. Starts no server, client or database.
# Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D30-DICELEDGER.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$bin = (Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native" | Resolve-Path).Path
$out = Join-Path ([IO.Path]::GetTempPath()) ('d30-dice-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
try {
    foreach ($dll in Get-ChildItem -LiteralPath $bin -File | ? { $_.Extension -eq '.dll' -or $_.Name -eq 'Albetros.Game.exe' }) { Copy-Item -LiteralPath $dll.FullName -Destination $out }
    $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $exe = Join-Path $out 'DiceLedgerTest.exe'
    & $csc /nologo /platform:x86 /target:exe ('/out:' + $exe) ('/reference:' + (Join-Path $out 'Albetros.Game.exe')) ('/reference:' + (Join-Path $out 'Albetros.Core.dll')) (Join-Path $PSScriptRoot 'Test-D30-DICELEDGER.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test-D30-DICELEDGER.cs did not compile' }
    & $exe
    $code = $LASTEXITCODE
    $src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs'))
    $bet = $src.Substring($src.IndexOf('private void BetDice(byte[] frame)')); $bet = $bet.Substring(0, $bet.IndexOf('private static void CloseDiceRound()'))
    $close = $src.Substring($src.IndexOf('private static void CloseDiceRound()')); $close = $close.Substring(0, $close.IndexOf('internal static string DiceOutcome('))
    $snap = $close.Substring(0, $close.IndexOf('int first = roll[16]'))
    $join = $src.Substring($src.IndexOf('private void DiceRequest(bool join)')); $join = $join.Substring(0, $join.IndexOf('internal void TickDice()'))
    $checks = [ordered]@{
        'one roll takes the table once and clears it under its lock, so no seat is settled twice' = ($snap.Contains('entries = diceBets.ToArray();') -and ($close -match 'finally\s*\{\s*lock \(diceTable\)\s*\{\s*diceBets\.Clear\(\);[^{}]*settlingDice = false;\s*\}\s*\}') -and $snap.Contains('settlingDice = true;'))
        'no chip is placed or taken back while a roll is settled or the countdown is over' = $bet.Contains('if (settlingDice || sendCountdown || watchingUntil != diceEnd || DateTime.UtcNow >= diceEnd)')
        'a cancel takes back the whole stake of its side and only that' = ($bet.Contains('if (bets[side] != amount) refusal = "That stake has changed.";') -and $bet.Contains('else bets[side] = 0;'))
        'a chip that leaves too little silver for all stakes and the win is taken back' = ($bet.Contains('if (!DiceFunds(user.Money, bets[0], bets[1]))') -and $bet.Contains('bets[side] -= amount;'))
        'leaving the table drops the bets of that seat' = $join.Contains('lock (diceTable) if (!settlingDice) diceBets.Remove(this);')
        'a seat that left or whose session is gone is not settled' = $close.Contains('if (seat.NativeRegistered() && seat.user.MapID == entry.Value.MapId && seat.NearDiceKing())')
    }
    foreach ($name in $checks.Keys) { if ($checks[$name]) { "PASS D30-DICELEDGER $name" } else { "FAIL D30-DICELEDGER $name"; $code = 1 } }
}
finally { Remove-Item -LiteralPath $out -Recurse -Force -ErrorAction SilentlyContinue }
if ($code) { exit 1 }
