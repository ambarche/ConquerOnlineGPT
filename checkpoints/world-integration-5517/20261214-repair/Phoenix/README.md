# Phoenix approach, equipment and panel input

Base is the verified 8e8b3b9 panel source and the original NpcHudCorrection-20261212 Equipment.cs. Integrated5517-20261214 is a separate repair directory. Use IntegratedRepair.patch as an aggregate code review diff, or the ordered Equip, RetailRole, RoleStyle, RepairProbe, PanelFocus, MapFrame patch and JSON pairs. Do not apply both forms. Each slice ran through Apply-Integrated5517.ps1 -Slice NAME with a forward/reverse applicability check and backup under Before. Original Windows inputs and private art stay on Ambaroski. Revert in reverse order with matching backups only after checking current hashes. No host deployment or database migration in this slice.

The public item catalog resolves r_weapon 601000. Both c3/mesh/601000.c3 and c3/texture/601000.dds are absent from the available-maps payload in both lookup modes. Check-Content.ps1 reproduced all four misses. Build pins both original local files, checks the embedded copies and preserves the signed catalog authority. The original EquipItem used the nonexistent Durability column. The verified field is Dura. 5517 item moves now share the locked item position transaction, slot checks, owner checks, durable readback and publication. No item schema changes.

The first graphical run reproduced a separate InvalidDataException in DdsImageReader.ReadCompressedLayout after the 10052 paid service had committed. The corrected run identifies the affected map objects in newbie-v. They decode with the existing DXT3 missing-linear-size compatibility flag. Other DDS checks remain active. Host records place SESSION_CLEANUP_STEPS_PASS after LEGACY_NPC_TRAVEL, not before. The service script stages the player at 1011 (11,376). This is distinct from crossing the 1011 (5,376) portal.

The movement change limits panel pointer interception to original panel rectangles. Click-through, chat and movement with these panels still need dedicated regression coverage. The earlier Run-20261213-005730-348 proves the previous Button41, separate Skills and F-key behavior only.

## Windows commands from WORLD-INTEGRATION-5517

```powershell
Set-Location '.\Integrated5517-20261214'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Check-Content.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Integrated5517.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Stage-Integrated5517.ps1 -Run
```

The initial client build reported IDE0011 and IDE0055 on four new if statements. RoleStyle corrected the formatting. The final build and probe both had zero errors and warnings. The probe uses only a guest snapshot, disposable identities, the TLS/signature-checked catalog and real graphics. The receipt intentionally retains the negative run. The second run includes the database restart, persistence readback and reauthentication. No owner QA or host promotion implied.
