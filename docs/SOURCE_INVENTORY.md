# Classic Evolution — available source and client inventory

Updated 2026-11-24 from the existing static audit. This is an inventory of what
is actually available now, not a list of filenames remembered from chat.

## Availability result

- Audit metadata covers **22 uploaded attachment records / 20 unique archive
  SHA-256 values**. Two Impulse uploads are exact duplicates; two Launcher uploads
  are exact duplicates.
- Extracted reference trees are present under `/workspace/work/reference` for
  every readable source family. Full per-archive inventories are present under
  `docs/audit` and `/workspace/work/audit`.
- The original uploaded archive files are not exposed as standalone raw files in
  the current workspace. Their hashes, listings and validated extracted reference
  text are available, so no repeat upload is requested.
- Drive `CQ GPT` was reachable. The locally preserved/inspected inputs remain
  `4267.7z`, `5517.7z`, `6090.7z` and `-NewGeneration-.rar` under
  `/workspace/work/reference-inputs`, with bounded evidence under
  `/workspace/work/reference/clients` and `/workspace/work/audit`. A later Drive
  metadata check also exposed archives labelled `5017`, `5065`,
  `5095`, `5127`, `5165` (two entries), `5187`, `5290`, `5355`, `5517`, `5615`
  and `6090`, plus NewGeneration. The two exact 5165 objects are both reported as
  318,091,319 bytes, but their approved authenticated downloads were rejected by
  the connector's 268,435,456-byte limit and no checksum was returned. They are
  therefore `BLOCKED / UNVERIFIED`, not proven duplicates or physical client
  evidence. The other additional archives remain metadata-only. The separate
  `CLIENT GPT` destination was still empty. `SOURCE GPT` contained
  `ClassicEvolution_Current.zip` only.
- CoEmu's RAR4 main header is encrypted. No filenames/source were exposed, so it
  remains `BLOCKED`, not scored as bad or incomplete.

`Static coverage` means source/files were observed. It does not mean a feature
was built, integrated or tested. Full hashes and file-level evidence are in
`audit/archive-summary.json`, `audit/SOURCE_SELECTION.md` and the named inventory
CSVs.

## Complete unique-input matrix

| Input | Available evidence | Version/wire evidence | Static coverage | Principal problems / license | Role |
| --- | --- | --- | --- | --- | --- |
| `korolos3.rar` | Extracted `Korolos3`, inventory; SHA `1ff98849…` | No explicit verified 5165 marker; auth 1086, game 10005/10010 family | Auth, game, characters, movement, combat, items, NPC/data/web paths | Fragment loss, partial sends, unchecked DH, globals/native DLLs; no general grant found | Primary 5165-family protocol/system candidate |
| `rikardo updated.rar` | Extracted `Rikardo`, inventory; SHA `ab14c1d8…` | Related Korolos family; patch unverified | Same broad family plus item lock, flowers and event additions | 26/59 shared C# files changed; same runtime/license risks | Revision comparison only |
| `Conquer Online Source (impulse).rar` | Extracted `Impulse`, inventory; SHA `b54fcdb7…`; two exact uploads | Patch unverified; 10005/10010/action family | Auth/game/MySQL/maps, classes, skills, movement, items/NPCs | Legacy crypto/DLL/SQL/lifecycle defects; attribution but no general grant | Independent protocol/gameplay comparison |
| `Impulse Base 5165.zip` | Extracted `ImpulseBase5165`, inventory; SHA `f2089d4f…` | 5165 only in filename; same candidate family | Auth/game/persistence, Ninja/Reborn, NPC source, 153 DMaps | Filename not runtime proof; RB inconsistency; old SQL builder; no located grant | Six-class/RB and protocol research |
| `Albetros1.1.rar` | Extracted `Albetros11`, inventory; SHA `1a135609…` | Release 1.1, exact patch unverified | Core/Login/Game/Encryption, repositories, broad combat/items/content/guild systems | Global coupling, unsafe framing/timers, native/x86 deps, Monk drift; no overall grant | Primary broad architecture reference |
| `5518 source - Albetros.rar` | Extracted `Albetros5518`, inventory; SHA `7bfce3e9…` | 5518 filename only; 255/280 shared C# files identical to 1.1 | Broad Albetros systems and later layouts | DB migration incomplete, wire/client untested, conditional credit terms | 5518 candidate lineage/adapter reference |
| `Redux 3.05.rar` | Extracted `Redux305`, inventory; SHA `a88c3e20…` | Release 3.05; older 1005/1010 family | Auth/game, repositories, world/maps, NPC/items, tasks/services | No Ninja model, missing TinyMap/data, splitter/send/persistence defects; no general grant | Strongest organized legacy design reference |
| `CSV3.zip` | Extracted `CSV3`, inventory; SHA `3166cb48…` | “latest patch”; Monk/Pirate/Chi imply later mixed lineage | Separate auth/game/packet/shared/combat; maps, gameplay/content | Missing CO2_CORE_DLL source, client hook login, unsafe memory/credential logging | GPLv3-scoped component/design research |
| `CoServer_V3.rar` | Extracted `CoServerV3`, inventory; SHA `d86b237a…` | Internally ConquerServer_v2; auth 1060, no precise patch | Broad auth/game/site/script/content, 153 DMap-named files | Unsafe framing/sends, globals/file auth; no core grant | Broad system/map-instance comparison |
| `ConquerServer_v2.zip` | Extracted `ConquerServerV2`, inventory; SHA `27bcd666…` | Same lineage; auth 1086, patch unverified | Broad auth/game/site/script and file persistence | Older revision, no outer DMaps, unsafe transport/storage, no grant | Revision/historical comparison |
| `ExodusBinaries.zip` | Validated recovery under `ExodusRecovered`; SHA `19eb6e56…` | Mislabeled RAR4; exact patch unknown | 58 C# plus project/solution recovered; small auth/game/MySQL reference | Corrupt `.suo`; 15 binary payloads unverified; gameplay incomplete; no grant | Narrow recovered source reference |
| `ExodusBinaries5290.rar` | Extracted `Exodus5290`, inventory; SHA `cbb73aa5…` | About file claims basic 5290 edit | Basic login and movement; portal/chat/combat/content incomplete | SQL concatenation, unchecked movement, native deps; attribution is not license | Narrow 5290 login/layout comparison |
| `CoFuture_Release.rar` | Extracted `CoFuture`, inventory; SHA `79accab7…` | README claims client 4348/Qonquer | Auth/game/MySQL/NPC/trade/older world systems | VS2005-era Forms/crypto/DB dependencies; no general grant | Historical world/Old Jump comparison |
| `CoFuture 4267.rar` | Extracted `CoFuture4267`, inventory; SHA `8616316d…` | Filename 4267; Co1.0 banner, action 142 | Auth/game/DB, DMap reader, trade/guild/NPC/visibility | Global/UI/storage coupling, jump bypass, no Ninja proof; no grant | Historical behavior reference |
| `ConquerServer_Basic.7z` | Extracted `ConquerServerBasic`, inventory; SHA `636041ef…` | Patch unverified; 1010, jump 133 | Teaching auth/game/interfaces/file storage | Save/index bugs, hardcoded paths, socket dependency unresolved | Limited attributed examples; credit notice present |
| `conquer9-Source-6020.rar` | Extracted `Conquer9_6020`, inventory; SHA `b85c9e3e…` | Filename 6020, banner 6012; no verified patch | Large later gameplay/content set | Chi/JiangHu/subclass drift, 41+8 layouts, native/bitness/dependency problems; no grant | Later-era comparison only |
| `CoEmu v2.rar` | Header metadata only; SHA `5f9bcd01…` | Unknown | No internal listing or source exposed | Header-encrypted; password/compatible legitimate access missing; license unknown | BLOCKED / preserved metadata only |
| `OldCODB.rar` | Extracted data reference `OldCODB`, inventory; SHA `dcf026e2…` | Old MySQL/data lineage, no patch proof | SQL/INI/DAT/maps and historical records; no server project | Mixed revisions, EXE/DLL and private historical records; rights unclear | Data-format research only |
| `GameMap.rar` | Structural report/inventory; SHA `6efd27d2…` | No patch proof | One 5,805-byte index, 176 parsed entries | No geometry/collision; nine referenced basenames absent in compared DMap sets; rights unclear | Offline index reference only |
| `Conquer Launcher.rar` | PE metadata/inventory; SHA `0f236cdb…`; two exact uploads | CLR v2 metadata is not game patch | One managed `Play.exe`, no source/client | Never executed; endpoints/behavior/version/rights unknown | Quarantined binary-only evidence |
| Drive `4267.7z` | Full archive integrity PASS; 5,632 files; SHA `00913935…`; selected PE/config hashes | `version.dat=4267`; exact wire untested | Older client distribution; no Ninja path evidence | Rights/provenance/Windows behavior unknown; cannot satisfy six classes as observed | Historical client/Old Jump comparison |
| Drive `5517.7z` | Full integrity PASS; 26,838 files; SHA `e44d7a30…`; selected PE/config hashes | `version.dat=5517`, not 5518; exact wire untested | Ninja/Monk asset paths; no Pirate/Jiang samples in bounded path scan | Rights/provenance/Windows behavior unknown; later systems need isolation | Recommended first GMTest client bake-off |
| Drive `-NewGeneration-.rar` | Raw archive plus bounded `NewGeneration` reference; SHA `9e21f42c…` | `version.dat` labels 5987; exact wire unverified | Client distribution, 51,543 files; no C#/project source | Modified client, Monk/Pirate assets, 240 nested assets not recursively audited, rights/runtime unknown | Optional later client/cosmetic research, not server core |
| Drive `6090.7z` | Full integrity PASS; 54,214 files; SHA `9f87bea7…`; selected PE/config hashes | `version.dat=6090`; exact wire untested | Ninja/Monk/Pirate/Jiang path samples | Largest protocol/gameplay drift; rights/provenance/runtime unknown | Later-era comparison/assets only |

## Coverage interpretation

No candidate has passed real login, character creation, map entry, movement,
combat, Reborn, event, database-load or production-security testing against a
known client. Feature names and source presence answer “what can be studied,” not
“what works.” No legacy project or supplied binary was executed.

## Main technical candidates

| Candidate | Architecture | Target fit | Static breadth | Rights/dependency risk | Recommendation |
| --- | --- | --- | --- | --- | --- |
| Fresh Classic Evolution | Explicit domain/adapter boundaries; 214 recorded tests across 20 projects | Exact confirmed rules | Foundation plus socket/auth/operations boundaries; major runtime systems absent | Lowest copied-code risk, highest missing-gameplay work | Preserve as tested candidate/safety layer; final core is open |
| Korolos + Impulse evidence | Legacy/global, unsafe network paths | Strongest 5165-family comparison and Ninja/RB evidence | Broad | High native/security/license uncertainty | Use only to derive independently tested adapters/behavior |
| Albetros 1.1/5518 | Better project separation, still global/native coupled | Useful 5518 and broad-system reference; contains nonclassic systems | Very broad | High dependency and unclear overall reuse rights | Architecture/system reference, not wholesale base |
| Redux | Best organized legacy repositories/world/tasks | Older packet family; lacks Ninja | Broad world/content | Missing map dependency, defects, unclear grant | Design reference |
| CSV3 | Component separation and registration ideas | Later mixed gameplay, client-hook login | Broad but dependency-incomplete | Explicit GPLv3 obligations plus missing dependency | GPL-aware research only |

## Current recommendation — UNDER REVIEW

Run a controlled hybrid **evaluation**, not a source merge: Albetros 1.1 is the
primary legacy-main-source candidate because it has the broadest organized static
gameplay coverage; its 5518-labelled fork is a lineage/protocol delta reference,
and physical 5517 remains the primary client candidate. Preserve the fresh modular
core as the tested transport/auth/operations/contract safety layer while the pair
is baked off. Korolos/Impulse remain the independent Classic 5165 behavior check.

This does not select a final core. Albetros still has native/x86 dependencies,
global coupling, unsafe stream handling, an incomplete persistence transition,
unwanted Monk behavior and unresolved overall reuse rights. If it fails licensing,
dependency, client or runtime gates, the fallback is controlled transfer into the
fresh core—not blind mixing. Modified 5987 remains the client reserve. Apply V0–V6;
5517 must never be relabelled 5518 and Drive-only labels remain unverified.

The 2026-11-17 controlled packet comparison found the relevant Albetros 1.1 and
5518-labelled login, auth-crypto, DH, connect, create-role and player-info files
byte-identical. Thus the 5518 tree is not independent compatibility evidence for
those gates. Albetros 1.1 remains a static comparison candidate, not a tested or
selected server base; physical 5517 TCP/login is still blocked before connection.
