param([switch]$ResumeOverlay)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$overlay = Join-Path $root 'ChatControlsResumeServer'
$baseline = Join-Path $overlay 'FamilyBaseline'
$build = Join-Path $overlay 'Build-Family'
$encoding = [Text.UTF8Encoding]::new($false)
$files = @('PacketHandler.cs', 'Player.cs', 'LegacyClanChat.cs')
$added = @('LegacyFamilyStore.cs', 'LegacyFamilyPackets.cs', 'LegacyFamilyHandler.cs', 'LegacyFamilyPlayer.cs')

function Replace-Once([string]$Text, [string]$Old, [string]$New) {
    if ([regex]::Matches($Text, [regex]::Escape($Old)).Count -ne 1) { throw "Source anchor mismatch: $Old" }
    return $Text.Replace($Old, $New)
}

if (!(Test-Path -LiteralPath $baseline)) {
    foreach ($name in $added) { Get-Item -LiteralPath (Join-Path $overlay $name) | Out-Null }
    $updates = @{}
    $text = [IO.File]::ReadAllText("$overlay\PacketHandler.cs").Replace("`r`n", "`n")
    $text = Replace-Once $text 'public class PacketHandler' 'public partial class PacketHandler'
    $text = Replace-Once $text '                        #region 2031:2032: Npc Usage' @'
                        case LegacyFamilyPackets.Opcode:
                            HandleLegacyFamily(packet);
                            break;
                        #region 2031:2032: Npc Usage
'@
    $text = Replace-Once $text '                                RequestNpc npc = ptr;' @'
                                if (TryOpenFamilyDialog(packet)) break;
                                RequestNpc npc = ptr;
'@
    $text = Replace-Once $text '                                NpcReply npc = ptr;' @'
                                if (TryAnswerFamilyDialog(packet)) break;
                                NpcReply npc = ptr;
'@
    $updates['PacketHandler.cs'] = $text

    $text = [IO.File]::ReadAllText("$overlay\Player.cs").Replace("`r`n", "`n")
    $text = Replace-Once $text 'public sealed class Player : Entity' 'public sealed partial class Player : Entity'
    $previousBalanceWrite = @'
                _money = value;
                Send(Packet.UpdatePacket.Create(UID, UpdateType.Money, _money));
                //Database.ModifyCharacter(value, "Money", UID);
'@
    $lockedBalanceWrite = @'
                lock (persistenceGate)
                {
                    _money = value;
                    Send(Packet.UpdatePacket.Create(UID, UpdateType.Money, _money));
                }
'@
    $text = Replace-Once $text $previousBalanceWrite $lockedBalanceWrite
    $updates['Player.cs'] = $text
    $text = [IO.File]::ReadAllText("$overlay\LegacyClanChat.cs").Replace("`r`n", "`n")
    $updates['LegacyClanChat.cs'] = Replace-Once $text 'internal static class LegacyClanChat' 'internal static partial class LegacyClanChat'

    New-Item -ItemType Directory -Path $baseline | Out-Null
    foreach ($name in $files) {
        Copy-Item -LiteralPath "$overlay\$name" -Destination "$baseline\$name"
        [IO.File]::WriteAllText("$overlay\$name", $updates[$name], $encoding)
    }
} elseif (!$ResumeOverlay) {
    throw 'Existing Family source staging is present. Inspect it before resuming.'
}

New-Item -ItemType Directory -Path $build -Force | Out-Null
$plan = [IO.File]::ReadAllText("$overlay\Game.rsp")
$plan = Replace-Once $plan ('/out:"' + "$overlay\Build\Albetros.Game.exe" + '"') ('/out:"' + "$build\Albetros.Game.exe" + '"')
$plan += [Environment]::NewLine + (($added | ForEach-Object { '"' + (Join-Path $overlay $_) + '"' }) -join [Environment]::NewLine)
[IO.File]::WriteAllText("$build\Game.rsp", $plan, $encoding)
$dotnet = Join-Path (Split-Path -Parent $root) 'dotnet\dotnet.exe'
$csc = Join-Path (Split-Path -Parent $root) 'dotnet\sdk\10.0.403\Roslyn\bincore\csc.dll'
$ErrorActionPreference = 'Continue'
& $dotnet $csc "@$build\Game.rsp" *> "$build\GameBuild.log"
$code = $LASTEXITCODE
Get-Content -LiteralPath "$build\GameBuild.log"
"GAME_COMPILER_EXIT=$code"
if ($code -ne 0) { exit $code }
if (Select-String -LiteralPath "$build\GameBuild.log" -Pattern '\b(?:warning|error)\s+\w+\d+' -Quiet) { exit 1 }
'PASS Game build with zero errors and zero warnings'
Get-FileHash -LiteralPath "$build\Albetros.Game.exe" | ForEach-Object { "GAME_SHA256 $($_.Hash)" }
