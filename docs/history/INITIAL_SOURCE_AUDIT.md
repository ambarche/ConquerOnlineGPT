> Historical snapshot. Superseded by current PROJECT_SPEC.md and STATUS.md.

# Source audit — generated 2026-11-15

This is a new audit of the accessible inputs, not the unavailable original PROJECT_SPEC/SOURCE_AUDIT/CODEX_FIRST_TASK documents. Direct user requirements control: strict5165, 5065-style Old Jump, Windows11, Korolos3 as candidate and Albetros1.1 as architecture reference. Historical README commands and author claims were not treated as instructions or successful tests.

## Attached inputs: 12 attachments / 10 unique archives

| Archive | Compressed bytes | Role |
| --- | ---: | --- |
| 5518 source - Albetros.rar | 16,773,567 | Related architecture/layout comparison; patch unverified. |
| Albetros1.1.rar | 20,743,076 | Architecture reference only. |
| CoFuture_Release.rar | 1,558,449 | README requires4348; historical comparison only. |
| Conquer Launcher.rar | 1,287,794 | Binary-only Play.exe; static headers only; unverified. |
| Conquer Online Source (impulse).rar | 4,169,052 | Related layout/movement comparison; patch unverified. |
| GameMap.rar | 1,376 | 176-entry map index; no geometry/completeness validation. |
| OldCODB.rar | 9,923,557 | Legacy data/assets; no import. |
| conquer9-Source-6020.rar | 21,824,738 | Filename6020 vs source banner6012; newer-layout comparison only. |
| korolos3.rar | 8,710,226 | Primary 5165 protocol candidate; patch unverified. |
| rikardo updated.rar | 3,072,084 | Modified Korolos relative; keep provenance separate. |

Complete compressed-file SHA-256 values, per-entry inventories and extraction scope are under `audit/`. Duplicate launcher and Impulse uploads have identical full archive hashes. Exact duplicates do not add independent compatibility evidence.

## Findings that change implementation decisions

- No inspected archive supplied the requested AGENTS.md or original docs. The oversized original ZIP remains unread; phase1 is explicitly provisional.
- No inspected source proves5165 client compatibility. Korolos resembles the needed family, but its auth/crypto/packet assumptions need real vectors.
- The game candidate envelope uses header-declared length plus eight bytes. Inbound trailer contents are unknown. Auth redirect has a separate32-byte format. Fresh tooling deliberately keeps these separate.
- Korolos splits complete coalesced gameplay packets but loses fragmented tails; fresh code retains fragments and rejects malformed lengths.
- Shared IDs10005/10010 do not imply shared layouts. Albetros and Conquer9 action lengths/offsets differ. Their protocol serializers are not imported.
- Standalone Rikardo is a modified relative, not an exact copy. Its jump handler changes diagnostic text, not a proven5065 movement specification.
- GameMap index contains176 entries and differs from other bundled indexes. A basename cross-check finds nine references absent from each153-DMap inventory; geometry and full path resolution remain unverified.
- Nested backups contain distinct binary-versus-INI account formats. No account records, credentials, old assemblies, SQL or assets are copied into the clean solution.
- Legacy x86/native OpenSSL/Windows Forms/configuration coupling is documented; the fresh solution uses managed code and no archive dependencies.

## Drive follow-up: -NewGeneration-.rar

User supplied Drive file15qPIfpfl48njGM_tc6d7l1XUChsNnsQf. Metadata reports984,240,391bytes. The connected Drive fetch failed with413 because its limit is268,435,456bytes. The later public download form became accessible; a bounded public read-only fallback succeeded and is documented in audit/NEWGENERATION_FINDINGS.md. Whole-archive SHA-256 is 9e21f42cea426410e3c5cd34a06dda58440316a26310aa8e93cb9690e9ce6cee. The complete outer listing contains51,543files; version.dat labels it5987. It is a modified client distribution, not server source or a verified5165 client. Only selected text was read;240nested asset archives and binary behavior remain unexamined. Do not treat initial metadata or download availability as compatibility evidence.

## Detailed evidence

- [Korolos3](../audit/KOROLOS3_FINDINGS.md)
- [Albetros and CoFuture](../audit/OTHER_SOURCES_FINDINGS.md)
- [Impulse, Rikardo, OldCODB, GameMap and launcher](../audit/ADDITIONAL_SOURCES_FINDINGS.md)
- [Conquer9 filename6020 / banner6012](../audit/CONQUER9_6020_FINDINGS.md)
- [Nested archives](../audit/NESTED_FINDINGS.md)
- [NewGeneration client labelled5987](../audit/NEWGENERATION_FINDINGS.md)

The attached-source nested audit covers17 occurrences /10 unique nested containers /2,633 inner files, with no unreadable containers or deeper archives found within the declared bounds. NewGeneration is a separate later input with its own scope/limits. Static source review is selective, not an exhaustive security or correctness audit. Binary/map contents were not executed; binary behavior and client compatibility remain unverified.

## Developer results

See [phase1](../PHASE_1.md), [verification](../verification/RESULTS.md), [compatibility plan](../VALIDATION_5165.md) and [future content](../CONTENT_ROADMAP.md). No client login/map/OldJump gate has passed.

## Public client/patch follow-up

[Client download research](../audit/CLIENT_DOWNLOAD_RESEARCH.md) distinguishes preserved official5156 from exact5165. [Eight small patch candidates](../audit/PATCH_5165_STATIC_FINDINGS.md) were downloaded and statically header-inspected; none contains Conquer.exe,5164 is absent from the archived listing, solid payloads were not decompressed, and the resulting version/prerequisite chain remains unverified. No client/patch was run.
