# Classic Evolution — module ownership and dependency map

Updated 2026-11-24 after Real Game Server Foundation Iteration 2. A **logical
module** below is a single ownership boundary, not an instruction to create a new
`.csproj`. One Accounts adapter and its real-database test project were added as
the previously missing sole account persistence owner; the earlier 20 projects
remain intact.

## Actual solution graph

```text
ClassicEvolution.Server
├── Accounts ──→ Authentication ──→ Handoff
├── Authentication
├── Core
├── Gameplay
├── Handoff
├── Protocol5165
├── Operations
└── Transport

ClassicEvolution.GMTest
├── Operations
├── Protocol5517 ──→ Transport
└── Transport

AntiCheat, Core, Gameplay, Handoff, Operations, Protocol5165 and Transport
have no production-project dependency.
```

All test projects point inward to the project they test;
`Protocol5517.Tests` also references `Transport` for its loopback fixture. Static
inspection found no circular `ProjectReference` and no reference to legacy code.

## Current 22-project inventory

Recorded test counts include existing Phase 6/Iteration 1 evidence. Iteration 2
ran only Accounts/password/real-PostgreSQL, Authentication and published Server
process checks; unrelated suites were not repeated.

| Project | Current responsibility and systems | Direct project dependencies | Actual state | Ownership/overlap recommendation |
| --- | --- | --- | --- | --- |
| `ClassicEvolution.Core` | Strict project profile, candidate-client metadata and JSON loader | None | IMPLEMENTED / TESTED: 36 recorded tests | Keep deployment/profile-only; do not make `Core` a shared dumping ground or game-config owner |
| `ClassicEvolution.Gameplay` | Six classes, Taoist branch, Reborn eligibility, +9/-5 bounds, VIP eligibility, display Potency and precomputed-hit application | None | Narrow policies IMPLEMENTED / TESTED: 48 | Preserve protocol/storage independence; future stateful contexts need explicit logical owners rather than one `Gameplay` god module |
| `ClassicEvolution.AntiCheat` | Trusted-evidence case state, warning/recheck/ban decisions and snapshots | None | Policy IMPLEMENTED / TESTED: 26 | Own decisions only; detectors, durable cases, account sanctions and world action gates remain collaborators |
| `ClassicEvolution.Protocol5165` | Candidate decrypted post-handshake frame/stream research decoder | None | IMPLEMENTED / TESTED: 24 synthetic/offline tests | Keep isolated research adapter; never treat it as selected-client compatibility |
| `ClassicEvolution.Transport` | Byte connection contracts, bounded pump, socket, TCP listener/session supervisor and transport audit facts | None | Foundation IMPLEMENTED / TESTED: 25 | Own bytes/connections only; no account, packet meaning or gameplay state |
| `ClassicEvolution.Handoff` | Opaque expiring one-use auth→game ticket state | None | In-memory IMPLEMENTED / TESTED: 10 | Sole ticket-state owner; login policy and character state stay outside |
| `ClassicEvolution.Authentication` | Account lookup/password/audit ports, uniform credential result and handoff issuance | `Handoff` | Foundation IMPLEMENTED / TESTED: 10 fake-store tests plus real Accounts integration | Current concrete `HandoffTicketStore` coupling should become a narrow issuer/revoker port before real login |
| `ClassicEvolution.Accounts` | Sole PostgreSQL account/credential writer, checksummed schema migration and PBKDF2-SHA256 implementation | `Authentication` contracts; Npgsql 10.0.4 | IMPLEMENTED / REAL-DATABASE TESTED on PostgreSQL 18.7 including restart | Keep all account SQL here; Character/Item persistence and protocol parsing remain forbidden |
| `ClassicEvolution.Operations` | GMTest realm descriptor, secret references, RBAC/admin boundary and in-memory versioned integer configuration | None | Foundation IMPLEMENTED / TESTED: 22 | Acceptable at current size; keep internal control-plane owners explicit and never move gameplay semantics/data here |
| `ClassicEvolution.Protocol5517` | Confirmed seed/connect shapes and sanitized seed-observation session | `Transport` | Probe IMPLEMENTED / TESTED: 13 synthetic/loopback tests | Future packet code translates to canonical commands; it must not call repositories or mutate gameplay |
| `ClassicEvolution.Server` | Authoritative private composition root plus offline profile/rule and Protocol5165 frame/replay diagnostics | `Accounts`, `Authentication`, `Core`, `Gameplay`, `Handoff`, `Protocol5165`, `Operations`, `Transport` | Iteration 2 IMPLEMENTED / real-DB and process-level TESTED | Keep it as the single composition root; current handler is deliberately protocol-neutral and owns no auth/gameplay rule |
| `ClassicEvolution.GMTest` | Loopback-only 5517 observation host and JSONL console adapter | `Operations`, `Protocol5517`, `Transport` | Host/help recorded PASS; Windows physical client NOT RUN | Remains an evidence host, not a second game server or gameplay implementation |
| `ClassicEvolution.Core.Tests` | Profile/schema/invariant tests | `Core` | TESTED: 36 PASS recorded | Correct direct ownership |
| `ClassicEvolution.Gameplay.Tests` | Class/Reborn/cap/VIP/Potency/damage-boundary tests | `Gameplay` | TESTED: 48 PASS recorded | Policy evidence only; not combat, items or balance integration |
| `ClassicEvolution.AntiCheat.Tests` | Evidence, timing, idempotency and snapshot/restore policy | `AntiCheat` | TESTED: 26 PASS recorded | No detector/action-gate/sanction integration proof |
| `ClassicEvolution.Protocol5165.Tests` | Candidate framing/stream fixtures | `Protocol5165` | TESTED: 24 PASS recorded | Synthetic/offline only |
| `ClassicEvolution.Transport.Tests` | Pump, connection, socket and listener lifecycle/load fixtures | `Transport` | TESTED: 25 PASS recorded | Generic network evidence, not a Conquer client test |
| `ClassicEvolution.Handoff.Tests` | Issue/expiry/consume/revoke/cap behavior | `Handoff` | TESTED: 10 PASS recorded | In-memory/single-process only |
| `ClassicEvolution.Authentication.Tests` | Auth orchestration using fakes and in-memory handoff | `Authentication` | TESTED: 10 PASS recorded | Complemented by Accounts real-DB tests; attempt limiter and client adapter remain missing |
| `ClassicEvolution.Accounts.Tests` | PBKDF2 policy plus real PostgreSQL migration/save/read/restart/authentication evidence | `Accounts`, `Handoff` | TESTED: 5 unit + 3 real-database checks; database restart used separate processes | Real database evidence; not client login, Character or gameplay evidence |
| `ClassicEvolution.Operations.Tests` | Realm/secrets, RBAC/admin and configuration lifecycle | `Operations` | TESTED: 22 PASS recorded | In-memory foundation only |
| `ClassicEvolution.Protocol5517.Tests` | Seed/connect/observation plus one loopback TCP fixture | `Protocol5517`, `Transport` | TESTED: 13 PASS recorded | Not a physical-client login or compatibility test |

## Single source-of-truth ownership

| System | Single logical owner | Data owned | Required collaborators | Forbidden ownership/write path |
| --- | --- | --- | --- | --- |
| Accounts | `Accounts` | Account identity, credential record, enabled/locked state and durable account sanction projection | Authentication, VIP identity lookup, Security, persistence | Protocol, World or Admin writing account rows directly; owning VIP benefit policy |
| Authentication | existing `ClassicEvolution.Authentication` | Authentication attempt/result orchestration; no credential persistence | Accounts repository, password verifier, Handoff, audit | Client packet layouts, characters, VIP benefits or bans |
| Auth→game handoff | existing `ClassicEvolution.Handoff` | Ticket/grant lifecycle | Authentication and game-session entry | Password verification or character selection |
| Transport connection | existing `ClassicEvolution.Transport` | Socket/connection lifecycle, byte budgets and transport session ID | Protocol adapter | Account identity, character state or packet semantics |
| Protocol/crypto session | selected Windows adapter; future Browser adapter | Version-specific parsing, crypto state and capability mapping | Transport and canonical application contracts | Formulas, SQL, item moves, Reborn or rewards |
| Characters | `Characters` | Character identity, class, level/progression, Reborn count/state and persistence version | Accounts, Progression, World, Items | Socket ownership, packet IDs or direct cross-aggregate writes |
| In-world game session | `World/Session` | Active character lease/fence, presence and connection mapping | Authentication/Handoff, Characters, Transport, Security | Treating TCP reconnect/disconnect as an implicit character mutation |
| World, maps and movement | `World` | Map/instance state, position, visibility, portals and authoritative movement | Game session, Characters, Security, Combat | Client-specific layouts or item/economy mutation |
| Combat, skills and class balance | `Combat` | Targeting, skills, damage/heal/status decisions and deterministic combat facts | World, Character/Equipment snapshots, configuration, Security | Potency combat effect, packet fields or persistence implementation |
| Item catalogue | `Items/Catalogue` | Template, category, class restriction, handedness, slot and compatibility metadata | Configuration and client capability mapping | Live item ownership or transactions |
| Item identity/ownership/location | `Items & Transactions` | Every live item instance, owner, location, revision, reservation, lineage and idempotent result | Persistence/unit-of-work and durable audit/outbox | Any Bank/Trade/Event/NPC/adapter writing item rows independently |
| `ClassicEvolution.Items.Postgres` | Runtime Items & Transactions adapter: GMTest drops, pickup, inventory, equipment, warehouse and single-token trade settlement | `Gameplay.Items`, Npgsql, Characters FK; enlisted Currency Ledger | TESTED: migrations 4–6 and 8, exclusive locations, revision receipts, combined rewards, consented transfer, host recreation | Sole item writer; no production item/trade policy or full kernel |
| Inventory | `Items/Inventory` policy | Container capacity/read rules; item state remains in Items & Transactions | Characters and central item transaction | Separate inventory copy or direct DB mutation |
| Equipment and Composition | `Equipment/Composition` policy | Slot/compatibility, progress thresholds and composition intent; durable progress belongs to Items & Transactions | Item catalogue, Items & Transactions, Stage snapshot | Its own consumption ledger, client-supplied progress/caps or unapproved formulas |
| Item conversion | `Items/Transformations` policy | Scroll recipe and access-route decision; no live item state | Item catalogue, VIP/AutoHunt, World/NPC access, Items & Transactions | Direct item mutation, a separate conservation ledger or automatic fallback path |
| Banking | `Banking` | City-bank container metadata and one active bank-access lease per game session | Items & Transactions, World/NPC access, VIP | Separate VIP bank state, automatic Auto Hunt deposit or direct item writes |
| Trading and Market | `Economy/TradeMarket` | Negotiation/listing lifecycle, price, escrow intent and settlement state | Items & Transactions, Currency Ledger, audit | Independent ownership rewrite, currency write or item creation |
| Currency and economy | `Economy/CurrencyLedger` | Silver/currency balances, source/sink entries and reward budget; `PostgresSilverLedger` in existing persistence assembly is TESTED GMTest credit-only implementation (migration 7) | Items, Events, Content, configuration | Event-specific duplicate ledgers or client-calculated settlement |
| Loot and rewards | Source owner (`World/Loot`, Event, Boss or Quest) owns eligibility; `Items & Transactions` owns materialization | Unique drop/reward grant intent and settlement result | Combat/World, Economy and central item transaction | Direct inserts from monster, NPC, event or admin handlers |
| Reborn | `Progression/Reborn` policy plus `Characters` mutation | Eligibility decision in policy; count readback in Characters (migration 9), TESTED read-only plan; reset mutation not approved | Items/Economy if later approved, Stage snapshot | Duplicated thresholds in NPC/protocol/config or non-atomic side effects |
| Evolution Stages | `Progression/Evolution` | Stage definition, active stage and readiness evidence reference | Operations activation, configuration, persistence and all gated domains | Copied stage caps in upgrades, shops, events or admin handlers |
| VIP and Auto Hunt | `VIP/AutoHunt` | Entitlement for a typed `EntitlementPrincipal` (account or character, still open), benefit interpretation, time wallet and authorized automation state | Accounts identity, World, Combat, Loot/Economy, Security | Authentication granting benefits, protocol-side VIP logic, banking or anti-cheat bypass |
| PvP, PvE and Event Engine | `Event Engine` | Reusable lifecycle, registration, participant snapshot, score and settlement intent | World, Combat, Social, Economy, Security | Independent schedulers/reward code per event |
| Guilds/Teams | `Social` | Membership, roles, invitations and roster versions/snapshots | Characters and persistence | Guild War lifecycle, direct event rewards or item mutation |
| Guild Wars | Event content using Event Engine | War-specific rules/objectives only | Social roster snapshot, World, Combat, Economy | Separate scheduler, membership rules or settlement engine |
| Bosses | `Boss/Encounter` | Encounter state and contribution ledger | World, Combat, Economy, Event lifecycle where scheduled | Last-hit-only settlement or direct reward insertion |
| Quests/content | `Content/Quest` | Quest definition/state and reward intent | Characters, World, Items/Economy | Packet/SQL access or its own reward transaction path |
| Anti-cheat cases | existing `ClassicEvolution.AntiCheat` | Canonical case schema/state, trusted-evidence history and policy decision | Detectors, Persistence case adapter, Security action gates | VIP/staff exception or client-trusted verdict |
| Security effects | `Security` | Evidence provenance, detector orchestration, action-gate/sanction projection and correction workflow | AntiCheat case decision, Accounts sanction projection, World/other enforcers, audit | Owning a second case state/policy or independent bans in each domain |
| Bug reports and suggestions | `Community Workflow` under Operations control plane | Intake, evidence/status/review and manual reward approval record | Website/Admin adapter, RBAC, audit and Economy reward command | Automatic rewards or direct item/currency creation |
| Guide FAQ and unknown questions | `Content/Guide Knowledge` logical owner | Approved English question/answer versions, classification and Guide Questions Log | Admin command backend, RBAC, audit and website/NPC adapters | Generative public answers, a second support knowledge store or auto-publication |
| Automatic incident detection | `Security/Incident Detection` logical owner | Detector rule/version, evidence correlation and incident state; suspected/confirmed-cause distinction | Observability/Audit, owner-module invariant facts, Community Workflow links and Test Orchestrator | A second audit pipeline, player-report store, direct code/data repair or autonomous production mutation |
| Automated test orchestration | `Tests/Simulation` logical owner, controlled through existing Operations | Run definition, schedule, deduplication key, execution lease, expected/actual result and evidence references | Operations configuration, Admin/RBAC, isolated realm, incident trigger and protocol/domain test drivers | A second scheduler/test engine, production credentials/data or gameplay formulas |
| Six class test agents | Profiles executed by `Tests/Simulation` | Test-only account/character references, class/Reborn scenario plan and run-local state | Same protocol/application/gameplay contracts as real clients | Separate combat/movement/item logic or event-participant identity |
| Bug/Test dashboards | Website/Admin read-model adapters | Non-authoritative projections only | Incident/Test owners, central audit, RBAC | Editing incidents/runs directly or bypassing owner commands |
| Game configuration lifecycle | existing `ClassicEvolution.Operations` | Draft/version/approval/activation/rollback metadata | Domain-owned schemas/validators and persistence | Gameplay formulas or secrets |
| Durable audit | `Observability/Audit` | Common envelope, append-only record, indexes/retention/integrity | Typed facts from every owner and transactional outbox | Editable gameplay state, secrets or separate per-module stores |
| Persistence | `Persistence` | Repositories, migrations, unit-of-work, DB constraints and provider capabilities | Every state owner via ports | Gameplay decisions or vendor calls from domains |
| Backup/recovery | `Realm Operations` policy/orchestration; DB adapter owns vendor mechanics | Backup catalogue/manifests, restore runs and recovery audit | Persistence/provider, secret store, monitoring | Gameplay logic or copying Main player data into ordinary GMTest |
| Windows game client | Future selected versioned protocol adapter; 5517 remains candidate | Presentation/protocol state only | Same Authentication/World/domain services backed by the same realm database; adapter has no database access | A separate game engine or database |
| Browser game client | Future Browser protocol adapter | Presentation, transport and browser capability mapping only | Same Authentication/World/domain services backed by the same realm database; adapter has no database access | Separate combat/world/inventory/banking/event rules |
| Website/Admin | Admin/query adapters | Non-authoritative read models and command presentation | Operations RBAC/command backend and owner-module handlers | Direct SQL, arbitrary delegates or invariant bypass |
| Composition roots | future authoritative `Server`; `GMTest` remains evidence host | Wiring/lifetime only | Approved modules/adapters | Business rules or hidden persistence logic |

## Cross-owner rules

1. Owner modules expose typed commands, queries and facts; consumers never mutate
   another aggregate or repository directly.
2. A protocol/UI/NPC/admin adapter validates its envelope, then calls the same
   owner contract. Entry-point convenience never creates a second rule path.
3. Multi-owner mutations use an application settlement coordinator over one
   selected-database unit-of-work and transactional outbox. Each owner produces
   only its typed mutations; the coordinator owns no domain data and sequential
   best-effort writes are not settlement.
4. Typed producer audit events remain local, but storage, redaction, integrity,
   retention and backpressure converge in one durable audit pipeline.
5. `Core` owns fixed project/bootstrap metadata. `Operations` owns configuration
   lifecycle. Each domain owner owns semantic validation. These are not copies of
   the same configuration responsibility.
6. Logical contexts may share the current solution while small. Create or split
   a project only after the dependency graph and tests prove the need.

## Current overlap risks and required corrections

- `Authentication` currently depends on concrete `HandoffTicketStore`; introduce
  a narrow handoff issuance/revocation port before composing real login.
- Audit ports exist in Authentication, Operations, Transport and Protocol5517.
  Preserve typed facts, but do not create separate durable stores.
- Player bug reports, automatic incidents, security cases and test runs have
  different state machines but share correlation IDs and one audit pipeline. Do
  not collapse them into one mutable record or create four dashboards/stores.
- Scheduled, incident-triggered and GM-triggered tests must converge on one Test
  Orchestrator. Six class agents are data-driven profiles, not six services or a
  second game implementation.
- Distinguish transport, protocol/crypto, authenticated-account and in-world
  character sessions; a Bank access lease is a child capability, not a fifth
  identity source.
- `Gameplay` and `Operations` are correctly small today but could become catch-all
  projects. Enforce the logical boundaries above before adding stateful features.
- `AuditedAdminCommandExecutor` accepts an arbitrary delegate and stores
  correlations in memory. It must not reach mutable gameplay until commands are
  typed and idempotency/audit are durable and transactional.
- No DB/provider, item ledger, character repository, production composition root
  or Browser adapter exists. Documentation is not implementation evidence.
