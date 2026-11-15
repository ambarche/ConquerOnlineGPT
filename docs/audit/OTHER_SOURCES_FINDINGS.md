# Other supplied sources: static findings

**Current-policy note (2026-11-15):** Classic 5165 gameplay remains required,
but the client/wire version is open and 5518 is a candidate. Any older “strict
5165 profile” wording below means “do not mix layouts into one adapter”; it is not
a current decision that the final client must be 5165.

Audit date: 2026-11-15. Scope: extracted reference text from `Albetros1.1.rar`,
`5518 source - Albetros.rar`, and `CoFuture_Release.rar`, plus complete outer
archive inventories. No legacy solution was built, no legacy assembly was loaded,
and no supplied EXE/DLL was run. Findings are source observations, not client tests.

References below name an original archive and its internal file, followed by line.
The text reference copies live in `work/reference/Albetros11`, `Albetros5518`, and
`CoFuture` respectively. Line numbers include original blank lines. No database
passwords or historical IRC credentials are reproduced here.

## Source roles and version confidence

| Input | Evidence | Role for Classic Evolution |
| --- | --- | --- |
| Albetros1.1 | Separate Core, Encryption, Login, Game projects; game packet IDs 10005/10010/10017; .NET Framework 4.0 | Architectural reference only. Neither its name nor its assembly version establishes a client patch. |
| 5518 source - Albetros | Largely the same source family; archive name says 5518, but no explicit matching client-patch constant was found in the extracted text | Comparison reference only; 5518 compatibility is not proven and no protocol fields should enter any selected adapter merely because the file is related. |
| CoFuture_Release | README explicitly requires Conquer client **4348**, alongside a Qonquer-client claim | Historical reference only; unsuitable as the 5165 protocol base. No 5065 client behavior is verified by this archive either. |

CoFuture evidence: `CoFuture_Release.rar::CoFuture_Release/Readme.txt:12` and
`:20`. Its README's “Working Fine” statement is an untested author claim. Its
installation instructions were read as source context and were not followed.

Albetros source comparison was performed on all extracted `.cs` files by relative
path and raw bytes: 283 in Albetros1.1, 280 in the 5518-labelled archive; 280 shared
paths, **255 byte-identical**, **25 different**. Albetros1.1 adds:

- `Albetros.Game/Handlers/Events/TDM/Handler.cs`
- `Albetros.Game/Handlers/Events/TDM/Team.cs`
- `Albetros.Game/Objects/Table.cs`

The 25 changed shared files are mostly gameplay/event/command/object changes,
plus several enum, packet, equipment, database, and worker files. This large
overlap shows a common source family; it does not prove patch equivalence.

## Protocol observations: do not transplant these layouts

The following paths are inside **Albetros1.1.rar**; corresponding Walk/Data/Update
builder files are byte-identical in the 5518-labelled archive.

| Internal source | Observed behavior |
| --- | --- |
| `Albetros.Game/Packet/[10005] Walk.cs:38` | Allocates 24 + 8 bytes; header uses ID 10005 at line 41. Direction at offset 4, identity at 8, mode at 12, timestamp at 16, extra uint at 20 (lines 42-46). |
| `Albetros.Game/Packet/[10010] Data.cs:194` | Reads identity at 4, data at 8/12, timestamp at 16, action at 20, direction at 22, further fields through 36. Builder allocates 37 + 8 bytes and ID 10010 (lines 212-225). |
| `Albetros.Game/Packet/[10017] Update.cs:9` | `UpdateData.SIZE = 20`; builder uses ID 10017 at line 160. |
| `Albetros.Game/Packet/PacketBuilder.cs:13` | Writes little-endian native ushort length as total size minus 8 and type at offset 2. This is a static implementation observation, not proof of 5165 trailer rules. |
| `Albetros.Game/Packet/PacketHandler.cs:25` | `Split` treats the first ushort as packet length and adds 8; rewrites trailing bytes to `TQServer` (lines 35/50), handles multiple packets, returns on incomplete packet (lines 39-42). It reads the length before establishing a minimum 2-byte size. A fresh implementation needs bounded buffering and fragmented/coalesced-input tests; do not copy this routine. |

Game receive path: `Albetros.Game/GameServer.cs:69` invokes `Player.Receive`;
`Albetros.Game/Objects/Player.cs:1791` decrypts then calls `Handler.Split` at 1813.
The key exchange reads multiple lengths/offsets from the buffer at 1793-1807.
There was no runtime or hostile-input test of this legacy path.

For every candidate adapter, each message ID, offset, byte width, length, seal, direction, and
handshake transition must be established from the 5165 candidate and later client
evidence. Albetros's extended movement/data packet names and newer gameplay
features are not a substitute for that validation.

CoFuture's old jump handler reads previous coordinates at offsets 16/18 and new
coordinates at 12/14 (`CoFuture_Release.rar::CoFuture_Release/Server/GamePacketsIncomming/Jump.cs:28`).
It also leaves map-forbidden-area checks as a comment at line 37. These observations
are about a 4348-labelled source; they do not establish desired 5065-style timing,
animation, or correct validation. Old Jump must remain a behavior policy over the
5165 protocol, with explicit visual/timing comparison to an actual 5065 reference.

## Architecture lessons worth implementing afresh

1. **Separate executable hosts and reusable libraries.**
   `Albetros1.1.rar::Albetros.sln:4` defines Core, `:6` Encryption, `:8` Login,
   `:12` Game. Reuse the concept of boundaries, not the projects themselves.
   Login currently references Game (`Albetros.Login/Albetros.Login.csproj:104`),
   so the new design should move shared handoff contracts into an independent
   library to keep hosts decoupled.
2. **Repository boundary and explicit persistence scope.**
   `Albetros/Database/Repositories/IRepository.cs:6` defines repository contracts;
   `Repository.cs:17` uses explicit sessions/transactions for writes. Prefer small
   domain-specific repository contracts and parameterized writes in a new
   implementation; do not carry over an old binary ORM dependency or implicit
   global context. `NHibernateHelper.cs:15` ties config to machine name.
3. **Keep scheduled game work explicit and cancellable.**
   `Albetros/GenericActionList.cs:14` models delayed/repeating actions. Its timer
   dictionary has access/removal paths outside the same lock (e.g. 22-29,
   43-51, 57-65), so the concept is useful while the concurrency implementation
   should be rewritten with deterministic clock/cancellation tests.
4. **Remove global host coupling.**
   `Albetros.Game/Kernel.cs:70` stores clients in a static dictionary; world,
   persistence, map loading, worker threads, and IRC are all wired in Kernel.
   Split composition, state ownership, and domain behavior instead of reproducing
   this global mutable kernel.

## Dependencies and Windows 11 preparation risks

These are observed dependencies, not claims that the source cannot run on Windows
11. No Windows 11 execution was available in this audit.

- `Albetros1.1.rar::Albetros.Game/Albetros.Game.csproj:13` targets .NET Framework
  4.0; `:18` targets x86; `:26` enables unsafe blocks. Lines 38-64 reference
  BenchmarkTool, DMapLoader, IronPython, ManagedOpenSsl, Microsoft.Scripting,
  MySqlHandler, and NHibernate through legacy DLL paths under `bin/Debug`.
  `:69` references Windows Forms. Do not add these archive binaries to the new
  clean solution just to satisfy build errors.
- `Albetros.Encryption/Blowfish.cs:58` through `:71` imports `libeay32.dll`.
  ManagedOpenSsl and Liberate.Cryptography.PasswordCryptography are referenced in
  `Albetros.Encryption/Albetros.Encryption.csproj:35` through `:45`. Native bitness,
  cryptographic mode/IV/stream behavior, and handoff details need separate vectors.
- `Albetros/Native.cs:9` hardcodes a Windows system32 CRT path; lines 15-25 use
  native memcpy/memset, console handlers, and multimedia timing. Use managed
  spans and an injected clock in the fresh code.
- Login loads `config_<MachineName>.cfg`
  (`Albetros.Login/Kernel.cs:45`) while the ORM separately loads
  `<MachineName>.cfg.xml` (`Albetros/Database/Repositories/NHibernateHelper.cs:15`).
  `5518 source - Albetros.rar::Readme.rtf:10` also describes an incomplete ORM
  migration and duplicated configuration. A fresh host needs explicit validated
  config and local defaults.
- Albetros1.1 Kernel contains historical IRC endpoint/credential assignments and
  machine-gated startup (`Albetros.Game/Kernel.cs:132` through `:155`, gate at
  `:145`, call at `:149`). Do not reproduce that external integration. No network
  connection to any legacy endpoint was made.
- CoFuture is a Visual Studio 2005-era Windows Forms executable project with
  MySql.Data 1.0.9 (`CoFuture_Release/Server/CoFuture.csproj:61`), Forms at `:66`,
  and x86 configurations at `:37`/`:48`. Its old dependency model provides no
  advantage to the new 5165 foundation.

## Nested archives and audit boundary

The outer inventory records and hashes these nested files. A later bounded
inspection read their listings, hashes and selected text; see
`NESTED_FINDINGS.md` for results and remaining semantic audit limits:

| Outer archive | Nested entry | Size |
| --- | --- | ---: |
| Albetros1.1.rar | `Albetros.Game/bin/Debug/Map/oldMap.7z` | 524,492 |
| Albetros1.1.rar | `Albetros.Game/bin/Debug/NPCs/npcbackup.rar` | 111,641 |
| Albetros1.1.rar | `Albetros.Game/bin/Debug/NPCs/NPCs.rar` | 210,683 |
| 5518 source - Albetros.rar | `Albetros.Game/bin/Debug/NPCs/npcbackup.rar` | 111,641 |
| 5518 source - Albetros.rar | `Albetros.Game/bin/Debug/NPCs/NPCs.rar` | 210,683 |

The two NPC archive pairs have matching hashes across releases, as recorded in
their inventories. CoFuture's outer archive has no nested archive entries.
Compiled files, map payloads, and `.svn` history were inventoried but not loaded;
the extracted text excluded `bin`, `obj`, `packages`, and `.svn` subtrees.
No verified 5165 client was run or tested through this task's execution environment.

Result: Albetros1.1 remains a useful **design reference**, the 5518-labelled source
helps compare lineage, and CoFuture explains historical behavior. None establishes
5165 compatibility. A successful new solution build/unit-test run must be reported
separately from every real-client compatibility gate.
