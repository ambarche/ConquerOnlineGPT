# Classic Evolution — decision register

Updated 2026-12-10. This register prevents a proposal, implementation detail or
legacy-source claim from becoming a gameplay decision by accident.

Status meanings:

- `CONFIRMED`: directly approved requirement or project constraint.
- `PROPOSED`: designed option awaiting approval.
- `UNDER REVIEW`: evidence/options exist, final choice not made.
- `IMPLEMENTED`: code exists; this does not imply it was executed.
- `TESTED`: stated automated/integration evidence passed.
- `BLOCKED`: cannot proceed without missing evidence, access or decision.

## Register

| ID | Decision | Status | Evidence / consequence |
| --- | --- | --- | --- |
| D-001 | Classic 5165 gameplay and atmosphere; 5165-style Jump | CONFIRMED | Owner correction 2026-11-25 supersedes the earlier 5065 jump target. Client/wire remains independent; 5165 jump constants still need measurement |
| D-002 | Six classes, Taoist level 40 branch, max 2 Reborn, free Reborn class choice, display-only potency; original +9/-5 equipment envelope amended by D-070 | CONFIRMED / IMPLEMENTED / TESTED bounded rules | Existing domain/runtime +9/-5 guards remain tested; future stage extension not implemented |
| D-003 | Historical foundation alternatives; working Albetros selected under D-075 | SUPERSEDED in target choice; fresh foundation IMPLEMENTED / TESTED | Historical alternatives preserved; D-075 selects Albetros for incremental modernization. Preserve the 20 projects and qualification gates |
| D-004 | No blind wholesale legacy merge or duplicate gameplay engines | CONFIRMED | Reuse-first is mandatory under D-073; static/runtime, dependency, license, data-model and protocol verification remain required |
| D-005 | Historical client evaluation order: 5517 primary, modified 5987 reserve; target selected under D-074 | CONFIRMED historical order / target selected; runtime qualification pending | Historical 2026-11-16 evaluation evidence; 5517 target now selected, full live compatibility remains unproven |
| D-006 | Evolution Stage 1–5 cap/Reborn table | CONFIRMED by D-111 | Exact five cap/Reborn rows approved; content and readiness thresholds still pending, no activation |
| D-007 | Persistent characters; no routine wipes | CONFIRMED | Migrations/rollback/backup must replace wipe-based operations |
| D-008 | VIP1–3, real-money purchase and VIP-only Auto Hunt | CONFIRMED | Account-wide 30-day VIP/shared daily wallet confirmed D-122–D-125; prices, tier minutes and final penalty pending; D-026/D-029 constrain power and drops |
| D-009 | Anti-cheat warning/block/restart/recheck/5-minute/repeat-ban policy | CONFIRMED; policy IMPLEMENTED / TESTED | Detector, audit repository, correction workflow and live effects remain planned |
| D-010 | Central Event Engine before broad event content | PROPOSED | Scheduler, registration, instances, scoring, rewards, logs and abuse gates form P0 engine |
| D-011 | Economy sources, sinks and target pace | UNDER REVIEW | Currencies/guardrails confirmed; numeric rates and upgrade time targets open |
| D-012 | Chi, Jiang/JiangHu and unrelated new permanent-power systems remain excluded; prior permanent exclusion of +10/+11/+12 and Minus beyond -5 superseded by D-070 | CONFIRMED / AMENDED | Future equipment ceiling +12/-7 is approved scope, not active availability |
| D-013 | Original 134-concept Idea Atlas availability | BLOCKED | Only the master-handoff summary exists; do not claim the full atlas was read |
| D-014 | Unknown legacy executables/libraries/builds are never run | CONFIRMED | Static inspection only; fresh reviewed code is the only code built/tested |
| D-015 | Current environment is GMTest/Development only; Main stays inactive | CONFIRMED | No public listener or production deployment without explicit Owner approval |
| D-016 | GMTest/Main resource isolation | CONFIRMED | Separate DB, config, secrets, logs, grants and endpoints; explicit artifact promotion only |
| D-017 | Owner/GM/custom PM authorization is server-side RBAC, realm-scoped and deny-by-default | CONFIRMED | No hidden-menu, staff, VIP or anti-cheat bypass |
| D-018 | One Admin command backend for console/web/in-game adapters | CONFIRMED / IMPLEMENTED / TESTED foundation | In-memory typed validation, RBAC, correlation/idempotency and audit boundary; no remote adapter or durable store |
| D-019 | Versioned Game Configuration with preview/history/rollback and safe-only hot reload | CONFIRMED / IMPLEMENTED / TESTED foundation | Immutable in-memory integer-setting prototype; persistence/approval/editor and numeric rates remain open |
| D-020 | Categorized audit/activity logs with explicit sensitive-log permissions | CONFIRMED direction / PROPOSED design | Passwords, hashes, tokens, keys and secrets are excluded |
| D-021 | Defense-in-depth and GMTest-first anti-cheat calibration | CONFIRMED | Unverified indicators cannot trigger aggressive bans; existing confirmed-evidence policy remains |
| D-022 | Live socket adapter and protocol-neutral authentication service | IMPLEMENTED / TESTED | Loopback socket lifecycle and uniform auth/handoff contracts; no client packet/crypto or persistent accounts |
| D-023 | Private GMTest descriptor, secret references and realm-scoped RBAC foundation | IMPLEMENTED / TESTED | Strict non-public Development descriptor, dedicated secret namespace, deny-by-default grants and admin action audit; no realm provisioned |
| D-024 | Protocol-neutral TCP listener/session supervisor | IMPLEMENTED / TESTED | Real loopback accept, concurrency/per-address quotas, I/O deadlines/byte budgets, overload rejection and graceful drain; not wired to a Conquer adapter or public endpoint |
| D-025 | All six classes require meaningful strengths, weaknesses and counterplay; Archer Fly cannot dominate PvP and Archer keeps hunting/structure utility | CONFIRMED direction | Damage/defense/agility/dodge/skills/shields/healing/Stigma/range/cooldowns/Reborn-combination formulas remain UNDER REVIEW |
| D-026 | Play-to-win; real-money purchase cannot grant direct combat power | CONFIRMED | VIP may provide approved convenience only; economy/reward designs must preserve this boundary |
| D-027 | Evolution unlocks use community progress plus readiness, no mandatory fixed interval, balance review and public community/individual overview; no routine wipes | CONFIRMED direction | Caps confirmed D-111/D-112; Owner activation and mandatory readiness categories confirmed D-083/D-114; exact thresholds/evidence bands pending |
| D-028 | Stage 5 is not terminal; future staged +10/+11/+12 and Minus -7 approved under D-070 | CONFIRMED; exact Stages 6–8 approved D-112 | Initial envelope +9/-5; later limits cannot activate at once |
| D-029 | Manual hunting has normal drops regardless of VIP; active Auto Hunt has a small drop penalty | CONFIRMED direction / PROPOSED value | `90%` is a test scenario only; daily shared wallet and stop/reset rules confirmed D-122–D-125; exact tier minutes, final multiplier and total-yield balance pending |
| D-030 | Class hunting/leveling validation measures EXP/hour, monsters/minute, damage, drops, Silver and Reborn progress | CONFIRMED process | Target bands, maps, cohorts and rates remain UNDER REVIEW |
| D-031 | Event start/reward integrity requires at least two legitimate players with different public IPs plus account/session checks; IP alone is not identity proof | CONFIRMED current design | No automatic reward below the gate; privacy, proxy/shared-network and collusion details remain UNDER REVIEW |
| D-032 | Bug reports require logs, verification, reproduction, testing and admin review; any reward is manual after confirmation | CONFIRMED process | Reward values/types and workflow implementation remain UNDER REVIEW |
| D-033 | Every suggestion is recorded; an admin may manually reward it only after implementation and testing | CONFIRMED process | Reward values/types and workflow implementation remain UNDER REVIEW |
| D-034 | One logical owner and typed contract per rule/aggregate; adapters and other modules never write its repository directly | CONFIRMED architecture constraint | Current projects remain; no project is added/split only for naming |
| D-035 | Every live item has a unique ID, one owner/location and moves through one atomic, idempotent, concurrency-safe, crash-safe, audited transaction boundary | CONFIRMED architecture invariant | Applies to Inventory, Bank, Equipment, Trade, Market, Loot, Composition, Scrolls and Rewards; runtime not implemented |
| D-036 | Every city has a separate bank; VIP remote and local Banker NPC use the same selected city-bank state; one bank open per game session; switching closes the previous lease; manual deposit/withdrawal only; no Auto Hunt banking | CONFIRMED | Character/city ownership confirmed D-107; exact city list/capacities and UI require verification |
| D-037 | Composition consumes same-type compatible equipment; same class/type for class-specific gear and matching handedness; prior Plus Stone exclusion superseded by D-069 | CONFIRMED / AMENDED | Plus Stones and persistent progress approved; exact points, recipes, costs and catalogue groups remain UNDER REVIEW |
| D-038 | Meteor Scroll is exactly 10 Meteors and DragonBall Scroll exactly 10 DragonBalls; VIP right-click and non-VIP Market NPC use one central conversion transaction | CONFIRMED | Stack/bind/slot/client details and any fee/cooldown remain UNDER REVIEW; no loss/creation is mandatory. Automatic/Auto-Hunt/bank fallback remains unavailable by fail-closed architecture unless separately approved |
| D-039 | Playable Windows and playable Browser Conquer clients use the same authoritative Game Server, World, gameplay contracts and realm database | CONFIRMED | Owner reaffirmed 2026-11-26: both are product deliverables, not development-only tools. Browser GMTest adapter and bounded interactions TESTED; original Windows-client compatibility, complete gameplay parity and cross-client acceptance remain unverified. No duplicate gameplay engine or realm database |
| D-040 | Gameplay values have one typed/versioned configuration source with validation, preview, activation and rollback; Evolution is readiness/community-driven and Stage 5 is not hard-coded terminal | CONFIRMED direction | Exact schemas/values/authority and later Stages remain UNDER REVIEW; compiled hard guards still win |
| D-041 | Database recovery requires online capture without planned gameplay interruption, transaction-log/PITR capability, offsite copies and restore drills | CONFIRMED architecture outcomes and schedule D-131 | Full ≤24h and incremental/differential ≤3h where supported confirmed D-131; provider mechanics, RPO/RTO, log frequency, retention and drill cadence remain UNDER REVIEW; no scheduler implemented |
| D-042 | Every implementation passes named unit/contract/integration/DB/concurrency/duplicate/crash/network/regression/client/recovery gates with truthful evidence labels | CONFIRMED engineering process | Mock/loopback never counts as real client or real database evidence; zero-bug promise is prohibited |
| D-043 | Preserve the current 20 projects during this architecture task; logical modules do not automatically become projects | CONFIRMED architecture constraint | A future project requires demonstrated dependency/deployment/test isolation and review |
| D-044 | Item Transaction Kernel v1 moves one existing non-stackable item between two slots in the same character-owned Inventory container | HISTORICAL PROPOSAL — superseded as mandatory package by D-104–D-106/D-133 | No create/consume/owner change, Bank, Equipment, Composition, Scroll, Trade, Market, Loot, Reward, currency, stack, swap or client adapter enters v1 |
| D-045 | PostgreSQL 18 is the target engine; the critical write path uses direct parameterized Npgsql, not SQLite, EF change tracking or a second item writer | HISTORICAL PROPOSAL — superseded as mandatory package by D-104–D-106/D-133 | Exact PostgreSQL patch and compatible locked Npgsql package must pass a .NET 10 compatibility check before code; licensed SQL Server remains the alternative |
| D-046 | Item domain/contracts stay in `ClassicEvolution.Gameplay.Items`; one PostgreSQL adapter project and one real-DB test project are added only for provider/package isolation | HISTORICAL PROPOSAL — superseded as mandatory package by D-104–D-106/D-133 | No separate Items domain project, repository logic in Server/Operations, or new migration-only service |
| D-047 | Server-issued typed `ItemId`, `ContainerId`, `OperationId` and outbox IDs use UUIDv7/PostgreSQL `uuid`; UUID time is not authoritative time | HISTORICAL PROPOSAL — superseded as mandatory package by D-104–D-106/D-133 | `ItemId` is globally unique; other operation/container keys remain realm-scoped and every access validates realm. Client item IDs never establish ownership; exact Character identity mapping remains separate |
| D-048 | v1 persists character-owned Inventory containers/valid slots, item instances, durable operation results, immutable item history and audit outbox | HISTORICAL PROPOSAL — superseded as mandatory package by D-104–D-106/D-133 | Slots are zero-based and capacity is container data; only Character owner and Inventory location discriminators are registered in v1 |
| D-049 | Each accepted item command uses one PostgreSQL `SERIALIZABLE` transaction, deterministic operation→container→item lock order, revisions and DB constraints | HISTORICAL PROPOSAL — superseded as mandatory package by D-104–D-106/D-133 | Retry the full transaction with the same operation at most three total attempts for approved transient SQL states; `READ COMMITTED` plus explicit locks is the lower-overhead alternative |
| D-050 | Idempotency binds `(RealmId, OperationId)` to a versioned canonical semantic payload SHA-256 and durable terminal result | HISTORICAL PROPOSAL — superseded as mandatory package by D-104–D-106/D-133 | Same key/same payload returns the original result; different payload fails; transient/ambiguous outcomes retry or query with the same key, never a new key |
| D-051 | Item mutation, durable result, immutable history and one `ItemMoved/v1` outbox fact commit atomically; v1 does not claim audit delivery | HISTORICAL PROPOSAL — superseded as mandatory package by D-104–D-106/D-133 | Outbox dispatch/sink is later scope; successful move survives lost reply and pre-commit failure exposes no partial state |
| D-052 | Database changes use immutable numbered/checksummed SQL migrations through an explicit migration runner, forward-oriented expand/backfill/switch/contract and no automatic public-server migration | HISTORICAL PROPOSAL — superseded as mandatory package by D-104–D-106/D-133 | Rollback is compatible application rollback, reviewed forward repair or restore/PITR—not an assumed destructive down migration |
| D-053 | Real PostgreSQL tests are mandatory for constraints, transactions, concurrency, idempotency, process crash/restart and migration evidence | HISTORICAL PROPOSAL — superseded as mandatory package by D-104–D-106/D-133 | In-memory, fake, SQLite and single-process-only evidence retain weaker labels; G4/G5 system integration waits for real Inventory and World/Session consumers |
| D-054 | Each city bank is character-owned per city; its durable container is separate from an ephemeral, game-session-fenced access lease | OWNERSHIP CONFIRMED by D-107; lease design delegated, not implemented | Closest classic behavior; VIP changes access route only. Account-wide ownership remains an alternative and no Banking code enters Kernel v1 |
| D-055 | All player-facing interfaces and content are English | CONFIRMED | Applies to Windows/Browser clients, NPCs, quests, skills/items, events, notifications, website, Guide, support and bug-report UI |
| D-056 | AI NPC Guide answers only approved English FAQ; unknown questions are logged for admin review and never auto-published | CONFIRMED future requirement | No Guide implementation exists; AI may classify/deduplicate only |
| D-057 | One central Automatic Bug Detection workflow correlates structured telemetry into evidence-backed incidents and distinguishes suspected from confirmed cause | CONFIRMED future requirement | Cannot detect every bug, auto-edit production or duplicate audit/security/community workflows |
| D-058 | Isolated Test Server uses six class test profiles plus explicit Reborn profiles through the same server gameplay logic | CONFIRMED future requirement | Protocol simulation is never labelled a physical Windows-client test; agents never count for event legitimacy |
| D-059 | One configurable Test Orchestrator runs two sessions daily and incident-triggered reproduction with expected results, evidence and duplicate-run suppression | CONFIRMED | `NOT REPRODUCED` is not `FIXED`; exact schedule times/capacity remain open |
| D-060 | Authorized GM manual tests use the same Test Orchestrator and are Test-only, realm-scoped and audited | CONFIRMED | All-class, single-class, incident replay, status and result access need explicit permissions |
| D-061 | Test data and destructive reproduction are isolated from Main; production telemetry may detect but never permits automated production mutation | CONFIRMED | Separate DB/config/accounts/items/currency/transactions; evidence labels remain truthful |
| D-062 | Final delivery is a compiled, tested, versioned Download-and-Run package with server, playable Windows client/launcher, playable Browser client on the same realm, automatic setup, database init/migrations, GUI Server Manager and clean-machine startup proof | CONFIRMED release requirement | Owner must not compile C#, edit code/config manually or run development commands; this does not authorize installer/launcher/manager implementation now |
| D-063 | Historical controlled Albetros 1.1 + physical 5517 validation; 5518 reference, 5987 reserve, preserve fresh core | SUPERSEDED in target/scope by D-074/D-075/D-103; qualification gates retained | Historical evaluation-only restriction superseded for approved development; no blind merge, unsafe execution or public deployment |
| D-064 | Automatic Client Patch System is mandatory before first public release | CONFIRMED release requirement | Launcher integrity-checks and downloads only required files; server blocks login/reconnect for a mandatory stale version and returns an English restart-Launcher instruction; patches are isolated-tested before distribution; no implementation is authorized now |
| D-065 | Real Game Server Foundation Iteration 1 makes the existing `ClassicEvolution.Server` the authoritative private composition root using existing Core/Operations/Transport and one loopback listener | CONFIRMED / IMPLEMENTED / PROCESS-LEVEL TESTED | Protocol-neutral bootstrap only; no packet parsing, Authentication, Accounts persistence, Character, World or gameplay implementation is authorized by this decision |
| D-066 | Real Game Server Foundation Iteration 2 uses one PostgreSQL-backed Accounts owner, Npgsql 10.0.4 and versioned PBKDF2-SHA256 credentials; `ClassicEvolution.Server` composes it through the existing Authentication contracts | CONFIRMED / IMPLEMENTED / REAL-DATABASE TESTED | Private GMTest only; connection string resolves through the existing environment secret reference. No client packet adapter, Character, World or gameplay is included |
| D-067 | Full standard Classic 5165 Conquer functionality is the baseline; owner-approved Evolution features are additive or explicit overrides, not the entire scope | CONFIRMED | Owner clarification 2026-11-26. Preserve/reuse verified lawful baseline features; fill missing functionality in existing owners, track baseline coverage and test it. D-012/D-037 as amended by D-068–D-072 and other explicit exclusions remain; no later-version feature, unapproved value, source/client selection or public deployment inferred |
| D-068 | In-game Lottery is required | CONFIRMED | Server-owned auditable settlement; reward/cost/odds/currency/eligibility and budget UNDER REVIEW; D-026 play-to-win remains binding |
| D-069 | Plus Stones remain; composition uses same-type compatible equipment or Plus Stones and persistent per-item progress toward the next Plus level | CONFIRMED; implementation pending | Supersedes no-Plus-Stones rule; use existing Items transaction owner, exact material points/thresholds/overflow/costs/catalogue UNDER REVIEW; both clients show server progress |
| D-070 | Initial staged envelope ends at +9/-5; later progressively unlock +10, +11, +12 and Minus -7 (legal Minus tiers 0/-1/-3/-5/-7 under D-072), absolute future cap +12/-7 | CONFIRMED; exact stage table approved D-111/D-112 | Supersedes permanent +9/-5 exclusion. D-027 readiness/community governance; no all-at-once activation, no wipe, no free item grants. Existing runtime hard caps remain until tested migration |
| D-071 | Plus Stones are issued only as approved event rewards, never from hunting or Auto Hunt; event reward tier is stage-configurable | CONFIRMED; implementation pending | Initial +1 Stone is an example; exact tiers, quantities, eligible events and reward budget UNDER REVIEW. No other issuance source authorized; legitimate items follow approved trade policy |
| D-072 | Legal Minus magnitudes 0/1/3/5/7 only; -1 via eligible Reborn, Super Tortoise Gem or very rare applicable equipment hunting; -3/-5 via Super Tortoise Gem or very rare weapon-only hunting; -7 gem-only | CONFIRMED; implementation pending | -5 weapons rarest Minus hunting category. No -2/-4/-6; all sources obey active stage. Exact gem quantities, probabilities, eligible Reborn items and classic mechanics UNDER REVIEW |

| D-073 | Mandatory existing-source-first gate for every feature and defect | CONFIRMED / AMENDED by D-103 | Check current implementation and relevant saved sources/clients; reuse, repair, check alternatives, adapt. If no usable lawful compatible solution remains, record evidence and proceed with necessary fresh code for approved scope under D-103; new gameplay rules or unapproved scope still require explicit Owner approval. Preserve existing owners, trust/rights and functional acceptance gates. |
| D-074 | Gameplay baseline: Classic 5165 gameplay + 5517 client + approved Evolution improvements. | CONFIRMED — Owner checklist 01 | D-001/D-005/D-063/D-067; 5517 selected as target, not proof of full compatibility. Preserve original UI/behavior acceptance and signed realm. |
| D-075 | Server foundation: Modernize the working Albetros server incrementally, using verified components. | CONFIRMED — Owner checklist 02 | D-003/D-063/O-017: development foundation selected; preserve the modular C# core and other candidates. Dependency, rights, runtime and persistence qualification remain mandatory. |
| D-076 | Source reuse: Use all compatible local sources, assets and mechanics with verified provenance and rights. | CONFIRMED — Owner checklist 03 | D-004/D-073; no blind merge, duplicate gameplay owners or unauthorized asset distribution. |
| D-077 | Innovation: Autonomous technical improvements; changes to gameplay rules require Owner approval. | CONFIRMED — Owner checklist 04 | Preserve approved gameplay and safety invariants. Technical refactors/repairs do not require individual product approval. |
| D-078 | Character level cap: Use the verified original Classic level cap. | CONFIRMED — Owner checklist 05 | Exact numeric cap must be established by version-specific evidence; do not invent a cap. |
| D-079 | Reborn: Use original Classic reset, inherited skill and attribute rules with existing approved Reborn eligibility. | CONFIRMED — Owner checklist 06 | D-002: six classes, max two Reborns, Water Taoist first at 110, others 120, second at 130, free approved class choice; exact original behavior must be verified. |
| D-080 | Combat balance: Verified original Classic formulas as baseline, with corrections after testing. | CONFIRMED — Owner checklist 07 | D-025/D-030; proposed gameplay deviations need Owner approval under checklist 04; do not infer numeric formulas. |
| D-081 | PvP and PK: Original Classic PvP, PK, safe zones and penalties with configurable map restrictions. | CONFIRMED — Owner checklist 08 | Verify exact rules and preserve authoritative validation; no invented PK parameters. |
| D-082 | Economy rates: Simulate Classic economy first, then obtain approval for exact EXP, Silver and item drop rates. | CONFIRMED — Owner checklist 09 | D-011/D-030; numeric rates remain open. |
| D-083 | Evolution activation: Community progress plus economy/server readiness and Owner approval. | CONFIRMED — Owner checklist 10 | D-027/D-040/D-070; no automatic calendar activation or all-at-once cap changes. Exact stage thresholds remain open. |
| D-084 | Item enhancements: Original composition, socket, gem and item upgrade mechanics with approved Plus/Minus caps and source rules. | CONFIRMED — Owner checklist 11 | D-037/D-069–D-072; preserve same-type/handedness/class restrictions, persistent composition progress and event-only Plus Stone issuance. |
| D-085 | Refinery family: Integrate refinery, purification, quenching and solidification with restrictions against unapproved permanent power. | CONFIRMED — Owner checklist 12 | D-012/D-026; specific effects, limits, costs and eligibility still need evidence and gameplay approval. |
| D-086 | Lottery and Poker: Both available using earned in-game currency only, with no real-money stakes. | CONFIRMED — Owner checklist 13 | D-068/D-026; server-owned audited settlement; odds, eligibility, costs, rewards and economy budget remain open. No real-money funding or cash-out. |
| D-087 | VIP: Paid VIP1–VIP3 with Auto Hunt and approved convenience benefits, without direct combat advantage. | CONFIRMED — Owner checklist 14 | D-008/D-026/D-029; account-wide 30-day entitlement confirmed D-122/D-123; price and exact additional benefits pending. |
| D-088 | Auto Hunt allowance: Daily time wallet by VIP tier. | CONFIRMED — Owner checklist 15 | D-008/D-029/O-005; shared account wallet/no rollover/stop rules confirmed D-122–D-125; exact daily minutes/timezone and measured accounting details pending. |
| D-089 | Auto Hunt penalty: Test 90% of normal drop rate; final value follows economy simulation. | CONFIRMED — Owner checklist 16 | D-029; 90% is a test input only, not production balance; manual hunting uses normal drops. |
| D-090 | Real-money shop: Only VIP and cosmetics; no direct or indirect sale of combat power. | CONFIRMED — Owner checklist 17 | D-026 strengthened; no purchasable gameplay power via currency, items or reward paths. |
| D-091 | Event schedule: Combination of daily, weekly, monthly and seasonal events. | CONFIRMED — Owner checklist 18 | Exact times, recurrence per event and schedules remain open; D-031 legitimacy gate remains. |
| D-092 | Mount/Steed: Steed Racing only, with temporary event mounts and equal starting stats. | CONFIRMED — Owner checklist 19 | EVENT-ONLY; no everyday riding/use outside the designated event. Event duration, eligibility and exact mechanics remain open. |
| D-093 | Event rewards: Stage-based rewards, approved reward tables and economy limits. | CONFIRMED — Owner checklist 20 | D-031–D-033/D-071; legitimate participation, manual community reward approval and source restrictions unchanged. |
| D-094 | Social bonuses: Full guild totem, arsenal, mentor and social functionality without Potency-based combat advantage. | CONFIRMED — Owner checklist 21 | D-002/D-012/D-026; do not reintroduce unrelated unapproved permanent power; exact effects need qualification. |
| D-095 | Custom content: Complete original applicable events and quests first, then develop new custom content. | CONFIRMED — Owner checklist 22 | D-067; autonomous technical work allowed; new gameplay rules need Owner approval. |
| D-096 | Staff permissions: Full GM/PM command catalog with individual permissions, deny-by-default and audit logs. | CONFIRMED — Owner checklist 23 | D-017/D-018/D-020; shared server-side backend, no staff bypass. |
| D-097 | Anti-cheat: Server-side validation plus client integrity checks, audit and existing sanctions policy. | CONFIRMED — Owner checklist 24 | D-009/D-021; trusted evidence, privacy/security review and false-positive correction retained. |
| D-098 | Configuration: GUI Server Manager with versioned settings, validation, safe hot reload and rollback. | CONFIRMED — Owner checklist 25 | D-019/D-040/D-062; exact operational settings and reload boundaries remain open. |
| D-099 | AI and bug detection: Develop AI NPC Guide and Automatic Bug Detection in parallel with core gameplay; approved English FAQ and isolated testing. | CONFIRMED — Owner checklist 26 | D-055–D-061; no autonomous publication or production mutation. |
| D-100 | Client order: Windows first, Browser in parallel where it does not slow core gameplay. | CONFIRMED — Owner checklist 27 | D-039/D-062; both remain full playable release deliverables, same authoritative server/world/database. |
| D-101 | Website: Full website/player portal: registration, downloads, rankings, news, account management, support, VIP and community. | CONFIRMED — Owner checklist 28 | D-055/D-026; English and secure account/payment/permission boundaries. |
| D-102 | Release strategy: Private testing → Closed Beta → Open Beta → Main, without routine progression wipes. | CONFIRMED — Owner checklist 29 | D-007/D-015/D-016/D-042/D-062/D-064; every public exposure/promotion still requires explicit Owner approval and acceptance gates. |
| D-103 | Implementation authorization: Autonomously continue all approved systems with clean builds, tests and GitHub checkpoints; no task-by-task confirmation. | CONFIRMED — Owner checklist 30 | Amends D-073 approval gate for technical implementation inside approved scope only, including necessary fresh code after reuse/repair/alternative/adapt evidence. New gameplay, values, rights, trust, destructive actions and public release remain separately gated. |

| D-104 | Database engine: Retain the existing Albetros MySQL-compatible database, optimize it and migrate only if demonstrably necessary. | CONFIRMED — Owner checklist 31 | Supersedes D-045 as the selected engine direction; no provider switch or migration authorized now. |
| D-105 | Item transaction system: Modernize the existing Albetros item owner with atomic transactions, idempotency, anti-dupe and audit; adapt useful parts of the old Kernel proposal. | CONFIRMED — Owner checklist 32 | D-035/D-104; no second item writer. D-044–D-053 remain historical design inputs rather than an approved PostgreSQL implementation package. |
| D-106 | Item identity: Retain compatible existing Item UIDs and add persistent operation IDs where needed. | CONFIRMED — Owner checklist 33 | Supersedes mandatory UUIDv7 item identity in D-047; verify uniqueness, realm/ownership mapping and operation replay safety. |
| D-107 | Warehouse ownership: Each Character owns a separate warehouse in each city; VIP remote access does not change ownership. | CONFIRMED — Owner checklist 34 | D-036; resolves D-054 ownership choice only. Preserve manual access and one open city bank per session; lease implementation is an engineering choice. |
| D-108 | Full inventory and rewards: Use a safe persistent Reward Claim list only for earned rewards; reject ground loot pickup when inventory has no space. | CONFIRMED — Owner checklist 35 | D-035; no lost, duplicated or automatically banked items; exact claim capacity/expiry rules not approved. |
| D-109 | Trade and Market settlement: Verified original Classic rules, double confirmation, atomic exchange, escrow where necessary, and safe return on cancellation/disconnect. | CONFIRMED — Owner checklist 36 | D-035; exact binding/currency/expiry semantics require evidence; no new market gameplay implied. |
| D-110 | Ground loot ownership: Use verified Classic ownership and pickup rules, server-side ownership timer and duplication protection. | CONFIRMED — Owner checklist 37 | Exact ownership windows, party sharing and packet contracts remain evidence-based; D-108 full-inventory rejection applies. |
| D-111 | Evolution Stages 1–5: Stage 1 +5/-1 no Reborn; Stage 2 +6/-1 First Reborn; Stage 3 +7/-3 First Reborn; Stage 4 +8/-3 Second Reborn; Stage 5 +9/-5 Second Reborn. | CONFIRMED — Owner checklist 38 | D-006/D-070 resolved numeric caps and Reborn availability; D-002 eligibility unchanged. No stage activation or runtime cap change. |
| D-112 | Evolution Stages 6–8: Stage 6 +10/-5; Stage 7 +11/-5; Stage 8 +12/-7; no third Reborn. | CONFIRMED — Owner checklist 39 | D-028/D-070/D-072; separate readiness-gated steps; -7 remains gem-only. |
| D-113 | Seasonal progression: Permanent global progression; seasons reset only seasonal rankings and competition scores, not Characters or Items. | CONFIRMED — Owner checklist 40 | D-007; no routine wipes or seasonal power reset. |
| D-114 | Evolution readiness: Mandatory stability, economy, community progress, balance, backup/restore and content readiness gates before Owner activation. | CONFIRMED — Owner checklist 41 | D-083; exact measured thresholds and publication details still open. No automatic activation. |
| D-115 | Catch-up: Help new and behind players through earlier-stage materials, quests and limited bonuses without free endgame gear. | CONFIRMED — Owner checklist 42 | Exact rewards/limits require economy review and Owner approval. |
| D-116 | Content unlocks: Distribute original quests, maps, bosses and events across Stages based on verified dependencies and economy modeling; approve concrete bundles separately. | CONFIRMED — Owner checklist 43 | D-095; no specific bundle, new custom content or activation approved by this decision. |
| D-117 | Composition on equipped items: Use verified original Classic rules; if clear evidence is absent, require unequip before composition. | CONFIRMED — Owner checklist 44 | D-037/D-069; preserve existing ownership and atomic progress/consumption rules. |
| D-118 | Composition overflow: Retain surplus progress on the same Item until the next permitted Stage, with limits and economy review; no free upgrade. | CONFIRMED — Owner checklist 45 | D-069/D-111–D-112; no cap bypass or automatic free upgrade; exact overflow limits and thresholds remain open. |
| D-119 | Bound items: Verified original Classic bind/unbind rules with server-side controls on trade, warehouse, donor and reward paths. | CONFIRMED — Owner checklist 46 | No unverified transfer or unbinding permissions. |
| D-120 | Refinery family limits: Stage-based access to refinery, purification, quenching and solidification with approved limited effects, materials and costs; no unapproved permanent combat power. | CONFIRMED — Owner checklist 47 | D-085; exact effects, costs, duration and stage eligibility need approval. |
| D-121 | Economy simulation cohorts: Simulate Casual, Regular and High-Activity with proposed weekly bands 5–10 / 10–20 / 20–35 hours; adjust from real tests. | CONFIRMED — Owner checklist 48 | D-082; test inputs, not obligations or approved final grind targets. |
| D-122 | VIP entitlement: Account-wide VIP; one shared daily Auto Hunt wallet across the Account, without multiplication through Characters. | CONFIRMED — Owner checklist 49 | D-087/D-088; enforce account-level atomic time accounting. |
| D-123 | VIP duration: 30-day VIP with server-side expiry; prices after balance review. | CONFIRMED — Owner checklist 50 | D-087; no price or payment implementation approval beyond prior scope. |
| D-124 | Auto Hunt rollover: Unused daily time does not roll over; wallet resets daily in a configured server timezone. | CONFIRMED — Owner checklist 51 | Exact tier minutes and timezone configuration remain open. |
| D-125 | Auto Hunt stop conditions: Stop at full inventory, disconnect, death or disallowed map; preserve unused time; no automatic banking. | CONFIRMED — Owner checklist 52 | D-036/D-088/D-122–D-124; no time reset on reconnect or double spending. |
| D-126 | Multi-client and multi-account: Permit legitimate manual multi-account/client use with server-side limits and anti-abuse controls, without parallel multiplication of VIP wallet or event rewards. | CONFIRMED — Owner checklist 53 | Exact limits require evidence; no automation beyond approved VIP Auto Hunt or evasion of legitimacy gates. |
| D-127 | Event eligibility: Retain minimum two legitimate participants with different public IPs; shared IP or suspicious sessions cannot bypass reward gate; allow manual review. | CONFIRMED — Owner checklist 54 | D-031; IP alone does not prove identity; manual review is not authority to bypass the gate. |
| D-128 | Lottery and Poker controls: Earned in-game currency only; no purchased currency or cash-out; server-side RNG, audit, entry limits and controlled reward budgets. | CONFIRMED — Owner checklist 55 | D-086/D-090; exact odds, entry costs, limits and budgets still open. |
| D-129 | Social and subclass effects: Retain approved systems, progression, social and cosmetic features; combat bonuses only if verified, approved and independent of Potency and prohibited permanent power. | CONFIRMED — Owner checklist 56 | D-012/D-094; excluded classes/systems remain excluded; no automatic approval of combat bonuses. |
| D-130 | Community rewards: Manual Owner/authorized staff approval after verification, reproduction and testing; cosmetics, titles or limited earned rewards with approved budget. | CONFIRMED — Owner checklist 57 | D-032/D-033; suggestions must actually be implemented and tested; exact amounts and catalogue pending. |
| D-131 | Backup and disaster recovery: Full backup at least daily, incremental/differential at least every three hours where supported, transaction logs/PITR, encrypted offsite copies and restore drills; exact RPO/RTO after testing. | CONFIRMED — Owner checklist 58 | D-041; use provider-compatible mechanisms and preserve online recovery goals; no backup execution or external transfer authorized by this documentation step. |
| D-132 | Admin, AI Guide, security and tests: Owner approves FAQ publication and gameplay changes; authorized staff confirm incidents under RBAC; two automated Test Server runs daily, exact times/retention/capacity after measurement; minimal privacy-safe client integrity telemetry. | CONFIRMED — Owner checklist 59 | D-055–D-061/D-097/D-099; no autonomous FAQ publication, sanctions on unverified evidence or production mutation. |
| D-133 | Technical and release discretion: Autonomously choose Browser transport, framework, schema/locking/migration design, testing tools and Server Manager implementation with evidence; no public deployment, destructive migration or gameplay change without separate approval. | CONFIRMED — Owner checklist 60 | D-077/D-103/D-104; design and isolated development only within approved scope and safety gates. No Stage activation, database migration or public release from this checkpoint. |

## Current Owner-approved scope and precedence — 2026-12-10

The Owner's immediately preceding approvals also confirm the full previously listed 94-area scope and all named additional reference features (including pets, detained items, flowers, pigeon, trade partners, quest jars, mentor contributions, guild advertising/alliances/totems, PK records, honor/race shops, VIP teleportation, dynamic rankings, Poker, Freeze War, Infection and TDM), subject to explicit exclusions and limits. Ninja is an approved playable class. Chi, Jiang/JiangHu, Monk and Pirate are excluded from implementation; Mount/Steed is EVENT-ONLY under D-092. No unapproved permanent-power system is introduced. Scope approval is not proof of source semantics, implementation, live acceptance, redistribution rights or numeric balance. Subclass functionality cannot reintroduce excluded or unapproved permanent power.

D-074–D-103 are the Owner's 2026-12-10 selections (30/30, none unanswered). They take precedence over conflicting older evaluation-only/phase-pause text, including older AGENTS/README/roadmap references, for approved development scope only. D-003/D-005/D-063 and O-017 are resolved as target/foundation selection; qualification evidence remains outstanding. D-073 retains source-first and evidence requirements but D-103 replaces repeated fresh-feature approval within the approved scope; D-077 preserves approval for actual gameplay-rule changes. The first checklist did not approve the earlier D-044–D-054 proposals. Checklist II subsequently resolves the database, item owner, UID and warehouse direction as stated below. Existing reviewed runtime and signed realm constraints remain; no Main/public deployment authorization. D-015/D-016/D-042 and exact bounded security/trust/license requirements remain. Preserve historical decisions below; pending numerical parameters and implementation-specific proposals remain pending unless expressly resolved.

Owner checklist II (31–60) is confirmed in full, D-104–D-133. The selected database is the existing Albetros MySQL-compatible provider; modernize its item owner and retain compatible Item UIDs. D-044–D-053 are historical proposals, superseded as a mandatory PostgreSQL/kernel package, not approved wholesale. Reuse provider-neutral invariants only where verified and appropriate. D-054 character/city ownership is confirmed under D-107; its detailed lease design is delegated technical work, not evidence of implementation. The exact eight-stage cap/Reborn table is confirmed under D-111/D-112; mandatory readiness gates D-114 and explicit Owner activation D-083 remain. No Stage activation, schema migration, public deployment or numeric balance change authorized by this documentation checkpoint. D-133 delegates technical design within the approved scope; no new gameplay rules, destructive migration or public exposure without separate approval.

## Recorded owner decisions

- 2026-11-24: authorize persistent account storage, safe password verification,
  real database restart evidence and composition into the existing Server; stop
  before Character, World, gameplay or client packet authentication.
- 2026-11-24: authorize only authoritative Server startup Iteration 1: reuse the
  existing TCP/configuration owners, remain private/loopback, and stop before
  Authentication or persistent Accounts.
- 2026-11-16: the owner reopened the final server-foundation decision. Preserve
  the fresh modular solution and its evidence, but evaluate safe legacy reuse
  before selecting adaptation, controlled transfer or hybrid integration.
- 2026-11-16: test 5517 first in GMTest, retain modified 5987 as reserve, and
  keep final client selection open until real compatibility validation.
- 2026-11-16: approve architecture rules D-034–D-043 for ownership, safe item
  transactions, city banks, equipment composition, Scroll conversion, dual-client
  authority, configuration, recovery and quality gates.
- 2026-11-17: authorize only a bounded Albetros 1.1 + 5517 compatibility check;
  keep Albetros 5518 as reference, modified 5987 as reserve, the fresh core intact
  and the final source/client decision open.
- 2026-11-17: require the final product to be a clean-machine-tested,
  Download-and-Run release; this does not start release-tool implementation.
- 2026-11-17: require a tested, integrity-checked, differential Automatic Client
  Patch System and server-side mandatory-version enforcement before public release.

## Open decisions requiring owner approval — reconciled 2026-12-10

D-074–D-133 govern. No repeated product approval is required for confirmed scope or delegated technical choices. Historical open items are preserved below for traceability; only the remaining values/decisions in this current crosswalk remain open.

| Prior item | Current status and residual decision |
| --- | --- |
| O-003 | Eight caps/Reborn rows, Owner activation and six readiness categories CONFIRMED. Measured thresholds, publication details and emergency containment remain to be determined; explicit activation required. |
| O-004 | Simulation cohorts approved as test inputs D-121; exact economy rates, time-to-upgrade targets remain for evidence and approval. |
| O-005 | Account-wide 30-day VIP, shared daily wallet/no rollover/stop conditions CONFIRMED D-122–D-125; price, tier minutes, final penalty and exact benefits remain open. |
| O-006/O-007 | Verified Classic baseline and simulation process confirmed; exact formulas, deviations, rewards and costs remain evidence/approval-dependent. |
| O-008 | Different-public-IP gate, manual review and community reward categories confirmed D-127/D-130; exact privacy-safe collusion rules, reward amounts/budgets remain open. |
| O-009/O-017 | Albetros + 5517 target selected; runtime compatibility and release qualification remain evidence requirements, not renewed selection questions. |
| O-010/O-016 | Existing MySQL-compatible provider and Albetros item modernization selected D-104–D-106. Old PostgreSQL-specific package superseded. Technical schema/locking design delegated D-133; real DB evidence, restore results, exact RPO/RTO and any actual migration approval remain. |
| O-011 | Compatible Item UIDs and character-owned city warehouses confirmed. Exact catalogue, slot/capacity and technical lease details require evidence, not renewed ownership approval. |
| O-012 | Classic composition/unequip fallback and retained overflow confirmed; exact limits, donor catalogue, points, thresholds and costs remain open. |
| O-013 | Trade/ground loot/reward claim direction confirmed D-108–D-110; exact currency, eligibility, timers, bind and claim limits remain open. |
| O-014 | Browser transport/framework delegated under D-133; same authoritative world and security gates unchanged. |
| O-015 | GUI/versioned configuration and Owner Stage activation confirmed; engineering reload/migration design delegated, concrete gameplay values and destructive migrations separately gated. |
| O-018 | Owner FAQ authority, staff RBAC incident confirmation, two daily runs and minimal telemetry confirmed D-132; exact times/retention/capacity and measured implementation details delegated within approved privacy/isolation boundaries. |

### Historical open-decision text (superseded where inconsistent with the current crosswalk)


2026-12-10 reconciliation: D-074–D-103 govern. O-003 Owner activation authority, O-005 daily time wallet, O-009/O-017 target and foundation choice, O-006/O-007 original Classic baseline and simulation process, O-014 Windows-first/Browser parallel order, O-015 GUI/versioned configuration direction and O-018 parallel Guide/incident development direction are resolved to that extent. The historical open items below retain only their unresolved exact values, specific designs and evidence requirements. No D-044–D-054 proposal is implicitly approved. Implementation of approved features is not blocked on unrelated decisions.

#### O-003 — Evolution activation model

Community progress plus readiness and no mandatory fixed interval are now
`CONFIRMED`. Still decide the exact community/economy/stability/content thresholds,
review authority, observation evidence, publication format and rollback response.
Exact stage caps remain `PROPOSED` until separately approved.

#### O-004 — economy pace profile

Choose target weekly play bands and expected median time for each upgrade tier.
The recommended process is telemetry simulation plus closed-test adjustment, not
copying competitor rates. No numeric drop/upgrade targets are approved yet.

#### O-005 — VIP entitlement

Decide account-vs-character scope, subscription duration, tier price and daily/
weekly Auto Hunt allowance, plus the final Auto Hunt drop penalty after total-yield
simulation. `90%` is only an initial test input. Recommendation: account-scoped
convenience with hard server-side time accounting, no combat multiplier and no
tradable entitlement.

#### O-006 — class/combat and hunting balance

Define the six class roles, strengths, weaknesses, counterplay, Archer Fly and
structure rules, support/healing/Stigma/shield behavior, Reborn-combination risks,
combat formulas and measurable acceptance bands. No numerical formula or target
is approved yet.

#### O-007 — progression and reward values

Decide EXP/drop rates, upgrade recipes/materials/success behavior, Reborn
application/reset behavior, and Boss/PvP/Guild/Event reward budgets. All remain
`UNDER REVIEW` and must pass economy simulation.

#### O-008 — event identity and community rewards

Define privacy-preserving account/session/IP/collusion evidence, shared-network
and proxy handling, event cancellation/settlement review, and manual bug/suggestion
reward types and values. The D-031/D-032/D-033 process boundaries remain fixed.

#### O-009 — client and future Evolution scope

Final client/protocol adapter remains open pending runtime gates. D-070 confirms future staged expansion to +12/-7; exact intermediate cap rows, readiness criteria and activation authority remain open.

#### O-010 — database, transactions and recovery

Recommended Kernel v1 package is D-045 and D-049–D-053: PostgreSQL 18, direct
Npgsql, `SERIALIZABLE` plus explicit deterministic locks, durable operation
result/outbox, and immutable checksummed SQL migrations. SQL Server is valid only
if a Windows-production/licensing plan is explicitly approved. SQLite is rejected
as the authoritative database and cannot provide `REAL DATABASE` evidence.

Still approve the exact PostgreSQL/Npgsql/migration-runner versions, test database
provisioning, timeout/retry values and retention. Operational RPO/RTO, base/WAL
mechanism, retention, offsite failure domain, encryption-key custody and restore
cadence remain a later recovery decision; they do not silently enter Kernel v1.

#### O-011 — item and city-bank model

Recommended Kernel model is D-044/D-047/D-048: UUIDv7 item/container/operation
IDs, Character ownership, one non-stackable live item row and zero-based typed
Inventory slots whose capacity comes from the container. Later stack/unit,
registered locations and ground/reward ownership remain open.

For Banking, approve or reject D-054: character-owned per-city containers with an
ephemeral session-fenced lease are recommended. Account ownership is more
convenient but creates a cross-character transfer channel. This Bank decision does
not authorize Banking code and need not block the Inventory-only kernel if its
future discriminator remains closed until approval.

#### O-012 — Composition catalogue and behavior

Approve exact compatibility groups for Bow, Backsword, Shield/off-hand, Ninja
weapons, accessories, Boots, class-neutral gear and any later-client slot; decide
equipped-item eligibility, binding result, donors, formula, cost and success model.
D-069 permits Plus Stones and persistent per-item progress. Exact stone/donor points, level thresholds, overflow at cap, and costs remain open.

#### O-013 — Trade, Market, Loot and reward delivery

Decide currencies, escrow/expiry/cancellation/partial-fill behavior, full-inventory
reward handling and bind/trade rules. All settlement must still use the central
item/currency transaction.

#### O-014 — Browser game adapter

Choose Browser transport, authentication/session policy, origin/CSRF/WebSocket
controls and initial feature parity. It remains a future adapter to the same Game
Server/World/database, never a second gameplay implementation.

#### O-015 — configuration and Stage operations

Approve typed schema families, activation/review authority, reload boundaries,
consumer acknowledgement and emergency Stage containment/migration. Exact values,
Stage caps and Stage 6+ remain separate decisions.

#### O-016 — Item Transaction Kernel v1 authorization

Approve, amend or reject D-044–D-053 before any new C# or database artifact is
written. D-054 may be decided separately because Banking is excluded. Approval of
this decision package authorizes only the bounded kernel implementation and its
real-database tests; it does not authorize Bank, VIP Bank, Composition, Scroll,
Trade, Market, Loot, Rewards, client integration or a new gameplay phase.

#### O-017 — source/core and primary client pair

The bounded validation target is approved by D-063: Albetros 1.1 is the primary
legacy candidate for comparison, its 5518-labelled fork is reference evidence,
physical 5517 is the first client target and the fresh modular foundation stays
preserved. The still-open decision is whether any candidate becomes the main
source/client pair or whether strategy A, B or C is selected. That final decision
waits for endpoint/capture, dependency, license and runtime evidence.

#### O-018 — automated test and incident implementation design

D-055–D-061 fix behavior and isolation boundaries. Before implementation, approve
the durable incident store, telemetry retention/privacy, exact two daily run times,
run capacity/timeouts, test-agent protocol level, dashboard/read-model technology,
root-cause confirmation authority and Guide FAQ publication workflow. Extend the
existing Operations/Security/Audit/Test owners; do not create a second engine.


## Change rule

Every final decision records date, approver, affected documents, migration impact
and whether code/tests must change. Superseded decisions remain visible instead
of being silently deleted.

## Owner-approved independent Windows client development (2026-11-26)

Owner explicitly approved upgrading the existing independently implemented Windows GMTest client toward playable delivery, retaining the shared server, World and realm database (D-039). This authorizes bounded Windows client development without waiting for the blocked original 5517 launch. Original-client compatibility under D-005/D-063 remains blocked and is not claimed or silently waived as a final release requirement. Distribution rights for assets and final client selection remain open. No new gameplay owner or public deployment authorized.

## Owner-approved reuse-first priority restoration (2026-11-26)

Owner explicitly directed that unnecessary independent Windows client reconstruction stop and practical evaluation of existing client/source candidates resume, preserving the functional Classic Evolution server and shared database. The earlier independent Windows development authorization remains preserved as completed checkpoint history, but additional renderer/animation feature work is paused. Qualify reserve 5987 under the existing evidence, trust, authorized endpoint and rights gates; no final core/client selection, wholesale merge, execution of untrusted binaries or security bypass. D-003/D-004/D-005/D-039 remain in force. D-063's prior 5517-only evaluation scope is expanded solely for controlled reserve qualification, not legacy integration. Existing browser and Windows clients remain intact.

## Owner correction: preserve Classic pointer controls (2026-11-26)

The owner explicitly confirms standard Conquer terrain left-click walking, held Ctrl + left-click jumping, and click-based monster/NPC interaction. Arrow/WASD and separate coordinate/test jump controls are diagnostics, not the default player-facing design. Apply to Windows and Browser under D-001/D-039/D-073. Reuse the already implemented movement/pathfinding and server-side Jump authority or a lawful compatible existing client, never create a second gameplay engine or change jump constants based on UI preferences. No new production values, assets or binary patching authorized. Actual standard-input acceptance is required before claiming playable controls.

## Owner correction: Original First, Custom Later (2026-11-27)

Owner explicitly requires an original, full-featured Conquer client and existing compatible Albetros gameplay baseline before any Classic Evolution customization. Original NPC models, animations, dialog windows, HUD, inventory, skills, movement and combat must be retained; placeholder UI and continued reconstruction of the incomplete OpenConquer evaluation client are rejected. Preserve prior work as evaluation evidence, not the delivery target. Only launcher integration and necessary compatibility/configuration corrections are in scope until genuine original-client gameplay is accepted. Existing D-001 gameplay direction applies to later customization, not a requirement to modify the baseline before it works. No change to existing trust, licensing, authorized endpoint, private-network or no-bypass constraints; final original client release remains blocked pending qualification.

## Owner correction: recover the known Albetros + NewGeneration pairing (2026-12-02)

Owner reports personally running Albetros Server with New Generation Conquer Client in the past. CONFIRMED owner direction: prioritize recovery of that existing working combination from saved local source/client/configuration evidence; do not seek official Conquer Online confirmation as a technical prerequisite for lawful local integration. Historical success is owner-reported, not independently verified for the current artifact. Existing rights, trust, authorized endpoint, platform, isolation and phase gates remain unchanged. No final foundation/client selection. Current native 5987 login/handoff/world entry [UNVERIFIED]; no repeat of passing compile/fixture work. First incomplete operation: read-only exact historical/current pair comparison, then identify a concrete compatibility gap and bounded next step. Preserve CoEmu and modular core.
