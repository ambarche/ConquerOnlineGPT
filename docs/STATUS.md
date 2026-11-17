# Classic Evolution — technical status

Updated 2026-11-17 during the 5517 safe-endpoint configuration validation,
continued from clean checkpoint `0fc9739`. The last code checkpoint remains
`496b943`; no C# source, project, package, SQL migration, client binary or client
configuration changed. D-044–D-054 remain `PROPOSED`. This document separates
static source observations, recorded tests, proposals and future requirements.

## Continuity dashboard

### Current Task

`5517 SAFE ENDPOINT CONFIGURATION VALIDATION` — RSA format/read-only endpoint
extraction `TESTED`; Windows network-redirection candidate `PROPOSED / NOT TESTED`;
physical client `BLOCKED / NOT RUN`. No legacy code was run/merged, no gameplay
phase is active, and the final server/client pair remains open.

### Last Verified Git Checkpoint

- Starting/verified checkpoint: `0fc9739` (`docs: validate 5517 compatibility
  boundaries`), with a clean working tree at task start.
- Item-kernel decision checkpoint: `efe5c54` (`prepare item transaction kernel v1
  decisions`).
- Architecture checkpoint: `4300974` (`define architecture ownership and system
  contracts`).
- Last successful code checkpoint: `496b943` (Phase 6 evidence-bounded probe).
- Current endpoint-validation checkpoint: the Git commit containing this status
  file; its hash is reported at handoff rather than embedded in its own content.
- Existing checkpoints/history were preserved; no reset/rewrite was performed.

### Completed Work

- Reused the existing static inventories for 20 unique uploaded archives and the
  local extracted source families; no prior archive analysis was repeated without
  cause and no unknown executable, DLL, script, SQL or legacy build was run.
- Rechecked serious candidates system-by-system. No legacy source has runtime
  `TESTED` evidence. Albetros 1.1/5518, Korolos/Rikardo, Impulse Base, Redux,
  CSV3 and CoServer v2/V3 are classified `I/P/B/U` in `SOURCE_AUDIT.md`.
- Verified current Drive metadata: SOURCE GPT contains the current source ZIP;
  CLIENT GPT is empty; the general client folder exposes labelled 5017/5065/5095/
  5127/5165/5187/5290/5355/5517/5615/6090 and NewGeneration archives. Unmaterialized
  labels remain `AVAILABLE / UNKNOWN`, not inspected clients.
- Compared strategy A (legacy modernization), B (fresh core plus controlled
  transfer) and C (evidence-backed hybrid). Proposed C as a bake-off only:
  Albetros 1.1 primary legacy candidate, its 5518 fork as delta evidence, physical
  5517 primary client, and the preserved fresh foundation as safety/contract layer.
- Recorded confirmed English player-facing content, approved-FAQ-only Guide,
  central evidence-backed incident detection, six isolated class test profiles,
  two configurable daily runs, one shared Test Orchestrator, audited GM manual
  execution and strict Test/Main isolation.
- Mapped those future systems into existing Operations, Security, Observability/
  Audit, Community Workflow, Content and Tests/Simulation owners without adding a
  project, scheduler, dashboard source-of-truth or gameplay engine.
- Re-reviewed the existing loopback-only 5517 seed-observation procedure and its
  hash/safety boundaries. It is a valid observation method after endpoint setup,
  but it is not an endpoint editor, client launcher, authentication test or login.
- Compared the Albetros 1.1/5518 login, auth-crypto, DH, 1052, 1001 and 1006 paths.
  The relevant files are byte-identical, so 5518 adds no independent proof.
- Confirmed static 1059 and 1052 shape agreement and partial 1055 offset agreement.
  Documented the unresolved 1055 tail/length, unobserved game crypto transition,
  incomplete character/world sequence and unsafe legacy credential/parsing paths.
- Recorded the confirmed future Download-and-Run release acceptance requirement
  without starting installer, launcher or Server Manager work.
- Independently extracted the embedded official RSA public modulus from the exact
  hash-pinned 5517 `Conquer.exe` and strictly decrypted the original `Server.dat`:
  11 valid RSA/PKCS#1 type-1 blocks, valid GZip and a 38,819-byte XML document.
- Validated 109 XML rows (root + 14 groups + 94 servers). Every selectable row
  uses literal `208.96.34.46`; therefore `hosts` redirection is not applicable.
- Corroborated the format against official patch-5163 and local 6090 DATs, and
  pinned an MIT source reference whose 5517 fixture Git blob IDs exactly match
  the local 5517 EXE/DAT. No third-party binary/project was downloaded or run.
- Proved that safe custom-DAT generation for the untouched client is `BLOCKED`:
  the original private RSA key is unavailable, while generating a new key requires
  the prohibited EXE-modulus patch. Documented one client-byte-preserving Windows
  loopback-alias/portproxy candidate with explicit rollback as `NOT TESTED`.
- Recorded the confirmed Automatic Client Patch System release gate without
  implementing a Launcher or Patch System.

The architecture invariants D-034–D-043 remain `CONFIRMED`. D-044–D-054 remain
`PROPOSED / awaiting approval`; none is `IMPLEMENTED` or `TESTED`. Confirmed
future/validation boundaries are D-055–D-064.

### Incomplete Work

- D-063 authorizes the bounded Albetros 1.1 + 5517 validation only. O-017 still
  has not selected a main legacy source, final client or A/B/C strategy.
- Physical 5517 Windows launch/login/handshake/world/movement remains `NOT RUN`;
  this executor is Linux. The Windows loopback-alias/portproxy apply, local dry
  run and rollback remain the first `BLOCKED / NOT TESTED` gate before client TCP.
- No permitted writable `Server.dat` method exists for the untouched EXE. The
  file is readable/validatable, but re-signing requires the unavailable official
  private key; client modulus patching remains outside the authorized boundary.
- Albetros overall reuse rights, all third-party dependencies, clean compile-
  readiness, database/data migration and runtime behavior remain unproven.
- Drive-only 5017/5065/5095/5127/5165/5187/5290/5355/5615 labels are not locally
  hashed or inspected. CoEmu remains blocked by encrypted headers.
- Automatic detection, incident store/dashboard, Test Orchestrator/scheduler,
  six agents, Guide FAQ/log and new RBAC permissions are design only.
- O-016 and all Kernel v1/provider/package/database decisions remain outstanding;
  this evaluation neither approved nor rejected them.

### Verified Tests

- Previous recorded evidence remains 214/214 automated tests PASS, 0 failed and
  0 skipped, plus 17 older Server CLI checks. These validate only the existing
  foundations documented in `verification/RESULTS.md`.
- The 214 tests/build were **not rerun** because no code/project/package/config/
  migration was changed. No PostgreSQL, transaction, crash or migration test was
  run; all Kernel acceptance evidence remains `NOT RUN`.
- This task is documentation/static evidence only. Final documentation/manifest
  checks are recorded at handoff; no C# test result is re-dated as new evidence.
- Windows 11 scripts and physical 5517 client remain `NOT RUN`.
- Runtime ladder: physical TCP `BLOCKED / NOT RUN`; protocol handshake,
  authentication, character selection, world entry and movement `NOT TESTED`.
  The 1059/1052 findings are static matches, not passed runtime stages.
- New offline endpoint-format validation: exact 5517 EXE/DAT RSA extraction,
  strict padding, GZip and XML hierarchy checks `PASS`; official patch-5163 and
  local 6090 read-only corroboration `PASS`. These are static/file-format tests,
  not Windows, network or client-runtime tests.

### Known Problems

- Legacy sources repeatedly lose fragmented frames or ignore partial sends, use
  weak/plaintext credential paths, global mutable state, SQL/file persistence and
  old native/x86 dependencies.
- Korolos includes combat Potency effects and third/fourth Reborn NPC paths;
  Redux lacks Ninja and map payloads; CSV3 requires a client password hook and a
  missing CO2_CORE_DLL while coupling Chi into combat; Albetros includes unwanted
  Monk behavior and an incomplete persistence transition.
- No legacy source has a passing build, runtime, database, load or physical-client
  result in this project. Static `IMPLEMENTED` is not `TESTED`.
- Existing fresh blockers remain: no production composition root, persistent DB,
  world/gameplay runtime or durable central audit; the client endpoint/login codec
  and final source/client selection are unresolved.
- The exact 5517 address is a literal public IPv4 value. Client-file-preserving
  redirection therefore needs isolated OS routing/proxy state and administrator
  privileges; it has not been proven on Windows 11.

### Files Changed

Documentation only: `AGENTS.md`, `docs/CLIENT_COMPATIBILITY_MATRIX.md`,
`docs/DECISIONS.md`, `docs/PHASE_6_WINDOWS_GMTEST.md`, `docs/PROJECT_SPEC.md`,
`docs/ROADMAP.md`, `docs/STATUS.md`,
`docs/audit/CLIENT_5517_PROTOCOL_RESEARCH.md` and the mechanically updated
`SOURCE_MANIFEST.sha256`. No C#, project, package, SQL, configuration, client or
runtime-test artifact changed.

### Next Exact Action

Stop after this validation checkpoint. The smallest next operation, only after
owner approval and access to a disposable isolated Windows 11 VM, is a **no-client
network-redirection dry run**: snapshot state, assign `208.96.34.46/32` to the
loopback interface, proxy only port `9964` to `127.0.0.1:9958`, prove local
transport, then delete both rules and prove rollback. Only that PASS may authorize
re-application for the physical seed observation.

### Blocked Items

- Final server/client choice and any legacy adoption: `BLOCKED` by O-017 plus
  rights/dependency/runtime/client evidence.
- Real client path: `BLOCKED` before TCP by Windows validation of the proposed
  loopback alias/portproxy and an accessible isolated Windows 11 environment.
- Guide, incident detection, Test Orchestrator, six agents and dashboards:
  `BLOCKED` by implementation approval, durable Test realm/data/audit and O-018
  operational details.
- Item Transaction Kernel v1: still `BLOCKED` by O-016 and its exact provider/
  package/test-provisioning selection.
- All later gameplay/economy/content systems remain outside this evaluation.

### Required User Approvals

1. Approve only the isolated Windows no-client network apply/test/rollback dry run
   documented in `PHASE_6_WINDOWS_GMTEST.md`.
2. After a dry-run PASS, separately approve re-applying the same narrow rule and
   running the hash-pinned physical 5517 seed observation with sanitized evidence.
3. O-017 later selects or rejects Albetros 1.1 as the main source and selects the
   final client/strategy only after runtime, dependency, rights and safety gates.
4. Later O-018 choices: exact two daily UTC times, execution capacity/timeouts,
   durable incident/test storage, agent protocol level, dashboard technology,
   privacy/retention and root-cause/Guide publication authority.
5. O-016 and D-044–D-054 remain a separate unapproved package exactly as at
   checkpoint `efe5c54`.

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

The earlier fresh-core selection is superseded by the current `UNDER REVIEW`
foundation decision. The fresh 20-project solution remains preserved and is the
only tested foundation; Albetros 1.1 is now the proposed primary legacy candidate,
its 5518 fork is delta evidence, physical 5517 remains the primary client test
candidate and modified 5987 remains reserve. No source/client pair is final and no
new architectural implementation is authorized. Classic 5165 gameplay and
5065-style Old Jump remain unchanged.

We are closer to a real connection because the exact RSA/GZip/XML `Server.dat`
format and every configured endpoint are now read-only verified, and a narrow
client-byte-preserving Windows network redirect is specified. We are **not yet at
a real login**: the Windows redirect and rollback have not run, the client has not
run, and no credential-bearing request has been decoded or authenticated.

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
- Endpoint-format follow-up strictly decrypted the exact original `Server.dat`
  without modifying it: 11 valid RSA-2048/PKCS#1 type-1 blocks, valid GZip,
  38,819-byte XML, 109 rows. All 94 selectable endpoints use literal
  `208.96.34.46`; ports are 9959/9960/9963/9964.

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

1. **Before physical TCP:** direct file editing is cryptographically blocked and
   binary patching is prohibited. The client-byte-preserving Windows loopback
   alias/portproxy method has exact apply/verify/rollback steps but remains
   `NOT TESTED` because no isolated Windows 11 environment is attached.
2. **After the first seed:** if the client reaches the probe, the server can send
   exact type `1059` and safely prove whether reply bytes arrive. It cannot yet
   determine the request length/fields, decrypt a password, call the existing
   authentication service or encode a safe `1055` response. Consequently no
   handoff, game DH exchange, character selection or world entry is possible.

Therefore the answer to “does 5517 connect?” is **NOT TESTED**, not yes/no. A
synthetic/loopback connection passed but is not a physical-client result.

## What remains

All items below are technical gaps, not active instructions; they remain parked:

- Execute the documented no-client Windows network-redirection dry run and prove
  rollback before launching any client.
- After separate approval, run `Prepare-GMTest.ps1` on Windows 11, re-apply the
  same narrow redirect, then start the physical client manually in a
  private/host-only environment and return only sanitized evidence.
- Once reply bytes are observed, derive and independently confirm request length,
  login cipher and total `1055` response shape from deliberately non-secret test
  input; add captured/redacted vector and negative-state tests.
- Then connect the adapter to existing authentication contracts, add synthetic
  persistent account/password/attempt-limit migrations and issue one-use handoff.
- Confirm game redirect/DH before character creation/selection, Twin City,
  movement/jump and finally measured 5065 Old Jump.

## Parked gameplay-design recommendation

The corrected order recommends a **documentation-only Class Balance & Combat
Design v1 decision matrix** before any new code: roles, strengths, weaknesses,
counterplay, Archer Fly/structure behavior, shields/healing/Stigma, range/
cooldowns, Reborn-combination risks and measurement fixtures for all six classes.
Exact formulas are a later decision. This task has not started.

## Controlled endpoint validation — offline slice complete

The owner authorized this bounded validation, not implementation. Read-only format
and endpoint extraction are complete; the original client files are unchanged.
Writable-DAT configuration is cryptographically blocked under the no-binary-patch
rule. The only remaining permitted candidate is isolated Windows network
redirection, documented with rollback but still `NOT TESTED`. No client launch,
protocol adapter, source merge or gameplay work begins from this status update.
