# Classic Evolution — modular architecture

The authoritative target is Classic 5165 **gameplay** with 5065-style Old Jump.
The client/wire version is selected independently; available 5517 is the
owner-approved primary test candidate while Albetros 5518 remains a source
reference and modified 5987 remains the reserve candidate.
Gameplay rules stay outside packet handlers so an adapter cannot silently change
progression, combat policy or sanctions.

Actual `ProjectReference` graph (not a target diagram):

```text
ClassicEvolution.Server (authoritative transport bootstrap + offline diagnostics)
├── ClassicEvolution.Accounts
├── ClassicEvolution.Authentication
├── ClassicEvolution.Core
├── ClassicEvolution.Gameplay
├── ClassicEvolution.Handoff
├── ClassicEvolution.Protocol5165
├── ClassicEvolution.Operations
└── ClassicEvolution.Transport

ClassicEvolution.Accounts ──→ ClassicEvolution.Authentication ──→ ClassicEvolution.Handoff

ClassicEvolution.GMTest (loopback-only observation host)
├── ClassicEvolution.Operations
├── ClassicEvolution.Protocol5517 ──→ ClassicEvolution.Transport
└── ClassicEvolution.Transport

ClassicEvolution.Authentication ──→ ClassicEvolution.Handoff

Leaf production projects:
AntiCheat, Core, Gameplay, Handoff, Operations, Protocol5165, Transport
```

The 12 production and 10 test projects form a directed acyclic graph. There is no
current circular dependency and no persistent cross-owner mutation because no
Character, World or Item runtime exists. `Server` now composes the sole Accounts
PostgreSQL adapter, Authentication/Handoff, Core, Operations and Transport for one
private loopback bootstrap; it still does **not** compose AntiCheat or a selected
protocol adapter. The complete 22-project table is `MODULE_OWNERSHIP.md`.

The fresh solution has no dependency on an archived project, executable, DLL,
native OpenSSL build, database dump, launcher or client asset. The SDK and NuGet
resolution are locked, Release builds treat warnings as errors, and synthetic
protocol fixtures are explicitly labelled as synthetic.

Logical modules in the target architecture are ownership boundaries, not an
automatic request for more projects. Keep the current projects until dependency,
deployment or independent-test pressure justifies a split. Namespaces/folders do
not solve ownership; single writers and contracts do.

## Implemented boundaries

`Core` validates the `classic-5165` gameplay profile, optional candidate client
version, pending Old Jump status and the fact that compatibility is unverified.
Recording a candidate version does not select or implement its adapter.

`Gameplay` contains pure, protocol-independent rules for the six final classes,
level-40 Taoist specialization, two Reborn eligibility thresholds and free class
choice, Plus 0..9, damage-reduction magnitude 0..5, VIP 1..3 Auto Hunt eligibility,
and display potency. The hit-application API cannot accept potency. It does not
invent a level reset, maximum player level, combat formula or Auto Hunt loop.

`AntiCheat` is a deterministic per-account state machine. Only a trusted host
boundary may submit confirmed evidence. Its case state and snapshot retain the
evidence history and original five-minute deadline, it treats duplicates
idempotently, requires a fresh check after reconnect/restart, and has no API for
VIP/staff bypass. It produces decisions; durable case persistence, real
detection, action interception and ban delivery are not implemented yet.

`Protocol5165` implements one observed candidate envelope: little-endian uint16
declared length, uint16 type, payload and eight opaque trailer bytes. It is for
already decrypted post-handshake bytes. Authentication, redirect, DH/key exchange,
crypto and gameplay message schemas remain separate and unimplemented. The 4096
default cap is a local diagnostic limit, not a claimed protocol maximum.

`Protocol5517` implements the physical-client/static-confirmed 8-byte type `1059`
seed encoder and a strict parser for the already-decrypted 28-byte type `1052`
body. Its session handler sends only the seed, zeroes receive buffers, records
only byte counts/outcomes and closes at 4096 bytes, EOF or timeout. It deliberately
does not parse, retain or log the credential-bearing reply and does not call the
authentication boundary because the login request layout is unresolved.

`GMTest` is a separate host using the existing strict realm loader and TCP session
supervisor. It hard-codes loopback binding, conservative limits and sanitized
JSONL output. It has no public bind option, credential resolution, database,
client launcher, auth response, redirect or game listener. This preserves the
modular architecture while collecting the first evidence needed for a real
adapter.

`Server` is the authoritative composition root. Iteration 1 strictly loads its
packaged project profile and private GMTest realm before binding the existing
`TcpSessionServer` to loopback. Its protocol-neutral bootstrap handler immediately
closes accepted connections without reading or writing packet bytes. Published
process smoke evidence covers installation-root config, real bind/connect, early
SIGINT through `StopAsync`, listener closure, unsafe/public config rejection and
port collision. This is server-process infrastructure, not login or gameplay.

Iteration 2 resolves the existing realm-scoped environment secret, applies one
checksummed PostgreSQL Accounts migration before TCP bind, and composes the
existing Authentication/Handoff service with a PBKDF2 verifier. Accounts owns
credential rows and is the only SQL writer. The protocol-neutral handler still
does not parse or authenticate a client packet.

`Transport` defines protocol-neutral async connection/byte-handler interfaces.
Its bounded pump accepts arbitrary inbound chunking, handles partial outbound
writes, owns queued bytes, serializes whole sends and faults closed after I/O or
handler failure. `SocketTransportConnection` owns an already-connected stream
socket. `TcpSessionServer` binds a real endpoint, accepts sessions, enforces
global/per-address concurrency, per-operation and per-session byte limits,
receive/send deadlines, overload rejection and bounded graceful shutdown. Real
loopback tests cover split input, EOF, idle timeout, overload, byte-budget
termination, 32 concurrent short clients and shutdown drain. It deliberately has
no Conquer packet/crypto knowledge and is not a public realm. It is now composed
into the authoritative Server bootstrap; packet-count/state limits and reconnect
orchestration still wait for a selected adapter.

`Handoff` issues opaque 256-bit random URL-safe tokens into a thread-safe,
single-process store. Tickets are case-sensitive, expire after 30 seconds by
default, are consumed at most once, have a bounded outstanding count and can be
revoked by exact account ID. Restart deliberately drops them. Redirect packet
mapping and distributed persistence are not implemented. Injectable token/time
providers exist for deterministic tests; production composition must retain the
cryptographic generator.

`Authentication` defines account lookup, password verification and typed audit
ports. It uses bounded normalized input and a fixed dummy-hash verification for a
missing account, returns the same public invalid-credential result for account
policy failures, never puts passwords/hashes in audit events, issues the one-use
handoff on success and revokes it if success auditing fails or is cancelled. No
password algorithm, persistent account adapter, attempt limiter or client password
packet is selected.

`Operations` strictly loads only a non-public `gmtest`/Development descriptor
with an allowlist, isolated resource names and an
`env:CLASSIC_EVOLUTION_GMTEST_*` credential reference. Secrets are resolved at
runtime without storing them in JSON. Realm-scoped RBAC is deny-by-default with
explicit registered permissions. The shared admin command executor validates,
authorizes, correlates and audits denied/duplicate/accepted/succeeded/failed
outcomes. Versioned game configuration uses validated immutable snapshots,
optimistic activation, restart-required gates and rollback-as-a-new-version.
These are in-memory tested foundations: no database, remote panel, durable audit
sink, deployment or Main descriptor exists.

## Source/core direction — UNDER REVIEW

The reviewed fresh code remains preserved and is the only tested foundation, but
it is no longer declared the finally selected main core. No legacy source is yet
complete, tested, policy-compatible and clearly licensed for wholesale adoption.
The current recommendation is a controlled Albetros 1.1 + physical 5517 bake-off
while the fresh contracts/transport/auth/operations layer remains intact. This is
an evaluation boundary, not permission to merge two gameplay engines.

Useful evidence roles are:

- Redux: world/repository/task/NPC boundary ideas; lacks Ninja and has transport,
  persistence and license issues.
- Albetros 1.1/5518: primary legacy reuse candidate and delta reference because
  of broad systems and closer 5517 lineage; global coupling, native dependencies,
  unwanted systems, unsafe paths and patch/license uncertainty remain.
- Impulse/Korolos: 5165-family packet and six-class/Reborn comparisons; layouts
  and version claims still need a real client.
- CSV3: component/registration ideas under explicit GPLv3 obligations; incomplete
  external source and client-hook login prevent clean adoption.
- ConquerServer v2/V3, Exodus, CoFuture and the teaching source: historical
  behavior and defect evidence only, except where a specific notice permits reuse.

If Albetros passes rights, dependency, protocol and bounded runtime gates, owner
approval will select which modules remain authoritative. If it fails, verified
behavior may be transferred through current contracts without deleting the fresh
work. No packet is shared merely because its numeric ID matches another source.
Message ID, direction, length, offsets, field widths, trailer, crypto state and
client evidence form one versioned contract.

## Planned runtime boundaries

Add runtime components only when their contracts and evidence are concrete:

1. Extend the evidence-bounded 5517 adapter with captured auth request/response,
   then handshake/crypto and message codecs. Candidate adapters must pass the
   same gameplay-domain tests; observation is not authentication.
2. Persistent account/password adapter and redirect mapping around the implemented
   authentication/handoff contracts, followed by a distributed design if needed.
3. Durable structured audit/redaction, GMTest database migrations and synthetic
   account store behind the implemented realm/secret contracts.
4. World/map ownership, authoritative movement/collision and measured Old Jump.
5. Transactional repositories for accounts, characters, items and quest state.
6. Declarative content modules for NPCs, quests, rewards and garment access.
7. Trusted anti-cheat detector adapters plus atomic checkpoint/effect delivery.

The first parked technical dependency remains a capture-driven 5517 login/game
adapter and synthetic persistent account edge, followed by character/world state.
It is **not an active or authorized phase** during the gameplay-design pause. The
owner has approved 5517 first and 5987 reserve, but actual 5517 Windows 11 evidence
is still missing. Gameplay design gates and technical delivery are now separated
in `ROADMAP.md`; see `VALIDATION_5165.md` for client acceptance gates.

## Target bounded contexts

These are architecture boundaries, not claims that the modules exist today.

| Context | Responsibility | Must not own |
| --- | --- | --- |
| Accounts | Account identity, credential record, enabled/locked state and durable sanction projection | Client packets, character/world/item state or VIP benefit policy |
| Authentication/Handoff | Credential verification orchestration and one-use entry grant | Account persistence, game packets or character/world state |
| Protocol adapters | Versioned codecs, handshake/crypto state, packet mapping | Gameplay formulas, repositories, event rewards |
| Characters | Identity, class, level/progression and Reborn application | Socket sessions or SQL strings |
| World/Session | Fenced character presence, maps, instances, visibility, movement/collision/portals | TCP lifetime as character authority or client-specific bytes |
| Combat | Targeting, skills, damage/heal/status decisions | Potency combat effect, persistence implementation |
| Items & Transactions | Unique item identity, one owner/location, containers, reservations, lineage and atomic/idempotent mutation | Feature-specific Bank/Event/NPC copies of item state |
| Equipment/Composition | Slot and compatibility policy using same-type equipment, Plus Stones, and persistent per-item progress under active Stage limits | Independent item consumption, formulas/costs not approved |
| Banking | Per-city bank access and one bank lease per game session | A VIP shadow/global bank or direct item writes |
| Economy/Trade/Market | Currency ledger, negotiation/listing/escrow and atomic settlement intent | Independent item ownership or client-calculated settlement |
| Progression | Reborn policy/application coordination and Evolution Stage capability/readiness | Copied thresholds/caps in NPC, event or adapter code |
| Persistence | Unit-of-work, migrations, constraints, concurrency, outbox and provider/backup capabilities | Gameplay decisions or direct protocol calls |
| Event Engine | Lifecycle, registration, instances, scores, settlement, audit/admin | Per-event hardcoded network handling |
| Boss Engine | Encounter lifecycle and contribution ledger | Last-hit-only reward ownership |
| Guilds/Teams | Membership, roles, roster snapshots and shared objectives | Event scheduler internals |
| Security | Evidence provenance, detector adapters, action-gate/sanction projection and correction orchestration | Reimplementing AntiCheat case policy/state, VIP/staff exceptions or client verdicts |
| VIP/Auto Hunt | Typed entitlement principal, benefit interpretation, server-side time wallet and authorized automation policy | Direct PvP power, account identity or anti-cheat bypass |
| Content | Declarative NPCs, quests, monsters, drops and stage requirements | Arbitrary infrastructure access |
| Community Workflow | Bug/suggestion intake, evidence/review and manual reward approval | Automatic or direct item/currency rewards |
| Windows/Browser game adapters | Different presentation/protocol paths to the same Game Server, World and realm database | Separate gameplay engines or repositories |
| Website/Admin | Non-authoritative read models and audited commands through application APIs | Browser game-client trust or direct database mutation |
| RBAC/Admin Commands | Realm-scoped permissions, typed commands, preview/idempotency/audit | Hidden-menu trust, arbitrary SQL/shell/filesystem access |
| Game Configuration | Immutable typed versions, validation, activation and rollback | Secrets or mutation of compiled gameplay invariants |
| Observability/Audit | Categorized redacted events, integrity, queries and alerts | Passwords, tokens, crypto keys or unscoped PM access |
| Realm Operations/Recovery | GMTest/Main isolation, backup schedule/policy, restore orchestration and promotion gates | Vendor DB mechanics in domains or automatic test-to-production changes |
| Tests/Simulation | Domain, protocol vectors, lifecycle, economy and load evidence | Production credentials or historical user data |

## Dependency rules

Domain modules depend only on explicit contracts and value types. Protocol,
socket, database, website and admin are adapters at the outside. Event content
uses the Event/Boss/Reward contracts; it does not create independent schedulers or
economy writes. Composition occurs in hosts, never through global static kernels.

Every externally initiated mutation carries validated identity, authorization,
idempotency/audit metadata and cancellation/deadline context. Persistence of an
item/reward/sanction is atomic with its durable audit decision where required.

No module mutates another module's aggregate/repository. Multi-owner settlement
uses one database unit-of-work plus transactional outbox, not sequential
best-effort calls. Typed producer audit facts remain domain-specific, while one
durable adapter owns redaction, integrity, retention, query and backpressure.

Four session layers stay distinct: Transport owns the connection; a protocol
adapter owns framing/crypto; Authentication/Handoff owns account entry; World owns
the fenced in-world character session. A city-bank lease is a child of the game
session. Disconnect cannot become an implicit character/item mutation.

Admin interfaces submit the same command envelope to one server-side backend.
RBAC is deny-by-default and realm-scoped. Configuration activation swaps immutable
validated snapshots and records the effective version in relevant gameplay logs.
GMTest and future Main share code/schema only—not databases, secrets, live config,
tokens, queues, caches or staff grants. Main remains inactive by policy.

## Authoritative client topology

```text
Windows client → future selected versioned adapter ─┐
                                            ├→ same application/domain services
Browser client → future Browser adapter ────────┘  → same World and realm database

Admin website → separate Operations command/read-model API
```

Combat, Movement, Inventory, Banking, Trade, Events, Reborn and Evolution are
always server-authoritative. The Browser path is a future protocol/presentation
adapter, not a second server. 5517 remains a candidate only. Browser transport,
authentication and feature parity remain open and no Browser code exists.

## Critical transaction and configuration boundaries

One `Items & Transactions` owner must control all live item creation, movement,
reservation, consumption and transformation for Inventory, Bank, Equipment,
Composition, Trade, Market, Loot, Scrolls and Rewards when those systems are
implemented. Feature modules decide eligibility/policy, then submit one canonical
operation. Unique item ID, one owner/location, expected revisions, permission/
capacity, idempotency, lineage and critical audit/outbox must commit in the same
database transaction. Detailed contracts and invariants are in
`SYSTEM_CONTRACTS.md` and `DATA_INVARIANTS.md`.

`Operations` owns configuration lifecycle; each domain owns schema meaning and
semantic validation. Runtime consumes one immutable versioned realm snapshot.
Long-running transactions/encounters pin a version; rollback creates a new
version. Evolution is an audited capability transition driven by community
progress and balance readiness, never a fixed-time switch. Stage IDs cannot assume
that Stage 5 is permanently terminal.

No database/provider is selected. Online backup without planned gameplay
interruption, transaction-log/point-in-time recovery capability, offsite copies
and restore drills are required outcomes. Full within 24 hours and incremental/
differential within 3 hours are proposed scheduling bounds pending provider,
RPO/RTO, retention and recovery-mechanics approval. No backup scheduler is
implemented.

## Event and progression architecture

The P0 Event Engine is one reusable lifecycle: schedule → register → snapshot →
run → settle → audit/cleanup. PvP, Guild, Boss and PvE modules provide rules and
score/contribution events. Rewards go through the same transactional economy
boundary. Evolution Stage policy must become a server-side capability gate
consulted by upgrade, Reborn, drop, quest, event, shop and admin paths; no UI-only
enforcement is acceptable.

See `MODULE_OWNERSHIP.md`, `SYSTEM_CONTRACTS.md`, `DATA_INVARIANTS.md`,
`TEST_STRATEGY.md`, `IMPLEMENTATION_GATES.md`, `GAMEPLAY_BALANCE.md`,
`COMMUNITY_GOVERNANCE.md`, `EVENT_IDEA_BACKLOG.md`, `EVOLUTION_STAGES.md`,
`ECONOMY_DESIGN.md` and `ROADMAP.md`. Admin, configuration, RBAC, logging,
security and realm details live in their named documents. Proposed contracts do
not expand the implemented module list.
