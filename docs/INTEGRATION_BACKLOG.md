# Classic Evolution integration backlog (Albetros / Native5987)
- P1 UNVERIFIED. 29 startup, reconnect and portal checks include 12345 and exact returns to Phoenix Castle and Twin City.
- SK11 UNVERIFIED. 10309 now repeats as a plain attack; Relay to compare its hits on both bots, owner to check animation. Default casts 9000, 1060, 3050, 3080, 4000/10/20/30/40/50/60/70/75/76, 5000/2, 5100, 6003, 7002/3, 7011, 8031-36, 10315/62/69/70, 11960/70/80/90.
- CH1 UNVERIFIED. Checks one by one, oldest first; release up to the first open refusal; taken out with its notes and tracker states after two failed repairs, or stopped on overlapping or ambiguous notes. Old lists take writer and check from the commit. Fixtures in Test-RelayQuota, Test-RelayTracker and Test-RelayRelease pending Relay. TR1 UNVERIFIED. Review and save state edits with fixes. Save daily rewrites separately. GM2 UNVERIFIED. Gemini reads local copies for preparation, unit and batch review. Offline fixtures passed, live check pending. GM1 UNVERIFIED. Gemini traces NPC answers and Questinfo before writing. Codex or Claude decides review. RL2 UNVERIFIED. Test-RelayQuota covers resets, refusals and release after repair. RUN2 UNVERIFIED. Both windows show pending updates. Relay promotes tested programs and INIs together and requeues stalled reviews.
- SV1/TR1/AS3 UNVERIFIED. Play stops netsh on expiry or launcher exit. Storms retain cast Focus and skip teleported targets. Review and finish reject lost tracker edits. Undo preserves rewrites and reports renamed items. Resume restores tracker states. Play checks the build pin before elevation of the copied helper. Tampering, folder collisions and separate administrator UAC pending. Owner restart pending. AS1 form and Focus fixtures 13/13. Relay checks tracker moves, storm returns, duel bots, stake exclusion, defended hits and HW1 offhands after history moves.
- BOT10 OPEN. Gate2 uses closed loopback during play. Verify repeat Market sales with Relay and owner, then recover warehouse and ground moves in BotStart.cs.
- T1 UNVERIFIED. GM /tdm /freeze /infect /ctf /goto /call /broadcast /item /addtitle and /help examples. Verify with tests/bot.
- BOT7 UNVERIFIED. Relay starts --bot-test after every fifth saved unit and at the end of units.txt; new failures go to its top once, bot mistakes first. Bot.ps1 -SelfTest is written but was not run yet (Relay runs it with the tests of each unit); first live run started by Relay pending.
- BOT8 UNVERIFIED. BotWindow starts the real client like the launcher, logs in, types and clicks by messages, takes pictures, stops at the first refusal, closes only the game of its own run; both servers listen only on the Server.dat address and Login takes only testbot1/2; the saved place proves words and clicks. First live run pending.
- BOT3 OPEN. Basic plan reader and timed results pending Relay, owner plan mapping and live adapter.
- BOT1 UNVERIFIED. Bot --play plays on 127.0.0.1, --check replays a session offline; BOT2 start --bot-test written, changes only accounts with its mark, wears and uses items, hits and casts on a stake, compares place, money, CP, items and their amounts after login and in the database; first live run needs the owner's approval.
Albetros handlers are the base; provenance goes to docs/inventory/COVERAGE.csv (grep only). 5517/G evidence is parked, not a current PASS.
R0: shortened on 2026-12-24, one short line for each unit.
UNVERIFIED = built and tested by Relay, waits for the owner's test. Proof and history: docs/archive/INTEGRATION_BACKLOG-20261224.md (grep only).
| Package | Scope | Status | Open / next |
|---|---|---|---|
| 1 | Login / World | UNVERIFIED | LG1 bot checks trade logout and restored items. Death closes both tables before loot. Relay and client pending. P9 owns offers and settlement. |
| 2 | Character / movement | UNVERIFIED | Position save and reload in SQL. |
| 3 | Items / inventory / equipment | UNVERIFIED | HW2 slot 4/5 bot and refusals pending Relay. Client choice open. HW1 saved shield through 75/76 and inactive left hand until space opens pending Relay and client. F12, F17, F28, F61, F62, F64, F70 in the game; live SQL of item transactions. |
| 4 | Skills / buffs | UNVERIFIED | F67 in the game; dispatch, cooldowns, effects, saving. |
| 5 | Combat / PK / death | UNVERIFIED | FX1 kill, PK points and colour (Reach = PkTitle). A1 Wave. AS1 status round trips in 10017, right knife swaps, skill and gear restore. AS2 Focus refresh, deadlines, ranks, MortalWound bounds and Focus on launch only, RapidFire after form exit. Relay and display pending. PU1 in P7. AS3 KineticSpark, BladeFlurry, DaggerStorm (trap 1058: two hits, 2 s apart, 6 steps) UNVERIFIED, bot checks both hits on monster and player before and after rebirth plus vitality raise and restore of both bots pending Relay. F73 OPEN. V1/P6/M2 in game. Boss parity, T45 monsterinfos.magic_def, magic and reduction OPEN. |
| 6 | Monsters / spawn / drops | UNVERIFIED | F11 loot in the game, other normal drops; T46 observers, T55 map registration at revive. |
| 7 | NPC / quests / services | UNVERIFIED | PU1 pure lessons and /pastjobs. NE3 Reincarnation Seer OPEN. F60, F66 in the game. EvilAbyss quest OPEN. F72 below. |
| 8 | Maps / lifecycle | UNVERIFIED | P8, P10, P12, away, PT2 island.7z round trip, T42 live 10010 route, T50 refused states, Market flags. |
| 9 | Economy / trade / market | UNVERIFIED | P11, P13 in the game; T48 live trade. |
| 10 | Social / chat / team | UNVERIFIED | F63 in the game; chat reply end to end, keyboard input. |
| 11 | Family / Guild | UNVERIFIED | F71 BP sharing and clan war OPEN; T47/T49 CanJoin profession mask is inverted; T67/T68 atomic guild removal in MySQL. |
| 12 | Marriage / Tutor | UNVERIFIED | T51 both spouses in one transaction (a failed second write leaves half a marriage); Tutor/Mentor absent. |
| 13 | Professions / rankings / extras | UNVERIFIED | T52 proficiency of the first hit (zf5517 gives it, Albetros zero); global ranking. |
| 14 | Events / tournaments | UNVERIFIED | EV1 Flame, PvP, Elite rooms, MonkZhen, invitation expiry, Guild War, solo Arena cancellation and bulletin list pending Relay. CTF/Freeze/Infection XP including offline Freeze credits UNVERIFIED. EV3 UNVERIFIED. Arrival, refresh and 18-tile return without duplicate removal pending Relay. EV1h-i decline, entry and stop notices UNVERIFIED. Remote popup close OPEN. MZ1 MonkZhen pages for each event UNVERIFIED (tests\bot\MZ1.txt). EX1 stop, saved exits and late Revive 26/26, pending Relay and 5987 QA. D1 Friday signup UNVERIFIED, D2-D4 OPEN. W4-W8, W10 OPEN below; E1, E2, F65, F68, F69, W9 in the game (look of NPC 8713 is borrowed from 380); T53 gate test, T39 Guild War rewards not mapped. |
| 15 | Admin / Ops / persistence | UNVERIFIED | P5, P15, P16 in the game; T54 preflight; T40/T15 private account readback by the owner only. |
| 16 | Client presentation | N/A | Original NewGeneration client, no other client development. |
| 17 | Server program and Launcher | UNVERIFIED | L12, S1-S6, M1 in use; L13 OPEN; second PC, first full package run; S6 address WAITING OWNER. |
| 18 | Custom features | N/A (parked) | Only after original parity and approval of the owner. |
## Open units
- VP2 UNVERIFIED. 35 mapped cuts and VIP4 portraits. OPEN ordinary portraits (0x683041). Canyon 70-74 lack 5987 mappings.
- VP3 UNVERIFIED. Server clock expiry and notices share the lock with packs 723745-723750 and online /vip. Offline /vip supported. Bots check use, refusal, relogin and end. Next VP1 buttons and refusals.
- W2 [OPEN] B1 repair, B2 solo and B3 team travel UNVERIFIED. Verify flags, /vip, warehouses and team acceptance. Next perks and help.
- W3/C1 [OPEN] Yesterday, daily honor, watching, reset, logout recovery. Verify atomic purchases, signup, 2206, 2207 and relogin.
- W4 [OPEN] Capture the Flag: list, flags, scoring, prize. W5 [OPEN] Team Qualifier: signup, fights, storage, lists.
- W6, W7 [OPEN] Elite, Team and Skill Team PK: signup, matches, rankings, rewards, bulletin. W8 [OPEN] Champion: replies, signup, matches, rewards.
- W10 [OPEN] 2220 PK record and 1067.
- F72 [OPEN] 1134 echoes data. E1-E3 [UNVERIFIED] 31 duel, exit via 10. Test wedding and relog. Divorce loops to 0. NPC 2005 opens Bird Island menu only.
- P2 UNVERIFIED. Event garment frame checks passed. Garment off before Map.Remove, so no ghost stays, pending Relay. Run tests/bot/P2.txt. UP1 UNVERIFIED. Bot checks single stones with amount 0 or 1. Mode 6 past 120 includes armor at 125. Client 19/20 refresh pending play-test. P9 [OPEN] Wall and height parity.
## To verify in the game
- P1/P4 silent Market and shield flight refusals before costs, also XP. P2 level and quality (2036 modes 6, 7). P3 orders through mall 2888 with full CP and space checks.
- P9 island steps and jumps on 1100 and 1010. F72 one refresh when a booth closes. W1 Location Setting 2430 with two players after OK, screen reentry, relogin.
- K1 Stop, restart and close save. K2 NPC 10003 and relogin on the test schema. K4 kneeling 9876, Lucky Time (luck, not training), cancel by moving, relogin.
- K3 Ninja 6000, Fire and Warrior ranks at both rebirths, Ninja-Warrior-Trojan relogin; class of 1085, 11970/80/90, 12070/90/12110 unproven.
- FX2 UNVERIFIED. 1024 raises life and mana, potions fill up to it. Read the builder of 1024 in the 5987 client, or "PLAY attributes" in the log after a real click.
- PT1 UNVERIFIED. Exact named portals within five tiles. Failed lookup returns to Twin City. Check HW1 paired removal and orphan recovery, SV1 background consent and script lock probe on PowerShell 5.1, three status words, TR1, FX1 and JL1. Batch parity pending.
- FX12 UNVERIFIED. One way back (WayBack in Portal.cs) for Market, Training Ground, scrolls, events and login; bots go from 1038 and 1011 through NPC 45 and 600075.
- JL1 UNVERIFIED. From the jail to the Training Ground and back, every other way out refused except Warden and GM. 6001 now has the walls of 6000 (same prison map, was not loaded). Bots check scroll, VIP, login and five cities. JL2 OPEN. JL3 UNVERIFIED. Bot checks Water, jail, scroll refusal, Warden before and after stop and city revival pending Relay.
- JM1 UNVERIFIED. Scenes placed as the client does (native_maps.py). Cell list in STATUS. Bot ways on 1012, 1010, 1100 and over the bridges of 1002 and 1011 written, first run pending. OPEN: heights. Lead from 5517 only (OpenConquerServer native-jumping.md, client 0x658965; GameMapTerrainElevation.cs): highest cell on the line at most 200 above the start; prove it in the 5987 Conquer.exe first.
- FX8 UNVERIFIED. Gates and pole train skills and weapons only. Stakes grant 1/10. Bot, chance and damage comparisons remain.
- DR1 UNVERIFIED. Death drop sends Unequip with the slot before Remove, others see armor changes, left hand leaves with the right one, without room both stay. Bot checks exact drops and saved returns. Relay and 5987 pending.
- CF1 UNVERIFIED. Confiscator class in Npc.cs, table DetainedItem. Price is GetDetainPrice with its last factor 5; one socket 500 and two 150 are the same in Fox. Bot checks 150/60 PK, guard death and city relog, jail, market, full bag, CPs and expiry. OPEN: windows 336/337 seen in the game, effect at the kill (10010 actions 153/155, 1101 DetainItem not proven for 5987).
- BN1 UNVERIFIED. No blue name for a hit or kill on 1038 (GiveBlueName in Attack/Handler.cs); bots check both own screens there and the blue name on 1004, a third onlooker is not tested.
- D7 part 1 UNVERIFIED. GuildWar.cs saves holder and winner before announcements and clears roles and titles on dissolution. GuildManager retries failed saves and resumes member removal, steps in tests\bot\D7.txt. Part 2 UNVERIFIED: gate health, D-127 public IP checks for both sides of pole payouts, guild notice, point list, free conductors. Part 3 UNVERIFIED: 1109 name for 5987, Guild Teleporters 720021-720024 stand beside the saved destination. GT1 UNVERIFIED: RoundLock separates gate training from circle XP, zero damage leaves the cast available, 1109 shows full life; not proven from Conquer.exe, needs a click in the 5987 window.
- FX14 UNVERIFIED. Revive both fighters in practice, keep Guild War and flag rules, check death recovery across cq_map.
- T2 OPEN. Verify fan/tower display, persistence and refinery. EM1 UNVERIFIED. Check weapon swap, in-window reselection, socket order and talisman limits.
## CP03 priority
Play is parked; work through the QUEUE in STATUS.md with fixtures and logs. Do not transfer unverified 5517 packet layouts to Native5987.
