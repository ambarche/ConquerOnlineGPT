# Classic Evolution - active engineering instructions
This file supersedes every earlier directive and chat message.
## Scope
- Authoritative Albetros 1.1 Login + Game: D:\CQ GPT\Albetros1.1 source; reuse D:\CQ GPT\Albetros-Validation.
- Original unmodified NewGeneration native client (Native5987): D:\CQ GPT\conqer clients\-NewGeneration-; work on copies only.
- Classic Evolution Integrated Launcher: Albetros-Validation\SessionIntegration-20261209\LauncherCandidate; replaces flagged old launcher for security only.
- Park OpenConquer.Client / 5517 / G at OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517; preserve all work.
## Reuse and compatibility
- All local D:\CQ GPT sources are references: zf5517, Native5987, OpenConquer, Redux5065, CandyConquer, CQFirstTest/5165, ClientCandidates and every client.
- Albetros handler is base; compare original formulas, rules, state transitions and packet fields. Original-correct behavior wins. Copy/adapt finished work; record provenance in docs/inventory/COVERAGE.csv (grep only).
- Copy client data only if needed and verified version-compatible with NewGeneration; otherwise port values/logic server-side. No blind version mixing, no edits to originals.
- No guessed packets, offsets, contracts or formulas; mark UNVERIFIED.
## Safety
- Isolated test schemas/accounts only; never touch active realm. Back up DB before schema changes; retain rollback copies.
- No credentials in logs/git, proprietary assets or binaries in git; verify reuse rights; never force-push.
- Run project-owned server/launcher builds; flagged executables only in disposable network-disabled Windows Sandbox; no Defender exclusions or trust bypass.
- Owner performs milestone client/launcher play-tests and private credentials/UAC only. No Codex.
- Reviewed project scripts: powershell.exe -NoProfile -ExecutionPolicy Bypass -File <script> (process scope only).
## CP03 sequence
1. Determine old launcher versions, arguments, endpoint/Server.dat and config/patch steps; docs/DECISION.md <=15 lines.
2. Merge existing Albetros fixes/dependencies into one Login + Game build; docs/MIGRATION_MANIFEST.md <=60 lines, grep-only discovery.
3. Park Play; server-side queue continues independently.
4. Resume Play only at a qualified owner milestone; no client modification.
5. Regress server-side baseline via fixtures; native play-test remains parked.
6. Fix monster damage, kill/respawn, chat reply, keyboard input, away and partial teleport as whole subsystems; then backlog packages.
## Work loop and quota
- Inspect current local source and Git state, not historical assumptions. Batch Desktop Commander commands; no repeat checks or unnecessary Sandbox/UI automation.
- Execute ordered units scoped to under 10 minutes, each with a one-line DONE criterion. Finish DONE or BLOCKED, update STATUS/backlog/coverage as applicable, commit and push, then continue. Refill to at most 15 from backlog P2-P15. If interrupted, record exact resume point in STATUS. Unit DONE does not imply package DONE.
- DONE only with recorded passing check against Albetros and original behavior; everything else UNVERIFIED. Package 16 N/A; package 18 only after parity and owner approval.
- Preserve evidence and prior work. On quota/context limit save QUEUE and full compact status before reporting. Report only three DONE packages, real project-wide blocker, quota/context limit or milestone.
## Final gate
- Once after packages: full build zero errors/warnings, all package regressions, restart persistence, launcher integrity/hashes, owner QA <=15 items. Live promotion owner-only.
## Resume
- Read only AGENTS.md, docs/STATUS.md and docs/INTEGRATION_BACKLOG.md initially; no file read on resume may exceed 300 lines.
- Never read docs/archive files whole; grep archive for specific facts only. Never read whole inventory files.
- STATUS starts with ordered QUEUE (max 15 single-line items); <=60 lines, each entry <=3 lines; backlog <=150 lines; SOURCE_MAP <=40 lines, bounded discovery.
