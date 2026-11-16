# Source family A: CSV3, ConquerServer_v2 lineage and Exodus

> Historical recommendation note: the current final server foundation is
> `UNDER REVIEW`. Preserve the static evidence below; use `../SOURCE_AUDIT.md` for
> the updated cross-family reuse recommendation.

Audit date: 2026-11-15. This report follows the current fresh project's
`AGENTS.md` and `docs/PROJECT_SPEC.md`: **Classic 5165 gameplay**, 5065-style
Old Jump, with an independently selected client/wire adapter. **5518 remains
a candidate**, not the selected version. Earlier strict-client-5165 conclusions
are historical and are not applied as the current selection rule.

## Recommendation

Keep the reviewed fresh **Classic Evolution core** as the main implementation.
None of these archives currently supplies a tested, deployment-complete and
license-cleared shortcut to the required server. CSV3 has useful component
separation and explicit GPLv3 license evidence, but omitted external dependencies,
client-hook-dependent login and later gameplay coupled into combat. The v2
lineage contains considerably more gameplay and data than Exodus but has
concrete unsafe transport defects, tightly coupled storage/state and no located
core license grant. Exodus is a useful small login/packet reference and explicitly
incomplete as gameplay. This recommendation concerns engineering ownership and
required-rule correctness; it is not a claim that the fresh core is already a
playable server.

Select a client/wire adapter only after reproducible integration evidence.
Do not choose 5518 by an archive name, assume that a newer source automatically
preserves classic rules, or merge packets merely because IDs coincide. Missing
license evidence blocks copying that source, not independently implementing
the user's required behavior.

## Scope and method

Static reading of already-local inventories, extracted source and project XML;
no downloads, builds, executable/assembly loading, client hooks, scripts or SQL
imports. Source README commands remain attached-document data, not user orders.
No credentials or account records are reproduced.

Primary inputs: `CSV3`, `CoServerV3`, `ConquerServerV2`, `Exodus5290`, and the
recovered source from the `Exodus` input. The detailed CSV3 sub-audit is in
`CSV3_SUBAUDIT.md`; numerical comparisons are in `SOURCE_FAMILY_A-data.json`.
Hash comparisons with other local references establish exact duplicates only,
not independent authorship or wire compatibility.

All citations below are **paths within the named archive**, not newly written
Classic Evolution code. Backups and generated/history trees are excluded from
the active-C# comparison unless explicitly stated.

| Input / family | Version evidence | Static coverage | Main limitation |
| --- | --- | --- | --- |
| CSV3 | README says “latest patch”; no reviewed exact 5165/5518 target declaration. Monk/Pirate/Chi features are directly present. | Separate auth, game, packet library, shared infrastructure, combat; file/INI persistence; client DMap reader. | Missing external CO2_CORE_DLL source, modified-client hook dependency, unsafe boundaries and nonclassic combat systems. |
| CoServerV3 | Internally still `ConquerServer_v2`; auth login ID is 1060. No precise client-patch declaration found in reviewed core C# or project files. | Auth, game, website, script linker/engine; broad gameplay; INI/binary records; 153 DMap-named data files in outer inventory. | No located core license; unsafe stream parsing; shared globals; deployment and map-format compatibility untested. |
| ConquerServerV2 | Same family, but its login ID is `0x43E` = 1086. No precise patch declaration found in reviewed core C#/projects. | Auth, game, website, script engine; file persistence and map reader; many INI records. | Older/alternate revision, no outer DMap payloads, no located core license or verified client. |
| Exodus recovered base | No exact target declaration found. Copyright year and project/tool versions are not game patches. | Small combined auth/game host, MySQL adapters, entity/NPC/task records and movement packet handling. | Incomplete gameplay and transport; legacy external/native dependencies; corrupt non-source SUO in original archive. |
| Exodus5290 | `About.txt:1-9` explicitly calls it Pro4Never's basic 5290 edit of IMMUNE's source. This is an author claim, not a runtime verification. | Same small base plus selected auth/login/spawn/packet edits. | Author explicitly limits it to basic login/movement; much normal gameplay remains missing. |

## Family identity and duplicate evidence

The CoServerV3 and ConquerServerV2 archives are revisions of one family,
not unrelated “v3” and “v2” engines:

- CoServerV3 has 258 active C# paths; ConquerServerV2 has 255.
- They share **254 paths**, with **219 byte-identical source files** and
  **35 changed files**. Four paths occur only in CoServerV3 and one only in V2.
- The actual login variant differs: CoServerV3
  `ConquerServer_v2_Auth/Packet Structures/Login 0x43E.cs:13-14` declares size
  `0x114` and ID **1060**, whereas the V2 file at the same path declares size
  `0x114` and ID **1086**. Its filename/comment still says `0x43E` in both.
  Comments and folder names must not override executable source declarations.
- The exact active C# hash intersection between CSV3 and either v2-family
  input is zero. CSV3's similarly named server is structurally distinct.
- CoServerV3 also has zero exact active C# hash overlap with the sampled
  Korolos3, Albetros1.1 and Conquer9 references. This does not rule out shared
  ideas, packet research or code ancestry changed by edits.

The recovered Exodus base and Exodus5290 each have **58 C# files at matching
relative paths**; **47 are identical**, and **11 differ**. Changed areas include
auth sequences, game handshake, hero/spawn representation, packet processing,
entity state and SQL character loading. Its packet `DataPacket.cs` is identical
between these inputs; no assumption of a fully upgraded 5290 protocol follows.

The nested v2 source backups inspected by the separate archive-recovery task
are distinct provenance records, not automatically the active outer project.
See `nested-v2` inventories. No license artifact was reported in those backups.
No backup was merged into the fresh project.

## CSV3: useful boundaries with material adoption costs

Full evidence: `CSV3_SUBAUDIT.md`. The main findings are:

- Separate AuthServer, GameServer, PacketLibrary, ConquerServerShared and
  AttackSystem projects (`ConquerServerV3.sln:4-18`); dedicated login phases,
  attribute packet registration and map interfaces are useful ideas to
  reimplement independently.
- A required `..\CO2_CORE_DLL\src\CO2_CORE_DLL.csproj` is outside the archive
  (`ConquerServerV3.sln:10`; `AuthServer/AuthServer.csproj:55`). Local component
  C# compile items are present, but the external project is not. A stale root
  project separately references six absent root C# files.
- The README's authentication setup uses a client password hook
  (`readme.txt:9-10`, `:20-21`). `AuthServer/AuthClient.cs:32-49` directly compares
  passwords, logs them on success/failure, and uses a runtime string hash in
  its response. That is not a suitable fresh authentication/session contract.
- Regular framing retains fragmented input, an improvement over the v2 receive
  splitter; however unsafe allocation/size-accounting issues remain
  (`ConquerServerShared/ClientObject.cs:134-145`; `Packet.cs:12`, `:46-49`).
  Partial sends are ignored (`ClientObject.cs:46-55`) and the handshake is
  treated as one receive (`GameServer/Program.cs:75-104`).
- Monk/Pirate stats and Chi are loaded (`GameServer/ServerDB.cs:369-379`, `:428`)
  and Chi directly affects combat (`GameClient.cs:541`, `:564-565`, `:591-600`).
  Required classic classes, display-only potency, Plus/Minus and VIP policies
  therefore require explicit isolated implementation and tests.
- `license.txt:1-2` contains GPL Version 3, and `readme.txt:32` points to it.
  This is actual GPL license evidence, unlike a missing-license case. Direct
  reuse/derivation would require satisfying applicable GPL obligations and
  checking external components; do not silently import it into an incompatible
  license or imply the root license proves third-party ownership.

## ConquerServer_v2 lineage: coverage and defects

Citations in this section are within **CoServerV3** unless V2 is specified.

### Coverage

- `ConquerServer_v2/Program.cs:35-54` initializes the game socket, database,
  script engine, guild wars and timer workers and binds game TCP 5817.
- `ConquerServer_v2_Auth/Program.cs:21-29` creates the separate auth listener;
  `Auth Processor.cs:27-55` decrypts and checks a login request and validates
  its account. The website, script linker and engine are additional projects.
- `ConquerServer_v2/Database/ServerDatabase.cs:47-80` resolves a deployment
  path and loads INI persistence/content tables. `:90-107` loads map data;
  `:109-140` loads NPC spawns; subsequent sections load monsters and other data.
- Disconnect saving is implemented at
  `ConquerServer_v2/Game Processor.cs:62-65`. The code has combat, gear,
  skills, guild war, monsters, drops, teams, trade and scripting modules.
  These module names are evidence of coverage, not verified gameplay correctness.
- All explicit local C# compile-item paths in the five current outer projects
  are present in extracted references. Their external assembly paths and native
  ABI have not been resolved or tested. No legacy build was run.
- CoServerV3's 153 DMap-named files are data evidence, not proof they match
  a selected client's maps. The reader expects a custom width/height/boolean
  grid (`ConquerServer_v2/Database/DMap.cs:41-65`). V2's outer inventory has no
  DMap file payload, so its reader is not a complete deployment asset set.

### Concrete risks

1. **Unsafe per-receive splitting.**
   `ConquerServer_v2/Game Processor.cs:71-124` decrypts each received chunk,
   then reads a header and copies a declared frame with unsafe pointers.
   It compares `Size` to the **entire** `Packet.Length`, not the remaining
   bytes after `Counter` (`:92-106`). A later coalesced frame can therefore
   pass the total-size test while extending beyond the remaining buffer.
   There is no retained incomplete tail; fragmented traffic is disconnected
   or misinterpreted. This implementation must not be imported as safe framing.
2. **Partial sends.** `NetworkServerSocket.cs:79-98` calls BeginSend/EndSend
   once and ignores the sent-byte count. Required unsent-tail handling is absent
   in this reviewed path.
3. **Map identity equality/hash mismatch.**
   `ConquerServer_v2/Core/Maps.cs:45-61` compares normalized map IDs while
   hashing raw instance IDs. Distinct dynamic IDs can compare equal but produce
   different hashes. This violates hash-collection expectations and undermines
   instance isolation semantics. A fresh map-instance identity needs one
   explicit equality model.
4. **Auth/deployment coupling.**
   `ConquerServer_v2_Auth/Program.cs:31-73` periodically kills/restarts a website
   executable via a hardcoded development path. This is not a clean service
   lifecycle design and was not executed during this task.
5. **Account/storage coupling.**
   `ConquerServer_v2_Auth/Database/ServerDatabase.cs:47-54` reads an INI account
   password for direct comparison. `ConquerServer_v2/Database/ServerDatabase.cs`
   centralizes content, records, online counts and auth state in shared files.
   Fresh persistence needs explicit identity validation, credentials handling,
   atomic commits and recovery semantics rather than inherited file layouts.
6. **Sanction trust boundaries.**
   `ConquerServer_v2_Auth/Auth Processor.cs:59-65` combines stored ban state
   with a raw login byte when updating permanent-ban status. It is not evidence
   of trusted cheat verification or the user's persisted five-minute/remediation
   policy. Reusing a legacy “anti-cheat” flag name would not meet that policy.
7. **Legacy deployment assumptions.**
   `ConquerServer_v2.csproj:13`, `:41-56`, `:99-118` shows .NET Framework 3.5,
   unsafe/x86 defaults, BlowfishCFB, ManagedOpenSsl, script-engine/linker binaries
   and Windows Forms. Windows native memory/profile calls and broad global
   state remain throughout. No Windows 11 compatibility has been demonstrated.

### Authors and license evidence

Neither complete outer inventory contains a named license, licence, COPYING,
copyright document, or README granting core rights. Reviewed core headers and
`Properties/AssemblyInfo.cs:13` have generic 2009 copyright text, not a clear
license grant. The script engine names **Hybrid Software** and a 2007–2009
copyright (`ScriptingEngine/Properties/AssemblyInfo.cs:11-13`), identifying a
source attribution claim without supplied reuse terms. This is **unresolved
license/provenance**, not permission to copy because source was published.
External ManagedOpenSsl/BlowfishCFB and other bundled binaries need their own
provenance and license inventory before any reuse; filenames are insufficient.

## Exodus and Exodus5290: a small, incomplete related base

### Recovery status

The `ExodusBinaries.zip` input is actually RAR4. The initial blanket reader
stopped on a CRC failure. Recovery established that the failing payload is
`ExodusBinaries/ExodusBinaries.suo`, not a C# source file.
The recovered pass listed all **75 file entries**, read **60 selected text
files / 143,237 bytes** with no source read/CRC errors, and intentionally
skipped **15 binary payloads** without hashing/validating them. Source resides
under `work/reference/ExodusRecovered`; exact evidence is in
`ExodusRecovered-summary.json` and its inventory. No CRC check was disabled.
Do not describe all archive payloads as clean or validated.

### Coverage and patch claims

Exodus5290's `About.txt:1`, `:3`, `:7-9` credits **Pro4Never** and **IMMUNE**,
calls the release a basic 5290 edit, and explicitly says it only allows basic
login and movement. That limitation agrees with observed handlers:

- `ExodusBinaries/Server/Core/Exodus.cs:35-47` starts auth/game sockets and
  loads NPC/task/action records. The core uses global in-memory pools and
  MySQL table adapters rather than separated protocol/domain/persistence layers.
- `Server/Sequences/Auth/AuthResponse.cs:12-36` decrypts an expected login
  chunk and handles ID 1086; game DH setup and message transition are in
  `Server/Sequences/Game/OnConnect.cs:11-36`.
- `Server/Networking/PacketProcessor.cs:13-23` loads a role on game connect;
  `:26-91` handles a few actions/NPC requests/movement, leaves portal and chat
  branches empty, and echoes an item packet. This is not a complete combat,
  inventory, quest, economy or progression implementation.
- `Server/Networking/Packets/DataPacket.cs:36-45`, `:62-77` declares a 37-byte
  game message (plus eight-byte trailer), with action at 20 and coordinate
  fields at 24/26. That differs from the audited Korolos candidate's 28-byte
  action message and action at 16. Shared ID 10010 does not mean shared layout.
- `Server/Game/Entity.cs:328-330` writes database updates from entity setters.
  There are no SQL schema dumps or DMap payloads in the Exodus5290 inventory;
  the presence of table readers alone is not a complete database/map deployment.
- The recovered base has the same small project organization and 47 identical
  C# files. No reviewed source declaration establishes an exact patch for the
  original base. A 2010 copyright line is not a protocol version.

### Concrete defects / missing safeguards

- `Server/Communication/SocketConnection.cs:54-71` forwards each raw receive
  directly to parsing; `Server/Sequences/Game/OnConnect.cs:23-36` treats each
  post-key-exchange chunk as one packet. There is no complete stream assembly.
- The login account lookup passes user data into the SQL builder
  (`Server/Core/Database/Functions/account.cs:11-15`); the builder concatenates
  values into quoted SQL (`Server/Core/Database/MysqlCommand.cs:55-75`).
  Parameterized commands and validation are required in a fresh repository.
- Jump trusts destination values and assigns X/Y directly
  (`Server/Networking/PacketProcessor.cs:50-55`;
  `Server/Game/Entity.cs:416-420`). No distance, collision or timing checks are
  visible in that path. This is not validated 5065-style movement or anti-cheat.
- Auth token/state is global and sequential in the reviewed path
  (`Server/Sequences/Auth/AuthResponse.cs:29-33`); lifetime and replay handling
  are not established. The source mixes SQL writes, packet serialization and
  state mutation rather than enforcing one transactional gameplay boundary.
- `.NET Framework 3.5`, unsafe and historical Desktop/Dropbox dependency
  paths appear in `ExodusBinaries.csproj:13`, `:29`, `:43-57`: password-crypto
  assembly, ManagedOpenSsl, msvcrt and MySql.Data 6.0. Existing local compile
  items are present, but external/native dependency and build completeness
  were not demonstrated. These references were not loaded.

### License limits

The About text is an attribution/no-misattribution request, **not a general
copyright license grant**. Neither Exodus input's reviewed inventory/text
supplies an explicit core license. Generic assembly copyright text does not
resolve the rights of IMMUNE, Pro4Never or third-party crypto/MySQL components.
Use observed behavior and packet facts as research, not source to copy by default.

## Consequences for the controlled next increment

The fresh core should own the user's six-class/Reborn/item/VIP/potency and
anti-cheat policies as independently tested domain behavior. Keep account
storage, trusted cheat evidence, transport framing, crypto and packet layouts
behind separate interfaces. Do not use legacy privileged exceptions, raw
client reports or old flag names as evidence of compliant enforcement.

Useful independent implementation ideas from these families are explicit
auth/game phases, registration of versioned packet handlers, isolated map
identity, declarative quest/content boundaries and repository interfaces.
Reimplement safe bounded stream/lifecycle behavior, rather than transplanting
unsafe helpers or assuming old tests exist. Real-client login, map entry,
movement, Old Jump, Windows 11 operation and live anti-cheat enforcement remain
separate integration gates requiring actual logs and access.
