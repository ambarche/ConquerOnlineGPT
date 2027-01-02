# XPLEARN: what the Warrior teacher 10001 and the Trojan teacher 10022 teach with option 4 (the XP bundle). Runs
# Database.ClassNpcChange.For of the built game server (build-next in the Relay stage, or build) with known skills, and
# checks the page text in Npc.cs. Starts no server and opens no database. Run with 32-bit PowerShell (SysWOW64).
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot; $out = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$all = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'; $script:passed = 0; $script:total = 0
function Check([string]$name, $good) { $script:total++; if ($good) { $script:passed++; "PASS XPLEARN $name" } else { "FAIL XPLEARN $name" } }
$game = [Reflection.Assembly]::LoadFrom("$repo\$out\ClassicEvolution.Native\Albetros.Game.exe")
$types = try { $game.GetTypes() } catch [Reflection.ReflectionTypeLoadException] { $_.Exception.Types | Where-Object { $_ } }
$change = @($types | Where-Object { $_.Name -eq 'ClassNpcChange' })[0]
$skill = @($types | Where-Object { $_.Name -eq 'ProficiencySpellStructure' })[0]
$for = $change.GetMethod('For', $all)
$idsField = @($change.GetFields($all) | Where-Object { $_.FieldType -eq [uint16[]] })[0]
Check 'the plan and its list of skills are found' ($null -ne $for -and $null -ne $idsField -and $null -ne $skill)
function Plan([uint32]$npc, [uint32]$option, [byte]$job, [uint16[]]$known) {
    $dict = [Activator]::CreateInstance([Collections.Generic.Dictionary``2].MakeGenericType([uint16], $skill))
    foreach ($id in $known) { $dict.Add($id, [Activator]::CreateInstance($skill, [object[]]@([uint16]$id, [uint16]4, [uint32]0))) }
    $p = $for.Invoke($null, [object[]]@($npc, $option, $job, [byte]120, $dict))
    if ($null -eq $p) { 'none' } else { (@($idsField.GetValue($p)) | Sort-Object) -join ',' }
}
Check 'a Warrior who knows none gets all four XP skills' ((Plan 10001 4 25 @()) -eq '1015,1020,1025,1040')
Check 'a Warrior who knows Accuracy from the Trojan gets the other three (was refused)' ((Plan 10001 4 25 @(1015)) -eq '1020,1025,1040')
Check 'a Warrior who knows two gets the two that are missing' ((Plan 10001 4 25 @(1015, 1025)) -eq '1020,1040')
Check 'a Warrior who knows all four gets nothing and nothing is saved' ((Plan 10001 4 25 @(1015, 1020, 1025, 1040)) -eq 'none')
Check 'a Trojan who was a Warrior and knows Accuracy gets Cyclone (was refused)' ((Plan 10022 4 15 @(1015, 1020, 1025, 1040)) -eq '1110')
Check 'a Trojan who knows none gets Cyclone and Accuracy' ((Plan 10022 4 15 @()) -eq '1015,1110')
Check 'a Trojan who knows both gets nothing' ((Plan 10022 4 15 @(1110, 1015)) -eq 'none')
Check 'other classes still get nothing from these teachers' ((Plan 10001 4 15 @()) -eq 'none' -and (Plan 10022 4 25 @()) -eq 'none' -and (Plan 10001 4 45 @()) -eq 'none')
Check 'the other lessons of the teachers still refuse a known skill' ((Plan 10001 5 25 @(1051)) -eq 'none' -and (Plan 10022 5 15 @(1270)) -eq 'none')
Check 'the other lessons still teach an unknown skill' ((Plan 10001 5 25 @()) -eq '1051' -and (Plan 10022 5 15 @()) -eq '1270')
$npc = [IO.File]::ReadAllText("$repo\src\ClassicEvolution.NativeBaseline\Game\Handlers\Npc.cs")
Check 'the page says so only when all XP skills are known, not after a failed save' ($npc -match '(?s)bool done=user\.TryNativeClassNpcChange\(npcID,linkBack,out lesson\);\s*(//[^\n]*\n\s*)+if\(!done && lesson==null && linkBack==4 && \(npcID==10001 \|\| npcID==10022\) &&\s*Database\.ClassNpcChange\.Eligible\(npcID,user\.Profession\) && user\.Skills!=null &&\s*Database\.ClassNpcChange\.For\(npcID,linkBack,user\.Profession,user\.Level,user\.Skills\)==null\)\s*lesson="You have already learned all of these XP skills\.";')
"XPLEARN=$script:passed/$script:total" + $(if ($script:passed -eq $script:total) { ' PASS' } else { ' FAIL' })
if ($script:passed -ne $script:total) { exit 1 }
