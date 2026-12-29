# D29-LOOT (X29-04): things that fall at an ordinary PvP death can be picked up by anyone at once. Starts no server, client or database.
# Uses the real Database.GroundEscrow of the built Game server and checks that Player.DropItems hands it LootOwner 0.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-LOOT.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$escrowType = $game.GetType('Albetros.Game.Database+GroundEscrow', $true)
$claim = $escrowType.GetMethod('CanClaim', $all)
$t0 = [DateTime]::new(2026, 12, 29, 12, 0, 0, [DateTimeKind]::Utc).Ticks; $sec = [TimeSpan]::TicksPerSecond
$victim = [uint32]10000045; $killer = [uint32]10000046; $other = [uint32]10000047
function Escrow([uint32]$loot) { $escrowType.GetConstructors($all)[0].Invoke([object[]]@([uint32]5001, $victim, [uint32]1002, [uint16]300, [uint16]278, $loot, [long]$t0, [long]($t0 + 50 * $sec))) }
function Can($e, [uint32]$who, [long]$at) { [bool]$claim.Invoke($e, [object[]]@($who, $at)) }

$public = Escrow 0
Check 'D29-LOOT public drop: the killer and any other player may pick it up at once' ((Can $public $killer ($t0 + 1)) -and (Can $public $other ($t0 + 1)) -and (Can $public $victim ($t0 + 1)))
Check 'D29-LOOT public drop: nobody before it lands, nobody after 50 s, never owner 0' (!(Can $public $other ($t0 - 1)) -and !(Can $public $other ($t0 + 50 * $sec)) -and !(Can $public 0 ($t0 + 1)))
# Negative control: the escrow rule itself is unchanged, an owned drop still waits 20 s for others.
$owned = Escrow $killer
Check 'D29-LOOT control: an owned drop is the owner''s for 20 s, then anyone''s' ((Can $owned $killer ($t0 + 1)) -and !(Can $owned $other ($t0 + 10 * $sec)) -and (Can $owned $other ($t0 + 21 * $sec)))

$p = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Objects\Player.cs'))
$drop = $p.Substring($p.IndexOf('public void DropItems(Entity killer)')); $drop = $drop.Substring(0, $drop.IndexOf('if (MapID == 700)'))
Check 'D29-LOOT DropItems gives LootOwner 0 to every native death drop' ($drop.Contains('uint lootOwner = 0;') -and !$drop.Contains('killer is Player ? killer.UID') -and
    ([regex]::Matches($drop, 'TryNativeGroundDrop\(item, lootOwner, true\)')).Count -eq 2)
Check 'D29-LOOT unchanged: no loot on 1038, PK fields keep the bag, prison and event maps keep worn things' ($drop.Contains('if (MapID == 1038) return;') -and
    $drop.Contains('if (!mp.ContainsFlag(MapTypeFlags.PkField))') -and $drop.Contains('mp.ContainsFlag(MapTypeFlags.PrisonMap)'))
Check 'D29-LOOT unchanged: detained equipment goes to the Confiscator, never to the ground' ($p.Contains('if (!TryNativeGroundDrop(item, 0, true, kept)) return false;') -and
    $p.Contains('if (detained == null) SendToScreen(Packet.GroundItem.Create('))
Check 'D29-LOOT unchanged: free (bound) and locked things never fall' $p.Contains('if (detained == null && (!Database.GroundRecoveryReady || item.Free || item.Locked) || map == null ||')
"D29_LOOT " + $(if ($failed -eq 0) { "PASS $count/$count" } else { "FAIL $($count - $failed)/$count" })
if ($failed -ne 0) { exit 1 }
