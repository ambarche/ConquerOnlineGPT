# QUEUE (each unit time-boxed to 10 minutes)
1. T35 [P11] Test Guild.CanJoin requirements and leader kickout authority against zf5517; DONE: bounded source fixture PASS or exact failing branch.
2. T36 [P8] Validate away reset on Native5987 walk/jump with T22 staged handler; DONE: source-extracted movement/away guard PASS or exact failure.
3. T37 [P12] Test reciprocal marriage SQL atomicity using isolated fake transaction before native admission; DONE: source-derived test PASS or explicit unverified DB contract.
4. T38 [P13] Compare zf5517 proficiency threshold and new-skill leveling boundaries to Albetros; DONE: one source-derived parity assertion or discrepancy.
5. T39 [P14] Compare zf5517 event reward eligibility and server-only settlement scope; DONE: verified policy diff, no unsafe enablement.
6. T40 [P15] Verify isolated DB SaveNativeSnapshot transaction readback via DPAPI user scope after T15; DONE: rollback-safe DB evidence or owner-only prerequisite marked.
7. T41 [P6] Source-extract cumulative RespawnPublication remove/spawn and test observer eligibility; DONE: current-source fixture PASS or exact unsupported dependency recorded.
8. T42 [P8] Confirm native 10010 portal reachability and portal route gating without client execution; DONE: exact active dispatch/protocol evidence or UNVERIFIED entry documented.
9. T43 [P3] Validate current InventoryWrite capacity and duplicate guard with source-extracted method, not archived snapshot; DONE: current-source fixture PASS or precise extraction gap.
10. T44 [P5] Reconcile zf5517 monster level magic boost and Albetros formula under verified mappings; DONE: source diff and bounded test target.
11. T45 [P5] Stage existing monsterinfos.magic_def into Albetros MonsterInfo and loader without DDL; DONE: cumulative Game build and source-bound fixture PASS.
12. T46 [P6] Complete isolated cumulative monster observer fixture stub for UsesNative5987Game/Exchanging and rerun; DONE: source-extracted 9/9 PASS or precise mismatch.
13. T47 [P11] Stage zf5517 guild profession restriction bitmask rule in Albetros Guild.CanJoin; DONE: cumulative Game build + source-extracted fixture PASS.
14. T48 [P9] Source-test balanced inventory exchange acceptance against zf5517 trade logic; DONE: capacity/ownership assertions PASS or first mismatch documented.
15. T15 [OWNER ONLY] run once: powershell.exe -NoProfile -ExecutionPolicy Bypass -File "D:\CQ GPT\GIT-ConquerOnlineGPT\ConquerOnlineGPT\tools\Initialize-Cp03Local.ps1" ; DONE: DPAPI_CURRENT_USER_STORED receipt.
# Current state
- T34 DONE: zf5517 AcceptTrade requires both confirmations and validates offered items, both recipient capacities, money and CP before sequential transfer; Albetros retains same gameplay acceptance checks plus stronger atomic DB commit. Existing T20 25/25 fixture supports negative rollback; P9 live SQL/transport UNVERIFIED. T35 guild bitmask next.
- T33 DONE: zf5517 NPC 2032 tracks NextActions and clears on selection; Albetros native uses offered-option set and authenticated NPC session. Source-only comparison and T19 NPC 32/32 fixture support replay prevention; full quest actions UNVERIFIED. T34 next.
- T32 BLOCKED (unit-level, not project): current HasNativeMonsterSpawn now calls NativeMonsterSpawnEligible; source-extracted fixture compilation missing UsesNative5987Game and Exchanging in minimal Player stub after 3 diagnosed attempts. Exact checkpoint in docs/inventory/monster-observer-fixture-gap.md; T46 queued to complete stub, T33 NPC next.
- T31 DONE: verified existing Albetros FullBackup.sql monsterinfos.magic_def int unsigned and active LoadMonstertype omission; zf DB Game Monstertype.MagicDef maps exactly. New T45 loader/MonsterInfo stage without schema change; P5 still UNVERIFIED.
- T30 DONE: extracted exact staged MagicDamage+zf spell power helper from cumulative Game source, offline fixture PASS 9/9 including encoded/flat, boss, level, phoenix, percent miss and min. Deterministic PercentSuccess stub; MagicDefense absent, T31 next. No client/DB/runtime mutation.
- T29 DONE: production Database.ValidInventoryWrites duplicate UID branch and 40-capacity bound source-matched to archived offline fixture; rebuilt inventory test PASS 30/30, expected negative exception markers. No SQL writes; entire current method not source-matched, T43 queued. T30 magic next.
- T28 DONE staged: invalid portal rejection eliminates fixed 1002 fallback, verified <=2 tile distance with session/alive/map admission; cumulative Game build PASS, 8/8 fixture PASS. Native portal dispatch runtime and full P8 UNVERIFIED; T42 queued. T29 inventory next.
- T27 DONE: cumulative Monster.BroadcastToScreen respawn remove/spawn and Player observer deregistration traced; two retained offline fixtures fresh-built PASS:10 and PASS:20. Client view/world wiring UNVERIFIED; T41 cumulative source check queued.
- T26 DONE: Player.SaveCore/SaveForShutdown and Database.SaveNativeSnapshot InnoDB/schema/transaction checks mapped, plus Kernel shutdown gate; no DB credential supplied, restart/readback plan T40 queued. T27 monster observer regression next.
- T25 DONE: IEvent and ArenaQualifier/GuildWar/FlameLit gates mapped; fresh builds of offline EventGatesFixture and FlameLitLegacyFixture PASS 11/11 + 14/14. Automatic event settlement remains intentionally unqualified, runtime rewards not enabled. T26 ops next.
- T24 DONE: NativeProfExp/Profs and ranking/event sort paths mapped; existing T21 ProgressGuild fixture 47/47 covers proficiency overflow/threshold but not zf ranking results. T38 rule comparison queued; T25 event gate next.
- T23 DONE: Court/Marry and Spouse persistence paths located; sequential non-atomic reciprocal DB modifications identified as candidate failure; no separate Tutor/Mentor implementation established. T37 isolated test queued; T24 professions next.
- T22 DONE staged: zf5517 AWAY off forces STAND for authenticated explicit action, preserves nonexplicit idle sitting; cumulative Game compile PASS and source-extracted 8/8 fixture PASS. Native packet/session checks unchanged; accepted runtime unpromoted. T23 Marriage/Tutor next.
- T21 DONE: Guild.CanJoin, ApplyKickoutMember, GuildAttr.SetIdRank/SaveInfo entrypoints mapped; original staged ProgressGuildFixture recompiled and PASS 47/47. Native guild mutation remains admission-gated and UNVERIFIED; T35 queued. T22 away source regression next.
- T20 DONE: native TradeSequence.SettleNativeTrade entrypoint audited; retained TradeSettlementFixture compiled with System/Core/Data and PASS 25/25 negative/rollback fixtures. Injected failure log markers were expected; real DB trade and native wire remain UNVERIFIED. Next T21 Guild.
- T19 DONE: Albetros native NPC open/answer lifecycle and unoffered/replay rejection branches located; retained NativeNpcDialogFixture compiled with System.Core and PASS 32/32 offline. Gameplay NPC scripts still UNVERIFIED; T20 next.
- T18 DONE staged only: full cumulative Game compile PASS (4 existing warnings), source-extracted zf5517 encoded spell QueryPower fixture PASS 8/8. Native client and accepted runtime unchanged; Monster.MagicDefense and P5 parity UNVERIFIED. Next T19 NPC.
- T17 DONE: zf5517 monster magic power crosswalk verified; SpellInformation.Power can represent encoded magic QueryPower, but original MonsterInfo lacks MagicDefense and reduction mapping. T18 stages only verified power branch; full magic damage parity UNVERIFIED.
- T14 DONE: existing CP03 v3 SpellPowerFixture.exe rerun PASS 18/18, exit 0; source coverage of restore sentinel/SpellInformation parsing confirmed; missing monster MagicDamage/defense/critical assertions documented. T17 data crosswalk next.
- T13 DONE: inventory transaction entrypoints and bounded duplicate-UID/capacity regression target documented in docs/inventory/inventory-transaction-entrypoints.md; T29 source-matched fixture queued.
- T12 DONE: source-verified native command-teleport guard and legacy portal fallback/coordinate discrepancy (zf5517 distance <=2; Albetros <=5). Portal entry reachability for Native5987 UNVERIFIED. See docs/inventory/diff-teleport-5517.md; T28 queued.
- Local repo D:\CQ GPT\GIT-ConquerOnlineGPT\ConquerOnlineGPT unexpectedly absent on authorized PC; checkpoints written directly to verified GitHub main; do not recreate or overwrite local files without inspecting their current location.
- T11 DONE: verified zf5517 away off always STAND, Albetros preserves manual sit; Native5987 decode/ack unchanged. Recorded docs/inventory/diff-away-5517.md; T22 posture regression scheduled.
- T07 DONE: Native5987 whisper and zf5517 private delivery trace documented (docs/inventory/diff-chat-reply.md); protocol-only encoding retained. T08 fixture next.
- T08 DONE: exact cumulative Native5987 chat codec methods match retained fixture; C# compile and 62/62 offline checks PASS. Live whisper delivery and Reply UI remain UNVERIFIED; T09 movement dispatch next.
- T09 DONE: original and native movement dispatch mapped in docs/inventory/diff-keyboard-movement.md; no client/protocol changes. T10 position persistence fixture next.
- T10 DONE: real NativePositionFixture against x86 cumulative Game PASS 5/5 after synthetic MySqlArgument contract adapter; DB write/readback not exercised, remains UNVERIFIED. T11 away comparison next.
- T16 DONE staged: cumulative Game build PASS (4 preexisting warnings), source-extracted guard/normal unified deadline fixture PASS:4. Compiled binary not promoted to accepted runtime; no client change. T07 next.
- T06 DONE (failure reproduced): source-extracted monster worker fixture PASS 4/4 confirms guard adds extra delay after ReadytoBeRevived; gameplay guard timer FAIL, T16 next.
- T05 DONE: kill -> ReadytoBeRevived -> Revive trace recorded; guard ticker adds extra delay to already scheduled deadline. zf5517 generator refill mapped, removal gate UNVERIFIED. T06 offline fixture next.
- T04 DONE: zf5517 magic vs Albetros monster magic/defense comparison recorded, no protocol-only differences observed; next patch scope spell-power and MagicDefense crosswalk. T05 death/respawn next.
- T03 DONE: cumulative staged Game compile PASS; source-extracted zf5517 physical level fixture 13/13 PASS. Four existing source warnings; no binary deployed. T04 magic/defense comparison next.
- T02 DONE (staged, not promoted): zf5517 physical melee level brackets 3-5/6-10/11-20/>20 and attacker level cap 120; parser and stage PASS. T03 compile and fixture next.
- T01 DONE: physical formula comparison in docs/inventory/diff-monster-damage.md; T02 next, Native5987 parity UNVERIFIED.
- Play/P1 native authentication/P17 Play parked; v4 Start/Stop, schema and test account PASS.
- Native Server.dat ports 0,9959,9960; original executable HashMismatch. Network alias proposal UNVERIFIED; no host network changes.
- DPAPI setup and runtime reader parse PASS; actual credential storage and authentication UNVERIFIED.
- Server queue independent of Play; no package promoted without passing evidence.
- Queue refill: use backlog P2-P15; prioritize remaining P5/P6/P10/P2/P8 fixes, then P3/P4/P7/P9/P11-P15. Unit DONE is not package DONE. Owner-only tasks do not block offline units.
