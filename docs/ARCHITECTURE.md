# Classic Evolution — modular architecture

The authoritative target is Classic 5165 **gameplay** with 5065-style Old Jump.
The client/wire version is selected independently; available 5517 is the
owner-approved primary test candidate while Albetros 5518 remains a source
reference and modified 5987 remains the reserve candidate.
Gameplay rules stay outside packet handlers so an adapter cannot silently change
progression, combat policy or sanctions.

```text
ClassicEvolution.Server (currently offline composition and diagnostics)
  ├── ClassicEvolution.Core
  │     strict project profile and candidate-client metadata
  ├── ClassicEvolution.Gameplay
  │     classes, Taoist specialization, Reborn, item limits, VIP and potency boundary
  ├── ClassicEvolution.AntiCheat
  │     trusted-evidence policy, warning/block/recheck/ban decisions and snapshots
  ├── ClassicEvolution.Protocol5165
  │     bounded candidate post-handshake frame decoder (research adapter only)
  └── ClassicEvolution.Protocol5517
        confirmed seed/connect shapes plus sanitized seed observation session

Independent infrastructure contracts (not wired into the Server yet)
  ├── ClassicEvolution.Transport
  │     bounded pump, connected Socket, TCP listener/session supervision and limits
  ├── ClassicEvolution.Handoff
  │     opaque, expiring, one-use auth-to-game tickets in a single-process store
  ├── ClassicEvolution.Authentication
  │     protocol-neutral account/password/audit boundary and handoff issue
  └── ClassicEvolution.Operations
        strict GMTest descriptor, secret refs, RBAC/admin audit and versioned config

ClassicEvolution.GMTest (loopback-only Phase 6 observation host)
  └── Transport + Operations + Protocol5517; no authentication or client launch
```

The fresh solution has no dependency on an archived project, executable, DLL,
native OpenSSL build, database dump, launcher or client asset. The SDK and NuGet
resolution are locked, Release builds treat warnings as errors, and synthetic
protocol fixtures are explicitly labelled as synthetic.

## Implemented boundaries

`Core` validates the `classic-5165` gameplay profile, optional candidate client
version, pending Old Jump status and the fact that compatibility is unverified.
Recording candidate 5518 does not select or implement a 5518 adapter.

`Gameplay` contains pure, protocol-independent rules for the six final classes,
level-40 Taoist specialization, two Reborn eligibility thresholds and free class
choice, Plus 0..9, damage-reduction magnitude 0..5, VIP 1..3 Auto Hunt eligibility,
and display potency. The hit-application API cannot accept potency. It does not
invent a level reset, maximum player level, combat formula or Auto Hunt loop.

`AntiCheat` is a deterministic per-account state machine. Only a trusted host
boundary may submit confirmed evidence. It persists evidence history and the
original five-minute deadline, treats duplicates idempotently, requires a fresh
check after reconnect/restart, and has no API for VIP/staff bypass. It produces
decisions; real detection, atomic storage, action interception and ban delivery
are not implemented yet.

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

`Transport` defines protocol-neutral async connection/byte-handler interfaces.
Its bounded pump accepts arbitrary inbound chunking, handles partial outbound
writes, owns queued bytes, serializes whole sends and faults closed after I/O or
handler failure. `SocketTransportConnection` owns an already-connected stream
socket. `TcpSessionServer` binds a real endpoint, accepts sessions, enforces
global/per-address concurrency, per-operation and per-session byte limits,
receive/send deadlines, overload rejection and bounded graceful shutdown. Real
loopback tests cover split input, EOF, idle timeout, overload, byte-budget
termination, 32 concurrent short clients and shutdown drain. It deliberately has
no Conquer packet/crypto knowledge, is not composed into `Server`, and is not a
public realm. Packet-count/state limits and reconnect orchestration wait for a
selected adapter.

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

## Selected direction from the source audit

The reviewed fresh code remains the main core. No legacy source is both complete,
tested, policy-compatible and clearly licensed for wholesale adoption. Useful
references are kept narrow:

- Redux: world/repository/task/NPC boundary ideas; lacks Ninja and has transport,
  persistence and license issues.
- Albetros 1.1/5518: Core/Login/Game/Encryption separation and broader systems;
  global coupling, native dependencies and patch/license uncertainty remain.
- Impulse/Korolos: 5165-family packet and six-class/Reborn comparisons; layouts
  and version claims still need a real client.
- CSV3: component/registration ideas under explicit GPLv3 obligations; incomplete
  external source and client-hook login prevent clean adoption.
- ConquerServer v2/V3, Exodus, CoFuture and the teaching source: historical
  behavior and defect evidence only, except where a specific notice permits reuse.

No packet is shared merely because its numeric ID matches another source.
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
| Authentication | Account lookup, password verification, attempt policy/audit, handoff issue | Game packets, character/world state |
| Protocol adapters | Versioned codecs, handshake/crypto state, packet mapping | Gameplay formulas, repositories, event rewards |
| Characters | Identity, class, level/progression and Reborn application | Socket sessions or SQL strings |
| World | Maps, instances, sessions, visibility, movement/collision/portals | Client-specific byte layouts |
| Combat | Targeting, skills, damage/heal/status decisions | Potency combat effect, persistence implementation |
| Equipment/Inventory | Ownership, slots, item transactions, upgrade policy | Direct DB writes from packet handlers |
| Persistence | Unit-of-work, migrations, optimistic/transactional writes, backup contracts | Gameplay policy decisions |
| Event Engine | Lifecycle, registration, instances, scores, settlement, audit/admin | Per-event hardcoded network handling |
| Boss Engine | Encounter lifecycle and contribution ledger | Last-hit-only reward ownership |
| Guilds/Teams | Membership, roles, roster snapshots and shared objectives | Event scheduler internals |
| Security | Trusted evidence, action gates, sanctions, audit/correction workflow | VIP/staff exceptions or client-trusted verdicts |
| VIP/Auto Hunt | Entitlement and server-side time wallet; authorized automation policy | Direct PvP power or anti-cheat bypass |
| Content | Declarative NPCs, quests, monsters, drops and stage requirements | Arbitrary infrastructure access |
| Website/Admin | Read models and audited commands through application APIs | Direct mutation of game/database internals |
| RBAC/Admin Commands | Realm-scoped permissions, typed commands, preview/idempotency/audit | Hidden-menu trust, arbitrary SQL/shell/filesystem access |
| Game Configuration | Immutable typed versions, validation, activation and rollback | Secrets or mutation of compiled gameplay invariants |
| Observability/Audit | Categorized redacted events, integrity, queries and alerts | Passwords, tokens, crypto keys or unscoped PM access |
| Realm Operations | GMTest/Main resource and credential isolation, promotion gates | Shared write paths or automatic test-to-production changes |
| Tests/Simulation | Domain, protocol vectors, lifecycle, economy and load evidence | Production credentials or historical user data |

## Dependency rules

Domain modules depend only on explicit contracts and value types. Protocol,
socket, database, website and admin are adapters at the outside. Event content
uses the Event/Boss/Reward contracts; it does not create independent schedulers or
economy writes. Composition occurs in hosts, never through global static kernels.

Every externally initiated mutation carries validated identity, authorization,
idempotency/audit metadata and cancellation/deadline context. Persistence of an
item/reward/sanction is atomic with its durable audit decision where required.

Admin interfaces submit the same command envelope to one server-side backend.
RBAC is deny-by-default and realm-scoped. Configuration activation swaps immutable
validated snapshots and records the effective version in relevant gameplay logs.
GMTest and future Main share code/schema only—not databases, secrets, live config,
tokens, queues, caches or staff grants. Main remains inactive by policy.

## Event and progression architecture

The P0 Event Engine is one reusable lifecycle: schedule → register → snapshot →
run → settle → audit/cleanup. PvP, Guild, Boss and PvE modules provide rules and
score/contribution events. Rewards go through the same transactional economy
boundary. Evolution Stage policy is a server-side capability gate consulted by
upgrade, Reborn, drop, quest, event, shop and admin paths; no UI-only enforcement.

See `GAMEPLAY_BALANCE.md`, `COMMUNITY_GOVERNANCE.md`,
`EVENT_IDEA_BACKLOG.md`, `EVOLUTION_STAGES.md`, `ECONOMY_DESIGN.md` and
`ROADMAP.md`. Admin, configuration, RBAC, logging, security and realm details live
in their named documents. Proposed content does not expand the implemented module
list.
