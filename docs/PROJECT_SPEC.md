# Conquer Online — Classic Evolution: authoritative working specification

Updated 2026-12-10 from the user's direct requirements. This file contains
confirmed requirements. The eight-stage caps/Reborn table is approved; remaining event priorities, numerical economy values and content bundles are not silently promoted.

## Owner-approved additional implementation decisions — 2026-12-10 (D-104–D-133)

All 30 checklist II selections (31–60) are confirmed. Together with D-074–D-103, these are 60 confirmed owner checklist choices. Earlier rules remain unless expressly amended.

- **D-104 — Database engine:** Retain the existing Albetros MySQL-compatible database, optimize it and migrate only if demonstrably necessary. Supersedes D-045 as the selected engine direction; no provider switch or migration authorized now.
- **D-105 — Item transaction system:** Modernize the existing Albetros item owner with atomic transactions, idempotency, anti-dupe and audit; adapt useful parts of the old Kernel proposal. D-035/D-104; no second item writer. D-044–D-053 remain historical design inputs rather than an approved PostgreSQL implementation package.
- **D-106 — Item identity:** Retain compatible existing Item UIDs and add persistent operation IDs where needed. Supersedes mandatory UUIDv7 item identity in D-047; verify uniqueness, realm/ownership mapping and operation replay safety.
- **D-107 — Warehouse ownership:** Each Character owns a separate warehouse in each city; VIP remote access does not change ownership. D-036; resolves D-054 ownership choice only. Preserve manual access and one open city bank per session; lease implementation is an engineering choice.
- **D-108 — Full inventory and rewards:** Use a safe persistent Reward Claim list only for earned rewards; reject ground loot pickup when inventory has no space. D-035; no lost, duplicated or automatically banked items; exact claim capacity/expiry rules not approved.
- **D-109 — Trade and Market settlement:** Verified original Classic rules, double confirmation, atomic exchange, escrow where necessary, and safe return on cancellation/disconnect. D-035; exact binding/currency/expiry semantics require evidence; no new market gameplay implied.
- **D-110 — Ground loot ownership:** Use verified Classic ownership and pickup rules, server-side ownership timer and duplication protection. Exact ownership windows, party sharing and packet contracts remain evidence-based; D-108 full-inventory rejection applies.
- **D-111 — Evolution Stages 1–5:** Stage 1 +5/-1 no Reborn; Stage 2 +6/-1 First Reborn; Stage 3 +7/-3 First Reborn; Stage 4 +8/-3 Second Reborn; Stage 5 +9/-5 Second Reborn. D-006/D-070 resolved numeric caps and Reborn availability; D-002 eligibility unchanged. No stage activation or runtime cap change.
- **D-112 — Evolution Stages 6–8:** Stage 6 +10/-5; Stage 7 +11/-5; Stage 8 +12/-7; no third Reborn. D-028/D-070/D-072; separate readiness-gated steps; -7 remains gem-only.
- **D-113 — Seasonal progression:** Permanent global progression; seasons reset only seasonal rankings and competition scores, not Characters or Items. D-007; no routine wipes or seasonal power reset.
- **D-114 — Evolution readiness:** Mandatory stability, economy, community progress, balance, backup/restore and content readiness gates before Owner activation. D-083; exact measured thresholds and publication details still open. No automatic activation.
- **D-115 — Catch-up:** Help new and behind players through earlier-stage materials, quests and limited bonuses without free endgame gear. Exact rewards/limits require economy review and Owner approval.
- **D-116 — Content unlocks:** Distribute original quests, maps, bosses and events across Stages based on verified dependencies and economy modeling; approve concrete bundles separately. D-095; no specific bundle, new custom content or activation approved by this decision.
- **D-117 — Composition on equipped items:** Use verified original Classic rules; if clear evidence is absent, require unequip before composition. D-037/D-069; preserve existing ownership and atomic progress/consumption rules.
- **D-118 — Composition overflow:** Retain surplus progress on the same Item until the next permitted Stage, with limits and economy review; no free upgrade. D-069/D-111–D-112; no cap bypass or automatic free upgrade; exact overflow limits and thresholds remain open.
- **D-119 — Bound items:** Verified original Classic bind/unbind rules with server-side controls on trade, warehouse, donor and reward paths. No unverified transfer or unbinding permissions.
- **D-120 — Refinery family limits:** Stage-based access to refinery, purification, quenching and solidification with approved limited effects, materials and costs; no unapproved permanent combat power. D-085; exact effects, costs, duration and stage eligibility need approval.
- **D-121 — Economy simulation cohorts:** Simulate Casual, Regular and High-Activity with proposed weekly bands 5–10 / 10–20 / 20–35 hours; adjust from real tests. D-082; test inputs, not obligations or approved final grind targets.
- **D-122 — VIP entitlement:** Account-wide VIP; one shared daily Auto Hunt wallet across the Account, without multiplication through Characters. D-087/D-088; enforce account-level atomic time accounting.
- **D-123 — VIP duration:** 30-day VIP with server-side expiry; prices after balance review. D-087; no price or payment implementation approval beyond prior scope.
- **D-124 — Auto Hunt rollover:** Unused daily time does not roll over; wallet resets daily in a configured server timezone. Exact tier minutes and timezone configuration remain open.
- **D-125 — Auto Hunt stop conditions:** Stop at full inventory, disconnect, death or disallowed map; preserve unused time; no automatic banking. D-036/D-088/D-122–D-124; no time reset on reconnect or double spending.
- **D-126 — Multi-client and multi-account:** Permit legitimate manual multi-account/client use with server-side limits and anti-abuse controls, without parallel multiplication of VIP wallet or event rewards. Exact limits require evidence; no automation beyond approved VIP Auto Hunt or evasion of legitimacy gates.
- **D-127 — Event eligibility:** Retain minimum two legitimate participants with different public IPs; shared IP or suspicious sessions cannot bypass reward gate; allow manual review. D-031; IP alone does not prove identity; manual review is not authority to bypass the gate.
- **D-128 — Lottery and Poker controls:** Earned in-game currency only; no purchased currency or cash-out; server-side RNG, audit, entry limits and controlled reward budgets. D-086/D-090; exact odds, entry costs, limits and budgets still open.
- **D-129 — Social and subclass effects:** Retain approved systems, progression, social and cosmetic features; combat bonuses only if verified, approved and independent of Potency and prohibited permanent power. D-012/D-094; excluded classes/systems remain excluded; no automatic approval of combat bonuses.
- **D-130 — Community rewards:** Manual Owner/authorized staff approval after verification, reproduction and testing; cosmetics, titles or limited earned rewards with approved budget. D-032/D-033; suggestions must actually be implemented and tested; exact amounts and catalogue pending.
- **D-131 — Backup and disaster recovery:** Full backup at least daily, incremental/differential at least every three hours where supported, transaction logs/PITR, encrypted offsite copies and restore drills; exact RPO/RTO after testing. D-041; use provider-compatible mechanisms and preserve online recovery goals; no backup execution or external transfer authorized by this documentation step.
- **D-132 — Admin, AI Guide, security and tests:** Owner approves FAQ publication and gameplay changes; authorized staff confirm incidents under RBAC; two automated Test Server runs daily, exact times/retention/capacity after measurement; minimal privacy-safe client integrity telemetry. D-055–D-061/D-097/D-099; no autonomous FAQ publication, sanctions on unverified evidence or production mutation.
- **D-133 — Technical and release discretion:** Autonomously choose Browser transport, framework, schema/locking/migration design, testing tools and Server Manager implementation with evidence; no public deployment, destructive migration or gameplay change without separate approval. D-077/D-103/D-104; design and isolated development only within approved scope and safety gates. No Stage activation, database migration or public release from this checkpoint.

Owner checklist II (31–60) is confirmed in full, D-104–D-133. The selected database is the existing Albetros MySQL-compatible provider; modernize its item owner and retain compatible Item UIDs. D-044–D-053 are historical proposals, superseded as a mandatory PostgreSQL/kernel package, not approved wholesale. Reuse provider-neutral invariants only where verified and appropriate. D-054 character/city ownership is confirmed under D-107; its detailed lease design is delegated technical work, not evidence of implementation. The exact eight-stage cap/Reborn table is confirmed under D-111/D-112; mandatory readiness gates D-114 and explicit Owner activation D-083 remain. No Stage activation, schema migration, public deployment or numeric balance change authorized by this documentation checkpoint. D-133 delegates technical design within the approved scope; no new gameplay rules, destructive migration or public exposure without separate approval.

## Owner-approved complete implementation program — 2026-12-10 (D-074–D-103)

All 30 checklist selections were confirmed, none left unanswered. This current section and DECISIONS.md take precedence over conflicting historical target-selection and task-by-task approval language; exact unapproved parameters and operational release gates remain open.

- **D-074 — Gameplay baseline:** Classic 5165 gameplay + 5517 client + approved Evolution improvements. D-001/D-005/D-063/D-067; 5517 selected as target, not proof of full compatibility. Preserve original UI/behavior acceptance and signed realm.
- **D-075 — Server foundation:** Modernize the working Albetros server incrementally, using verified components. D-003/D-063/O-017: development foundation selected; preserve the modular C# core and other candidates. Dependency, rights, runtime and persistence qualification remain mandatory.
- **D-076 — Source reuse:** Use all compatible local sources, assets and mechanics with verified provenance and rights. D-004/D-073; no blind merge, duplicate gameplay owners or unauthorized asset distribution.
- **D-077 — Innovation:** Autonomous technical improvements; changes to gameplay rules require Owner approval. Preserve approved gameplay and safety invariants. Technical refactors/repairs do not require individual product approval.
- **D-078 — Character level cap:** Use the verified original Classic level cap. Exact numeric cap must be established by version-specific evidence; do not invent a cap.
- **D-079 — Reborn:** Use original Classic reset, inherited skill and attribute rules with existing approved Reborn eligibility. D-002: six classes, max two Reborns, Water Taoist first at 110, others 120, second at 130, free approved class choice; exact original behavior must be verified.
- **D-080 — Combat balance:** Verified original Classic formulas as baseline, with corrections after testing. D-025/D-030; proposed gameplay deviations need Owner approval under checklist 04; do not infer numeric formulas.
- **D-081 — PvP and PK:** Original Classic PvP, PK, safe zones and penalties with configurable map restrictions. Verify exact rules and preserve authoritative validation; no invented PK parameters.
- **D-082 — Economy rates:** Simulate Classic economy first, then obtain approval for exact EXP, Silver and item drop rates. D-011/D-030; numeric rates remain open.
- **D-083 — Evolution activation:** Community progress plus economy/server readiness and Owner approval. D-027/D-040/D-070; no automatic calendar activation or all-at-once cap changes. Exact stage thresholds remain open.
- **D-084 — Item enhancements:** Original composition, socket, gem and item upgrade mechanics with approved Plus/Minus caps and source rules. D-037/D-069–D-072; preserve same-type/handedness/class restrictions, persistent composition progress and event-only Plus Stone issuance.
- **D-085 — Refinery family:** Integrate refinery, purification, quenching and solidification with restrictions against unapproved permanent power. D-012/D-026; specific effects, limits, costs and eligibility still need evidence and gameplay approval.
- **D-086 — Lottery and Poker:** Both available using earned in-game currency only, with no real-money stakes. D-068/D-026; server-owned audited settlement; odds, eligibility, costs, rewards and economy budget remain open. No real-money funding or cash-out.
- **D-087 — VIP:** Paid VIP1–VIP3 with Auto Hunt and approved convenience benefits, without direct combat advantage. D-008/D-026/D-029; entitlement scope, price, duration and exact benefits remain open.
- **D-088 — Auto Hunt allowance:** Daily time wallet by VIP tier. D-008/D-029/O-005; exact daily minutes and reset/accounting rules remain open.
- **D-089 — Auto Hunt penalty:** Test 90% of normal drop rate; final value follows economy simulation. D-029; 90% is a test input only, not production balance; manual hunting uses normal drops.
- **D-090 — Real-money shop:** Only VIP and cosmetics; no direct or indirect sale of combat power. D-026 strengthened; no purchasable gameplay power via currency, items or reward paths.
- **D-091 — Event schedule:** Combination of daily, weekly, monthly and seasonal events. Exact times, recurrence per event and schedules remain open; D-031 legitimacy gate remains.
- **D-092 — Mount/Steed:** Steed Racing only, with temporary event mounts and equal starting stats. EVENT-ONLY; no everyday riding/use outside the designated event. Event duration, eligibility and exact mechanics remain open.
- **D-093 — Event rewards:** Stage-based rewards, approved reward tables and economy limits. D-031–D-033/D-071; legitimate participation, manual community reward approval and source restrictions unchanged.
- **D-094 — Social bonuses:** Full guild totem, arsenal, mentor and social functionality without Potency-based combat advantage. D-002/D-012/D-026; do not reintroduce unrelated unapproved permanent power; exact effects need qualification.
- **D-095 — Custom content:** Complete original applicable events and quests first, then develop new custom content. D-067; autonomous technical work allowed; new gameplay rules need Owner approval.
- **D-096 — Staff permissions:** Full GM/PM command catalog with individual permissions, deny-by-default and audit logs. D-017/D-018/D-020; shared server-side backend, no staff bypass.
- **D-097 — Anti-cheat:** Server-side validation plus client integrity checks, audit and existing sanctions policy. D-009/D-021; trusted evidence, privacy/security review and false-positive correction retained.
- **D-098 — Configuration:** GUI Server Manager with versioned settings, validation, safe hot reload and rollback. D-019/D-040/D-062; exact operational settings and reload boundaries remain open.
- **D-099 — AI and bug detection:** Develop AI NPC Guide and Automatic Bug Detection in parallel with core gameplay; approved English FAQ and isolated testing. D-055–D-061; no autonomous publication or production mutation.
- **D-100 — Client order:** Windows first, Browser in parallel where it does not slow core gameplay. D-039/D-062; both remain full playable release deliverables, same authoritative server/world/database.
- **D-101 — Website:** Full website/player portal: registration, downloads, rankings, news, account management, support, VIP and community. D-055/D-026; English and secure account/payment/permission boundaries.
- **D-102 — Release strategy:** Private testing → Closed Beta → Open Beta → Main, without routine progression wipes. D-007/D-015/D-016/D-042/D-062/D-064; every public exposure/promotion still requires explicit Owner approval and acceptance gates.
- **D-103 — Implementation authorization:** Autonomously continue all approved systems with clean builds, tests and GitHub checkpoints; no task-by-task confirmation. Amends D-073 approval gate for technical implementation inside approved scope only, including necessary fresh code after reuse/repair/alternative/adapt evidence. New gameplay, values, rights, trust, destructive actions and public release remain separately gated.

The Owner's immediately preceding approvals also confirm the full previously listed 94-area scope and all named additional reference features (including pets, detained items, flowers, pigeon, trade partners, quest jars, mentor contributions, guild advertising/alliances/totems, PK records, honor/race shops, VIP teleportation, dynamic rankings, Poker, Freeze War, Infection and TDM), subject to explicit exclusions and limits. Ninja is an approved playable class. Chi, Jiang/JiangHu, Monk and Pirate are excluded from implementation; Mount/Steed is EVENT-ONLY under D-092. No unapproved permanent-power system is introduced. Scope approval is not proof of source semantics, implementation, live acceptance, redistribution rights or numeric balance. Subclass functionality cannot reintroduce excluded or unapproved permanent power.

Keep all prior confirmed rules, including city-specific manual banking, 10:1 Meteor/DragonBall scroll conversion, D-031 legitimate participant gate, no routine wipes, six approved classes, two Reborns, display-only Potency, initial staged +9/-5 and future +12/-7, legal Minus source restrictions, and event-only Plus Stone issuance. The earlier provider-specific proposals are historical under checklist II; the eight-stage caps/Reborn availability are expressly approved, not activated. Exact rates, reward schedules, VIP prices/minutes, Lottery/Poker odds, server deployment and actual schema migrations are not implicitly approved. Product direction is confirmed; implementation status remains evidence-based in STATUS.md and FEATURE_COVERAGE_5517.md.

## Product vision — CONFIRMED

Build a stable, modular and maintainable C# Conquer Online private server intended
for eventual public use. The identity is Classic 5165 gameplay and atmosphere with
5165-style Jump, controlled long-term progression, a valuable player economy,
active PvP/PvE/Boss/Guild content and persistent characters without routine wipes.
It is not a copied legacy server and must not depend on blind source merging.

Both Windows and Browser are required playable Conquer Online clients, using the
same authoritative Game Server, World, gameplay systems and realm database
(D-039). They must support shared-world interaction and durable character and
item continuity. The original Windows client compatibility gate remains required;
GMTest browser and WinForms diagnostics are interim evidence, not final clients.

## Complete classic baseline plus Evolution extensions — CONFIRMED (D-067)

The final product is a full Classic 5165 Conquer Online server, not a custom
feature subset. All standard, applicable baseline functionality belongs in
the deliverable even when it was not individually enumerated by the owner.
The owner's named additions supplement existing functionality; if a feature
already exists and satisfies the specification, preserve and integrate it
rather than recreate it. Explicit owner changes take precedence over the
original behavior; explicit exclusions (D-012, D-037 as amended by D-068–D-072, and other confirmed
decisions) remain excluded.

Coverage must include the standard character/class/progression and combat
systems, maps/cities/travel/portals, NPCs/dialogue/quests/promotions, monsters
and bosses, skills/spells/weapon proficiencies, equipment/items/quality,
sockets/gems/durability/repair, currency/shops/market/vending/trade/storage,
social/chat/teams/friends/enemies, guilds/alliances/Guild War, PK/PvP and
death/revive/jail, and applicable classic events and supporting game
operations. These are scope families, not verified exact 5165 content lists
or claims of implementation. Establish exact baseline behavior from lawful
version-specific evidence; do not silently add later-version mechanics or
invent unapproved numeric balance, rewards or content. Preserve six final
classes, two Reborns, staged item caps (initial envelope +9/-5, future +12/-7), display-only Potency, play-to-win and no routine
wipes. All player-facing text remains English.

Use the existing roadmap and evidence matrix to record baseline and Evolution
coverage as preserved/reused, implemented, tested, missing or blocked. Both
playable clients must access the same authoritative server systems. A small
GMTest slice, build, or source-code presence is not proof of complete baseline
coverage. This scope requirement does not itself approve a specific legacy
source/client, unlicensed copying, unsafe execution, or public deployment.

## Client and source policy — CONFIRMED (D-074–D-077, D-103)

Classic 5165 gameplay with a 5517 client and approved Evolution extensions is the selected product target. Incrementally modernize the working Albetros foundation; preserve the fresh modular C# solution and tested contracts and all other candidates as reusable evidence. Modified 5987 is a reserve/reference, not the primary target. Target selection is not proof that any particular original binary, transport or final asset set is compatible, lawful or release-ready. Original-quality Windows presentation and genuine live compatibility remain acceptance requirements. Use verified compatible components from all available local sources with proven provenance and rights, not just one version. Never merge legacy sources wholesale or mix wire contracts blindly.

### Existing-source-first and autonomous implementation (D-073 as amended by D-103)

Inspect current owners and relevant saved evidence before creating code. Prefer reuse, focused repair, alternative existing implementations, then compatible adaptation. If no usable lawful solution remains, record the gap and proposed minimal implementation and tests; proceed autonomously for already-approved features and technical improvements. Do not require repeated approval per task. Changes to gameplay rules, unapproved feature scope or balance values require Owner approval; rights, trust, security, database safety and release gates are unchanged. Keep one authoritative owner per domain and checkpoint tested changes in STATUS.md. Historical evaluation-only phase gates are superseded only to the extent of this express development authorization; specific safety restrictions remain.

## Player-facing language — CONFIRMED

All player-visible content and interfaces use English: Windows and future Browser
clients, NPC dialogue, quests, skills, item text, events, system notifications,
website, support, bug-report interface and the future AI NPC Guide. Development
instructions and owner discussion may remain in Macedonian. Imported content must
pass an English-content review; legacy mixed-language strings are not accepted by
mere source reuse.

## Final release delivery — CONFIRMED acceptance requirement

The final product must be supplied as a functional, compiled and tested,
versioned **Download-and-Run** release. The owner is not required to compile C#,
edit source/configuration manually or run development commands. Final release
acceptance requires:

- a ready Game Server plus playable Windows Client and Launcher;
- a playable Browser Client connected to the same authoritative Game Server and
  realm, with cross-client gameplay acceptance;
- automatic safe first-run configuration and database initialization/migrations;
- a graphical Server Manager providing Start, Stop, Status, Backup and Logs;
- clear, least-privilege administrator controls;
- a versioned release archive; and
- a successful clean-machine installation and startup test.

### Deployment portability and remote login — CONFIRMED (2026-11-29)

The server must not depend on the owner's development PC, its drive paths, machine
name, local network, or ChatGPT/Codex. A versioned release must support installation
on a different suitable PC, VM or hosted server, with environment-specific settings
managed through supported setup/administration rather than source edits or rebuilds.
Separate listener bind addresses from the externally advertised realm endpoint.
Support administrator-configured LAN/public IP or DNS endpoints as appropriate to
the deployment, with authenticated transport and network/firewall configuration.
The same supported client and launcher must connect from different networks without
per-player manual file edits; endpoint changes use the supported realm configuration
or discovery/update mechanism. Preserve persistent character/account/item data through
documented backup/restore and migration. After authorized initial database setup,
routine startup uses least-privilege runtime authorization, not repeated root entry.
Acceptance includes clean installation on a second machine, endpoint reconfiguration
without recompilation, remote client login from another network, and restored character
continuity. Ambaroski and the isolated link-local endpoint are test-only.
This clarifies D-062; it does not authorize public exposure, security bypass or premature Main deployment. Development of approved systems is authorized separately by D-103.

All player-facing release text remains English. This is a future release gate,
not authorization to implement an installer, launcher or Server Manager during
client-compatibility validation.

The Automatic Client Patch System is also required before the first public
release. The Launcher must integrity-check patch artifacts and download only
files required by the installed client version. The Game Server must validate
the client version and block both login and reconnect when a mandatory patch is
missing. The player receives an English update message instructing them to
restart the Launcher. Every patch must pass isolated validation before public
distribution. Historical endpoint-research-only restrictions do not prevent approved Launcher/Patch development under D-103; trust and release gates remain.

## Gameplay rules — CONFIRMED

| Area | Required rule |
| --- | --- |
| Playable classes | Trojan, Warrior, Archer, Water Taoist, Fire Taoist, Ninja |
| Taoist advancement | Initial Taoist training chooses Water or Fire at level 40; it is not a seventh final class |
| Reborn count | Maximum 2 |
| First Reborn | Current Water Taoist at level 110; every other final class at level 120 |
| Second Reborn | Every class at level 130 |
| Reborn class choice | Free choice among all six final classes at every eligible Reborn, including Ninja |
| Equipment caps | Initial stage envelope up to +9/-5; progressive later unlocks up to absolute +12/-7 (D-070). Existing runtime remains +9/-5 until migrated |
| Potency | Display only; no damage, attack, defense, hit/avoid, PvP/PvE, skill or eligibility effect |
| VIP | None, VIP1, VIP2, VIP3; only VIP1..3 may use Auto Hunt |
| Jump | 5165-style behavior and appearance; exact timing/animation/collision require measured reference evidence |

The initial +9/-5 envelope is not available in full at launch: progressive
stage unlocks apply. Later +10/+11/+12 and Minus -7 are confirmed future
scope, not active availability. D-111/D-112 confirm all eight rows, D-114 confirms mandatory readiness gate categories, and exact thresholds remain `UNDER REVIEW`. Do not
invent a player level cap, Reborn reset level, jump constants, drop rates or
reward formulas.
Until reset behavior is separately approved, Reborn policy reports eligibility
and selected class without mutating a character. A Reborn may select Water/Fire
directly; level-40 specialization is for initial Taoist advancement.

## Class, combat and hunting direction — CONFIRMED / UNDER REVIEW

All six classes must have meaningful strengths, weaknesses and practical
counterplay. Balance work must cover damage, defense, agility, dodge, skills,
shields, healing, Stigma, range, cooldowns and every permitted Reborn class
combination. Exact roles, formulas, coefficients and skill values remain
`UNDER REVIEW`; no existing eligibility-policy test proves combat balance.

Archer Fly must not create unfair PvP dominance. Archer must retain classic
usefulness in hunting and when attacking approved poles/structures. Every class
must have viable EXP and farming paths. Validation must measure EXP/hour,
monsters/minute, damage, drops, Silver and Reborn progress, with the assumptions
and total time cost stated. Target bands are `UNDER REVIEW`.

## VIP and monetization — CONFIRMED / UNDER REVIEW

The server is play-to-win: real-money purchases must not grant direct combat
power. VIP is purchased with real money and may provide Auto Hunt with tier-
specific time limits. D-122–D-125 confirm account-wide 30-day entitlement, shared daily wallet without rollover, and stop conditions. Prices, tier minutes, exact benefits and final penalty remain `UNDER REVIEW`. Manual hunting uses the normal drop chance whether or not the
player owns VIP. While Auto Hunt is active, it receives a small drop penalty;
`90%` of the standard rate is only a `PROPOSED` test input, not a final balance
decision. Approval requires simulation of total farming income, including kills,
uptime, downtime, inventory and the time wallet—not only the drop multiplier.

Legitimate server-authorized Auto Hunt must not be treated as cheating, and every
tier remains subject to the same security policy as all other accounts.

## Anti-cheat policy — CONFIRMED

- The same rules apply to players, VIP accounts and staff; no privileged bypass.
- A first trusted confirmed incident creates one active warning and blocks the
  relevant gameplay actions.
- The player must disable the cheat and fully restart the client. Reconnect or
  restart does not reset the original five-minute remediation deadline.
- A fresh trusted recheck is required after restart. A clean recheck may release
  the block while retaining warning/audit history.
- A distinct second confirmed incident bans immediately without a new warning.
- A trusted confirmation that the original cheat remains at/after five minutes
  bans automatically. Missing evidence or a missed recheck is not confirmation.
- Duplicate delivery of the same incident is idempotent, not a new offense.
- Audit logs and an authorized false-positive correction/appeal mechanism are
  required. Correction must be separately audited and must not erase raw history.
- Lag, high ping, packet reordering and legitimate VIP Auto Hunt are not cheating
  evidence by themselves.

The implemented module currently decides policy from trusted evidence. Detection,
atomic persistence, action gates, scheduler, correction workflow and ban effects
are not yet implemented or live-tested.

## Economy and progression guardrails — CONFIRMED

Characters and earned progress persist; routine wipes are not a progression tool.
The economy should preserve meaningful Silver, Meteors, DragonBalls, compatible
equipment used as composition input, Gems, Tortoise Gems and event currencies
through controlled sources, trade and sinks. Plus Stones are retained as
composition materials (D-069). D-071 permits their creation only as approved
Event rewards, never manual or Auto Hunt drops. An initial +1 Stone reward is an
example, not a fixed reward table; stone tiers and quantities may change through
validated, versioned stage-aware reward configuration. No ordinary loot, shop,
lottery or other issuance route is authorized by this rule. Existing legally
issued stones may be consumed in Composition and follow the approved trade policy.
Lottery is required in-game content (D-068):
server-authoritative odds, entry costs, eligibility and reward settlement;
no real-money-funded direct combat power. Exact entry currency, odds, prizes,
limits and economic budget remain UNDER REVIEW.
Reaching each cap must leave goals in Guild War, PvP rank, bosses, achievements,
garments, titles and seasonal competition.

The initial Evolution envelope ends at +9/-5. Later stages may gradually unlock
+10, +11, +12 and Minus -7, never simultaneously all the way to the future
absolute +12/-7 ceiling (D-070). Active limits require a server-owned stage
snapshot across every item/reward/admin path. No automatic calendar unlock or
free equipment grant; existing runtime caps remain until safe implementation.
Chi, Jiang/JiangHu and unrelated permanent-power systems remain excluded unless
explicitly approved. Catch-up rewards play without free endgame gear. Exact
rates, costs, stage gates and rewards remain `UNDER REVIEW`.

## Minus sources and hunting restrictions — CONFIRMED (D-072)

Only reduction magnitudes 0, 1, 3, 5 and 7 are legal. Zero means no Minus;
-2, -4 and -6 are not valid item levels. All acquisition and upgrade paths
must enforce the active Evolution stage, without silently bypassing it.

| Minus | Approved acquisition routes | Hunting eligibility |
| --- | --- | --- |
| -1 | Eligible Reborn application, Super Tortoise Gem, hunting | Any applicable equipment type, very rare |
| -3 | Super Tortoise Gem; hunting exception for weapons only | Very rare weapons only |
| -5 | Super Tortoise Gem; hunting exception for weapons only | Weapons only; rarest Minus hunting category |
| -7 | Super Tortoise Gem only | Never |

No hunting drop may grant -3/-5 to armor, accessories or other non-weapon
equipment, nor -7 to any equipment. Manual and Auto Hunt share these source
restrictions; existing Auto Hunt penalty remains separate. Classic gem and
Reborn application details require version-specific evidence; gem quantities,
exact drop probabilities, eligible item catalogue and stage reward values
remain UNDER REVIEW. No free upgrades or retroactive item changes implied.

## Items, banking and conversion — CONFIRMED boundaries

- Every item has a unique identity, one owner and one valid location. Inventory,
  Bank, Equipment, Trade, Market, Loot, Composition, Scroll conversion and Rewards
  use one atomic/idempotent/concurrency-safe transaction path with critical audit.
- Each Character owns a separate bank in each city (D-107). VIP may select and access every city bank from
  anywhere, while the local Banker NPC opens that city's bank; both address the
  same selected concrete city-bank state. One bank may be open per game session;
  switching closes the previous one. Deposit/withdrawal are manual, and Auto Hunt
  never stores items automatically.
- Composition uses Plus Stones and same-type compatible equipment. Class-specific
  gear requires the same class and type; one-handed and two-handed families
  cannot cross. Each target has persistent server-owned progress tied to its
  item identity. Consume donors/stones and update progress/Plus atomically;
  advance when the approved threshold is met, subject to the active stage.
  Progress survives reconnect, restart and ownership transfer. Material point
  values, per-level thresholds, overflow limits, costs and exact catalogue mapping remain UNDER REVIEW. Surplus progress stays on the same item until the next permitted Stage, subject to limits and economy review (D-118); no free upgrade. Use verified Classic equipped-item behavior, otherwise require unequip (D-117). Both clients display authoritative progress.
- Meteor Scroll is exactly 10 Meteors and DragonBall Scroll exactly 10
  DragonBalls. VIP uses right-click anywhere; non-VIP uses the Market NPC. Both
  call the same central conversion transaction and may not create/lose value.

## Evolution governance — CONFIRMED caps and readiness categories

Evolution activation is driven by published community progress plus evidence that
the server, economy, balance and next content are ready. There is no mandatory
fixed calendar interval; a stage may unlock when approved readiness conditions
are met. Each activation requires a balance review and a progress overview for
the community and individual players. It raises an availability ceiling only,
never grants equipment or Reborn, and does not cause a routine character wipe.

All eight Stage rows are CONFIRMED by D-111/D-112, and mandatory readiness categories by D-114. Stage 5 ends the initial +9/-5 envelope; Stage 8 is the absolute +12/-7 ceiling. Exact thresholds, content bundles, rates and actual activation remain separately gated. D-113 preserves permanent progression; only seasonal ranking/competition scores reset. See `EVOLUTION_STAGES.md`.

## Event and community governance — CONFIRMED direction

- Under the current design, an event requires at least two distinct legitimate
  players with different public IP addresses plus account and session checks.
  Different IPs are required but are not proof of different humans.
- If the legitimate-participant gate is not met, the event does not issue an
  automatic reward. Exact identity, collusion, shared-network and privacy rules
  remain `UNDER REVIEW` within D-127: shared IP/suspicious sessions cannot bypass the gate; manual review permitted.
- A bug report requires logs, verification, reproduction, testing and admin
  review. Any reward is manually approved only after the report is confirmed.
- Every suggestion is recorded. An admin may manually approve a reward only after
  the suggestion has actually been implemented and tested.
- Event, bug and suggestion reward amounts/types remain `UNDER REVIEW` and must
  obey the play-to-win economy guardrails.

## Idea and content evidence — CONFIRMED LIMIT

The master handoff summarizes prior competitor research and says an original
134-concept Idea Atlas existed. That original document is not present in the
workspace, so no claim is made that all 134 concepts were read or verified.
Advertised competitor features are inspiration, not quality/functionality proof.

## Delivery and evidence rules — CONFIRMED

Keep source hashes and provenance, evaluate licenses before copying, and never
execute supplied unknown EXE/DLL, legacy builds, scripts or SQL. Separate
`IMPLEMENTED` from `TESTED`; Windows 11, real-client login, map entry, movement,
Old Jump and live enforcement require actual saved integration evidence.

The assistant owns coding, builds, tests and troubleshooting; the user does not
need C# knowledge. Open client/core/stage/economy decisions require options,
benefits, risks and a recommendation before final approval.

## Administration and operations — CONFIRMED / UNDER REVIEW

- Only the private GMTest/Development realm is allowed during the current phase.
  Main is an inactive future architecture target and cannot be started publicly
  without explicit owner approval.
- GMTest and future Main use separate databases, configuration, credentials,
  secrets, logs, staff grants and access boundaries. Test changes never flow
  automatically into Main.
- Owner, GM and individually configurable PM access uses server-side, realm-scoped
  RBAC with `deny unless explicitly allowed`. No staff role bypasses confirmed
  gameplay invariants, security policy or audit.
- Admin console/web/in-game adapters must share one validated command backend.
  Every staff action and permission change is attributed and audited.
- Game balance must become adjustable through typed, versioned configuration with
  bounds, preview, validation, history, staging, safe hot reload and rollback.
  Exact rates/ranges remain `UNDER REVIEW`.
- Logging is categorized/searchable and covers socket creation, drops, ground
  items, trade/market, sessions/auth, staff, configuration, economy, events,
  security and operations. Passwords, hashes, tokens, keys and secrets are never
  logged. Sensitive log access requires explicit permission.
- Security is defense-in-depth: authoritative state, strict parsing/limits,
  deadlines/rate limits, safe authentication/password storage, parameterized
  persistence, transaction/idempotency protection, least privilege, secret
  management, monitoring, backups and recovery. No claim of perfect security.

The detailed permission catalogue, configuration schemas, log retention, MFA/
identity provider and Main deployment topology remain proposed until implemented
and owner-approved where required.

## Future guide, incident and automated-test systems — CONFIRMED contracts

- The future AI NPC Guide answers only from an administrator-approved English FAQ.
  For an unknown question it returns no generated answer, stores the question in
  one central Guide Questions Log, and waits for review/classification/approval.
  AI may organize questions but cannot publish an answer autonomously.
- Automatic Bug Detection observes verifiable invalid states and exceptions,
  correlates structured logs/traces/audit evidence, identifies affected systems,
  distinguishes suspected from confirmed root cause and opens an incident linked
  to regression evidence. It cannot promise detection of every bug and cannot
  modify production code, database or character state.
- An isolated Test Server will have six automated class profiles (Trojan, Warrior,
  Archer, Water Taoist, Fire Taoist and Ninja), plus additional Reborn profiles.
  They use the same authoritative gameplay paths as real clients, never a second
  gameplay implementation.
- One configurable Test Orchestrator runs two scheduled sessions per day and the
  same authorized GM-triggered all-class, single-class and incident-reproduction
  jobs. Identical concurrent runs are deduplicated and every trigger/result is
  audited.
- Test database, accounts, characters, items, currency and transactions are
  isolated from Main. Test agents do not satisfy legitimate event participation.
  Production telemetry may open an incident; reproduction and destructive tests
  run only in Test. Results explicitly distinguish simulation, integration and
  physical-client evidence. `NOT REPRODUCED` is never reported as `FIXED`.

These are future implementation contracts, not evidence that an AI guide,
detector, dashboard, scheduler or automated player exists today.
