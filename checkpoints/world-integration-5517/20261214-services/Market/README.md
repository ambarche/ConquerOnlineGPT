# Market dialog and booth ownership

Apply after Merchants. The local server overlay gained Server/PlayerShop.cs copied from the existing ManagedLegacyIntegration-Checkpoint02-20261206 Albetros.Game/Objects/PlayerShop.cs, normalized SHA-256 B16844986F3BEC5EE95A47E20E6F292DAC1B636540B21208B8094DC6748A6E77. MarketServices.patch followed by MarketProbe.patch were applied with the backup and reverse checks. IntegratedMarket.patch combines both for review. Scripts not changed in this slice are in ../Merchants. Hash tables refer to the private original working tree. Windows originals and generated assets remain local.

- zf5517 MsgAction.CREATE_BOOTH and Player Booth.Create match Albetros PlayerShop.StartVending on exact flag offset. The existing server owner validates the actual flag, occupancy, map, and character. A rejected creation no longer dereferences an absent carpet. The NPC dialog choices are server-local links published by the existing NpcTalk handler. The flags transition 16 / 1086 to 14 / 406 and back using the original Npc owner. New item listings at flag 174 are gated pending a verified atomic transfer contract. No claim of player shop trade completion.
- LadyLuck 923 uses 10 original cq_action dialog rows extracted locally from the pinned zf5517 DB dump. Face42 resolves via NpcFace.ani. Only rules and exit are published. The static lottery map has eight box IDs 5669 through 5671 and 5675 through 5679 without matching Albetros scripts. Map 700 also occurs in dynamic matches. The 22/1 and 44/36 eligibility counters, daily limit, ticket settlement, draw and reward transactions must be verified end to end before enabling admission.
- The guest places a copy of flag 174 at X=209, Y=196 to match the existing arrival. LadyLuck stays at the original X=212, Y=188. A pair of authenticated players travel, receive competing options, one opens and the other cannot capture or close the owner's booth. The owner restores the original flag. SQL readback verifies only one travel charge per account. MarketServer.log contains a filtered excerpt with the SHA-256 of each complete Windows log. Run-20261214-141253-770.log is a normalized text export. The receipt records pre-run build pins. No host acceptance or deployment.

~~~powershell
$w='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261214B'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Extract-LadyLuck.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice MarketServices
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Build-Integrated5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Extract-Market.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice MarketProbe
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Build-Integrated5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Integrated5517.ps1" -Run
~~~
