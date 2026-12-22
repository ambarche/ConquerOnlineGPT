# Classic Evolution - active engineering instructions
This file supersedes every earlier directive and chat message. Codex and Gemini (agy) load it directly; Claude Code loads it through CLAUDE.md.
## Scope
- Authoritative Albetros 1.1 Login + Game: D:\CQ GPT\Albetros1.1 source; reuse D:\CQ GPT\Albetros-Validation.
- Original unmodified NewGeneration native client (Native5987): D:\CQ GPT\conqer clients\-NewGeneration-; work on copies only.
- Classic Evolution Integrated Launcher: Albetros-Validation\SessionIntegration-20261209\LauncherCandidate; replaces flagged old launcher for security only.
- Park OpenConquer.Client / 5517 / G at OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517; preserve all work.
- All code work lands in this repository: edit the one cumulative tree src/ClassicEvolution.NativeBaseline (Game, Login, Launcher). Source folders outside the repo are read-only references; isolated client/runtime stages stay where STATUS names them, never in Git.
## Team: Codex + Claude + Gemini (Frenemy 2)
- One tree (D:\CQ GPT\ConquerOnlineGPT-CP03, branch main), one QUEUE, one driver. All editing, building and testing happens there, on the owner's PC; GitHub is the shared history and backup, pushed after every finished unit. The driver is the app the owner typed in. Only the driver applies jobs, builds, updates STATUS/backlog/coverage, commits and pushes to main. Never two drivers at once.
- Everything the project needs (sources, clients, launchers, patches) is in D:\CQ GPT; docs/SOURCE_MAP.md says what is where. Search it before calling anything missing or unproven. Pass working_directory D:\CQ GPT to ask_claude and ask_agy whenever they need it: from the repo folder they are refused everything outside it.
- Default seats: Codex writes C#; Claude does design, cross-file integration, hard bugs and diff review; Gemini gives the independent second reading: it compares and reviews exact files it is handed. Any agent reports provenance to the driver, who records it. The driver does its own seat itself and asks the others through the Frenemy tools: ask_codex, ask_claude, ask_agy (read-only) and ask_codex_write, ask_claude_write, ask_agy_write.
- Start. "prodolzi", "продолжи", "continue" or a message with no task means: git status, git pull --ff-only, crew_job_status. Uncommitted changes or open jobs are the previous driver's unfinished unit: finish it first, never discard it. Then take the first open QUEUE unit and keep going unit after unit.
- Each unit: (1) ask one other agent, read-only, how the original behaves, with file and line; for a design choice ask both and settle it before editing. (2) Write it yourself or give it to one agent; parallel units only with disjoint files. (3) An agent that did not write the change reviews it against the original. (4) Driver applies, runs scripts\Build-ClassicEvolutionBaseline.ps1 plus the unit's check, fixes what fails, commits and pushes.
- Write jobs run in a full copy under .worker-state\. Workers touch only allowed_files and never build there: the build scripts are pinned to the main tree, so they would test the wrong code, and any extra file makes crew_job_apply refuse the job.
- Every request to another agent is self-contained: "Read D:\CQ GPT\ConquerOnlineGPT-CP03\AGENTS.md first", then the unit, exact files, reference paths and DONE criterion. One call is cut off at 570 seconds, so split larger work.
- ask_agy can only read exact files inside its working_directory; it cannot list folders, search or use a shell, and one refused call ends the whole request. Always pass working_directory D:\CQ GPT, name every file by full path, and write "Use only read_file, no shell command, no subagent". Searches go to ask_codex or ask_claude.
- ask_agy_write runs commands without asking. Use it only for docs, tests and data files in this repo; use ask_agy for everything else.
- Disagreement: evidence from the original source or a passing check wins, not the majority. The third agent checks that evidence. Still open: keep the unit OPEN and run the smallest test that can only fit one of the positions.
- There is no BLOCKED status. A problem keeps its unit OPEN until a real solution works: find the cause, ask both other agents for a fix, try the proposals one by one, and check how the other local sources and clients solved it. Log every failed attempt as one line with its evidence in docs/ATTEMPTS.md and read that file before trying again, so nobody repeats one. After three failed attempts take the next unit, then return with an idea that is not in the log. When all three agents have no new idea left, the unit becomes WAITING OWNER with that log. Old BLOCKED, DEFERRED and PAUSED entries in STATUS and backlog count as OPEN, except the native play-test parked in CP03 steps 3-5.
- A solution never removes, stubs or bypasses the feature, never reports a failed check as passed, and stays inside Safety and the owner's decisions; team agreement does not override those.
- When only the owner can supply something (a scope or trust decision, credential, UAC or play-test; never a technical choice the agents can test), write WAITING OWNER with one exact question and your recommended answer, ask him, and work on other units until he replies.
- An agent out of quota or signed out: confirm its process stopped, crew_job_abandon, give the unit to another. With no reviewer available commit as review=pending; it is not DONE until another agent has reviewed it.
- Mark a running QUEUE unit [write=<actual writer> review=<actual reviewer|pending>]. End every commit message with: Team: driver=<agent> write=<agent> review=<agent|pending>.
- Sessions without access to the owner's PC (claude.ai, ChatGPT or Gemini on the web) write no game, login or launcher code. They may propose rules or docs on a branch team/<agent>-<topic> with a PR, never on main.
- Before stopping: no open jobs, finished work pushed, exact resume point in STATUS, so any of the three can continue.
## Reuse and compatibility
- All local D:\CQ GPT sources outside this repo are references: zf5517, Native5987, OpenConquer, Redux5065, CandyConquer, CQFirstTest/5165, ClientCandidates and every client.
- Albetros handler is base; compare original formulas, rules, state transitions and packet fields. Original-correct behavior wins. Copy/adapt finished work; record provenance in docs/inventory/COVERAGE.csv (grep only).
- Copy client data only if needed and verified version-compatible with NewGeneration; otherwise port values/logic server-side. No blind version mixing, no edits to originals.
- No guessed packets, offsets, contracts or formulas; mark UNVERIFIED.
## Safety
- Isolated test schemas/accounts only; never touch active realm. Back up DB before schema changes; retain rollback copies.
- No credentials in logs/git, proprietary assets or binaries in git; verify reuse rights; never force-push.
- Run project-owned server/launcher builds; flagged executables only in disposable network-disabled Windows Sandbox; no Defender exclusions or trust bypass.
- Owner performs milestone client/launcher play-tests and private credentials/UAC only.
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
- Execute ordered units (parallel only with disjoint files) scoped to under 10 minutes, each with a one-line DONE criterion. A unit ends only as DONE; until then it is OPEN, UNVERIFIED (built, proof missing) or WAITING OWNER. Update STATUS/backlog/coverage as applicable, commit and push, then continue. Refill to at most 15 from backlog P2-P15. If interrupted, record exact resume point in STATUS. Unit DONE does not imply package DONE.
- DONE only with a recorded passing check against Albetros and original behavior plus a review by another agent; review=pending and everything else is UNVERIFIED. Package 16 N/A; package 18 only after parity and owner approval.
- Preserve evidence and prior work. On quota/context limit save QUEUE and full compact status before reporting. Report only three DONE packages, a WAITING OWNER question, quota/context limit or milestone.
## Final gate
- Once after packages: full build zero errors/warnings, all package regressions, restart persistence, launcher integrity/hashes, owner QA <=15 items. Live promotion owner-only.
## Resume
- Read only AGENTS.md, docs/STATUS.md, docs/INTEGRATION_BACKLOG.md and docs/SOURCE_MAP.md initially; no file read on resume may exceed 300 lines.
- Never read docs/archive files whole; grep archive for specific facts only. Never read whole inventory files.
- STATUS starts with ordered QUEUE (max 15 single-line items); <=60 lines, each entry <=3 lines; backlog <=150 lines; SOURCE_MAP <=40 lines, bounded discovery.
