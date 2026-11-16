# Classic Evolution — system contracts

Updated 2026-11-16. Status: architecture contracts are **CONFIRMED direction**
where they restate direct owner requirements; database/provider mechanics and all
open gameplay values remain `PROPOSED` or `UNDER REVIEW`. No runtime described
here is implemented.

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

## Equipment Composition contract — CONFIRMED boundary

Plus Stones do not exist and are never accepted as a template or command input.
Composition consumes compatible equipment through the central item transaction.
No formula, cost, success chance or donor count is approved here.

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
