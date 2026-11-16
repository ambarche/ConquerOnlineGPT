# Classic Evolution — implementation and promotion gates

Updated 2026-11-16. These gates control future work; they do not start an
implementation phase. A feature status names the highest gate actually passed.
Passing unit tests alone never means a full system or client path is `TESTED`.

## Ordered gates

| Gate | Required result | Cannot be substituted by |
| --- | --- | --- |
| G0 — Decision and contract | Owner, dependencies, typed I/O, data owner, invariants, validation, failure/security rules, open decisions and acceptance are documented/approved | Source inspiration or an implementation guess |
| G1 — Architecture | Dependency direction/single writer reviewed; no circular reference, direct repository bypass, duplicate rule or hidden adapter logic | A better project/folder name |
| G2 — Unit and contract | Boundary/negative/authorization/version/idempotency tests pass; evidence labelled accurately | Mock marketed as integration |
| G3 — Persistence | Selected real DB, migrations, constraints, unit-of-work, outbox, duplicate/concurrency and rollback tests pass | In-memory repository |
| G4 — Integration | Real owner and consumer modules compose through public contracts; critical audit and failure path verified | Calling internals in a test |
| G5 — Recovery and adversarial | Crash points, restart, stale/duplicate/replay, overload and security-negative cases pass | Happy-path reruns |
| G6 — Gameplay regression | Every confirmed affected rule/cap and cross-system fixture passes against exact config/Stage version | Unapproved formulas or values |
| G7 — Client adapter | Applicable physical Windows and/or real Browser flow passes with artifact/version evidence | Synthetic vector or loopback TCP |
| G8 — Operations | Load/soak, monitoring, online backup, restore/PITR and incident evidence pass in isolated GMTest | Presence of a backup file |
| G9 — Promotion | No failed/skipped required gate; hashes/artifacts/status saved; owner explicitly approves promotion | Automatic phase progression |

Main/public remains independently blocked even if a component passes G0–G8.

## Mandatory pre-code checklist

Every work item records in its issue/specification:

1. owner module and aggregate single writer;
2. allowed callers and dependency diagram;
3. canonical command/query/fact and stable error codes;
4. typed IDs, operation/idempotency key and expected versions;
5. repository/unit-of-work and audit/outbox boundary;
6. authorization, security, redaction and rate/resource limits;
7. configuration/Stage version behavior;
8. failure, retry, disconnect, cancellation, crash and recovery behavior;
9. named tests and evidence labels;
10. acceptance criteria and unresolved owner decisions.

Missing or contradictory fields keep G0 `BLOCKED`. Do not create a new project to
avoid resolving the contract.

## Single-source review gate

Before a new component is accepted:

- search current source/docs for the same rule or data owner;
- show that adapters/NPC/admin/background paths call one owner contract;
- reject copied values/formulas in packet handlers, scripts or UI;
- show that no module writes another module's repository;
- show no new `ProjectReference` cycle;
- justify any new project by dependency/deployment/test isolation, not naming;
- update `MODULE_OWNERSHIP.md`, `DATA_INVARIANTS.md` and decision status only when
  the boundary genuinely changes.

## Persistence and transaction gate

No Account, Character, Item, Bank, Trade, Market, Reward, Reborn or Stage mutation
passes G3 until the chosen real database proves:

- supported transaction/isolation and concurrency mechanism;
- uniqueness/foreign-key/check constraints for declared invariants;
- durable idempotency result and key/payload mismatch rejection;
- atomic domain mutation plus transactional outbox/audit coupling;
- migration forward/backward/recovery procedure;
- timeout/deadlock/cancellation rollback;
- crash before commit and after commit/before reply;
- online backup/PITR capability consistent with the recovery contract.

Provider selection, isolation level, outbox shape and RPO/RTO require owner
approval. Until then this gate is `BLOCKED`, never waived.

## Item safety gate

Before any state-changing Bank, Composition, Scroll, Trade, Market, Loot or Event
Reward code begins, the central item transaction must pass with a real selected
DB:

- unique item ID, one owner, one location and exclusive-slot constraints;
- exact owner/location/capacity/permission/version revalidation;
- concurrent exactly-one-winner move;
- idempotent duplicate and key/payload mismatch;
- atomic lineage/result/audit outbox;
- crash/restart/lost-reply recovery;
- model/property sequences preserving all `IT-*` invariants.

Each dependent feature then adds its own contract tests. It may not implement a
local shortcut while waiting for this gate. Pure catalogue classification and
contract tests may reach G0–G2 earlier, but they may not consume, move, create or
mutate a live item.

## Banking, Composition and Scroll feature gates

### Banking

Requires approved bank owner scope/capacity and passes NPC/remote-VIP equivalence,
one-lease fencing, Bank A→B transition, non-VIP/Auto-Hunt denial, entitlement
expiry, concurrent withdrawal, capacity, duplicate, disconnect and crash cases.

### Composition

Requires approved catalogue categories/compatibility and later formulas/costs.
Before those values, only classification/transaction infrastructure may be built.
Plus-Stone input must be impossible, unknown categories fail closed, target ID is
preserved and donor consumption is atomic/exact-once.

### Scroll conversion

Requires approved stack/bind/capacity semantics. It must prove exact
`10 ↔ 1` conservation for both resources, VIP/NPC route equivalence, non-VIP
remote denial, and duplicate/concurrency/crash safety. Until explicitly approved,
automatic, Auto-Hunt and bank-fallback routes fail closed; that default is not a
new gameplay reward decision.

## Configuration and Evolution gate

Before a balance editor or Stage manager is enabled:

- domain-owned typed schemas and cross-field/reference validators exist;
- one immutable active realm snapshot is durable and auditable;
- activation/rollback/consumer acknowledgement and crash recovery pass;
- every affected transaction/encounter pins a version;
- static analysis/contract tests find no duplicated fallback values;
- Stage transition uses readiness/community evidence, balance review and
  versioned community plus individual progress overviews, not time; missing or
  stale overview evidence rejects activation;
- Stage 5 is not encoded as permanent terminal, while unapproved later stages fail
  closed;
- emergency containment/migration for a bad activation is separately approved.

## Windows/Browser adapter gate

An adapter may contain transport, serialization, crypto and capability mapping
only. Contract-equivalence tests must show that Windows, Browser, NPC and Admin
entry points produce the same canonical commands/results where functionality is
shared. No adapter can pass G4 if it accesses a repository or computes gameplay.

5517 remains a test candidate. A physical hashed Windows run is required for its
G7; loopback/mock/captured-vector evidence retains its weaker label. Browser G7
waits for an approved transport/auth/session design and real Browser test.

## Backup and recovery gate

No scheduler is implemented before database selection. G8 requires the confirmed
outcomes: online consistent capture without planned game interruption,
transaction-log/point-in-time recovery, checksum/encryption, offsite
failure-domain separation and isolated restore tests. Missing/corrupt segment
tests and reconciliation must cover characters, item ownership/location,
banks/trade/market/rewards, config/audit and invalidated sessions/tickets.
Proposed 24-hour full and 3-hour incremental bounds—and the exact provider,
retention and drill cadence—do not pass this gate by themselves.

## Status and checkpoint rule

After every logical slice:

- record highest gate/evidence and all failed/not-run cases in `STATUS.md`;
- do not rerun unrelated passing suites without cause;
- run relevant tests for changed code and preserve artifacts;
- update source manifest for durable changes;
- create a Git checkpoint only when docs/code and status are consistent;
- record the first exact incomplete action and required owner approval.

## Proposed first controlled implementation — AWAITING APPROVAL

O-016 must approve or amend D-044–D-053 before code. The bounded
**Item Transaction Kernel v1** moves one pre-seeded, non-stackable item between
two slots in the same character-owned Inventory. It includes the canonical item
contract, PostgreSQL adapter/migrations and real-database tests only.

### G0 decisions that still block code

1. PostgreSQL versus the licensed SQL Server alternative; exact supported DB,
   Npgsql and migration-runner versions.
2. Existing Gameplay namespace plus isolated PostgreSQL adapter/test projects.
3. UUIDv7 identifiers, Character owner, zero-based slot registry, dynamic
   container capacity and non-stackable v1 representation.
4. `SERIALIZABLE` plus deterministic locks/revisions/constraints versus the
   lower-overhead `READ COMMITTED` alternative; three-attempt retry proposal.
5. Canonical payload encoding/hash, durable-result taxonomy, no-online-TTL rule
   and outbox/history shape.
6. Explicit forward-oriented migration/rollback policy and safe real-PostgreSQL
   test provisioning.
7. Trusted World/Session authorization/fence port while the real consumer remains
   absent.

### Kernel v1 acceptance criteria

| ID | Required observable result | Minimum truthful evidence |
| --- | --- | --- |
| ITK-AC-01 | One owner module and one public command path; provider SQL is outside domain/protocol/host code | Architecture/source review + contract tests |
| ITK-AC-02 | Clean PostgreSQL database applies immutable checksummed migrations and rejects unsupported/drifted schema | `REAL DATABASE` |
| ITK-AC-03 | One seeded live item has one UUIDv7 Item ID, Character owner and exact typed Inventory slot; invalid discriminator/slot/duplicate occupancy is DB-rejected | `REAL DATABASE` constraints |
| ITK-AC-04 | Valid A→B moves only that item within the same container; Item ID/template/owner do not change and A becomes empty/B contains exactly one item | `REAL DATABASE` |
| ITK-AC-05 | Successful move increments item revision and the one container revision exactly once | `REAL DATABASE` |
| ITK-AC-06 | Wrong actor/owner/source, stale session/fence, no-change, occupied/out-of-range destination and stale revisions cause no item/container mutation | Unit/contract plus `REAL DATABASE` |
| ITK-AC-07 | Item mutation, durable result, immutable history and one `ItemMoved/v1` outbox fact commit in one transaction or are all absent | Failure-injected `REAL DATABASE` |
| ITK-AC-08 | Same Realm/Operation ID and identical canonical payload returns the field-equivalent original result after sequential, concurrent and restart replay | `REAL DATABASE`; restart evidence |
| ITK-AC-09 | Same operation key with different semantic payload/type/actor rejects without mutation or information leak | Contract + `REAL DATABASE` |
| ITK-AC-10 | Two commands moving one item to different destinations produce exactly one valid winner | Independent-connection concurrency |
| ITK-AC-11 | Two items targeting one exclusive slot produce exactly one valid winner | Independent-connection concurrency |
| ITK-AC-12 | Approved serialization/deadlock/lock conflicts retry the entire transaction with the same operation, within deadline and at most three total attempts | Forced provider-error integration |
| ITK-AC-13 | Cancellation, timeout, exhausted retry and dependency failure leave no partial/cached-success state; ambiguous commit uses same-key lookup | `REAL DATABASE` fault tests |
| ITK-AC-14 | Child-process termination at every pre-commit failpoint exposes complete pre-state only | `REAL MULTI-PROCESS` |
| ITK-AC-15 | Termination immediately after commit/before reply plus service restart returns the committed result once, with one history/outbox fact | `REAL MULTI-PROCESS` |
| ITK-AC-16 | Migration upgrade preserves IDs/locations/revisions/results/outbox; documented compatible rollback/forward-repair/restore path is exercised | `REAL DATABASE` migration/recovery |
| ITK-AC-17 | Audit/outbox payload is attributed, versioned and redacted; status claims only row commit, not delivery | Security review + DB assertions |
| ITK-AC-18 | Source manifest, schema/package hashes, test artifacts, exact DB version and all not-run/failed cases are recorded in `STATUS.md` | Checkpoint review |
| ITK-AC-19 | No Bank/VIP Bank, Equipment, Composition, Scroll, Trade, Market, Loot, Reward, currency, stack/split/merge/swap, item-creation or client-adapter code exists in the slice | Diff/dependency review |

### Truthful completion label

The isolated kernel can reach G0–G3. Component concurrency/crash tests are
recorded separately as `REAL DATABASE`/`REAL MULTI-PROCESS`; they do not allow the
ordered feature status to skip G4. G4/G5 system integration remains `BLOCKED` on
a real Inventory consumer and World/Session authorization/fence composition. Do
not report “G0–G5 passed” from a test harness or fake session port.

D-054 (character-owned city banks and ephemeral bank lease) is a separate
approval and does not add Banking code to this slice.
