# Classic Evolution 5517 - active engineering instructions
This file SUPERSEDES every archived directive, including the "implementation paused" state, per-feature HARD TEST GATE and eight-stage gate, sequential 5-6 case Runtime QA with PowerShell handoffs, D-073 stop-and-ask rule, "Continue control" requirement and "no extra planning document" rule.

## Safety and authorization
- Isolated test realm and test accounts only; no active realm data changes.
- Back up DB before schema changes; use idempotent migrations, least privilege and authoritative validation.
- No credentials, private keys, proprietary assets, client binaries or DB backups in Git (including private repository); verify reuse rights.
- No guessed packet layouts, IDs, offsets, formulas or mixed patch contracts; no security/trust bypass.
- Owner approves standard dotnet/MSBuild, project-owned server and launcher builds, isolated DB changes, candidate staging, commit and push without force.
- Original 5517 client may execute only in network-disabled disposable Windows Sandbox after manifest hash match, loopback-only to our server, synthetic fixture accounts only. Owner explicitly accepts observed revoked signer; do not change trust settings or override an OS execution denial. No unknown third-party binaries.
- For reviewed project-owned PowerShell scripts, use powershell.exe -NoProfile -ExecutionPolicy Bypass -File <script> (process scope only); never change host policy.
- Keep running G and rollback until cumulative replacement passes smoke; live promotion requires owner decision.
- UAC, private credentials and interactive host start require owner; record exact command and BLOCKED item, continue elsewhere.
- No browser client, Codex, unapproved custom features or later-patch systems.

## Reuse-first
1. Original client handles presentation: implement only verified server protocol.
2. Copy/adapt compatible verified zf5517 and Albetros logic; do not reimplement needlessly.
3. Port compatible Native5987/NewGeneration/OpenConquer logic only with contract and rights evidence.
4. D-073 replacement: if steps 1-3 do not cover a feature and original client or zf5517 verifies its contract, write minimal new code without asking. Otherwise mark BLOCKED with exact missing evidence and continue.

## Work loop
- First inventory FULL-GAME-INTEGRATION A-L, every zf5517 packet and cq_* table, game classes, NPC/quest scripts and original client definitions/resources. Every packet/table must map to a package or reasoned N-A. No coding before 100% mapping.
- Record original-client connect/login/world-entry decision in docs/DECISION.md; original client preferred; package 16 N-A only if gate passes.
- Thin path first: login, world, move, monster attack, NPC, item use, chat, relog persistence.
- Then whole packages in docs/INTEGRATION_BACKLOG.md order; batch code, build, fix errors, smoke, update backlog/status, commit/push; continue.
- DONE requires passing smoke and code comparison to original behavior. All other behavior UNVERIFIED. Preserve owner QA history.
- At packages 2/6/9/12/15 stage via existing host script; owner enters TEST and password locally; max five checks. Package 18 needs separate approval.
- Continue until every package is DONE or BLOCKED; report at three completed packages, project-wide blocker or turn limit; save resume state first.

## Verification budget
- One build and smoke per package (login/world/main flows); rerun only affected coverage. No pixel comparisons; original formulas, rules, state transitions and packets are authoritative.
- One cumulative output folder; no per-iteration receipts or new candidates. Backlog evidence one line; cosmetic defects under POLISH.
- No hash/catalog/multi-resolution/multi-account matrices per package; reserve for final gate except mandatory original-client trust check.
- Unknown contract: check sources once, record precise BLOCKED item and move on.

## Final gate
- After packages 1-17: zero errors/warnings, multi-client regression, restart persistence, launcher/catalog integrity and hashes, 800x600 and 1024x768, then POLISH; owner checklist max 15.
- Live promotion and package 18 only on explicit owner approval.

## Resume
- Read only AGENTS.md, docs/STATUS.md and docs/INTEGRATION_BACKLOG.md on resume. STATUS first line is NEXT ACTION.
- Archived directives/status are history only; grep only for specific needed facts. Reference-only roadmap and old backlogs only for packages 14/18.
- Inspect actual source and git state before edits; never infer current parity from historical counts.
- No file read on resume may exceed 300 lines. COVERAGE.csv is grep-only; never read whole. INTEGRATION_BACKLOG.md max 150 lines.
- STATUS max 60 lines; every entry max three lines. Keep actual evidence and last known commit, candidate and rollback.
