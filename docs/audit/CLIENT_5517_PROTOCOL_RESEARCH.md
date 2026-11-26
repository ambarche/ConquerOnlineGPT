# 5517 protocol research — static candidate evidence

Updated 2026-11-17. Status: `UNDER REVIEW` / physical runtime `NOT RUN`.

This document records physical-client disassembly plus source observations that
guide the 5517 adapter. It is not a complete protocol specification and is not
proof that the client accepts our server at runtime. No client executable, DLL,
launcher or legacy server was run. The PE and selected files were inspected only
as data.

## Evidence boundary

- Physical artifact: `5517.7z`, `version.dat=5517`, archive SHA-256
  `e44d7a30cfdf3ad3af79ea123599ebbcfe85786493ae24a5a3a3ac2a4014c080`.
- Physical `Conquer.exe`: SHA-256
  `b6ba5ab8573ec073ea271f57b16fa14de1c67bfb44efd5aa7cfbfc0d3b488a62`,
  PE32 timestamp 2011-07-21. Static string/disassembly inspection was performed;
  the file was not loaded or executed.
- Closest source candidate: Albetros labelled 5518. Albetros 1.1 and the 5518
  tree are byte-identical for the login server, seed/response structures,
  login cipher, game-server handshake, connect, walk, general-data and action
  enum files checked. Their `Player.cs` differs.
- Independent comparison: Impulse Base labelled 5165. Its login request and
  redirect model materially differ from Albetros; familiar packet IDs do not
  make the layouts interchangeable.
- Missing decisive evidence: a redacted byte capture from the real 5517 client,
  its Windows 11 launch/dependency result, the client-to-server DH reply, cipher
  transition, negative login cases and the first decrypted world packets.

## Controlled validation checkpoint — 2026-11-17

The approved bounded validation continued from Git checkpoint `7c999d5`. The
working tree was clean before documentation changes. The current executor is
Linux, not the required isolated Windows 11 environment. The audited 5517
`Server.dat` is still opaque binary data and no reviewed reversible account-
endpoint encoder/decoder or observed hostname exists. Consequently the physical
client was not executed and the validation stopped before physical TCP. No
legacy binary, DLL, launcher, source build or production configuration was run or
changed.

The existing loopback observation method was re-reviewed, not reimplemented:
`Start-LoginObservation.ps1` launches the reviewed fresh GMTest host bound to
`127.0.0.1:9958`, sends the exact eight-byte `1059` seed and records only
sanitized event/count evidence. It does not edit `Server.dat`, launch the client,
authenticate, redirect or prove compatibility. `Prepare-GMTest.ps1` hash-pins the
three client files and refuses non-Windows-11 execution. The method is suitable
once endpoint configuration is independently resolved; the endpoint prerequisite
itself remains `BLOCKED`.

Revalidated local client identities:

| File | SHA-256 |
| --- | --- |
| `Conquer.exe` | `b6ba5ab8573ec073ea271f57b16fa14de1c67bfb44efd5aa7cfbfc0d3b488a62` |
| `Server.dat` | `0b4d366786aa4498c7e470f10fd8bca716bc1d6cbda1eb3894666183f8327a90` |
| `version.dat` | `5078bca8d0b0f7f9d30f3c1883e2b42f6d616761d312331a6ca7dd5776d590a8` |

### Albetros 1.1 versus 5518 reference

The relevant files below are byte-identical across the inspected Albetros 1.1
and 5518-labelled trees: `Albetros.Login/LoginServer.cs`,
`Albetros.Login/Player.cs`, `PasswordSeedPacket`,
`AuthResponse`, `AuthCrypt`, game server, DH/Blowfish exchange, connect `1052`,
create-role `1001` and player-info `1006`. The 5518 tree therefore supplies no
independent confirmation of these connection/login/character layouts; it is a
duplicate lineage reference for this gate. The much larger Game `Player.cs`
differs and is not included in this byte-identity claim.

| Gate | Physical 5517 evidence | Albetros 1.1/5518 behavior | Validation result |
| --- | --- | --- | --- |
| TCP connection | No physical run; endpoint still unresolved | Login and Game listeners exist in source | `BLOCKED / NOT RUN` |
| Login initiation | Handler reads seed at offset 4 in an 8-byte `1059` candidate | Sends size 8, type 1059, `uint` seed | `STATIC SHAPE MATCH`; runtime handshake not tested |
| Auth request | Exact constructor, declared length and offsets remain unconfirmed | Accepts 1060/1086; username offset 4 and encrypted password block offset 132; candidate login cipher/RC5 flow | `UNKNOWN / NOT TESTED`; cannot decode or authenticate safely |
| Auth response/handoff | 1055 reads fields at 4/8/12/16 and address at 20; total length unknown | Declares size 54 but named fields occupy only bytes 0..35, leaving 18 unexplained bytes; sends account/key/port/address | `PARTIAL STATIC MATCH` with unresolved length/tail; no safe encoder proof |
| Game handshake | Crypto-family strings only; no client reply/vector or transition capture | Immediately sends custom DH blob, derives key and sets IVs through native OpenSSL/unsafe parsing | `UNKNOWN / NOT TESTED` |
| Game connect | Decrypted 1052 builder declares 28, fields at 4/8 and 16 bytes at 12 | Parses exactly those offsets, but trusts legacy framing and opaque semantics | `STATIC SHAPE MATCH`; encrypted runtime and token meaning untested |
| Character create/select | Only packet IDs are insufficient; no captured selection flow | 1001 contains many `Unknown` fields, suspicious comments and a hard-coded disconnect path; no demonstrated multi-character selection | `INCOMPLETE / NOT TESTED` |
| World entry | No physical evidence | 1006 has offset asymmetry/unknown fields; initial EnterMap sends are commented out; finish ordering depends on client action 75 | `BROKEN/PARTIAL REFERENCE / NOT TESTED` |
| Movement | IDs only; no decrypted vectors or Old Jump measurement | Candidate walk/jump handlers exist | `NOT TESTED` |

Additional reuse blockers observed in Albetros 1.1 are plaintext username/password
logging, swallowed login exceptions, native OpenSSL/C-runtime coupling, unsafe
offset parsing and weak packet/state validation. These do not disqualify it as a
research candidate, but the code cannot be adopted as-is.

## Safe endpoint configuration validation — 2026-11-17

This follow-up continued from clean checkpoint `0fc9739`. It did not execute or
modify a client, launcher, DLL or legacy server. Original hashes remain:

- `Conquer.exe`:
  `b6ba5ab8573ec073ea271f57b16fa14de1c67bfb44efd5aa7cfbfc0d3b488a62`;
- `Server.dat`:
  `0b4d366786aa4498c7e470f10fd8bca716bc1d6cbda1eb3894666183f8327a90`.

### Format evidence

The exact `Server.dat` is not an INI or an opaque proprietary stream. It contains
eleven 256-byte RSA blocks. Read-only static extraction of the official public
modulus from the matching `Conquer.exe`, strict RSA public operation with exponent
65537, PKCS#1 type-1 padding validation for every block and GZip decompression
produced one XML document:

| Evidence | Result |
| --- | --- |
| Embedded modulus SHA-256 | `76acb04b08190b129985f8dee2b466efcd686eb1662cb598bd1a8154cb9196f1` |
| RSA blocks / compressed bytes | 11 / 2,495 |
| Decompressed bytes | 38,819 |
| Decompressed SHA-256 | `5d6b00ff722a8b37aa2981affecd478aee73bdc22cdc498a25b700242b55c35a` |
| XML hierarchy | 109 rows: root + 14 groups + 94 servers |

The same independently mirrored read-only procedure also validated the official
patch-5163 `Server.dat` extracted as data (10 blocks, 34,680-byte XML, 97 rows)
and the local 6090 pair (13 blocks, 52,161-byte XML, 146 rows). This is format
evidence, not a claim that those clients are compatible.

An external MIT-licensed source reference, `OpenConquerOrg/ConquerServerPatcher`
at commit `99676a48307204c852b77be28c94da3e33469b2e`, documents the same format:
2048-bit RSA, exponent 65537, 256-byte ciphertext blocks, 245-byte payload chunks,
PKCS#1 type 1 and GZip. Its 5517 smoke-fixture Git blob IDs exactly match the
local files (`0d76f993…` for the 5,880,840-byte EXE and `091e848f…` for the
2,816-byte DAT). The third-party program/binaries were not downloaded, built or
run; only pinned source text and metadata were reviewed.

### Writable configuration outcome

All 94 non-empty rows contain the literal address `208.96.34.46`; ports are 9959
(55 rows), 9960 (36), 9963 (2) and 9964 (1). The first selectable row is
`GardenOfEden`, address `208.96.34.46`, port 9964. Therefore:

| Candidate method | Result |
| --- | --- |
| Edit plaintext/hex | `REJECTED`: corrupts the RSA stream and violates the safety boundary |
| Re-encrypt for the original client | `BLOCKED`: the official private RSA key is not available |
| Generate a new key | `REJECTED FOR THIS TASK`: requires changing the embedded public modulus in a copied EXE; binary patching is prohibited |
| `hosts` override | `NOT APPLICABLE`: the selected endpoint is a literal IPv4 address, not a hostname |
| Isolated Windows network redirection | `PROPOSED / NOT TESTED`: preserve every client byte; assign the literal `/32` address only to the VM loopback and use one built-in `portproxy` rule to the existing `127.0.0.1:9958` probe |

The proposed no-client-file-change path is intentionally narrow: use a disposable,
host-only/offline Windows 11 VM snapshot; redirect only
`208.96.34.46:9964 -> 127.0.0.1:9958`; verify that no non-loopback adapter owns
the address; create no public firewall rule; and record/delete the proxy plus
loopback address during rollback. It is reproducible and has explicit reversal
commands in `../PHASE_6_WINDOWS_GMTEST.md`, but it remains `BLOCKED / NOT TESTED`
until an isolated Windows environment proves apply, local routing and rollback.

This finding means `Server.dat` itself can now be read and structurally validated
without modification, but a custom `Server.dat` accepted by the untouched client
cannot be produced with available keys. The smallest safe next gate is a Windows
network-redirection dry run without launching the client, followed by rollback;
only a successful dry run may unblock the physical seed observation.

## Physical-client-confirmed static structures

The following facts come from the audited physical `Conquer.exe`, not merely a
nearby source tree. They still need runtime validation:

| Message | Physical static evidence | Implemented scope |
| --- | --- | --- |
| Login seed `1059` (`0x423`) | Handler around VA `0x764bb9` reads a 32-bit seed at offset 4, calls `srand`, then `rand` 16 times. Independent legacy sources agree on an 8-byte little-endian header/body. | Exact 8-byte encoder and seed-only observation probe |
| Auth response `1055` (`0x41f`) | Handler around VA `0x75491f` reads 32-bit fields at offsets 4 and 8, port at offset 12, another value at 16 and address text at 20; it uses offset 20/12 for the game connection and folds offset 4/8 with `0x4321`. | Field evidence documented only; no encoder because total length/reserved bytes conflict |
| Game connect `1052` (`0x41c`) | Builder around VA `0x7543ca` sets declared length 28, fields at offsets 4/8 and copies 16 bytes to offset 12. | Strict parser for exactly one already-decrypted 28-byte body; field semantics remain opaque |
| Walk `10005` / general data `10010` | Both numeric types occur in physical code. | Not enough to implement movement schemas |

The physical binary also contains OpenSSL 0.9.8g Diffie-Hellman and RC5-related
strings plus `TQServer`. That confirms crypto families exist, not the byte order,
key/IV directions or transition state.

The full archive also contains `play.exe`, `ini/StartGame.ini` and an empty
`GameServer.ini`. `StartGame.ini` selects `zftqat/TQAT.exe`; it is not an account
endpoint file. The physical binary contains `blacknull`, while the independent
CSV3 launcher source invokes `Conquer.exe blacknull`. That gives a bounded manual
launch candidate but does not solve the encrypted `Server.dat` endpoint format.

## Candidate login flow

The Albetros reference sends an 8-byte packet labelled type `1059`, containing a
32-bit password seed. It then accepts candidate request types `1060` or `1086`,
reads a 16-byte username at offset 4 and a 16-byte encrypted password block at
offset 132. Its password path derives an RC5 key through the Windows C runtime
`srand`/`rand`, then applies RC5 and a username-based password transform. The
outer login cipher uses generated byte tables seeded with `0x9D` and `0x62`, a
counter, XOR `0xAB` and nibble swapping.

The candidate response is labelled type `1055`. The physical-client offsets are
now statically confirmed as described above, but sources disagree on the complete
shape: inspected implementations declare/use 54, 82, 52 or 32 bytes and disagree
on reserved/body handling. Exact field meaning and total wire length therefore
remain unresolved; no response encoder has been implemented.

Impulse Base 5165 instead expects a fixed 276-byte request labelled type `1086`:
username at offset 4, password after 112 bytes of padding, and a server name after
another 112 bytes. Its response is a 32-byte structure labelled `0x41f`/1055.
It does not use the Albetros seed step in the inspected flow. This conflict is a
hard reason not to guess the 5517 login codec.

The physical binary references `1086`, account/password UI strings and
`MsgAccount.cpp`, but current disassembly has not established the request's exact
constructor, declared/wire length or credential offsets. Albetros's offset 132
remains a candidate, not a physical-client-confirmed fact.

## Candidate game handshake and framing

Albetros sends a server DH key-exchange blob immediately after game connection.
The reference contains random 8-byte client/server IV values, fixed DH parameters,
length-prefixed junk/IV/parameter/public-key fields and the ASCII trailer
`TQServer`. It derives a shared key and configures a Blowfish-style game
cryptographer after reading the client public key. The legacy implementation
uses native OpenSSL and unsafe offset parsing; neither implementation nor native
binaries will be copied or executed.

The candidate post-handshake envelope used by Albetros has a little-endian
16-bit declared size and type, with eight trailer bytes outside the declared
size. This is the same narrow candidate envelope already represented by the
offline `Protocol5165` research decoder. It is not yet connected to the TCP
server and is not labelled 5517-compatible.

## Candidate authentication-to-world flow

| Stage | Static Albetros observation | Confidence for 5517 |
| --- | --- | --- |
| Game connect | Physical builder confirms type `1052`, declared 28, 32-bit fields at offsets 4/8 and 16 opaque bytes at offset 12; semantics and encrypted wire state remain unknown | Medium static / runtime untested |
| Existing role | Entrance response, character/player-info candidate type `1006`, date/time, user registration | Low; player-info contains comments/unknown fields |
| New role | Entrance text `NEW_ROLE`, then a type `1001` create structure with several unknown fields | Very low; reference contains suspicious/incomplete create code |
| Enter map | General-data candidate type `10010`, action `74`; server responds with map and map-info data | Low; one initial send is commented out in the reference |
| Finish login | General-data action `75` triggers map insertion, equipment load and `FinishedLogin=true` | Low; order requires client trace |

The reference therefore does not provide a reliable complete character selection
or first-world sequence. A fresh adapter must implement a strict state machine
from observed 5517 traffic rather than porting the legacy handler.

## Candidate movement and jump

- Walk/run is labelled type `10005`: 32-bit direction at offset 4, entity ID at
  offset 8, movement mode at offset 12, timestamp at offset 16 and an unknown
  32-bit value at offset 20. Candidate declared length is 24 plus the eight-byte
  trailer on the wire.
- Jump is represented as general-data type `10010`, action `137`. The destination
  is read from the low/high 16-bit halves of the 32-bit field at offset 8.
- The legacy handler applies map translation and then broadcasts/updates the
  location. Its aggressive timestamp-based speed-hack kicks are unsuitable for
  reuse and conflict with the project's confirmed-evidence anti-cheat policy.
- Packet IDs/offsets do not establish 5065 Old Jump animation, cadence, arc,
  collision behavior or client feel. Those still require a measured 5065
  reference and two-client observation.

## Legacy defects that must not be copied

- Plaintext username/password logging and catch-all exception swallowing in the
  Albetros login path.
- Native C runtime/OpenSSL coupling and unsafe unbounded pointer parsing.
- Incomplete/unknown character-create and player-info fields.
- Commented or uncertain world-entry sends and hard-coded/test remnants.
- Partial-frame loss in the legacy splitter. The fresh stream decoder retains
  partial bytes instead.
- Client timestamp alone causing immediate disconnect/cheat conclusions.

## Runtime acceptance plan

The first 5517 runtime experiment must occur only in private GMTest on Windows 11
with dummy credentials and redacted evidence:

1. Record client hash, dependencies, endpoint configuration and launch outcome.
2. Capture seed/request/response lengths and bytes for valid and invalid login;
   derive crypto behavior independently and turn redacted vectors into tests.
3. Capture game DH blob/reply, IV direction, shared-key transition and at least
   two fragmented/coalesced encrypted frames.
4. Prove one-use auth-to-game handoff, rejection of invalid/replayed/expired keys,
   and clean reconnect state.
5. Capture existing-role and new-role flows through character selection, type
   `1006` candidate data, map entry and action `75` ordering.
6. With two clients, validate authoritative walk/run/jump and corrections. Measure
   Old Jump separately against a known 5065 reference.

Until those steps pass, the correct conclusion is: **5517 is the approved primary
test candidate, but login, world entry and movement compatibility are unproven.**

Phase 6 adds a loopback-only seed observation host and Windows hash/setup scripts.
It does not parse or retain client reply bytes. The physical client still cannot
be run here, and a safe method to redirect its encrypted `Server.dat` to loopback
is not yet verified. See `../PHASE_6_WINDOWS_GMTEST.md`.

## Physical 5517 account packet follow-up — 2026-11-26

Read-only inspection of the exact pinned PE32 artifact on Ambaroski (SHA-256 above, image base 0x400000) establishes an additional static **1060**, not 1086, message builder. At VA 0x7491e2 a function prepares a packet body, writing the 16-bit little-endian length 0x0114 at VA 0x74927c and type 0x0424 at VA 0x749289. Destination offsets are +4, +132 and +260; the first and last bounded copies call MSVCRT.dll strncpy (IAT VA 0x8447f4), with bounds 128 and 16. The middle helper is passed destination +132 and bound 128; its data semantics are unknown. Thus 276 is a declared static body length for type 1060 only, not a confirmed encrypted network length. No credential fields, transforms or padding behavior inferred. This partially narrows the prior unresolved account-message evidence, without validating runtime selection of 1060.

The exact 1086 immediate appears in an executable-section branch starting at VA 0x6fffcb, pushing 0x043e at VA 0x6fffcc and jumping to shared target VA 0x6fff2b. That establishes a type reference, not a 1086 builder or length. The 5165 source's 276-byte 1086 shape must not be transferred to 5517. No encoder, parser, password decoding or authentication integration was added. No client launch, credential handling, private endpoint change or native runtime capture. Next: trace this branch to establish whether a separate 1086 builder is reachable.

## 1086 reference classification and 1060 caller evidence — 2026-11-26

Physical binary static follow-up, exact SHA-256 unchanged:

- The 1086 immediate in the branch at 0x6fffcb is pushed as an argument, then jumps to shared call site 0x6fff2b (relative CALL resolves to 0x64d015). Helper 0x64d015 checks a global handle, forwards the two arguments and supplies message ID 0x0644 to import-address-table slot 0x844a8c. PE import-directory resolution identifies this slot as USER32.dll PostMessageA. Thus this particular immediate is on a Windows UI notification path, not an identified outbound 1086 packet constructor.
- A raw executable-section search for little-endian 3e04 returned 18 occurrences; numerous hits fall inside call/jump displacement bytes or other instructions. Absence of a confirmed 1086 builder in this bounded scan is not proof that the protocol cannot use 1086.
- Direct CALL instructions at 0x66d6b6 and 0x66dac5 resolve to the established 1060 builder at 0x7491e2. Each checks its result and on success passes its object to the same helper at 0x6df355 (CALL sites 0x66d6c5, 0x66dad4). This corroborates two static callers, not live login selection or network send semantics.

Prioritize the supported 1060 body shape over guessing the 1086 layout from unrelated 5165 references. Any later validator must operate on an already-decrypted body, reject incorrect length/type, and neither interpret nor retain credential payload. No runtime capture or authentication integration authorized by this finding.
