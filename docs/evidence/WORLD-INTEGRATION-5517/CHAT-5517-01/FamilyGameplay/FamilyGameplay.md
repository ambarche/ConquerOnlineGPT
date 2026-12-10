# CHAT-5517-01 Family gameplay

## Contracts

- zf5517 `MsgFamily` qualifies actions 1, 4, 9–12, 22 and 23, including the family ID used for accepting an invitation and the fixed-width member name used for removal. The Albetros handlers require a current admitted session, a matching invitation from the current peer session, and current leadership at commit. The database owns membership. Action 21 exists in the reference enum and its handler is empty. Leadership transfer remains `[UNVERIFIED]`.
- zf5517 `zf.sql` associates the ClanOfficer, NPC 1211 on map 1002, with action 110026 for 15-character entry, action 110030/type 901 for founding, and action 110311/type 902 for dissolution. The verified founding parameters are level 50, 500,000 silver and 250,000 initial donation. The staged client sends an ASCII ClanOfficer edit through its existing 2032 path. The staged server checks that the actual ClanOfficer is nearby and the answer matches the current published dialog.
- The existing InnoDB mappings identify a character by `cq_family_attr.id` and a clan by `cq_family.id`. Founding settles the clan, leader role, donation and silver in one transaction. Joining, spouse attachment, kick, leave and dissolution have transaction boundaries. The original six-core-member limit and leader-only dissolution rule are enforced.
- Wire and gameplay reference files were inspected in the local `OpenConquerEmulator5517-Evaluation` copy. The reference credits Felipe Vieira Vendramini, Cristian Ocaña Soler and Gareth Jensen. [Reference repository notice](zf5517-LICENSE.txt)

## Results

The MySQL 8.4 fixture passed 23 transactional assertions through the compiled Game assembly, including rollback after session revocation and concurrent joining. That run then hit a PowerShell array wrapper error in the test's packet handoff. The retry reused the fixture's committed rows after restart and passed 3 persistence and 5 codec assertions, exit 0. The Client's initial format check failed at the two new property initializers. After formatting, the Client and Game builds each finished with 0 errors and 0 warnings. The Client codec probe passed 7 checks. [Gameplay receipt](FamilyGameplay.log) · [Restart and codec receipt](FamilyGameplay.Resume.log) · [Client build](ClientBuild.log) · [Client probe](ClientProbe.log)

The staged Game `IsolatedRuntime-CHAT-FAMILY` passed the inherited pinned launcher preflight. `Candidate-ChatFamily` passed the signed catalog and file pin checks at sequence `1796921322`. Runtime activation and authenticated Login → World → Chat acceptance remain pending. The live ClanOfficer placement, rendered dialog, peer invitation/delivery, all channels and the end-to-end restart scenario are open. [Game receipt](GameCandidateReceipt.json) · [Client receipt](ClientCandidateReceipt.json)

## Commands

```powershell
$repo = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479'
$base = "$repo\WORLD-INTEGRATION-5517"
$dotnet = "$repo\dotnet\dotnet.exe"
$authority = "$repo\REUSE-MOVEMENT-09\StableRealm\Public\authority.json"
$fixture = "$base\ChatControlsResumeServer\FamilySchemaFixture-c14e4a2c395f4e8c86039b0201c9872d"
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$base\Build-ChatFamilyGame.ps1"
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$base\Stage-ChatFamilyGame.ps1"
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$base\Check-ChatFamilyGameplay.ps1" -FixtureDirectory $fixture
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$base\Check-ChatFamilyGameplay.ps1" -FixtureDirectory $fixture -ResumeSchema chat_gameplay_296908bd428b
& $dotnet build "$base\Source\src\OpenConquer.Client\OpenConquer.Client.csproj" -c Release --no-restore "-p:ClassicChatArtworkRoot=$base\ChatEmotionArtwork-Verified" "-p:OpenConquerCatalogAuthorityFile=$authority"
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$base\Stage-ChatFamilyClient.ps1"
```

[Game source patch](ChatFamilyGame.patch) · [Client source patch](ChatFamilyClient.patch)
