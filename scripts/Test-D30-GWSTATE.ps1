# D30-GWSTATE (T9/T10, 29 Dec GW1): builds the compiled regression scripts\Test-D30-GWSTATE.cs against the built Game
# server, as scripts\phase6 builds its layout tests, runs it, and adds one source check for the scripted gate toggle.
# What the checks cover is written at the top of Test-D30-GWSTATE.cs. Starts no server, client or database.
# Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D30-GWSTATE.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$bin = (Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native" | Resolve-Path).Path
$out = Join-Path ([IO.Path]::GetTempPath()) ('d30-gwstate-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
try {
    foreach ($dll in Get-ChildItem -LiteralPath $bin -File | ? { $_.Extension -eq '.dll' -or $_.Name -eq 'Albetros.Game.exe' }) { Copy-Item -LiteralPath $dll.FullName -Destination $out }
    $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $exe = Join-Path $out 'GwStateTest.exe'
    & $csc /nologo /platform:x86 /target:exe ('/out:' + $exe) ('/reference:' + (Join-Path $out 'Albetros.Game.exe')) ('/reference:' + (Join-Path $out 'Albetros.Core.dll')) (Join-Path $PSScriptRoot 'Test-D30-GWSTATE.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test-D30-GWSTATE.cs did not compile' }
    & $exe
    $code = $LASTEXITCODE
    $src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Events\GuildWar.cs'))
    $toggle = $src.Substring($src.IndexOf('private static bool ToggleGate(uint uid)')); $toggle = $toggle.Substring(0, $toggle.IndexOf('return true;'))
    $player = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Objects\Player.cs')); $npc = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Npc.cs'))
    if ($player.Contains('if (gate.BrokenGate && !GuildWar.CanRepairGate(this)) return "";') -and $player.Contains('if (offeredGateRepair) return RepairOption;')) { 'PASS D30-GWSTATE a fallen gate offers the leader of the holder the repair and a deputy only the entry' } else { 'FAIL D30-GWSTATE the gate page'; $code = 1 }
    if ($npc.Contains('Would you like to repair the damaged gate? It costs " + GuildWar.RepairPrice')) { 'PASS D30-GWSTATE the repair page names the price in guild silver' } else { 'FAIL D30-GWSTATE the repair page has no price'; $code = 1 }
    if ($toggle.Contains('if (gate == null || gate.BrokenGate) return false;')) { 'PASS D30-GWSTATE a scripted toggle (non-5987 clients) leaves a fallen gate fallen' } else { 'FAIL D30-GWSTATE a scripted toggle closes a fallen gate'; $code = 1 }
}
finally { Remove-Item -LiteralPath $out -Recurse -Force -ErrorAction SilentlyContinue }
if ($code) { exit 1 }
