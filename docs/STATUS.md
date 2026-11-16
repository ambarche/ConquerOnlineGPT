# Classic Evolution — technical status

Updated 2026-11-16 during the documentation-only Architecture Foundation and
System Contracts task, continued from clean checkpoint `366fd24`. The last code
checkpoint remains `496b943`; no C# source/project/config/runtime test artifact
was changed in this task. This document separates physical static evidence,
implemented code, executed tests, design-only work and parked work.

## Continuity dashboard

### Current Task

`ARCHITECTURE FOUNDATION AND SYSTEM CONTRACTS` — **COMPLETED documentation
work**. Final consistency and manifest checks passed; the containing Git commit
is the architecture checkpoint. No new gameplay implementation or development
phase is active.

### Last Verified Git Checkpoint

- Starting checkpoint: `366fd24` (`audit project state and correct roadmap`).
- Last successful code checkpoint: `496b943` (Phase 6 evidence-bounded probe).
- Architecture checkpoint: the Git commit containing this status file; its hash
  is reported at handoff rather than embedded in its own content.
- Existing checkpoints/history were preserved; no reset/rewrite was performed.

### Completed Work

- Audited the actual 11 production + 9 test projects, their contents and every
  `ProjectReference`; confirmed a directed acyclic graph with no current circular
  dependency or persistent cross-owner mutation.
- Corrected `ARCHITECTURE.md`: `Server` currently references only Core, Gameplay
  and Protocol5165; the other foundations are not production-composed.
- Defined one logical owner for Accounts/Auth, Characters/Sessions, World,
  Combat, Items, Banking, Economy, Progression, VIP, Events, Social, Content,
  Security, Community workflows, Audit/Recovery and both game-client adapters.
- Defined central item ownership/transaction, per-city Bank, equipment-input
  Composition, Meteor/DragonBall Scroll conversion, dual-client, configuration,
  Evolution and backup/recovery contracts.
- Defined authoritative data invariants, evidence labels, critical regression/
  security matrices and ordered implementation gates.
- Recorded that Plus Stones do not exist and corrected the contradictory
  Project Spec, economy and configuration wording.
- Added a concise resume/continuity rule to `AGENTS.md` without duplicating the
  existing project constraints.

The completed audit and documentation outputs are confirmed. Direct owner
constraints retain `CONFIRMED` status; derived architecture mechanisms retain
their own `PROPOSED`/`UNDER REVIEW` labels and await approval. None of these
target contracts is an `IMPLEMENTED` runtime system.

### Incomplete Work

- No Accounts/Character/World/Item/Bank/Composition/Scroll/Trade/Market/Event or
  Browser runtime exists.
- No real database, migrations, repositories, transaction/outbox or backup
  scheduler exists.
- No durable unified audit pipeline, persistent admin/config store or production
  composition root exists.
- No final client/protocol, real 5517 login or Browser transport/auth design is
  approved.

### Verified Tests

- Previous recorded evidence remains 214/214 automated tests PASS, 0 failed and
  0 skipped, plus 17 older Server CLI checks. These validate only the existing
  foundations documented in `verification/RESULTS.md`.
- The 214 tests/build were **not rerun** because no C# project/source/config was
  changed. This task uses static solution/dependency inspection and document
  consistency/hash checks only.
- Windows 11 scripts and physical 5517 client remain `NOT RUN`.

### Known Problems

- `AuthenticationService` depends on concrete in-memory `HandoffTicketStore`;
  a narrow issuer/revoker port is required before real composition.
- Typed audit ports are producer-safe but have no single durable redacted store/
  transactional outbox.
- `AuditedAdminCommandExecutor` accepts an arbitrary delegate and uses in-memory
  unbounded correlation state; it must not mutate gameplay before typed durable
  owner handlers exist.
- Versioned configuration is integer-only/in-memory and lacks domain schemas,
  persistence, approval chain, consumer acknowledgement and crash recovery.
- `Server` remains offline diagnostics and its help text still mentions 5518;
  code correction is parked because this task forbids C# edits.

### Files Changed

Documentation scope: `AGENTS.md`, `docs/ARCHITECTURE.md`,
`docs/MODULE_OWNERSHIP.md`, `docs/SYSTEM_CONTRACTS.md`,
`docs/DATA_INVARIANTS.md`, `docs/TEST_STRATEGY.md`,
`docs/IMPLEMENTATION_GATES.md`, `docs/DECISIONS.md`, `docs/STATUS.md`, plus
necessary conflict corrections in `docs/PROJECT_SPEC.md`,
`docs/ECONOMY_DESIGN.md` and `docs/GAME_CONFIGURATION.md`. The source manifest
is updated mechanically after final checks. No C# or project file changed.

### Next Exact Action

Stop after the documentation checkpoint and request owner review/approval. If the
owner later authorizes implementation and approves the database decisions, the
recommended first bounded slice is `Item Transaction Kernel v1`: one real-DB,
idempotent Inventory-slot-to-Inventory-slot move with audit/outbox, concurrency
and crash tests—no Bank, Composition, Scroll, Trade, Market, Loot or Rewards yet.

### Blocked Items

- Item/persistence implementation: `BLOCKED` by database, transaction/isolation,
  idempotency/outbox and item-model decisions.
- Banking/Composition/Scroll: `BLOCKED` by the central item gate plus open model
  decisions listed below.
- Browser client: `BLOCKED` by transport/auth/session/parity design and explicit
  implementation approval.
- Backup scheduling: `BLOCKED` by database/provider and RPO/RTO selection.
- Real client path: `BLOCKED` by safe 5517 endpoint/bootstrap and protocol evidence.

### Required User Approvals

1. Database/provider, isolation/concurrency, idempotency/outbox and migrations.
2. Bank owner scope, city IDs/capacities, multi-session and stack/location model.
3. Exact Composition categories/groups, bind/equipped behavior and later formula/
   cost/success model.
4. Trade/Market escrow/currency and full-inventory reward behavior.
5. Browser transport, authentication/session and initial feature parity.
6. Backup RPO/RTO, full/incremental/log semantics, retention, offsite provider,
   encryption custody and restore-drill cadence.
7. Configuration/Stage approval authority, reload boundaries and emergency
   containment/migration policy.

## Development pause — CONFIRMED

- Current project phase: **GAMEPLAY DESIGN AND ARCHITECTURAL EVALUATION**.
- New development phases and implementation are paused by owner instruction.
- Checkpoint `496b943` is the last successful **code** checkpoint. No code,
  configuration, test, protocol or gameplay file was deleted or changed when
  recording this pause.
- Do not start the `Server.dat` writer, real-client adapter, persistence, world,
  movement, Old Jump or any later system until the owner gives a separate order.
- Existing confirmed Classic 5165 gameplay and 5065-style Old Jump goals remain
  unchanged.
- Evolution Stages, economy values/progression, Boss systems, Guild Wars and
  PvP/PvE events remain design work requiring definition, comparison and owner
  approval before implementation. Existing proposals/backlogs are preserved but
  are not promoted to `CONFIRMED`, `IMPLEMENTED` or `TESTED`.
- Gameplay rules, progression, economy, event catalogue and long-term vision will
  first be discussed and approved in ChatGPT. Only explicitly approved results
  will later be transferred to Codex for documentation and separately authorized
  implementation.

## Audit and roadmap correction — COMPLETED DOCUMENTATION WORK

- `PROJECT_AUDIT_MATRIX.md` now classifies the real state into implemented/tested,
  implemented but not runtime-tested, infrastructure only, design only, missing
  and final-client-dependent work.
- `ROADMAP.md` now has separate Technical Development (TD-0–TD-11) and Game
  Design (GD-0–GD-11) workstreams. Every area has prerequisites, acceptance
  criteria, status and dependencies. No new phase was started.
- New class/combat/hunting directions are recorded in `GAMEPLAY_BALANCE.md`; exact
  roles, combat formulas and numerical targets remain open.
- Event legitimacy, bug-report and suggestion workflows are recorded in
  `COMMUNITY_GOVERNANCE.md`; none is implemented.
- Evolution documentation no longer requires a fixed time floor. Community
  progress plus readiness, balance review and public community/individual progress
  overview are confirmed governance directions. Stage cap rows remain proposed.
- VIP/manual/Auto Hunt and class-farming evidence requirements were added without
  inventing rates. `90%` remains only a proposed Auto Hunt simulation input.
- No C# source, project file, test, configuration or previously recorded
  verification artifact was changed. No unknown binary was run.
- The 214 tests were **not rerun** because this checkpoint changes documentation
  only. Their previous result remains 214 passed, 0 failed/skipped; it is not
  re-dated or presented as new evidence.

## Corrected phase interpretation

| Historical area/checkpoint | Accurate current status |
| --- | --- |
| Static source/client audit | Completed for available static evidence; final client, rights and runtime compatibility remain open |
| Phase 5 GMTest/TCP | Tested infrastructure foundations only; no durable/provisioned GMTest realm and no full Conquer login stack |
| Phase 6 First Real Client Connection | Seed-observation probe completed; the named real-client milestone was **not reached** |
| Gameplay foundation | Narrow pure policies tested; combat, skills, monsters, items, progression and Reborn runtime missing |
| Admin/configuration | In-memory tested foundation; no durable operational admin system |
| Evolution/Event/Boss/Guild/PvP/PvE | Design/backlog only; no runtime phase started |

Checkpoint labels and commits remain preserved. The correction narrows their
meaning; it does not rewrite Git history or remove their valid component evidence.

## Newly aligned gameplay decisions

### CONFIRMED direction

- all six classes require strengths, weaknesses and counterplay; Archer Fly cannot
  dominate PvP unfairly while Archer keeps hunting and pole/structure utility;
- play-to-win, with no purchase of direct combat power;
- Evolution uses community progress/readiness without a mandatory fixed interval,
  needs per-stage balance review and public community/individual progress overview,
  and never uses routine character wipes;
- VIP1–3 and VIP-only Auto Hunt remain; manual hunting keeps normal drops, active
  Auto Hunt has a small penalty, and total farming yield must be simulated;
- class leveling/farming evidence includes EXP/hour, monsters/minute, damage,
  drops, Silver and Reborn progress;
- current event design requires at least two legitimate players with different
  public IPs plus account/session checks; IP alone is not identity proof and no
  automatic reward is issued when the gate fails;
- bug reports follow logs→verification→reproduction→testing→admin review, with
  optional manual reward only after confirmation;
- suggestions are recorded, with optional manual reward only after actual
  implementation and testing.

### Still PROPOSED / UNDER REVIEW

- exact Stage 1–5 limits and readiness/community targets;
- EXP/drop rates, upgrade recipes/materials and success/failure behavior;
- combat formulas, class roles/values and Reborn-combination tuning;
- VIP Auto Hunt time, entitlement details and final drop penalty (`90%` is a test
  scenario only);
- Boss, PvP, Guild War, PvE, bug and suggestion reward values/types;
- final client and full protocol adapter;
- Stage 6+ and +10/+11/+12 or Minus beyond -5. The current confirmed cap remains
  +9/-5 until a new explicit decision.

The existing confirmed class list, Taoist level-40 choice, maximum two Reborn,
Water-110/other-120 First Reborn, level-130 Second Reborn, free class choice,
display-only Potency and 5065-style Old Jump target are unchanged.

## Current conclusion

The fresh modular C# core remains the previously approved and preferred technical
foundation; no new architectural implementation is authorized during this phase.
Physical 5517 remains the primary **test candidate** and modified 5987 remains
reserve; the final client is still open. Classic 5165 gameplay and 5065-style Old
Jump remain the confirmed product target and were not changed in this phase.

We are closer to a real connection because the audited physical `Conquer.exe`
now independently confirms the first seed message and important response/connect
offsets, and a private loopback evidence host can send that exact seed. We are
**not yet at a real login**: the client has not run, a safe way to direct its
encrypted `Server.dat` to loopback is unresolved, and no credential-bearing
request has been decoded or authenticated.

## Continuation and project evidence

- Phase 6 started from clean Phase 5 checkpoint `ee8fcbc`; all 17 prior projects,
  201 tests, documentation and decisions were preserved.
- The solution now contains **20 projects**: new `Protocol5517`, `GMTest` host and
  `Protocol5517.Tests` were added without changing the existing server/domain
  dependency direction.
- No legacy project, client, launcher, EXE, DLL, SQL or script was executed. The
  physical client was inspected only as bytes/PE disassembly. Text files were
  streamed from the original local 5517 archive without extracting/running code.
- Guild Wars, bosses, VIP runtime, Reborn runtime, Evolution Stages and events
  remain intentionally untouched.

## Phase 6 implemented

### Physical 5517 static evidence

- `Conquer.exe` SHA-256 remains
  `b6ba5ab8573ec073ea271f57b16fa14de1c67bfb44efd5aa7cfbfc0d3b488a62`.
- Its type `1059` handler reads a 32-bit seed at offset 4, calls `srand`, then
  `rand` 16 times. Independent sources agree on the exact eight-byte message.
- Its type `1055` handler reads 32-bit fields at offsets 4/8, port at 12, another
  value at 16 and address at 20, then uses address/port for the game connection.
- Its decrypted type `1052` builder declares 28 bytes, with 32-bit fields at 4/8
  and 16 opaque bytes at 12.
- Exact login request construction remains unproven. Legacy `1055` response
  implementations conflict at 32/52/54/82 bytes. Physical crypto strings confirm
  families, not DH layout, key/IV order or state transitions.
- Full-archive text inspection showed `StartGame.ini` selects `zftqat/TQAT.exe`
  and does not configure the account endpoint; `GameServer.ini` is empty.

### Evidence-bounded adapter and host

- `ClassicEvolution.Protocol5517` encodes only the confirmed eight-byte type
  `1059` seed and strictly parses only an already-decrypted 28-byte type `1052`
  body. Unknown field semantics remain opaque.
- `LoginObservationSessionHandler` sends the seed with partial-send handling,
  counts arbitrary fragmented reply bytes, zeroes receive buffers and stops on
  EOF, timeout or 4096-byte cap. It never stores/logs payload, credential, seed,
  token, hash or key.
- Unknown/malformed reply bytes are recorded only as opaque observation. They are
  never reported as authentication or compatibility.
- `ClassicEvolution.GMTest` reuses the Phase 5 realm loader, TCP listener/session
  supervisor and limits. It hard-codes `127.0.0.1`, has no public bind option,
  writes sanitized JSONL and shuts down on `Ctrl+C`.
- The host deliberately has no account store, credential decoder, auth call,
  `1055` encoder, game redirect/listener, client launcher or `Server.dat` writer.
  This is the exact safety boundary imposed by currently verified evidence.

### Windows 11 procedure

- `scripts/phase6/Prepare-GMTest.ps1` checks Windows 11, SDK 10.0.404, version
  5517 and exact hashes for `Conquer.exe`, `Server.dat` and `version.dat`; it then
  validates only reviewed fresh code. It never executes the client.
- `scripts/phase6/Start-LoginObservation.ps1` starts the loopback-only host and
  writes only sanitized ignored logs under `artifacts/gmtest/phase6`.
- `docs/PHASE_6_WINDOWS_GMTEST.md` gives exact commands, stop conditions, expected
  outputs and evidence meanings. It prohibits public exposure, real credentials,
  unknown editors/launchers and automatic client execution.

## Actually tested

- Locked restore: **PASS**, all 20 projects.
- Full Release build: **PASS**, 0 warnings / 0 errors.
- All **214 automated tests**: **PASS**, 0 failed / 0 skipped.
  - existing: Core 36, Protocol5165 24, Gameplay 48, AntiCheat 26,
    Transport 25, Handoff 10, Authentication 10, Operations 22;
  - new Protocol5517: 13.
- New tests cover exact seed bytes, strict decrypted connect shape, rejected
  lengths/types, partial seed sends, fragmented opaque replies, EOF disconnect,
  idle timeout, observation cap, unknown input and absence of credential-like
  content from serialized audit.
- One new test uses a real IPv4 loopback `TcpSessionServer` connection. It proves
  seed delivery and sanitized fragmented-byte observation, **not** a client login.
- The new GMTest host `--help` path ran successfully. Existing 17 offline server
  CLI checks were not repeated because `ClassicEvolution.Server` did not change.
- Platform: Debian 13 linux-x64, .NET SDK 10.0.404/runtime 10.0.15.
- Windows 11 preparation scripts: authored/static-reviewed, **NOT RUN**.
- Physical 5517 launch/TCP/login/redirect/game/world: **NOT RUN**.

Current evidence is `docs/verification/phase6_protocol5517_targeted.trx` plus
nine `phase6final_*.trx` files. Older Phase 1–5 evidence remains historical.

## Exact login stop point

There are two sequential blockers:

1. **Before physical TCP:** no reviewed way yet to rewrite the encrypted 5517
   `Server.dat` account endpoint to `127.0.0.1:9958`. The patch address in
   `AutoPatch.dat` is not proof of an account endpoint. Unknown editors/launchers
   will not be used.
2. **After the first seed:** if the client reaches the probe, the server can send
   exact type `1059` and safely prove whether reply bytes arrive. It cannot yet
   determine the request length/fields, decrypt a password, call the existing
   authentication service or encode a safe `1055` response. Consequently no
   handoff, game DH exchange, character selection or world entry is possible.

Therefore the answer to “does 5517 connect?” is **NOT TESTED**, not yes/no. A
synthetic/loopback connection passed but is not a physical-client result.

## What remains

All items below are technical gaps, not active instructions; they remain parked:

- Verify a safe account endpoint/bootstrap method for the exact 5517 artifact.
- Run `Prepare-GMTest.ps1` on Windows 11, then the physical client manually in a
  private/host-only environment and return only sanitized evidence.
- Once reply bytes are observed, derive and independently confirm request length,
  login cipher and total `1055` response shape from deliberately non-secret test
  input; add captured/redacted vector and negative-state tests.
- Then connect the adapter to existing authentication contracts, add synthetic
  persistent account/password/attempt-limit migrations and issue one-use handoff.
- Confirm game redirect/DH before character creation/selection, Twin City,
  movement/jump and finally measured 5065 Old Jump.

## Recommended first next task — awaiting owner approval

The corrected order recommends a **documentation-only Class Balance & Combat
Design v1 decision matrix** before any new code: roles, strengths, weaknesses,
counterplay, Archer Fly/structure behavior, shields/healing/Stigma, range/
cooldowns, Reborn-combination risks and measurement fixtures for all six classes.
Exact formulas are a later decision. This task has not started.

## Parked technical task — not authorized to start

When technical development is explicitly resumed, the first technical gate
remains the bounded static specification/test for the 5517 `Server.dat` endpoint
format;
only a round-trip-verified writer may unblock the first physical TCP observation.
The Windows owner procedure then begins with Step 1 of
`docs/PHASE_6_WINDOWS_GMTEST.md`; the client must not be launched until the
account endpoint method is reviewed. No part of this parked work should begin
from this status update alone.
