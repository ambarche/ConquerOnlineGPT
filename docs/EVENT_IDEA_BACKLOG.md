# REFERENCE-ONLY - superseded by docs/INTEGRATION_BACKLOG.md
Parked custom work; consult only for packages 14 or 18.

# Classic Evolution — Event, Boss, PvP and Guild backlog

Updated 2026-11-16. Every content item here is **PROPOSED** unless explicitly
marked otherwise. The original 134-concept Idea Atlas is not present; this backlog
contains only the systems named in the user's master handoff. Competitor marketing
was not treated as proof that an event is functional or balanced.

Priority: `P0` engine prerequisite, `P1` first validated content, `P2` later core
content, `P3` experimental/endgame. Complexity: `S`, `M`, `L`, `XL`. Stage values
ending in `?` are proposals tied to the unapproved Evolution model.

Dependency codes: `E` Event Engine, `W` world/instances/maps, `C` combat,
`T` teams, `G` guilds, `B` Boss contribution engine, `Q` quest/content engine,
`R` atomic rewards/economy, `S` season/ranking, `A` admin/announcement controls.

Protection codes: `P-AFK` active-participation checks, `P-ALT` account/device/
relationship review without assuming shared network means abuse, `P-WIN` win-trade
signals and repeat-pair limits, `P-IDEM` idempotent reward transaction, `P-CONTRIB`
server-authoritative contribution, `P-SNAP` roster/gear snapshot, `P-LEASH`
authoritative area/path boundaries, `P-RATE` per-account cadence/cooldown.

## Global participant/reward gate — CONFIRMED current design

- An event starts only with at least two distinct legitimate players using
  eligible accounts/sessions and different observed public IP addresses.
- A different public IP is required by the current design but is not proof of a
  different human. Account/session checks and approved participation/relationship
  checks are additional requirements; proxy, NAT/shared-household, privacy and
  collusion rules remain `UNDER REVIEW`.
- If the minimum is not met, the event does not start. If legitimacy fails before
  settlement, no automatic winner/reward is issued; cancellation or admin review
  must follow the later approved lifecycle.
- Reward decisions must remain server-authoritative, audited and idempotent. Exact
  Boss/PvP/Guild/PvE reward amounts and types remain `UNDER REVIEW`.

This gate applies to every candidate below and is additional to `P-AFK`, `P-ALT`,
`P-WIN` and content-specific entry rules. Detailed process and the separate bug/
suggestion workflows are in `COMMUNITY_GOVERNANCE.md`.

## P0 Event Engine — PROPOSED

| Component | Purpose and rules | Entry / rewards | Protection / dependencies | Complexity / priority |
| --- | --- | --- | --- | --- |
| Scheduler | UTC/monotonic lifecycle: planned, registration, running, settling, completed/cancelled | No direct reward; drives all events | Persisted state, restart reconciliation, duplicate-start guard | L / P0 |
| Registration/eligibility | Declarative level/class/Reborn/stage/team/guild/cooldown rules with reason codes | Produces immutable participant ticket | Atomic capacity, no client-trusted eligibility, `E,R` | M / P0 |
| Instance coordinator | Own map allocation, admission, evacuation and cleanup | Valid ticket only | Bounded instances, crash cleanup, `W,E` | L / P0 |
| Team/guild snapshot | Freeze roster/leadership/eligibility at configured boundary | Event-specific | `P-SNAP`, prevent mid-event hopping, `T,G` | M / P0 |
| Scoreboard | Typed score events and deterministic tie-breaks | Read model only | Server-authoritative, append-only audit, replay test | L / P0 |
| Reward settlement | One durable settlement per participant/team/guild | Event-specific budget | `P-IDEM`, atomic inventory/mail fallback, `R` | L / P0 |
| Event audit log | Lifecycle, admin actions, scores, eligibility, reward decisions | Authorized review/export | Tamper-evident retention and privacy boundaries | M / P0 |
| Anti-abuse policy | Reusable AFK/alt/win-trade/collusion/rate checks with review flags | Never bans from weak signal alone | Trusted evidence and appeal link, `E,AntiCheat` | L / P0 |
| Admin control | Schedule, pause, cancel, settle/retry, inspect; no arbitrary silent winner edit | Privileged audited commands | Dual confirmation for destructive settlement changes | M / P0 |
| Announcements | Local/global registration/start/result templates | No reward | Rate limit, localization, no untrusted formatting | S / P0 |

First engine acceptance: one synthetic event enforces the legitimate-participant
gate, refuses start/reward below it, survives restart, refuses duplicate
registration/reward, resolves a tie deterministically, cleans its instance and
replays its score/audit history.

## Boss contribution engine — PROPOSED P0

Purpose: replace last-hit-only ownership with auditable participation. Candidate
signals are valid damage, tanked threat/damage under rules, support/healing to
eligible participants, mechanics/objectives, survival and active time. Weights,
caps and eligibility thresholds are `UNDER REVIEW`.

Rules required before any boss reward:

- server-owned encounter ID, participant eligibility and contribution ledger;
- contribution cannot be client-declared and must ignore invalid/self-generated
  interactions;
- per-account reward settlement with `P-IDEM`, `P-AFK`, `P-ALT`, `P-CONTRIB`;
- group/guild sharing policy and minimum participation explicitly configured;
- encounter leash/reset, timeout and disconnect/rejoin behavior tested;
- reward budget comes from `ECONOMY_DESIGN.md`; last hit may grant recognition,
  never the entire economic reward by default.

Dependencies: `E,W,C,R`; complexity `XL`; priority `P0` before advanced bosses.

## Guild systems

| System | Purpose / core rules | Entry | Reward direction | Protection / dependencies | C / P / Stage |
| --- | --- | --- | --- | --- | --- |
| Classic Guild War | Hold/attack classic objective in scheduled war | Eligible snapshotted guild roster | Prestige, controlled guild fund/materials, cosmetics | `P-SNAP,P-AFK,P-IDEM`; `E,W,C,G,R` | L / P1 / S1? |
| Elite Guild War | Higher-skill bracket with stricter qualification | Ranked/qualified guild roster | Titles, cosmetics, bounded seasonal rewards | `P-WIN,P-SNAP`; `E,W,C,G,R,S` | L / P2 / S2? |
| City Wars | Multiple city objectives and ownership period | Guild registration; population cap | City prestige/services, bounded tax design later | `P-SNAP,P-ALT,P-IDEM`; `E,W,G,R` | XL / P2 / S4? |
| Twin Poles | Two-objective control forcing split tactics | Guild/team cap | Prestige/tokens | `P-AFK,P-LEASH`; `E,W,C,G,R` | L / P2 / S2? |
| Intense War | Short high-pressure objective rounds | Qualified guild teams | Cosmetics/rank/event token budget | `P-WIN,P-AFK`; `E,W,C,G,R` | L / P2 / S3? |
| Guild Boss War | Compete on boss objectives/contribution, not only last hit | Registered guild roster | Guild PvE prestige and contribution rewards | `P-CONTRIB,P-ALT,P-IDEM`; `E,B,G,R` | L / P1 / S2? |
| Guild Champions League | Scheduled league with standings/playoffs | Stable roster windows | Seasonal trophy/title/cosmetics | `P-WIN,P-SNAP`; `E,G,S,R` | XL / P3 / S4? |
| Guild Castle Siege | Attacker/defender siege objectives | Qualified guilds; roster lock | Castle prestige/services, cosmetic banners | `P-SNAP,P-LEASH`; `E,W,C,G,R` | XL / P3 / S4? |
| Guild Caravan War | Escort/intercept cargo with route objectives | Guild teams, role limits | Bounded guild resources/prestige | `P-ALT,P-LEASH,P-CONTRIB`; `E,W,G,R` | XL / P3 / S4? |
| Territory Championship | Multi-event territory season/finale | Qualified guilds from prior results | Seasonal territory title/cosmetics | `P-WIN,P-SNAP,P-IDEM`; `E,W,G,S,R` | XL / P3 / S5? |

## PvP systems

| System | Purpose / core rules | Entry | Reward direction | Protection / dependencies | C / P / Stage |
| --- | --- | --- | --- | --- | --- |
| 1v1 Arena | Best-of/round duel with deterministic timeout/tie rules | Level/stage bracket | Rank, prestige, cosmetics, bounded tokens | `P-WIN,P-AFK`; `E,W,C,R` | M / P1 / S1? |
| 2v2 / 3v3 | Small-team coordination, fixed roster per match | Team registration/MM bracket | Team rank/cosmetics | `P-WIN,P-SNAP`; `E,W,C,T,R` | L / P2 / S2? |
| Team PK | Classic team elimination/score event | Registered team | Prestige/tokens | `P-AFK,P-SNAP`; `E,W,C,T,R` | L / P1 / S2? |
| Class PK | Separate bracket for each confirmed class | Class/level/stage validation | Class title/cosmetic; no permanent power | `P-WIN,P-AFK`; `E,W,C,R` | M / P1 / S1? |
| Elite PK | Qualified high-level elimination | Qualification/rank | Prestige/cosmetics | `P-WIN,P-SNAP`; `E,W,C,S,R` | L / P2 / S3? |
| Last Man Standing | Free-for-all survival with shrinking/timeout rules | Capacity-limited registration | Prestige and bounded token reward | `P-ALT,P-AFK,P-LEASH`; `E,W,C,R` | L / P2 / S2? |
| Capture the Flag | Team objective score, kills secondary | Balanced teams | Team rank/cosmetics/tokens | `P-WIN,P-AFK`; `E,W,C,T,R` | L / P2 / S3? |
| King of the Hill | Timed area control with contested scoring | Team/solo variant chosen later | Prestige/tokens | `P-AFK,P-LEASH`; `E,W,C,T,R` | L / P2 / S3? |
| Equalized PvP Arena | Normalize approved stats/gear temporarily | Opt-in bracket; snapshot/restore | Skill rank/cosmetics only | `P-SNAP,P-IDEM`; `E,W,C,R` | XL / P3 / S4? |
| Rookie Tournament | Protected early-progression bracket | Account/character/gear eligibility | Starter cosmetics, bounded catch-up tokens | `P-ALT,P-SNAP`; `E,W,C,R` | M / P1 / S1? |
| Fastblade / ScentSword | Weapon/skill-restricted accuracy tournament | Valid skill/equipment loadout | Weapon title/cosmetic | `P-SNAP,P-WIN`; `E,W,C,R` | M / P2 / S2? |
| Seasonal PvP League | Multi-week standings across approved formats | Placement/roster windows | Seasonal title/cosmetics, no new power | `P-WIN,P-ALT,P-IDEM`; `E,S,R` | XL / P3 / S5? |

## Boss systems

All require the P0 contribution engine and an approved economy budget.

| System | Purpose / core rules | Entry | Reward direction | Protection / dependencies | C / P / Stage |
| --- | --- | --- | --- | --- | --- |
| Classic Mini Bosses | Frequent open-world classic encounters | Map/level eligibility | Small material budget, rare cosmetic chance | `P-CONTRIB,P-RATE`; `B,W,C,R` | M / P1 / S1? |
| World Bosses | Scheduled server-wide encounter | Open eligible players; capacity policy | Contribution tiers, prestige, controlled rare drops | `P-CONTRIB,P-ALT,P-IDEM`; `E,B,W,C,R` | L / P2 / S4? |
| Guild Bosses | Cooperative guild encounter | Snapshotted guild roster | Guild/individual contribution rewards | `P-CONTRIB,P-SNAP`; `B,G,R` | L / P1 / S2? |
| Dungeon Bosses | Instanced mechanic encounter | Party ticket/prerequisites | Instance-budget materials/cosmetics | `P-CONTRIB,P-IDEM`; `E,B,W,T,R` | L / P2 / S3? |
| Boss Chains | Sequential bosses with checkpoint/failure rules | Party/guild chain ticket | Escalating bounded chest/achievement | `P-IDEM,P-SNAP`; `E,B,W,Q,R` | XL / P3 / S3? |
| Boss Invasions | Timed multiple-map spawn/objective defense | Server event registration/open zones | Contribution/event tokens | `P-CONTRIB,P-LEASH`; `E,B,W,R` | XL / P3 / S4? |
| Shield / Crystal Bosses | Break shield/crystals before damage phase | Encounter eligibility | Mechanic contribution rewards | `P-CONTRIB,P-AFK`; `B,W,C,R` | L / P2 / S3? |
| Summoner Bosses | Adds/summons require target priority | Party/zone eligibility | Contribution tiers | `P-CONTRIB,P-LEASH`; `B,W,C,R` | L / P2 / S3? |
| Berserk Bosses | Telegraph/enrage survival and damage check | Gear/stage gate after balance approval | Prestige/material budget | `P-CONTRIB,P-AFK`; `B,W,C,R` | L / P3 / S4? |
| Puzzle Bosses | Combat plus ordered/environment mechanics | Party prerequisites | Achievement/cosmetic plus bounded drops | `P-CONTRIB,P-IDEM`; `B,W,Q,R` | XL / P3 / S4? |
| Final Dragon Boss | Stage-finale multi-phase encounter | Stage/story prerequisites | Finale title/cosmetics, tightly budgeted materials | `P-CONTRIB,P-SNAP,P-IDEM`; `E,B,W,Q,R` | XL / P3 / S5? |
| Boss contribution ranks | Transparent encounter contribution tiers | Eligible participants | Tiered recognition/reward within one budget | `P-CONTRIB,P-ALT`; `B,R` | L / P0 / all |
| Boss achievement track | Long-term non-power goals | Valid encounter records | Titles, garments, cosmetics | `P-IDEM`; `B,Q,R` | M / P2 / S2+? |

## PvE systems

| System | Purpose / core rules | Entry | Reward direction | Protection / dependencies | C / P / Stage |
| --- | --- | --- | --- | --- | --- |
| Moon Box | Classic quest chain/instance objectives | Quest prerequisites | Classic quest reward under budget | `P-IDEM,P-RATE`; `Q,W,C,R` | L / P1 / S2? |
| Blue Mouse | Exploration/hunt quest loop | Quest state/item prerequisites | Silver/material/cosmetic budget | `P-IDEM,P-RATE`; `Q,W,R` | M / P1 / S1? |
| Meteor Tear | Classic material quest path | Quest prerequisites | Controlled Meteor-related reward | `P-IDEM`; `Q,W,R` | M / P1 / S1? |
| Sky Pass | Multi-floor/progression challenge | Level/stage and ticket policy | Checkpoint rewards/achievement | `P-IDEM,P-LEASH`; `Q,W,C,R` | L / P1 / S1? |
| Dis City | Multi-stage high-level PvE | Stage/quest/group requirements | Budgeted materials/title | `P-IDEM,P-SNAP`; `E,Q,W,C,R` | XL / P2 / S4? |
| Labyrinth | Exploration/combat floors with entry accounting | Ticket/cadence policy | Materials/achievement | `P-RATE,P-IDEM`; `Q,W,C,R` | L / P2 / S2? |
| Monster Jar | Bounded kill objective with valid target set | Activated jar/quest | Configured quest reward | `P-IDEM,P-RATE`; `Q,C,R` | M / P1 / S1? |
| Demon Exterminator | Repeatable hunting contract | Level/map/contract eligibility | Experience/material budget | `P-RATE,P-IDEM`; `Q,C,R` | M / P1 / S1? |
| Treasure Hunt | Clue/location/objective chain | Ticket/quest cadence | Cosmetic/material chest budget | `P-ALT,P-IDEM`; `E,Q,W,R` | L / P2 / S3? |
| Survival Waves | Instanced escalating waves | Solo/team bracket | Wave milestones, prestige | `P-AFK,P-IDEM`; `E,W,C,T,R` | L / P2 / S3? |
| Zombie Invasion | Timed city defense/invasion | Open/registered map participation | Contribution/event tokens | `P-CONTRIB,P-LEASH`; `E,W,C,R` | L / P2 / S3? |
| City Defense | Cooperative objective protection | Registration/role rules | Contribution/guild/city prestige | `P-CONTRIB,P-AFK`; `E,W,C,G,R` | XL / P3 / S4? |
| Daily / Weekly Hunter Contracts | Flexible target pool with accumulation | Account cadence and stage eligibility | Controlled currency/material budget | `P-RATE,P-IDEM`; `Q,C,R` | M / P1 / S1? |
| Team Dungeons | Cooperative instanced PvE mechanics | Fixed party/ticket/lockout | Per-player contribution/clear rewards | `P-SNAP,P-IDEM`; `E,W,C,T,B,R` | XL / P2 / S3? |
| Guild PvE Missions | Guild-wide objectives over a window | Snapshotted membership/contribution | Guild prestige and bounded shared reward | `P-ALT,P-CONTRIB,P-SNAP`; `E,G,Q,R` | L / P2 / S3? |

## Original candidate concepts

| System | Purpose / core rules | Entry | Reward direction | Protection / dependencies | C / P / Stage |
| --- | --- | --- | --- | --- | --- |
| The Five Seals | Defeat five guardians, unlock final boss | Story/stage and party prerequisites | Chronicle title/cosmetics, finale budget | `P-IDEM,P-CONTRIB`; `E,Q,B,W,R` | XL / P3 / S4? |
| Memory of 5065 | Old Jump obstacle/time challenge | Only after measured/validated Old Jump | Time rank/cosmetic, no combat power | `P-LEASH,P-WIN`; `E,W,S,R` | L / P3 / after D4 |
| Siege Engineer | Guild siege with build/disable objectives | Guild siege roster and resource rules | Siege prestige/cosmetics | `P-SNAP,P-CONTRIB`; `E,W,G,R` | XL / P3 / S4? |
| Phoenix Ash Trial | Skill/quest challenge around First Reborn | First-Reborn eligibility | Reborn quest progression/title | `P-IDEM,P-SNAP`; `Q,W,C,R` | L / P2 / S2? |
| Champions Mirror | Equalized mirror/skill PvP | Opt-in validated template | Skill rank/cosmetics | `P-SNAP,P-WIN,P-IDEM`; `E,W,C,R` | XL / P3 / S4? |
| The Lost Caravan | Escort PvE/PvPvE route | Team/guild registration | Contribution tokens/prestige | `P-ALT,P-LEASH,P-CONTRIB`; `E,W,T,G,R` | XL / P3 / S4? |
| Eclipse War | Timed world-state objectives | Rules/teams TBD | Seasonal prestige/cosmetics | `P-WIN,P-CONTRIB`; `E,W,C,S,R` | XL / P3 / S5? |
| Guild Relay | Multi-member sequential objectives | Guild roster/leg lock | Guild time rank/cosmetics | `P-SNAP,P-ALT`; `E,W,G,S,R` | L / P3 / S3? |
| Dragon Pact | Cooperative long-form boss/quest pact | Story/guild/party requirements TBD | Achievement/cosmetic plus bounded budget | `P-IDEM,P-CONTRIB`; `Q,B,G,R` | XL / P3 / S5? |
| Relic Archaeology | Exploration, collection and turn-in loop | Stage/quest/cadence eligibility | Collections, lore, cosmetics, bounded trade items | `P-RATE,P-ALT,P-IDEM`; `Q,W,R` | L / P2 / S3? |
| Monster Ecology | Dynamic hunting objectives based on population | Server-calculated target rotations | Hunter prestige/material budget | `P-RATE,P-CONTRIB`; `Q,W,C,R` | XL / P3 / S4? |
| Tier Finale Chronicle | Stage-ending multi-system objective/record | Stage completion criteria | Permanent chronicle/title/cosmetic | `P-IDEM,P-SNAP`; `E,Q,B,G,S,R` | XL / P3 / each finale? |

## Recommended first content order — PROPOSED / NOT AUTHORIZED

1. P0 Event Engine and reward/audit settlement with synthetic fixtures.
2. One simple instanced **1v1 Arena** as the PvP lifecycle test.
3. **Classic Mini Boss** using the contribution engine.
4. **Classic Guild War** only after Guild/World persistence is stable.
5. One classic quest event, preferably **Monster Jar** or a bounded Hunter
   Contract, before complex Moon Box/Dis City chains.

This order proves reusable infrastructure across PvP, Boss, Guild and PvE without
mass implementation. The owner must approve the first live content selection and
its reward budget. During the current gameplay-design pause no item in this list
is an active implementation task.
