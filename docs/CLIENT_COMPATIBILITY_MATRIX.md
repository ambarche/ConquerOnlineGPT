# Classic Evolution — client compatibility matrix

Updated 2026-11-16. This is static evidence, not a successful login claim. No
client executable, launcher, DLL or patcher was run. `version.dat`, archive
directories, selected configuration text, PE headers and hashes were inspected as
data. Google Drive `CQ GPT` was reachable; its old client folder contained four
archives, while the newly separated `CLIENT GPT` folder was empty at audit time.

## Physically available clients

| Client artifact | Direct evidence | Content drift | Closest source evidence | Current assessment |
| --- | --- | --- | --- | --- |
| `4267.7z` | Full 7-Zip integrity PASS; 5,632 files; 1,393,169,460 declared bytes; `version.dat=4267`; archive SHA `009139351c7b9da800e60e6d46b97fd0c97d5229b80ab07c77988314c62da262`; `Conquer.exe` PE32 SHA `893e126f…` | No Ninja path evidence; predates required six-class model | CoFuture 4267 / older world references | Historical classic/Old Jump research only; not viable for required Ninja without major client work |
| `5517.7z` | Full integrity PASS; 26,838 files; 1,888,919,095 declared bytes; `version.dat=5517`; archive SHA `e44d7a30cfdf3ad3af79ea123599ebbcfe85786493ae24a5a3a3ac2a4014c080`; `Conquer.exe` PE32 SHA `b6ba5ab8…` | Ninja and Monk asset paths; no Pirate/Jiang path samples; later systems must be disabled server-side | Albetros 5518 plus Korolos/Impulse comparisons | **Recommended primary bake-off candidate**; close to 5518 source lineage and least observed late-era drift among six-class-capable available clients |
| `-NewGeneration-.rar` | Bounded outer inventory: 51,543 files; 2,538,040,398 declared bytes; `version.dat` labels 5987; SHA `9e21f42cea426410e3c5cd34a06dda58440316a26310aa8e93cb9690e9ce6cee` | Modified/private distribution; Monk, Pirate and SubProfession clues; 240 nested archives not recursively audited | CSV3/Conquer9 as later-era research only | **Recommended reserve research candidate**, not production-ready; closer than 6090 but provenance/modification risk is high |
| `6090.7z` | Full integrity PASS; 54,214 files; 2,616,630,620 declared bytes; `version.dat=6090`; archive SHA `9f87bea74da1a90727b55cfd2a92d1e18a8ff18b2f557ab4a2f4a0eb481f4954`; `Conquer.exe` PE32 SHA `2645924e…` | Ninja, Monk, Pirate and Jiang path samples; material nonclassic protocol/UI/system drift | `conquer9-Source-6020` | Later-client comparison/assets only; highest adaptation and accidental-power-system risk |

Keyword/path samples are discovery evidence, not proof that a feature works. All
three `.7z` archives passed a complete decompression/CRC test with workspace-owned
7-Zip 25.01. Selected binaries were hashed and identified by header only.

## Requested versions not physically available

| Requested candidate | Availability | Consequence |
| --- | --- | --- |
| 5165 | No complete 5165 client in Drive/workspace | Korolos/Impulse/Impulse Base remain source evidence only; no V0–V6 client gate can pass |
| 5187 | No client artifact found | Cannot inventory, hash or compare it |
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

## Recommendation — UNDER REVIEW

Use 5517 as the first GMTest client/adapter experiment and 5987 NewGeneration as
a reserve research path only if its modified-client provenance can be accepted and
its exact wire behavior is measured. Keep 6090 for later assets/protocol contrast;
keep 4267 for historic behavior. Continue the fresh modular server core. Albetros
5518 is a structural/system reference for the 5517 experiment; it is not proof of
wire compatibility. Korolos/Impulse remain independent packet/gameplay evidence.

The owner must approve the evaluation order. Final selection still requires V0–V6
captures, bad-login/replay/reconnect cases, Windows 11 launch, world entry and
movement evidence. No public Main deployment is permitted during the bake-off.
