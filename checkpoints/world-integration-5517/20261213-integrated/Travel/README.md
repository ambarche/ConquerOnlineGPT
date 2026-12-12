# 5517 dialog authorization and map transitions

The source baseline is 49300edd5cfdd5bf71a8d35ff993cf827ee017ba. Copy the GameServer.cs named in the original Game.rsp to Integrated5517-20261213/Server before applying. The upstream server and the running JumpAuthority tree are unchanged. IntegratedTravel.patch is the complete delta. The split patches use the order below. Do not apply both forms.

Original Albetros [10010] Data actions 86/85 publish destination and coordinates, followed by [1110] MapInfo. Legacy client drops scene-specific work, retires old roles and textures, awaits matching map information and creates the next DMap on the same authenticated session. It uses the new ID on subsequent movement. Original 2031/2032 framing feeds the existing published-option latch, with a dedicated ClanOfficer handler. Conductress services are limited to the five pinned scripts (10050, 10051, 10052, 10053, 10056), original eligibility and destination guards, and the existing serializable currency/position transaction.

Verified on 10050 option 6 with two isolated real logins. Only the guest NPC proximity, account, monster and gate fixture rows are adjusted. Alice moves from 1002 to 1036 (211,196), pays 100 once, sends a whisper across maps and jumps to 212,196. Unpublished and repeated answers cannot bill. Graceful DB snapshot remains 1036 212 196 1249900 321 across a database restart. Market has RecordDisable (4 in the referenced Albetros.Core). ValidateWorldSpawn restores the previous map's portal. The probe compares the second authenticated entry with the guest cq_map data, including currency. No change to the spawn policy.

Earlier failing runs are preserved. A plain read lock prevented entering the write boundary. Use RunNativeReceive on owned legacy sessions before frame dispatch. The next two probe errors exposed a wrong expectation of Market re-entry and zero-padded portal columns. The final fixture reads numeric columns and independently checks the map flags and previous map. Run-20261213-004513-711 completed 65 and 16 graphical assertions at 1024×768 and 800×600, two graceful stops and SANDBOX_EXIT=0. This is internal evidence. Other routes, dynamic map entry, concurrency at scale, full services/monster acceptance and host promotion remain [UNVERIFIED].

Windows PowerShell commands from the verified workspace, with the sibling Hud scripts reused. The individual patch invocations used the following order. The last build preceded the two fixture-only portal corrections. Restore backed-up files from Before in reverse order after checking their hashes. No live data conversion is involved.

```powershell
$w='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261213'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice MapTravel
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice MapStyle
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice Market
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice MarketFlow
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice MarketProbe
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice TravelLock
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Build-Integrated5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice ReturnPortal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice PortalNumbers
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Integrated5517.ps1" -Run
```
