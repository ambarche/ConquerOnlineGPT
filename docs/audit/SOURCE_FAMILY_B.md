# Source family B: comparative static audit and core recommendation

> Historical recommendation note: the current final server foundation is
> `UNDER REVIEW`. Preserve the static evidence below; use `../SOURCE_AUDIT.md` for
> the updated cross-family reuse recommendation.

Date: 2026-11-15. Read `work/ClassicEvolution/AGENTS.md` and the current
`docs/PROJECT_SPEC.md` before this audit. The approved target is now Classic5165
**gameplay**, six final classes including Ninja, at most two Reborns, VIP1–3,
display-only potency, +9/-5 item limits, and5065-style Old Jump. Client/wire
version is an independent evidence-based choice;5518 is a candidate. Historical
strict-wire5165 conclusions in earlier reports are superseded where conflicting.

Scope: extracted text and original inventories of Redux305, ImpulseBase5165,
CoFuture4267 and ConquerServerBasic; comparison with earlier Impulse and the
Albetros1.1/5518 family. No supplied solution was built. No unknown assembly,
script, EXE/DLL, database, or game client was executed or loaded. No credentials
or historical account records are copied here. File references below use the
reference-directory label, archive-relative path, and original line number.

## Recommendation

**Keep the independently implemented modular core as the authoritative gameplay
core, and use selected legacy sources as evidence/design references.** That fresh
core is not a playable legacy replacement today; no claim of complete networking,
map entry, persistence integration or real-client enforcement follows from policy
unit tests. A working server still requires reviewed transport, crypto, a selected
adapter/client, storage and end-to-end validation.

Within this assigned group, Redux is the strongest **organized legacy design
reference**: named packet classes, repositories, per-map state, NPC/item handlers
and separate scheduled services are easier to reason about than CoFuture's global
state or the basic teaching source. However, this upload cannot be adopted as an
unchanged main server: Ninja is not in its class model/creation list; packet layout
is older; maps depend on an unreviewed DLL; network/persistence defects and reuse
license uncertainty remain. The existence of a `NinjaAmulet` item is not Ninja
class support.

For **feature coverage** closer to the six-class target, Albetros1.1 and Impulse
Base provide stronger existing evidence than Redux. Albetros has Ninja and an
additional Monk branch that would need disabling; Impulse Base has explicit
Ninja/Reborn paths. Neither has verified runtime compatibility, a proven fit to
the current policies, or a complete reuse clearance. Client flexibility makes
Albetros a reasonable adapter/system reference, not an automatically selected
core. Do not choose a wire version or merge source folders from archive names.

| Family | Main evidence | Proposed role |
| --- | --- | --- |
| Fresh modular implementation | Current spec can be enforced independently of protocol; existing reviewed work remains under our control | Authoritative domain/policy core; networking/playability still must be implemented and tested |
| Redux305 | Organized server/database/world/services; no Ninja class in class enum/list; legacy network defects | Architecture, task/NPC/world lifecycle reference after reuse-rights review |
| ImpulseBase5165 | Six-class/RB paths and5165-family packets; related to earlier Impulse, not identical | Protocol/system comparison reference; inspect specific RB/skill/data flows |
| Albetros1.1/5518 family | Broader class/systems coverage, Core/Login/Game/Encryption boundaries | Broader feature and candidate-adapter reference; isolate newer unwanted systems |
| CoFuture4267 | Co1.0 banner, older1010/action142, substantial auth/game/DB code | Historical system/behavior reference, not preferred main core |
| ConquerServerBasic | Teaching source with attribution permission and basic auth/game/file storage | Small interface/session examples; incomplete/unreliable persistence and missing socket-source dependency |

This is a static engineering recommendation, not a benchmark or proof that any
legacy source is stable under production load.

## Inventory and static project completeness

| Label | Outer files | C# entries | Executables / DLL entries | Data observations |
| --- | ---: | ---: | ---: | --- |
| Redux305 | 625 | 388 | 3 /15 | One SQL dump; zero DMap entries |
| ImpulseBase5165 | 272 | 73 | 4 /5 | One SQL dump;153 DMap entries |
| CoFuture4267 | 462 | 102 | 3 /1 | One SQL dump; zero DMap entries |
| ConquerServerBasic | 616 | 33 | 1 /1 | File-based data; zero SQL/DMap entries; one nested NPC archive |

The selected project files have360/71/102/33 compile includes respectively. All
referenced C# text files are present after respecting MSBuild percent escaping
(Redux's `%28`/`%29` filenames resolve to parentheses). This is a static source
presence check only. It proves neither successful compilation nor complete
third-party dependencies or game data.

Redux's solution selects `Redux/Redux.csproj` (`Redux.sln:4`). That project compiles
`Network/GameServer.cs` and `Network/LoginServer.cs` (`Redux.csproj:270`–`:271`),
not the alternate same-named files at the Redux directory root. Findings below
refer to the selected compiled network files, avoiding an audit of the wrong copy.

## Redux305 evidence

Paths in this section are under `Redux305::Redux/`.

### Version and required-system fit

- No explicit verified client-patch declaration was found in extracted source.
  `Redux.sln` targets a project named Redux;3.0.5 is an archive/release label, not a
  client-patch test. `Constants.cs:47`/`:51` define Walk1005 and Action1010.
  `Packets/Game/[1010] GeneralData.cs:89`–`:109` uses timestamp4, identity8,
  data12/16, ushort data20, action22; declared28 plus8 trailer bytes. This is a
  distinct adapter from the5165-family10010/action16 layout in the Impulse uploads.
- `Enum/ProfessionType.cs:8`–`:17` defines Trojan/Warrior/Archer/initial Taoist/
  Water/Fire, with no Ninja. `Common.cs:42` creation list is10,20,30,40,100; it
  does not include Ninja50. `Items/[723583] NinjaAmulet.cs:17`–`:25` changes
  appearance/gender and deletes an item; it does not implement Ninja profession.
- `Npcs/Market/[3600] Alex - First Reborn.cs:33` uses Water110/other120, a useful
  behavioral comparison. That NPC later mutates multiple role/item/skill fields;
  do not import its reward/reset assumptions into the current spec.
- `Objects/Player.cs:751`–`:760` derives a RebornCount that can reach three from
  persisted Profession1/2/3. The current max-two rule needs an explicit domain
  invariant and legacy data validation, not reliance on the presence of RB fields.
- No complete VIP1–3/auto-hunt authorization or current anti-cheat evidence policy
  was established in this source. Item Bless/Plus fields exist but do not prove
  the user's+9/-5 limits. Potency/display-only compliance needs explicit combat
  dependency tests rather than a search for a familiar field name.

### Auth, game, persistence and maps: present paths, not tested integration

- `ControlForm.cs:23` initializes SQL, reads settings at38, then creates login and
  game listeners at41/44. `Program.cs:17` uses machine-named config and Forms.
- Compiled `Network/LoginServer.cs:56` dispatches1051; lines67–113 look up an
  account, check banned/password states, set a handoff token and create the game
  redirect response. `Objects/Player.cs:1377` starts exchange and1382 completes it.
  `Network/GameServer.cs:143`–`:155` dispatches registration/connect/action/items/
  chat/movement/combat/team/NPC messages.
- `Objects/Player.cs:746` populates persistent character state, inventory and
  surrounding objects; `:1487` defines Save. Repository write methods open NHibernate
  sessions and transactions (`Database/Repositories/Repository.cs:17`,`:65`).
- `Space/Map.cs:34` loads map/NPC/spawn/SOB metadata from repositories. Per-map
  object collections are concurrent dictionaries. `Managers/MapManager.cs:13`
  keeps active-map instances. `Space/Map.cs:172`–`:182` delegates valid-location
  queries to the external TinyMap service. The inventory contains no DMaps, so
  source presence does not establish usable map geometry.
- `Structures/Task.cs:17`–`:35` stores task type/condition/count/expiry through a
  repository. `Npcs/Manager.cs:13`–`:25` routes NPC implementations and checks
  visibility. Those boundaries are useful design ideas for quests; each-count
  immediate writes are not automatically the right transaction model for quests.

### Concrete issues requiring redesign or tests

1. Compiled `Network/GameServer.cs:78`–`:104` reads packet fields through raw
   pointers and compares a packet size to the total receive-buffer length rather
   than the remaining bytes after offset. A later coalesced packet can therefore
   cross the receive boundary. A fragmented message is disconnected at95–98;
   there is no retained partial-frame accumulator here. `NetworkClient.cs:45`–`:60`
   forwards each TCP receive directly. Use a bounded stream decoder and tests.
2. `Network/NetworkClient.cs:81` starts a send, but EndSend at94 ignores the
   returned sent-byte count. No partial-send remainder loop is present.
3. Compiled `Network/LoginServer.cs:75`–`:85` conditionally auto-creates a new
   account with GM permission when DEBUG_MODE is enabled. It must not become a
   production account-creation path. Password equality at102 is not a modern
   password-storage design.
4. `Database/Repositories/Repository.cs:30`,`:46`,`:62`,`:78` catches/logs write
   exceptions without returning failure. Calling gameplay code can continue
   after an unsuccessful persistence operation, so quest/reward/RB operations
   need explicit atomic failure handling.
5. NHibernate configuration is machine-dependent
   (`Database/Repositories/NHibernateHelper.cs:14`), and the Forms host disables
   cross-thread UI checks (`ControlForm.cs:26`). Multiple threading/collection
   abstractions do not by themselves establish thread safety.
6. `Redux.csproj:13` targets Framework4.5, x86 at19, unsafe at27, and references
   legacy ManagedOpenSsl, msvcrt, NHibernate3.0 and TinyMap1.7 through `bin/Debug`
   paths (44–69). These binaries were inventoried but not reviewed or loaded.

## Impulse Base5165 versus earlier Impulse

Compare the earlier archive's
`Conquer Online Source (impulse)/Conquer_Online_Server/` with
`ImpulseBase5165::Conquer_Online_Server/`, all extracted server `.cs` by relative
path and SHA-256:

- Earlier server74 C# files; new server71. All71 new paths are shared.
- **60 byte-identical**, **11 changed**, zero new-only paths.
- Earlier-only: `Database/MySql/MySqlCommandHandler.cs`,
  `Game/ConquerStructures/Flowers.cs`, `Game/ConquerStructures/Nobility.cs`.
- Changed: `Client/GameState.cs`, `Database/ConquerItemTable.cs`,
  `Database/DataHolder.cs`, `Game/ConquerStructures/Inventory.cs`, `Game/Enums.cs`,
  `Game/Map.cs`, `Network/PacketHandler.cs`, `Program.cs`,
  `ServerBase/Constants.cs`, `ServerBase/Counter.cs`, `ServerBase/Kernel.cs`.

Reproducible source hashes and exact changed paths:
`impulse-family-source-comparison.json`. This demonstrates lineage; it does not
prove which modified release is newer or more correct.

Paths below are under `ImpulseBase5165::Conquer_Online_Server/`.

- No source/runtime proof of exact5165 was established. The archive label and
  existing5165-family message layouts support candidacy only. Auth deserialization
  requires276 bytes/type1086 (`Network/AuthPackets/Authentication.cs:14`–`:30`).
  Action constructor uses28+8/type10010, UID4, value8, action16
  (`Network/GamePackets/GeneralData.cs:37`–`:69`), byte-identical to earlier Impulse.
- `Program.cs:22`–`:24` attributes the source to Bagu Alexandru. Startup reads
  config, maps, MySQL/data/stats and creates auth/game sockets (`:28`–`:62`).
  Persistence paths exist in AccountTable/EntityTable/SkillTable and the logout
  loop (`Program.cs:82`–`:95`). This loop removes entries while iterating the
  dictionary; it deserves lifecycle tests rather than being copied.
- Ninja stats and jobs exist (`Database/DataHolder.cs:59`,`:73`,`:96`), and
  Reborn choice includes51,132,142 etc. (`Network/PacketHandler.cs:2707`–`:2735`).
  `Client/GameState.cs:416` performs substantial RB mutation. The shown command
  branch checks count/master class and selected class, but does not enforce the
  current Water110/other120/second130 thresholds there. No assumption is made
  that another entry point supplies the missing invariant.
- `Network/GamePackets/Update.cs:80` has a VIPLevel field; this is only protocol
  representation, not evidence of current VIP1–3 auto-hunt gating.
- Framework3.5/x86/unsafe plus ManagedOpenSsl, MySql.Data1.0.9 and NpcDialogs
  dependencies remain (`Conquer_Online_Server.csproj:13`,`:35`,`:43`,`:76`–`:84`).
  This upload also includes a small NpcDialogs source project, useful for
  understanding dispatch without loading the supplied DLL; license status remains
  unresolved.
- The shared SQL builder concatenates quoted string values directly
  (`Database/MySql/MySqlCommand.cs:322`–`:327`) and has a ulong formatting defect
  (`:311`). Reimplement parameterized persistence and verified transactions.
-153 DMap entries are present, but map-directory resolution/geometry/client
  correspondence remains untested. The earlier report's movement-field/stream
  observations still apply to unchanged files; use the new comparison when deciding
  which findings carry over.

## CoFuture4267

No literal4267 version marker was found in extracted source; `Start.cs:108`
labels the host Co1.0. This is separate from the earlier CoFuture_Release upload,
whose README explicitly claimed4348. Do not transfer the earlier README's version
claim to this archive.

- `Packets/General.cs:9`–`:19` builds28 bytes/type1010 with its own fields;
  `Structs/DataType.cs:18` assigns Jump142. This differs from Redux's jump/action
  conventions and Impulse's10010/137. `Structs/Class.cs:12`–`:55` has the older
  professions and additional Taoist names but no demonstrated Ninja implementation.
- Auth/game socket callbacks and DB/map/item/monster/NPC loading are wired in
  `Start.cs:110`–`:165`; disconnect calls SaveCharacter at276. The source includes
  DMapProcessor code but the outer inventory has zero DMap files; a functioning
  map set is not established.
- `Handles/Jump.cs:23` checks distance18 and29 checks map presence, then tests
  geometry;32–34 introduces a special-coordinate bypass. Such embedded exceptions
  should not replace a documented movement policy. Global world/client state and
  UI/database behavior remain tightly coupled.
- `CoFuture.csproj:20` targets Framework3.5;44 enables unsafe;81 references
  MySql.Data1.0.9 and89 Windows Forms. No full dependency/runtime validation.
- `Progress List.txt:1`–`:5` says several systems work, while6 says default stats
  are untested. Those statements are author notes, not current test outcomes.

This source can inform historical NPC/trade/guild/world behavior, but is a weaker
core match than the six-class candidates. No reuse grant was located.

## ConquerServerBasic

- `Program.cs:9`–`:10` explicitly frames it as a learning source. That description
  fits its scope; it should not be called a stable complete server.
- Auth/game callbacks exist (`Program.cs:49`,`:119`,`:163`), main loads database
  and socket listeners at190–205. File-backed character load/save is present
  (`Database/Database.cs:222`,`:260`). Geometry/DMap validation was not found in
  the33 C# files or outer map inventory.
- Data builder is25 bytes/type1010, Jump133, action22 and UID8
  (`Networking/Packets/Data Packet.cs:21`,`:30`–`:32`,`:63`,`:87`). This is another
  protocol family; filename/basic-project status is not a patch designation.
- `Database/Database.cs:113`–`:126` never increments the inventory-save index, so
  writes repeatedly use the same slot and persist Count0. Saving uses `Item[]`
  while loading reads `Items[]` (`:106` vs`:124`). This is a concrete persistence
  defect visible without execution.
- HYBRID_BUILD is enabled in both configurations (`ConquerServer_Basic.csproj:21`,
  `:29`) and selects an author-machine path (`Database/Database.cs:15`–`:19`).
  `Program.cs:81` uses a historical hardcoded redirect endpoint. No connection to
  that endpoint was made.
- `ConquerServer_Basic.csproj:13` targets Framework3.5 and34–36 references
  SocketNetwork through an external sibling-project path. The provided source
  does not establish the networking library's source/rights or current behavior.
  File-based account/password handling and unsanitized filename construction
  (`Database/Database.cs:54`) require a new account/storage boundary.

The one nested `bin/Debug/Database/cq_npc.rar` is inventoried, not recursively
audited. No binary dependency or account file was loaded into the new project.

## Albetros comparison under the revised spec

The earlier `OTHER_SOURCES_FINDINGS.md` reports Albetros1.1/5518's shared family:
280 shared C# paths,255 byte-identical/25 changed, with three1.1-only files. Source
facts still apply; the earlier policy that demanded wire5165 no longer governs.

Albetros's separate Core, Encryption, Login, Game projects are useful boundaries,
though Login currently references Game. `Albetros11::Albetros/Enum/ProfessionSort.cs:8`
defines Ninja and9 Monk. The six-class profile therefore needs a deliberate
allow-list and Taoist branch semantics. `Albetros.Game/Objects/Player.cs:2286`
computes BattlePower; field presence does not prove display-only behavior across
every combat/eligibility path. Its global Kernel, incomplete dual persistence
configuration, native DLLs, and stream/scheduling concerns were documented earlier.
The5518-labelled filename still is not a verified client patch.

If a later client proves easier to test/support, an isolated adapter around our
authoritative rules is preferable to importing all of Albetros's newer classes,
item limits, economy, or combat formulas. Whole-source adoption still needs rights,
dependency provenance, corrected stream/persistence behavior and actual integration
tests; it is not justified solely by greater existing feature count.

## Reuse and third-party notices

The outer inventories contain no LICENSE/LICENCE/COPYING/README notice entries for
these four new archives. That absence does not mean permission to copy.

- Redux's assembly metadata (`Redux/Properties/AssemblyInfo.cs:13`) contains a
  template-like Microsoft copyright string, not a project reuse license. No
  overall grant for this modified Redux upload or all its dependencies was found.
- Impulse Base prints author/copyright attribution (`Program.cs:22`–`:24`), but
  attribution alone does not establish permission to copy or redistribute.
- CoFuture4267 includes source but no located overall reuse grant. The earlier
  CoFuture archive's authorship/readme is lineage evidence, not a transferable
  license for every later modification.
- **ConquerServerBasic has explicit source permission:** `Program.cs:21`–`:23`
  permits rename, redistribution and modification subject to retaining original
  credits;28–31 requests named credit in a website credit section. Preserve the
  notice verbatim in any adopted file and credit Hybrid/Infamous Noone and the
  named contributors. This does not establish rights for SocketNetwork or any
  third-party binaries, assets, or account/data records.
- The5518 Albetros Readme.rtf names contributors and permits improvement/re-release
  with credit while specifying release-community restrictions. Treat that actual
  text as a source notice; do not replace it with a guessed permissive license or
  assume it covers every1.1 modification and third-party component.
- ManagedOpenSsl/OpenSSL, NHibernate, TinyMap, MySql.Data, SocketNetwork, scripting
  libraries and client assets each need independent provenance/license review if
  reused. This audit inspected dependency references, not their complete terms.

No source code or licensed binary from these archives was copied into the fresh
solution by this audit. Missing permission blocks that reuse, not independent
implementation of the user's requested behavior. Keep local archives and notices
for provenance; do not distribute legacy dumps, account data, credentials or
unknown binaries in the fresh source package.

## Controlled implementation priorities

1. Keep the current six-class/RB/VIP/item-limit/display-only-potency policies as
   independent domain invariants. Enforce them at all future entry points, not
   just NPC/command handlers; current anti-cheat rules also apply equally to staff.
2. Use Redux's repository/task/NPC/map-service *boundaries* as design references;
   implement cancellable scheduling, atomic quest/reward persistence and explicit
   errors afresh. Use Impulse/Albetros for class/RB/skill-system comparison.
3. Select a client/wire adapter only after static identity/data checks and a
   controlled handshake/login/map/movement test. Keep decoder/stream/crypto state
   version-specific. Do not mix1005/1010 with10005/10010 or varied action offsets.
4. Review candidate code and rights before any selective adoption. Test stream
   fragmentation/coalescing, short reads, partial sends, persistence failure and
   restart/reconnect lifecycle. Existing legacy method names do not count as tests.
5. Measure5065-style jump visual/timing behavior using a real reference. No
   distance/timer constant from these sources proves the requested Old Jump feel.

Outcome: static family comparison completed; **no legacy runtime, real-client
compatibility, load stability or anti-cheat enforcement has been verified here**.
