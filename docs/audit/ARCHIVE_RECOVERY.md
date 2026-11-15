# Archive recovery and new nested source inspection

Date: 2026-11-15. Scope: the ten newly supplied source archives. This report
supplements, and does not overwrite, the earlier outer/nested inventories.
All operations read archive bytes and bounded text only. No archive-supplied
EXE, DLL, script, SQL, installer or legacy project build was executed. No archive
was redownloaded. Unknown payload checks were not disabled to obtain source.

## ExodusBinaries.zip: source recovered, binary CRC defect retained

The filename ends in `.zip`, but its signature is RAR4 (`52 61 72 21 1a 07 00`).
Original SHA-256:
`19eb6e56ec5516cd2d647b9e28224a6231714fcc266e6cbbda268df626ee69ac`.

The first complete-content inventory stopped after the solution because reading
`ExodusBinaries/ExodusBinaries.suo` raises **File CRC error**. This is an IDE
state binary, not evidence that every source file is damaged. An independent
Python ZIP-format probe also correctly rejects the mislabeled file as non-ZIP.

Recovery used the RAR reader's metadata-only skip for unneeded binary entries.
That allows the complete directory to be read: **114 entries / 75 files**.
The **60 selected source/project text files**, totalling **143,237 bytes**,
were read normally with CRC validation, individually SHA-256-hashed, and written
into a separate reference root:

`/workspace/work/reference/ExodusRecovered/`

There were **zero selected-source read errors**. The corrupt `.suo` was separately
re-read and the CRC failure reproduced. No damaged source text was accepted and
no CRC validation was bypassed. The **15 other file payloads** were skipped;
their metadata is complete, but their contents/hashes/integrity are unverified.
The recovery does not make the old executable safe or establish client/version
compatibility.

Evidence:

- `ExodusRecovered-summary.json`: original hash, complete metadata count, selected
  source count, reproduced CRC defect and limits.
- `ExodusRecovered-inventory.csv`: every file path/size; selected text hashes;
  explicit status `metadata_only_unverified_payload` for skipped contents.
- `/workspace/work/tools/recover_exodus.py`: bounded reproduction script.

The parent outer summary's incomplete full-payload pass should remain truthful.
This recovery is a separate, more useful source-reading result, rather than a
claim that all archived payloads were hashed successfully.

## CoEmu v2.rar: header-encrypted, not inspected internally

The local RAR4 main header is type `0x73`, size13, flags **0x0084**. The encrypted
header bit `0x0080` is set, and the main-header CRC matches. The available reader reports `RAR encryption support
unavailable` before exposing file names. Consequently **no internal source,
version, license, completeness or architecture assessment is possible** from
this pass. The filename alone does not prove its patch or implementation quality.

This requires the archive password and a compatible reader. No password guessing,
cracking, bypass, redownload, executable loading or repeat upload request was
performed. Until access is legitimately available, keep this source explicitly
**blocked/unread**, not scored as complete or incomplete code.

Header evidence is recorded in
`nested-v2/nested-summary-v2.json::coemu_encrypted_header`.

## Nested archives in the new ten-source batch

Nine outer directories could be inspected completely; CoEmu's encrypted
directory remains inaccessible. Nested inspection found **six direct nested
occurrences plus one second-level occurrence**, or **seven occurrences / four
unique nested payloads**. Identical database backups are counted as repeated
occurrences rather than independent implementations.

| Unique nested payload | Inner files | Selected source text | Provenance |
| --- | ---: | ---: | --- |
| `7dfe24b628e091ce…` |19|19|`ConquerServer_v2.zip::ConquerServer_v2/Database/Database.rar`; repeated in CoServerV3 outer and inner backups|
| `fcb37565ea3d8424…` |1|1|`ConquerServer_v2.zip::ConquerServer_v2/Packet Structures/Old Request Attack 0x3FE.rar`; repeated in CoServerV3|
| `67be8df4a9c2d7ed…` |271|220|`CoServer_V3.rar::ConquerServer_v2/ConquerServer_v2.rar`|
| `1144310fcdc18530…` |563|0|`ConquerServer_Basic.7z::bin/Debug/Database/cq_npc.rar`; INI data only|

The four distinct nested directories contain **854 files**. **240 selected
source/project/readme text files** were read with validation and hashed. Source
copies are under `work/reference/nested-v2/<hash-prefix>/`. Nonselected binary,
account/database INI and other data payloads were skipped rather than interpreted.
Their metadata is present and hashes are deliberately blank. In particular,
563 NPC INI bodies were not imported, executed or needed to assess source lineage.

All four reachable nested directories completed within bounds. None contained
the specifically requested `AGENTS.md`, `PROJECT_SPEC.md`, `SOURCE_AUDIT.md` or
`CODEX_FIRST_TASK.md` filenames. This says nothing about CoEmu's hidden contents
or the uninspected nested asset archives in the separate NewGeneration client.

Limits: depth2, 128 MiB single read, 256 MiB aggregate actual read,
100,000 entries and1 GiB declared uncompressed bytes per nested archive.
Actual nested bytes read: **2,509,186**. Traversal, absolute/drive-qualified paths,
links and special files were not extracted. No limit was reached. The earlier
`nested/` inventory is preserved separately; these counts must not replace or be
mistaken for that earlier scope.

Evidence: `nested-v2/nested-summary-v2.json` and four hash-named inventory CSVs.
Reproduction: `/workspace/work/tools/audit_new_nested_v2.py`.

## Consequence for source comparison

Exodus source can now be reviewed with precise original paths and valid text
hashes despite the unrelated SUO defect. CoEmu remains unscored pending legitimate
access. Nested database/attack/server backups are distinct provenance-bearing
references; they are not silently promoted to current code. Missing named license
evidence does not grant permission to copy any of these implementations. No result
here passes a Windows11, live-client, gameplay or anti-cheat integration gate.
