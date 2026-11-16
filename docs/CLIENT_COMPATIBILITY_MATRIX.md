# Classic Evolution — client compatibility matrix

Updated 2026-11-16. This is static evidence, not a successful login claim. No
client executable, launcher, DLL or patcher was run. `version.dat`, archive
directories, selected configuration text, PE headers and hashes were inspected as
data. Google Drive `CQ GPT` was reachable. Four clients were previously
materialized locally; a later metadata listing exposed additional labelled
archives while the separate `CLIENT GPT` destination remained empty.

## Physically available clients

| Client artifact | Direct evidence | Content drift | Closest source evidence | Current assessment |
| --- | --- | --- | --- | --- |
| `4267.7z` | Full 7-Zip integrity PASS; 5,632 files; 1,393,169,460 declared bytes; `version.dat=4267`; archive SHA `009139351c7b9da800e60e6d46b97fd0c97d5229b80ab07c77988314c62da262`; `Conquer.exe` PE32 SHA `893e126f…` | No Ninja path evidence; predates required six-class model | CoFuture 4267 / older world references | Historical classic/Old Jump research only; not viable for required Ninja without major client work |
| `5517.7z` | Full integrity PASS; 26,838 files; 1,888,919,095 declared bytes; `version.dat=5517`; archive SHA `e44d7a30cfdf3ad3af79ea123599ebbcfe85786493ae24a5a3a3ac2a4014c080`; `Conquer.exe` PE32 SHA `b6ba5ab8…` | Ninja and Monk asset paths; no Pirate/Jiang path samples; later systems must be disabled server-side | Albetros 5518 plus Korolos/Impulse comparisons | **Owner-approved primary practical test candidate**; close to 5518 source lineage and least observed late-era drift among six-class-capable available clients; compatibility unproven |
| `-NewGeneration-.rar` | Bounded outer inventory: 51,543 files; 2,538,040,398 declared bytes; `version.dat` labels 5987; SHA `9e21f42cea426410e3c5cd34a06dda58440316a26310aa8e93cb9690e9ce6cee` | Modified/private distribution; Monk, Pirate and SubProfession clues; 240 nested archives not recursively audited | CSV3/Conquer9 as later-era research only | **Owner-approved reserve candidate**, not production-ready; closer than 6090 but provenance/modification risk is high |
| `6090.7z` | Full integrity PASS; 54,214 files; 2,616,630,620 declared bytes; `version.dat=6090`; archive SHA `9f87bea74da1a90727b55cfd2a92d1e18a8ff18b2f557ab4a2f4a0eb481f4954`; `Conquer.exe` PE32 SHA `2645924e…` | Ninja, Monk, Pirate and Jiang path samples; material nonclassic protocol/UI/system drift | `conquer9-Source-6020` | Later-client comparison/assets only; highest adaptation and accidental-power-system risk |

Keyword/path samples are discovery evidence, not proof that a feature works. All
three `.7z` archives passed a complete decompression/CRC test with workspace-owned
7-Zip 25.01. Selected binaries were hashed and identified by header only.

## Drive-only candidates — accessible metadata, not inspected artifacts

The connected folder currently lists `5017.7z`, `5065.7z`, `5095.7z`, `5127.7z`,
two entries named `5165.7z`, `5187.7z`, `5290.7z`, `5355.7z`, `5517.7z`,
`5615.7z`, `6090.7z` and `-NewGeneration-.rar`. Folder access and displayed byte
sizes were confirmed. Except for the four locally materialized rows above, this
task did not download, hash, decompress or inspect those archives. Duplicate-name
`5165` entries are not assumed identical. Their status is `AVAILABLE / UNKNOWN`,
not V0 identity PASS.

## Requested versions not locally materialized

| Requested candidate | Availability | Consequence |
| --- | --- | --- |
| 5165 | Drive archive label is accessible, but no local hash/inventory/static inspection exists | Korolos/Impulse remain source evidence; V0 has not passed |
| 5187 | Drive archive label is accessible, but no local hash/inventory/static inspection exists | Cannot compare until explicitly materialized and audited |
| 5518 | No exact 5518 client artifact found; Drive has 5517 | 5517 must not be relabelled 5518; exact handshake compatibility is unproven |

## Protocol and adaptation matrix

| Gate | 4267 | 5517 | 5987 | 6090 |
| --- | --- | --- | --- | --- |
| V0 identity/hash | PASS static | PASS static | PARTIAL: modified distribution | PASS static |
| V1 redistribution/license | BLOCKED | BLOCKED | BLOCKED | BLOCKED |
| Auth request/password protection | NOT TESTED | NOT TESTED | NOT TESTED | NOT TESTED |
| Redirect/handoff | NOT TESTED | NOT TESTED | NOT TESTED | NOT TESTED |
| Game crypto/framing | NOT TESTED | NOT TESTED | NOT TESTED | NOT TESTED |
| Character/world entry | NOT TESTED | NOT TESTED | NOT TESTED | NOT TESTED |
| Windows 11 launch | NOT RUN | NOT RUN | NOT RUN | NOT RUN |
| Required six classes | Static evidence insufficient; Ninja absent | Static assets support Ninja; server mapping unverified | Static assets support Ninja plus unwanted systems | Static assets support Ninja plus more unwanted systems |
| 5065 Old Jump | NOT MEASURED | NOT MEASURED | NOT MEASURED | NOT MEASURED |
| Estimated adapter effort | Very high and class-blocked | Medium/high | High | Very high |

## 5517 static protocol observations

The Albetros 1.1 and 5518 trees are byte-identical for the inspected login
server, seed/response structures, login cipher, DH handshake, connect, walk,
general-data and action-enum files; `Player.cs` differs. Candidate observations
include login seed type 1059, auth request types 1060/1086, response type 1055,
a DH/IV game exchange, connect type 1052, player-info type 1006, walk type 10005,
and general-data type 10010 with enter-map action 74 and jump action 137.

Impulse Base 5165 independently shows a materially different fixed 276-byte auth
request and response layout. Albetros also contains incomplete/unknown character
fields, commented world-entry sends, native/unsafe crypto handling and plaintext
credential logging. These are reference clues and defects—not a codec to copy.
See `audit/CLIENT_5517_PROTOCOL_RESEARCH.md` for offsets, confidence and the
runtime capture plan.

Physical `Conquer.exe` disassembly now independently confirms: the `1059` handler
reads a 32-bit seed at offset 4 and derives 16 `rand` bytes; the `1055` handler
reads fields at offsets 4/8/12/16/20 and connects to address/port at 20/12; and
the decrypted `1052` builder declares 28 bytes with fields at 4/8 and 16 bytes at
12. It does **not** resolve the login request layout, the full `1055` wire length
or the game DH/cipher transition. Legacy response implementations conflict at
32/52/54/82 bytes, so no auth response was guessed.

The fresh `Protocol5517` module now contains only the exact seed encoder, a strict
parser for the confirmed decrypted 28-byte connect body and a loopback-only
seed/reply-count observation handler. Thirteen synthetic/loopback tests pass on
Linux. This is implementation evidence, not a real-client result: the Windows
client has not run and the encrypted `Server.dat` loopback rewrite remains
unverified.

## Evaluation order — CONFIRMED; final client UNDER REVIEW

Use 5517 as the first GMTest client/adapter experiment and 5987 NewGeneration as
the reserve path. This client evaluation order is confirmed; the final server
foundation is now `UNDER REVIEW`. Albetros 1.1 is the primary legacy source
candidate, with its 5518-labelled fork as the delta reference for the 5517
experiment; neither proves wire compatibility. Keep 6090 for later contrast,
4267/5065 for historical Old Jump research and Korolos/Impulse as independent
Classic 5165 comparisons.

Final selection still requires V0–V6 captures, bad-login/replay/reconnect cases,
Windows 11 launch, world entry and movement evidence. No public Main deployment
is permitted during the bake-off.
