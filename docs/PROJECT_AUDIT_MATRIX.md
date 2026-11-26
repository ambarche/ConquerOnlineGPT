# Classic Evolution — project audit matrix

> **2026-11-26 combined retained skills follow-up:** PR #105 merged, CI 194 checks passed. Physical native WinForms and Chrome on the same isolated PostgreSQL realm passed first-Reborn retained Cure (2→3 HP), Stigma (native hit 2 damage), both skills after browser reconnect and durable retained skill/equipment readback. Combined map/lease/cooldown regression passed; injured-Market negative and combined revive sequence remain additional acceptance gaps. Original-client login and production formulas remain unproven. See STATUS and native verification record.

> **2026-11-26 Market Jump follow-up:** Native WinForms Jump passes Twin City and Market, range/cooldown denial, native reconnect; Chrome same-account Market readback, jump, return and PostgreSQL position persistence pass. Explicit blocked-tile denial on both maps verified after first run lacked blocked adjacent spawn tiles. No runtime changes, no measured 5165 parity or original-client login. See STATUS and native verification record.

> **2026-11-26 combined first Reborn follow-up:** Physical Windows and Chrome acceptance passed Water Taoist level 110→Ninja level 15, first Reborn count 1, same equipment ID revision 1→2 returned to inventory, retained Cure/Stigma and excluded HealingRain confirmed by PostgreSQL. Both GUIs show second-Reborn level 130 requirement. No runtime changes; active retained skill casting, complete lineage support, second-Reborn execution, native Market Jump and original client login remain open. See STATUS and native verification record.

> **2026-11-26 cross-client composed trade follow-up:** Exact PR #104 runtime verified on Windows and Chrome with real PostgreSQL. An earned +1 item transferred through existing Trade after cross-map acceptance denial and same-map consent, revision 0→1→2, same ID, exclusive recipient ownership after both reconnect. No runtime changes or redundant CI rerun. Native Reborn/Market Jump and original client login remain open. See STATUS and native verification record.

> **2026-11-26 PR #104 Windows composition follow-up:** Native GMTest Composition target/donor controls now pass earned item +1, consumption confirmation, out-of-range denial and same-ID/revision persistence on actual Windows with PostgreSQL. 193 CI checks pass. No production points or Plus Stone issuance added. Native combined cross-client trade, Reborn and Market Jump acceptance remain open; original Conquer login remains BLOCKED. See STATUS and native verification record.

> **2026-11-26 PR #103 Windows travel follow-up:** Native GMTest NPC Talk/Close/Travel and Market scroll controls now pass both Meteor and DragonBall round trips on actual Windows and local pinned maps with PostgreSQL persistence. 193 CI checks pass. Existing World and Items owners unchanged; Windows composition control remains missing, native trade/Reborn in latest combined batch and Market-side Jump not yet accepted, original client login remains BLOCKED. See STATUS and native verification record.

> **2026-11-26 PR #102 physical Windows follow-up:** Combined GMTest now has integrated warehouse/shop/composition, progression, Reborn and test Jump (CI 45877414142). Native WinForms control-event acceptance on the exact merged checkpoint passed login/create/select, movement, combat, loot, equip/unequip, warehouse, shop, Jump and reconnect with real PostgreSQL. NPC travel and composition controls are missing in native GUI; scroll interaction targets Test Guide rather than Millionaire Lee in combined Market. Trade/Reborn native controls present but not exercised in this run. Original Windows Conquer client, production catalogue and Classic Jump parity remain unverified. See latest STATUS and native verification record.

> **2026-11-26 bounded runtime evidence update:** The historical audit below is retained for traceability, not a current implementation inventory. Since the 2026-11-16 checkpoint, GMTest has real PostgreSQL character persistence, shared world entry/movement, bounded monster combat and rewards, inventory/equipment, warehouse/trade and Reborn transitions; see current STATUS for their individual evidence boundaries. Original Windows client compatibility and production gameplay remain unproven. The Pheasant follow-up verifies 5165/5517 map geometry and the existing test hunting loop (two WebSocket clients, real PostgreSQL, pickup idempotency and server restart) on checkpoint `3ff3767`; it does not establish production monster stats, reference spawn activation, asset reuse rights, GUI acceptance or latest-HEAD runtime. Use the current STATUS and existing verification record before marking any system missing or rebuilding it.

Updated 2026-11-16 from the clean checkpoint `6b3c3be`. This is a documentation-
only audit. No C# source, project structure or configuration was changed, and the
previous 214 tests were not repeated. Recorded evidence is cited from
`verification/RESULTS.md`; it must not be expanded into claims that were not run.

## Classification rules

- `IMPLEMENTED / TESTED` means code exists and the recorded automated evidence
  exercised its stated boundary.
- `IMPLEMENTED / NOT RUNTIME-TESTED` means an artifact exists but its target
  platform or physical-client procedure has not run.
- `INFRASTRUCTURE ONLY` means a tested building block exists but is not composed
  into a playable server/runtime system.
- `DESIGN ONLY` means requirements or architecture exist without runtime code.
- `MISSING` means the required capability is absent.
- `CLIENT-DEPENDENT` means safe implementation waits for physical evidence or a
  final versioned client/adapter decision.

## 1. Implemented and tested

| Area | What the evidence proves | Boundary that it does not prove |
| --- | --- | --- |
| Core/configuration | Profile loading, candidate metadata and invariant validation | No deployed realm or live client |
| Gameplay policies | Six-class set, Taoist branch threshold, Reborn eligibility/max/free class choice, +9/-5 guards, VIP Auto Hunt eligibility and display-only Potency | No character mutation, combat formula, inventory, Auto Hunt loop or Reborn transaction |
| Damage application | Applying an already-computed hit | No targeting, attack/defense, skill, dodge or class-balance formula |
| Anti-cheat policy | Deterministic warning/deadline/restart/recheck/history decisions and snapshots from trusted evidence | No detector, durable case store, action interception, ban delivery or appeal UI |
| Protocol5165 | Offline candidate envelope/framing decoder | No selected-client protocol or compatibility |
| Protocol5517 | Exact confirmed 1059 seed bytes, strict already-decrypted 28-byte 1052 body parser and sanitized observation behavior | No credential request parser, password crypto, 1055 response, redirect, DH/game crypto or login |
| Transport | Partial I/O, socket adapter, loopback TCP listener/session supervision, deadlines, byte/concurrency/per-address limits, overload handling, short load fixture and graceful drain | No Conquer packet/state/rate rules or production composition |
| Handoff | In-memory, expiring, one-use tickets | No restart durability, distributed use or physical-client redirect |
| Authentication | Protocol-neutral service/contracts, uniform credential failures, audit port and handoff issue through test doubles | No persistent account store, selected password algorithm, client packet adapter or durable lockout |
| Operations | Strict private GMTest descriptor, secret references/provider boundary, realm-scoped deny-by-default RBAC, audited command boundary and versioned in-memory integer configuration | No provisioned realm, durable identity/config/audit store, panel or production deployment |
| GMTest observation | Loopback host pieces send the seed and record only a sanitized reply-byte count; one real loopback connection test passed | Synthetic loopback is not a physical 5517 connection or login |
| Combined GMTest Hunting + Market equipment and trade | Existing equipment and trade owners enabled in the combined realm. Local PostgreSQL equipment and scroll/travel checks passed. The current `STATUS.md` checkpoint and its PR checks track combined Chrome and same-map WebSocket trade acceptance. | Production catalogue, native Windows runtime, production combat or rates |
| Combined GMTest services, progression and Jump | Existing Test Guide gates warehouse, shop, composition and Reborn in the same persistent hunting and travel realm. The local published process passed PostgreSQL login, handoff, character selection and entry with the combined configuration. See current `STATUS.md` for the extended Chrome, authenticated WebSocket and database acceptance. | Production town banks, item and shop catalogues, event issuance, stage activation, class attributes and skill advancement, original Jump parity or original Windows client login |

Recorded last full verification: locked restore and Release build for 20 projects,
0 warnings/errors, and 214/214 automated tests passed with 0 failed or skipped on
Debian 13/.NET 10. This audit did not rerun them.

## 2. Implemented but not runtime-tested

| Artifact | Current state | Required evidence |
| --- | --- | --- |
| `Prepare-GMTest.ps1` | Authored and statically reviewed; `NOT RUN` | Exact Windows 11 artifact/hash/dependency run |
| `Start-LoginObservation.ps1` | Authored and statically reviewed; `NOT RUN` | Loopback-only Windows 11 host run and sanitized output |
| Complete physical-client GMTest procedure | Documented; physical client was never launched | Safe endpoint configuration plus manual client run in isolated Windows GMTest |

No known fresh C# library is wholly outside automated coverage, but coverage of a
pure component does not validate its absent runtime composition. The GMTest host
`--help` path ran on Linux; that is not a Windows/client test.

## 3. Infrastructure only

| Foundation | Usable building block | Missing composition |
| --- | --- | --- |
| Preserved fresh modular foundation | Clean domain and adapter boundaries; only current tested codebase | Playable composition root and final foundation approval; legacy/hybrid bake-off remains open |
| Transport | Generic bounded TCP/session foundation | Versioned packet state machine and live auth/game listeners |
| Authentication + Handoff | Protocol-neutral orchestration | Persistent accounts, client crypto/packets and redirect |
| Operations/RBAC/config/audit | In-memory control-plane foundations | Durable stores, staff identity, UI/console adapter and deployment |
| GMTest | Strict descriptor and seed-observation host | Provisioned DB/secrets/firewall/allowlist/reset/backup and full realm |
| Anti-cheat | Trusted-evidence policy engine | Detectors, durable evidence, gameplay gates, sanctions and correction workflow |
| Gameplay | Isolated invariant/eligibility policies | Character/world/combat/equipment/economy runtime |

## 4. Design only

| Area | Existing design evidence | Status |
| --- | --- | --- |
| Bounded contexts | Characters, World, Combat, Equipment, Persistence, Events, Bosses, Guilds/Teams, VIP, Content, Web/Admin, Observability | `DESIGN ONLY` |
| Class/combat balance | Required strengths, weaknesses, counterplay, Archer guardrails and measurement dimensions | Direction `CONFIRMED`; exact roles/formulas `UNDER REVIEW` |
| Evolution | Community/readiness governance and proposed Stage 1–5 envelope | Governance direction `CONFIRMED`; caps/targets `PROPOSED` |
| Economy/progression | Source/sink, market, upgrade and reward-budget guardrails | Guardrails only; all numerical models `UNDER REVIEW` |
| Events/Boss/PvP/Guild/PvE | Candidate catalogue and reusable-engine concept | `PROPOSED`; no runtime engine/content |
| VIP/Auto Hunt economy | Eligibility, manual-drop invariant, penalty direction and simulation needs | Direction partly `CONFIRMED`; time/final rate open |
| Bug reports/suggestions | Evidence/review/manual-reward workflows | Process requirement only; no service/UI/persistence |
| Automatic incidents/Test Orchestrator | Evidence correlation, six class profiles, two daily sessions and shared GM-triggered execution | Confirmed future contracts; no detector/store/scheduler/agents/dashboard |
| AI NPC Guide | Approved-English-FAQ-only and unknown-question review workflow | Confirmed future contract; no knowledge store/NPC/admin UI |
| Logging/security/admin | Target categories, redaction, command/RBAC/config architecture | Design plus narrow in-memory foundations; no durable operation |

## 5. Missing

| Capability group | Missing work |
| --- | --- |
| Persistence | Database, migrations, transactional repositories, account/character/item state, restart/recovery and tested backup/restore |
| Real login | Credential request decoder, verified password protection/verification, attempt limiter, 1055 response, redirect and game handshake/crypto |
| Character/world | Create/select, Twin City/map loading, visibility, sessions, reconnect and authoritative movement/collision |
| Old Jump | Measured 5065 reference, server rules and two-client visual/correction validation |
| Gameplay runtime | Targeting, combat/skill formulas, monsters/EXP, items/inventory/equipment, drops, trade, upgrades and Reborn application/reset |
| Economy/progression | Approved rates/recipes, simulation, telemetry, reward ledger, market/offline stalls and Stage manager |
| Social/content | Teams, guild persistence, NPC/quest engine, Event/Boss/Guild/PvP/PvE engines and content fixtures |
| VIP | Entitlement persistence, time wallet, Auto Hunt loop, penalty accounting and abuse controls |
| Security/operations | Live detectors, action gates, sanction delivery, durable audit/correction, admin UI, monitoring, restore and incident-response evidence |
| Community workflows | Bug/suggestion intake, evidence links, review state, manual reward transaction and audit |
| Automated quality operations | Incident store/detectors, one Test Orchestrator, six class profiles, scheduled/manual execution, evidence dashboard and Test isolation integration |
| Guide knowledge | Approved FAQ store, Guide Questions Log, review/publication commands and English-content validation |

## 6. Dependent on final client and protocol adapter

| Decision/evidence gate | What waits for it |
| --- | --- |
| Endpoint/bootstrap and Windows launch behavior | First physical TCP observation and repeatable GMTest procedure |
| Login request length/cipher/password transformation | Credential parsing and authentication adapter |
| 1055 total response and redirect semantics | Safe auth success/failure and game handoff |
| DH/key/IV/framing transitions | Game listener and post-handoff packet state |
| Character/world-entry packet contracts | Create/select, entity spawn and Twin City entry |
| Walk/run/jump packet contracts and client correction | Movement and measured Old Jump |
| Profession/item/skill/garment IDs plus map/UI/assets | Six-class presentation, equipment/content and later cosmetics |
| Rights/provenance/distribution decision | Final client selection and public packaging |

5517 remains the primary test candidate and modified 5987 the reserve. Neither is
declared compatible or final. A shared packet ID or nearby source version is not
enough to pass any of these gates.

## Corrected checkpoint interpretation

| Historical label | Accurate interpretation |
| --- | --- |
| Source/client audit | Static inventory is complete for available evidence; rights, Windows runtime, final client and compatibility remain open |
| Phase 5 | GMTest/transport/auth/operations **foundation** checkpoint; not a deployed GMTest realm or full networking/login stack |
| Phase 6 — First Real Client Connection | Seed-observation code/documentation checkpoint; the stated real-client milestone was **not reached** |
| Gameplay foundation | Only narrow pure policies are tested; playable combat/items/Reborn/leveling are missing |
| Admin/configuration | In-memory tested foundation; not an operational durable admin system |
| Event/progression/advanced phases | Design/backlog only; not started as runtime implementation |

