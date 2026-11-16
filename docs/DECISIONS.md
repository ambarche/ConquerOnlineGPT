# Classic Evolution — decision register

Updated 2026-11-16. This register prevents a proposal, implementation detail or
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
| D-001 | Classic 5165 gameplay and atmosphere; 5065-style Old Jump | CONFIRMED | Client/wire remains independent; Old Jump constants still need measurement |
| D-002 | Six classes, Taoist level 40 branch, max 2 Reborn, free Reborn class choice, +9/-5, display-only potency | CONFIRMED / IMPLEMENTED / TESTED | Pure domain rules covered in the 48 Gameplay tests |
| D-003 | Fresh modular implementation is the main server core | CONFIRMED / IMPLEMENTED / TESTED foundation | Owner approved 2026-11-16; current 20-project .NET 10 solution; not yet playable |
| D-004 | No wholesale legacy merge | CONFIRMED | Copy only narrowly reviewed/licensed behavior after adaptation |
| D-005 | Client evaluation order: 5517 primary practical candidate, modified 5987 reserve; final client remains open | CONFIRMED order / final selection UNDER REVIEW | Owner approved 2026-11-16; no real-client handshake/login |
| D-006 | Evolution Stage 1–5 cap/Reborn table | PROPOSED | Values remain unapproved; community/readiness governance is separately confirmed in D-027 |
| D-007 | Persistent characters; no routine wipes | CONFIRMED | Migrations/rollback/backup must replace wipe-based operations |
| D-008 | VIP1–3, real-money purchase and VIP-only Auto Hunt | CONFIRMED | Price, duration, account scope and time limits UNDER REVIEW; D-026/D-029 constrain power and drops |
| D-009 | Anti-cheat warning/block/restart/recheck/5-minute/repeat-ban policy | CONFIRMED; policy IMPLEMENTED / TESTED | Detector, audit repository, correction workflow and live effects remain planned |
| D-010 | Central Event Engine before broad event content | PROPOSED | Scheduler, registration, instances, scoring, rewards, logs and abuse gates form P0 engine |
| D-011 | Economy sources, sinks and target pace | UNDER REVIEW | Currencies/guardrails confirmed; numeric rates and upgrade time targets open |
| D-012 | Current scope excludes +10/+11/+12, Minus beyond -5, Chi, Jiang/JiangHu and other new permanent-power systems | CONFIRMED CURRENT EXCLUSION | Future feasibility may be considered, but a new explicit approval is required before design or implementation |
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
| D-027 | Evolution unlocks use community progress plus readiness, no mandatory fixed interval, balance review and public community/individual overview; no routine wipes | CONFIRMED direction | Exact caps, targets, evidence bands and activation procedure remain UNDER REVIEW |
| D-028 | Stage 5 need not be the last stage forever | UNDER REVIEW future scope | Current confirmed cap remains +9/-5; Stage 6+, +10/+11/+12 and Minus beyond -5 are not approved or planned |
| D-029 | Manual hunting has normal drops regardless of VIP; active Auto Hunt has a small drop penalty | CONFIRMED direction / PROPOSED value | `90%` is a test scenario only; final multiplier, time wallet and total-yield balance remain UNDER REVIEW |
| D-030 | Class hunting/leveling validation measures EXP/hour, monsters/minute, damage, drops, Silver and Reborn progress | CONFIRMED process | Target bands, maps, cohorts and rates remain UNDER REVIEW |
| D-031 | Event start/reward integrity requires at least two legitimate players with different public IPs plus account/session checks; IP alone is not identity proof | CONFIRMED current design | No automatic reward below the gate; privacy, proxy/shared-network and collusion details remain UNDER REVIEW |
| D-032 | Bug reports require logs, verification, reproduction, testing and admin review; any reward is manual after confirmation | CONFIRMED process | Reward values/types and workflow implementation remain UNDER REVIEW |
| D-033 | Every suggestion is recorded; an admin may manually reward it only after implementation and testing | CONFIRMED process | Reward values/types and workflow implementation remain UNDER REVIEW |
| D-034 | One logical owner and typed contract per rule/aggregate; adapters and other modules never write its repository directly | CONFIRMED architecture constraint | Current projects remain; no project is added/split only for naming |
| D-035 | Every live item has a unique ID, one owner/location and moves through one atomic, idempotent, concurrency-safe, crash-safe, audited transaction boundary | CONFIRMED architecture invariant | Applies to Inventory, Bank, Equipment, Trade, Market, Loot, Composition, Scrolls and Rewards; runtime not implemented |
| D-036 | Every city has a separate bank; VIP remote and local Banker NPC use the same selected city-bank state; one bank open per game session; switching closes the previous lease; manual deposit/withdrawal only; no Auto Hunt banking | CONFIRMED | Bank owner scope, city list/capacities and UI remain UNDER REVIEW |
| D-037 | Plus Stones do not exist; composition consumes compatible equipment, with same class/type for class-specific gear and matching handedness (one-hand never crosses with two-hand) | CONFIRMED boundary | Formulas, costs, donor count, exact compatible groups and ambiguous categories remain UNDER REVIEW; supersedes old Plus-Stone references |
| D-038 | Meteor Scroll is exactly 10 Meteors and DragonBall Scroll exactly 10 DragonBalls; VIP right-click and non-VIP Market NPC use one central conversion transaction | CONFIRMED | Stack/bind/slot/client details and any fee/cooldown remain UNDER REVIEW; no loss/creation is mandatory. Automatic/Auto-Hunt/bank fallback remains unavailable by fail-closed architecture unless separately approved |
| D-039 | Windows and future Browser clients use the same authoritative Game Server, World, gameplay contracts and realm database | CONFIRMED | Both are protocol/presentation adapters; Browser transport/auth/parity remain UNDER REVIEW and no Browser is implemented |
| D-040 | Gameplay values have one typed/versioned configuration source with validation, preview, activation and rollback; Evolution is readiness/community-driven and Stage 5 is not hard-coded terminal | CONFIRMED direction | Exact schemas/values/authority and later Stages remain UNDER REVIEW; compiled hard guards still win |
| D-041 | Database recovery requires online capture without planned gameplay interruption, transaction-log/PITR capability, offsite copies and restore drills | CONFIRMED architecture outcomes / schedule PROPOSED | Full ≤24h and incremental/differential ≤3h are proposed bounds; provider mechanics, RPO/RTO, log frequency, retention and drill cadence remain UNDER REVIEW; no scheduler implemented |
| D-042 | Every implementation passes named unit/contract/integration/DB/concurrency/duplicate/crash/network/regression/client/recovery gates with truthful evidence labels | CONFIRMED engineering process | Mock/loopback never counts as real client or real database evidence; zero-bug promise is prohibited |
| D-043 | Preserve the current 20 projects during this architecture task; logical modules do not automatically become projects | CONFIRMED architecture constraint | A future project requires demonstrated dependency/deployment/test isolation and review |

## Recorded owner decisions

- 2026-11-16: continue the fresh modular core as the main server core.
- 2026-11-16: test 5517 first in GMTest, retain modified 5987 as reserve, and
  keep final client selection open until real compatibility validation.
- 2026-11-16: approve architecture rules D-034–D-043 for ownership, safe item
  transactions, city banks, equipment composition, Scroll conversion, dual-client
  authority, configuration, recovery and quality gates.

## Open decisions requiring owner approval

### O-003 — Evolution activation model

Community progress plus readiness and no mandatory fixed interval are now
`CONFIRMED`. Still decide the exact community/economy/stability/content thresholds,
review authority, observation evidence, publication format and rollback response.
Exact stage caps remain `PROPOSED` until separately approved.

### O-004 — economy pace profile

Choose target weekly play bands and expected median time for each upgrade tier.
The recommended process is telemetry simulation plus closed-test adjustment, not
copying competitor rates. No numeric drop/upgrade targets are approved yet.

### O-005 — VIP entitlement

Decide account-vs-character scope, subscription duration, tier price and daily/
weekly Auto Hunt allowance, plus the final Auto Hunt drop penalty after total-yield
simulation. `90%` is only an initial test input. Recommendation: account-scoped
convenience with hard server-side time accounting, no combat multiplier and no
tradable entitlement.

### O-006 — class/combat and hunting balance

Define the six class roles, strengths, weaknesses, counterplay, Archer Fly and
structure rules, support/healing/Stigma/shield behavior, Reborn-combination risks,
combat formulas and measurable acceptance bands. No numerical formula or target
is approved yet.

### O-007 — progression and reward values

Decide EXP/drop rates, upgrade recipes/materials/success behavior, Reborn
application/reset behavior, and Boss/PvP/Guild/Event reward budgets. All remain
`UNDER REVIEW` and must pass economy simulation.

### O-008 — event identity and community rewards

Define privacy-preserving account/session/IP/collusion evidence, shared-network
and proxy handling, event cancellation/settlement review, and manual bug/suggestion
reward types and values. The D-031/D-032/D-033 process boundaries remain fixed.

### O-009 — client and future Evolution scope

Final client/protocol adapter remains open pending runtime gates. Stage 6+ and any
power above +9/-5 are future review topics only, not approved roadmap scope.

### O-010 — database, transactions and recovery

Select the database/provider, isolation/concurrency strategy, migration approach,
transactional outbox/idempotency design, RPO/RTO, full/incremental/log mechanism,
retention, offsite failure domain, encryption-key custody and restore cadence.
Until selected and proven with a real engine, persistence/recovery gates are
`BLOCKED` rather than waived.

### O-011 — item and city-bank model

Decide account-versus-character bank ownership, city IDs/capacities, multi-session
policy, item stack/unit representation, registered location catalogue and ground/
reward ownership semantics. Confirmed single-owner/location and city-bank rules
remain fixed.

### O-012 — Composition catalogue and behavior

Approve exact compatibility groups for Bow, Backsword, Shield/off-hand, Ninja
weapons, accessories, Boots, class-neutral gear and any later-client slot; decide
equipped-item eligibility, binding result, donors, formula, cost and success model.
No Plus Stone may be introduced by this decision.

### O-013 — Trade, Market, Loot and reward delivery

Decide currencies, escrow/expiry/cancellation/partial-fill behavior, full-inventory
reward handling and bind/trade rules. All settlement must still use the central
item/currency transaction.

### O-014 — Browser game adapter

Choose Browser transport, authentication/session policy, origin/CSRF/WebSocket
controls and initial feature parity. It remains a future adapter to the same Game
Server/World/database, never a second gameplay implementation.

### O-015 — configuration and Stage operations

Approve typed schema families, activation/review authority, reload boundaries,
consumer acknowledgement and emergency Stage containment/migration. Exact values,
Stage caps and Stage 6+ remain separate decisions.

## Change rule

Every final decision records date, approver, affected documents, migration impact
and whether code/tests must change. Superseded decisions remain visible instead
of being silently deleted.
