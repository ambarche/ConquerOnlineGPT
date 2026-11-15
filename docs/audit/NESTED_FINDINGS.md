# Nested archive findings

Audit date: 2026-11-15. Static inspection only; no uploaded program, assembly,
NPC script, SQL dump or build file was executed.

## Coverage and reproducibility

The current `archive-summary.json` has 12 attachments representing ten unique
archive hashes. Duplicate Impulse and Launcher attachments were deduplicated
by SHA-256. All ten unique outer archives were scanned for embedded RAR, ZIP
and 7z files. There were 17 occurrences representing **ten unique nested
archives**, containing **2,633 files** after hash-based deduplication. All
nested archives were readable. No further nested archive was encountered.

The reader enforced a maximum nesting depth of two, 128 MiB per extracted file,
1 GiB cumulative read budget and 100,000 entries per nested archive. It read
55,171,155 bytes in total, including duplicate compressed payload bytes.
It rejected absolute paths, traversal components, drive-qualified paths, links
and special files. No bound was exceeded.

Evidence: `nested/nested-summary.json`, and the ten
`nested/<archive-hash-prefix>-inventory.csv` files. Every nested entry records
its original relative path, size and SHA-256. The summary maps identical nested
payloads to each outer archive occurrence. `audit_nested.py` is the inspection
script, using libarchive-c 5.3 and system libarchive.

**Missing documentation remains missing:** no `AGENTS.md`, `PROJECT_SPEC.md`,
`SOURCE_AUDIT.md`, `CODEX_FIRST_TASK.md`, or `docs/` path was found within these
nested archives. Searches for those document names/references in extracted
nested source and text also found none.

## Unique payloads

Hash prefixes below identify the full hashes in `nested-summary.json`.

| Nested archive | SHA-256 prefix | Files | Observed contents and significance |
| --- | --- | ---: | --- |
| `rikardo updated/bin/Debug/debug.10.27.rar` | `ce25d12a5b2f8bd7` | 1 | A 27,538-byte debug text log. Historical log evidence, not a current build/test result. Present identically in Rikardo and Korolos3. |
| `rikardo updated/Database.rar` | `2a557c31b06ec16e` | 1 | A 77,324-byte `Database.cs`, a distinct source backup using binary account files. Present identically in Rikardo and Korolos3. |
| `rikardo updated/Database.zip` | `95f383e0ac272c98` | 1 | A different, 78,824-byte `Database.cs`, using INI account files. Not interchangeable with the RAR backup or active outer source. Present identically in Rikardo and Korolos3. |
| `rikardo updated/PacketHandling/NPCDialog.rar` | `d640ef134d2e3b20` | 1 | A 361,483-byte `NPCDialog.cs`; different from both active outer Rikardo and Korolos3 versions. Present identically in both. |
| `OldCODB/OldCODB.rar` | `7204b82ca72c401d` | 24 | Configuration, SQL and gameplay tables; seven `.dat` files and one MySQL DLL. Same nested payload in Korolos3 and the separate OldCODB upload. No server C# source, project or spec. |
| `Epic WebServer/Epic WebServer/bin/Debug/Epic WebServer.rar` | `71449c3a783f956b` | 1 | A 10,240-byte EXE only. Hashed as data; not executed, loaded, decompiled or otherwise semantically audited. No source to establish behavior from this nested payload. |
| `Albetros.Game/bin/Debug/Map/oldMap.7z` | `4cad1e4cbdb826fb` | 1,896 | Map assets and SVN metadata/base copies, 45,206,651 uncompressed bytes. No C# server code or requested project docs. Present in Albetros1.1. |
| `Albetros.Game/bin/Debug/NPCs/npcbackup.rar` | `c7e889876069886e` | 342 | 340 `.npc` scripts and two `.bkup` files. Same payload in Albetros1.1 and Albetros5518. |
| `Albetros.Game/bin/Debug/NPCs/NPCs.rar` | `08b927823a4ae48f` | 365 | 361 `.npc` scripts, two text files and two `.bkup` files. Same payload in Albetros1.1 and Albetros5518. |
| `conquer9/Conquer9/bin/Debug/database/Items.rar` | `e3bacbffd62f7f0a` | 1 | A 4,946,116-byte `Items.txt` table (19,307 lines, `@@`-separated fields), present in `conquer9-Source-6020.rar`. No server code, requested project docs or additional nested archive. |

CoFuture, Impulse, GameMap and Launcher outer archives had no nested archive
entries. This does not change their main-archive audit findings.

The added Conquer9 archive was scanned in the final rerun. Its sole nested
`Items.rar` was readable; the text table contains no requested document-name
references. Its item data does not establish 5165 compatibility and was not
imported into the fresh solution.

## Source variant evidence

`Database.rar :: Database.cs:699-738` reads an account with `BinaryReader`;
its `CreateAccount` at `:740-749` writes the password/status to a binary file.
`Database.zip :: Database.cs:671-700` instead reads `User/account`,
`User/password`, `User/status`, and `User/character` INI fields;
its account writer is at `:702-716`. These are materially different storage
formats, despite the same outer folder name.

The three nested C# files have these SHA-256 hashes:

- RAR `Database.cs`:
  `c318f22cf708b8a4395701e75d5de0ace90c3acfb76f81f4c37a41dcc491fad6`
- ZIP `Database.cs`:
  `f8372a39dfee5eefeea3d53fd3682fc6bce5052e0232cea45c89972043faf9c4`
- RAR `NPCDialog.cs`:
  `2f4c093dee3d653fb79dd9191db07881ef0223886dbe0123b8018fa4f8d824a9`

Each differs from the corresponding active file in **both** the outer Korolos3
and outer Rikardo source. Do not merge these backups automatically, and do not
claim one is the intended latest source merely from its archive extension.
No exact 5165 version declaration or independent 5065 jump baseline was found
in these nested C# variants.

The nested OldCODB archive is also not an exact copy of either complete outer
data tree: 14 of its 24 files match an outer Korolos3 filename suffix and hash,
and 21 match the separate outer OldCODB upload. This check establishes mixed
data revisions, not which gameplay table is correct for patch 5165.

The Albetros `.npc` files are Python-like executable script text, rather than
passive records; for example `npcbackup.rar :: 10005.npc:1-8` defines
`npc(Client, Option)` and calls text/link/face helpers. They were inspected
as text only. Two archived script sets have different file counts and content;
neither supplies the missing Classic Evolution project specifications or a
verified 5165 protocol implementation.

## Limits and untouched semantics

All ten nested archive containers were read and their files hashed; there
were no unreadable containers and no depth-limit omissions. This is not a
claim of a complete security or correctness audit of every embedded file.

- EXE/DLL files were only hashed; no assembly loading, execution, disassembly,
  antivirus scan or runtime compatibility test occurred.
- Map files, `.dat` files, `.svn-base` metadata and `.bkup` files were hashed
  and listed; their formats or historical semantics were not decoded.
- NPC and C# source were searched and selectively read; scripts were not
  executed and every gameplay branch was not verified.
- Historical debug logs and SQL records do not prove this client's current
  behavior. Credentials and account records are not reproduced in this report.

The fresh solution should continue from documented candidate protocol facts,
not by importing these backups, native assemblies or script execution paths.
