# Classic Evolution integration backlog (Albetros / Native5987)
Albetros handlers are the base; compare original behavior; record source provenance in docs/inventory/COVERAGE.csv (grep only). Prior 5517/G evidence is parked, not a current PASS.
| Package | Scope | Status | Albetros evidence / next |
|---|---|---|---|
| 1 | Login / World | UNVERIFIED | Character schema migration and backup PASS (CP03-CharacterSchemaAcceptance.json); v4 local DPAPI account/isolated Login and Launcher build PASS, 14 offline checks PASS; audit unchanged; cp03test live provisioning PASS (CP03-V4AccountAcceptance.json); v4 Start/Stop PASS (CP03-V4RuntimeAcceptance.json); native endpoint and authentication UNVERIFIED. |
| 2 | Character / movement | UNVERIFIED | T09 keyboard/walk dispatch traced, T10 cumulative x86 Game offline PositionMatches fixture PASS:5; SQL position save/reload UNVERIFIED, further persistence testing pending. |
| 3 | Items / inventory / equipment | UNVERIFIED | T13 atomic inventory/ground escrow traced; T29 current duplicate UID/capacity guard source-matched to archived offline inventory fixture PASS:30, entire method/SQL UNVERIFIED; T43 queued. Full P3 UNVERIFIED. |
| 4 | Skills / buffs | UNVERIFIED | T14 existing CP03 SpellPowerFixture rerun PASS:18; restore/power boundaries checked, monster MagicDamage/defense not covered; T17/T18/T30 planned; P4 UNVERIFIED. |
| 5 | Combat / PK / death | UNVERIFIED | T02/T03 physical melee level fixture PASS:13; T17 field crosswalk and T18 cumulative Game build + zf encoded magic Power fixture PASS:8 staged only, not promoted. Monster MagicDefense/reductions missing, T31 queued; whole P5 UNVERIFIED. |
| 6 | Monsters / spawn / drops | UNVERIFIED | T05/T06 death trace and double-delay reproduction, T16 staged guard deadline Game+fixture PASS:4; T27 cumulative observer remove/spawn path traced, archived offline fixtures PASS:10+20; T41 cumulative source fixture pending, whole P6 UNVERIFIED. |
| 7 | NPC / quests / services | UNVERIFIED | T19 native NPC session/option gate traced; archived offline NativeNpcDialogFixture rebuilt and PASS:32; IronPython scripts/travel/quest runtime UNVERIFIED, T33 rule review planned. |
| 8 | Maps / lifecycle | UNVERIFIED | T22 away server-rule stage Game+fixture PASS:8; T28 portal invalid destination/fallback safety stage Game+fixture PASS:8, Native5987 protocol preserved. T36 movement coupling/T42 portal active dispatch and full P8 UNVERIFIED. |
| 9 | Economy / trade / market | UNVERIFIED | T20 source-traced native TradeSequence.SettleNativeTrade and current ownership/atomic gates; offline TradeSettlementFixture PASS:25 including expected fault/rollback tests; native wire and real SQL settlement UNVERIFIED. |
| 10 | Social / chat / team | UNVERIFIED | T07 zf5517 whisper reply route documented, native codec exception retained; T08 source-matched native chat codec fixture PASS:62, end-to-end chat reply UNVERIFIED; keyboard input pending. |
| 11 | Family / Guild | UNVERIFIED | T21 traced Guild.CanJoin, ApplyKickoutMember and GuildAttr.SetIdRank; offline ProgressGuildFixture compiled PASS:47 including Native5987 mutation gates; guild creation/live membership UNVERIFIED. |
| 12 | Marriage / Tutor | UNVERIFIED | T23 Court/Marry/Spouse handlers found; reciprocal DB writes non-atomic by source, Tutor/Mentor subsystem not established; T37 isolated atomicity test pending, whole P12 UNVERIFIED. |
| 13 | Professions / rankings / extras | UNVERIFIED | T24 prof progression paths and event rank sorting traced; prior ProgressGuildFixture PASS:47 covers arithmetic, global ranking not established; T38 zf5517 rule check pending, whole P13 UNVERIFIED. |
| 14 | Events / tournaments | UNVERIFIED | T25 recompiled EventGatesFixture PASS:11 and FlameLitLegacyFixture PASS:14; automatic event settlement remains gated false, live rewards/tournament parity UNVERIFIED. |
| 15 | Admin / Ops / persistence | UNVERIFIED | T26 session SaveCore/SaveForShutdown and SaveNativeSnapshot InnoDB/transaction gates traced; T10 offline position fixture PASS:5; real restart persistence needs isolated DPAPI credential / T40, P15 UNVERIFIED. |
| 16 | Client presentation | N/A | Original unmodified NewGeneration client; no alternate client development. |
| 17 | Integrated Launcher | UNVERIFIED | Assembly + runtime-file staging PASS (60 assemblies, 1094 data files, 8 configs, 2 native map pins); CP03 v3 and v4 Build, Start and Stop PASS (2026-12-16 receipts); guard 11/11, spell 18/18. Native endpoint audit 6/6 PASS; 13 RSA blocks, private literal absent, original client HashMismatch. Compatible native pin absent. Play/full package UNVERIFIED. |
| 18 | Custom features | N/A (parked) | Only after original parity and explicit owner approval. |
## CP03 priority
Play parked; execute ordered server QUEUE in STATUS.md independently, using fixtures and logs.
Historical 5517 deletion/version and native connection evidence retained in Git history; do not transfer unverified packet layouts to Native5987.
## POLISH
None recorded for current build.
