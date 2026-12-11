# Classic Evolution full feature coverage register — 5517 integration

2026-12-10. Build baseline: 4626198f0e6bd8825a29ae80aa30151a6ae516b0. This is a scope audit, not a claim of implementation, an authorization to enable later-version mechanics or a new client build. The prior FULL-GAME-INTEGRATION.md records verified candidate changes and remains the technical checkpoint. This register expands the coarse system rows into 94 individual acceptance areas; each area can contain multiple concrete content records and behaviors.

## Scope boundary — Owner approved 2026-12-10

The Owner's immediately preceding approvals also confirm the full previously listed 94-area scope and all named additional reference features (including pets, detained items, flowers, pigeon, trade partners, quest jars, mentor contributions, guild advertising/alliances/totems, PK records, honor/race shops, VIP teleportation, dynamic rankings, Poker, Freeze War, Infection and TDM), subject to explicit exclusions and limits. Ninja is an approved playable class. Chi, Jiang/JiangHu, Monk and Pirate are excluded from implementation; Mount/Steed is EVENT-ONLY under D-092. No unapproved permanent-power system is introduced. Scope approval is not proof of source semantics, implementation, live acceptance, redistribution rights or numeric balance. Subclass functionality cannot reintroduce excluded or unapproved permanent power.

D-074–D-103 define the current selected architecture, gameplay, economy, events, security, UI, operations and autonomous delivery policy. Classic 5165 gameplay + 5517 client + approved Evolution extensions; incremental modernization of working Albetros, reuse all lawful compatible references, Windows first and Browser parallel without slowing core. Both clients are required. All player-facing text English. Prior D-069–D-072 item constraints and D-002 class/Reborn/Potency constraints remain. No unsupported wire contracts, invented rates, license inference or public deployment. Approved scope is distinct from implemented/tested/live/persisted status.

### Explicit feature policy

| Feature | Owner scope decision | Decision |
| --- | --- | --- |
| Ninja | APPROVED playable class | D-002; Owner clarification |
| Chi; Jiang/JiangHu; Monk; Pirate | EXCLUDED from implementation | D-012; Owner clarification |
| Mount/Steed | EVENT-ONLY: Steed Racing, temporary mounts, equal starting stats; no everyday use | D-092 |
| Lottery and Poker | APPROVED with earned in-game currency only; no real-money stakes | D-086 |
| Refinery, purification, quenching, solidification | APPROVED subject to no unapproved permanent power | D-085 |
| Guild totems, arsenal, mentor/social | APPROVED without Potency-based combat advantage | D-094 |
| Other previously listed additional mechanics | APPROVED scope, exact behavior/compatibility and limits to be verified | Owner prior scope approval; D-074–D-103 |

## Additional Owner decisions D-104–D-133 (checklist II)

Owner checklist II (31–60) is confirmed in full, D-104–D-133. The selected database is the existing Albetros MySQL-compatible provider; modernize its item owner and retain compatible Item UIDs. D-044–D-053 are historical proposals, superseded as a mandatory PostgreSQL/kernel package, not approved wholesale. Reuse provider-neutral invariants only where verified and appropriate. D-054 character/city ownership is confirmed under D-107; its detailed lease design is delegated technical work, not evidence of implementation. The exact eight-stage cap/Reborn table is confirmed under D-111/D-112; mandatory readiness gates D-114 and explicit Owner activation D-083 remain. No Stage activation, schema migration, public deployment or numeric balance change authorized by this documentation checkpoint. D-133 delegates technical design within the approved scope; no new gameplay rules, destructive migration or public exposure without separate approval.

- CE-05-01/03/06/07/08/13: retain compatible UIDs, authoritative atomic item owner, full-inventory loot rejection, persistent earned Reward Claims, verified Classic trade/loot rules, per-character per-city warehouses, composition overflow and bind/unequip constraints (D-104–D-110/D-117–D-119).
- CE-03-04/CE-10-02: eight approved Stage caps and Reborn availability, permanent global progression with seasonal scores only reset, mandatory readiness and Owner activation, catch-up and staged original content bundles subject to separate approval (D-111–D-116).
- CE-05-09/12 and CE-08-07: stage-gated refinery family with approved limited effects; Lottery/Poker earned-only currency, no cash-out, audited RNG and entry/reward budgets (D-120/D-128).
- CE-10-05: account-wide 30-day VIP, one shared daily wallet, no rollover, stop on full inventory/disconnect/death/disallowed map, preserve unused time/no banking (D-122–D-125).
- CE-08-08/CE-07-05/CE-10-08: legitimate event participants with distinct public IPs, manual review without bypass, approved social/subclass effects only; manual community reward approval (D-127/D-129/D-130).
- CE-11 and CE-12: manual multi-account play with limits, daily full/three-hour supported incremental backups, PITR/encrypted offsite/restore drills, privacy-safe telemetry and two daily Test Server runs; exact engineering choices delegated with evidence (D-126/D-131–D-133).
- Economy simulation cohorts: 5–10 / 10–20 / 20–35 hours/week as test inputs; rates, fees, thresholds, reward amounts, VIP minutes/prices remain pending evidence and approval (D-121).

No acceptance status changed. The 94-row register still requires reconciliation and live qualification.

## Evidence checked this turn

- Current FULL-GAME-INTEGRATION.md, PROJECT_SPEC.md, DECISIONS.md, SOURCE_INVENTORY.md in ambarche/ConquerOnlineGPT.
- Ambaroski directory inventory: Albetros1.1 source/Albetros.Game/Handlers/Events (Capture The Flag, Freeze War, Infection, TDM, ArenaQualifier.cs, GuildWar.cs, SkillTournament.cs); Packet/Items ([1056] Trade, [1101] GroundItem, [1102] Warehouse, [2077] RefineryArtifact); Packet/Guilds and Arena; Packet/Poker (1012, 2090, 2091, 2092, 2096, 2171, 2172).
- zfserver v2.5517 MsgServer/Structures and DB/Entities: Carry, Detained Object/Item, Flower Object, Guide, Pet Data, Pigeon, Pk Exploit, Player Booth, QuestJar, Student, Sub Profession, Trade Partner, Transformation, Game Lottery, Game Refinery, Game Portal, Game Passway, Game Tasks, Spawn Generator, Syndicate Ally/Enemy/Totem, DbFamily, Mentor Contribution, Player Status, Player Statistic, Dynamic Map/NPC/Rank Records, Shop Goods, Name Change Log and other domain entities.
- D:/CQ GPT/5517 client/ini filenames: ActionCtrl/Delay/Transition/Sound, AutoAllot.dat, Shop.dat, emoneyshop.ini, HonorShop.ini, RacePointShop.ini, outerwearshop.ini, ItemQuench.ini, ItemSolidify.ini, LotteryEffect.ini, Mount.ini, MountMotion.ini, mounttype.dat, Pet.Dat, Questinfo.ini, VipTrans.ini, MapDestination.dat, GameMap.dat/GameMapEx.ini, WeaponSkillLevelExp.ini, WeaponSkillName.ini, Title.ini, UserHelpInfo, weather.ini and related files.
- Directory/file names confirm reference availability only; internal semantics, exact classic eligibility and runtime behavior remain UNVERIFIED unless supported by earlier targeted evidence. This is not an exhaustive recursive content manifest or feature-by-feature runtime audit.

## Acceptance register

UNASSESSED per-feature means this new granular row has not yet been independently reconciled against current evidence. Some portions are already implemented/live in previous checkpoints; do not downgrade or reimplement them. Reconcile against prior evidence first, then use REFERENCE / IMPLEMENTED / TESTED / LIVE ACCEPTED / EXCLUDED (with explicit decision) / NOT APPLICABLE (with evidence). The named additional features are approved in scope; qualify exact rules, conditional dependencies, compatibility and exclusions rather than silently omitting them or enabling unverified behavior.

| ID | Domain | Acceptance area | Scope policy | Granular status |
| --- | --- | --- | --- | --- |
| CE-01-01 | Session and release | Account creation, authentication, password/account recovery and lockout | Required product scope | UNASSESSED per-feature |
| CE-01-02 | Session and release | Realm selection, signed catalog, version checks, reconnect and session handoff | Required product scope | UNASSESSED per-feature |
| CE-01-03 | Session and release | Character creation, naming, selection, deletion and restoration policy | Required product scope | UNASSESSED per-feature |
| CE-01-04 | Session and release | Windows playable client and launcher | Required product scope | UNASSESSED per-feature |
| CE-01-05 | Session and release | Browser playable client on the same realm and cross-client interactions | Required product scope | UNASSESSED per-feature |
| CE-01-06 | Session and release | Installer, automatic patching, mandatory update enforcement, integrity and rollback | Required product scope | UNASSESSED per-feature |
| CE-01-07 | Session and release | Portable server setup, remote endpoint configuration, clean-machine download-and-run release | Required product scope | UNASSESSED per-feature |
| CE-01-08 | Session and release | Server Manager, graceful start/stop/save, status, backup and logs | Required product scope | UNASSESSED per-feature |
| CE-02-01 | World and movement | All applicable maps, cities, regions, interiors, dungeons and dynamic instances | Classic baseline; verify exact 5165/5517 behavior | UNASSESSED per-feature |
| CE-02-02 | World and movement | Map transitions, portals, passways, scroll teleport, NPC teleport and map restrictions | Classic baseline; verify exact 5165/5517 behavior | UNASSESSED per-feature |
| CE-02-03 | World and movement | Collision, pathfinding, height, obstacles, movement, direction, Shift, Walk/Run, jump and synchronization | Classic baseline; verify exact 5165/5517 behavior | UNASSESSED per-feature |
| CE-02-04 | World and movement | Camera, zoom if applicable, minimap, map names, coordinates, navigation and destinations | Classic baseline; verify exact 5165/5517 behavior | UNASSESSED per-feature |
| CE-02-05 | World and movement | World time, weather, lighting, scenery, map animations, sounds and transitions | Classic baseline; verify exact 5165/5517 behavior | UNASSESSED per-feature |
| CE-02-06 | World and movement | Visibility/AOI, entity spawn/despawn, movement correction and reconnect hydration | Classic baseline; verify exact 5165/5517 behavior | UNASSESSED per-feature |
| CE-03-01 | Character and progression | Six final classes, Taoist Water/Fire branch at level 40, class advancement and promotions | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-03-02 | Character and progression | Level/experience, attribute allocation, derived stats, HP/MP/stamina/XP skills | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-03-03 | Character and progression | Class skills, prerequisites, learning, leveling, forgetting and weapon proficiency | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-03-04 | Character and progression | Two Reborns, stage-gated availability D-111/D-112, individual eligibility, class combinations, inherited skills and verified reset behavior | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-03-05 | Character and progression | Training grounds, training dummies, offline training and bonuses (version/policy qualification) | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-03-06 | Character and progression | Character appearance, gender/body, hair, garments, transformation, emotes and poses | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-03-07 | Character and progression | Titles, achievements, records and ranking presentation | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-03-08 | Character and progression | Nobility, potency/battle power (display only), blessings, lucky time and double EXP (qualify effects) | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-04-01 | Combat and lifecycle | Physical melee, ranged/archer, magic, AOE, target selection, approach, attack/cast cadence | Classic baseline | UNASSESSED per-feature |
| CE-04-02 | Combat and lifecycle | Skill costs, cooldowns, range, hit/dodge, crit if applicable, damage, defense, shield, healing and Stigma | Classic baseline | UNASSESSED per-feature |
| CE-04-03 | Combat and lifecycle | Buffs/debuffs, poison, status flags, XP skills, transformations and summons/pets (qualify) | Classic baseline | UNASSESSED per-feature |
| CE-04-04 | Combat and lifecycle | Archer Fly, weapon handling, shields, arrows, dual wield and class counterplay | Classic baseline | UNASSESSED per-feature |
| CE-04-05 | Combat and lifecycle | PvE/PvP, PK modes, safe zones, team/guild/ally restrictions, duels and structures/poles | Classic baseline | UNASSESSED per-feature |
| CE-04-06 | Combat and lifecycle | Death, ghost, revive, respawn, revive protection, PK penalties and jail | Classic baseline | UNASSESSED per-feature |
| CE-04-07 | Combat and lifecycle | PK records, detained items, redemption/recovery and rewards (reference qualification) | Classic baseline | UNASSESSED per-feature |
| CE-04-08 | Combat and lifecycle | Combat animations, skill effects, damage feedback, sound and authoritative correction | Classic baseline | UNASSESSED per-feature |
| CE-05-01 | Items and economy | Inventory slots, capacity, item identities, stack/split/combine, durability, ownership and bound/locked state | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-05-02 | Items and economy | Equipment, alternate gear, accessories, garments, slots, requirements, equip/unequip | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-05-03 | Items and economy | Ground drops, currency/item loot, verified Classic ownership timers, full-inventory pickup rejection, despawn and disconnect handling (D-108/D-110) | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-05-04 | Items and economy | Consumables, potions, scrolls, ammunition, item use and effects | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-05-05 | Items and economy | NPC shops, buying/selling, repairs, price/currency checks and shop inventory | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-05-06 | Items and economy | Classic player trade, double confirmation, atomic settlement/escrow where needed, cancel/disconnect recovery, market, booth and vending (D-109) | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-05-07 | Items and economy | Character-owned per-city warehouses and money banking, manual deposits/withdrawals, VIP bank selection (D-107) | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-05-08 | Items and economy | Item quality, sockets, gems, enchantment, blessed/Minus, composition, Plus Stones, persistent progress | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-05-09 | Items and economy | Upgrade, identification, repair, item locking; approved purification/refinery/quenching/solidification without unapproved permanent power (D-085) | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-05-10 | Items and economy | Meteor/DragonBall scroll conversion, exact 10:1 ratios, Market NPC and VIP access | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-05-11 | Items and economy | Silver, CP, Meteors, DragonBalls, gems, event currencies and economy sinks | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-05-12 | Items and economy | Lottery, server-owned eligibility/odds/costs/rewards and approved economy budget | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-05-13 | Items and economy | Albetros atomic/idempotent item and currency transactions, compatible Item UIDs, durable operation IDs, audit, ownership transfer, persistence and earned Reward Claims (D-104–D-108) | Classic baseline plus confirmed overrides | UNASSESSED per-feature |
| CE-06-01 | NPCs, monsters and content | All applicable NPC identities, models, locations, scripts, conditions, dialogues and options | Classic baseline | UNASSESSED per-feature |
| CE-06-02 | NPCs, monsters and content | Quest/task chains, requirements, progress, rewards, repeatability, quest jars and promotions | Classic baseline | UNASSESSED per-feature |
| CE-06-03 | NPCs, monsters and content | All applicable monster types, spawn generators, bosses, AI, aggro, pathing and respawn | Classic baseline | UNASSESSED per-feature |
| CE-06-04 | NPCs, monsters and content | Monster movement, combat, skills, death, drop tables, visibility, map restrictions and loot | Classic baseline | UNASSESSED per-feature |
| CE-06-05 | NPCs, monsters and content | NPC/monster meshes, motion, textures, icons, names, health indicators and sound | Classic baseline | UNASSESSED per-feature |
| CE-06-06 | NPCs, monsters and content | Data crosswalk for maps, NPCs, tasks, shops, items, magic, actions, monster types and portals | Classic baseline | UNASSESSED per-feature |
| CE-07-01 | Social and communication | Chat channels, whisper, team, guild, friend, system and world messages; chat filters/history | Classic baseline | UNASSESSED per-feature |
| CE-07-02 | Social and communication | Friends, enemies, online presence, requests, blocking/ignore and friend information | Classic baseline | UNASSESSED per-feature |
| CE-07-03 | Social and communication | Teams/parties, invitation, acceptance, member updates, leadership, sharing and leave/kick | Classic baseline | UNASSESSED per-feature |
| CE-07-04 | Social and communication | Guild creation, recruitment, ranks, donations, members, notices, disband and persistence | Classic baseline | UNASSESSED per-feature |
| CE-07-05 | Social and communication | Guild alliances, enemies, guild war scoring and rewards; guild totems/arsenal fully supported without Potency-based combat advantage (D-094) | Classic baseline | UNASSESSED per-feature |
| CE-07-06 | Social and communication | Clan/family, family occupation and related competition (version qualification) | Classic baseline | UNASSESSED per-feature |
| CE-07-07 | Social and communication | Marriage/spouse, divorce, interaction, mentors/apprentices and contribution/rewards (qualify) | Classic baseline | UNASSESSED per-feature |
| CE-07-08 | Social and communication | Trade partners, flowers, social gifts, pigeon/broadcast and name change (version qualification) | Classic baseline | UNASSESSED per-feature |
| CE-08-01 | Events and competition | Guild War, poles/gates, capture and settlement | Classic baseline / event approvals required | UNASSESSED per-feature |
| CE-08-02 | Events and competition | Arena qualifier, rankings, match points, spectators, statistics and rewards | Classic baseline / event approvals required | UNASSESSED per-feature |
| CE-08-03 | Events and competition | Team Arena, Elite PK, Team PK, Skill Tournament, class PK and family competition (qualify) | Classic baseline / event approvals required | UNASSESSED per-feature |
| CE-08-04 | Events and competition | Boss events, timed spawns, seasonal content, quests and reward distribution | Classic baseline / event approvals required | UNASSESSED per-feature |
| CE-08-05 | Events and competition | Capture the Flag, TDM, Freeze War, Infection and quiz events (source candidates, qualify exact scope) | Classic baseline / event approvals required | UNASSESSED per-feature |
| CE-08-06 | Events and competition | Steed Racing only: temporary event mounts, equal starting stats, no everyday mounts; honor/race shops and rankings (D-092; qualify exact rules) | Classic baseline / event approvals required | UNASSESSED per-feature |
| CE-08-07 | Events and competition | Lottery and Poker approved using earned in-game currency only, no real-money stakes (D-086); qualify other named minigames | Classic baseline / event approvals required | UNASSESSED per-feature |
| CE-08-08 | Events and competition | Legitimate participant checks, anti-collusion, event eligibility, idempotent rewards and event audits | Classic baseline / event approvals required | UNASSESSED per-feature |
| CE-09-01 | Presentation and UX | Native HUD panels, inventory/equipment icons, skills, quickbar, hotkeys and action buttons | Required product scope | UNASSESSED per-feature |
| CE-09-02 | Presentation and UX | NPC/shop/warehouse/trade/quest/social/event dialogs and interaction focus | Required product scope | UNASSESSED per-feature |
| CE-09-03 | Presentation and UX | Combat effects, animations, event-only mounts/steed vigor, cosmetics, garments and sound/music | Required product scope | UNASSESSED per-feature |
| CE-09-04 | Presentation and UX | Settings, key mapping, screen/window modes, graphics, audio, tooltips, help and accessibility | Required product scope | UNASSESSED per-feature |
| CE-09-05 | Presentation and UX | English player-facing UI, scripts, messages, full website/player portal (registration, downloads, rankings, news, account management, support, VIP, community) and localization review (D-101) | Required product scope | UNASSESSED per-feature |
| CE-09-06 | Presentation and UX | Performance, rendering, loading, asset cache, memory, connection state and graceful recovery | Required product scope | UNASSESSED per-feature |
| CE-10-01 | Evolution-specific rules | Classic 5165 rules over qualified 5517 transport; no unapproved later-version permanent power | Confirmed product requirements; exact balance values remain under review | UNASSESSED per-feature |
| CE-10-02 | Evolution-specific rules | Stage progression and community readiness; initial +9/-5 envelope, later gradual +12/-7 absolute cap | Confirmed product requirements; exact balance values remain under review | UNASSESSED per-feature |
| CE-10-03 | Evolution-specific rules | Legal Minus 0/-1/-3/-5/-7; source eligibility, weapons-only hunting -3/-5 and gem-only -7 | Confirmed product requirements; exact balance values remain under review | UNASSESSED per-feature |
| CE-10-04 | Evolution-specific rules | Plus Stones only from approved events, persistent composition progress and compatible donors | Confirmed product requirements; exact balance values remain under review | UNASSESSED per-feature |
| CE-10-05 | Evolution-specific rules | Account-wide 30-day VIP1–3, server-authorized Auto Hunt, shared tier-based daily time wallet/no rollover and stop conditions D-122–D-125; 90% drop test input only, final rate after simulation; normal manual hunting rates (D-087–D-089) | Confirmed product requirements; exact balance values remain under review | UNASSESSED per-feature |
| CE-10-06 | Evolution-specific rules | Play-to-win monetization, no direct real-money combat power, no routine wipes, durable progression | Confirmed product requirements; exact balance values remain under review | UNASSESSED per-feature |
| CE-10-07 | Evolution-specific rules | Class balance, EXP/hour, monsters/minute, drops/income, rebirth and economy simulation | Confirmed product requirements; exact balance values remain under review | UNASSESSED per-feature |
| CE-10-08 | Evolution-specific rules | Community suggestions/bug reports, manual verified rewards, approved English FAQ AI NPC Guide | Confirmed product requirements; exact balance values remain under review | UNASSESSED per-feature |
| CE-11-01 | Server integrity and persistence | Persistent accounts, characters, stats, skills, items, banks, guilds, social, event and audit state | Required product scope | UNASSESSED per-feature |
| CE-11-02 | Server integrity and persistence | Schema migrations, DB transaction safety, backup/restore and crash/restart recovery | Required product scope | UNASSESSED per-feature |
| CE-11-03 | Server integrity and persistence | Concurrency, duplication prevention, idempotency, replay and stale session handling | Required product scope | UNASSESSED per-feature |
| CE-11-04 | Server integrity and persistence | Authoritative movement/combat/items, packet validation, rate limits and abuse prevention | Required product scope | UNASSESSED per-feature |
| CE-11-05 | Server integrity and persistence | Anti-cheat warning/block/recheck/ban, five-minute remediation, appeal and false-positive audit | Required product scope | UNASSESSED per-feature |
| CE-11-06 | Server integrity and persistence | Staff realm-scoped RBAC, shared command backend, typed configuration and audited hot reload | Required product scope | UNASSESSED per-feature |
| CE-11-07 | Server integrity and persistence | Separate GMTest/Main databases, secrets, permissions and logs, secure deployment | Required product scope | UNASSESSED per-feature |
| CE-11-08 | Server integrity and persistence | Monitoring, network/load limits, uptime, telemetry, incidents and rollback | Required product scope | UNASSESSED per-feature |
| CE-12-01 | Quality and completion | Source/asset licensing and provenance, exact patch qualification and no blind merges | Required product scope | UNASSESSED per-feature |
| CE-12-02 | Quality and completion | Per-feature source, implementation owner, packet/data contract, runtime test and evidence | Required product scope | UNASSESSED per-feature |
| CE-12-03 | Quality and completion | Automated class/Reborn test profiles, isolated Test Server and twice-daily configurable orchestrator | Required product scope | UNASSESSED per-feature |
| CE-12-04 | Quality and completion | Automatic bug detection, log correlation, reproduction, regression and incident tracking | Required product scope | UNASSESSED per-feature |
| CE-12-05 | Quality and completion | Multiplayer, cross-client, persistence, performance, soak, crash recovery and clean install acceptance | Required product scope | UNASSESSED per-feature |
| CE-12-06 | Quality and completion | Content inventory completeness: reconcile every applicable map, NPC, item, spell, task, monster, event and UI resource | Required product scope | UNASSESSED per-feature |
| CE-12-07 | Quality and completion | Final release artifact, versioned hashes, update/recovery instructions and owner acceptance | Required product scope | UNASSESSED per-feature |

## Closure rule

Every applicable row needs actual source/asset provenance, version-specific behavior, implemented client/server ownership, persistence where relevant, passing acceptance evidence and known limitations. Every conditional/excluded row needs a recorded reason. For content-heavy rows, create a child manifest reconciled against qualified map/NPC/monster/item/skill/task/shop/event/UI/database definitions; verify all reachable applicable records, not merely representative samples. Track individual accepted/remaining counts only once denominators are frozen. No blanket percentage from this list, packet counts or compile success. Retain the current signed realm and prior candidate, and continue the existing WORLD-ENTITY-LIFECYCLE-5517 engineering dependency pass rather than restarting old movement suites. No binaries, credentials, database backups or unlicensed assets uploaded.


> 2026-12-11 owner acceptance correction: CE-02-03 (movement/Jump) and CE-07-01 (chat) are not accepted in the delivered evaluation candidate (owner-reported FAIL, cause unverified). CE-07-02 and CE-07-06 have bounded isolated evidence only; original-client live acceptance remains open. No feature-family completion or overall percentage inferred. See STATUS.md.
