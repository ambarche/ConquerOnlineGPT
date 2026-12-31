# TRACKER - updated 2026-12-31 20:55
Format: T<n> | what | reported | owner | unit/fix. Claim: write your name in owner. Only owner (Nick) confirms TESTED OK. Installed build fe9880bf; items marked (main) need a new build from main a252eb98 or later (GWSTATE needs 5043c498 or later). Details: docs/OWNER-QA-20261228.md, OWNER-X29.md, D30 file. QA31 on fe9880bf in .worker-state/QA-fe9880bf-20261231/ (52 records, 20 OK, 22 partial, 4 errors, 4 untested, 2 comments only). QA codes use three digits. QA T092 maps to T55. Seven additional observations in side-notes-31.txt alongside the export. Retest only after installation.
## FIXED-UNTESTED
T35 | AT1 Status attribute clicks and healing | 28 Dec | - | AT1
T36 | FT1 Fan and Tower immediate Status | 28 Dec | - | FT1
T37 | OH1 one-hand swap by right click | 28 Dec | - | OH1
T38 | VP5 Labyrinth 2000 Virtue Points | 28 Dec | - | VP5
T8 | GW1 gate hits outside event, any guild, XP, scores only in war | 28 Dec | - | GW1
T11 | GW1 no unnecessary non-owner popup | 28 Dec | - | GW1
T12 | GW2 no inventory drop on 1038 | 28 Dec | - | GW2
T13 | GW2 after restart no surprise war or pole capture | 28 Dec | - | GW2
T14 | GW3 guild name and rank at login, including LoLz | 28 Dec | - | GW3
T15 | GW3 winner title on login | 28 Dec | - | GW3
T23 | JL1 BoxerHuang returns prisoners to 6000, other origins kept | 28 Dec | - | JL1
T24 | JL2 PrizeOfficer 1001 pending gifts | 28 Dec | - | JL2
T26 | JL4 jail 6000 black name, exits and events | 28 Dec | - | JL4
T27 | JL5 jail 6001 event return and Warden | 28 Dec | - | JL5
T28 | PU1 second rebirth trainer refusal, StormMaster 400 | 28 Dec | - | PU1
T40 | FR1 free daily roses | 28 Dec | - | FR1
T41 | HB1 Heaven Blessing end time | 28 Dec | - | HB1
T42 | VT1 VIP Rights remaining time | 28 Dec | - | VT1
T43 | MZ1 MonkZhen events, How to Play, schedule, rewards, Back | 28 Dec | - | MZ1
T50 | FX-NE1 NPC refusals 20005, 30102, 30103 pending release | 28 Dec | - | FX-NE1 v2
T51 | FX-NE1-QA indeterminate write and reconnect (main) | 28 Dec | Duet | 7769d1e8
T55 | X29-04 PvP death loot pickable at once by one player (main) | 29 Dec | Duet | D29-LOOT 740178f5
T60 | X29-09 NPC accepts exact 100 silver (main) | 29 Dec | Duet | D29-NPC100 dba26c8f
T63 | X29-12 jail combat no blue names on 6000/6001 (main) | 29 Dec | Duet | D29-JAIL 86cec06e
T64 | X29-13 PvP auto-attack follows moving target (main) | 29 Dec | Duet | D29-FOLLOW 8071098c
T53 | X29-02 invite stays after event start, Freeze War under two (main) | 29 Dec | Duet | D29-EVENTS 2c6b8cea in 2052f4de
T58 | X29-07 FlameStone clicks only while event active (main) DUPLICATE? of T47 | 29 Dec | Duet | D29-EVENTS 2c6b8cea in 2052f4de
T25 | CF2 Confiscator duplicates, redeem, claim, stale rows (main) | 28 Dec | Duet | D29-CONF 0e0ed6ac in 67e8d38b, CONFTX 34d5c17d tests on GitHub
T39 | VW1 VIP buttons, teleport rules (main) | 28 Dec | Duet | D29-VIP 28ece87f in 67e8d38b, VIPTIME e8910354 tests on GitHub
T44 | LK1 Lottery VIP0 allow ten, refuse eleven (main) | 28 Dec | Duet | D29-LOTTERY 98efb60e in 67e8d38b
T59 | X29-08 Interact Kiss, Hug, Hold Hands, two clients (main) | 29 Dec | Duet | D29-INTERACT 71c688af in 8652b817
T56 | X29-05 Guild Requirements excluded classes (main, client update) | 29 Dec | Duet | D29-GUILDUI 26471b86 in 8652b817
T9 | GW1 open, closed, fallen gate HP, repeat closure, collision (main) | 28 Dec | Duet | D30-GWSTATE integrated by Codex 5043c498, 36/36
T10 | GW1 leader/deputy controls outside war, dialog, stale click (main) | 28 Dec | Duet | D30-GWSTATE 5043c498
T6 | GW2 exact 100000 guild fund deduction, gate repair (main) | 28 Dec | Duet | D30-GWSTATE 5043c498, choice 3 price, choice 4 pays once
## IN WORK
T65 | Builds and tests pass Windows Defender, no exclusions, legally | 30 Dec | Duet | D30-GWSTATE test rewrite; experimental PS test removed 31 Dec
T57 | X29-06 HeadAbbot hidden (main); old Job Center flags need client files | 29 Dec | Duet | D29-JOB 985ae6f2 in 67e8d38b
T47 | FlameStone sequence DUPLICATE? of T58 | 28 Dec | - | -
T49 | NP2 DiceKing Small 4-10, Big 11-17, triples lose both | 28 Dec | Duet | DICELEDGER 659fc0b0 39/39, Codex review pending
T54 | X29-03 50k Agility, attacks unchanged; stats vs combat | 29 Dec | Duet | D29-STAT 0c1a9534 review
T61 | X29-10 trade offers unavailable during exchange | 29 Dec | Duet | D29-TRADE c6e944f4, TRADETX 18b270a4 tests on GitHub
T62 | X29-11 silver cannot be dropped, waits real packet | 29 Dec | Duet | D29-SILVER 6359ecb6 returned
T66 | D30 Spear and shield equip, new in-game try needed | 30 Dec | Duet | D30-EQUIP
T67 | D30 guild war pole takes no damage, not reproduced | 30 Dec | Duet | D30
T68 | QA T067 Clan missing after relog but still at ClanManager, T068 disband, T099 invite/join, T100 chat/kick, T101 alliances/enemies (comment only) | 30-31 Dec | - | D31-CLANLOGIN (T067 only) staged, independent review pending; rest QA31 Clan
T71 | D31-DEATH urgent 7777 stuck after two deaths 24s apart, team level 18 to 19, revive refused. QA T083 team options, auto-reject, rookie/spouse XP, leader virtue and follow, T098 HealingRain/Nectar on teammates, T112 first rebirth skills/proficiency (T113 OK), T114 Lucky Time sharing/actions (image 4, nearby buff unverified), T116 Market exception | 31 Dec | - | D31-DEATH (death part only) staged, review pending; rest QA31
T72 | D31-LOGIN1004 restore valid logout tile, 47,53 sent to 1015 by RecordDisable. QA T057 move practice to ArenaGuard and review 1-99 Monthly PK Tower/Fan/rank rules, T060 T061 T062 T063 boss access, map 1762 and drops untested, T103 quiz reward missing | 30-31 Dec | - | D31-LOGIN1004 (login part only) staged, review pending; rest QA31
## PLANNED
T69 | QA T087 friend delete delay, info/gear and Friend/Mentor/Partner tabs (comment only, separate from T21), T088 whisper history, details, avatar and labels | 31 Dec | - | QA31 Social; related? Duet FRIENDS 2d8a794f, 3 Codex corrections queued after DICELEDGER
T70 | D31-COOL Taoist/Water/Fire Super set shows armor only, Ninja full and partial same. QA T017 no weapon wear, T125 Archer dual knives to 2H fails (reverse OK, related T66), T041 black dye coverage, T042 War Cry exact 1M, T122 Gems-only view, T123 trade while vending request | 30-31 Dec | - | QA31 Items
T73 | QA T089 NB1 9999 Queen in own strip but King in table (image 3), Nobility sex, badges, requirements and CP donation, T111 requested fresh 20000 guild exit payment, T124 monster difficulty without fluctuating HP | 31 Dec | - | QA31 Rules
T74 | D31-BEAUTICIAN icon unchanged on 5555. QA T106 XP bar progress and direction, T107 empty bulletin, T108 All and missing flags, T121 Clan class text (Guild tracked T56, shop OK) | 31 Dec | - | QA31 UI
T7 | GW2 announcement received by all players | 28 Dec | - | GW2
T16 | GW3 after restart pole name, ownership, title | 28 Dec | - | GW3
T19 | TDM relog with garment, ordinary team outside event | 28 Dec | - | TDM
T21 | Friends VIP0 50 and VIP6 100 boundaries | 28 Dec | - | -
T29 | PU2 Water Azure Shield combat | 28 Dec | - | PU2
T30 | PU2 Fire Heaven Blade combat | 28 Dec | - | PU2
T31 | PU2 Trojan DragonWhirl combat | 28 Dec | - | PU2
T32 | PU2 Ninja Counter-Kill combat | 28 Dec | - | PU2
T33 | PU2 Warrior Perseverance combat, skill 10311 not seen | 28 Dec | Duet | D29-PURE 5ac1db60
T34 | PU2 Archer StarArrow combat | 28 Dec | - | PU2
T45 | Four Guild Conductresses on 1038, routes and charges | 28 Dec | - | -
T46 | GuildGateKeeper | 28 Dec | - | -
T48 | Labyrinth 1351-1354 Blacksmith shops | 28 Dec | - | -
T52 | X29-01 low HP red overlay cut at wide res, danger1024 effect | 29 Dec | - | client files (Duet HUD: no server fix)
## TESTED OK
T1 | GW2 1038 kill without blue name | 28 Dec | - | GW2
T2 | GW2 /event guildwar stop announces winner 333Test | 28 Dec | - | GW2
T3 | GW2 pole immune right after manual stop | 28 Dec | - | GW2
T4 | GW2 winner leader buys Guild Teleporter | 28 Dec | - | GW2
T5 | GW2 bought teleporter moves | 28 Dec | - | GW2
T17 | TDM mutual visibility on entry and idle | 28 Dec | - | TDM
T18 | TDM team garment on, original back on exit | 28 Dec | - | TDM
T20 | Friends add and mutual listing | 28 Dec | - | -
T22 | JL1 CPAdmin Training Ground entry | 28 Dec | - | JL1
