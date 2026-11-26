# Classic Evolution — client compatibility matrix

**2026-11-26 physical 5290 alternative qualification:** Existing 366668841-byte archive SHA256 A0DC14842F3F2F86648763E7B60928F423A5B74EA25D21F8E105FE321D477D96; 19233 entries listed; selected extraction PASS; version.dat=5290. Conquer.exe SHA256 0193DF6781B5C4138C8F829518393A33920F19874A33BE6F99B855E6AA297022 and play.exe SHA256 E11CC825B63888824A19267E859D2FD95FA8CBCBB544F3EB1CDCF42665396C32 both explicitly revoked signer, no timestamp. Existing Exodus5290 source reference is incomplete and rights/pairing unverified. Trust BLOCKED, launch/login NOT RUN. No full CRC/malware scan or endpoint change. See STATUS.

**2026-11-26 physical 5127 qualification:** 307953663-byte archive SHA256 CEB70FAE83E5F45D6EE87DDC9CC6951F586D676ECB32A1AF6FD47F9D657DBE2C; selected extraction PASS; version.dat=5127; Conquer.exe SHA256 EE18AEDB4A6910552D27BAB4849564504750F3DA49375245395E4CE53845949C signature Valid, timestamp present; play.exe HashMismatch. Zero matching Defender detection records (not full scan). Distribution trust BLOCKED; supported private endpoint, rights and source pairing UNVERIFIED; no execution/login. See STATUS.

**2026-11-26 downloaded reserve physical qualification:** Ambaroski now has 10 archives in conqer clients plus known separate 5165. 5987 exact archive SHA256 matches historical evidence; selected Conquer.exe SHA256 2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916 Authenticode HashMismatch. Defender reports Trojan:Win32/Patcher associated with the extracted launcher, execution not observed. BLOCKED / NOT RUN. 5017 Trojan detection and 5065/5187 PUA detections recorded; 5017 and 5095 not in observed folder. Next bounded candidate 5127 (availability only, not cleared). See STATUS.

**2026-11-26 physical 5165 update:** Existing extracted directory on Ambaroski verified version.dat=5165. Conquer.exe SHA256 DDDCACA9ADBDE15BA78AB9AC24BA411254F60A9659CC3A22B2D4BF42021DF8F8 reports explicitly revoked certificate; play.exe signature Valid; two matching historical Defender detection records, ActionSuccess=True (active threat status not established). Trust gate BLOCKED. Reserve 5987 not located in bounded local project/download searches; not executed. See STATUS.

**2026-11-26 reuse-first reserve checkpoint:** Owner approved evaluating existing compatible client/source pairs before further independent Windows renderer work. Drive metadata confirms the historical 5987-labelled archive name and 984240391-byte size; no fresh binary hash or access proof. Ambaroski offline; reserve artifact not found in targeted VM directories. No verified 5987-compatible server source, supported authorized private endpoint or binary trust proof. Physical launch/login NOT RUN / BLOCKED; 5517 and 5165 safety gates unchanged. See STATUS and NEWGENERATION_FINDINGS. Existing active server preserved.

**2026-11-26 primary 5517 independent archive comparison:** Historical archived installer from Internet Archive (459723621 bytes, metadata SHA-1 matched) extracted without executing installer. All three selected original reference files match existing local Conquer.exe/Server.dat/version.dat SHA-256 exactly. VM folder Defender scan zero matching records; both original Conquer.exe copies still report revoked signature. Identity corroborated; trust, authorized private endpoint and physical launch/login remain BLOCKED/NOT TESTED. See current STATUS for hashes and limitations.

**2026-11-26 superseding acquisition evidence:** One 318091319-byte 5165.7z was downloaded by owner and locally hashed (SHA-256 33ED8CADC18C78483D1EED0FAD38B69DD6CDD721FF1B6E510310AAD5EE76A212). Read-only archive listing 13723 entries and version.dat=5165 both exit 0; root Conquer.exe/Server.dat/play.exe present. Earlier download cap no longer blocks this local copy. Defender reports active low-severity PUA:Win32/Vigua.A associated with the downloaded archive; no execution observed by Defender. Safety gate BLOCKED; archive CRC, provenance, individual binary trust, endpoint and runtime compatibility not verified. No executable extracted/launched; no security bypass. See latest STATUS entry. The older table below is historical where it describes missing 5165 bytes.

**2026-11-25 native 5517 preflight evidence:** Exact original Windows client EXE/DAT/version hashes MATCH; compiled GMTest read-only `--preflight-5517-client` returned `BLOCKED` (exit 3). Windows Authenticode reported `UnknownError` with a revoked-signing-certificate diagnostic. Host still has an active IPv4 gateway; existing isolated Hyper-V VM is inaccessible to this user, and endpoint redirection remains unavailable under the authorized remote command policy. **Native 5517 launch/handshake/login is still NOT TESTED**; this does not invalidate the separate real Windows Browser GMTest PostgreSQL World Entry proof. Source: `docs/verification/5517-native-client-readonly-preflight-2026-11-25.json`.

Updated 2026-11-24. This is static evidence, not a successful login claim. No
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
sizes were confirmed. Except for the four locally materialized rows above, these
archives have not been hashed, decompressed or inspected.

The owner authorized a one-time read-only download attempt for exactly these two
`5165.7z` Drive objects:

| Drive ID | Reported size | Created (UTC) | Modified (UTC) | Content result |
| --- | ---: | --- | --- | --- |
| `1_nb11V5o_ZmoULQbLUc9GFBiMwkoRvKH` | 318,091,319 bytes | 2026-11-15 19:46:32.529 | 2026-11-15 19:53:44.302 | `BLOCKED`: authenticated connector rejected the raw download because it exceeds 268,435,456 bytes |
| `1gFIoe4XeojmYt_HhfxhiPnBhafmDq4O8` | 318,091,319 bytes | 2026-11-15 00:01:52.183 | 2026-11-15 19:38:33.499 | `BLOCKED`: authenticated connector rejected the raw download because it exceeds 268,435,456 bytes |

The metadata endpoint returned no MD5/SHA-1/SHA-256 or content URL for either
object. An unauthenticated direct-download fallback did not expose archive bytes.
Equal reported sizes are not proof of equal content. Therefore archive SHA-256,
duplicate identity, 7-Zip integrity, `version.dat`, `Conquer.exe`, Flash control
flow, Ninja assets, classic maps and client-side protocol evidence are all
`BLOCKED / NOT INSPECTED`. No executable, DLL, Flash component or VM was run.

The 5165 qualification decision is **BLOCKED**, not `NO GO`: no defect in either
archive has been established, but no V0/static gate has passed. Redistribution
and reuse rights also remain `UNKNOWN`; a Drive object being accessible does not
grant distribution permission.

## Requested versions not locally materialized

| Requested candidate | Availability | Consequence |
| --- | --- | --- |
| 5165 | Two exact Drive objects and equal reported sizes are confirmed; both raw downloads are blocked by the connector's 256 MiB limit, so no local archive bytes exist | Korolos/Impulse remain source evidence only; identity, integrity, contents, rights and V0 remain blocked |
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

## Controlled Albetros 1.1 + 5517 validation — 2026-11-17

This bounded check started from clean checkpoint `7c999d5`. The present executor
is Linux and has no isolated Windows 11 desktop. The later endpoint follow-up at
checkpoint `0fc9739` verified the exact RSA/GZip/XML `Server.dat` read-only and
specified a client-byte-preserving Windows network redirect, but that redirect
has not passed its Windows apply/test/rollback dry run. The physical client was
therefore not executed and no protocol stage passed at runtime.

| Runtime ladder | Current result | Evidence boundary |
| --- | --- | --- |
| Physical TCP connection | `BLOCKED / NOT RUN` | Windows loopback-alias/portproxy dry run and isolated Windows 11 environment missing |
| Protocol handshake | `NOT TESTED` | 1059 is only a static shape match; synthetic loopback is not a physical-client handshake |
| Authentication | `NOT TESTED` | No captured/decrypted request; 1055 total length/tail unresolved |
| Character selection | `NOT TESTED` | Albetros reference is incomplete and no physical trace exists |
| World entry | `NOT TESTED` | Albetros EnterMap send is commented and 1006/order are unverified |
| Movement / Jump | `NOT TESTED` | No physical world entry or decrypted movement vector |

The inspected Albetros 1.1 and 5518-labelled connection/login/character files are
byte-identical, so “5518” is not independent protocol confirmation. Albetros 1.1
remains a justified **candidate for controlled comparison** because its 1059 and
1052 shapes agree with physical static evidence and parts of 1055 align. It is
not a proven compatible base: the 1055 declared 54-byte shape leaves an
unexplained tail, the game DH/cipher transition is unobserved, character/world
flow is incomplete, and the legacy source logs plaintext credentials and uses
unsafe/native parsing.

### 5517 endpoint-format result

Strict read-only validation of the exact local EXE/DAT pair passed: eleven
RSA-2048/PKCS#1 type-1 blocks, GZip and a 38,819-byte XML hierarchy with 14 groups
and 94 servers. Every server row uses literal `208.96.34.46`, so `hosts` cannot
redirect it. Re-encryption for the untouched client is blocked by the unavailable
official private key; substituting a new key requires prohibited EXE patching.
The remaining allowed candidate is one isolated Windows loopback address plus one
built-in portproxy rule, documented as `PROPOSED / NOT TESTED`. This improves
endpoint knowledge but does not change any runtime compatibility status.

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
