# Additional uploads: static source and data audit

**Current-policy note (2026-11-15):** Classic 5165 gameplay is fixed; client/wire
version is open. Historical strict-client statements in this report are superseded.

Audit date: 2026-11-15. This supplements `OTHER_SOURCES_FINDINGS.md` and
`KOROLOS3_FINDINGS.md`. No supplied executable, DLL, legacy solution, launcher,
SQL dump, or script was run. Archive data and PE/CLR headers were read as bytes;
the PE was never loaded as a process or assembly. No actual client session was
tested. All patch/behavior claims remain provisional until client evidence exists.

## Duplicate uploads

The complete archive SHA-256 values in `archive-summary.json` identify two pairs
of exact duplicate uploads:

- `Conquer Online Source (impulse).rar`: two copies, both 4,169,052 bytes,
  `b54fcdb7d07c47ba8ad639d63ce0e1ea9e45f082d5e7bdefdff5169495646afa`.
- `Conquer Launcher.rar`: two copies, both 1,287,794 bytes,
  `0f236cdbe4831a1d87d7ae2ea2c8c40ece5238c865374bea1db4059d30d0c2a7`.

An exact duplicate is one input repeated, not independent compatibility evidence.

## Impulse source

The archive has 277 files, including 76 `.cs`, two `.csproj`, 153 `.dmap`, four
EXE entries, and five DLL entries (including two NpcDialogs.dll entries). Source
files extracted for reference exclude generated/build output and old history.
No explicit `5165` patch constant or client claim was found in the extracted text.
The README attributes the source to Impulse and uploader gerble93, but specifies
no client patch (`Conquer Online Source (impulse)/README.txt:5`).

Paths below are relative to the archive's
`Conquer Online Source (impulse)/Conquer_Online_Server/` directory.

| Source evidence | Observation and implication |
| --- | --- |
| `Conquer_Online_Server.csproj:13`, `:35`, `:43` | Targets .NET Framework 3.5, default x86 build, unsafe enabled. Not suitable to import into the fresh managed solution unchanged. |
| `Conquer_Online_Server.csproj:76` through `:84` | References ManagedOpenSsl, MySql.Data 1.0.9, and NpcDialogs. Some references resolve to legacy build-directory DLLs; no supplied DLL was loaded. |
| `Network/Cryptography/GameCryptography.cs:52` through `:64` | Native `libeay32.dll` imports. Mode/IV/counter/handshake semantics need independent test vectors and client validation. |
| `Network/GamePackets/GeneralData.cs:29` | Jump action number 137. Constructor at lines 37-39 allocates 36 total bytes, declares 28, and writes ID 10010. |
| `Network/GamePackets/GeneralData.cs:43`, `:49`, `:61`, `:73`, `:93`, `:105` | Identity at offset 4, packed target at 8, action as ushort at 16, timestamp at 12, ushort parameters at 20/22. This resembles the Korolos/Rikardo action family, not a complete proof of 5165 behavior. |
| `Network/GamePackets/GroundMovement.cs:13` | Allocates 24 total bytes with declared length 16 and ID 10005. Its UInt32 header writes at offsets 0 and 2 overlap; the `IsRunning` property uses byte 9, which overlaps its own UID at 8-11 (lines 27-40). These details need review rather than copying. |
| `Network/PacketHandler.cs:3274` | Jump handler checks previous-jump elapsed time, reads target from packed dwParam, uses an available map-floor check, and limits Euclidean distance to 20 (lines 3276-3292). The no-map branch still permits movement (3323-3333), so a fresh implementation must define a stricter missing-map policy. |
| `ServerBase/Kernel.cs:39` | Legacy timing formula is `200 * distance / 10` milliseconds, using a truncated Euclidean distance computed at lines 19-21. This is a source observation, **not a measured 5065 Old Jump requirement**. |
| `Database/DMaps.cs:20` through `:30` | Reads a uint count, uint map ID, length-prefixed ASCII path, and a trailing int from GameMap.dat. Supports the structural interpretation below; it does not prove patch version or correct geometry. |
| `Progress.txt:1` through `:37` | Lists auth/game features as progress notes. These are author claims and do not count as executed tests. |

There are no nested archive entries in the Impulse inventory. Impulse is useful
as a second static reference for action/message interpretation and movement
validation. It should not replace the user-selected Korolos3 candidate merely
because its structure looks cleaner or its message numbers coincide.

## Standalone Rikardo compared with Korolos3's embedded Rikardo

`rikardo updated.rar` has 245 files and 66 `.cs` entries. Its reference text was
compared with `korolos3.rar::rikardo updated/` by relative path and raw bytes:

- All extracted text: 71 standalone vs 64 embedded; all 64 embedded paths shared,
  **37 identical**, **27 changed**, seven standalone additions.
- C# source only: 66 standalone vs 59 embedded; 59 shared,
  **33 identical**, **26 changed**, seven standalone additions.
- Standalone additions: `Features/DMScore.cs`, `Features/Flowers.cs`,
  `Features/PKTournament.cs`, `Features/sr.cs`, `PacketHandling/ItemLock.cs`,
  `PacketHandling/ItemPacket/Durability.cs`, and
  `PacketHandling/ItemPacket/Repair.cs`.

Concrete protocol/behavior differences (paths relative to `rikardo updated/`):

| Evidence in standalone upload | Comparison result |
| --- | --- |
| `PacketHandling/Jump.cs:10` through `:34` | Compared line by line with Korolos's corresponding file: the only difference is the rejected-jump diagnostic text at line 31. The coordinate offsets at 8/10, call to AbleToJump, mounted-vigor handling, accepted-jump broadcast, and correction packet remain the same. This does not establish that either implementation is correct. |
| `Main/Packets.cs:306` | Adds an ItemLock builder with ID 2048; its handler is added in `PacketHandler.cs:35`. |
| `Main/Packets.cs:1445` | Adds a flower builder with ID 1150; handler added at `PacketHandler.cs:80`. Also adds breeding-related builders at lines 1457/1474. |
| `Main/Packets.cs:1396` | Core GeneralData still allocates 28 + 8 bytes, writes ID 10010 and action at 16 (as a 32-bit value); target/value fields follow the same candidate family. |
| `Main/Packets.cs:1292` | Core Movement still allocates 16 + 8 bytes, ID 10005. |
| `PacketHandler.cs:1131` | Jump action 137 still dispatches to the jump handler. |

Other changed files cover world/state, DB persistence, equipment, combat, UI,
guilds, skills, mining, program startup, and packet dispatch. This is a related
modified source, not an identical copy, and must retain separate provenance.
The extra features are outside this task's initial 5165 foundation.

Nested entries were initially inventoried and hashed, then inspected in the
later bounded pass documented in `NESTED_FINDINGS.md`:
`rikardo updated/bin/Debug/debug.10.27.rar`, `rikardo updated/Database.rar`,
`rikardo updated/Database.zip`, and `rikardo updated/PacketHandling/NPCDialog.rar`.

### Shared IDs do not establish shared layouts

Korolos/Rikardo, Impulse, and Albetros all use IDs 10005 and 10010. That coincidence
proves neither compatibility nor incompatibility. A concrete difference is that
Albetros's Data builder allocates **37 + 8** bytes and places action at **20**
(`Albetros1.1.rar::Albetros.Game/Packet/[10010] Data.cs:212`), whereas the
Korolos/Rikardo/Impulse candidate family uses **28 + 8** and action at **16**.
Albetros's Walk is **24 + 8** bytes vs **16 + 8** in Korolos/Rikardo/Impulse.
Each field/length/direction must therefore be tracked per profile and supported
with evidence. Layouts remain isolated per candidate adapter; no client is selected.

## Standalone OldCODB

`OldCODB.rar` contains 1,176 files: no C# project/source; one SQL dump, 187 INI
files, 42 DAT files, 153 DMap files and supporting map assets, historical user
state, one AutoAccMaker EXE, one MySql.Data DLL, and one nested OldCODB.rar.
It is data/reference material, not a buildable new server.

Compared by original path/hash with Korolos3's embedded `OldCODB/` directory:
918 paths are shared, **872 exact byte matches** and **46 changed**. The standalone
upload has 1,176 files vs 943 embedded entries. The SQL dump is an exact hash
match (`41367f72680a59f9b24402bff033347589a47c0ffb484ff3376a0907456e312b`).

The dump identifies MySQL 5.0.86 at `OldCODB/database.sql:4` and defines accounts,
characters, enemies, friends, items, proficiencies, skills, and stats tables
(CREATE TABLE statements at lines 29, 54, 125, 148, 169, 208, 237, 298). It also
includes historical record data. No SQL was imported, and no account/character
records or credentials are copied into the fresh solution or report. Treat any
future migration as explicit data conversion with synthetic/local test records.

Nested `OldCODB/OldCODB.rar` was subsequently inspected in the bounded pass;
see `NESTED_FINDINGS.md` for its listings, hashes, source/data findings and limits.
The EXE/DLL were not run or loaded. No new source uses these dependencies.

## Launcher: bounded PE metadata only

Both duplicate `Conquer Launcher.rar` uploads contain only `Play.exe`:

- Entry size: **1,364,480 bytes**.
- Entry SHA-256: `e2cc71e40f67d6d4fa354e559fc158a6503de842a0d86478f62a2a93715c5560`.
- DOS signature `MZ`; PE signature at file offset **0x80**.
- COFF machine **0x014c (I386)**, PE optional-header magic **0x010b (PE32)**,
  three sections (`.text`, `.rsrc`, `.reloc`).
- CLI data directory: RVA **0x2008**, size **72**. The raw CLI header reports
  flags **0x1 (ILONLY)**. CLR metadata signature `BSJB`, version string
  **v2.0.50727**. This identifies a managed PE image, not its supported game patch.
- PE security/certificate directory is zero. This means no embedded Authenticode
  certificate directory was found in this file; no trust or malware verdict is
  inferred from it.

Machine I386 on an ILONLY managed PE does not alone prove mandatory 32-bit process
execution. No OS loader, reflection, CLR, decompiler, or binary-supplied code was
used. Static headers cannot establish launcher behavior, endpoint configuration,
client version, safety, or successful login. No launcher source is included in
this archive, so it remains an **unverified binary-only artifact** and is excluded
from the clean solution. Raw findings: `launcher-pe-metadata.json`.

## GameMap.dat: bounded structural inspection

`GameMap.rar` contains a single **5,805-byte** `GameMap.dat` entry with SHA-256
`764739cf83a27be1ab84efaba69751ba5a06749381b986770d65c8eefef08b5e`.

The following little-endian parse consumed the file exactly, using a maximum of
10,000 entries and 1,024 bytes per path during inspection:

1. Offset 0: uint32 count **176** (`b0 00 00 00`).
2. Per entry: uint32 map ID; uint32 ASCII-path byte length; path bytes; one
   trailing uint32 whose semantic meaning is not asserted here.
3. **176 entries parsed**, **5,805 bytes consumed**, **0 trailing bytes**,
   **0 duplicate map IDs**. Longest path is 30 bytes. All parsed paths are relative
   and no drive/parent traversal was found. Trailing values: 166 records with 256,
   10 with 128.

Examples: map ID 1000 -> `map/map/desert.DMap`; 1001 ->
`map/map/d_antre01.DMap`; 1002 -> `map/map/newplain.DMap`. These establish index
structure only; map collision/height/tile data are separate files.

The entire GameMap.dat entry is byte-identical to
`korolos3.rar::OldCODB/ini/GameMap.dat` and to
`OldCODB.rar::OldCODB/ini2/GameMap.dat`. The standalone OldCODB's
`OldCODB/ini/GameMap.dat` is a **different 5,844-byte** entry. Impulse's bundled
GameMap.dat is also different (**5,476 bytes**). Never silently replace one with
another based on filename.

Each of Korolos3, OldCODB, and Impulse inventories contains 153 DMap files with
153 unique case-folded basenames. **Nine** of this supplied GameMap.dat's map-ID
records reference basenames absent from each inventory. This was only a basename
cross-check: it does not validate full directory resolution, sharing/aliases,
geometry, walkability, height, or patch ownership. The standalone index cannot
serve as proof that a complete and correct map set is present.

Raw parse results (including record IDs/paths): `gamemap-structure.json`.

## Effect on first development phase

Keep Korolos3 as the chosen static **candidate**, use Albetros1.1 for architectural
ideas, and use Impulse/Rikardo for independent source comparison. Do not import
legacy executables, maps, SQL records, or binary dependencies into the clean C#
build. No additional upload establishes a verified 5165 client or measured 5065
Old Jump animation/timing. Real-client validation still requires controlled
Windows 11 runs, identified client hashes/version, and packet/behavior evidence.
