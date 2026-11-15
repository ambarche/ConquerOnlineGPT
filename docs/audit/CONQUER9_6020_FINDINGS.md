# Conquer9 source labelled 6020: static audit

**Current-policy note (2026-11-15):** Classic 5165 gameplay is fixed, while the
client/wire version is open. “Strict 5165” below is historical adapter context,
not the current final-client decision.

Audit date: 2026-11-15. Input: `conquer9-Source-6020.rar`, 21,824,738 bytes,
SHA-256 `b85c9e3efd2b2a79bd9daecc4856e5dac03866ee658e86c5aab8504eb9cdbdfa`.
The outer inventory has 967 files: 347 `.cs`, one `.csproj`, one `.sln`, 12 DLL
entries, six EXE entries, 273 `.map`, six `.dmap`, and one SQL dump. The bounded
extractor produced 352 reference text files, excluding build output/history.
No legacy code, project build, EXE/DLL, configuration, SQL, or embedded script
was executed. No credential values are reproduced here.

All source references below are original archive paths relative to
`conquer9/Conquer9/`, followed by line number.

## Patch evidence and selected role

The archive filename says **6020**, but `Program.cs:104` prints a source-update
banner naming **6012**. No standalone word `6020` or `5165` was found in the
extracted `.cs`, `.csproj`, `.txt`, `.config`, or `.ini` text. The banner is a source
author claim, not evidence that either client patch works. Do not label this
source as verified 6020 or 5165.

The packet layouts below differ concretely from the Korolos3/Rikardo candidate
being used for strict 5165. This archive also contains Chi, JiangHu, subclass,
auto-hunt, champion, and other additional systems. Relevant examples include
`Network/GamePackets/Chi.cs`, `JiangHu.cs`, `Subclass.cs`, and `AutoHunt.cs`.
These systems and layouts are outside the current foundation's scope.

Role: **separate later-era comparison reference**, not a replacement 5165 base.
It adds no actual client test or measured 5065 Old Jump evidence.

## Concrete packet observations

| Source | Static observation |
| --- | --- |
| `Network/GamePackets/Data.cs:175` | Main constructor allocates **41 + 8** bytes, declares length **41**, writes ID **10010**, and writes a clock value at offset **4** (lines 179-182). |
| `Network/GamePackets/Data.cs:200` | UID is at **8**, packed dwParam at **12** (225-233), timestamp property at **20** (247-255), action ID read as ushort at **24** but written as uint at **24** (259-267), facing byte at **26** (271-275). |
| `Network/GamePackets/Data.cs:141` | CompleteLogin constant is **251**, whereas the supplied Impulse source uses **132** (`Network/GamePackets/GeneralData.cs:27` in that separate archive). A shared type ID does not make action semantics interchangeable. |
| `Network/GamePackets/Data.cs:143` | Jump is still numbered **137**, but its surrounding layout has changed. Do not copy action numbers without the versioned message layout. |
| `Network/GamePackets/Data.cs:185` | Alternate constructor allocates a local `byte[] Buffer` rather than assigning the field at line 199, and writes overlapping fields at 12/14/16/18. This is an observed implementation inconsistency, not a tested runtime outcome. |
| `Network/GamePackets/GroundMovement.cs:17` | Movement packet is **32 total bytes**, declares **24**, ID **10005** (18-19), UID at **8** (37-40), movement type at **12**, timestamp at **16**, MapID at **20** (48-63). |
| `Network/PacketHandler.cs:71` | Reads header length/type, then reads an eight-byte client seal at the declared-length offset (78). The shown function does not establish buffer bounds before these reads. This path was not executed or fuzzed. |

For comparison, Korolos3/Rikardo GeneralData allocates **28 + 8** bytes, puts UID
at **4**, target/value at **8**, and action at **16**; its Movement allocates
**16 + 8**. Albetros's Data is **37 + 8**, action at **20**. These concrete layout
differences are a reason to isolate profiles and refuse silent packet mixing.
Shared IDs 10010/10005/137 do not establish client compatibility.

## Build/dependency observations

- `Mr.SanToS.csproj:13` targets .NET Framework **4.0**. Default platform is x86
  (`:5`), unsafe blocks are enabled (`:46`), and the configuration named
  `Debug|x64` actually sets `PlatformTarget` to **x86** (`:64` through `:70`).
- The same project references **AMD64** `CO2_CORE_DLL` (`:97`), alongside the
  x86 configurations. This is a static architecture/dependency mismatch needing
  investigation before any legacy runtime use; no architecture-loading test was
  attempted.
- External references include BouncyCastle.Crypto 1.7, cityLookUp, CO2_CORE_DLL,
  KinSocket, msvcrt, MySql.Data 6.6.5, NpcDialogs, and SystemExtensions
  (`Mr.SanToS.csproj:90` through `:139`). Most point into legacy `bin/Debug`.
- SQL Server ConnectionInfo/SMO references use relative paths escaping several
  levels into an unrelated `subsonic test/SubCommander` directory (`:105` through
  `:111`). Those dependency paths are not a reproducible fresh setup.
- System.Web and Windows Forms are referenced (`:131` and `:135`). Native imports
  include user32 (`Program.cs:56`), Windows INI APIs
  (`Extensions/IniFile.cs:24`), socket APIs
  (`Network/Sockets/ClientWrapper.cs:13`), and kernel/psapi memory calls
  (`MemoryCompressor.cs:15`). These are Windows coupling observations, not proof
  of Windows 11 success or failure.

The design offers examples of interfaces and message-specific classes, but the
large combined packet handler and legacy binary dependencies should not be
transplanted into the clean solution. No EXE/DLL or database row from this archive
is needed for the first development phase.

## Audit limits

One nested archive is recorded:
`conquer9/Conquer9/bin/Debug/database/Items.rar` (265,271 bytes). Its outer entry
was hashed. Its later bounded inner inspection is recorded in NESTED_FINDINGS.md: one Items.txt table, never imported or executed. Map/data payloads and
compiled artifacts were inventoried, not loaded. No launcher/client session,
native dependency loading, SQL migration, login, character creation, movement,
or combat compatibility was tested.

The direct gameplay target remains **Classic 5165**; Old Jump is a separately
validated 5065-style behavior requirement. This later-era source does not select
a client or remove any real-client validation gate.
