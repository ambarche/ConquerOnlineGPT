# Also run by Test-NativeItems.ps1.
$game = Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game'
$cast = Get-Content -Raw -LiteralPath "$game/Handlers/Attack/Handler.cs"
$move = Get-Content -Raw -LiteralPath "$game/Packet/PacketHandler.cs"
if ($cast -notmatch '(?s)if \(replacingShape && \(!caller5987.ContainsFlag1\(Effect1.StartXp\).*?!= 1270 && packet.MagicType != 1280 && packet.MagicType != 1350.*?if \(replacingShape\)\s*{[^}]+!changer.TrySpendXp\(spell\)\) return;\s*changer.Transformation = 0;.*?changer.BeginShape\(form, spell.Duration\)') {
    throw 'SK10 requires XP payment before restoring own life and entering the next form'
}
if ($move -notmatch '(?s)quickShape = user.Shaped && \(look == 213 \|\| look == 273 \|\| look == 373 \|\| look == 207 \|\| look == 267\);.*?look == 0 && lastJumpInQuickShape\)\) \? 270u : JumpPause\(fast\);.*?user.LastClientJump, pause\).*?lastJumpInQuickShape = quickShape;') {
    throw 'SK10 Elf and Hare jumps must use the measured interval through one final landing'
}
