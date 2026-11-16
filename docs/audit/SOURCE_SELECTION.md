# Classic Evolution: source selection

> Historical recommendation note: the owner reopened the final server-foundation
> decision on 2026-11-16. The inventory and defect evidence below remains valid,
> but its fresh-core recommendation is superseded by `../SOURCE_AUDIT.md`, which
> proposes an Albetros 1.1 + 5517 controlled bake-off pending approval.

Date: 2026-11-15. Decision follows the current `AGENTS.md` and
`docs/PROJECT_SPEC.md`: Classic5165 gameplay, six final classes including Ninja,
at most two Reborns, +9/-5 item limits, display-only potency, VIP1–3,5065-style
Old Jump, and the specified evidence-based anti-cheat policy. Client/wire version
is selected independently;5518 remains a candidate. Earlier reports' mandatory
wire5165 language is historical, not the selection rule here.

## Working recommendation and ranked references

Current governance note: this is the implemented engineering direction and audit
recommendation. `docs/DECISIONS.md` keeps final owner confirmation `UNDER REVIEW`.

**Recommend the independently implemented modular Classic Evolution core as the main
gameplay implementation. Do not adopt or merge an entire legacy archive as the
main core on present evidence.** This provides one place to enforce the user's
rules without importing undocumented class limits, economy, combat modifiers,
privilege exceptions or unsafe transport. It does not mean the fresh core is
already a playable server: authentication, adapter/client selection, crypto,
storage/world integration and runtime tests still have to be completed.

Rank references by the question being answered, rather than declaring one old
source universally best:

1. **Redux for architecture:** repositories, per-map state, tasks, NPC/item
   dispatch and scheduled services. It is the strongest organized design
   reference in family B, but lacks Ninja in its profession/creation model,
   depends on external map binaries, has concrete transport/persistence defects,
   and has no located general reuse grant.
2. **Impulse family and Korolos3 for candidate protocol/system facts:** compare
   their independently recorded message widths, offsets, auth/game transitions
   and six-class/RB behavior. Keep the two Impulse revisions and the two Rikardo
   revisions distinct. None is a verified client compatibility result.
3. **Albetros1.1 for architecture and broader systems:** Core/Login/Game/
   Encryption boundaries, repositories and class/system examples. Ninja exists,
   but Monk and other nonclassic behavior must be excluded. Its5518-labelled
   relative is useful for lineage and adapter research, not patch proof.
4. **CSV3 for explicitly GPL-scoped component research:** clear auth/game/
   packet/shared/combat boundaries and more developed receive framing. Direct
   adoption would require applicable GPL compliance, missing dependency recovery,
   removal of client-hook assumptions and later combat systems, and substantial
   correction. No code has been silently imported into the fresh core.

The flexible client policy makes later adapters eligible for investigation; it
does not make newer client assets or packets interchangeable with older ones.

## Complete practical comparison

`archive-summary.json` contains **22 uploaded attachment records representing20
unique archive SHA-256 values**. The table has one row per unique upload and one
additional row for the separately downloaded Drive client. Exact duplicate
uploads are noted in their rows. Source-count/coverage statements describe static
presence, not working integration. License cells summarize the located evidence,
not a legal clearance for every dependency or asset.

| Unique input / type | Version evidence | Static completeness | Architecture / useful ideas | Major risks or gaps | License evidence | Selected role |
| --- | --- | --- | --- | --- | --- | --- |
| **korolos3.rar** — source + data | No explicit5165/5065 marker found;1086 auth,10005/10010 game family | Auth/game, character/data paths, OldCODB, web registration; no client test | Candidate packet/handshake facts, movement/state flows | Lost fragmented frames, partial sends, unchecked DH lengths, global state, native DLLs | No general source reuse grant located; third-party rights unresolved | Primary candidate protocol reference; independently rewrite selected behavior |
| **rikardo updated.rar** — source | Related to Korolos embedded Rikardo; no verified patch | Modified same family; adds item-lock/flowers and other systems | Revision comparison; identify actual field/handler changes |33/59 shared C# files identical,26 changed,+7; no runtime proof; same legacy risks | No general grant located | Secondary candidate/revision reference; do not merge automatically |
| **Conquer Online Source (impulse).rar** — source/data; **two exact upload copies** | No explicit verified patch marker;10010/action16,10005 movement family | Auth/game, MySQL, map reader,153 DMaps;76 C# outer entries | Packet classes, interfaces, skills/classes/movement examples | Legacy crypto/DLLs, SQL/stream and lifecycle problems; map correspondence untested | Author attribution in source/README; no general grant located | Candidate protocol/system reference; deduplicate repeated upload |
| **Impulse Base 5165.zip** — source/data |5165 is filename claim; same candidate packet family | Auth/game/persistence and Ninja/RB paths;153 DMaps; NPC source included | Compare class/RB/skill/data flows with earlier Impulse |71 shared server C# paths:60 identical/11 changed; missing required RB invariant in reviewed command; old SQL builder | Bagu Alexandru attribution, not a located reuse license | Six-class and protocol research; separate provenance from earlier Impulse |
| **Albetros1.1.rar** — source/data | Release label1.1, not verified patch; distinct game layouts | Core, Encryption, Login, Game; wider gameplay, maps/scripts | Major architecture and repository/system reference | Native/x86 DLLs, mixed persistence, global state, unsafe framing/timers; Monk outside target | No overall permissive grant located for this upload; related credits/notices require review | Primary architecture/broader-system reference |
| **5518 source - Albetros.rar** — source/data |5518 in filename only; no verified client patch | Same family;280 shared C# paths,255 identical/25 changed vs1.1 | Adapter/lineage comparison, broader class/system behavior | Different layouts from Impulse/Korolos; incomplete DB migration; runtime untested | Readme credits and conditional improvement/re-release language; not blanket third-party clearance | Candidate adapter/system reference;5518 not selected |
| **Redux 3.05.rar** — source/data |3.05 is release label;1010/1005 family, no verified patch | Auth/game/repositories/world/NPCs/tasks; zero DMap payloads | Best family-B design reference for map/task/repository boundaries | No Ninja class model; TinyMap dependency; unsafe splitter/partial send; conditional debug GM creation; hidden write failures | No general project reuse grant located; assembly metadata is not a license | Architecture reference; fresh domain remains main core |
| **CSV3.zip** — source | README says latest patch; no exact reviewed target; Monk/Pirate/Chi present | Auth/game/packets/shared/combat projects, INI storage, map reader | Explicit phases, packet registration, component separation | Missing CO2_CORE_DLL source, client password-hook dependency, credential logging, unsafe memory, later combat modifiers | **GPLv3 text and README reference present**; dependency provenance separate | GPL-aware design/protocol research; no silent code import |
| **CoServer_V3.rar** — source/data | Internally ConquerServer_v2; auth ID1060, not a patch number | Broad gameplay, auth/game/site/script projects,153 DMap-named files | World/script/content coverage, map-instance concepts | Unsafe coalesced/fragmented framing, partial sends, hash/equality mismatch, globals, file auth | No core grant located; script-engine attribution and external dependencies unresolved | Broad system comparison; not a separate modern CSV3 engine |
| **ConquerServer_v2.zip** — source/data | Same v2 lineage; auth ID1086; no precise reviewed patch | Broad auth/game/site/script code; no outer DMap payloads | Compare revision changes with CoServer_V3 |254 shared C# paths,219 identical/35 changed; similar unsafe transport/storage assumptions | No core grant located; external crypto/script components unresolved | Older/alternate revision reference; never promote backups silently |
| **ExodusBinaries.zip** — recovered source, mislabeled RAR4 | No precise target declaration found | Complete metadata75 files;60 selected text files recovered with zero source errors | Small auth/game/packet/MySQL reference | Corrupt SUO remains;15 binary payloads skipped/unverified; incomplete gameplay/stream validation | No general core grant located; author/year metadata insufficient | Recovered small source reference; not a validated full archive |
| **ExodusBinaries5290.rar** — source | About.txt explicitly claims a basic5290 edit by Pro4Never/IMMUNE | Basic login/movement; portal/chat/combat/gameplay incomplete; no schema/DMaps | Focused sequence/layout comparison with recovered base |47/58 source paths identical,11 changed; SQL concatenation; unchecked movement; native dependencies | Attribution/no-misattribution request, not a general reuse grant | Narrow login/packet research; not main core |
| **CoFuture_Release.rar** — source | README explicitly claims client4348/Qonquer | Auth/game/MySQL/NPC/trade/older systems; no current tests | Historical NPC/world/gameplay ideas | Old Windows Forms/MySQL/crypto; older jump fields; author working claim untested | Credits present; no general source grant located | Historical comparison only |
| **CoFuture 4267.rar** — source/data |4267 filename claim; host banner Co1.0;1010/Jump142 | Substantial auth/game/DB and DMap-reader code; no DMap payloads | Older trade/guild/NPC/visibility behavior | Global/UI/storage coupling, special jump bypass, old dependencies, no Ninja proof | No general grant located; do not inherit earlier README's rights/version claim | Historical behavior reference; weak target fit |
| **ConquerServer_Basic.7z** — teaching source/data | No verified patch;1010, Jump133 | Basic auth/game/file storage/interfaces; SocketNetwork source not established | Small interface/session examples | Inventory save index/count/key bugs; hardcoded developer path/redirect; no map validation proof | **Program.cs permits modification/redistribution with credits retained**; SocketNetwork/assets not cleared | Limited attributed examples if adopted after dependency review; not main core |
| **conquer9-Source-6020.rar** — source/data | Filename6020; source banner6012; exact patch unverified | Wider later gameplay and data;347 C# outer entries | Later-system comparison, separate packet classes |41+8 action/action24, later Chi/JiangHu/subclass; mixed x86/AMD64 refs; unsafe/native dependencies | No overall reusable license established | Later-era comparison; do not import newer systems as classic defaults |
| **CoEmu v2.rar** — **blocked encrypted archive** | Internal version unknown | Main header encrypted; no internal filenames/source exposed | Cannot assess architecture until legitimate access | Requires password and compatible reader; no guessing/cracking attempted | Internal license unknown | Preserve and mark unread/unscored; not rejected as poor code |
| **OldCODB.rar** — data/binaries | No client-patch proof; SQL identifies old MySQL version | SQL/INI/DAT/maps and historical records; no server C# project | Data-format/provenance reference | Mixed data revisions; bundled EXE/DLL; historical records must not enter fresh package | Data/binary rights not established by archive presence | Data research only; synthetic records for fresh tests |
| **GameMap.rar** — data only | Index structure, not patch proof | One5,805-byte DAT;176 structurally parsed records | Map-index field/path example | No geometry/height/collision; nine referenced basenames absent in compared153-DMap sets | No data-use grant located | Offline map-index reference only |
| **Conquer Launcher.rar** — binary only; **two exact upload copies** | Managed PE metadata v2.0.50727 is CLR version, not game patch | One Play.exe; no full client/source | Header/provenance evidence only | Behavior/endpoints/compatibility unknown; never executed | No source/binary redistribution permission established | Quarantined unverified launcher; deduplicate repeated upload |
| **Drive: -NewGeneration-.rar** — client distribution, additional to20 uploads | version.dat labels5987; later Monk/Pirate assets; wire unverified |984,240,391-byte pack;51,543 files, no C#/project source | Candidate client/cosmetic asset research | Modified client, untested engine/Windows;240 nested assets not recursively audited | Distribution copyright/provenance does not establish asset reuse rights | Optional later client/asset candidate; neither server core nor verified exact client |

## Duplicate and family handling

The two copies of the earlier Impulse archive share whole-archive SHA-256
`b54fcdb7d07c47ba8ad639d63ce0e1ea9e45f082d5e7bdefdff5169495646afa`.
The two Launcher copies share
`0f236cdbe4831a1d87d7ae2ea2c8c40ece5238c865374bea1db4059d30d0c2a7`.
They provide no independent confirmation. This accounts for22 attachment records
but20 unique archives. NewGeneration is a separate Drive input and is not part
of that upload count.

Related-source overlap is **not** an exact-archive duplicate. Rikardo/Korolos,
Impulse/Base, Albetros1.1/5518, the v2/V3 lineage, and Exodus/base5290 each retain
separate hashes, inventories and changed-source evidence. Active outer projects
also remain distinct from nested source/database backups. Do not infer the latest
or correct version from an extension, source-folder name or source revision.

The table's old reports sometimes say nested payloads were not yet inspected.
Later `NESTED_FINDINGS.md` and `ARCHIVE_RECOVERY.md` supersede those earlier scope
limits for the reachable uploaded-source backups. They do not cover CoEmu's
hidden directory or all240 NewGeneration nested asset payloads.

## Blocked and unproven gates

- **CoEmu access:** encrypted RAR4 main header with validated encryption bit;
  no internal audit, license or quality score. Password/compatible legitimate
  access is still missing. Existing local bytes remain preserved.
- **Exact adapter/client identity:** no current source/client combination has
  completed a real handshake/login/map/movement test.5518 is a candidate; shared
  IDs do not imply shared offsets, lengths, trailer rules or cryptographic state.
- **Windows11 and Old Jump:** the current execution environment has not supplied
  a real Windows11 client run. Desired5065 animation/timing needs measurement;
  a legacy distance/cooldown formula is not that evidence.
- **End-to-end enforcement:** policy tests cannot establish running authentication,
  world persistence, live VIP auto-hunt control or real anti-cheat detectors.
  Persisted warnings/deadlines, trusted rechecks, action blocking and restart
  recovery need tested integration at every relevant entry point.
- **Reuse rights/dependencies:** a source upload is not a license. GPL evidence,
  attribution permission and missing rights are three different cases. No
  external native/binary library or client asset is cleared merely by the core's
  notice. Fresh behavior implementation can proceed without copying uncertain
  source, data records or binaries.
- **Original project documents:** the original oversized full-project ZIP's
  documents were not recovered. Current AGENTS/spec are newly authored from the
  user's direct requests. Missing originals are not a reason to pretend they were
  read, or to stop the independently authorized development.

## Evidence map

This summary was checked against `archive-summary.json`, `SOURCE_FAMILY_A.md`,
`SOURCE_FAMILY_B.md`, `CSV3_SUBAUDIT.md`, `KOROLOS3_FINDINGS.md`,
`OTHER_SOURCES_FINDINGS.md`, `ADDITIONAL_SOURCES_FINDINGS.md`,
`CONQUER9_6020_FINDINGS.md`, `ARCHIVE_RECOVERY.md`, `NESTED_FINDINGS.md`,
`NEWGENERATION_FINDINGS.md`, and the recovery/source-hash JSON inventories.
Those reports retain original archive-relative path/line citations and bounded
audit limitations. No new legacy execution, code copying, file publication or
fresh-source change was performed to produce this selection report.
