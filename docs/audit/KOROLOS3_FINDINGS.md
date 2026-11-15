# Korolos3 static source findings

Audit date: 2026-11-15. Target supplied by the user: strictly protocol 5165;
Old Jump should feel like 5065 without changing the protocol target.

## Scope and evidence status

- Input `korolos3.rar`, SHA-256
  `1ff98849b69e3d4e2d34f730a7789cffa1c2f8ebf8f8e7389832549ae42156cc`.
- Top-level archive inventory: 1,184 files / 391,717,762 uncompressed bytes.
  Text extraction retained 178 files, including 62 `.cs` files. `.svn`,
  `bin`, `obj`, and binary payloads were not used as executable references.
- Primary server source root inside the archive: `rikardo updated/`.
  Additional source: `Epic WebServer/Epic WebServer/`.
- This report is static source evidence only. No legacy project was built;
  no supplied EXE/DLL, client, web server, SQL import, or server was run.
- No explicit `5165` or `5065` marker was found in extracted server C#.
  Filename and feature similarities do not prove its patch version.
  Korolos3 remains a candidate for 5165, not a verified 5165 implementation.
- No project `AGENTS.md`, `docs/`, `PROJECT_SPEC.md`, `SOURCE_AUDIT.md`, or
  `CODEX_FIRST_TASK.md` was found in the supplied archive inventory.

All citations below are paths **inside `korolos3.rar`**, with line numbers
from the extracted original text. Source citations can be checked against
the path / file SHA-256 in `Korolos3-inventory.csv`.

## Observed packet and cryptographic behavior

| Area | Direct source observation | Evidence |
| --- | --- | --- |
| Game envelope | UInt16 length at offset 0, UInt16 packet ID at 2, on a little-endian Windows runtime. An action builder allocates 36 bytes but declares 28. | `rikardo updated/Main/Packets.cs:1384-1396`; native ushort writes at `:55-58`. |
| Outbound game trailer | Both `AddSend` overloads overwrite the final eight bytes with ASCII `TQServer`. | `rikardo updated/Main/GameClient.cs:130-154`. |
| Inbound game trailer size | Gameplay dispatcher copies and advances by `declaredLength + 8`. This directly supports eight trailing bytes, independently of outbound behavior. | `rikardo updated/PacketHandler.cs:15-29`, `:972`. |
| Inbound game trailer contents | The dispatcher does not check the eight bytes. No `TQClient` literal was found in extracted C#. The expected client marker is **unknown** from this source; do not infer it from outbound `TQServer`. | `rikardo updated/PacketHandler.cs:15-29`, `:972`. |
| Authentication listener | TCP 9958; a new client receives a `Cryption` state and incoming bytes are decrypted before packet reads. | `rikardo updated/Main/AuthWorker.cs:59-79`, `:83-99`. |
| Login request | ID 1086; account bytes at offset 4 (16 bytes); skip 112 bytes; password bytes at offset 132 (16 bytes). Length is read but not validated. | `rikardo updated/Main/AuthWorker.cs:96-106`. |
| Authentication redirect | 32-byte packet, declared length 32, ID `0x41f` (1055), eight-byte token at 4, IPv4 text field at 12, UInt16 game port 5816 at 28. No eight-byte game trailer is added in this path. | `rikardo updated/Main/Packets.cs:1830-1840`; separate encrypted send in `Main/AuthWorker.cs:25-36`. |
| Game listener / handshake | TCP 5816; server sends a DH packet on connect. | `rikardo updated/Main/GameWorker.cs:14-34`. |
| DH and initial cipher | New game clients create DH G=5 and a hardcoded prime, initial Blowfish key and 8-byte IVs. IVs use `System.Random`, not a cryptographic RNG. | `rikardo updated/Main/GameClient.cs:41-70`. |
| Cipher mode | `GameCrypto` selects Blowfish CFB64; encrypt and decrypt keep separate IV/stream-position state and call native OpenSSL functions. | `rikardo updated/Main/Blowfish.cs:8-27`, `:55-73`, `:81-125`. |
| Handshake parsing | Decrypt incoming chunk, skip seven bytes, read uint length, signed junk/public-key lengths, compute shared DH key, then replace decrypt/encrypt IVs. These lengths are not validated against explicit protocol limits. | `rikardo updated/Main/GameWorker.cs:38-65`. |
| Game connect | ID 1052; eight-byte token at offset 4 indexes auth state. | `rikardo updated/Main/GameWorker.cs:69-85`. |
| Initial character info | ID `0x3ee` (1006), variable-length names and spouse, length excludes eight bytes. Existing-role login queues ANSWER_OK, character info, VIP status, time and other messages. | `rikardo updated/Main/Packets.cs:1580-1615`; `Main/GameWorker.cs:104-120`. |

**Interpretation:** this resembles a DH/Blowfish-era Conquer server, and supplies
testable candidate layouts. That resemblance does not establish the correct
5165 auth variant, field sizes, packet sequence, cipher state transitions,
or whether an actual 5165 client will log in or enter the map.

## TCP defects relevant to a fresh implementation

`Connection.cs:92-102` passes each received chunk directly to its callback.
The receive buffer is 1,024 bytes (`:67`, `:78`).
`PacketHandler.cs:15-29` and `:972` **do split multiple complete gameplay frames
coalesced into one receive**; it would be inaccurate to say there is no splitting.
However, an incomplete frame causes the catch to return, without retaining its
prefix for the next receive. A frame larger than the receive buffer therefore
cannot be reliably assembled through this path. Auth and handshake parsing also
operate on single chunks. Game connect ID 1052 is handled before the gameplay
splitter (`Main/GameWorker.cs:69-128`).

`GameClient.cs:115-120` and `AuthWorker.cs:29-36` call `Socket.Send` once and
ignore its returned sent-byte count. A fresh transport must retain unsent bytes.

## Old Jump evidence and limits

1. Packet ID 10010 is dispatched at `PacketHandler.cs:664-666`.
2. The legacy dispatcher reads only byte 16 as its action type. Action 137
   invokes Jump at `:831-834`. The outgoing builder has a wider action field
   (`Main/Packets.cs:1384-1396`, `:1457-1485`), so field width must be validated
   from real captures rather than copied from this one-byte switch.
3. The handler reads destination X/Y as UInt16 at offsets 8/10, stops mining
   and attacks, broadcasts the supplied frame, and updates location
   (`PacketHandling/Jump.cs:12-27`).
4. `Game/Character.cs:219-240` permits integer Euclidean distance less than
   22 and a wall-clock gap greater than 450 ms unless speed status bypasses it.
   `MyMath.cs:69-71` truncates the Euclidean square root to int. Destination
   collision and guild-war height checks are present. The location helper
   updates previous/current positions at `Game/Character.cs:242-248`.
5. Ride consumes five vigor and can bypass ordinary timing via the speed
   argument; see `PacketHandling/Jump.cs:17-23`.

These are Korolos3 mechanics, **not measured 5065 behavior**. There is no
evidence here for 5065 animation timing, jump arc, client animation resources,
or authoritative default distance/cooldown for Classic Evolution. Keep movement
policy separate from 5165 serialization. Do not rename these values as a verified
5065 profile or downgrade packets to 5065.

## Architecture and runtime risks

- Legacy .NET Framework 3.5 / Visual Studio 2008-style MSBuild project;
  unsafe blocks; Windows Forms; managed OpenSSL and MySQL references located
  under `bin/Debug`. Evidence: `NewestCOServer.csproj:2-14`, `:24`, `:33-49`.
- Windows native APIs and `libeay32.dll` P/Invoke; unknown supplied binaries
  must not be loaded. Evidence: `Native.cs:10-33`.
- Hardcoded `C:\OldCODB` and configured client asset path; startup loads data
  and binds listeners. Evidence: `Program.cs:59-86`, `:168-172`.
- Auth state uses a global Hashtable and a `System.Random`-generated token;
  no removal or expiry appears in the visible auth/game-connect paths.
  Evidence: `Main/AuthWorker.cs:54-57`, `:111-118`;
  `Main/GameWorker.cs:76-79`.
- Stored account password content is read from a user file and transformed
  using the legacy password routine; the included web registration writer
  writes the supplied password directly. Usernames are concatenated into
  filesystem paths without visible allowlist validation. Evidence:
  `Database.cs:736-750`; `Epic WebServer/Epic WebServer/Database.cs:12-20`;
  web parser checks lengths only at `Epic WebServer/Epic WebServer/Program.cs:121-128`.
  No account credentials are reproduced in this report.
- PM chat commands can stop/restart the executable. Evidence:
  `PacketHandling/Chat.cs:170-216`. This is source behavior, not evidence of
  malware; no binaries were run and no malware-free claim is made.
- Gameplay state is broadly global and mutable; broad catch-and-continue
  paths hide malformed-data and lifecycle faults. This favors a fresh bounded
  transport/domain split over building or incrementally trusting the archive.

## Nested archive scope

The following files are inventoried and hashed in `Korolos3-inventory.csv`.
Their inner listings, hashes and selected text were subsequently inspected in
the separate `NESTED_FINDINGS.md` report. They must not be silently treated as
current main-source files:

- `OldCODB/OldCODB.rar`
- `rikardo updated/Database.rar`
- `rikardo updated/Database.zip`
- `rikardo updated/PacketHandling/NPCDialog.rar`
- `rikardo updated/bin/Debug/debug.10.27.rar`
- `Epic WebServer/Epic WebServer/bin/Debug/Epic WebServer.rar`

## Recommended clean first primitive

Implement a fresh bounded little-endian **post-handshake game-frame decoder**
that retains fragmented input and emits all complete frames. Represent candidate
header length as excluding the eight trailing bytes, while preserving the
inbound trailer as unvalidated data until 5165 captures establish its contents.
Keep auth/redirect framing and DH handshake parsing separate. No native
OpenSSL or legacy assembly reference is needed for this primitive.

Meaningful tests: literal independently specified header bytes, declared-length
versus wire-length accounting, every possible split of a frame, two complete
frames plus a partial tail, incomplete input retention, zero/under-header
length rejection, maximum-length boundaries, stable packet order, and bounded
buffer behavior. Synthetic vectors verify local parser behavior only, not client
compatibility. Record source-derived assumptions beside each fixture.

Before implementing live login, capture a known exact 5165 client on Windows 11
in an isolated local test and identify auth variant, DH packet boundaries,
trailer contents, cipher key/IV transitions and initial game messages. Entering
the map and observing two clients jump must be separate acceptance gates.
