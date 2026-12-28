# Claude Duet as a developer (DU3)
Duet works next to Codex on its own tasks. It never changes this folder or runs git, a build or Work.ps1 on the PC. Relay does those steps for it, as a unit of its own. This is on only while docs\DUET_REVIEW.md says Duet is on, and config.json also has "Developer": true.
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
