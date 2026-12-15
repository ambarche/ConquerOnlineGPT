# REFERENCE-ONLY - superseded by docs/INTEGRATION_BACKLOG.md
Parked custom work; consult only for packages 14 or 18.

> **2026-12-10 active execution priority:** CHAT-5517-01 → GM Commands & Privileges → systematic full-game integration. Each task must reach sequential Stage 8 COMPLETE, including actual live and applicable persistence acceptance, before moving on. WORLD-ENTITY-LIFECYCLE-5517 is deferred until Chat and GM completion. See AGENTS.md and STATUS.md. Existing approved product scope and safety gates are unchanged.

> **2026-12-10 current Owner decisions D-074–D-133:** Classic 5165 gameplay + 5517 client, incremental Albetros modernization, existing MySQL-compatible DB, one authoritative item owner and compatible UIDs, character-owned city warehouses, all eight approved Stage rows (not activated), Windows first/Browser parallel, approved scope autonomous development with evidence. D-104–D-106/D-133 supersede the historical PostgreSQL/kernel-only proposal as a mandatory package; preserve evidence and reuse verified provider-neutral safeguards. No destructive migration, public deployment, gameplay change or Stage activation without separate approval. Current engineering next step is WORLD-ENTITY-LIFECYCLE-5517; actual evidence lives in STATUS.md and FEATURE_COVERAGE_5517.md. The historical roadmap below is not a new phase-pause or a reason to repeat completed checks.

> **2026-12-02 owner priority — ORIGINAL FIRST – PLAYABLE SERVER:** For current Albetros/New Generation evaluation, prioritize qualified Game/Login startup, actual account login, character create/select, world entry and movement. Pause extra shutdown improvements, synthetic fixtures and manifests unless they directly resolve a demonstrated blocker. Reuse retained original startup procedures and source. No final foundation/client choice or waiver of trust, rights, database, containment, protocol or Support #21716599 restrictions. Do not activate unqualified runtime. See current STATUS for actual evidence and next blocker.

> **2026-11-26 mandatory D-073 reuse-first gate:** For every pending technical or gameplay delivery, first check the existing owner and relevant saved sources/clients; reuse, repair, check alternatives, then adapt. When no usable lawful solution remains, report the specific gap and obtain explicit owner approval before fresh feature implementation. Keep the current roadmap, owners and verified checkpoints; do not restart inventories, skip trust/rights gates, or infer a new phase authorization.

> **2026-11-26 priority update:** Owner restored reuse-first priority. Pause additional independent Windows renderer/animation work, preserve completed checkpoints, and evaluate the reserve 5987 artifact under existing qualification gates. TD-0A/TD-1 remain the active selection gates; no final selection, source merge or public release. See current STATUS and DECISIONS.

> **2026-11-26 scope clarification (D-067):** Full standard Classic 5165 functionality is required in addition to the owner's approved Evolution features. The named custom requirements and existing GMTest milestones are not an exhaustive feature list. Use the existing evidence matrix to track standard baseline coverage by existing logical owner, identify missing/blocked functionality and reuse verified lawful implementations; explicit exclusions and modifications take precedence. A final release requires baseline and Evolution acceptance on the shared authoritative server, not only selected test slices. This clarification does not restart prior audits or authorize unsafe legacy execution/public deployment.

> **D-071–D-072 (2026-11-26):** Plus Stones are approved event rewards only; reward tier/quantity stage-configurable. Minus magnitudes 0/1/3/5/7 only; -1 eligible Reborn/gem/rare equipment hunting, -3/-5 gem or rare weapon-only hunting, -5 weapons rarest, -7 gem-only. Enforce in existing item/reward/loot/progression owners; exact probabilities and classic gem mechanics open.

> **D-068–D-070 (2026-11-26):** Lottery required; Plus Stones retained; persistent progress-based composition; initial +9/-5 envelope and future stepwise +12/-7 ceiling. Reuse existing Items, Economy, World/NPC and Stage owners. No real-money-funded combat-power rewards, no unapproved points or lottery odds, no early higher-cap activation. These decisions supersede conflicting older scope exclusions.

# Classic Evolution — corrected dual-track roadmap

Updated 2026-11-16 after the project audit. This roadmap separates technical
delivery from game-design approval. It does **not** authorize or start a new phase.
Only GMTest/Development may eventually run; Main remains inactive until explicit
owner approval.

## Status vocabulary

- `TESTED FOUNDATION`: a bounded component passed its recorded automated tests;
  it is not a playable system unless its end-to-end acceptance gate also passed.
- `PARTIAL`: some prerequisites/evidence exist, but the area gate has not passed.
- `DESIGN ONLY`: documented intent without runtime implementation.
- `MISSING`: required capability does not exist.
- `BLOCKED`: progress requires missing evidence or an owner decision.
- `PARKED`: not authorized to start during the current design/evaluation pause.

The evidence matrix is `PROJECT_AUDIT_MATRIX.md`. Historical phase/checkpoint
names are preserved in Git, but must be read as bounded slices: Phase 5 delivered
foundations; Phase 6 delivered a seed-observation probe and did not reach a real
client login.

## Technical Development

| ID | Area | Prerequisites | Acceptance criteria | Current status | Main dependencies |
| --- | --- | --- | --- | --- | --- |
| TD-0 | Evidence and decision governance | Existing checkpoints/docs | One truthful matrix separates tested, untested, infrastructure, design, missing and client-dependent scope; contradictions corrected | Documentation audit complete; implementation `PARKED` | Owner approval of corrected roadmap |
| TD-0A | Existing-source reuse bake-off | Complete static source/client inventory and preserved fresh checkpoints | One legacy candidate passes rights/dependency/clean-readiness review and bounded client/runtime gates, or is rejected with evidence; no dual gameplay owners | Static evaluation complete; controlled Albetros 1.1 + 5517 validation authorized; runtime `BLOCKED` before TCP | Safe endpoint/capture, Windows 11 environment, rights/dependency review |
| TD-1 | Client evidence and final selection | Exact candidate artifacts, provenance/rights, isolated Windows procedure | One source/client pair passes artifact/launch, auth, handoff/crypto, character/world, movement/jump and rights gates; final selection explicitly approved | `PARTIAL / BLOCKED`; static packet comparison complete, physical 5517 test `NOT RUN`, modified 5987 reserve | TD-0A, safe endpoint/bootstrap and physical runtime evidence |
| TD-2 | Durable private GMTest operations | Security/realm design, synthetic data | Private provisioned realm with isolated DB/config/secrets/logs/grants, allowlist/firewall, migrations, reset and tested backup/restore | In-memory descriptor/secret/RBAC/config/audit `TESTED FOUNDATION`; durable realm `MISSING` | Persistent storage, secret and backup design |
| TD-3 | Transport and edge controls | TD-2 and selected packet evidence | Existing socket gates plus packet count/type/state/rate controls, malformed/split/coalesced cases, reconnect and soak evidence | Authoritative Server loopback composition/start/connect/shutdown `PROCESS-LEVEL TESTED`; generic TCP/session layer `TESTED FOUNDATION`; adapter-aware controls `MISSING` | TD-1 packet state/length evidence |
| TD-4 | Persistence foundation | TD-2, approved schemas/security/backup model | Account/character/item migrations and transactional repositories pass concurrency, idempotency, restart, recovery and restore tests | Accounts PostgreSQL store/migration/password persistence `REAL-DATABASE TESTED`; Character/Item persistence remains `MISSING`; historical PostgreSQL Kernel D-044–D-053 superseded as mandatory package; Albetros modernization selected D-104–D-106; live DB acceptance pending | Character/Item gameplay data decisions; later backup/restore proof |
| TD-5 | Authentication, protocol and handoff | TD-1–TD-4 | Physical-client valid/invalid login, safe password verification, attempt policy, 1055/redirect, game crypto/handoff, expiry/replay/reconnect tests | Persistent Accounts + PBKDF2 + existing Authentication/Handoff composition `TESTED`; client packet adapter and physical login `BLOCKED` | Client vectors and selected protocol adapter |
| TD-6 | Character, world and movement | TD-4/TD-5 and client/map evidence | Create/select one character, enter Twin City, visibility/session/reconnect, authoritative walk/run/correction with two clients | `MISSING / BLOCKED` | Selected adapter, maps/assets, persistence |
| TD-7 | 5165-style Jump | TD-6 and measured 5165 reference | Authoritative distance/cadence/collision/correction plus two-client visual behavior passes approved fixtures | `BLOCKED` | Reference measurements and client movement/animation evidence |
| TD-8 | Gameplay runtime vertical slice | Approved GD-1–GD-6; TD-4–TD-7 | Six-class combat fixture, monster/EXP, inventory/equipment/drop/trade/upgrade/Reborn transaction and restart/recovery evidence | Narrow pure rules `TESTED FOUNDATION`; runtime `MISSING` | Approved formulas/economy and persistence/world |
| TD-9 | Durable admin, observability and security | TD-2/TD-4 and runtime evidence | Persistent staff identity/RBAC/audit/config, monitoring, correction/appeal, calibrated detector/action gates and recovery tests | In-memory command/RBAC/config and anti-cheat policy `TESTED FOUNDATION`; integrations `MISSING` | Durable audit/data; live world/combat signals |
| TD-10 | Content/event platform | TD-6–TD-9 plus approved GD-7–GD-10 | Team/Guild, Quest, Event, Boss-contribution and atomic reward engines; one bounded restart/idempotency/abuse fixture each | `MISSING`; architecture/backlog `DESIGN ONLY` | World/combat/economy/admin/security |
| TD-11 | Download-and-Run release and public operations | All prior gates and explicit owner approval | Compiled/versioned Game Server + Windows Client/Launcher; automatic setup/DB migrations; GUI Server Manager; integrity-checked differential patch delivery; server-side mandatory-version block for login/reconnect with English restart message; isolated patch tests; safe admin controls; clean-machine install/start; Windows/load/soak/security/restore evidence and deliberate Main promotion | Requirements `CONFIRMED`; implementation `BLOCKED BY POLICY` | Entire GMTest evidence chain and final source/client selection |

## Game Design

| ID | Area | Prerequisites | Acceptance criteria | Current status | Main dependencies |
| --- | --- | --- | --- | --- | --- |
| GD-0 | Rule/status registry | Direct owner decisions | Every rule has CONFIRMED/PROPOSED/UNDER REVIEW status; conflicts and open decisions are explicit | Current audit complete; continuous | `PROJECT_SPEC.md`, `DECISIONS.md` |
| GD-1 | Class balance and combat | Six confirmed classes; classic identity; skill evidence | Roles, strengths, weaknesses, counterplay, Reborn-combination risks, Archer Fly/structure behavior and measurable scenarios approved; formulas approved separately | Direction `CONFIRMED`; role/formula matrix `MISSING / UNDER REVIEW` | Client skill/animation limits; legacy evidence only as reference |
| GD-2 | Hunting and leveling | GD-1 plus monster/zone assumptions | Approved class bands for EXP/hour, monsters/minute, damage, drops, Silver and Reborn progress; each class has viable path | Measurement set `CONFIRMED`; values/model `MISSING` | Combat/monster assumptions and economy cohorts |
| GD-3 | Equipment, upgrades and Reborn application | Initial staged +9/-5, future +12/-7, max-two thresholds/free choice | Durable composition progress, same-type donors and Plus Stones, approved thresholds/materials, active-stage gate and atomic transactions; Reborn application | Scope `CONFIRMED` (D-069/D-070); exact values `UNDER REVIEW`; runtime progress pending | GD-1/GD-2 and economy model |
| GD-4 | Economy and reward model | GD-2/GD-3 | Source/sink ledger, cohort/percentile simulation, market rules, upgrade affordability, reward budgets and play-to-win audit approved | Guardrails `CONFIRMED`; numeric model `DESIGN ONLY / UNDER REVIEW` | Telemetry/simulation and content assumptions |
| GD-5 | VIP and Auto Hunt | GD-2/GD-4 plus security model | Manual drops unchanged; total-yield scenarios approved; time wallet, entitlement scope and final Auto Hunt penalty approved | Account-wide 30-day VIP, shared daily wallet/no rollover/stop conditions `CONFIRMED` D-122–D-125; prices/minutes/final penalty pending; `90%` test input only | Economy simulation and anti-abuse policy |
| GD-6 | Evolution Stages | GD-2–GD-5 and readiness telemetry design | Community/readiness gates, balance review, public community/individual overview, communication/rollback approved; no fixed interval/no wipe | All eight caps/Reborn rows `CONFIRMED` D-111/D-112; readiness categories D-114 confirmed; exact thresholds/content bundles and Owner activation pending; runtime unchanged | Economy/content/security readiness evidence |
| GD-7 | Events, Bosses, PvP and Guild Wars | GD-1/GD-4 plus team/guild concepts | For each selected fixture: purpose, entry, scoring, reward budget, abuse controls/dependencies; legitimate-participant gate and no-reward failure path approved | Catalogue and engine `DESIGN ONLY`; legitimacy direction `CONFIRMED`; rewards open | World/combat, Guild/Team, economy ledger |
| GD-8 | Security and abuse design | GD-1–GD-7 | Combat/economy/event threat models, evidence thresholds, action gates, appeal/correction and no weak-signal sanctions approved | Core anti-cheat policy `CONFIRMED / TESTED FOUNDATION`; live rules/integrations `PARTIAL` | Runtime authoritative signals and durable audit |
| GD-9 | Bug reports and suggestions | Admin/audit/reward governance | Intake/evidence/reproduction/test/admin review states, manual reward criteria, RBAC/audit/idempotency and privacy approved | Process direction `CONFIRMED`; implementation/rewards `MISSING / UNDER REVIEW` | Durable identity/audit and economy ledger |
| GD-10 | Quests, content and cosmetics | Client capability/rights plus GD-4/GD-6 | First bounded specification has purpose, entry, reward budget, abuse controls, dependencies, asset rights and fallback | Candidate backlog `PROPOSED` | Client assets/IDs, Quest/World platform |
| GD-11 | Continuous balance/readiness review | Telemetry from approved/running systems | Published stage/server overview, class/economy outlier review and controlled change process without routine wipes | Requirement direction `CONFIRMED`; mechanism `MISSING` | Observability, configuration and all design models |

## Corrected development order — proposal only

1. Owner reviews/approves this audit and roadmap; no implementation begins.
2. Complete GD-1 Class Balance & Combat Design v1.
3. Define GD-2 hunting/leveling measurements and GD-3 equipment/Reborn mechanics.
4. Build the GD-4 economy model, then evaluate GD-5 VIP/Auto Hunt total yield.
5. Finalize GD-6 Evolution readiness/caps and GD-7/GD-8 content/security rules.
6. Complete GD-9 community workflows and select one bounded GD-10 content spec.
7. Only after a separate implementation approval, resolve TD-0A and resume
   TD-1/TD-2/TD-3; then TD-4/TD-5, TD-6, TD-7, TD-8, TD-9, TD-10 and finally
   TD-11.

Design and technical evidence may later proceed in parallel only where their
dependencies permit. An approved design does not mean its implementation started;
a tested foundation does not mean its product-level acceptance gate passed.

## Historical owner-selected technical-decision task — superseded package

The Item Transaction Kernel v1 preparation at checkpoint `efe5c54` remains valid:
D-044–D-053 remain historical design inputs, not the required provider/implementation package. D-104–D-106/D-133 now govern Albetros persistence modernization; D-107 confirms character-owned city banks. Original proposal evidence remains preserved.

D-063 authorizes the bounded Albetros 1.1 + 5517 validation while preserving the
fresh foundation, but not a final source/client choice. Static comparison is now
complete. The smallest remaining practical operation is to establish a reviewed,
reversible endpoint method for the exact hash-pinned 5517 artifact and then run
the existing private Windows 11 seed-observation procedure. No C#, legacy build,
source merge or gameplay phase starts from this roadmap alone.

## Windows-first priority update — 2026-11-25

Owner approved prioritizing the real Windows client. Preserve shared server and browser test evidence, defer browser-only presentation tasks. TD-1 original-client gate remains blocked; candidate selection remains open. The standalone fresh WinForms login probe is a tested fallback, not a selected game client, original-protocol adapter or TD-1 completion. Next: authorized access to actual 5165 files and read-only candidate preflight, then isolated real-client login only when trust and private endpoint gates pass.

## Server-first clarification — 2026-11-25

Owner clarified real server functionality is the primary objective, with browser and Windows clients both legitimate testing surfaces. Continue bounded shared-domain/runtime work while original-client validation is blocked; neither test client alone proves a playable release. GMTest monster respawn is a tested bounded lifecycle, not production combat or TD-8 completion.

## Dual playable-client clarification — 2026-11-26

The owner reaffirmed D-039: both Windows and Browser are playable product
clients on one authoritative server and realm database. Browser work is not
merely a development harness. Preserve tested shared systems and browser
presentation; do not mistake diagnostic client coverage for original-client
compatibility or final gameplay. TD-1 remains the next priority gate: reuse the
existing original-client inventory and preflight evidence to identify a safe,
legitimately configurable candidate; then verify actual original-client login,
handoff and World Entry. Later shared-world acceptance must exercise both
clients together against the same server and durable character/item state.
No new implementation phase or candidate selection is authorized by this
clarification alone.
