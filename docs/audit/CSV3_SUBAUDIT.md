# CSV3 static sub-audit

Audit date: 2026-11-15. Read the current fresh-project `AGENTS.md` and
`docs/PROJECT_SPEC.md` first. The target is now Classic 5165 **gameplay** with
5065-style Old Jump; client/wire version remains an evidence-based decision.
5518 is a candidate, not a selected adapter. This report does not apply the
superseded strict-client-5165 requirement.

## Recommendation

Keep the fresh modular core. Treat CSV3 as a comparatively well-separated
**GPL-scoped design and packet reference**, not an immediately adoptable main
server or a proven 5518 implementation. The source separates authentication,
gameplay, packets, shared infrastructure and combat, but depends on an omitted
CO2_CORE_DLL project and external client/data files. It couples authentication
to a client password hook, has concrete security/transport issues, and mixes
later gameplay systems into stats. Adopting it would require license compliance,
dependency recovery, considerable correction and client validation before
there is evidence it reduces project risk.

## Input and audit boundaries

- Input: `CSV3.zip`, 261,547 bytes. SHA-256:
  `3166cb48f0315960c4354ab64ec22fcceee6f6b9fdfad4878f10318d2ac938c6`.
- Complete outer inventory: 234 files / 885,190 uncompressed bytes; 164 C# files,
  163 unique C# hashes, six C# project files, one solution, plus C++ hook/launcher
  source. Source-count comparison excludes generated/history subtrees.
- Evidence: `CSV3-inventory.csv`, `archive-summary.json`, extracted original
  files under `work/reference/CSV3`. A small `readme.textile` and extensionless
  `trunk` listing were additionally read from the already-local ZIP as text;
  neither contains a version claim or additional license grant.
- No legacy build, executable, assembly, script, injected hook or client was run.
  README setup commands are inspected content, not adopted instructions.
  Static completeness below is not runtime completeness or a malware audit.

All path:line citations below are relative to the CSV3 archive root.

## Version and lineage evidence

`readme.txt:1-3` describes a community server for the **latest patch**, without
an exact game patch. No exact 5165/5065/5518 client-target declaration was found
in the reviewed C#/C++ and text. A source revision listing says
`conquerserverv3 - Revision 149`; this is an SVN/source revision, not client patch
149 or proof of any game version. `.NET v4.0` / VS2010 project markers are tool
versions, not Conquer patches.

Later-feature evidence is concrete: `GameServer/ServerDB.cs:369-379` loads
Monk/Pirate stats as well as classic classes; `:428` initializes Chi;
`GameServer/GameClient.cs:541`, `:564-565`, `:591-600` adds Chi to life, attack,
critical, breakthrough and other combat stats. These support a later/mixed
gameplay lineage, not a precise patch number. A misleading filename must not
promote this to a verified 5518 source.

`PacketLibrary/GameConnect.cs:10-16` reads session/password values but leaves
the game/resource version fields as comments. It therefore supplies no actual
client-version gate in that reader.

## Coverage and architecture

| Area | Observed implementation | Completeness limit |
| --- | --- | --- |
| Authentication | Separate `AuthServer`; listener setup at `AuthServer/Program.cs:75-88`, packet handler at `AuthClient.cs:29-51`, auth DB configuration at `ServerDB.cs:17-30`. | Uses a client hook to avoid the original password-encryption implementation (`readme.txt:9-10`, `:20-21`). Not a verified unmodified-client login path. |
| Game login / transport | Separate `GameServer`, DH handling and explicit transition to ordinary framing (`GameServer/Program.cs:53-105`), packet invocation, world startup (`:207-237`). Initial login sequence at `GameServer/LoginSequence.cs:11-50`. | Handshake parsing treats one receive as its reply; no real client/network lifecycle test occurred. |
| Packets / shared domain | Dedicated `PacketLibrary`, `ConquerServerShared`, `AttackSystem`; solution at `ConquerServerV3.sln:4-18`. Attribute-based packet/action registration is present. | Unsafe mutable packet memory and globals mix protocol, transport and state; reusable project boundaries do not establish safely reusable implementation. |
| Persistence | Files/INI records via `DBCore`, `DBFile`; account/role saving at `GameServer/ServerDB.cs:1114` onward. | Windows profile-API dependence (`ConquerServerShared/Database/DBFile.cs:12-17`), direct writes, no reviewed atomic gameplay transaction abstraction. |
| Maps / assets | `GameServer/DataMap.cs:159-195` loads gamemap and DMap cell data; portal loading at `:199-216`. | Requires a separately installed client directory and its assets. The source ZIP does not supply a full deployment data/client set (`readme.txt:12-18`). |
| Gameplay | Inventory, gear, combat, monster AI, trade, teams, NPC/item scripting and later systems exist. | Broad feature names are not proof of complete/correct branches. Current required class, Plus/Minus, potency, VIP and anti-cheat policies are not established by this source. |

The main solution explicitly references an external
`..\CO2_CORE_DLL\src\CO2_CORE_DLL.csproj`
(`ConquerServerV3.sln:10`; `AuthServer/AuthServer.csproj:55`). No CO2_CORE_DLL C#
source appears in this archive's complete inventory. The five principal managed
projects' declared local C# compile items are present in the extracted tree,
but the separate root `ConquerServerV3.csproj` references six missing root C#
files; it appears stale relative to the component solution. This is a static
include check, not a successful build claim.

## Concrete defects and integration risks

1. **Password handling / logging.** `AuthServer/AuthClient.cs:32-49` compares the
   supplied password directly to an INI value, prints username/password on both
   success and failure, and uses `Password.GetHashCode()` in the login reply.
   No credentials are reproduced here. A runtime string hash is not a robust
   cryptographic session proof and is unsuitable as a new cross-runtime contract.
2. **Account path construction.** The same handler concatenates the client
   username into a filename (`:33`). `DBCore.cs:21-25` combines it without an
   allowlist/canonical-root check in that reviewed path. Validate identifiers
   and keep account persistence behind a fresh repository boundary.
3. **Partial sends ignored.** `ConquerServerShared/ClientObject.cs:46-55` performs
   one BeginSend/EndSend and discards the sent-byte count; it does not resend a
   partial remainder in that path.
4. **Framing is improved but still unsafe.** `ClientObject.cs:88-149` does retain
   partial header/body reads. However the body-size check only rejects values
   greater than 1,024 (`:134-145`); packet allocation is 1,024 bytes
   (`Packet.cs:12`; constructor `:46-49`). A declared wire size of 1,026 gives
   a body of 1,024 and passes that check, while the header was already written
   into the packet and body decryption starts at its advanced stream pointer.
   This yields a visible size/accounting risk. Packet read/write/seek helpers
   lack a consistent bounds-checking layer (`Packet.cs:68-98`, `:128-148`).
5. **Handshake fragmentation.** `GameServer/Program.cs:75-104` handles one
   EndReceive as the DH reply and then starts the regular receive chain.
   Fragmented/coalesced handshake data needs an explicit, bounded state machine.
6. **State/lifecycle.** Global dictionaries, cached arrays and background work
   are widespread. `ProcessFactory.cs:24-32` loops forever with no cancellation
   or exception boundary; program `/quit` remains a TODO
   (`GameServer/Program.cs:45-51`). `DataMap.cs:138-145` dereferences the result
   of TryRemove without checking success, a possible concurrent-removal null path.
7. **Validation omissions.** Action time-fraud validation is commented out
   (`GameServer/ActionHandler.cs:33-34`); the achievement award path trusts
   requested data with an explicit verification TODO
   (`GameClient.cs:1687-1693`). This is not the user's persisted warning /
   five-minute remediation / confirmed-repeat policy.
8. **Classic gameplay drift.** Chi affects combat (`GameClient.cs:541`,
   `:564-565`, `:591-600`), Monk/Pirate stats are loaded, and combat has TODOs
   (`AttackSystem/NewAttackSystem.cs:52-54`). A TODO for battle power is not
   evidence that potency is display-only in every path. Required gameplay must
   be specified and tested independently, not assumed from old defaults.

## Authors, license and dependencies

There is strong **GPLv3 license evidence**, not a missing-license finding:
`license.txt:1-2` is the GNU GPL Version 3 text and the project README points
to it at `readme.txt:32`. GPL reuse/derivation must preserve applicable notices,
meet corresponding-source/distribution duties when triggered, and consider
the complete resulting work; do not silently copy code into an incompatible
license. Presence of a root license does not independently settle provenance
or permissions for every external dependency.

`readme.txt:5-10` credits CptSky for CO2_CORE_DLL and InfamousNoone for the hook;
`:27` credits Saint / tao4229 for scripting. `:37-44` lists community thanks.
`PacketLibrary/readme.txt:1-8` credits packet contributors and packet-analysis
tools; `:32` signs `#infamousnoone`. `CSV3Hook/CSV3Hook.cpp:12-15` attributes the
hook-library lineage to InfamousNoone. Assembly copyright lines say 2012 but
do not name a rights holder. These are source author claims, not independent
rights verification.

Dependency evidence:

- .NET Framework 4 / x86 / unsafe (`GameServer/GameServer.csproj:13-26`), with
  a misleading Debug x64 configuration targeting x86 at `:38-44`.
- External CO2_CORE_DLL (`:72-73`), with a missing external project source in
  the solution and unverified separate license provenance.
- IronPython 2.7 and Microsoft Dynamic/Scripting assemblies via historical,
  hardcoded paths (`:75-93`); README also names SevenZipSharp and a SEVENZIP
  build symbol (`readme.txt:23-28`). Their individual license terms are not
  supplied by those mere references.
- EntityFramework 4.3.1 appears in
  `ConquerServerShared/packages.config:3`; this package declaration is not
  evidence of a fully implemented EF persistence layer.
- Native Windows profile APIs / CRT memory helpers / C++ hook and launcher
  are part of the design. The hook's process-memory patching and password
  interception are source behavior (`CSV3Hook/CSV3Hook.cpp:29-43`, `:79-96`,
  `:153-170`), not a malware verdict or an instruction to run it.

No tests were found or run for the legacy source. No Windows 11, login, map,
movement, Old Jump or anti-cheat enforcement claim follows from this inspection.

## Family comparison

CSV3 has **zero exact C# file-hash overlap** with either the reviewed
CoServerV3 or ConquerServerV2 inventories, after excluding generated/history
subtrees. This does not rule out intellectual lineage, but the naming alone
must not collapse CSV3 into the `ConquerServer_v2` family. CSV3 is structurally
different: auth/game/packets/shared/combat projects, versus the other family's
combined legacy server organization. The parent family audit covers their
actual near-duplicate relationships separately.

Useful ideas to reimplement independently: explicit login phases, separate
packet registration, an interface around map/role state, complete stream
assembly, and content scripting separated from wire transport. Do not import
the unsafe packet implementation, client password hook, globals, historical
credentials/data or later combat bonuses into the fresh core.
