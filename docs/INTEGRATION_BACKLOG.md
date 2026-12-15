# Original 5517 integration backlog

Scope A-L; original gameplay parity requires code comparison and passing smoke. Detailed inventory: docs/inventory/COVERAGE.csv (grep only; never read whole).
Coverage: 118 packet enum entries, 104 packet source files, 60 cq tables, 357 active NPC scripts; provisional semantic ownership, not gameplay PASS.

| Package | Pass | Status | Evidence |
|---|---|---|---|
| 1 Login / World / Launcher | A | OPEN | 1060/Login+launcher build PASS; diagnostic smoke exit 0; native connect and creation/deletion/version incomplete. |
| 2 Character / movement | C,I | OPEN | COVERAGE.csv; no parity smoke yet. |
| 3 Items / inventory / equipment | D | OPEN | COVERAGE.csv; no parity smoke yet. |
| 4 Skills / buffs | F,I | OPEN | COVERAGE.csv; no parity smoke yet. |
| 5 Combat / PK / death | F,G | OPEN | COVERAGE.csv; no parity smoke yet. |
| 6 Monsters / spawn / drops | E | OPEN | COVERAGE.csv; no parity smoke yet. |
| 7 NPC / quests / services | E,I | OPEN | COVERAGE.csv; no parity smoke yet. |
| 8 Maps / lifecycle | B | OPEN | COVERAGE.csv; no parity smoke yet. |
| 9 Economy / trade / market | D | OPEN | COVERAGE.csv; no parity smoke yet. |
| 10 Social / chat / team | H | OPEN | COVERAGE.csv; no parity smoke yet. |
| 11 Family / Guild | H | OPEN | COVERAGE.csv; no parity smoke yet. |
| 12 Marriage / Tutor | H | OPEN | COVERAGE.csv; no parity smoke yet. |
| 13 Professions / rankings / extras | I,J | OPEN | COVERAGE.csv; no parity smoke yet. |
| 14 Events / tournaments | J | OPEN | COVERAGE.csv; no parity smoke yet. |
| 15 Admin / Ops / persistence | K | OPEN | COVERAGE.csv; no parity smoke yet. |
| 16 Client presentation (conditional) | L | OPEN | Native startup PASS, connect/world not qualified; see DECISION.md. |
| 17 Release packaging | K,L | OPEN | COVERAGE.csv; no parity smoke yet. |
| 18 Custom features (parked) | N-A | N-A (approval pending) | COVERAGE.csv; no parity smoke yet. |

## BLOCKED
- Package 1: deletion disabled pending transactional contract; version layout differs across references.
- Native decision: original 5517 startup PASS in isolated guest; connection-error UI, no established native socket or observed auth milestones. Exact transport cause and synthetic input UNVERIFIED.

- Package 1: diagnostic smoke exit 0 includes authenticated world, movement, monster damage, NPC, chat/market transition, equipment ownership and persisted state/rejoin. It is not a complete package or a single-session consumable-use qualification.

## POLISH
None.

## Package 1 source evidence
- zf5517 login handler requires 1060 length 276; Albetros accepts 1060/1086 at >=148. OpenConquer StandardAccountRequest1060 uses 276. Strict 1060 length correction implemented in isolated Parity5517 source; Login and matching launcher compile PASS (zero errors/warnings); source diff checkpoints/parity5517/Package01.patch.
- 1001 zf5517 and Albetros registration paths exist; creation rules/transaction and client compatibility still OPEN.
- Albetros 1052 one-time handoff/admission exists; zf5517 and current OpenConquer version field positions differ (12 vs 24). Do not enforce an unverified layout. Native version enforcement BLOCKED pending actual contract.
- Albetros CharacterDeletionQualified returns false. Deletion remains BLOCKED until full original DB dependency and transactional lifecycle are verified; do not enable blindly.
