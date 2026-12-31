# D30-COMBAT (T54, T29, T34): builds the compiled regression scripts\Test-D30-COMBAT.cs against the built Game server, runs it,
# and adds source checks for the attack intervals and for the experience of skills. Starts no server, client or database.
# Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D30-COMBAT.ps1
# T34 and T30: a skill earns experience from the damage on monsters and structures. A hit on a player gives none, for
# StarArrow and Heaven Blade as for every other skill. No source here says that 5987 gives any, so nothing was changed.
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$bin = (Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native" | Resolve-Path).Path
$out = Join-Path ([IO.Path]::GetTempPath()) ('d30-combat-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
try {
    foreach ($dll in Get-ChildItem -LiteralPath $bin -File | ? { $_.Extension -eq '.dll' -or $_.Name -eq 'Albetros.Game.exe' }) { Copy-Item -LiteralPath $dll.FullName -Destination $out }
    $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $exe = Join-Path $out 'CombatTest.exe'
    & $csc /nologo /platform:x86 /target:exe ('/out:' + $exe) ('/reference:' + (Join-Path $out 'Albetros.Game.exe')) ('/reference:' + (Join-Path $out 'Albetros.Core.dll')) (Join-Path $PSScriptRoot 'Test-D30-COMBAT.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test-D30-COMBAT.cs did not compile' }
    & $exe
    $code = $LASTEXITCODE
    $game = Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game'
    $attack = [IO.File]::ReadAllText((Join-Path $game 'Handlers\Attack\Handler.cs'))
    $formulas = (Get-ChildItem -LiteralPath (Join-Path $game 'Calculations') -Recurse -Filter *.cs | % { [IO.File]::ReadAllText($_.FullName) }) -join "`n"
    $uses = @([regex]::Matches($attack, 'Agility') | % { $attack.Substring($_.Index, 40) })
    $checks = [ordered]@{
        'T54 no formula reads Agility, and the attack code only prints it' = ($formulas -notmatch 'Agility' -and $uses.Count -gt 0 -and @([regex]::Matches($attack, '\w+\.Agility')).Count -eq @([regex]::Matches($attack, 'agility=" \+ striker\.Agility')).Count)
        'T54 the pause after a plain blow is 800 to 1000 ms and after an arrow 400 to 650 ms, for everybody' = ($attack.Contains('(user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(800, 1000));') -and $attack.Contains('(user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(400, 650));'))
        'T30 T34 a skill earns only from a monster or a structure that it hit' = ($attack.Contains('if (t.Hit && t.Dmg > 0 && t.Who is Monster)') -and $attack.Contains('else if (t.Hit && t.Dmg > 0 && t.Who is SOB && !WarGate(t.Who))') -and $attack.Contains('if (skillGain > 0) r.SkillExp(spellID,'))
        'T29 the shield of a player takes the hit before his life does' = ($attack.IndexOf('damage = attacked.AbsorbAzure(damage);') -gt 0 -and $attack.IndexOf('damage = attacked.AbsorbAzure(damage);') -lt $attack.IndexOf('uint before = attacked.Health;'))
    }
    foreach ($name in $checks.Keys) { if ($checks[$name]) { "PASS D30-COMBAT $name" } else { "FAIL D30-COMBAT $name"; $code = 1 } }
}
finally { Remove-Item -LiteralPath $out -Recurse -Force -ErrorAction SilentlyContinue }
if ($code) { exit 1 }
