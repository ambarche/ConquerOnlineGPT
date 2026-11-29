# Conquer Online — Classic Evolution: authoritative working specification

Updated 2026-11-17 from the user's direct requirements. This file contains
confirmed requirements. Proposed progression stages, event priorities and economy
values live in their dedicated documents and are not silently promoted here.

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

## Client and source policy — CONFIRMED / UNDER REVIEW

Classic 5165 is the gameplay target. The client/wire version is **UNDER REVIEW**.
Locally inspected client evidence is 4267, 5517, modified 5987 and 6090. The owner
confirmed 5517 as the primary practical GMTest candidate and 5987 as the reserve;
the final client remains `UNDER REVIEW` until runtime compatibility evidence.
Drive also exposes metadata for archives labelled 5017, 5065, 5095, 5127, 5165,
5187, 5290, 5355, 5517, 5615 and 6090; an accessible archive name is not a
materialized or inspected client. A newer client is acceptable only if verified
behind an adapter without changing confirmed gameplay. No client is compatibility-
tested. `Protocol5165` is offline evidence tooling.

The final server foundation is `UNDER REVIEW`. The current fresh modular solution
and all its verified evidence are preserved, but it is not the finally approved
main core. Existing sources must be evaluated for safe reuse before more server
behavior is recreated. No blind folder merge is allowed: version labels, shared
packet IDs, code presence and author claims are not runtime or license proof.

### Mandatory existing-source-first development — CONFIRMED (D-073)

For each feature or defect, inspect the current owner and relevant saved
source/client evidence before creating code. Prefer working reuse, focused
repair, alternative existing implementations, then adaptation of compatible
parts. If none is usable, report the concrete gap, candidates checked, reason
for rejection, minimal proposed build and acceptance test. Obtain explicit
owner approval for that fresh feature before implementing it. Prior specific
approvals remain bounded; general continuation does not waive the gate.
Use the existing STATUS and evidence matrix to record decisions without
repeating completed audits. No duplicate owners, unsafe execution, copying
without rights, security bypass or change to approved gameplay.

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
This clarifies D-062; it does not authorize public exposure, security bypass, a new
implementation phase or premature Main deployment.

All player-facing release text remains English. This is a future release gate,
not authorization to implement an installer, launcher or Server Manager during
client-compatibility validation.

The Automatic Client Patch System is also required before the first public
release. The Launcher must integrity-check patch artifacts and download only
files required by the installed client version. The Game Server must validate
the client version and block both login and reconnect when a mandatory patch is
missing. The player receives an English update message instructing them to
restart the Launcher. Every patch must pass isolated validation before public
distribution. This requirement does not authorize Launcher/Patch implementation
during endpoint research.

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
scope, not active availability. Exact stage rows and readiness gates remain
`PROPOSED`/`UNDER REVIEW`. Do not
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
specific time limits, but prices, duration, entitlement model and limits are
`UNDER REVIEW`. Manual hunting uses the normal drop chance whether or not the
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
- Each city has a separate bank. VIP may select and access every city bank from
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
  values, per-level thresholds, overflow handling, costs and exact catalogue
  mapping remain UNDER REVIEW. Both clients display authoritative progress.
- Meteor Scroll is exactly 10 Meteors and DragonBall Scroll exactly 10
  DragonBalls. VIP uses right-click anywhere; non-VIP uses the Market NPC. Both
  call the same central conversion transaction and may not create/lose value.

## Evolution governance — CONFIRMED direction / PROPOSED values

Evolution activation is driven by published community progress plus evidence that
the server, economy, balance and next content are ready. There is no mandatory
fixed calendar interval; a stage may unlock when approved readiness conditions
are met. Each activation requires a balance review and a progress overview for
the community and individual players. It raises an availability ceiling only,
never grants equipment or Reborn, and does not cause a routine character wipe.

The exact Stage 1–5 cap table, targets, readiness thresholds and content bundles
remain `PROPOSED`/`UNDER REVIEW`. Stage 5 is the end of the initial +9/-5
envelope. Further sequential +10/+11/+12 and Minus -7 unlocks are confirmed
scope; exact later stage rows are not yet approved. See `EVOLUTION_STAGES.md`.

## Event and community governance — CONFIRMED direction

- Under the current design, an event requires at least two distinct legitimate
  players with different public IP addresses plus account and session checks.
  Different IPs are required but are not proof of different humans.
- If the legitimate-participant gate is not met, the event does not issue an
  automatic reward. Exact identity, collusion, shared-network and privacy rules
  remain `UNDER REVIEW`.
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
