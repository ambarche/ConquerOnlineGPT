# Integrated 5517 HUD checkpoint

Source base is the MonsterVitals 5517 workspace at a0a8aeb. Server/PacketHandler.cs copies NpcHudCorrection-20261212/Server/PacketHandler.cs, Player and Monster copy NpcHudFullCorrection-20261212/Server. The guest input and graphical probe start as copies of NpcHudFullCorrection-20261212. The source worktree is directly under WORLD-INTEGRATION-5517. No game assets or account material are published. IntegratedHud.patch combines the three reviewed incremental patches in their normalized tree.

The 5517 [10017] Update.cs writes a 12-byte header followed by 20 bytes per entry and a separate footer. Albetros.Core.Enum.UpdateType, GameUserAttrib10017 and WorldHeroAttributes agree on HP/Max HP 0/1, mana/max 2/3, money 4, EXP 5, job 7, stamina 8, stats 10, level 12, spirit/vitality/strength/agility 13 through 16 and CP 29. The actual 312-byte hydration frame matched all fields. The 5987 encoder stays separate. No new opcode or map override policy. The existing CalculateMaxLife and CalculateMaxMana also run on equipment recalculation.

The initial Windows git conversion to CRLF failed a staged hash check before the target was written. core.autocrlf=false retained normalized bytes. An IDE0008 error in WorldHudRuntime.cs was fixed with an explicit tuple. The first guest reported “GRAPHICAL FAIL InvalidOperationException: post-gear 10017 snapshot reaches real HUD” since it checked seed HP after three combat hits. LiveGauges now checks initial hydration separately and compares the HUD to current authoritative HP. The attached passing log uses the same product binaries and the corrected probe. Screenshots remain only on the owner device. The stats panel still needs its original artwork. Client-side HUD state is distinct from visual acceptance.

Executed on Ambaroski from the integration workspace. Earlier build failures were corrected before the final stage.

```powershell
$w='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261213'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice Hud
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice HudStyle
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Build-Integrated5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice LiveGauges
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Integrated5517.ps1" -Run
```

Each application verifies a complete source manifest, forward and reverse patches, source drift and backup hashes before writing. Rollback uses Before in reverse order, preserving the old pinned runtime. The host remains on JumpAuthority. No change to trust, grants or host data. No owner acceptance.
