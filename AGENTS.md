# Classic Evolution - rules for Codex, Claude and Gemini
This file supersedes every earlier directive and chat message. Codex and Gemini (agy) load it directly, Claude Code through CLAUDE.md. AGENTS.md, STATUS.md and backlog files in any other folder are history.
## What we build
- Goal: the owner's NewGeneration 5987 client plays on the Albetros 1.1 server with the original behavior. Two separate programs (owner, 2026-12-23): Classic Evolution Server only for him, Classic Evolution Launcher for every player.
- One place changes: this folder, D:\CQ GPT\ConquerOnlineGPT-CP03, on the owner's PC. Server and launcher source is src\ClassicEvolution.NativeBaseline (Game, Login, Launcher; the folder Launcher holds both programs and their shared code). Never start or continue any other launcher or server program.
- GitHub is only the backup. Never edit there, never clone, pull or merge from it. G:\GIT-ConquerOnlineGPT is an old clone: do not use it.
- Originals, never changed: D:\CQ GPT\Albetros1.1.rar and D:\CQ GPT\conqer clients\-NewGeneration-.rar. To read the untouched server source use D:\CQ GPT\Albetros-Validation\Build-Original. The folder "Albetros1.1 source" is not the original: AI changed 62 source files in it.
- Everything else in D:\CQ GPT is read-only reference to copy from; docs/SOURCE_MAP.md says what is where. Work on copies of the client only.
- Parked, preserve: OpenConquer.Client / 5517 / G at OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517.
## Work: the same steps for every agent
Run as: powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Work.ps1 <action>
1. begin -Agent <you> -Text "<QUEUE unit>". It takes the lock and checks that nobody changed GitHub. If it says STOP, do what it says and change nothing. Use -TakeOver only when the owner says the other window has stopped, or when the lock is your own from before.
2. Make the change here. Compare with the original first (see Asking below) and test it with the unit's own check.
3. Let an agent that did not write it review the change against the original.
4. finish -Agent <you> -Text "<what changed>" -Writer <who wrote it> -Review <who checked it>. It builds, saves and uploads. Use -Review pending only when no other agent is available; the unit then stays UNVERIFIED and its review comes first next time. If the change cannot work: undo -Agent <you> -Text "<why>". That restores the last good version and logs the attempt.
- "prodolzi", "продолжи", "continue" or a message with no task means: status, then the first open QUEUE unit in docs/STATUS.md, then the next one, without stopping.
- Never run git add, commit, push, pull, stash, reset, checkout or merge yourself, and never make another copy or clone of the project (Frenemy's own copies under .worker-state\ are fine).
- One unit is one small change, under 10 minutes, with a one-line DONE criterion. Update STATUS, backlog and docs/inventory/COVERAGE.csv inside the same unit.
- An agent without access to this PC only gives advice. It changes nothing on GitHub.
- Build inputs outside this folder: the build reads D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03\Launcher.rsp, CP03\T68-GuildAttr-20261221\Game.rsp, CP03\Build-v4\Login.rsp, the files they list and CP03\Runtime-v3. Never move, rename, clean up or edit anything under LauncherCandidate\CP03, even where SOURCE_MAP calls it an old launcher.
- After any pause, run status before the next edit. begin hands a lock idle for 60 minutes to the next agent without -TakeOver, so if another agent holds it now, stop editing and ask it through Frenemy.
- A change already saved with finish has no undo. Fix it forward as a new unit, or ask the owner; never use git yourself. README.md and other notes are history: AGENTS.md wins.
## Who writes when (the owner's rule of 2026-12-23)
- Not everything on one agent. Before each unit run powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Quota.ps1. It costs nothing, shows how much of their 5 hours and their week Codex and Claude have used, and names the NEXT WRITER. The other one reviews.
- One agent writes until 85% of its 5 hours, then the other one. When both are there, the one whose 5 hours end first uses up its rest, then the other. An agent with a used up week is left out; one whose week ends within a day writes first, because its rest is lost then. A wish of the owner (.worker-state\prefer.txt: codex or claude) goes before that, also only until 85%.
- You are not the NEXT WRITER: let that one write through Frenemy and review it yourself, or finish, write the resume point in STATUS, and tell the owner to say "continue" in the other window.
- Without any window: Relay.cmd (scripts\Relay.ps1) does all this by itself, with lock, build, tests, review and upload, and waits when both are used up. Its writer works directly in this folder; nobody else begins a unit meanwhile.
- Nick authorized local Claude Duet development on 28 Dec 2026. The direct route in docs/DUET_WORK.md is an exception to the main-only driver, copy and Git rules. Duet may edit, build, run tests, update STATUS and commit its own exact @duet units through scripts\DuetLocal.ps1 in this project's linked worktree. No bridge required. It reserves files before editing. Main writers check DuetLocal.ps1 status first, leave active paths and @duet work alone and continue other work without waiting. Codex checks ready receipts each turn. Shared docs are reconciled by Codex on integration.
- Only Codex reviews Duet work before release. Duet never approves its own or Claude Code changes. No Claude Code sessions for this workflow. Duet must not interrupt bots, restart Relay, take release.lock, change keys, edit the bridge state or publish to main. Existing release and rollback gates apply. The optional signed route remains governed by docs/DUET_REVIEW.md and docs/DUET_WORK.md and is separate from local development.
- The test with bots: Relay starts it after every fifth saved unit and at the end of units.txt, if no client, launcher or server is open; by hand: scripts\Bot.ps1 (its own check: -SelfTest). Result: .worker-state\bot-result.txt.
- Each new failure becomes one line "BOT FAIL <step>: <what came>" at the top of .worker-state\units.txt, never twice until the step has passed again. Put a mistake of the bot right first, never by expecting less.
## Finding things
- Never scan or list D:\CQ GPT: it has 811,000 files. Use Work.ps1 find -Text "<part of a name or path>", then read only the files you need. Work.ps1 index refreshes the list in seconds.
- Before calling anything missing or unproven, look in docs/SOURCE_MAP.md and use find.
## Asking the other agents (Frenemy)
- Only the agent that holds the lock changes this folder. The others help through it: ask_codex, ask_claude, ask_agy (read-only), or ask_codex_write and ask_claude_write for a piece of the work.
- Codex is strongest at C# and searching, Claude at design, hard bugs and review, Gemini at a second reading of files it is given.
- Each request stands alone: "Read D:\CQ GPT\ConquerOnlineGPT-CP03\AGENTS.md first", then the question, exact files and the expected answer with file and line. Limit 570 seconds.
- Pass working_directory D:\CQ GPT to ask_claude and ask_agy, otherwise they cannot read outside the repo. ask_agy cannot search or list: name every file by full path and add "Use only read_file, no shell command, no subagent".
- Write jobs run in a copy under .worker-state\. They change only allowed_files and never build there; the lock holder checks the result and calls crew_job_apply. Do not use ask_agy_write: it runs commands without asking.
- Disagreement: evidence from the original source or a passing check wins, not the majority. If it stays open, run the smallest test that can only fit one side.
## Problems
- There is no BLOCKED status. A unit stays OPEN until a real solution works: find the cause, ask both other agents, check how the other local sources and clients solved it, try the ideas one by one. undo writes each failed one to docs/ATTEMPTS.md; read that file before trying again.
- After three failed attempts take the next unit and come back with an idea that is not in the log. When all three agents have no new idea, it becomes WAITING OWNER with that log. Old BLOCKED, DEFERRED and PAUSED entries count as OPEN, except the native play-test parked in CP03 steps 3-5.
- A solution never removes, stubs or bypasses the feature, never switches it off for the NewGeneration client (`if (UsesNative5987Game) return`), never reports a failed check as passed, and stays inside Safety and the owner's decisions.
- When only the owner can supply something (a scope or trust decision, credential, UAC or play-test; never a technical choice you can test), write WAITING OWNER with one exact question and your recommended answer, ask him, and work on other units meanwhile.
## Reuse and compatibility
- Albetros handler is base; compare original formulas, rules, state transitions and packet fields. Original-correct behavior wins. Copy/adapt finished work before writing new code; record provenance in docs/inventory/COVERAGE.csv (grep only).
- Copy client data only if needed and verified version-compatible with NewGeneration; otherwise port values/logic server-side. No blind version mixing, no edits to originals.
- No guessed packets, offsets, contracts or formulas; mark UNVERIFIED.
## Safety
- Isolated test schemas/accounts only; never touch active realm. Back up DB before schema changes; retain rollback copies.
- No credentials in logs/git, proprietary assets or binaries in git; verify reuse rights; never force-push.
- The launcher for the players holds no server file, database name, password, path of this PC or server control (docs/DECISION.md); no program changes the firewall, the router or Windows security.
- Run project-owned builds of the server program and the launcher; flagged executables only in disposable network-disabled Windows Sandbox; no Defender exclusions or trust bypass.
- Owner performs milestone client/launcher play-tests and private credentials/UAC only.
- Reviewed project scripts: powershell.exe -NoProfile -ExecutionPolicy Bypass -File <script> (process scope only).
## CP03 sequence
1. Determine old launcher versions, arguments, endpoint/Server.dat and config/patch steps; docs/DECISION.md <=15 lines.
2. Merge existing Albetros fixes/dependencies into one Login + Game build; docs/MIGRATION_MANIFEST.md <=60 lines, grep-only discovery.
3. Park Play; server-side queue continues independently.
4. Resume Play only at a qualified owner milestone; no client modification.
5. Regress server-side baseline via fixtures; native play-test remains parked.
6. Fix monster damage, kill/respawn, chat reply, keyboard input, away and partial teleport as whole subsystems; then backlog packages.
## Done
- A unit is DONE only with a recorded passing check against Albetros and original behavior plus a review by another agent. Until then it is OPEN, UNVERIFIED (built, proof missing) or WAITING OWNER. Unit DONE does not imply package DONE. Package 16 N/A; package 18 only after parity and owner approval.
- Refill the QUEUE to at most 15 from backlog P2-P15. On a quota or context limit finish or undo, and write the exact resume point in STATUS. Report only three DONE packages, a WAITING OWNER question, quota/context limit or milestone.
- Final gate, once after packages: full build zero errors/warnings, all package regressions, restart persistence, launcher integrity/hashes, owner QA <=15 items. Live promotion owner-only.
## Reading on resume
- Only AGENTS.md, docs/STATUS.md, docs/INTEGRATION_BACKLOG.md and docs/SOURCE_MAP.md; no file over 300 lines. Never read docs/archive or inventory files whole; grep them.
- STATUS starts with the QUEUE (max 15 single-line items); <=60 lines, each entry <=3 lines; backlog <=150 lines; SOURCE_MAP <=40 lines.
- TRACKER.md (owner, 2026-12-25): every item the owner reported or planned, one line each with a state: PLANNED, IN WORK, FIXED-UNTESTED, TESTED OK. Read it on resume (<=80 lines). It changes nothing in the workflow above: the lock, Quota and Relay still decide who works. When a unit fixes an item, change only that line's state in the same unit; add nothing else. Claude's daily run rewrites it at 20:47 and keeps lines others changed.
