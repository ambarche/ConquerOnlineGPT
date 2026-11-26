# Classic Evolution — system contracts

Updated 2026-11-16. Status: architecture contracts are **CONFIRMED direction**
where they restate direct owner requirements; database/provider mechanics and all
open gameplay values remain `PROPOSED` or `UNDER REVIEW`. The authoritative
loopback transport bootstrap and persistent PostgreSQL Accounts credential store
are implemented. Authentication is composed without a packet adapter; character,
world, item and gameplay runtimes described here remain unimplemented.

Canonical-document roles prevent drift: `PROJECT_SPEC.md` and `DECISIONS.md`
hold approved product rules and decision status; this file defines canonical
interaction behavior; `DATA_INVARIANTS.md` defines machine-enforced state;
`TEST_STRATEGY.md` defines evidence scenarios; and `IMPLEMENTATION_GATES.md`
defines promotion criteria.

## Contract required for every future feature

Before code starts, its specification must name:

| Field | Required answer |
| --- | --- |
| Owner module | The only module allowed to decide the rule and mutate its aggregate |
| Dependencies | Narrow owner contracts it may call; never another module's repository |
| Inputs/outputs | Typed command/query/fact and stable result/reason codes |
| Data ownership | Aggregate, identifiers, persistence version and single writer |
| Validation | Identity, permission, state, capacity/range, config/stage and expected versions |
| Failure handling | No-op/rollback/retry/idempotent replay and crash boundaries |
| Security | Trust boundary, rate/size limits, redaction and audit requirement |
| Tests | Unit, contract, real integration/concurrency/duplicate/crash evidence as applicable |
| Acceptance | Exact observable gate and strongest valid evidence label |

A missing answer leaves the feature `BLOCKED`; a packet handler, NPC script,
browser route or admin button is never a substitute for an owner contract.

## Canonical interaction model

```text
Windows binary adapter ─┐
                        ├─→ canonical command/query ─→ owner module
Browser adapter ────────┘                              │
NPC/Admin/Event trigger ────────────────────────┘
                                                   ↓
                                    unit-of-work + outbox/audit
                                                   ↓
                                  canonical result and domain facts
```

Every mutation envelope must carry a unique `OperationId`/idempotency key, realm,
authenticated actor/account/character/game-session identifiers as applicable,
correlation and causation IDs, expected aggregate versions, active configuration
and Stage versions, deadline/cancellation context, and a bounded typed payload.
Reusing an operation ID with a different payload is rejected. A duplicate with
the same payload returns the original durable result.

Queries never mutate. Domain facts describe committed outcomes; they do not ask
another module to redo the decision. Protocol DTOs, database rows and domain
commands are separate types.

## Session contract

| Layer | Owner | Lifetime and authority |
| --- | --- | --- |
| Transport connection | `Transport` | Socket/byte lifecycle only; remote address is evidence, not player identity |
| Protocol/crypto session | Versioned adapter | Framing/crypto/state machine and client capabilities |
| Authenticated account/handoff | `Authentication` + `Handoff` | Verified account and one-use entry grant; no character/world mutation |
| In-world game session | `World/Session` | Fenced active character presence and authoritative gameplay command source |
| Bank access lease | `Banking` | Child of one valid game session; never identity or persistence authority |

Disconnect closes connection/protocol state and child leases. It does not undo a
committed transaction or silently alter a character. Reconnect must obtain a new
valid mapping/lease and stale session commands fail.

## Core owner-contract summary

| Contract | Owner | Input → output | Validation/failure/security | Acceptance evidence |
| --- | --- | --- | --- | --- |
| Account authentication | Authentication orchestrates; Accounts owns credential state | Normalized credential attempt → uniform auth result/one-use handoff | Rate/lock policy, constant-shape failure, no secret logs; dependency failure returns unavailable | Real password store/algorithm, persistent lockout, negative/replay tests and selected-client adapter |
| Character command | Characters | Authenticated game-session command + expected character version → new version/facts | Active fenced session, permissions, invariants; stale/duplicate fails without overwrite | Real-DB save, concurrency, disconnect/crash/restart tests |
| Movement | World | Session, map, origin/destination/action → authoritative position/correction | Map/collision/range/cadence and security gates; invalid move is rejected/corrected | Two-client world test; measured Old Jump separately |
| Combat/skill | Combat | World/character/equipment snapshots + skill intent → deterministic combat facts | Target/range/cooldown/resources/config; no client damage | Approved formulas plus deterministic regression and authoritative integration fixtures |
| Reborn | Progression policy + Characters mutation | Character/version/chosen class/operation → one committed Reborn result | Confirmed thresholds/max/free choice and active Stage; all side effects atomic | Duplicate/concurrency/crash/restart and unchanged-on-failure tests |
| Stage transition | Progression/Evolution; Operations is the authorized control-plane adapter | Approved readiness evidence, target definition/version, actor/reason → one stage transition | Community progress and balance readiness; never elapsed time alone | Durable concurrent/idempotent activation, audit/restart and all-consumer cap tests |
| Event settlement | Event Engine | Participant snapshot/score/contribution/unique settlement ID → settlement intents/results | Legitimate-player gate, account/session/abuse checks, approved reward budget | Restart, duplicate, insufficient-participant and atomic reward tests |
| Security case/effect | AntiCheat decision + Security persistence/effects | Trusted evidence → policy decision → action-gate/account projection | No weak-signal ban, no VIP/staff bypass, correction audited | Detector calibration, durable case/action/account integration and false-positive tests |
| Community workflow | Community Workflow/Operations | Report/suggestion evidence and review commands → status/manual reward intent | RBAC, reproduction/testing requirements and no auto reward | Durable audit/idempotency, permission and manual settlement tests |

## Player-language and Guide contract

Every player-facing string/content version is English and attributed to its owner
module. Protocol adapters carry identifiers or approved content; they do not own a
second translation catalogue. Imported NPC/quest/item/event text fails promotion
when English review is missing.

`Content/Guide Knowledge` accepts a normalized player question and returns either
an approved, versioned English FAQ answer or `NoApprovedAnswer`. The latter writes
one deduplicated Guide Question record with realm, safe player/context reference,
classification state and audit correlation; it never invokes free-form public
generation. Admin review/classification/answer approval uses the existing command
backend and RBAC. AI assistance may cluster, classify and draft privately, but an
authorized human must publish a new version.

## Automatic incident contract

`Security/Incident Detection` consumes redacted structured telemetry, traces,
audit/domain invariant facts and explicit detector results. It opens or correlates
an incident only with verifiable evidence and records:

`IncidentId`, detected system, affected classes, suspected root cause, optional
confirmed root cause, reproduction steps, test environment, expected result,
actual result, reproduction count, log/evidence references, potentially affected
modules, regression-test reference and incident status.

Allowed reproduction states are `REPRODUCED`, `INTERMITTENT`, `NOT_REPRODUCED`
and `BLOCKED`. `NOT_REPRODUCED` never becomes `FIXED`. Root cause remains
`SUSPECTED` until an authorized review with evidence marks it `CONFIRMED`. The
detector may request a Test Orchestrator run, but cannot change production code,
database, character/item/currency state or publish a fix verdict. Player-submitted
bug reports remain in Community Workflow and may link to an incident; neither
duplicates the other.

## Test Orchestrator and automated-player contract

One `Tests/Simulation` Test Orchestrator owns scheduled, incident-triggered and
GM-triggered runs. Its command contains a unique RunRequestId, realm, trigger type,
scenario/version, selected class profiles, expected results, evidence plan,
deduplication key, deadline and requester/correlation data. Identical active work
shares/rejects one lease rather than starting uncontrolled parallel copies.

- The configured default is two sessions per day; exact UTC times remain open.
- Six base profiles cover Trojan, Warrior, Archer, Water Taoist, Fire Taoist and
  Ninja. Reborn/PvP matrices use additional explicit profiles rather than changing
  the six identities silently.
- Common failures are checked across all six profiles; class-specific failures use
  the relevant class rules; PvP uses approved inter-class combinations.
- Agents drive the same protocol/application/gameplay contracts as real players.
  They never implement combat, movement, items, Reborn or rewards themselves.
- Runs execute only against an isolated Test Server database/config/account set.
  Test agents/items/currency/transactions never mutate Main and never satisfy
  event legitimate-player requirements.
- Every result records simulation, integration, real database, protocol-agent or
  physical Windows-client evidence truthfully. Server protocol automation never
  counts as a physical-client result.

Authorized GM commands for all classes, one class, incident replay, current status
and last results call this same contract and require realm-scoped permissions and
audit. Production telemetry may trigger a request, but destructive reproduction
always targets the isolated Test realm.

## Central item ownership and transaction contract

`Items & Transactions` is the sole writer of live item identity, owner and
location. Inventory, Bank, Equipment, Trade, Market, Loot, Composition, Scrolls,
Quests, Bosses, Events, Auto Hunt and Admin all call this same boundary.
`Economy/CurrencyLedger` remains the sole currency writer. A multi-owner
application settlement coordinator may coordinate both owners through one
unit-of-work, but it owns neither aggregate and neither owner writes the other's
records.

### Minimum persisted model

- server-issued globally unique `ItemId` for every live item instance;
- versioned `ItemTemplateId`/catalogue classification;
- exactly one `OwnerPrincipal` and one discriminated `ItemLocation`;
- item revision, container revision, reservation/escrow state and bind metadata;
- immutable creation/consumption cause, lineage and tombstone;
- durable `OperationId`, payload hash, result and critical audit/outbox fact.

Candidate typed locations are `Inventory(character,slot)`,
`Equipment(character,slot)`, `CityBank(bankOwner,cityBank,slot)`,
`TradeEscrow(trade,side)`, `MarketEscrow(listing)`, `Ground(map,drop)` and
`RewardEscrow(grant)`. This list and ground/reward ownership semantics are
`UNDER REVIEW`; no module may invent an unregistered string location.

### Atomic mutation flow

1. Resolve an existing idempotency result; reject key/payload mismatch.
2. Authenticate actor and validate active game session/feature permission.
3. Lock or compare-and-swap affected item and container records in a deterministic
   order. For money-bearing settlement, the Currency owner supplies its typed
   balance mutation and locking requirements to the same unit-of-work.
4. Revalidate existence, owner, exact location, reservation, expected revisions,
   capacity, compatibility, active configuration/Stage and security gates.
5. For an item-only operation, commit item/lineage changes, idempotent result and
   critical audit/outbox facts. For a multi-owner settlement, the coordinator
   commits the item-owner and currency-owner mutations with the same result and
   outbox in one selected-database transaction.
6. Return the durable result. A lost reply is recovered by operation-status query
   or retry with the same key, never a new operation ID.

Validation/stale state changes nothing. A database error/deadlock/cancellation
rolls back all effects. Crash before commit exposes no change; crash after commit
before reply returns the same outcome on retry. Disconnect never leaves a partial
transfer. Critical outbox/audit failure is fail-closed.

## Item Transaction Kernel v1 — PROPOSED, NOT AUTHORIZED

This is the bounded implementation contract awaiting O-016 approval. It proves
one operation only: move one existing live, non-stackable item from its exact
source slot to an empty destination slot inside the same character-owned
Inventory container. Test setup may seed that item directly; no production item
creation/grant API is part of v1.

Explicit exclusions are owner change, cross-container movement, stacking,
split/merge/swap, consumption/transformation, currency, Equipment, Bank/VIP Bank,
Composition, Scroll, Trade, Market, Loot, Reward, protocol/NPC/browser/admin
adapters and gameplay formulas. Unknown owner/location kinds fail closed.

### Proposed technology and dependency boundary

- PostgreSQL 18 is the production-intent engine; exact patch and compatible
  locked package versions must be verified before code.
- The critical write path uses one long-lived `NpgsqlDataSource`, parameterized
  Npgsql commands and an explicit short transaction. No EF change tracking,
  Dapper-only abstraction, ambient `TransactionScope` or distributed transaction
  may create another item write path.
- Provider-neutral item types/application contracts stay under the existing
  `ClassicEvolution.Gameplay.Items` namespace. A PostgreSQL adapter project and
  its real-database test project are the only proposed physical additions, because
  the external provider dependency and destructive test lifecycle require
  isolation. No separate Items domain or migration-only service is proposed.
- The adapter implements the Items-owned port; Persistence owns SQL, migrations,
  unit-of-work and provider error mapping. Server, Operations and protocol code
  receive no repository/SQL access.

### Proposed identifiers and persisted model

`ItemId`, `ContainerId`, `OperationId` and outbox/event IDs are typed,
server-issued UUIDv7 values stored as PostgreSQL `uuid`. UUID timestamp bits are
never trusted as audit/order time; database/server trusted timestamps are stored
separately. `ItemId` has a global unique/primary constraint as required by IT-01.
Container, operation and outbox access also uses realm-scoped composite
constraints so a valid UUID from another realm grants no authority.

Minimum tables and responsibilities:

| Table | Required v1 state and constraints |
| --- | --- |
| `item_containers` | Realm/container identity; `Inventory` kind; Character owner; positive capacity; monotonic revision; no cascade deletion |
| `item_container_slots` | Pre-created zero-based valid slots; FK to container; the rows define capacity-valid locations |
| `item_instances` | Globally unique Item ID plus Realm ID, opaque template, matching Character owner, `Inventory(container,slot)`, live lifecycle and monotonic revision |
| `item_operation_results` | `(RealmId, OperationId)`, command/schema version, canonical SHA-256, trusted actor/session references and bounded durable terminal result |
| `item_history` | Immutable before/after location, revisions, actor/cause and operation attribution for committed item mutations |
| `audit_outbox` | Immutable redacted `ItemMoved/v1` fact plus mutable dispatch metadata; unique realm/operation/event ordinal |

Composite foreign keys make a live item's realm/container/owner match the
container. A foreign key to the slot registry proves the slot exists. A unique
live `(RealmId, LocationKind, ContainerId, Slot)` index prevents two items in one
slot. `ON DELETE RESTRICT` prevents silent deletion. v1 registers only Character
owner, Inventory location and one-item-per-row behavior; adding another kind is a
reviewed contract/schema migration, not a free enum value.

### Canonical command and result

`MoveInventoryItemV1` contains:

- realm and versioned command schema;
- trusted authenticated account, active Character, game-session ID/fence and
  authorization-port result;
- operation, correlation and optional causation IDs;
- item and Inventory container IDs;
- exact expected source slot and requested destination slot;
- expected item and container revisions;
- bounded deadline/cancellation context.

The actor/owner/session context comes from a trusted application boundary, never
from a raw client packet. The canonical SHA-256 covers only versioned semantic
fields (realm, actor/Character, action, item/container, slots and expected
revisions); correlation, deadline and transport metadata cannot change the
meaning of an existing operation.

A committed success returns the unchanged Item ID/template/owner, old and new
locations, new item/container revisions, operation ID and outbox fact ID. The
same key/payload returns that original result; replay metadata may be added but
does not replace the result. Stable reasons distinguish no-change, unavailable
source, occupied/out-of-range destination, stale item/container revision,
forbidden/session-stale, payload mismatch, transient dependency failure and an
internal invariant incident without exposing another player's item or DB detail.

Source equals destination and occupied destination are deterministic no-mutation
results; there is no implicit swap. Item revision and the single Inventory
container revision each advance exactly once on a successful A→B move.

### Proposed transaction, concurrency and idempotency algorithm

1. Validate bounded shape and trusted session/fence before item admission.
2. Canonicalize the semantic command and calculate SHA-256.
3. Begin one PostgreSQL `SERIALIZABLE` transaction.
4. Insert/reserve `(RealmId, OperationId)` inside that transaction. Same key and
   hash with a terminal result returns it; a different hash/type/actor rejects.
   No independently committed `InProgress` row exists.
5. Acquire locks in one global order: operation row, affected container rows
   sorted by realm/container, then item rows sorted by Item ID. The v1 container
   is locked only once. `SKIP LOCKED` is forbidden for gameplay mutation.
6. Revalidate authorization, owner, exact source, live state, revisions, valid
   empty destination and constraints after locks.
7. Update the same item row, increment item/container revisions, then write the
   durable result, immutable history and one outbox fact.
8. Commit once, then reply.

Deterministic domain outcomes may be durable results; malformed/unauthenticated
pre-admission traffic and transient infrastructure failures are not cached as a
successful terminal mutation. Retry the whole transaction with the identical
Operation ID/payload, at most three total attempts and within the original
deadline, only for approved serialization/deadlock/lock-conflict states. A lost
connection with ambiguous commit first queries the operation ledger; it never
creates a new Operation ID automatically.

Crash before commit removes mutation/result/history/outbox together. Crash after
commit but before reply is resolved by same-key lookup/retry. v1 proves only that
the audit outbox row committed; dispatcher delivery and durable audit-sink
acknowledgement remain later scope. Operation keys have no online TTL in v1;
future archival must retain a compact key/hash/result tombstone.

### Proposed migrations and rollback boundary

Schema changes are immutable numbered SQL files with stored checksums and one
schema-history owner. An explicit least-privilege migration runner obtains a
deployment/advisory lock; public Game Server startup never auto-migrates. Runtime,
migration, backup and restore identities are separate. Destructive evolution uses
expand → backfill → switch → later contract. Rollback means a schema-compatible
application rollback, reviewed forward repair or tested restore/PITR, never an
assumed destructive down migration. GMTest and Main use the same artifact but
never the same database/data.

The exact PostgreSQL/Npgsql/migration-runner versions, real-test provisioning and
session-authorization port remain approval/check prerequisites. Until approved,
this section is design evidence only and no G0 implementation gate has passed.

## City-bank contract — CONFIRMED rules

Owner: `Banking` for access/container policy; `Items & Transactions` for every
deposit/withdrawal.

- Each city has a distinct `CityBankId` and persistent bank container.
- A local Banker NPC and remote VIP access address the same selected city-bank
  identity and state; there is no second VIP store or merged global bank.
- Valid VIP1–VIP3 entitlement permits remote access from anywhere. The local NPC
  path additionally validates current city, NPC and proximity server-side.
- Exactly one bank-access lease may be open per in-world game session. Opening a
  different city bank atomically fences/closes the old lease.
- Deposit and withdrawal are explicit manual player commands. Auto Hunt cannot
  open a bank or invoke deposit/withdrawal, and there is no automatic storage.
- Every command rechecks entitlement/access lease, ownership, exact location,
  expected versions and source/destination capacity inside the transaction.
- Disconnect closes the lease; completed transfers remain committed. Commands
  from an old/closed lease fail without mutation.

Outputs are a new bank/container version plus item transaction result. Required
tests cover NPC/remote state equivalence, Bank A→B fencing, stale leases, VIP
expiry, non-VIP remote denial, Auto Hunt denial, concurrent withdrawals, capacity,
disconnect/crash and idempotent retry.

`UNDER REVIEW`: per-account versus per-character bank owner, city IDs/capacities,
multi-session policy, item restrictions/fees and remote city-selection UI.

D-054 preparation recommendation (`PROPOSED`, no Banking authorization): use
`CityBankKey(RealmId, CharacterId, CityBankId)`. The item remains owned by that
Character and only its location changes between Inventory and the selected city
bank. `BankLeaseId` is an ephemeral child of `GameSessionId + session fence` and
records Character, city bank, Local-NPC/Remote-VIP route, entitlement/config
version, issue/expiry and lease revision. World/Session closes it on disconnect,
session replacement or restart; opening Bank B fences Bank A. Durable bank/item
state survives, but the lease never restores automatically. Every operation
revalidates the current session/lease; local access also rechecks city/NPC
proximity and remote access rechecks VIP. Account-wide ownership remains the
alternative because it intentionally creates a cross-character transfer path.

## Equipment Composition contract — CONFIRMED boundary

D-069 permits Plus Stones and same-type compatible equipment as composition inputs.
The central item transaction consumes each input once and persists target progress;
advancement occurs only at an approved threshold and within active stage caps.
No material points, threshold table, cost, overflow rule or donor count is approved here.
D-071: create Plus Stones only through approved event settlement, using the
active stage's versioned reward definition; never in hunting drops. D-072:
Minus levels 0/1/3/5/7 only; -1 from eligible Reborn, Super Tortoise Gem or rare
applicable equipment hunting; -3/-5 gem or rare weapon-only hunting (-5 rarest);
-7 gem-only. All creation and mutation paths check the active stage and source.

The versioned item catalogue must classify `EquipmentCategory`, exact
`EquipmentType/Family`, allowed class set/class restriction, `Handedness`
(`OneHanded`, `TwoHanded`, `NotWeapon`), `SupportsComposition` and a stable
`CompatibilityGroup`.

- Armor, Helmet, Headband and every other class-specific category require the
  same class restriction and same equipment type.
- A one-handed target accepts only an approved compatible one-handed donor; a
  two-handed target accepts only an approved compatible two-handed donor.
- Unknown/unclassified categories fail closed.
- Input contains actor/session, target `ItemId`, donor IDs, `OperationId`,
  expected item/container versions and config/Stage versions.
- Validate distinct live items, ownership/location, no escrow/reservation,
  catalogue compatibility and current/final caps.
- On success the target keeps its `ItemId`; donors are consumed exactly once and
  target mutation, lineage, result and audit commit atomically. Failure consumes
  nothing; a duplicate returns the original result.

`UNDER REVIEW`: exact weapon families (including Bow, Backsword, Shield/off-hand
and Ninja weapons), non-class-specific gear, later-client slots/talismans, whether
equipped items are eligible, bind-state result, donors, formulas, costs and
success/failure behavior.

## Scroll conversion contract — CONFIRMED rules

Owner: `Items/Transformations` for recipe/access policy;
`Items & Transactions` for all consumption/materialization. One canonical
command supports both presentation paths:

- Meteor Scroll creation consumes exactly 10 Meteors; dismantling consumes one
  Meteor Scroll and returns exactly 10 Meteors.
- DragonBall Scroll creation consumes exactly 10 DragonBalls; dismantling
  consumes one DragonBall Scroll and returns exactly 10 DragonBalls.
- VIP1–VIP3 may create/dismantle by right-click from anywhere. A non-VIP uses the
  same functions through the Market NPC. Adapter/NPC code only maps the request.
- Inputs, outputs, lineage, idempotent result and audit commit through the central
  item transaction. No output goes automatically to a bank.
- Capacity and exact available quantity are checked inside the transaction.
  Insufficient quantity/capacity or stale/concurrent state consumes nothing.
- Only the approved manual VIP right-click and Market-NPC paths are available.
  Automatic/Auto Hunt invocation and bank fallback fail closed unless the owner
  explicitly approves another route; this is an architecture/security default,
  not a newly confirmed gameplay reward rule.

`UNDER REVIEW`: stack/unit representation, explicit versus deterministic input
selection, bind propagation, decompression slot allocation, fees/cooldowns and
exact client packets/UI. Conservation and exact-once settlement are not optional.

## Trade, Market, Loot and reward settlement

- Trade owns negotiation; items enter typed escrow. Final acceptance asks the
  settlement coordinator to commit typed Item-owner and Currency-owner mutations
  atomically. Cancel returns location without changing owner.
- Market owns listing/price/expiry. Buy versus cancel is serialized; purchase
  coordinates an atomic item owner/location change with Currency-owner balance
  entries; Market writes neither repository directly.
- Loot owns eligibility and emits a unique `DropGrantId`; central item logic
  materializes it once. Pickup versus expiry is serialized.
- Event/Boss/Quest/Admin produces a unique reward/grant intent and never inserts
  an item or currency directly. Full-inventory behavior (reject, reward escrow or
  a future approved delivery path) is `UNDER REVIEW`; silent loss is forbidden.

## Windows and Browser game-client contract

```text
Windows client → future selected native protocol adapter ─┐
                                                   ├→ one authoritative Game Server
Browser client → future browser protocol adapter ────────┘   → one World and realm database

Admin website → Operations/admin API (separate trust boundary)
```

Both game clients submit the same canonical application commands and consume the
same server-owned results/read models. Combat, movement, inventory, banking,
trade, events, Reborn and Stage rules run only on the Game Server. Adapters own
transport/serialization/crypto/capability mapping, never repositories or formulas.
Browser caches are non-authoritative and unsupported client capability may hide
or reject presentation, never select alternate gameplay. Browser transport,
authentication/session policy and supported parity are `UNDER REVIEW`; no Browser
client is implemented. 5517 remains a Windows test candidate, not a final choice.

## Gameplay configuration and Evolution contract

`Operations` owns draft/version/approval/activation/rollback orchestration. Each
domain owner defines its typed schema and semantic validator. Progression/
Evolution is the sole writer of active Stage state; Operations only submits the
authenticated, authorized activation command. Runtime domains consume one
immutable active realm snapshot; no packet, NPC, event or admin UI contains a
fallback copy.

Every setting has a stable key, type, unit, scope, schema version, owner, bounds,
reload class and description. Activation follows `Draft → Validated →
Simulated/Previewed → Approved → GMTest staged → Activated`. Rollback creates
a new version; it does not reverse completed transactions. Encounters, events,
spawns and transactions pin one configuration version at their defined boundary
and never mix versions mid-operation. Secrets are not game configuration.

Evolution uses stable ordered stage IDs, not an enum assumed to end at 5. A
transition requires approved community-progress and balance-readiness evidence,
a balance review, versioned community and individual progress overviews, target
definition/version, actor/reason and idempotency key. It is atomic, versioned and
audited; elapsed time alone—or missing/stale review evidence—cannot activate it.
Emergency freeze or rollback after valid player progression needs a separately
approved containment/migration policy. Exact Stage values and readiness
thresholds remain open.

## Backup and recovery capability contract

No database engine or scheduler is selected/implemented. Required outcomes are
transactionally consistent online backup without planned game interruption,
transaction-log/point-in-time recovery, an encrypted/checksummed copy in a
separate failure domain, and repeatable clean-host restore tests. The chosen
provider must prove the mechanisms that deliver them.

Proposed defaults, pending provider/RPO/RTO approval:

- online full/base backup at most every 24 hours;
- online incremental/differential backup at most every 3 hours;
- the exact transaction-log/WAL/binlog archive frequency;
- the offsite provider/account/region and immutability/retention mechanics;
- the restore-drill cadence in an isolated, non-public recovery environment.

The recovery set includes gameplay data, config versions, audit/outbox,
schema/migration version and backup manifest. It excludes plaintext secrets and
ephemeral sessions/handoff tickets; restored sessions/tokens are invalidated.
Restore acceptance checks manifests, schema, item ownership/location, bank/
market/trade/reward reconciliation, config/audit continuity, point-in-time target
and sample character load before any attributed promotion. Main and GMTest backup
sets/credentials remain isolated.

Database engine/provider, RPO/RTO, meaning of incremental, log frequency,
retention, offsite provider/region, encryption-key custody, restore cadence and
high-availability topology remain `UNDER REVIEW`.
