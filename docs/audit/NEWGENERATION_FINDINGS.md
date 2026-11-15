# NewGeneration: public Drive client archive classification

**Current-policy note (2026-11-15):** this audit correctly rejects the archive as
proof of a 5165 client, but the current project no longer requires a strict 5165
client. Classic 5165 gameplay is fixed; 5165/5518 and other evidence-backed clients
may be evaluated without importing nonclassic gameplay.

Audit date: 2026-11-15. This is a separate public-Drive input, supplementary to
the uploaded-archive audit. It does not change the original twelve-attachment /
ten-unique-archive counts in `NESTED_FINDINGS.md`.

## Result

**This is a modified Conquer client distribution labelled 5987, not a server
source archive or an established 5165 client.** Its exact executable protocol,
completeness and Windows 11 behavior remain untested. It should not be selected
as any production baseline on present evidence.

Evidence is metadata and bounded text inspection only. No supplied EXE/DLL,
launcher, patcher or game client was executed, loaded, installed or built.

## Acquisition

- User-shared Google Drive file: `-NewGeneration-.rar`, file ID
  `15qPIfpfl48njGM_tc6d7l1XUChsNnsQf`.
- Downloaded size: **984,240,391 bytes**, matching the Drive metadata and public
  download response's Content-Length.
- Whole-archive SHA-256:
  `9e21f42cea426410e3c5cd34a06dda58440316a26310aa8e93cb9690e9ce6cee`.
- The connected Drive download returned its 256 MiB / HTTP 413 transfer limit.
  The fallback followed the legitimate, unauthenticated Google public download
  confirmation form to `drive.usercontent.google.com/download`.
  It returned HTTP 200, `application/octet-stream`. No credentials, cookies,
  access-control bypass, or connection to the client's configured server was used.
- Google's initial large-file scan warning was a size-related inability to scan;
  it is not a malware detection result or evidence that the archive is safe.
- Download log: `newgeneration-download.json`; reproducible form-download code:
  `download_newgeneration.py`. Initial disk space was 6.6 GiB free.

## Bounded inspection coverage

The complete outer archive directory was listed: **54,180 entries**, consisting
of **51,543 files** and **2,637 directories**, with **2,538,040,398 declared
uncompressed bytes**. There were no metadata parse errors or bounds reached.

The listing enforced a 100,000-entry bound. Selected reference text was limited
to 8 MiB per file and 100 MiB total, excluding `bin`, `obj`, `packages`, `.svn`
and `.git`. It extracted and SHA-256-hashed **180 text files / 11,489,472 bytes**.
Links, special files, absolute paths, traversal components and drive-qualified
paths were never extracted. The remaining payloads were skipped through the
archive reader rather than materialized on disk.

`NewGeneration-metadata.csv` lists every outer entry's path, declared size,
type, selection/skip reason and **text-only** file hash where applicable.
Blank per-file hash fields mean the payload was not hashed; the whole-archive
hash above does not imply a semantic or malware audit of its binaries.
`NewGeneration-summary.json` records counts and limits.

The outer inventory contains **zero `.cs`, `.csproj`, `.sln` or `.md` files**.
No `AGENTS.md`, `PROJECT_SPEC.md`, `SOURCE_AUDIT.md`, `CODEX_FIRST_TASK.md`, or
`docs/` path was found in the complete outer listing. A server architecture or
quest implementation cannot be derived from nonexistent server source here.

## Patch and distribution clues

All paths below are relative to the archive:

| Evidence | Observation | Interpretation / limit |
| --- | --- | --- |
| `-NewGeneration-/version.dat:1` | `5987` followed by the distribution name. | Direct configuration label; not an independently verified binary or wire-protocol version. It does not support a 5165 claim. |
| `-NewGeneration-/ini/SkinVersion.dat` | `Version=2001` in a Conquer skin section. | Skin metadata; do not misread this as the game patch. |
| `-NewGeneration-/readme.txt:1` and `:17` | Names a private Conquer server and carries a 2015 distribution copyright line. | Historical client-packaging clue, not server code or a validation result. |
| `-NewGeneration-/ini/Common.ini:17-37` | Warrior Monk and Pirate face/appearance configuration. | Supports a later/mixed-client asset lineage; does not establish precise executable behavior. |
| `-NewGeneration-/ini/SubProfessionInfo.ini` | Subprofession configuration is present. | Additional later-feature asset clue. |
| `-NewGeneration-/Conquer.exe` | 6,785,760-byte executable in the outer listing. | Metadata only; no PE loading, execution or runtime patch verification. |
| Client root and asset subtrees | EXEs, DLLs, `.c3` models, `.dds` textures, sound, maps, GUI and animation metadata. | Client distribution shape rather than a C# server source tree. |

Small, specifically named version configuration files were additionally read
as bounded byte data (maximum 1 KiB each), never as code. Their original-file
hashes and text are in `NewGeneration-version-metadata.json`. This supplementary
read is separate from the generic extension-filtered text inventory. The
AutoPatch configuration contains a historical endpoint; it was not contacted.

The original README has obsolete DirectX and hardware instructions. They are
attached-document content, **not instructions adopted for this task**, and no
client installation was attempted.

## Payloads not semantically audited

The outer listing contains seven EXEs, 36 DLLs, one OCX, 12,657 `.c3` files,
34,682 `.dds` files, map/sound resources, and other client assets. None was
loaded or executed. No binary disassembly, antivirus scan, signature
validation or dependency compatibility test was performed.

It also lists **239 nested `.7z` files and one nested `.rar` file** (the latter
under a client skin folder). Their outer paths/sizes are recorded in the
metadata CSV, but these 240 payloads were not recursively inspected or hashed.
They were intentionally left outside this limited client classification pass;
no claim is made about documents or code potentially hidden within them.
The earlier `NESTED_FINDINGS.md` completeness statement applies to its original
ten uploaded archives, not this additional 984 MB client.

## Relevance to Classic Evolution

- Keep every network adapter versioned and evidence-based. This distribution's
  5987 label does not justify selecting it or importing later gameplay systems.
- Do not call the archive a working or complete client until an exact-build
  manifest, executable provenance, dependency checks and isolated Windows 11
  launch/login/map tests pass. The modified launcher/hook files add provenance
  questions; their filenames alone establish neither maliciousness nor safety.
- It may later supply candidate cosmetic assets for review, but garment IDs,
  mesh/texture compatibility, asset-use rights and a mapping into an exact 5165
  client would require separate verification. No assets were imported now.
- New quests belong in fresh server domain/content modules with explicit
  protocol-neutral behavior. This client archive supplies no server quest code.
- 5065-style Old Jump remains a desired behavior to measure separately; this
  client is not evidence of a verified 5065 animation or timing baseline.
