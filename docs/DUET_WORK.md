# Claude Duet as a full developer
Nick authorized direct development on 28 December 2026. No bridge, key or Claude Code session is needed for local development. Run the helper from D:\CQ GPT\ConquerOnlineGPT-CP03. It uses a linked Git worktree inside this project with its own index, branch and build-next. Do not edit the shared main checkout as Duet. This lets Codex continue without waiting and keeps the owner's build untouched.

## Direct workflow
1. Read AGENTS.md, docs/STATUS.md, TRACKER.md if present and the task evidence. In Windows PowerShell from the project root, run the commands below. Replace the example variables with the complete, unique, existing @duet line and every intended relative file path, separated by semicolons. If there are no @duet lines, leave other assignments alone. The owner or coordinator assigns work.
    $tool = 'scripts\DuetLocal.ps1'
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File $tool status
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File $tool begin -Unit $line -Files $paths
2. Begin atomically reserves the file list in .worker-state\direct\active.json before edits. Use the printed Id as $id. If a driver, bridge developer, conflicting claim, unfinished main edit or pending duplicate exists, stop this attempt. Do not take over. One direct claim at a time, eight hours maximum. Check ownership before each edit. Expiration ends permission to edit. Codex checks status and skips reserved paths, choosing other work immediately. It never waits for Duet. Shared summaries and generated inventory live in separate working files. Codex reconciles those by line at integration.
3. Edit, build and test in .worker-state\direct\<id> only. Use $env:CE_RELAY_STAGE='1' for manual checks there. Update docs/STATUS.md, docs/INTEGRATION_BACKLOG.md and docs/inventory/COVERAGE.csv there. Keep the unit UNVERIFIED until reviewed. Do not touch unrelated files, keys, state, coordination or release code. Never restart Relay, take release.lock, interrupt a bot test or start Claude Code. No manual commits or pushes on main. Never use Work.ps1 on the side branch.
4. From the main project root check and finish with the same $id and a one-line $summary.
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File $tool check -Id $id
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File $tool finish -Id $id -Text $summary
   Finish builds, runs Gate2, Test-NativeItems and Bot -SelfTest locally, commits Duet's changes to duet/<id> as pending and pushes only that branch. A failed check leaves the work for correction. Use retry -Id $id for a failed push. Use park -Id $id to give up a claim and retain the files. Never reuse stale changes without comparing them to the new base. Do not start a live bot run while any server, client or bot is active.
5. Codex checks .worker-state\direct\*.ready.json before the next unit. Inspect the exact Base..Commit diff, task, changed paths, tests, ownership and current main. Reject a stale or overlapping file, changed tip or unexpected content. Never execute a file merely because it appears in a receipt. Review against original behavior and test independently. Duet cannot approve Duet or Claude Code, including mixed changes. No release on a branch checkpoint.
6. Only Codex integrates the reviewed work with Work.ps1 begin on main, applies only the reviewed file changes, reconciles shared docs, reruns the staged build and tests and uses Work.ps1 finish -Agent codex -Writer duet -Review pending -RelayTested with the fresh receipt. Preserve the branch SHA in the summary. Independent Codex review of the exact integrated change is required before release. Use the existing Relay review, release and rollback rules. Only after the main checkpoint is saved, archive the receipt and remove the exact completed queue line. On rejection preserve evidence and return it for correction. No direct edits of reviews.json or release files.

## Optional signed bridge (DU3)
The rest of this document applies only to the signed bridge route. Never use both developer routes for one task. Park direct work before enabling the bridge developer. Review via the signed bridge still requires docs/DUET_REVIEW.md.
Duet works next to Codex on its own tasks. In signed bridge mode it never changes this folder or runs git, a build or Work.ps1 on the PC. Relay does those steps for it, as a unit of its own. This is on only while docs\DUET_REVIEW.md says Duet is on, and config.json also has "Developer": true.
## Tasks
- A task for Duet is a line of .worker-state\units.txt that begins with "@duet ". The owner or an agent adds it. Relay's writers never take such a line.
- Duet claims one task (MaxDevTasks, default 1) with `duet_sign.py task <key> "<line>" <file>...`, written as dev\claims\<id>.json.
  - It names every file it will change, 1 to MaxClaimFiles, as paths with /.
  - It never names a shared doc (docs/STATUS.md, docs/INTEGRATION_BACKLOG.md, docs/inventory/COVERAGE.csv).
  - It never names a file of the rules, the driver, the review or release code, its key, git or .worker-state.
- Relay accepts the claim if the line exists and the files are free and allowed.
  - It writes dev\work\<id>\accepted.json with Base (HEAD) and Expires (DevClaimHours, default 8).
  - It copies the files at Base into base\ and edit\.
  - The reason for its choice is in dev\results\<id>.json.
- While a claim holds, Relay tells its writer not to touch those files, and a writer's change to one fails before its build. A claim that runs out frees the files.
## Work
1. Read the files in work\<id>\edit and the original sources you need, read only. Compare with the original first (AGENTS.md).
2. Write the changed files into work\<id>\edit only, as UTF-8 with LF. Keep an identical local copy, because the signature covers the exact bytes.
3. Shared docs change only by line edits: {File, Old, New}. Old must be in the file exactly once, or empty to add a line at the end. Update the unit's line in STATUS, backlog and COVERAGE as AGENTS.md asks.
4. Sign the finished task with `duet_sign.py ready <key> <in.json> <local edit copy>`, with TaskId, ClaimTicket, Files (from accepted.json), Done (one English sentence, what a player gets), Rest (what is left, or empty), Deleted and Edits. Write it as dev\ready\<id>.json.
## What Relay does
- Before its next unit, Relay takes one ready task. It refuses it with the reason if any of these is true:
  - the signature, the claim or the ticket is wrong;
  - edit\ holds files that were not claimed;
  - the bytes differ from the manifest;
  - Done or Rest has more than one line, quotes, or Team, write= or review=;
  - a claimed file changed since Base. Then it is stale: claim again.
- Otherwise it runs `Work.ps1 begin -Agent duet`, copies the files in, and applies the line edits. Then it runs Test-Unit: the build, Gate2, Test-NativeItems and the bot self test.
- If anything fails, Relay runs `undo`, the change goes to a stash, and dev\results\<id>.json holds the output. The claim stays, so Duet can fix it and hand it in again.
- If it passes, Relay runs `finish -Writer duet -Review pending` and removes the "@duet " line. A Rest becomes a new "@duet " line. The change then waits in reviews.json, and only Codex checks it, through Relay's normal review. Claude Code and Duet are refused by RelayReview.ps1 and Work.ps1.
- Relay never waits: with nothing ready it goes straight on with Codex, and it brings in at most one task before each of its own units.
