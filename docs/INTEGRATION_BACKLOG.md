# Classic Evolution integration backlog (Albetros / Native5987)
Albetros handlers are the base; compare original behavior; record source provenance in docs/inventory/COVERAGE.csv (grep only). Prior 5517/G evidence is parked, not a current PASS.
| Package | Scope | Status | Albetros evidence / next |
|---|---|---|---|
| 1 | Login / World | UNVERIFIED | Character schema migration and backup PASS (CP03-CharacterSchemaAcceptance.json); v4 local DPAPI account/isolated Login and Launcher build PASS, 14 offline checks PASS; audit unchanged; cp03test live provisioning PASS (CP03-V4AccountAcceptance.json); v4 Start/Stop PASS (CP03-V4RuntimeAcceptance.json); native endpoint and authentication UNVERIFIED. |
| 2 | Character / movement | UNVERIFIED | T09 keyboard/walk dispatch traced, T10 cumulative x86 Game offline PositionMatches fixture PASS:5; SQL position save/reload UNVERIFIED, further persistence testing pending. |
| 3 | Items / inventory / equipment | UNVERIFIED | T29 archived inventory fixture PASS:30 and current duplicate-UID/40-row branch match; T43A source-exact typed DTO fixture PASS 42/42 and transaction source guards PASS 12/12; T43B isolated fake transaction fixture PASS 10/10; T43C additional fake owner/row conflict paths PASS 8/8; live SQL and whole P3 UNVERIFIED. |
| 4 | Skills / buffs | UNVERIFIED | T57 source-bound AttackProcessor NextAttack/carrying-flag admission fixture PASS 8/8; true dispatch, cooldown timing, spell effects and P4 persistence UNVERIFIED. |
| 5 | Combat / PK / death | UNVERIFIED | T02/T03 melee PASS:13; T18 spell power build PASS:8, T30 MagicDamage source fixture PASS:9; T31 verified existing monsterinfos.magic_def field but loader omits it; T45 data field stage queued, full magic/reduction/P5 UNVERIFIED. |
| 6 | Monsters / spawn / drops | UNVERIFIED | T16 guard respawn stage PASS:4; T27 archived observer fixtures PASS:10+20; T41 exact cumulative BroadcastToScreen remove/spawn/followup source fixture PASS:10, T46 eligible observer and T55 revive map registration pending, P6 UNVERIFIED. |
| 7 | NPC / quests / services | UNVERIFIED | T19 native NPC session/option fixture PASS:32; T33 zf5517 NextActions consumed-once and Albetros offered-option guard compared, both reject unoffered/replay; quest scripts and live NPC remain UNVERIFIED. |
| 8 | Maps / lifecycle | UNVERIFIED | T22 away staged build+fixture PASS:8; T28 portal stage build+fixture PASS:8; T36 source-control-flow walk/jump away reset guards PASS:7; live 10010 route/T42 and T50 negative state machine UNVERIFIED, P8 whole UNVERIFIED. |
| 9 | Economy / trade / market | UNVERIFIED | T20 native atomic trade fixture PASS:25; T34 compared zf5517 two-party consent, item ownership, two-way inventory capacity and money/CP with Albetros atomic path; preserve stronger server transaction; live trade UNVERIFIED, T48 scheduled. |
| 10 | Social / chat / team | UNVERIFIED | T07 zf5517 whisper reply route documented, native codec exception retained; T08 source-matched native chat codec fixture PASS:62, end-to-end chat reply UNVERIFIED; keyboard input pending. |
| 11 | Family / Guild | UNVERIFIED | T21 Guild fixture PASS:47; T35 source-extracted CanJoin fixture PASS:8 reproduced inverted RequiredProfession mask vs zf5517 while kickout level/leader guards PASS; T47/T49 fix+regression queued, live guild P11 UNVERIFIED. |
| 12 | Marriage / Tutor | UNVERIFIED | T23 marriage source shows two sequential Spouse DB writes; T37 fake second-write exception PASS:4 reproduces half-married state; T51 atomic pair plan queued, Tutor/Mentor absent, whole P12 UNVERIFIED. |
| 13 | Professions / rankings / extras | UNVERIFIED | T24 prof/rank entrypoints traced, T21 ProgressGuildFixture PASS:47; T38 strict > threshold matches zf5517 but first-hit proficiency EXP diverges (zf credits, Albetros zero); T52 stage fix queued, global ranking/P13 UNVERIFIED. |
| 14 | Events / tournaments | UNVERIFIED | T25 event gate PASS:11 + FlameLit PASS:14; T39 zf5517 ScorePK/LineSkill reward amounts identified but not mapped to GuildWar; Albetros settlement remains gated false; T53 gate test queued, event parity UNVERIFIED. |
| 15 | Admin / Ops / persistence | UNVERIFIED | T26 SaveCore and SaveNativeSnapshot InnoDB guards reviewed, T10 offline position PASS:5; T40 local DPAPI secret absent and DB readback DEFERRED TO OWNER ONLY T15; script copied/parse-checked in CP03 stage, T54 preflight queued, whole P15 UNVERIFIED. |
| 16 | Client presentation | N/A | Original unmodified NewGeneration client; no alternate client development. |
| 17 | Integrated Launcher | UNVERIFIED | Assembly + runtime-file staging PASS (60 assemblies, 1094 data files, 8 configs, 2 native map pins); CP03 v3 and v4 Build, Start and Stop PASS (2026-12-16 receipts); guard 11/11, spell 18/18. Native endpoint audit 6/6 PASS; 13 RSA blocks, private literal absent, original client HashMismatch. Compatible native pin absent. Play/full package UNVERIFIED. |
| 18 | Custom features | N/A (parked) | Only after original parity and explicit owner approval. |
## CP03 priority
Play parked; execute ordered server QUEUE in STATUS.md independently, using fixtures and logs.
Historical 5517 deletion/version and native connection evidence retained in Git history; do not transfer unverified packet layouts to Native5987.
## POLISH
None recorded for current build.
