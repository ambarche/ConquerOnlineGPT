# Classic Evolution — test strategy

Updated 2026-11-16. Goal: prevent regressions and critical production failures;
not promise zero bugs. The last recorded run remains 214/214 automated tests on
Linux. This documentation-only task did not rerun it.

## Evidence labels

Every result records its strongest truthful evidence class:

- `UNIT / IN-MEMORY`
- `FAKE DEPENDENCY`
- `SYNTHETIC VECTOR`
- `SIMULATION / AUTOMATED TEST AGENT`
- `CAPTURED CONTRACT VECTOR`
- `LOOPBACK TCP`
- `REAL DATABASE`
- `REAL MULTI-PROCESS`
- `PHYSICAL WINDOWS CLIENT`
- `BROWSER CLIENT`
- `RESTORE DRILL`

A fake repository is not a database test. Loopback is not a real client. One
captured vector proves only that vector/state. `BLOCKED`, `NOT RUN`, failed or
skipped required evidence cannot pass a gate.

## Current verified boundary

| Area | Existing recorded evidence | Still missing |
| --- | --- | --- |
| Core | 36 strict profile/schema/invariant tests | Durable typed gameplay configuration and recovery |
| Gameplay | 48 class/Reborn eligibility, +9/-5, VIP eligibility, Potency and precomputed-hit tests | Character mutation, formulas, items, banks, composition, scrolls and economy |
| Anti-cheat | 26 pure case/time/idempotency/snapshot tests | Detectors, durable cases, action gates, sanctions and corrections |
| Protocol5165 | 24 synthetic/offline framing tests | Selected-client compatibility |
| Transport | 25 pump/socket/listener loopback/limit/load fixtures | Packet-state limits, reconnect soak, sustained load and physical client |
| Handoff | 10 in-memory issue/expiry/consume/revoke/cap tests | Durable/restart/distributed replay |
| Authentication | 10 orchestration tests using fakes/in-memory handoff | Real password store/algorithm, DB lockout/rate and adapter |
| Operations | 22 in-memory realm/RBAC/admin/config/audit tests | Durable stores, typed domain schemas, recovery and remote UI |
| Protocol5517 | 13 synthetic/static-shape/loopback observation tests | Auth/crypto/redirect/world and physical client |
| Hosts | Server had 17 earlier CLI checks; GMTest `--help` ran | Full composition, Windows and real-client tests |
| Database/recovery/browser | None | All provider transaction, crash/restore/PITR and Browser evidence |

The existing 214 tests remain valid for those exact boundaries only.

## Future Test Orchestrator acceptance — DESIGN ONLY

One orchestrator must demonstrate all of the following before scheduled or GM
testing is called operational:

- two configurable daily sessions execute once each across all six base class
  profiles, with explicit expected results and evidence manifests;
- missed/late/duplicate scheduler delivery cannot create concurrent identical
  runs; leases recover after timeout/crash without hiding an incomplete run;
- authorized GM all-class, single-class and incident-replay commands use the same
  queue/runner and are audited; non-Test realm and unauthorized calls fail;
- incident-triggered reproduction links the run and evidence back to one Incident
  ID and reports `REPRODUCED`, `INTERMITTENT`, `NOT_REPRODUCED` or `BLOCKED`;
- common scenarios compare all six classes, class-specific scenarios select the
  correct profiles, PvP uses declared combinations and Reborn uses separate
  versioned profiles;
- test identities, characters, items, currency and transactions remain in the
  isolated Test database and are excluded from event-participant counts;
- no test agent contains independent gameplay formulas; contract-equivalence
  tests show commands reach the same authoritative server path;
- result labels distinguish simulation, loopback, real database/multi-process and
  physical Windows client. `NOT REPRODUCED` and `FIXED` are never equivalent.

Automatic incident detection also needs detector false-positive/duplicate-event,
evidence redaction, suspected-versus-confirmed root-cause, affected-module link,
dashboard authorization and production-read/Test-write boundary tests. The Guide
needs approved-answer-only, unknown-question logging, deduplication, English
content, RBAC publication and no-auto-publish tests.

## Required test types

| Type | Minimum purpose |
| --- | --- |
| Unit | Pure invariants, state transitions, ranges, failure results and deterministic policy |
| Integration | Real composed modules and actual external dependency whenever that label is claimed |
| Contract | Owner/consumer DTO, stable error semantics, schema/version compatibility and protocol vectors |
| Database transaction | Selected real engine, migrations, constraints, isolation, atomicity and outbox |
| Concurrency | Simultaneous commands over the same account/character/item/bank/listing/config version |
| Duplicate request | Same operation ID before, during and after completion/restart |
| Crash/recovery | Failure before commit, after commit/before reply, process restart and dependency loss |
| Network | Split/coalesced/malformed/state-invalid packets, deadlines, quotas, reconnect, storms and soak |
| Gameplay regression | Every confirmed rule and affected cross-system deterministic fixture by config version |
| Client compatibility | Exact hashed physical Windows client and later real Browser flow; mocks cannot substitute |
| Backup/restore | Online backup, offsite integrity, full/incremental/log replay and isolated restore/PITR |

Use deterministic clock/RNG where required, synthetic GMTest identities, isolated
data and no production secrets. Record code/config/schema/client hashes,
preconditions, expected/actual result and artifacts. Coverage percentage cannot
replace named invariant/failure scenarios. A flaky retry is not a PASS policy.

## Item ownership and duplication matrix

Every Inventory, Bank, Equipment, Trade, Market, Loot, Composition, Scroll and
Reward entry point must prove:

- unique item ID and exactly one owner/location after every success;
- failed permission/ownership/location/capacity/stage/compatibility validation
  changes nothing;
- concurrent moves of the same item have exactly one valid winner;
- stale item/container versions reject without overwriting;
- duplicate operation ID returns the same result and never repeats creation,
  consumption or currency movement;
- DB timeout/deadlock/cancellation rolls back the entire unit-of-work;
- crash after commit/before reply is safely recoverable;
- owner-produced item/currency mutations, idempotency result and audit outbox
  commit atomically through one settlement unit-of-work;
- randomized/model-based operation sequences preserve `DATA_INVARIANTS.md`;
- protocol/NPC/admin/browser adapters map to the same owner contract.

Real selected-database evidence is mandatory before duplication safety can be
called integrated or crash-safe.

## Item Transaction Kernel v1 real-database profile — PROPOSED

If O-016 is approved, the suite uses an isolated PostgreSQL 18 database with the
same schema/migrations and Npgsql write path as the target. Provisioning may be a
disposable container/service or a dedicated environment connection, but the
harness must reject Main/non-test database names, create unique test state and
remove only its validated target. Missing PostgreSQL leaves these tests `BLOCKED`;
SQLite, EF in-memory and fakes cannot substitute.

### Schema and migration evidence

- a clean database migrates from zero and records immutable version/checksum;
- unsupported schema version and modified applied migration fail closed;
- interrupted/concurrent migration follows the chosen runner's recovery/lock
  contract;
- real PK/FK/check/unique constraints reject mixed realm/owner/location,
  nonexistent slots, duplicate Item IDs, duplicate occupied slots and duplicate
  operation/outbox identities;
- a frozen prior schema/data fixture upgrades without changing item IDs,
  locations, revisions, payload hashes, results or outbox continuity;
- the documented compatible-binary rollback, forward repair or isolated restore
  procedure is exercised; an untested destructive down script is not rollback.

### Transaction and idempotency evidence

- valid A→B moves one seeded item, preserves template/owner/Item ID, empties A,
  fills B and increments item/container revisions once;
- wrong actor/owner/source, source=destination, occupied/out-of-range destination
  and stale item/container revision leave state unchanged;
- item mutation, durable operation result, immutable history and one outbox fact
  are all present or all absent when failures are injected at each write step;
- sequential, simultaneous and post-process-restart duplicates with the same key/
  payload return the field-equivalent original result and create no second move,
  history row or outbox fact;
- same key with a different semantic payload always rejects without mutation;
- cancellation, timeout, retry exhaustion and dependency loss do not cache a
  false successful/terminal mutation; ambiguous commit is resolved by same-key
  lookup.

### Concurrency and crash evidence

- independent connections race one item toward two destinations: exactly one
  valid winner;
- two items race for one destination: exactly one valid winner;
- concurrent service processes submit the same operation: one durable result and
  outbox fact;
- opposing/randomized moves preserve live-item count, one owner/location per item
  and exclusive slots while serialization/deadlock retries remain bounded;
- a disposable child process is terminated before update, after update, after
  result, after outbox and immediately after commit/before reply. Every pre-commit
  point exposes complete pre-state; post-commit retry exposes complete post-state
  once;
- temporary database restart/connection loss never produces partial state.

Concurrent tasks using a real database are labelled `REAL DATABASE`; actual
separate worker processes are `REAL MULTI-PROCESS`. A thrown exception alone is
not process-crash proof. The v1 suite may prove an outbox row, not audit delivery,
unless a real dispatcher/idempotent sink is separately included.

### Gate/evidence limit

Kernel v1 targets G0–G3 plus separately labelled component recovery/adversarial
evidence. It does **not** claim ordered G4/G5 system acceptance until a real
Inventory application consumer and World/Session authorization/fence integration
use the public contract. A test harness or fake session port is disclosed and
cannot substitute for that integration.

## Character save and session matrix

- only the active fenced game session may save/mutate;
- stale character version cannot overwrite newer state;
- disconnect/reconnect and lost reply do not repeat committed operations;
- crash yields complete pre-state or post-state, never partial fields;
- migrations round-trip all approved character data;
- map/position, progression, Inventory/Equipment and Reborn obey their declared
  transaction boundaries;
- restart/restore loads the last committed state and invalidates stale sessions.

## VIP city-bank matrix

- every city has a distinct bank identity/container;
- VIP can select every approved city bank from any location while addressing that
  concrete city's container;
- a non-VIP can successfully use the local Banker NPC for the current city;
- local Banker NPC and remote VIP access observe the same city bank/version;
- only one bank lease is active per game session;
- opening Bank B fences Bank A; stale Bank A commands fail;
- non-VIP remote access fails; NPC access enforces city/NPC/proximity;
- entitlement expiry/revocation, disconnect and reconnect are safe;
- deposit/withdrawal are manual, atomic and capacity/ownership validated;
- Auto Hunt cannot open/use a bank;
- concurrent NPC/VIP requests and duplicate/crash retry cannot duplicate or lose
  an item.

## Equipment Composition matrix

- the same catalogue classifier is used by every entry point;
- Plus-Stone templates/commands are absent or rejected;
- class-specific Armor/Helmet/Headband/approved categories require same class and
  type;
- one-handed and two-handed categories never cross;
- unknown/ambiguous compatibility fails closed;
- target identity survives, each donor is consumed once and audit/lineage is
  atomic;
- same donor in concurrent requests applies to at most one target;
- duplicate/crash retry cannot apply twice;
- formulas/cost assertions remain `BLOCKED` until approved.

## Scroll conversion matrix

- `10 Meteors → Meteor Scroll → 10 Meteors` conserves exact quantity;
- `10 DragonBalls → DragonBall Scroll → 10 DragonBalls` conserves quantity;
- VIP right-click and Market NPC produce the same canonical command/result;
- VIP right-click successfully creates and dismantles both Scroll types without
  Market/NPC proximity from representative approved world locations;
- a non-VIP successfully creates and dismantles both Scroll types through the
  Market NPC path;
- non-VIP remote/right-click is denied;
- insufficient quantity/capacity, stale inventory and concurrent conversion
  consume/create nothing;
- duplicate operation and crash before/after commit settle exactly once;
- every currently unapproved Auto Hunt, automatic or bank-fallback route fails
  closed; this is an architecture default pending any explicit future decision;
- stack/slot/bind behavior stays blocked until approved, but conservation does not.

## Reborn and Evolution matrix

- Reborn applies once under duplicates/concurrency and failed Reborn changes
  nothing;
- two-Reborn maximum, exact current thresholds, free class choice and +9/-5 hard
  guard survive restart and every admin/import path;
- reset/inheritance behavior is tested only after approval;
- all upgrade/drop/reward/shop/NPC/admin consumers use the same active Stage and
  configuration snapshot;
- concurrent/duplicate Stage activation produces one versioned transition;
- readiness/community evidence, balance review and versioned community plus
  individual progress overviews are required; missing/stale overview or time
  alone fails;
- activation/recovery is audited, restart-safe and does not wipe characters;
- exact Stage numbers/rewards remain outside tests until approved.

## Configuration, adapters and recovery

- typed schema/property/referential/cross-field validation and duplicate-key scans;
- optimistic activation, consumer acknowledgement, crash/restart and rollback as
  a new version;
- a long-running operation never mixes configuration versions;
- Windows and Browser adapters pass contract-equivalence fixtures for the same
  canonical commands; neither accesses repositories;
- selected-client physical login→world→movement and negative cases use exact
  artifact hashes; loopback/mock results keep their weaker labels;
- backups are tested for online consistency, checksum/corruption, missing
  increment/log segment, point-in-time selection and isolated clean restore;
- restore reconciliation checks characters, unique items/locations, city banks,
  trade/market/rewards, config/audit continuity and invalidated sessions/tickets.

## Security/regression backlog

- password hashing/upgrade, persistent lockout/rate and auth timing/enumeration;
- packet state-machine fuzzing and malformed-input budgets;
- durable RBAC/config/audit authorization, tamper and backpressure recovery;
- SQL parameterization/repository authorization after DB selection;
- item/currency overflow, race, replay and conservation;
- admin invariant-bypass and direct repository-access attempts;
- secret/log/backup redaction scanning across failures;
- anti-cheat false-positive, lag and legitimate Auto Hunt calibration;
- Browser origin/CSRF/session/WebSocket limits after adapter design;
- sustained soak, disconnect storms, DB unavailability and graceful restart;
- full restore/PITR and incident-response exercises.

Detailed promotion requirements are in `IMPLEMENTATION_GATES.md`.
