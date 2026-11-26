## GMTest Windows NPC travel and scroll integration — TESTED / MERGED (2026-11-26)

- D-073 FIND/REUSE/ADAPT: existing WindowsLogin viewport and NPC dialogue now expose visible server-reported NPC identities, Talk, Close and server-authorized Travel. Existing scroll controls select Millionaire Lee (5004) in Market and Test Guide in the earlier fixture; server dialogue/lease remains the authority. Existing World transition, Characters persistence and Items conversion unchanged. Fixed existing CI path filters to include WindowsLogin changes; no new workflow, writer, schema, renderer, legacy code or assets.
- PR #103 CI 45884057086 / job 140130264154 SUCCESS, 193 .NET checks (61+77+11+3+8+33), Windows build, four scroll cases, existing runtime/package/protocol checks. Tested checkout 00034f97a303bf2269fe20e2b7c74be5c6541bfe tree ee4813303083db228c95f35396b68cca674df2f3 identical to merge 9f2060b69c6ce3b3773c017e8f7ef395f0605a12. Source e38535c; final 8c9a35c changes only manifest and CI path filters after runtime source.
- Physical Windows PASS on Ambaroski: exact 96/96 source/config Git blob matches; build 0 warnings/errors. Actual WinForms controls, real isolated C# Server and PostgreSQL, pinned original local 5517 collision. Two seeded characters, Meteor and DragonBall, each walked 70/41/68 steps, closed/reopened travel dialogue, traveled Twin City→Market, packed/unpacked at Millionaire Lee, reconnected in Market, returned via Market Controller and reconnected in Twin City. Each inventory 16→7→16, six unchanged IDs, ten new typed units, independently reopened PostgreSQL confirmed final (1002,429,378). Exit 0, 178.02 s; isolated processes stopped, owner server unchanged. Test-only probe/seed/runner sources and proof fingerprints in existing native evidence. No manual original-client gameplay, production drop rate or Market artwork claimed.
- Private package artifact 15148328078, 1076055 bytes, ZIP SHA256 9b55a4a220d5d2d90e41eb90c0cd2ed0af4e20adfbeba4a074c7241db0760d0f, 34-entry archive SHA256 528b640cbd230cdee0acf20e52b8cc7213dd6073ccb14e0beb13ad52759bec4d, expires 2026-12-10T19:32:41Z. No credentials or third-party files.
- Next exact task: reuse existing browser-proven composeTestItem contract and existing Windows inventory item ID/revision projection to expose composition at Test Guide in Windows GMTest. Verify eligible donor consumption, +1, retained target identity/revision and reconnect with real PostgreSQL. Original Conquer login remains BLOCKED, native trade/Reborn in this batch and Market Jump remain untested, production catalogue and Classic parity remain separate gates.

## GMTest combined services — physical Windows GUI acceptance (2026-11-26)

- Continued from verified PR #102 merge `ed3ed8c1e28b18ca931ee65c781cdc5b42bb0069`; CI run 45877414142 / job 140107895078 SUCCESS, 193 checks, tested checkout 0d2baf67fb6a3f38cbbf9d4da1b7c967d66d92b2 has identical tree c35d5b990f4e9c1eb9c810e84849e28d40579841. No repeated full CI run required for this evidence-only checkpoint.
- D-073 FIND/REUSE/ADAPT: exact 96/96 source/config Git blob fingerprints on Ambaroski, existing WindowsLogin and Server Release builds both 0 warnings/errors. A bounded external test harness creates the existing unmodified WinForms LoginForm and invokes its actual control events (PerformClick); no direct WebSocket commands substitute for GUI, no new product client or gameplay owner. Existing isolated server and PostgreSQL with pinned local 5517 map data; original Conquer binary not executed.
- First GUI attempt reached the kill but failed a probe assertion expecting 7 residual EXP after a 7 EXP level threshold. FIX: existing progression correctly consumes the threshold; corrected test-only expectations and verifier (level 2, residual EXP 0), preserved server/client code, used a fresh test account/database in the isolated cluster.
- Corrected native GUI PASS, exit 0: login, character create/select, Twin City entry, walk, attack, loot pickup, equip/unequip, warehouse deposit/withdraw, buy/sell, Jump and reconnect. Same earned item through revisions 0→1→2→3→4, durable level 2/residual EXP 0, fixture Silver 11→6→8, final map 1002 (433,381). Reopened PostgreSQL independently confirmed same item ID/revision, inventory exclusivity, empty equipment, level/EXP/Silver and position. Both isolated test server/database stopped; owner process unchanged. No user or original-client manual mouse gameplay claimed.
- Concrete Windows presentation gap: no NPC travel control, no composition control, and scroll dialogue hardcodes Test Guide id 1 instead of combined Market NPC 5004. Trade/Reborn controls exist but were not exercised in this run; native Market-side Jump is untested. No production item catalogue, Classic Jump parity, original client login or public release claim. Reproduction code archived as test-only text in existing verification directory; fingerprints and proof in `docs/verification/gmtest-native-windows-login-2026-11-25.json`. No credentials, binaries or third-party content added.
- Next exact task: adapt the existing WindowsLogin NPC interaction/viewport and browser-proven travel route in the same combined realm so Conductress and Market Controller can be used from native controls, with Millionaire Lee scroll dialogue using authoritative NPC identity, and verify map transition, inventory/position persistence and reconnect. Keep existing original-client trust gate and composition GUI gap separately visible.

## GMTest combined Hunting + Market — item services, progression and Jump (2026-11-26)

- Continued from private `main` `4148cca288a5b7dc8f2ec25f8297387d62370b5a` (PR #101). Reused the World Test Guide, map and lease validation, Characters progression and Reborn, and the existing PostgreSQL Items and Silver owners. With the existing explicit fixture flags the same combined realm provides NPC-gated warehouse reads and transfers, shop buy/sell, test Jump on either map, and NPC Reborn. Standalone Market and travel-only modes retain their restrictions.
- `CLASSIC_EVOLUTION_GMTEST_COMPOSITION_THRESHOLD` explicitly enables the existing composition transaction at the same Guide with 1–15 fixture points per threshold. The Browser submits item IDs and revisions only. The existing Items owner controls compatibility, Plus Stone provenance, caps, progress and atomic donor consumption. No schema, new item writer, production recipe/rate/NPC catalogue, event reward issuer or stage activation.
- Local process acceptance: Release publish and fresh loopback server process with the combined services enabled, isolated PostgreSQL and the existing hash-verified map data. Account login, handoff, character creation/selection, Twin City entry at (430,380), repeat entry and leave passed. This is Linux process/network evidence. The extended CI scenario uses Chrome for hunting, travel, equipment, scroll conversion and level-up, then authenticated WebSockets and PostgreSQL for the transaction and Reborn checks.
- Local targeted PostgreSQL/regression suite passed 14 checks, including purchase and sale replay, exclusive warehouse ownership and capacity, revision-safe composition and discrete caps, provenance-bound event stone composition, and atomic Reborn equipment and skill snapshots. The full combined Chrome scenario requires the existing CI browser environment.
- First PR CI run `45876876036` reached the combined scenario after Chrome hunting and travel, then correctly denied a deposit because the setup had already filled the two configured test warehouse slots. The corrected test measures existing occupancy, reserves one fixture slot for the earned drop, checks replay returns the existing move, and checks the next deposit is denied at capacity. The Reborn assertion distinguishes retained Cure/Stigma from Healing Rain, which the existing fixture excludes.
- Open: production class attributes and skill progression lack an approved existing owner/rules, production stage activation and actual event Plus Stone issuance remain gated, Jump has no original-client parity evidence, and original Windows login remains BLOCKED. Windows-native client execution of this batch is NOT TESTED. Next exact task: after source review, run the existing Windows GMTest client against this same published combined realm and record which of these transactions are exposed, accepted and durable, including reconnect.

## GMTest combined Hunting + Market — equipment, repeat hunting and trade (2026-11-26)

- Continued from verified `8ef4ddc7d0ddc7be9dd3ae22018c86f911844d3c`. D-073 REUSE/ADAPT: enabled the existing revision-fenced equipment owner and client controls in the opt-in combined realm. Reused the existing monotonic World respawn and test skill, available through explicit existing flags. The World renews the monster identity and reward grant after respawn. Combat and ground pickup remain Twin City-only. Standalone Market and travel-only profiles keep their earlier restrictions. No migration, production values, legacy code/assets, or parallel owner.
- Browser/DB acceptance in the existing Meteor travel test equips the actual kill drop, verifies the same ID after Market travel and reconnect, packs/unpacks around the equipped item, returns to Twin City, and kills a fresh monster using the existing test skill and basic attacks. Fresh PostgreSQL readback checks distinct loot, exclusive equipment ownership/revision, durable position, and exact combined rewards. GMTest fixture only. No new Windows-native/original client or owner realm deployment.
- Consented trade reuses the existing World same-map proximity check and Items ownership/revision transaction. The same acceptance transfers the second earned item over authenticated WebSockets after cross-map denial. Recipient reconnect checks the same item ID and the next revision; the first drop stays equipped on the sender.
- Local baseline validation: locked restore and Release build (0 warnings/errors), JavaScript syntax, six selected tests including both scroll families across Guide/Market, PostgreSQL equipment durability and deterministic respawn fencing. The combined real-browser branch is exercised by the PR workflow.
- Next exact task: integrate the existing warehouse owner and service access into the combined realm. Verify authorized NPC access, withdraw of the same earned item after reconnect, and exclusive slot/ownership through the existing PostgreSQL writer.

## GMTest combined Hunting + Market world integration — TESTED / MERGED (2026-11-26)

- D-073 FIND/REUSE/ADAPT: combines existing stationary Twin City test monster, combined EXP/Silver/loot settlement, World map/lease fencing, Characters persistence and Market conversion. Explicit `CLASSIC_EVOLUTION_GMTEST_MARKET_HUNTING=1` requires the existing Market/travel/position/scroll flags and explicit entities, combat, drop, EXP, Silver and inventory capacity. Existing travel-only and standalone Market remain; no new item writer, database schema, combat engine, production rates, legacy source or assets. Hunting remains Twin City-only; Market cannot attack a living Twin City monster or invoke pickup. Stationary one-kill scope, no respawn/AI/skills/jump/equipment/warehouse/trade/production activation in this combined mode.
- PR #100 extends the existing Chrome scroll/travel fixture using one free inventory slot and the existing combined reward owner. Initial CI runs 45872381139 and 45872608207 failed at test compilation (existing Economy namespace missing; xUnit2031 assertion style); fixed test-only, no production rules weakened. Final CI 45872774047/job 140092154279 SUCCESS, 193 .NET checks (61+77+11+3+8+33), four existing scroll cases including full Meteor combined Chrome scenario with real PostgreSQL and synthetic collision, direct cross-map attack/pickup denial, existing package and protocol acceptance. Tested checkout e2c24765394500da44e3261132e980e8e4bbde02, final source 9ae6d89c880db3bed57ba2e1f58181d20202252a, tree 4ab131484309c3675927351685732af3111b8685 identical to merge 4f059042daf8115e7b02cab7c6382b357ef0e39e.
- Physical Windows acceptance PASS on Ambaroski: 92/92 source/config Git blob fingerprints, 0 warnings/errors, local pinned 5517 collision maps, actual isolated server/PostgreSQL and headless Chrome. One character, 15 seeded items (10 Meteor units + five fillers), one kill awarded test-only 7 EXP/11 Silver and one loot token; pickup 15→16, travel to Market, Pack 16→7, Unpack 7→16, reconnect in Market, return and reconnect in Twin City. Same loot ID and five unrelated IDs preserved, ten fresh units, independently reopened PostgreSQL confirmed exact rewards and return position (1002,429,378). Exit 0, 177.15 s; isolated processes stopped, owner server unchanged. Physical source snapshot ab24118 with test-only namespace follow-up be20803; final 9ae6d89 changes only test file, identical runtime and Chrome probe. Evidence hashes appended to existing NPC verification record. No canonical 5165 Market layout, original/native client, production catalogue/drop rate, rendered art or live deployment claimed.
- Private package artifact 15144395269, 1070093 bytes, ZIP SHA256 ecbd336fb6e4e285e0d3055289da007b27979f45999256942c84d860dad29022, 34-entry archive SHA256 0e5e823e6041e3629dd2cccbc461dbdd477752b503def51b98a4d449b83371bc, expires 2026-12-10T18:05:59Z.
- Next proposed bounded task: reuse existing equipment owner in combined realm so the earned eligible test accessory can be equipped, travel across maps and persist on reconnect, with no new equipment writer or balance rules. Keep original client trust and production catalogue gates separate.

## GMTest Twin City ↔ Market NPC travel — TESTED / MERGED (2026-11-26)

- D-073 FIND/REUSE/FIX/REPLACE/ADAPT: the saved Albetros SQL supplies Conductress 10050 at Twin City (435,440), Market Controller 45 at Market (215,220); pinned Reduxon 5065-family reference provides arrival (211,196) and Twin City return (429,378), but its upstream reuse rights remain unknown. Official Market guide corroborates NPC travel, not ground portals. Official patch 5511 (2011-07-14) documents Millionaire Lee relocation from (242,242) to (182,183): https://co.99.com/content/2011-07-13/20110713214609181.shtml. Original pinned street.DMap geometry rejects walking from reference arrival to old Lee and from old Lee to controller even without elevation restriction; Albetros default (303,237) is blocked. Alternative local newmarket.DMap did not resolve the old-coordinate route and market.DMap failed strict overlay bounds. Neither is the indexed 1036 asset. Do not bypass collision or silently redefine Classic 5165.
- Version-scoped adaptation: existing verified Twin City and Market readers, World lease/transition lock, Characters position writer and existing Items conversion. Explicit `CLASSIC_EVOLUTION_GMTEST_MARKET_MAP=1`, `CLASSIC_EVOLUTION_GMTEST_MARKET_TRAVEL=1`, `CLASSIC_EVOLUTION_GMTEST_PERSIST_POSITION=1`, scroll conversion and inventory slots 10–16, pinned local 5517 root. Uses post-5511 Lee only in this isolated two-map mode. Old standalone Market and Training Annex remain. No production fee, no legacy dialogue/code/assets copied, no new writer/schema, no production activation. Server-owned destinations, fresh lease, current NPC dialogue and proximity required; stale lease/wrong-map/forged-destination/closed-dialogue/movement-invalidated travel denied. No hunting/loot/shops/warehouse/trade/Reborn/jump in this isolated travel mode.
- Initial PR #99 run 45871227792 failed browser travel-start assertion after server/network steps. FIX: authoritative WorldView mapId and guarded browser projection/clear; no movement or item policy weakened. Corrected run 45871525271/job 140087872128 SUCCESS; all 193 .NET checks (61+77+11+3+8+33), four scroll cases, full Meteor travel round trip with real PostgreSQL/Chrome on synthetic collision, fresh World restart and durable position, regressions and package acceptance. Tested checkout d222467c426a47b83b8fc3a55f5e06d8e6e5bba9, source f95316a59b1ce6a47ddc7f5b12895b336dfa019b; tree 726c8fef60cfe84efb65305b436fac29aee7feb0 identical to merged 1697440f56664ac64c5aa08e67a3bdc1f921fb26.
- Physical Windows acceptance PASS on Ambaroski, exact 92/92 source/config Git blob matches, 0 warnings/errors. Existing local pinned 5517 maps, 70/41/68 cardinal steps between NPC approaches. Real isolated server/PostgreSQL and actual headless Chrome: both Meteor and DragonBall completed Twin City→Market→Lee pack/unpack→relogin in Market→Controller→Twin City→relogin. Independently reopened database confirmed each 16→7→16, ten new typed units, six unchanged IDs, final map 1002 at (429,378). Exit 0, 197.62 s; both failed and corrected isolated test processes stopped, owner server unchanged. Proof and probe hashes appended to existing NPC evidence. No original/native GUI, rendered Market artwork, classic 5165 travel parity, production fee, live deployment or full gameplay claim.
- Private package artifact 15141574924, 1069619 bytes, ZIP SHA256 f2734ed7ec7d5833f20c5ac555a2a9c1ab66aba6da1e9d45b13afccdb79f37c2, 34-entry archive SHA256 4ff321d255e1db94b925ceaebfb46ca7b72415a4033f78a20f5ecfed5f2dde83, expires 2026-12-10T17:56:48Z.
- Next proposed bounded task: integrate the already-tested Twin City hunting fixture with the already-tested Market travel/conversion in a single persistent GMTest realm, retaining the same World/Combat/Items owners, map-specific collision, leases and inventory, no production values or activation. Confirm one character can hunt, retain rewards, travel, convert seeded eligible units and return without switching configuration. Classic 5165 historical Market layout remains unresolved; original client trust gate remains separate.

## GMTest Market 1036 Millionaire Lee scroll runtime — TESTED / MERGED (2026-11-26)

- D-073 REUSE/ADAPT: existing GameMapIndex/DMapFloor/DMapOverlayReader, fingerprint validation, World lease/proximity lock, browser dialogue and sole PostgreSQL conversion transaction. Opt-in `CLASSIC_EVOLUTION_GMTEST_MARKET_MAP=1` with pinned local 5517 client root, scroll conversion flag and inventory slots 10–16. No original assets shipped, no new item writer, schema, gameplay engine or legacy dialogue. Validated local street.DMap and 5517 index fingerprints, 384×384, verified layers and clear same-elevation approach from test entry (240,242) to Millionaire Lee (242,242), NPC 5004. Entry is an authored test coordinate, not a verified classic portal. Only scroll NPC; no ground drops, monsters, shops, warehouse, trade, Reborn, jump or position persistence in this isolated mode. Existing Test Guide behavior retained. Independently authored English dialogue.
- PR #98: extended existing scroll theory and Chrome probe for both families in both Guide and Market mode. Actual HTTP/WebSocket/Chrome tests validate wrong NPC denial, distance, no ground items or combat, dialogue fencing, Pack/Unpack, six unrelated items unchanged, ten new units and fresh login readback. CI 45869366626 / job 140080456839 SUCCESS, 193 .NET tests (61+77+11+3+8+33), four scroll cases PASS, synthetic collision CI; package staging, round-trip and existing runtime smoke PASS. Source c1c7b702b9c16be404fd55c3d21b5dcbec592e38, checkout a8abc6d78beb0c6655dc27bf4342c3c67594b2d4, tested tree 3b2e196f47b07a6fa75d9ab081511acfde06aca3 identical to merge d9a92a0df79877d2c7f0656e67f514e4894587d7.
- Real Windows process acceptance PASS on Ambaroski: 92/92 tracked source/config Git blob fingerprints matched source; local .NET build 0 warnings/errors. Isolated PostgreSQL, real server process using original pinned local 5517 street.DMap, actual headless Chrome controls for Meteor and DragonBall, 32 seeded fixture items via existing Items store. Both browser PASS markers, both independent reopened PostgreSQL inventory checks PASS (16→7→16, 10 new typed units, 6 unchanged filler IDs, fresh login readback). Exit 0, 103.65 seconds. Server/DB processes stopped; owner server unchanged. Evidence hashes appended to existing NPC verification record. No native/original client GUI, actual Market artwork, travel portal, production items or production activation claimed.
- Private CI package artifact 15141522586, 1067198 bytes, SHA256 a5771c6ce30e0c0b7b264c5b663c0b62eb2654b3aa2571bde74f13d3f257bb4b, 34-entry archive SHA256 9ede0df61d1472aca2ec197b0b40cb0772ba5235822cd717b38c560108e60379, expires 2026-12-10T17:40:53Z. No secrets or legacy assets added.
- Next exact action: source-first Twin City↔Market travel intake and bounded adaptation of existing World portal/position owner, only after verifying classic transition coordinates and return route; preserve existing Training Annex behavior and current conversion transaction. Do not infer production item catalogue, VIP rights, native client compatibility or public release from this checkpoint.

## Classic Market Millionaire Lee source intake — TESTED GEOMETRY / RUNTIME BLOCKED (2026-11-26)

- D-073 FIND: locally read Albetros 1.1 `sql/FullBackup.sql` (SHA256 matches existing source inventory a33b6cf29ee566f5f8bd3742c14a56b73cc6f0016fe66d9a9924c940e9e3b542). Reference NPC 5004, mesh 4294, Market map 1036, position (242,242). Both original local 5165/5517 `ini/npc.ini` contain type 429 / MillionaireLee / SimpleObjID 30015. Official historical coordinate-change table corroborates old position (242,242): https://co.99.com/guide/npcs/newcoordinatew.shtml. Historical patch 4294 reference also corroborates pack service: https://conquer.wiki/PC_Patch_4294. These are reference facts, not exact verified 5165 server runtime.
- REUSE / TEST: physical 5165 index maps 1036 to street.DMap; physical 5517 index maps 1036 to street.7z, with matching local uncompressed street.DMap. Do not confuse similarly named market.DMap/newmarket.DMap with the indexed Market. Both street.DMaps are byte-identical, 966092 bytes, SHA256 fe2330854206213051830478f5156de44dc8083b48a61dd025c7ea97b1da610b; same as saved ImpulseBase5165 inventory. Existing C# GameMapIndex, DMapFloor and DMapOverlayReader executed on Ambaroski against both original clients: PASS, exit 0, 3.55 s; 384×384 map, zero scenes, 189 covers, two effects, no sounds/auxiliary records; reference tile and four cardinal neighbors all accessible at elevation zero. Tested with previously verified compiled checkpoint 3ff3767; offline read-only geometry, not current HEAD runtime or portal acceptance.
- FIX/REPLACE/ADAPT decision: pinned Reduxon 5065-family reference NPC 5004 (commit 84d54ee754ca1449b72c5ac330b193000ee03bda, blob 8a66c2a3cc0c0d636ee4d656297df658056bff46) packs both families by sequential delete/create, with no atomic transaction evidence and no NPC unpack. Fork MIT notice present; upstream rights UNKNOWN. Albetros extracted source has no located general license. Do not copy legacy mutation, dialogue, SQL or art. Retain sole existing PostgreSQL Items conversion, policy D-038 and tested client controls; independently author only necessary English dialogue.
- Runtime gate remains BLOCKED: current WorldSessionRegistry accepts only 1002/32001 via SupportsGroundItems, creates Test Guide id 1; BrowserLoginHost ties scroll access to that guide. No production map entry, spawn, portal, NPC art, original-client execution or new runtime test in this intake. Source/geometry evidence appended to existing `docs/verification/gmtest-npc-monster-presence-2026-11-25.json`, no raw third-party data, binaries or credentials committed.
- Next exact action: adapt existing World/NPC and map readers to isolated opt-in Market 1036 + Millionaire Lee reference identity/location, with local pinned street.DMap, independently authored English dialogue and unchanged central conversion transaction. Keep Market out of ground-item production, preserve Test Guide behavior, fail closed for wrong NPC/map/proximity, verify actual browser Pack/Unpack and real PostgreSQL conservation. No production activation or unverified source copying. Original Windows client trust and deferred Windows GUI acceptance remain separate gates.

## GMTest Market-route scroll conversion Chrome acceptance — TESTED / MERGED (2026-11-26)

- D-073 FIND/REUSE/ADAPT: reused the existing NPC Chrome probe, the existing two-family PostgreSQL transaction/network theory and its exact durable outputs. No new seed path, gameplay engine, production behavior, item writer, schema or configuration. Two existing test files extended; 99 additions, no deletions. Local Node syntax check PASS on Ambaroski.
- Actual headless Chrome mouse clicks exercise both Pack and Unpack for Meteor and DragonBall after authenticated world entry, server-accepted Test Guide dialogue and existing inventory reads. Far interaction denied; wrong-family/missing-input buttons disabled; Close and movement hide controls; fresh dialogue required again. UI inventory 16 → 7 → 16, six unrelated items retain IDs, ten input units consumed, fresh ten output IDs; fresh login confirms identical restored IDs. Reopened real PostgreSQL store independently confirms exact ten typed units and unchanged unrelated inventory rows. Existing transaction/network rejection and inventory-full rollback checks retained. The test requires the Chrome PASS marker per family; CI sets and checks GMTEST_CHROME_BIN.
- Exact-head PR #97 CI run 45866251526 / job 140069700334 succeeded for bac2ea63ce6661255db33666f89468b9e3a53c0f. Both ScrollConversionPreservesExactlyTenUnitsAndRollsBackWhenInventoryFull cases passed (Meteor 8 s, DragonBall 3 s); 191 .NET checks (61+75+11+3+8+33), existing importer tests, solution and Windows cross-target build, browser regressions and package acceptance passed. Tested checkout 92506d800f89683c5bcfd954bda4cd4dee458a58, tree 7acccb61c880891378d53cf18b2610150432bd4f; merged 8b1540e7b3a195a4f99d9d5a397daba7f926b246 with identical tree. Package 34 archive entries; archive SHA256 013441ea36599dc4e9526cf70a94d941c6545e80b43b1b1c1c2ff31b32628a89. Private artifact 15139424181, 1065634 bytes, uploaded artifact ZIP SHA256 a98b1f78b8bd3310a737cf92dc4f7ed8dd1c06215cd0a54543ae1faee028b733, expires 2026-12-10T17:18:13Z. No dedicated scroll screenshot; proof is actual Chrome test assertions and durable database readback. No owner VM deployment, production Market NPC, production item catalogue, VIP right-click runtime or native Windows GUI acceptance.
- Next: D-073 targeted source-first intake for the real Classic Market scroll NPC placement and dialogue, using saved 5165-compatible source evidence and current World/NPC owner. Verify map/coordinates and reuse rights before activation; do not invent production values or add a new transaction writer. Windows GUI acceptance remains deferred; original-client trust gate unchanged.

## GMTest Pheasant hunting reuse checkpoint — TESTED (2026-11-26)

- D-073 FIND/REUSE: existing monster importer and reference evidence, World, Combat, Characters, Silver and Items ownership; no parallel engine, no new gameplay code. Reused the compiled private checkpoint `3ff376706bdd1cae766c1f7d4c46256ccc8f36c0` on Ambaroski. This is not a runtime test of current main.
- Real map-data geometry PASS (exit 0): byte-identical 5165 and 5517 Twin City newplain.DMap and both bridge collision scenes; existing C# reader, .NET SDK 10.0.404. Map 1002 dimensions 972×972; previously identified Pheasant reference rectangle x377..392/y451..466 has 252/256 walkable tiles; all 252 reachable from the test entry, shortest path to rectangle 125 steps. This does not activate the reference spawn.
- First isolated runtime attempt failed because the probe expected denial of a legitimate repeated pickup. FIX/ADAPT: preserve the existing idempotent pickup contract; require identical receipt and exactly one inventory item instead of denial. No server code change.
- Corrected real Windows process/PostgreSQL/HTTP-WebSocket test PASS, exit 0, 68.28 s: two authenticated network clients, map 1002, pinned Pheasant art, shared HP 3→2→1→0, no nonlethal reward, duplicate attack and foreign pickup denied, rightful pickup replay idempotent, test-only 7 EXP and 11 Silver and a single exclusive inventory item persisted after server restart. Both isolated processes stopped; owner process unchanged. No graphical-client interaction in this run.
- Evidence and exact local probe/proof SHA-256 hashes appended to existing `docs/verification/legacy-monster-reference-2026-11-25.json`. No private credentials, legacy data, third-party assets or binaries added. Classic monster catalogue rights, canonical stats and production spawn rules remain BLOCKED/UNDER REVIEW; original-client compatibility remains BLOCKED.
- Next: adapt the existing browser NPC probe for actual Pack/Unpack controls using the existing two-family conversion fixture and PostgreSQL acceptance; no new NPC or Items owner. Real Windows GUI acceptance remains deferred by owner. Do not treat this older-package hunting proof as latest-HEAD or production readiness.

## GMTest Market-route scroll conversion adapter — TESTED / MERGED (2026-11-26)

- Owner deferred real Windows GUI acceptance until further notice and requested continued gameplay work. D-073: reuse existing Test Guide dialogue/World lock, ScrollConversionPolicy and sole Items transaction, inventory and shared WebSocket controls. Prior Albetros/Impulse inventory has no verified source reuse grant. Explicit opt-in GMTest Test Guide stands in for Market NPC; no production Market location, VIP entitlement, prices, stack rules, drop rates or new item owner. No live deployment.
- Both clients offer Pack/Unpack for existing Meteor/DragonBall fixture keys from open dialogue, selecting first matching inventory slots and supplying exact item IDs/revisions plus operation ID. Server revalidates selected character, living lease, NPC proximity, dialogue, exact typed inputs and existing transaction; denies spoofed privilege/unknown request fields. Movement/new entry/leave/close invalidates dialogue. Existing 512-byte authentication limit unchanged; opt-in authenticated requests limited to 2048 bytes for ten explicit inputs. No automated conversion or bank fallback.
- Extended existing real PostgreSQL two-family test with authenticated WebSocket denial before dialogue/after close/move, fake VIP rejection, exact replay, 10:1:10 conservation and existing inventory checks. Corrected test fixture to use the existing required test-combat flag in 9ea6946. Exact-head CI 45860919347 / job 140051399555 succeeded for 9ea6946c2e3b81d662b35a083691b5f091ada541: 191 .NET checks (61+75+11+3+8+33); both ScrollConversionPreservesExactlyTenUnitsAndRollsBackWhenInventoryFull cases (Meteor and DragonBall) passed with extended authenticated network tests. Windows cross-target compile and existing Chrome regressions passed; specific scroll button GUI interaction not tested, Windows real GUI deferred. Package round-trip 34 entries, artifact 15137658342, 1065643 bytes, SHA256 785b1947628c5b23ec4adb36232cf161da4fee851d0e1388a93a996e9cfb0112. Tested checkout ae4e79e05971a62759e83b83dc15fe1402610b83 tree 20946d6849bd0722369a913d592e7fb4f14bfeeb; PR #96 merged 93eeaaccbba27eee9ad9b0fc19debcd5d78910c2 with verified identical tree. Scroll flag opt-in only; package default runtime smoke does not exercise scroll buttons.
- Next: adapt existing browser NPC probe to exercise actual Pack/Unpack controls for the two families with the same seeded fixture and server acceptance; defer Windows GUI as instructed. Real Market NPC content/production item data and VIP scope remain unresolved. No new production feature implied.

## Private package runtime acceptance — TESTED / MERGED (2026-11-26)

- D-073: reuse the existing CI publish/manifest workflow, existing private package and existing WalkingAndJumpingResumeAtLastAcceptedTileAcrossHostRestart process regression. No new server, launcher, installer, dependency, schema, gameplay or public release. Move staging before the same existing test suite; only upload after all checks pass.
- Create a temporary ZIP from manifest-listed files and manifest; extract into a separate directory, verify exact entries/CRC/size/SHA-256. The existing process test starts the extracted server DLL (no fallback when configured), uses its packaged configs, real disposable PostgreSQL and actual HTTP/WebSocket/Chrome actions: login, character, combat, EXP/Silver, pickup/equip, jump, restart, preserved state and browser jump. Keep the existing local source-output test mode. No duplicate runtime test.
- After acceptance, verify staged and exercised package files remain identical to the manifest, then upload using the existing artifact step. CI 45859059506 / job 140044982774 passed for c33acf20de8632c1afb8b876ee91c20b958f644c: 191 .NET checks (61+75+11+3+8+33), 34 ZIP entries, extracted server process restart/Chrome regression passed, manifest bytes matched after acceptance. Tested checkout 04fd33839330737e683d52c448d5f6b6e87023d2 tree 8d24cddcbd74b13c84349ed65dc0c011daa752a3; merge ebffdd94fba26c7da9fe236129e29fcdd53edc18 verified identical tree. Artifact 15138625132, 1057791 bytes, SHA256 8e84f3c6d4332f5c764ea6a505dd123b4aa6db26c20165bf226143459058899c; expires 2026-12-10T16:30:18Z. CI exercised locally extracted package content before upload, not a re-downloaded GitHub ZIP. This exercises server/browser on Linux runner; Windows cross-target build only, no real Windows GUI, clean-machine installer, independent download validation or live deployment. Existing artifact remains available.
- Next: adapt existing Windows GMTest client probe and published package acceptance for a genuine Windows runner GUI/login test if available; use existing test harness and isolated PostgreSQL, no original-client binaries. Final launcher/patcher/install setup remain separate approval gates under D-062/D-064.

## Private exact-checkout GMTest build artifact — TESTED / MERGED (2026-11-26)

- D-073: reuse the existing Server/WindowsLogin projects, locked restore, existing Release publish pattern and existing CI artifact upload. Prior local integrated package was verified but not available through GitHub. Adapt the existing CI workflow, not a new launcher/installer, runtime engine or separate release pipeline.
- After all existing acceptance steps pass, publish framework-dependent DLLs from the same checkout (no platform-specific apphost), validate both tracked private GMTest configs, run existing server config check, enforce package file allowlist and reject CI credential marker. Record checkout/tree, file hashes and actual shipped NuGet license metadata, include packaged license files when declared; no legacy assets, original executable, database, secrets, new dependencies or public release.
- Exact-head CI 45858269435 / job 140042260371 passed for bc0191db8506af48e3e6d2046d8fa7f82cbe8cea: 191 .NET checks (61+75+11+3+8+33), server/Windows build, config and manifest checks, published 33 manifest-listed files (3039952 bytes, plus manifest). Actual tested checkout c065b97e62be52e197109227e0fd79d0806b7d62, tree 46e69ccafb2e0a046d89f6b1f3749130506c0af0. PR #94 merged bb006abb2350295331ee267622b51d88f1758340; remote main verified same tree. Private Actions artifact 15135864914: 1057755 bytes, SHA256 4f204fbd1c6798b71b9101ff40b8fce59408fb2842221eb5b5d291f7b0255acf, expires 2026-12-10T16:25:36Z; metadata verified via artifact listing. ZIP contents validated by CI before upload, not independently extracted here. Requires installed .NET runtimes and separate disposable PostgreSQL configuration. License metadata is not full redistribution clearance. Not a self-contained Download & Run release or real Windows GUI proof. No live deployment.
- D-038 server transaction already exists; runtime conversion remains blocked on authoritative VIP/Market access and O-005 entitlement scope, not another synthetic grant. Next: reuse existing published-server bootstrap and process smoke fixture to run the private package in isolated CI with disposable PostgreSQL; verify the packaged DLLs rather than source output. No new launcher or deployment.

## Existing fixture item catalogue display — TESTED / MERGED (2026-11-26)

- D-073: adapt existing GmtestItemCatalogue and existing persisted template_key. Saved Albetros/Impulse catalogue rights and production mappings remain unverified; no legacy import, new template keys, gameplay balance or source owner. Twelve existing fixture templates get distinct English names and display types; template 0 retains the established label.
- Existing ground/pickup/inventory/warehouse and revision-bound trade projections now expose catalogue name/type/key. Equipment is still template 0 only. Stale and accepted trade receipts do not disclose current item metadata. Browser and Windows reuse server names, including trade previews. No change to eligibility, recipes, issuance, prices, inventory capacity or schema.
- Extended existing authenticated PostgreSQL/WebSocket restart scenario with a seeded Meteor Scroll fixture, identity through ground/pickup/storage/trade/recipient reconnect and unchanged equipment denial. Catalogue uniqueness/unknown-key and event stone preview checks, Chrome name assertion, Windows cross-target compile. Exact-head CI 45857382399 / job 140039205920 succeeded for 12a888b3ad8e1e46c6fef186f79e9dafda12ca38: 191 .NET checks (61+75+11+3+8+33), including catalogue, extended scroll WebSocket transfer and Training Ground Chrome jump; Windows cross-target build passed. PR #93 merged 198d44290aef81412e3600fb78a9db18bc6e3506. No live deployment or Windows GUI proof.
- CI attempts: 45856490871 failed on three xUnit2031 assertions (corrected in e37ea22); 45856704245 built server/Windows and passed catalogue uniqueness, event stone and extended scroll network/restart tests, but failed the existing Training Ground Chrome button hit-test. Probe now waits for item refresh idle and re-centers on failed hit tests, still requiring stable real mouse input and server acknowledgement. Root cause suspected asynchronous layout displacement, not yet confirmed; no jump rule or production UI change. Exact-head rerun passed; root cause remains suspected, not proven.
- Next: adapt existing CI build/publish and artifact upload into a private framework-dependent GMTest package with exact checkout manifest; no new installer or deployment. D-038 conversion already exists, but O-005 VIP entitlement scope/duration and actual Market access authority remain unresolved; no fabricated grant or NPC authorization. Production catalogue/import and player-facing recipe/issuance rules still require verified lawful existing candidates and explicit approvals; no synthetic template is a production classic item.

## Revision-bound Trade upgrade preview and transfer readback — TESTED / MERGED (2026-11-26)

- D-073: extend existing sole item writer, pending trade query, revision fences, inventory readback and client controls. Prior verified source-reuse evidence applies; no new trade system, migration, dependency, legacy code or pricing/escrow policy.
- Offer/list responses show upgrade fields only when the same offered item revision remains in sender inventory. Stale offers retain cancellation access but suppress item stats and disable recipient acceptance in both clients; server revision/ownership checks remain authoritative. Accepted receipt/replay does not read or reveal a recipient's later item state. No automatic cancellation or new trade mechanics.
- Extend existing authenticated PostgreSQL/WebSocket restart scenario for upgraded item preview, stale rejection, cancel, re-offer, accepted replay, exclusive ownership, and same upgrades after recipient reconnect. Chrome default preview before consent and Windows cross-target build in existing CI. Exact-head CI 45855138290 / job 140031410807 succeeded for 8b1f351a5a96cc897821d1ebcb03f942f540881d: 190 .NET checks (61+74+11+3+8+33), including extended authenticated PostgreSQL/WebSocket restart scenario. PR #92 merged b1c16486c287f196aae1c98b618230bb48012345. No actual Windows GUI or live deployment.
- Next: adapt existing server-owned item catalogue display so distinct existing fixture templates (equipment, scroll, event stone) retain their identity in inventory and trade instead of every item being labelled GMTest Loot Token. Production composition recipes and event issuance remain unapproved/blocked. Do not infer full gameplay readiness from these GMTest fixtures.

## Shared equipment and warehouse upgrade readback — TESTED / MERGED (2026-11-26)

- D-073: extend the existing inventory readback pattern in the same Items owner, existing equipment/warehouse move receipts and list queries, authenticated WebSocket projections and existing client controls. No new module, protocol command, source import, migration, dependency or gameplay value. Prior reuse evidence remains valid.
- Read Plus, Minus and composition progress/threshold together with identity/revision inside existing locked move transactions and location lists; replay still revision-fenced. Both clients use the same display formatter for inventory/equipment/warehouse, Windows lists allow horizontal scrolling. Old-server responses without the fields retain previous labels.
- Extend the existing authenticated V5 migration/restart test using the existing upgraded item fixture: equip/replay, host restart, unequip, warehouse deposit/replay, host restart, withdraw/replay, exclusive location and foreign-owner denial. Chrome probe verifies visible default upgrade fields in both locations. Windows cross-target compile only. No live DB/deployment. CI 45854021439 / job 140027526852 succeeded for 991928388775ea1299df44854aff0940e8c08bdb: 190 .NET checks, Windows cross-target build, Chrome location display and extended EquipmentWebSocketPreservesV5ItemAcrossHostRestarts passed. PR #91 merged 15a39c30c95d2ce360d7a61cc6a4ce87cd674bcc.
- Next: extend existing Trade offer/readback with revision-bound upgrade details. Actual player-facing composition requires approved recipe/points/access rules, not a synthetic fixture exposed to players.

## Shared inventory upgrade readback — TESTED / MERGED (2026-11-26)

- D-073: adapt existing TestInventoryItem, sole Items reader, authenticated BrowserLoginHost inventory projection and existing browser/Windows inventory controls. No new inventory owner, command, protocol, legacy asset/source import, schema, dependency or production balance. Saved source candidates do not supply verified lawful compatible adapters for the independent clients.
- Pickup/list read one row's identity, revision, Plus, Minus magnitude and Composition progress/threshold together; existing authorization and item ownership gates unchanged. Both clients render server-provided values (old response without fields retains old display); no player mutation or eligibility authority. Scope inventory only, not equipment/warehouse display or composition UI action.
- Extended existing V5 migration / authenticated WebSocket restart scenario: actual compatible material consumption and partial progress, synthetic legal Minus readback in isolated schema, host restart, same item revision and owner-only inventory projection. Existing equipment tests retained. Added Chrome DOM assertion for visible default Plus/Minus text and horizontal scrolling for longer Windows inventory labels; cross-target Windows compile in existing CI, not a real Windows GUI test. CI 45853029294 / job 140024065985 succeeded for ace5d048d501b65dc73081bf9a8a445266b872c5: 190 .NET checks (61+74+11+3+8+33), Windows cross-target build, existing Chrome probe with upgrade-text assertion, and EquipmentWebSocketPreservesV5ItemAcrossHostRestarts passed. PR #90 merged 6ba900033a4cb6a6b9464b6a2f014ab90e55bdef. No deployment or real Windows GUI test.
- Next: reuse existing equipment and warehouse readers/projections to extend the same server-owned upgrade readback to those locations, preserving revisions and exclusive ownership. Player-facing composition commands require approved server-owned recipe/points/access rules; event issuance and actual Minus acquisition remain blocked on their source owners. No unapproved fresh gameplay scope.

## Server-owned upgrade stage snapshot — TESTED / MERGED (2026-11-26)

- D-073: adapt existing ItemUpgrades, Items composition transaction and Operations VersionedConfigurationManager; saved source inventory shows no verified reuse grant for Albetros/Impulse or approved stage rows. No alternative stage manager, legacy import, schema or dependency change.
- Immutable UpgradeStageLimits bounds version/Plus/discrete Minus against existing compiled and PostgreSQL ceilings. Existing Server bootstrap reads its current versioned configuration snapshot and shares it with Items; no activation endpoint, restart-based future configuration and persistent approval/readiness/audit still pending. Defaults remain exactly +9/-5. No stage number, lower production cap or future +10/+11/+12/-7 activation invented. Existing Minus source eligibility can evaluate the same trusted snapshot; no actual Minus issuer exists.
- Composition rejects new work at/above stage limit or exceeding it, before consumption, but previously committed exact replay and item readback remain intact. Existing transactions, item IDs and receipt semantics preserved. Added unit and real PostgreSQL regression for lower synthetic caps, no consumption on denied upgrades and unchanged replay/readback after a different snapshot. CI 45849396159 / job 140011468282 succeeded for 4d5a6f5bb5ac3e432d1338aea0490753868c1c2a: 190 .NET checks (61+74+11+3+8+33); both stage unit and PostgreSQL regressions passed. PR #89 merged 1e2f9588c0e9e90605d240b56f1e804e58301083. No live migration/deployment or real UI claim.
- Persistent readiness-based activation and real acquisition/reward integration remain separate gaps requiring approved stage rows and source policy; no client-provided caps.

## Discrete Minus tiers and source guard — TESTED / MERGED (2026-11-26)

- D-073 reuse decision: adapt existing Gameplay ItemUpgrades, existing Items migration owner and existing upgrade/real PostgreSQL tests. Saved Albetros/Impulse source references lack verified reuse rights and approved gem/loot values; no import, replacement owner or new acquisition engine.
- D-072: active persisted/constructed magnitudes restricted to 0/1/3/5; legal future 7 remains inactive. Migration 23 adds validated CHECK without modifying existing rows or migration checksums; any legacy invalid row aborts migration rather than silently changing gear. Existing +9/-5 cap unchanged. Existing loot still grants zero Minus; source guard checks trusted applicable equipment/weapon/Reborn eligibility facts, identical Manual/Auto Hunt restrictions, denies unknown sources and inactive tiers. No new grant path, rarity, gem cost, combat formula or stage activation.
- Extended existing Gameplay tests and CI workflow plus real PostgreSQL regression for legal/illegal stored tiers and durable Plus independence. Exact-head CI 45848266016 / job 140007503757 passed for b6326d3825f0e85635fe4bf2bbd95c9cc15a567c: 188 .NET checks (60+73+11+3+8+33), including MinusTiersAreEnforcedInPersistedItemsWithoutChangingPlus. PR #88 merged 556ccbd6d5d23e919e2b2543c6abd5a98973928b. No live database migration or deployment.
- Next: adapt server-owned active upgrade-stage snapshot using existing versioned configuration and ownership, with no higher-cap activation. Actual Minus acquisition remains blocked on approved gem/Reborn/loot rules and eligible catalogue.

## Event-only Plus Stone material boundary — TESTED / MERGED (2026-11-26)

- D-073: reuse existing catalogue, item writer, ownership/revision fences, trade and composition transaction. Existing ordinary loot/combined rewards and shop/scroll paths are not event issuers. Saved Albetros/Impulse reference rights and production material values remain unverified; no legacy import. Event Engine remains design-only, so no runtime event settlement or issuer fabricated.
- Migration 22 reserves synthetic material template 11 and event-reward provenance placeholder, rejects missing provenance/ground/equipped/sold/upgraded stones. Existing migration checksums preserved. Ordinary drop and combined reward paths reject the template before reward callbacks. Existing progress composition accepts a provenance-bound stone fixture only as material, not as target or direct-outcome donor. Existing trade path preserved. Test-only one-point exact-fit behavior unchanged; no approved tier or production point value inferred.
- Real PostgreSQL regression seeds one explicitly synthetic row in the isolated test database only, then checks missing-provenance denial, hunting/combined denial, consented trade, pending trade fence, invalid target, legacy bypass denial, single consumption, replay and reload. No runtime issuance, event eligibility, production catalogue, stage configuration, live DB or client changes. CI run 45847555315 / job 140005053913 succeeded for 09d8cc66c6b6a0fb23d72e2a9961fc41addf1843: 127 .NET checks (72+11+3+8+33); EventStoneFixtureCannotBeHuntedAndUsesExistingCompositionAndTrade passed against PostgreSQL. PR #87 merged e5b0ddf8ab0b7cc54b7c984cdf2839831b645505. Not deployed.
- Next: adapt the existing ItemUpgrades and acquisition validation for D-072 discrete Minus tiers, preserving the current active caps and existing rows; no unapproved migration or reward values. Event settlement issuance remains BLOCKED pending an approved central event owner, eligible event policy and verified source reuse or explicit fresh-build approval. Do not represent fixture provenance as real event authorization.

## Durable equipment composition progress — TESTED / MERGED (2026-11-26)

- Owner approved continued server work without manual VM/PC tests. D-073 reuse decision: existing Items composition transaction, catalogue compatibility, ownership/revision/trade fences, consumption lineage and receipts preserved. Saved Albetros/Impulse references have no established general reuse grant or validated compatible production points; no legacy import. Adapted existing transaction, not a second owner.
- Additive migration 21 stores per-item progress and bound next-level threshold; existing migrations unchanged. Shared transaction supports explicit trusted test-only threshold with one fixture point per compatible donor, exact-fit single-level upgrade, progress/reset and durable exact replay. Overfill or changed threshold during partial progress fails without consumption until production semantics approved. Old direct-outcome fixture cannot overwrite unfinished progress. Current +9/-5 envelope unchanged. No client commands, production recipe/points, Plus Stones, staged-cap activation or Minus-source implementation added.
- Added real PostgreSQL regression to existing BrowserLoginHttpTests class for concurrent identical replay, partial progress across store reopen, wrong threshold, incompatible donor, overfill, legacy override denial, exact completion and durable readback. CI 45846636467 / job 140001905209 succeeded for 8d34ed9610fb3834500b94c782f2ea6c422ad628; 126 .NET checks (71+11+3+8+33), all three composition real DB tests passed. PR #86 merged d8cb6cd68e004a88e342e4cbc744f13e9acd2a6e. Not deployed. No live DB change, assets or dependencies.
- Next: approved stage/Minus and event-only Plus Stone work in existing owners. Original-client and manual UI acceptance remain pending.

## Integrated exact-head server + Windows publish — BUILD / ISOLATED RUNTIME TESTED (2026-11-26)

- Owner approved shared-client build and runtime test. Reused existing ServerScrollConversion-v1 and ServerTaoist-v1 inputs on Ambaroski; recovered exact current Windows Program.cs Git blob aa5bfddb0147268abd9766b85bc719136389648c from ServerTaoist-v1 instead of transferring it or rebuilding a client. All 96/96 tracked src, Windows client, config and build-property input blobs matched main 3ff376706bdd1cae766c1f7d4c46256ccc8f36c0. No local Git checkout or local branch status asserted; isolated verified source snapshot only.
- D:/CQ GPT/TwinCityEvidence/Integrated-3ff3767: SDK 10.0.404 locked restore and Release publish of existing Server and WindowsLogin projects both PASS, exit 0. 33 published files, 3301757 bytes. Server DLL SHA256 04F76B4ADC9FB9FA8199D2FB3F8FDF016A1B1AB0815E149FF019DC5F6A995ACD; WindowsLogin DLL SHA256 1B7C0F473C357373FB173DA6E7DCC4E70BC02398585AAD5EB45D244DCD5D3CAD. --check-config exit 0; original protocol remains undecided and oldJumpStyle config retains historical 5065-style-pending-validation metadata, not a measured jump claim or approved rule change.
- First isolated runtime attempt failed before DB startup because postgres-portable lacked share/postgres.bki; reused existing complete postgres-core-portable install, fresh disposable DB and distinct loopback ports 15447/18147/9947. Published server /login HTTP 200; real PostgreSQL account provision via existing Accounts owner and temporary HTTP/WebSocket smoke harness: invalid login denied, valid login, handoff, Ninja creation/selection, WorldEntered on Training Ground map 32001, successful movement, reconnect retained exact character identity and map. Native WindowsLogin published application launched with nonzero window handle 198712; exit 0 for orchestration, runtime 16.16s. No graphical-client login/interaction or Twin City test in this checkpoint; no original-client compatibility, combat, full game or clean-machine release claim. Test processes stopped; zero listeners on the three test ports after cleanup.
- Local framework-dependent private build archive CCE-GMTest-3ff3767.zip at Integrated-3ff3767, 36 entries (33 publish files, two tracked configs, one source manifest), 1166192 bytes, SHA256 B51BAA1551A86158CCE5AE0C79372C01C3C01C4574E6C256504D215F4ABB1242. No database, test credentials, third-party client assets, legacy binaries or new runtime source in archive; existing Npgsql dependency unchanged. Archive not uploaded or deployed. No new gameplay, source, dependency, live database or production changes; existing original 5517 trust/endpoint blocker remains.
- Next exact action: run the existing Windows GMTest real UI acceptance against this exact published server in isolated realm (login, character, Twin City, movement, jump), preserving existing VM and data. Do not repeat successful build or API tests without cause. No final client selection.

## D-073 Client-to-World alternate 5290 gate — BLOCKED; existing VM healthy (2026-11-26)

- Owner approved prioritizing Client-to-World. Reused documented original 5517 revoked signer/unsupported private endpoint, 5165/5987/5127 qualification outcomes, and prior live Windows/Edge/PostgreSQL cross-client trade proof. No repeated gameplay tests, no new renderer, no fresh codec or legacy import. Existing Albetros1.1 source folders Albetros.Login/Game/Encryption present on Ambaroski; prior static source comparison remains reference only, not licensed reusable code or verified wire pairing. Selected existing 5290 archive for one bounded alternative qualification because the existing inventory identifies an Exodus5290 login/movement reference (incomplete gameplay, no general reuse grant); not a final selection or authorization to import.
- Ambaroski D:/CQ GPT/conqer clients/5290.7z: 366668841 bytes, 19233 listed entries (tar exit 0), SHA256 A0DC14842F3F2F86648763E7B60928F423A5B74EA25D21F8E105FE321D477D96. Selected five files extracted as data to ClientCandidates/5290-ReadOnlyQualification, exit 0, version.dat=5290. Conquer.exe SHA256 0193DF6781B5C4138C8F829518393A33920F19874A33BE6F99B855E6AA297022; play.exe SHA256 E11CC825B63888824A19267E859D2FD95FA8CBCBB544F3EB1CDCF42665396C32. Both Authenticode UnknownError with explicitly revoked certificate and no timestamp; readme copyright notice only, no permission established. Not a full archive integrity or malware scan; no execution, endpoint modification, security bypass, source copying or distribution. 5290 launch/login BLOCKED / NOT RUN, source pairing and rights unverified.
- Fresh read-only VM check: both devices online; existing server PID 692 listening 127.0.0.1:18080 and :9959, PostgreSQL PID 10884 on 127.0.0.1:15432; HTTP /login 200. This is health evidence only, not a fresh login, world-entry or gameplay test. Earlier live cross-client monster/loot/trade/reconnect proof remains valid for its exact older checkpoint, not latest HEAD deployment. No working-tree git checkout found among immediate Ambaroski project children; local sync/status remains unknown.
- Next decision/gate: original 5517 remains the primary candidate under D-005/D-063, but no supported trusted private client/bootstrap and permission have been established. Recommend explicit owner choice to resume the existing independent Windows client (not a rebuild; keep shared server and existing tested client, rights-cleared assets only) as practical playable delivery path while original compatibility remains separate BLOCKED. Do not silently change client selection or repeat known-blocked artifact tests. No runtime source, DB, dependencies, assets or deployed processes changed.

## Mandatory reuse-first implementation gate — CONFIRMED (2026-11-26)

- Owner clarified D-073: existing functional code/client/source first, repair broken functionality, seek existing alternatives if repair is impractical, then adapt compatible verified components. Where no usable solution exists, explain the concrete gap and seek specific approval before new feature implementation. This applies to all project surfaces; prior specific authorizations remain bounded.
- Remote read-only directory check on Ambaroski confirmed existing 5517 client, Albetros1.1 source and ClientCandidates directories. Directory presence alone does not prove compatibility, safety, completeness or rights.
- Updated AGENTS, DECISIONS, PROJECT_SPEC and ROADMAP; existing module ownership and all gameplay decisions preserved. Documentation-only change; no runtime code, dependencies, assets, secrets, database changes, build or test claims.
- Next exact action: for the pending active Stage/discrete Minus/composition progress/event-only Plus Stone slice, inspect the existing Items/Progression owners and relevant saved composition/reward references; identify reusable/repairable parts and report any actual fresh-build gap for approval before implementation. Original-client selection remains unresolved; no new candidate or deployment approved.

## Plus Stone event sourcing and discrete Minus progression — CONFIRMED (2026-11-26)

- Owner clarified D-071: Plus Stones are event rewards only, never manual or Auto Hunt drops. Initial +1 Stone is an example; later event rewards may be changed via validated versioned stage-aware configuration. No rates, quantities or reward table invented.
- D-072: legal Minus magnitudes 0/1/3/5/7 only, no -2/-4/-6. -1 from eligible Reborn, Super Tortoise Gem or very rare applicable equipment hunting. -3/-5 from Super Tortoise Gem or very rare weapon-only hunting, -5 weapons rarest. -7 Super Tortoise Gem only. Active Evolution stage limits every acquisition/upgrade path; exact probabilities, gem amounts, Reborn eligibility and classic application evidence remain open.
- D-070 amended to remove -6. Exact later-stage -7 placement not approved. Updated existing specifications, decisions, agent instructions, stage/economy design, roadmap, contracts and invariants. Historical records below remain historical; this entry supersedes their conflicting rules. Documentation-only checkpoint: no runtime code, schema, live database, builds or tests changed. Existing ItemUpgrades and SQL still have 0..5 range, not yet discrete tiers.
- Next exact action: implement the server-owned active Stage and discrete Minus/source guards together with durable composition progress and event-only Plus Stone issuance in existing owners, retaining current active caps until validated migration.

## Owner-approved Lottery, progress composition and staged future caps — CONFIRMED (2026-11-26)

- D-068: add in-game Lottery. Entry currency/cost, odds, prizes, limits and budget remain open; D-026 play-to-win remains binding. D-069: retain Plus Stones; same-type compatible gear and stones contribute to persistent per-item composition progress, with server-owned thresholds, atomic consumption and active stage gates. D-070: initial staged envelope up to +9/-5, later sequential +10/+11/+12 and Minus -6/-7 unlocks, absolute future +12/-7. Prior prohibitions amended; exact first five proposed rows preserved and later Minus association/readiness thresholds not invented.
- Updated authoritative specification, agent instructions, decisions, stage/economy design, roadmap and existing ownership/contracts/config/invariants. This is a requirements checkpoint only; current ItemUpgrades and SQL checks remain +9/-5, current synthetic composition does not persist progress or accept stones, Lottery not implemented. No code, live database, deployment, rates, lottery odds or rewards changed. Latest tested runtime checkpoint remains PR #85 at 11f17c424b5722085cd0ef7ea3dc21635d28f544 (CI 125 checks).
- Next exact action: implement server-owned versioned active upgrade caps and durable per-item composition progress with Plus Stone catalogue support in the existing Items owner; use explicit test-only thresholds until production balance approved. Then Lottery through existing item/economy settlement. No premature higher-cap activation.

## Complete classic baseline scope — CONFIRMED (2026-11-26)

- Owner clarified that the full standard Classic 5165 Conquer functionality is required; previously enumerated custom features are additions or explicit overrides, not an exhaustive scope. D-067 recorded in PROJECT_SPEC, DECISIONS, AGENTS and ROADMAP. Preserve/reuse working lawful baseline behavior, integrate missing functionality in existing owners, and track baseline coverage in the existing evidence matrix. Explicit exclusions and confirmed Evolution boundaries remain. No new production values, later-version mechanics, source selection or deployment authorized by this clarification.
- Latest functional checkpoint: integrated Composition and Scroll Conversion PR #85 merged after CI 45833489247 succeeded (125 .NET checks, including both real PostgreSQL scroll and composition cases). Build/publish already verified on Ambaroski; no live database migration or deployment.
- Next exact action: durable VIP entitlement in the existing Accounts/privilege boundary, enabling future shared scroll access without direct combat-power grants; preserve the full baseline scope in subsequent implementation. Original-client compatibility and full baseline coverage remain incomplete.

## Exact Meteor / DragonBall scroll conversion — TESTED / MERGED (2026-11-26)

- Owner requested continued implementation with assistant-operated command tests only. No manual native/VM acceptance, legacy client audit or live deployment. On PR #85, CI 45832465627 executed 10 compatibility policy cases and both dedicated real PostgreSQL composition transaction cases successfully, but overall failed on existing real Chrome Training Ground jump targeting. Kept main unchanged. The browser probe now waits for an enabled, stable hit-testable button before CDP click (bounded frames); no gameplay change or disabled assertion. Root cause not proven; corrected probe passed in CI 45833489247.
- D-038 implemented in existing Items owner: exact 10 Meteors <-> 1 Meteor Scroll and 10 DragonBalls <-> 1 DragonBall Scroll with typed server-owned catalogue keys, inventory-only distinct inputs, owner/revision/template/trade checks, one transaction, exact retry receipt and consumed input lineage. Full output inventory rolls back all mutations; no bank fallback, stack/fee/cooldown or auto-hunt conversion. Existing migrations immutable; migration 20 extends template bounds and adds receipts/consumption lineage, not a second live inventory. Existing shop token price cannot buy/sell scroll templates. All new item types are private synthetic fixtures; production IDs and actual VIP/NPC adapter wiring not established.
- One shared access policy supports trusted VIP1..3 right-click or current Market dialogue; rejects invalid entitlement and active Auto Hunt. No network command accepts entitlement fields. Player-facing VIP/Market integration is pending.
- Two real PostgreSQL command-test cases include both families, invalid quantity/duplicates/wrong family/route, concurrent identical pack, blocked replay with new operation, full-inventory rollback, exact unpack and durable output identity. Included in existing BrowserLoginHttpTests CI filter. Ambaroski ServerScrollConversion-v1 locked restore, 92/92 source/config blob match, Release build/publish PASS (0 warnings/errors). CI 45833489247 SUCCESS: 125 .NET checks (70 Accounts/browser/PostgreSQL, 11 bind policy, 3 artifact, 8 signer, 33 protocol/observation), both scroll cases PASS, both composition cases PASS and browser jump restart PASS. PR #85 merged at 11f17c424b5722085cd0ef7ea3dc21635d28f544. No secrets, dependencies, legacy assets or live DB changes.
- Next exact action: implement durable authoritative VIP entitlement, then connect typed item conversion to that entitlement and Market dialogue, without unapproved monetization values.

## Composition compatibility and catalogue gate — TESTED / MERGED (2026-11-26)

- Owner approved continuation. Previous composition PR #84 merged at `a815ef6647dafd27bd897bf06bf3142e2520599a` after CI 45829848656 passed 111 checks, but subsequent explicit log inspection found that the new ItemCompositionTransactionTests class was excluded by the existing BrowserLoginHttpTests filter. Corrected the test class to the existing partial BrowserLoginHttpTests so the original transaction case and new compatibility cases actually execute. Do not claim the previous dedicated composition test passed before this correction.
- Added one catalogue-owned compatibility guard: explicit matching group, matching handedness, and exact same class and type for class-specific equipment. Unknown, unclassified or invalid metadata fails closed. No production group mapping, recipes, rates, or costs invented.
- Added immutable-on-existing-mutation fixture template key via migration 19; old GMTest tokens default to TestAccessory. Drop creation and grant replay bind the template; the composition transaction resolves metadata from locked persisted rows, never player-supplied metadata. Six synthetic compatibility examples plus unclassified fixture only; non-accessory fixtures cannot be equipped in the existing synthetic accessory slot. No production item catalogue or new player command. All normal drops remain unchanged.
- Added ten compatibility theory cases and one real PostgreSQL test exercising incompatible persisted class/type/handedness/unknown donors, unchanged inventory/revisions on rejection, successful matching donors and reload. Existing transaction case now included in command CI. Release build PASS; CI 45832465627 confirmed both real PostgreSQL composition cases and all ten compatibility cases PASS; one browser jump probe failure prevented the initial merge; subsequent CI 45833489247 passed and PR #85 merged. No live DB change or deployment.
- Next exact action: finish verification then continue the confirmed exact ten-to-one scroll conversion rules without unapproved economy values.

## GMTest composition transaction — IMPLEMENTED / BUILD PASS / MERGED; dedicated test pending (2026-11-26)

- Continued owner-approved server work, command tests only; no manual native client/VM acceptance or live deployment. Built on corrected Taoist branch `ea9891dac29197b6f91e2e9efdc44e256aa0431b`, with migration 17 reserved for Characters (previous attempted 16 collided with existing Items Training Ground migration; initial CI passed both new specialization cases but failed existing item migration checks).
- Added migration 18 to existing Items owner: durable plus 0..9 and damage-reduction magnitude 0..5, a separate terminal consumed state, and composition receipts with exact donor IDs/revisions. Existing rows default zero and are not retired. Old migration SQL/checksums preserved. No extra realm/database, dependencies, imported code, assets, binaries or secrets.
- Server-only private TestAccessory transaction: the trusted caller supplies an explicit fixture outcome and donor set; no player-facing composition command, production catalogue/compatibility mapping, recipe, success rates, costs or damage formulas. Existing synthetic tokens are homogeneous. Owner lock, inventory/ownership and revision gates, pending trade denial, exact replay receipt, atomic donor consumption and target revision/plus mutation; consumed rows cannot be re-equipped, picked up or warehoused. Plus Stones not introduced.
- Added real PostgreSQL command test for invalid cap/owner/revisions/donors, trade fence, concurrent identical replay, no resurrection, equipped target and durable reopened state. Ambaroski ServerComposition-v1: 89/89 source/config Git blobs match, locked restore, Release build and publish PASS (0 warnings/errors, process exit 0); no manual runtime acceptance. CI 45829848656 passed the existing 111 checks; new test excluded by filter. PR #84 merged; dedicated test remains pending until the compatibility checkpoint.
- Next exact action: confirm both branch suites, then proceed to approved equipment compatibility and composition recipe integration only when authoritative data is available.

## Initial Taoist advancement — TESTED / MERGED (2026-11-26)

- Owner authorized assistant-operated command tests, with manual native/VM acceptance unavailable. Continue development; no public listener or external network exposure. Ambaroski responded; targeted Tailscale/WireGuard command/service check found neither. Remote private access remains a separate setup task.
- Reuses Characters, TaoistTrainingPolicy and World transition fence. Additive migration 17 stores an explicit GMTest training state; existing rows default false. The storage placeholder WaterTaoist is not a final class grant; wire projection uses -1 plus taoistTraining=true, and Reborn is denied before specialization. Six final classes and direct eligible Reborn choices unchanged. Explicit GMTest flag CLASSIC_EVOLUTION_GMTEST_TAOIST_TRAINING=1 replaces direct initial Water/Fire creation with the Taoist training route, preserving previous fixtures when flag absent. Existing training characters can finish advancement even if flag is later disabled.
- Server validates selected owner, level >=40, both permitted choices, no active World lease, one-time transition in locked Characters transaction; no level/EXP reset. Both existing clients expose the command outside World; player UI English. Outside-World advancement is a private test slice, not final NPC/promotion design. No production EXP, combat, skill, stat or equipment formulas added.
- New real-DB/WebSocket test covers both choices, forged/invalid choices, pre-40 denial, earning EXP to 40 through existing progression, wrong owner, Reborn denial, active-world denial, replay denial and durable readback. CI 45829198432 SUCCESS, 111 .NET checks (56 Accounts/browser/PostgreSQL), both specialization cases PASS. ASP0016 build issue fixed using the existing out-of-world helper pattern; migration 16 conflict fixed by distinct migration 17. PR #83 merged at 6e4f30dc7c4462e19fc08c26655d1ee17beece33. Native server and Windows builds PASS before the migration-number correction; final integrated server build PASS. No manual acceptance or active database migration performed. No legacy code/assets, credentials or binaries committed.
- Next action: bounded composition transaction (see above).

## Full-range GMTest EXP progression and server publish — IMPLEMENTED / BUILD PASS (2026-11-26)

- Owner explicitly parked functional tests and requested continued server implementation. Native Windows/browser/VM acceptance and original-client qualification remain parked; no runtime test or deployment was performed in this checkpoint. Existing private GitHub CI may run automatically on main pushes; no manual test run requested or claimed.
- Continued from verified main `46f66d0540cf1261965e32f09340d989a87e6120`. Replaced the existing eight-threshold GMTest EXP ceiling with one shared Gameplay progression policy supporting 129 explicit positive thresholds (through the approved level-130 second-Reborn eligibility). The previous receipt, character row lock, transaction and reward settlement are preserved. Overflow remains fail-closed. Missing/exhausted thresholds retain earned EXP rather than impose a level cap. No approved production EXP curve, class balance, or new rates were invented. Reborn eligibility policy remains unchanged. Initial Taoist training/level-40 branch still needs its durable runtime representation.
- Added pure regression test source for all six classes' eligibility thresholds, multi-level EXP/remainder, bounds and overflow; not executed or separately built. No database migration or schema change, no new dependencies, no third-party source/assets or secrets.
- Actual Ambaroski `D:/CQ GPT/TwinCityEvidence/ServerProgression-v1`: isolated copy of existing server source, refreshed to exact current GitHub blobs plus new implementation. Initial comparison identified two stale/missing Protocol5517 reference files; restored the exact current tracked versions before build. Final 87/87 tracked source/config files verified and no unexpected source files. SDK 10.0.404 locked restore, server Release build (11.98 s, 0 warnings/errors) and framework-dependent publish PASS (process exit 0). Publish contains 28 files, 2757145 bytes, in `publish`. ClassicEvolution.Server.dll SHA256 E52CDFBDF73954B6DFEB5E30655178829532E6B5300BA1417DC6F42C1821D510. Build is not proof of runtime gameplay or final download-and-run release. Active VM and database left untouched.
- Next exact action: implement durable initial Taoist training/level-40 Water or Fire specialization using the existing Characters owner and TaoistTrainingPolicy, preserving six final classes and direct Reborn class choice; build without runtime acceptance until owner resumes testing.

## Private GMTest training portal — TESTED / MERGED (2026-11-26)

- Continued from Codex main `2d92f4ca79a4d54192abb68f8299adc12f7cf748` (CI 45812386586 successful). Owner requested continued GPT implementation without repeating client archive audits.
- Opt-in `CLASSIC_EVOLUTION_GMTEST_TRAINING_PORTAL=1` requires persistent Training Ground. One server-owned bidirectional walking portal connects original private Training Ground (32001) and Training Annex (32002) with the existing World owner and character-position store. Arrival is validated before durable publication; transition rotates the lease, uses map-specific collision and visibility. Browser/WinForms collision views mark the portal; Windows pathfinding stops on map change. Jump activation denied in this fixture. Annex has no NPCs, monsters or ground-item producer; no canonical map or production gameplay values added.
- PR #82 source `4aa5270d9897b013058eff420f5a6863e556821b`, CI run 45815029385 job 139892430598 SUCCESS, merge `1afbb2248dc86b5399ba9c6460197d4d2f2cc514`. Locked restore and solution build PASS; 109 .NET checks passed (54 browser/network/PostgreSQL tests, 11 bind policy, 3 artifact, 8 signer, 33 protocol/observation tests). Explicit real PostgreSQL process test TrainingPortalSeparatesPeersAndPersistsDestinationAcrossRestart PASS (2 s): two authenticated characters, server-owned arrival ignoring forged map/coordinates, distinct destination collision, blocked portal jump, map-specific NPC/peer separation, bidirectional transition, durable database readback and destination after restarting server. Existing browser screenshot checks passed; no native portal UI or actual browser portal-click acceptance claimed.
- Ambaroski WindowsTrainingPortal-v1 locked restore/Release native Windows build PASS 0 warnings/errors; exact Windows Program.cs and WalkInput.cs Git blobs match branch, source manifest SHA256 matches local Windows files. First local editing script failed on an exact whitespace anchor before creating changes; corrected anchor and built successfully. No executable from legacy client, third-party code/assets, secrets, live DB write, restart or production deployment. VM server PID 692, PostgreSQL PID 10884, /login HTTP 200; active VM remains earlier checkpoint.
- Next exact action: stage the integrated tested sprint on a separate private VM test instance and perform native Windows/browser portal transition and reconnect acceptance against an isolated database; preserve active VM server and database. Original-client compatibility remains separately BLOCKED.

## Integrated GMTest sprint — training, durable movement and NPC Reborn (2026-11-26)

- Continued from the verified private `main` checkpoint `9a65016276d2620e0c7b84c44069715209cb5958`. Reused the existing Accounts, Authentication, Handoff, Characters, World, Items, Silver, Browser and WinForms implementations.
- `IMPLEMENTED` Original Training Ground (map 32001) runs on the existing loopback server and PostgreSQL without an original client installation. Set `CLASSIC_EVOLUTION_GMTEST_TRAINING_MAP=1` with the existing database secret, then run the published server with `--run --browser-login-port <port>`. The map uses the existing clients' collision view. The integrated process acceptance test lists the opt-in gameplay flags and uses disposable accounts.
- `IMPLEMENTED` With `CLASSIC_EVOLUTION_GMTEST_PERSIST_POSITION=1`, World validates walking, jump landings and revives before Characters commits their position. Re-entry restores the last accepted tile when it is open on the active map. A missing or unusable saved tile falls back to the validated spawn. The client receives success only after commit. Storage errors close the session so the next entry reads durable state.
- `IMPLEMENTED` Browser jump targeting is available in both map views and uses the same server command as WinForms. The movement gate, range, cooldown and collision remain server-owned. These GMTest values are fixtures; historical 5165 timing and animation remain unverified.
- `IMPLEMENTED` NPC Reborn can run in the same realm as hunting, EXP, Silver, equipment, warehouse and trade. The Test Guide still requires a current living lease and proximity. Equipment relocation uses the same item store and inventory capacity in the existing Reborn transaction. The two-Reborn cap is unchanged.
- `TESTED` Locked solution restore and Release build, WinForms cross-build, PostgreSQL 18.7 network and character suites (53 passed), and published server smoke (27 passed). The integrated process test ends the first server after acknowledgements and proves position, level, equipped item identity and Silver from a new process. The integrated Reborn test covers both transitions and third-attempt denial; eligibility levels are seeded for that test. JavaScript syntax checks passed. Local Chromium UI checks hit a misconfigured Chromium sandbox before navigation; the scripted real-browser check is enabled in the existing GitHub workflow.
- `BLOCKED` Original Windows protocol/runtime compatibility remains separate. This sprint has no native WinForms run for the new slice. Cross-map portals, complete six-class combat/progression, production items/economy and launcher/patching remain incomplete.
- Next exact action: implement one authoritative bidirectional map transition with arrival validation, peer removal and appearance on the correct maps, and PostgreSQL reconnect at the destination. Test using the same GMTest client contract.

## Reuse-first 5127 physical qualification — game signature Valid, distribution BLOCKED (2026-11-26)
- Owner approved continuing the bounded candidate qualification. Ambaroski and Conquer5517test online. 5127.7z at D:/CQ GPT/conqer clients, 307953663 bytes SHA256 CEB70FAE83E5F45D6EE87DDC9CC6951F586D676ECB32A1AF6FD47F9D657DBE2C. Windows tar.exe Authenticode Valid; archive listing exit 0 and selected extraction of five root files into D:/CQ GPT/ClientCandidates/5127-ReadOnlyQualification exit 0. No full archive integrity test claimed.
- version.dat=5127; Conquer.exe 2569480 bytes SHA256 EE18AEDB4A6910552D27BAB4849564504750F3DA49375245395E4CE53845949C Authenticode Valid, timestamp present. play.exe 70920 bytes SHA256 EEA536C85577CCD9C988D0C19CA0EE5075980267B1337B2E04C6B37FB24C99EE Authenticode HashMismatch. Zero matching historical Defender records before/after extraction; not a clean full scan or proof of safety. No binary execution. Trust gate BLOCKED for distribution despite valid game executable signature.
- Server.dat 2560 bytes SHA256 9715308105EE95C8A57997197430A43D747C3F24CCCA0DF59C913C8C5B44D664, length divisible by 256, no plain-text loopback string found; no cryptographic format/endpoint verification inferred from length. AutoPatch.dat contains literal IP and no loopback string. No endpoint contact, patching, redirection, config changes, launcher substitution or security bypass. No verified authorized private endpoint or rights. Existing SOURCE_INVENTORY/CLIENT_COMPATIBILITY_MATRIX reviewed: Impulse/Korolos remain candidate references, no exact 5127 pairing or wire evidence. No legacy build or gameplay test. No source or database changes; active server left untouched, no fresh process test in this checkpoint.
- Next exact action: qualify a legitimate publisher-authorized 5127 distribution/launcher and supported private endpoint, then confirm source pairing before isolated runtime; if unavailable, evaluate next available unqualified candidate rather than repeat blocked executable checks. No final selection.
 
## Downloaded client candidates — reserve 5987 physical trust gate BLOCKED (2026-11-26)
- Owner downloaded clients to Ambaroski. Direct directory inventory D:/CQ GPT/conqer clients: 10 files (-NewGeneration-.rar, 4267, 5065, 5127, 5187, 5290, 5355, 5517, 5615, 6090 .7z). Separate CQFirstTest/5165.7z already known; 5017 detection record exists but archive absent from this listing, 5095 not located. Availability does not imply archive integrity or trust. Exact reserve archive 984240391 bytes SHA256 9E21F42CEA426410E3C5CD34A06DDA58440316A26310AA8E93CB9690E9CE6CEE matches prior evidence. Reused historical source inventory, no repeated full audit.
- Defender antivirus and real-time protection enabled. Historical download records associate 5017.7z with Trojan:Win32/Dynamer!rfn (inactive; execution not observed), 5065.7z and 5187.7z with PUA:Win32/Vigua.A (threat active; execution not observed). ActionSuccess=True is reported, not proof of complete remediation. No settings, exclusions, restoration or deletion changed by this task.
- Installed UnRAR signature Valid; read-only archive listing confirms expected candidate files. Two selected-file extraction attempts failed (exit 10/7, syntax); third bounded extraction of six files only succeeded (exit 0) in D:/CQ GPT/ClientCandidates/5987-ReadOnlyQualification. version.dat labels 5987. Conquer.exe 6785760 bytes SHA256 2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916 reports Authenticode HashMismatch. Following extraction Defender detection ThreatID 2147734939 associates -NewGeneration-.exe with Trojan:Win32/Patcher, ActionSuccess=True, IsActive=False, DidThreatExecute=False. Stop qualification at trust gate. Other extracted file signatures not confirmed; no game executable, hook, patcher or client launched. No full nested/archive scan or compatibility test claimed. No matching verified 5987 source, authorized endpoint or rights established. Preserve artifacts without execution; no bytes, private URLs or credentials committed.
- Existing VM remains healthy: server PID 692 and PostgreSQL PID 10884, loopback 18080/9959/15432; /login HTTP 200. No runtime code, source merge, database, security configuration or server changes.
- Next exact action: bounded trust/identity and source/authorized endpoint qualification of 5127, the available not-yet-qualified pre-5165 archive closest to the target among observed unblocked candidates. No launch unless required gates pass. Other candidates remain available, not cleared. 5165/5517/5987 known trust gates are not to be repeated without new evidence.
 
## Reuse-first physical artifact checkpoint — 5165 trust BLOCKED, 5987 not located (2026-11-26)
- Owner confirmed Ambaroski online and resumed the pending reuse-first qualification. Remote device check confirms Ambaroski and Conquer5517test online. Targeted local inventory of project, ClientCandidates, user Downloads/Desktop/Documents and alternate D: download directories (bounded depth) located no 5987/NewGeneration archive or matching source. Not a whole-disk absence claim. Historical Drive artifact remains recorded at 984240391 bytes; no repeat oversized transfer. Existing D:/CQ GPT/Albetros1.1 source tree physically present (four project files observed); not a verified 5987 pair.
- New physical evidence: existing D:/CQ GPT/CQFirstTest/5165 extracted directory (not extracted by this task) contains version.dat=5165, root Conquer.exe, play.exe, Server.dat, Flash.ocx and map/asset subdirectories. Conquer.exe 2841656 bytes SHA256 DDDCACA9ADBDE15BA78AB9AC24BA411254F60A9659CC3A22B2D4BF42021DF8F8, Authenticode UnknownError with explicitly revoked certificate. play.exe 75016 bytes SHA256 010EB4246698ABE7B86FD082649A29079F06A91F7ED3DA156081C1481770B78A, Valid signature. Server.dat 2560 bytes SHA256 ADA5F56DD8909A09B13A152DF29295BA044E82135D75FA8A035C139F85935516, unsupported trust provider form (not proven tampering). Two historical matching Defender detection records (ThreatID 242625 and 232714, ActionSuccess=True); current active threat status not established. No executable launch, trust override, config/endpoint change, extraction, legacy build, source merge or runtime compatibility claim. The valid launcher signature does not clear the revoked game binary. 5165 and 5517 remain BLOCKED; 5987 NOT RUN / artifact not located on reachable machine. Existing server/client code and database unchanged.
- Next exact action: qualify a legitimate existing client artifact with known provenance, valid trust and authorized configurable private endpoint paired with a rights-cleared source; target the reserve 5987 only when available and these gates can be satisfied. No further renderer reconstruction or redundant scans of known blocked artifacts.
 
## Owner-approved reuse-first priority — reserve 5987 physical test BLOCKED (2026-11-26)
- Owner explicitly requested stopping unnecessary independent Windows renderer reconstruction and evaluating existing compatible client/source pairs first. Preserve the already-tested Classic Evolution server, World, PostgreSQL and both independent clients; pause further Windows renderer/animation feature development pending candidate qualification. No final source/client selection, legacy code import, public deployment, or original client security bypass authorized. Existing decisions D-003/D-004/D-005/D-039 remain; this expands D-063's previous evaluation scope only to the reserve qualification.
- Reused SOURCE_INVENTORY, CLIENT_COMPATIBILITY_MATRIX and NEWGENERATION_FINDINGS, no repeated archive scan. Historical exact archive SHA256 9e21f42cea426410e3c5cd34a06dda58440316a26310aa8e93cb9690e9ce6cee; current Drive metadata returns same name -NewGeneration-.rar and size 984240391 bytes, no new checksum/access proof. Outer inventory: 51543 files, zero C#/csproj/sln, 7 EXEs, 36 DLLs, 240 unaudited nested archives; version.dat label 5987 only; modified client and historical external patch endpoint. No known compatible server source pair or permission/verified supported private endpoint. CSV3/Conquer9 6020 are later-era references, not confirmed 5987 servers; CSV3 dependency/credential-logging problems and Conquer9 rights/drift remain unresolved. Physical 5165 archive remains blocked by prior Defender PUA evidence; 5517 revoked-signer and endpoint gate unchanged.
- Practical access check: Ambaroski OFFLINE (last seen ~6h), Conquer5517test ONLINE. Targeted VM root and Desktop/Downloads/Documents/Conquer5517Test inventory did not locate reserve archive or matching source; previous Codex reference-inputs directory not mounted in current chat runtime. Historical archive transfer exceeds documented connector cap; did not repeat failed transfer. VM existing server PID 692, PostgreSQL PID 10884, loopback ports 18080/9959/15432; /login HTTP 200. No executable launch, download, scan, install, handshake, account/database write, source merge, server restart or new code. 5987 runtime NOT RUN, not a failed compatibility test.
- Next exact action when Ambaroski is reachable: locate exact already-preserved reserve artifact (or local candidate path), verify its identity and trust/authorized endpoint gates before isolated Windows launch. Stop at first failed gate; if no legitimate pairing is available, evaluate next version only against concrete evidence, not repeat preview development. Full reuse or release remains unapproved/unverified.
 
## Expanded Twin City terrain — real Windows private renderer PASS (2026-11-26)
- Owner approved Phase 1 map-rendering checkpoint. Reused the existing verified 5517 PUZZLE2/ANI/WDF extraction and existing World/DMap collision owner; original local extractor hash differed from historical record, so generation used the exact GitHub renderer source and its pinned PUL/ANI checks. Added a bounded optional --expanded mode to that same renderer. 10x8 tiles at (53,21), 80 distinct textures (DXT1/DXT3), 2560x2048 versus prior 6x4 / 1536x1024, 512-pixel offsets in both axes. Reproduced both exact PNG hashes using the final parameterized script on Ambaroski; base 1925939 bytes SHA256 47A6A88FB0C0D390F3F264DE8820B69CD8A9499526DFC8E91D3836973655C72E, expanded 6487467 bytes SHA256 966EB8F58F4506F642A69C21FBA37BBED6A06D406D2EBC2BE5EB1652CC30FBF1. No raw or derived assets in Git; private opt-in only, distribution rights UNKNOWN.
- Existing loopback asset host serves optional pinned expanded PNG via /gmtest/terrain-expanded.png when explicit CLASSIC_EVOLUTION_GMTEST_EXPANDED_TERRAIN_PNG and verified base terrain configured. Length/hash pin enforced before serving and client decode. Original base endpoint remains unchanged for browser and legacy fixed mode. Windows camera uses the larger crop in follow mode, consistent world projection with crop offset, clamped origin, existing pointer pathfinding and collision fallback. No new gameplay rules, movement speed, map loader, realm, or world owner.
- WindowsExpandedTerrain-v1: server Program.cs and BrowserLoginHost.cs baseline Git blobs matched; Windows prior source hashes matched. Server and final Windows Release builds PASS, 0 errors/warnings, locked restore. Initial expanded probe failed to select a sufficiently distant one-click destination; corrected fixture to select bounded multi-leg reachable targets from actual collision data. Second actual WinForms control-event test (not OS input), separate server and isolated prior PostgreSQL on Ambaroski map 1002: 16 accepted walking steps on multi-leg click path, follow camera showed terrain outside old crop, validated render composition, returned to original position; camera transform/fixed toggle, Escape, replacement, denial and existing pathfinding regression PASS. Exit 0, server PID 26604, native PID 18676, owner HTTP 200. Brief remote device disconnect before retry, reconnected normally. Proof expanded-proof-2.json; rendered expanded PNG SHA256 7E1EB69247EEAD0DAE84C4E22DF2887AC9BFC8BDDA325D0914726491726DA407. This proves expanded visible coverage, not that player crossed the old crop boundary or entire map traversed. No independent visual inspection, full solution test, browser expanded rendering, tampered-asset negative test or VM deployment claimed. Owner server/database untouched.
- Exact tested Git blobs: server Program.cs 55bd36d56a1a0a1e93231ff0ebc17cda461c8993, BrowserLoginHost.cs 3ee2a53c68f51a074b8e1edfc346c764a86e8533, Windows Program.cs e79eaaed049fe1dbaf8944de92c0db578bfd30df, WalkInput.cs 23b1a6bae6f0564addfc09de6c1cd2783796c192, parameterized renderer 38a54e3c502f9ba6a365055ba644728f0bc5f363. No credentials, third-party code, binaries or images committed.
- Next exact action: Phase 1 character/monster animation slice using existing verified previews and World snapshots; full-map streaming and scene-cover occlusion remain pending. VM authenticated acceptance and original-client compatibility remain BLOCKED; do not bypass.
 
## Windows player-follow camera — real Windows viewport and transformed click PASS (2026-11-26)
- Owner approved the Phase 1 camera checkpoint. Reused existing TerrainView, verified private 1536x1024 Twin City crop, sprites, animation timer, 21x21 collision viewport and server-authoritative move contract. Added default follow mode for interactive client, optional fixed-view toggle, 768x512 camera window at native crop resolution, camera origin clamped to verified crop bounds and shared screen projection for terrain, player, peer markers and pointer hit tests. Legacy probe mode retains fixed view except explicit camera acceptance. No terrain outside the verified crop, no new maps/assets, server coordinates, speed or movement rules.
- Ambaroski WindowsCamera-v1: verified prior exact source hashes. Initial two builds hit WinForms designer serialization analyzer WFO1000; added explicit hidden designer serialization to runtime camera property. Final Release build PASS, 0 warnings/errors. Actual WinForms control-event probe (not OS mouse) against separate existing GMTest server and isolated PostgreSQL, map 1002: camera origin changed after accepted movement, player screen anchor remained centered, transformed click and return reached expected server-confirmed tiles, clamp extremes and fixed-mode toggle PASS. DrawToBitmap before/after composition checks passed; no independent visual inspection claimed. Existing fixed-view route, Escape, replacement, denial and collision regression PASS, one-click route 8 steps. Final native PID 23980, server PID 23040, exit 0, owner HTTP 200.
- Local proof D:/CQ GPT/TwinCityEvidence/WindowsCamera-v1/camera-proof.json SHA256 1B9A7F7C9A00067CC22A45516997FB9E692D35DCD83540B0309AF1D28179952F; camera-before.png SHA256 95969085C62F2248C82C2EC6E34CA622F83D567F1BAEE3BD88044F65EDE49D56; camera-after.png SHA256 88EA63C326D22E258C217CB17BD8406FE36E0858B2AD54810C38AC02A53978F6. Exact tested Program.cs SHA256 80C2567029854AEB470B14CA02CB468A9777EF4F363E30212C027A55263FBD4F and WalkInput.cs SHA256 9D23AF0C53EC0F096014DA6A2020A6BDFC1611F6A4B1AECF325F1D6BC8B10D3B. Git blobs 1fdf23e5bb339f5b0896d9424989a3ef94f4ed18 and 4dc94012cca54375da4f8e2067ae5a5f20dd1d6a. No third-party assets, binaries or credentials committed. No VM deployment, VM authenticated test, full-solution test, browser camera parity or full map rendering claimed.
- Next exact action: evaluate existing licensed/authorized terrain coverage and extend bounded Twin City renderer using existing map loader and collision authority; no duplicate renderer or invented terrain. VM authenticated acceptance and original-client compatibility remain BLOCKED.
 
## Windows pathfinding route controls — real Windows cancellation/replacement/denial PASS (2026-11-26)
- Owner approved completing Phase 1.2. Reused existing Windows route planner, server move contract, pinned private terrain/body/walk preview, and prior isolated PostgreSQL fixture; no new gameplay system or server rules.
- Replacement clicks during an in-flight route request now wait for the authoritative reply and plan from the acknowledged position. Newer input invalidates older route ownership; Escape, non-route commands, world clear and close stop subsequent route steps. Adjacent clicks preserve the existing server request including blocked-tile denial. A click during unrelated busy work is not queued. Accepted in-flight movement cannot be undone.
- Ambaroski WindowsRouteControls-v1: verified prior Program.cs and WalkInput.cs hashes before copying; locked restore and final Release build PASS, 0 errors/warnings. First probe timed out at Moved status (cause unconfirmed); added sanitized probe-stage diagnostics; second probe PASS; strengthened replacement check to require exactly two acknowledged walk starts and reran final source PASS. Actual WinForms control-event probe (not OS input) against existing separate GMTest server and isolated PostgreSQL, map 1002. One click 8 steps, Escape stopped after first acknowledged step, replacement during pending request accepted two steps and reached latest destination, real server blocked mid-route after 7 accepted steps, no trailing step. Mid-route denial intentionally supplied a stale client collision lookup only in the probe; real server unchanged. Existing grid/terrain/arrow/collision/world-gate regression PASS. Final server PID 14672, native PID 21748, exit 0, owner HTTP 200.
- Exact tested local source SHA256 Program.cs 39709F0A46D9B1026C5B50695C3EE319AB19ABD73FA19AAC004489AC2D050330; WalkInput.cs C1133B143915A7EFDEDD866B6159D6D49E9FF8C7393126F7DC05FBD203A4242D. Git blobs 539ec6cb6b15ef443355bae053768a49afde6f96 and 53cc4d72e62698aef442974af1630a2867ff6f02. Local proof D:/CQ GPT/TwinCityEvidence/WindowsRouteControls-v1/route-controls-proof-3.json. No credentials, assets, binaries or third-party code committed. No full-solution test, VM deployment or VM authenticated test claimed. Existing owner database/server untouched; no wipe.
- Next exact action: Phase 1 camera/viewport following the player on verified Twin City terrain; retain world authority and bounded collision data. VM authenticated acceptance and original-client compatibility remain BLOCKED from earlier checkpoints; do not bypass.
 
## Windows playable client — bounded multi-step click-to-move PASS (2026-11-26)
- Owner approved Phase 1 and asked to continue. VM authenticated input acceptance remains BLOCKED by the previous tool-security gate, not retried or bypassed. Independently advanced the next already-approved Windows input feature on Ambaroski's existing isolated fixture; no VM change or new gameplay owner.
- Added bounded BFS over known open tiles in the existing 21x21 server viewport (max 40 route steps / 441 visited cells), terrain/grid picking, sequential existing authoritative move requests, stop on denial or unexpected coordinate, existing animation completion pacing, route invalidation on Escape/new input/non-route command/world clear/close. No new server speed, collision, jump, map or gameplay values. Peer refresh pauses during active route; a click while an in-flight step is busy cancels rather than queues a replacement. Escape and cancellation behavior implemented but not separately acceptance-tested.
- WindowsPathfinding-v1 exact prior source snapshot; locked restore and Release build PASS 0 warnings/errors. Actual WinForms control-event probe (not OS mouse input) against separate existing BrowserGameplayShell-v1 server and isolated prior PostgreSQL fixture on Ambaroski, map 1002, verified pinned private preview assets. Native exit 0: one terrain click reached target via 8 accepted steps, synthetic four-step obstacle detour and blocked target path rejection, grid click, arrow keys, ignored input, adjacent server collision denial, world gate and terrain click PASS. Server PID 22952, native PID 5932, owner HTTP 200. No VM deployment, owner login, full solution test, full-map pathfinding or production parity claimed. Existing isolated test character runtime position exercised.
- Local proof D:/CQ GPT/TwinCityEvidence/WindowsPathfinding-v1/pathfinding-proof.json; Program.cs SHA256 1101C3342EF8E8CE76324B5B22153B89F23186134D597ED41AAE7CBD7BA017C6; WalkInput.cs SHA256 586AFB5FFB15B47A7B71E8F589CD1B1E7F6ECF816D49BBFA5BE92B7C0E1A5A13. Only authored code and sanitized status committed, no art, credentials, third-party code or binaries.
- Next exact action: verify route cancellation and replacement/denial mid-route, then stage verified build on private VM when supported authenticated acceptance is available. Original-client compatibility remains BLOCKED.
 
## Windows map input — VM side-by-side install / real window PASS / authenticated acceptance BLOCKED (2026-11-26)
- Owner approved Phase 1 deployment and functional test. Reused the already Release-built and functionally tested ae86b8c Windows client from Ambaroski; no repeated build or new runtime code. Transferred only three allowlisted files (DLL, deps.json, runtimeconfig.json), 81300-byte archive SHA256 4D1DC32DFC1B325C51BF399A86F572D3F7B41A19FF4F126EC726461426068F73; archive and all 3/3 extracted files verified on VM. Client DLL SHA256 F75A35820FEFC0482D95C7CFF6E180E341776175B6F4B6E65418D125391850DF. Side-by-side C:/CCE-GMTest-faf9d558/WindowsWalkInput-ae86b8c/Client; older clients retained. Existing .NET runtime reused.
- Launched normal client on active private VM endpoint 18080: PID 4352, interactive SessionId 1, nonzero window handle 786556, title Classic Evolution | Private GMTest, Responding=True. Created and verified version-specific desktop shortcut Classic Evolution GMTest - ae86b8c.lnk. Existing server PID 692 and PostgreSQL PID 10884 unchanged including start timestamps; ports 18080/9959/15432 remain loopback; /login HTTP 200. No server restart, database migration/write by deployment, wipe, account creation, public exposure, or original executable launch.
- Authenticated new-client VM walk probe using existing disposable test account was blocked by tool security before execution; no retry/bypass, no credential output. New VM interactive window startup confirmed, NOT authenticated map entry or movement on this VM build. Earlier actual WinForms/isolated-server/PostgreSQL map-input PASS on Ambaroski and prior VM shared-world trade proof remain valid. No fresh SQL readback, screenshot or full solution test claimed. No binaries, credentials or third-party assets in Git.
- Next exact action: supported authenticated interactive acceptance of the installed client on VM (login, select existing disposable character, map click and arrow keys, server-accepted coordinates); preserve database and existing active server. No pathfinding or new phase started.
 
## Independently authored Windows client — adjacent map input PASS (2026-11-26)
- Owner explicitly approved expanding the existing independently authored Windows client toward playable delivery. Original 5517 compatibility remains BLOCKED; no original executable or security bypass. Reuse the shared authoritative server and existing gameplay owners; no new realm or database owner.
- Added adjacent-tile mouse input on the existing terrain preview and collision grid, plus focused arrow keys; existing move commands, busy/session gates and server collision authority reused. No automatic pathfinding, new movement rules or final client selection. Existing local preview art is private test evidence only; rights for distribution remain unverified.
- Ambaroski: exact baseline Program.cs Git blob 7fd60ddb4683b4a59e106627baabb9ffa0b0788b; isolated WindowsWalkInput-v1 snapshot. Initial build invocation incorrectly passed --locked-mode to build; corrected locked restore then Release --no-restore succeeded (0 warnings/errors). Actual WinForms process and separate server against existing isolated PostgreSQL fixture; automated control event dispatch (not OS mouse/keyboard). First run passed grid/key/collision but lacked preview flags and did not meet terrain acceptance. Second run with existing pinned local preview flags passed grid click, terrain click, arrow key, ignored input, server-blocked tile and out-of-world gate on map 1002; native exit 0, harness exit 0, 8.55s, server PID 19044, native PID 25208. Owner HTTP 200. Existing fixture character position may have changed; owner account not used; no wipe or VM activation.
- Tested local source SHA256 Program.cs 25CE35DA483F25FF10AB9AA972AD1787EE71324ADB570E9ACA26C091A44DE6CD; WalkInput.cs B4C97D275A35D1EA19AB607CD0B4D52850AF18A484E3E211E6ECCE08D89D8B42. Local proof WindowsWalkInput-v1/walk-terrain-proof.json. No credentials, third-party code, art or binaries committed. Next exact action: side-by-side deployment of verified client to private VM and interactive input acceptance, preserving active server/database. This is not a finished playable release.

## TD-1 original 5517 — publisher provenance corroborated; launch and private endpoint still BLOCKED (2026-11-26)
- Owner asked to continue original Windows client validation following successful live VM cross-client acceptance. Reused the pinned existing artifact, signer and endpoint evidence; no repeated malware scan, archive download, packet-shape test or GMTest gameplay test.
- Publisher's preserved official announcement dated 2011-07-27 identifies PC patch 5517 (Mac 1029), scheduled for July 28, 2011: https://co.99.com/content/2011-07-27/20110727222459666.shtml . Its historical download page lists PC version 5517, 438 MB: https://co.99.com/ipad/download.shtml . This is authoritative historical version provenance, not an attestation of the exact local binary or a currently available newly signed installer. No verified replacement binary or supported private endpoint method found on those pages.
- Official licensing/cooperation contact is service@conqueronline.com (https://co.99.com/systempage/contact.shtml). The official server FAQ expressly says players may not run their own Conquer servers (https://co.99.com/guide/faq/servers.shtml); explicit publisher permission and supported test-client/bootstrap are not established. No claim about legal enforceability or granted rights. No email sent, sample uploaded, official game endpoint contacted, revoked binary launched, certificate/network protection changed, or client files modified.
- Existing exact-hash 5517 Conquer.exe remains revoked; the original signed Server.dat names an external literal IP and no authorized replacement/configuration is available. D-005/D-063 unchanged. TD-1 runtime is BLOCKED, not a failed login capture or completed compatibility milestone. Existing private GMTest server and both diagnostic clients preserved; no code, dependency or deployment change in this checkpoint.
- Next gate: obtain publisher-authorized test client/endpoint and scope of use, or explicitly approve a change of client delivery strategy to a clean independently implemented Windows client on the existing shared server, with rights-cleared assets. No final client selection made; avoid further circular static checks on the same artifact.

## Active VM cross-client gameplay — REAL WINDOWS / EDGE / POSTGRESQL TRADE PASS (2026-11-26)
- Owner authorized the next live private GMTest checkpoint. Reused the already-deployed SharedWorld-f1c6b969 Windows probe and previously verified browser trade flow, adapted only the harness to VM Edge and the active loopback endpoint. Two fresh dedicated disposable test accounts/characters were provisioned through the existing Accounts owner in gmtest_vm; owner account/character not used for the transaction. No new gameplay implementation, database, server process or schema.
- On Conquer5517test, real WinForms event loop and Edge 157.0.4341.60 against the same active VM server PID 692 and PostgreSQL PID 10884. Windows character killed the GMTest monster, picked up earned token, offered it through existing native controls; browser saw sender at Twin City spawn and accepted through UI. Exact item ID 01a215fc-245e-7e77-840d-1e44a170e3d7, revision 0 -> 1, sender inventory empty after accept and after reconnect, browser recipient same item/revision after reconnect. Harness exit 0, runtime 8.56s. Server and DB PIDs unchanged, ports 18080/9959/15432 all loopback, HTTP 200 after probe. Test accounts and earned item remain in GMTest database; no wipe. Shared monster test state was exercised.
- Evidence local in restricted VM LiveCrossClientTrade-v1 directory: live-trade.cjs 9713 bytes SHA256 66AAC7A3CEA60554FCA0877F44CA4D6B453FE0D4D0493697C3031E74A80DF2B9; native-proof.json 206 bytes SHA256 B01F0BD7FD2BCB9A17C5CD52F499E8496B3B01275493829612C5DA7C5BEE3DE1; browser-trade.png 766757 bytes SHA256 EAC60F83B5F9EE20214224581E86A7585EBC45474F8BF16929A02D976EAC4BF2. Screenshot recorded but not visually inspected in this checkpoint. No credentials, account records, art, binary or dump uploaded.
- LIMIT: live VM diagnostic cross-client trade and durable reconnect confirmed; no additional full movement/remote animation acceptance, owner account readback, production balance, full current HEAD build or original Conquer 5517 login. Original client remains blocked; preserve existing server and reuse legacy reference subject to D-063/rights. Next exact action: resolve supported original 5517 private endpoint/bootstrap and launch trust gate, not repeat proven GMTest trade or recovery.

## GMTest VM shared-world activation — REAL WINDOWS / DATABASE / PROCESS / HTTP CONFIRMED (2026-11-26)
- Owner supplied a screenshot of the prior live VM Windows diagnostic client signed in as existing Archer VMTEST level 1, rendered Twin City map 1002 with position (426,375), status Moved, monster HP 0/3; original-client protocol explicitly absent. Owner then explicitly authorized continuation and activation. Screenshot demonstrates interactive diagnostic entry/movement before server upgrade, not original 5517 compatibility.
- Recovered existing authorized local database configuration from prior successful provisioning metadata. Initial pg_dump with incorrect postgres role failed; corrected to existing gmtest_vm role and original local secret file without revealing the secret. Online custom-format backup on VM before restart succeeded: gmtest_vm-before-sharedworld-20261125-194908.dump, 13742 bytes, SHA256 45403E775DB16D70C568607BBBCE8A787DFF620ECB22BC803C902CCBCA95CEED, pg_restore -l exit 0 (40 catalogue lines); accounts=2, characters=2. Archive retained only in restricted local VM storage; not a new restore drill. No auth/access rules changed.
- Verified backup SHA256, staged candidate server SHA256 8A46A32BFF6587A887D4F3017D711AD292CA96E5946820DD3723F98CB0A38E26 and exact existing loopback listener ownership before authorized replacement. The new backup-guarded deployment call executed successfully through the normal remote tool. Old PID 5992 replaced by PID 692, staged SharedWorld-f1c6b969 Server (BrowserGameplayShell-v1), rollback path prepared but unused; activation command exit 0, runtime 19.74s. PostgreSQL PID 10884 unchanged. Both server ports 18080/9959 and PostgreSQL 15432 still 127.0.0.1. HTTP /login 200, data-trade and data-inventory on; terrain, character, walk routes HTTP 200. Post-activation SQL readback accounts=2, characters=2, migrations=14. Existing database reused; no wipe.
- Enabled exactly the previously tested GMTest entity/combat, kill EXP 7, token drop, one inventory slot, kill Silver 11, free test trade flags and existing pinned local preview assets. These are isolated fixture settings, not approved production economy/combat values; no additional equipment, warehouse, shop or jump flags enabled by this promotion. Existing updated Windows client can reconnect to port 18080; no post-activation authenticated client UI test or dual-client VM acceptance claimed yet. No original 5517 executable launch, public listener, production promotion, new gameplay code, asset/credential/backup upload. Mixed previously verified checkpoint package, not full HEAD build.
- Next exact action: exercise the now-active VM version using existing Windows/Browser GMTest clients and distinct authorized disposable test sessions, verify earned item pickup/transfer and shared visibility without overwriting owner data. Original 5517 login remains separately BLOCKED.

## GMTest cross-client trade archive recovery — REAL POSTGRESQL RESTORE PASS (2026-11-26)
- Owner requested continuation without further approvals. Reused existing isolated restore verifier pattern and the already-created archive from the successful cross-client trade restart checkpoint. Exact source restricted to classic_cross_trade_1acefc01cb28; verified existing 33517-byte archive SHA256 12C571E968F76516131966A280A97F22EBABBCD8F10E089B74663F5066179D24 before restore. No fresh dump, owner database access or original-client execution.
- On Ambaroski, actual pg_restore --exit-on-error --single-transaction into separate disposable recovery database classic_restore_97882c83492b succeeded. Compared deterministic ordered row digests and counts in all 13 public tables, 22 total rows; exact match including 2 accounts, 2 characters, 14 migrations, one EXP grant, one item, one silver credit and one trade offer. Original isolated source unchanged. Exit 0, runtime 7.80s. Local evidence D:/CQ GPT/TwinCityEvidence/CrossClientTradeRestart-v1/RestoreProof/restore-proof.json. The new recovery target is a disposable restore drill, not a second gameplay realm or duplicate database owner.
- No dump, row content, credentials, art, binaries or third-party source committed. Only sanitized proof and authored, restricted one-off recovery procedure retained. No new client gameplay test, VM backup, service activation, production backup scheduler, PITR or live disaster recovery claimed.
- VM activation remains BLOCKED by prior client security gate and unavailable authenticated VM backup access; no retry or bypass of blocked activation. No authorized deployment service discovered in previous checkpoint. Next exact action remains supported VM activation with owner database preserved; do not substitute repeated recovery tests for the playable milestone. Original 5517 compatibility still blocked.

## GMTest three-checkpoint follow-up — isolated durable trade restart PASS; VM activation BLOCKED (2026-11-26)
- Owner approved three successive tasks. VM inspection found no registered Conquer/Classic/GMTest service or scheduled deployment task to use for supported activation. Prior security-blocked activation was not repeated or bypassed. Active server PID 5992 and PostgreSQL PID 10884 still on loopback, updated Windows client PID 8600 responding. Staged server remains unactivated; no new VM cross-client gameplay claim. Standard PostgreSQL client connection to gmtest_vm without configured authentication failed (no password supplied, exit 2); no credential extraction, access-rule change or VM database backup claimed. The VM activation and new-build VM cross-client acceptance are BLOCKED, not complete.
- Independently reused existing isolated cross-client trade fixture classic_cross_trade_1acefc01cb28 on Ambaroski (not VM or owner active database). Direct PostgreSQL readback of exact previously transferred test item 01a215d3-893a-7665-b34b-2a18097d8032 confirmed one row, revision 1, inventory slot 0. Created local custom-format pg_dump (33517 bytes, SHA256 12C571E968F76516131966A280A97F22EBABBCD8F10E089B74663F5066179D24), pg_restore -l exit 0; archive listability only, not a new restore proof. No new database, test item or account created.
- Started/stopped two separate isolated reviewed BrowserGameplayShell-v1 server processes (PIDs 5760 and 27484) against that same database. Each phase used actual Chrome to authenticate both existing fixture accounts independently, select the persisted characters, enter physical Twin City map 1002, and read inventory/trade UI: sender empty, recipient same item ID/revision 1, no pending offer. Direct SQL on each lifetime confirmed one item row and identical owner/revision/location. Harness exit 0, runtime 9.24s, owner HTTP 200; only harness-owned processes terminated. No new WinForms execution in this slice, no PostgreSQL service restart/crash proof, no production or original-client acceptance. Previous WinForms-to-Chrome transfer proof remains valid.
- Evidence under D:/CQ GPT/TwinCityEvidence/CrossClientTradeRestart-v1; local dump not committed (contains private fixture account data). Reviewed authored harness and sanitized proof only; no credentials, binaries, art, new gameplay owners or third-party code. Next exact action: supported VM GMTest activation workflow with existing authenticated database access and owner state preserved, then demonstrate both clients on new VM server. Do not treat isolated recovery proof as VM deployment or original 5517 compatibility.

## GMTest shared-world VM package — STAGED / 33 OF 33 HASHES VERIFIED / UPDATED WINDOWS CLIENT RUNNING (2026-11-26)
- Owner approved combining the previously tested BrowserGameplayShell-v1 server and CrossClientTrade-v1 Windows diagnostic build, preserving the existing VM data. Ambaroski package VM-SharedWorld-f1c6b969.zip (1124147 bytes, SHA256 D921508EE59E6CFA2F2B0A9A93A8C3758E072F3727A6A3FC14FA3C6C67781915); 33 allowlisted build/config files. Mixed checkpoint package, not a full main HEAD build. Server source c41642861c1b21ac040e592d71883c9e4cce87c1, Windows source cc3dcb500d750e99840d85e0bed68418a27ac579. No original EXE, third-party game assets, database contents, credentials or runtime redistribution in package; Npgsql existing locked dependency for private GMTest. No binaries uploaded to GitHub.
- Reused matching already staged VM server; transferred only compiled Windows diagnostic archive (171746 bytes, SHA256 3C327E53DF7AD1050A2FE9753BE0356F37AF1A6A33544B688D578EC801042B6F), exact hash on VM, extracted side-by-side C:/CCE-GMTest-faf9d558/SharedWorld-f1c6b969. Verified size and SHA256 of all 33/33 payload files and count; no extra files in Server/WindowsClient. Initial --check-config command used unsupported switches (exit 2); corrected documented positional config syntax exit 0. Existing config oldJumpStyle metadata still says 5065-style-pending-validation; current D-001 targets 5165, no change to gameplay asserted.
- Updated Windows diagnostic client started on existing VM private server port 18080, PID 8600, interactive SessionId 1, nonzero window handle 263246, title Classic Evolution | Private GMTest, Responding=True. Existing server PID 5992 and PostgreSQL PID 10884 remain listening only on loopback; /login HTTP 200. New client window is running, not a new authenticated gameplay proof. Older server stays active; newer server is staged only. No restart, DB modification, public endpoint, security bypass or original 5517 launch.
- Next exact action: activate staged server through an authorized supported GMTest deployment workflow preserving the same database, then confirm new Browser UI and updated Windows client together on VM. Previous activation command was blocked; no repeat or bypass attempted. Original native compatibility remains blocked, final clean-machine Download-and-Run requirement not met.

## GMTest cross-client persistent trade — REAL WINDOWS / CHROME / POSTGRESQL TESTED (2026-11-26)
- Owner approved next shared-world acceptance slice. Existing Trade and Items owners and existing client controls reused unchanged. Added an opt-in cross-client trade scenario to the existing native probe and a reproducible local browser/Windows harness, not a new gameplay or storage system. Uses the existing fixture flags for monster reward, one inventory slot and free test-token transfer; not a production balance or general-purpose trade economy.
- On Ambaroski, isolated CrossClientTrade-v1 snapshot from exact prior Windows source blob eae5f21cdc660bc4ee3d05157525235f354ba489. Locked restore and Windows Release build PASS (0 warnings/errors). Executed actual WinForms event loop and Chrome 158.0.8127.37 on one separate loopback GMTest server (previously tested BrowserGameplayShell-v1) and isolated PostgreSQL database, physical Twin City map 1002. Windows character approached/killed test monster, picked up earned drop, reentered at spawn, offered item through real native UI, retained ownership before acceptance. Browser used Refresh and Accept controls, same item ID 01a215d3-893a-7665-b34b-2a18097d8032, revision 0 -> 1, one inventory item only and no pending offer. Sender inventory/offers empty after acceptance and authenticated reconnect; recipient retained same ID and revision after authenticated reconnect. Harness exit 0, runtime 14.60s, owner HTTP 200; test server/client processes cleaned up. Existing owner instance and VM not redeployed.
- Local proof D:/CQ GPT/TwinCityEvidence/CrossClientTrade-v1: cross-client-trade.cjs SHA256 C3680B41436EEF292A7C1B418324322260CB8BACC684A2BBD5809077CA9C085F; native-proof.json SHA256 AD76ADE13A9A54C320B639055D84DC52640F79C6BAD5DFEFDA81F716B54BE738; browser-trade.png 765997 bytes SHA256 0BD45177499D33E88D01CDB92CA91F443CA33C9538946FBAE6B8E19EBDCD7B2B. Native Program.cs tested Git blob 7fd60ddb4683b4a59e106627baabb9ffa0b0788b. No art, binaries, credentials or account records committed. No new full solution CI or independent SQL readback claimed; authenticated persistent inventory readback after reconnect (same running server), not server restart/crash recovery. Original 5517 login remains BLOCKED.
- Next exact action: package the already tested shared GMTest server and Windows diagnostic client together for the existing VM, side by side, with no production deployment or security bypass, so the owner can see the shared-world result. Do not change D-005/D-039 or label this original Windows compatibility.

## GMTest cross-client multiplayer — REAL WINDOWS / CHROME / POSTGRESQL TESTED / MERGED (2026-11-26)
- Owner approved the cross-client milestone. Existing WindowsLogin now polls the existing server worldView every 500ms only while in world and idle, renders nearby names/coordinates and terrain peer markers, and clears peers when leaving. No new server/world/database owner or gameplay formula. PR #80 merged e11ef4a90ce497822bd180b896cdf6beef535767; tested source 73e1e7adf53c1cce07e1941dbbef79ed64edffa3; exact Windows Program.cs Git blob eae5f21cdc660bc4ee3d05157525235f354ba489 verified on Ambaroski. Locked restore and Release DLL generated; actual DLL executed. Prior remote calls timed out; host recovered and harness file was confirmed absent before writing/running it.
- Actual WinForms and Chrome 158.0.8127.37 with distinct disposable accounts, separate loopback GMTest server process using previously tested BrowserGameplayShell-v1 build and one isolated PostgreSQL database, verified physical 5517 Twin City map 1002. Harness exit 0, runtime 10.56s. Both entered; browser saw native at spawn (430,380); browser east to (431,380) appeared automatically in Windows peer state and blue terrain pixels; Windows south to (430,381) appeared in Chrome; Windows leave removed peer in browser, disconnect/relogin retained same character ID, re-entry appeared in browser; browser leave cleared peer state in Windows. Test processes cleaned up; owner HTTP 200, existing owner server PID 23812 and PostgreSQL PID 22444 still loopback. No owner VM restart or deployment.
- Local evidence in D:/CQ GPT/TwinCityEvidence/CrossClient-v1: native-peer.png 921180 bytes SHA256 83B67DEBCCDC856AECB7BD7964CA81886DA7F33E4682BC7317CF1D0ACAB83BF9; browser-peer.png 920715 bytes SHA256 6A1C55A7C348D55E44B408D3D4933532594245749DE323BEB1D76235FFD2E5C1; native-proof.json SHA256 87F15C0A0D19FD6CDFA3897DD49938B5472CA61094A435CF5D76F5AB67123EC0; harness SHA256 38BFC11128C78722A12FE573805F48606229E0BB1BF18A5971A82B1C82A75173. No third-party art, binaries, actual credentials or account records committed. Harness references existing private local provisioning rather than containing secrets. No new full-solution CI claim or screenshot visual inspection beyond native pixel assertion. Peer presentation uses marker, not full remote C3 animation; position is runtime-only, identity persists; no claim of durable map coordinates, inventory cross-client transfer, original 5517 compatibility or playable release.
- Next exact action: cross-client persistent item transfer using the existing Trade/Items owner (one Windows diagnostic character and one browser character, offer/accept, same item ID and revision, exclusive ownership after both reconnect). Keep GMTest isolated, preserve both clients, do not treat diagnostic compatibility as original Windows client acceptance.


## GMTest owner-visible Windows diagnostic client startup — REAL VM PROCESS / WINDOW CONFIRMED (2026-11-26)
- Owner requested visible functional progress rather than further isolated protocol test milestones. Existing private GMTest server PID 5992 and PostgreSQL PID 10884 remain running on Conquer5517test, loopback ports 18080/9959/15432; HTTP /login 200. Started the already staged reviewed WindowsLogin diagnostic DLL using existing portable .NET WindowsDesktop runtime and --port 18080. PID 3512, SessionId 1 (same as explorer), nonzero window handle, title Classic Evolution | Private GMTest, Responding=True confirmed. No restart, new realm/database, new source deployment, credentials read or original executable launched. Native diagnostic startup is not original 5517 compatibility or a new interactive login/world test; actual window pixels and owner interaction not checked.
- Next functional acceptance target: existing Windows diagnostic and browser surfaces, two distinct disposable GMTest characters in the same Twin City world, demonstrate mutual visibility, movement and persistent shared state, using existing owners. No new browser-only scope, repeated antivirus scans or header-only checkpoints as substitutes for playable progress. Original-compatible Windows 5517 remains required and blocked by revoked signer, authorized private endpoint and missing wire vectors; no change to D-005/D-039/final client selection.

## TD-1 5517 account 1060 static shape validator — IMPLEMENTED / CI TESTED (2026-11-26)
- PR #79 merged a67ca7260c3038349789744e745e42b678a67832; source 5b4ad28e552340984ff068c3a1e0dc2b7d63cf59. Exact 276-byte/type 1060 already-decrypted body/header validator only. No credential interpretation/retention/logging, auth/handoff/crypto integration or guessed 1086 schema. Fifteen synthetic unit cases added to existing VerifiedMessageTests; CI run 45743911277 / job 139655246443 SUCCESS for exact source, including solution build, PostgreSQL/browser regressions and confirmed packet shape/observation test step. Three-file diff reviewed; no third-party code or assets, no secrets or dependencies.
- No new original-client execution or runtime compatibility proven. This checkpoint is not a playable login milestone. Preserve source and tests; prioritize owner-visible acceptance above.

## TD-1 5517 account-path discrimination — 1086 UI notification, 1060 builder call sites (2026-11-26)
- Owner approved continuation of the bounded 1086 investigation. Read-only Node inspection on Ambaroski used the unchanged pinned physical 5517 Conquer.exe (SHA-256 B6BA5AB8573EC073EA271F57B16FA14DE1C67BFB44EFD5AA7CFBFC0D3B488A62). No client/DLL execution or credential handling.
- The specific 1086 immediate at VA 0x6fffcc is passed through shared call site 0x6fff2b to helper 0x64d015. That helper conditionally invokes IAT 0x844a8c, resolved from the PE import directory to USER32.dll PostMessageA, using Windows message ID 0x0644 and forwarded arguments. This reference is a UI notification path, not evidence of a 1086 outbound account-packet constructor. A raw scan found 18 occurrences of little-endian bytes 3e04 in the executable section, many overlapping relative displacements or unrelated operands; no separate 1086 constructor established. This bounded scan is not exhaustive control-flow analysis and does not prove 1086 is absent.
- Two direct CALL sites, 0x66d6b6 and 0x66dac5, target the already confirmed type 1060/276-byte builder 0x7491e2. On nonzero builder result, both paths call common helper 0x6df355 (sites 0x66d6c5 and 0x66dad4). This is stronger static linkage for 1060 than for 1086, not confirmation that either branch executes during real login or that helper sends on the wire.
- Next exact action: implement and test only a strict, already-decrypted 1060 body shape validator in the existing Protocol5517 module (276 bytes, correct header, no field interpretation or retained credential payload), subject to owner approval. Real client execution, encrypted framing, Authentication, 1055 handoff, DH and World Entry remain blocked/untested. No changes to client, server, network or gameplay; no build or runtime test in this static slice.

## TD-1 5517 account packet static follow-up — 1060 shape confirmed / 1086 unresolved (2026-11-26)
- Owner approved bounded read-only packet investigation. On Ambaroski, fresh Node data inspectors hash-pinned existing Conquer.exe to B6BA5AB8573EC073EA271F57B16FA14DE1C67BFB44EFD5AA7CFBFC0D3B488A62, parsed PE32 sections/imports and inspected selected x86 instruction sequences. No executable/DLL loaded or run; no credentials, network capture or legacy code copied. Local inspection scripts retained under ClientCandidates/Archived5517.
- New physical static evidence: builder VA 0x7491e2 writes 16-bit declared length 0x0114 (276) at body offset 0 (VA 0x74927c) and type 0x0424 (1060) at offset 2 (VA 0x749289). Data destinations body +4, +132, +260; first and last copy calls resolve to MSVCRT.dll strncpy via IAT 0x8447f4 with bounds 128 and 16, respectively. Middle helper receives destination +132 and bound 128, but its semantics are not established. These are static body positions, not a credential schema, wire encryption or runtime proof.
- 1086 (0x043e) is present as an immediate push at VA 0x6fffcc (branch starts 0x6fffcb, shared target 0x6fff2b). Does not establish the 1086 builder, length or fields. Do not confuse the newly confirmed 1060 layout with 1086. Existing seed 1059 and game-connect 1052 evidence unchanged. Original Windows login remains BLOCKED by signer/private endpoint and missing runtime vectors.
- Next exact action: trace the 1086 branch's actual message construction/dispatch linkage and determine whether it leads to a distinct account message builder; do not implement credential decoding, auth handoff or unconfirmed wire packet layout. No source change, build or deployment in this static slice; preserve PR #78 verified CI and shared server.
 
## TD-1 5517 observation deadline — IMPLEMENTED / CI TESTED (2026-11-26)
- Owner chose to skip external Microsoft sample submission and continue the existing 5517 diagnostic adapter. D-005, D-014, D-039 and D-063 boundaries retained. No unknown credential schema, authentication integration, handoff, DH/crypto, client binary or endpoint changes.
- PR #78 merged 4dfbfa6f3e6acdd6c16ea62f9346492b8e17c0a5; source 376cfa744b4496d29473cb69445a5a0e3778c776. Existing LoginObservationSessionHandler now bounds receive observation to 15 seconds by default (positive up to one minute), independent of per-I/O timeout and byte limit. Sanitized observation_deadline distinguishes elapsed observation from caller cancellation. Five new regression cases cover partial reply followed by stall, caller cancellation and three invalid durations. A receive deadline is not a login implementation.
- CI run 45742484239 / job 139650611663 completed SUCCESS for the exact source SHA: locked restore, solution build, PostgreSQL/browser world-entry regressions, process probe build, bind/artifact/signer tests and confirmed packet shape plus bounded observation tests all successful. Unit/mock and real loopback fixture coverage; not original-client runtime. Review of four changed text files found no new secrets, legacy code or third-party binaries. No new deployment or physical Windows client launch.
- Next exact action: bounded read-only static analysis of the pinned 5517 client to establish additional packet layout evidence (1086 constructor/header/length/offsets), without decoding credentials, executing client or inventing an encoder. Original native login remains BLOCKED by revoked signer/private endpoint and missing observed vectors. Do not repeat archive or antivirus checks or advance to unrelated gameplay/browser work.

## TD-1 primary 5517 — independent archived installer matches local client (2026-11-26)
- Owner authorized return to primary 5517. D-005 unchanged, Classic 5165 gameplay D-001 and two playable clients sharing one server/DB D-039 preserved. Real VM Defender custom scan of C:\Conquer5517Test completed exit 0 (32.82 s); zero matching detection records, signature definitions 1.463.471.0, real-time protection enabled. Actual VM Conquer.exe still reports revoked Thawte signer (thumbprint 64E96BBBC436700CDF3C3C699E1C2E9D86911B7E, no timestamp certificate). A clean scan does not establish binary safety or undo revocation.
- Independent historical preservation reference linked by https://tqarchive.org/: https://archive.org/details/conquer-online-v5517. Retrieved archive metadata via https://archive.org/metadata/conquer-online-v5517 and downloaded Conquer_v5517.exe as data on Ambaroski to D:\CQ GPT\ClientCandidates\Archived5517. Length 459723621 and SHA-1 CBF5A89B8A704AAC2D7608E43051AFFC7AF499E1 match archive metadata; local SHA-256 A3C4DD3AC5555A7D56848637E8BB0AE169268DDD25CDEBD7DD0BE3B712F1D97C. Installer NotSigned, targeted scan had zero matching records. Archive metadata is not a current publisher attestation.
- Reused data-only inspection, identified Inno Setup 5.3.7 Unicode. Official innoextract 1.9 portable package from https://constexpr.org/innoextract/files/innoextract-1.9/innoextract-1.9-windows.zip matched independently published SHA-256 6989342C9B026A00A72A38F23B62A8E6A22CC5DE69805CF47D68AC2FEC993065; notices retained locally. Extracted only three reference files without executing installer or client; exit 0. Exact SHA-256 matches local existing 5517 for all three: Conquer.exe B6BA5AB8573EC073EA271F57B16FA14DE1C67BFB44EFD5AA7CFBFC0D3B488A62; Server.dat 0B4D366786AA4498C7E470F10FD8BCA716BC1D6CBDA1EB3894666183F8327A90; version.dat 5078BCA8D0B0F7F9D30F3C1883E2B42F6D616761D312331A6CA7DD5776D590A8. version.dat=5517; reference Conquer.exe also revoked. This materially corroborates artifact identity against a separate archival distribution, not official trust, license, or compatibility.
- No game execution, patching, security bypass, external game-server contact, client data uploads, source change or deployment. Native startup/login remains NOT TESTED; trust and authorized private endpoint gates BLOCKED. No need for further identical archive comparisons. Next exact task: obtain authoritative publisher/security review of exact Conquer.exe (Microsoft accepts its 5.88 MB size for file analysis; no submission made, external sample upload requires owner approval and portal access). A malware-analysis verdict alone would not restore signature trust or solve endpoint configuration. Existing server and both client work preserved.

## Bounded 5165 startup gate — BLOCKED; return to primary 5517 (2026-11-26)
- Owner explicitly requested a bounded 5165 startup check before returning to 5517. D-005 remains unchanged: 5517 primary, modified 5987 reserve, client/wire final selection open; Classic 5165 gameplay and Jump remain D-001.
- Ambaroski read-only metadata: Conquer.exe product Conquer Online, version 2009,105,0,124, TQ Digital Entertainment; play.exe product Conquer Online Launcher, version 2007,1026,0,1; AutoPatch.exe product AutoPatch Tqdigital APP version 3,9,4,16; TQAT.exe claims TQ Anti Trojan version 1.02. Metadata claims do not establish trust. Existing revoked Conquer.exe signature evidence reused. ASCII/UTF-16 literal-name inspection found play.exe references AutoPatch.exe, AutoPatch.exe references Conquer.exe; not executed and not proof of runtime control flow. Both Defender PUA detections still active and TQAT.exe remains present; DidThreatExecute=False; protection enabled. Startup gate BLOCKED, actual execution/login NOT TESTED. No security changes, binary changes, deployment or new gameplay implementation.
- Next exact action: resume primary 5517 TD-1 from existing audited executable/endpoint/trust evidence; no repeated 5165 scans or browser-only detours. Do not launch untrusted executable or bypass security controls. Owner's bounded 5165 check does not change final candidate selection.

## TD-1 extracted 5165 client — specific GameHack detection / revoked client signer (2026-11-26)
- Owner independently extracted existing 5165.7z with WinRAR. Read-only inspection on Ambaroski confirmed D:\CQ GPT\CQFirstTest\5165, version.dat=5165, six EXEs and 19 DLLs. Authenticode: AutoPatch.exe and play.exe Valid; Conquer.exe UnknownError, "A certificate was explicitly revoked by its issuer"; TimeDelay.exe, Help/credit.exe and zftqat/TQAT.exe NotSigned. Conquer.exe length 2841656, SHA-256 DDDCACA9ADBDE15BA78AB9AC24BA411254F60A9659CC3A22B2D4BF42021DF8F8; differs from previously recovered 5156 executable SHA-256, cause unknown. Server.dat SHA-256 ADA5F56DD8909A09B13A152DF29295BA044E82135D75FA8A035C139F85935516. No endpoint or full dependency qualification claimed.
- Official Defender custom scan of extracted folder completed exit 0 in 6.89 s. New specific detection PUA:Win32/GameHack (ThreatID 242625, resource zftqat/TQAT.exe, 03:10:17 local). Existing archive-level PUA:Win32/Vigua.A (232714) remains active; no evidence establishes the same trigger. Both DidThreatExecute=False; antivirus and real-time protection enabled. No executable launched or modified by assistant, no exclusions, restoration or bypass, no archive/asset uploads. User advised standard Defender quarantine for detected items, not manual binary patching.
- Next exact gate: remediate detected items via Defender and resolve Conquer.exe provenance/revoked certificate via trusted publisher evidence before any native execution. Do not assume removal of one PUA resolves remaining trust, dependency or endpoint gates. Original-client launch/login still NOT TESTED; existing shared server and browser preserved. No source or gameplay changes.

## TD-1 original 5165 candidate — refreshed Defender scan / trust still BLOCKED (2026-11-26)
- Owner authorized continuation. Both archive locations (Downloads and CQFirstTest) now appear in Defender's PUA:Win32/Vigua.A detection resources. Official Defender signature update and targeted custom scan of the existing CQFirstTest archive completed exit 0 on Ambaroski (41.10 s); Defender version 1.463.471.0, signatures updated, real-time protection remained enabled. Post-scan threat state IsActive=True, DidThreatExecute=False, archive still present. Scan completion is not a clean-file verdict; no triggering archive member or false positive established.
- Microsoft Security Intelligence exact threat description https://www.microsoft.com/en-us/wdsi/threats/malware-encyclopedia-description?Name=PUA%3AWin32%2FVigua.A&ThreatID=232714 does not publish technical behavior; its home-user file submission portal https://www.microsoft.com/en-us/wdsi/filesubmission?persona=HomeUser accepts at most 50 MB per file, below this 318091319-byte archive. No sample uploaded, extracted, executed, restored or excluded. No client/server/config/gameplay change.
- Next exact gate: obtain a clean original-compatible client from a verifiable source, or authoritative review of the flagged file; use standard Defender quarantine for the flagged local copies. Preserve existing shared-server implementation. Original Windows client launch/login remains NOT TESTED; no additional browser-only scope.

## TD-1 Windows 5165 candidate acquired — STATIC IDENTITY TESTED / SAFETY GATE BLOCKED (2026-11-26)
- Owner downloaded 5165.7z to Ambaroski; observed at D:\CQ GPT\CQFirstTest\5165.7z, exactly 318091319 bytes (matches prior Drive metadata size). SHA-256 33ED8CADC18C78483D1EED0FAD38B69DD6CDD721FF1B6E510310AAD5EE76A212. Windows tar read-only listing exit 0, 13723 entries; version.dat stdout reads 5165, exit 0; root Conquer.exe, Server.dat and play.exe present. Six executable names listed: AutoPatch.exe, Conquer.exe, Help/credit.exe, play.exe, TimeDelay.exe, zftqat/TQAT.exe. This is not a full archive CRC test, publisher provenance, binary attestation, or native-client compatibility evidence.
- Owner screenshot and read-only Get-MpThreat/Get-MpThreatDetection on Ambaroski confirm PUA:Win32/Vigua.A (ID 232714; low severity, active, DidThreatExecute=False; detection resource Downloads/5165.7z at 03:02:33 local). Defender antivirus and real-time protection enabled. Detection is archive-level; triggering member not identified, false positive not established. No executable extracted or run, no exclusion, security-setting change, restoration, network change or client patching. User advised not to allow/run flagged archive and use standard Defender remediation. No binary, secrets or third-party art added to Git.
- Acquisition blocker resolved; trust and safe endpoint gate remain BLOCKED. Next exact task: obtain a provenance-verified clean original-compatible Windows candidate or an authoritative security review resolving the archive-level detection before any launch. Keep existing browser/server work intact; no new source code, runtime tests, or deployment in this slice.

## Original Windows client TD-1 continuation — candidate acquisition BLOCKED (2026-11-26)
- Owner approved continuation of original-client compatibility after reaffirming both playable client deliverables. Current remote baseline 3dd9ec971c9b280ec0d6d4a9f6120e87dab1bf20. Existing 5517 artifact/endpoint/signature evidence reused without rerunning the blocked launch. Both authorized Windows devices reachable. Focused inspection of project directories, desktop/download locations and relevant drive-root folders found no newly available 5165 or 5987 package; this is not an exhaustive disk search.
- Exact previously inventoried 5165.7z Drive object 1_nb11V5o_ZmoULQbLUc9GFBiMwkoRvKH metadata revalidated under the authorized account: 318091319 bytes, application/x-7z-compressed. Other connected account returned 404. Existing 268435456-byte connector transfer limit remains the known obstacle; no redundant raw download attempt or sharing change. Created local ClientCandidates staging folder on Ambaroski and requested opening the verified Drive file page in its browser. Browser login/download not observed; archive bytes not acquired.
- Next exact action: complete normal authenticated Drive download to D:\CQ GPT\ClientCandidates\5165.7z, then read-only archive integrity/version/signer/endpoint check using existing evidence tools. No original client execution, server restart, gameplay changes, new implementation or candidate selection; no compatibility claim. Existing Browser GMTest remains preserved.

## Owner reaffirmation: one server, two playable clients — CONFIRMED SCOPE (2026-11-26)
- Owner explicitly corrected prior assistant framing: Browser is a required playable Conquer Online product client, not merely a development/test surface. Windows original-client compatibility is required. Existing D-039 shared Game Server/World/gameplay/realm DB rule preserved and made explicit in AGENTS, PROJECT_SPEC, DECISIONS and ROADMAP; both playable clients are release requirements. No gameplay values, candidate selection or source code changed.
- Verified prior remote HEAD f9d21866c7c4793e569c8f4574ad55313e264b71. Original 5517 artifacts are present and hash-attested, but documented native preflight is BLOCKED exit 3 (revoked signing certificate, external endpoint, no launch/login); 5156 plus 5165 patch evidence is incomplete and executable trust-blocked. Modified 5987 is a reserve, not confirmed. Original-client files/provenance and actual server compatibility are distinct. Existing WinForms tests are diagnostic, not original Conquer.exe proof. No contrary original-client login evidence found in the reviewed records.
- Next proposed exact task: resume existing TD-1 client compatibility gate using already inventoried candidates and authorized read-only preflight evidence; identify a safely launchable, legitimately configurable Windows candidate before real login/World Entry. Do not start further browser-only presentation work until owner approval. Staged VM Gameplay Shell remains unactivated; previous preview preserved. No deployment or tests rerun in this documentation correction.

## Browser Gameplay Shell v1 VM staging — VERIFIED / ACTIVATION BLOCKED (2026-11-26)
- Owner transferred the tested candidate archive; VM SHA-256 15A1032526442690FEBAE0EF7F07E9327154F2DD286CD4A7F89266E56807DD7B matched. Extracted side by side into Server-BrowserGameplayShell-v1; archive already contains config (redundant copy reported existing directory). Existing server.json and realms/gmtest.json hash-identical to candidate; candidate --check-config PASS. Reported profile classic-5165, oldJumpStyle legacy 5065-style-pending-validation metadata (conflicts with current D-001 5165-style target; no jump implementation or rule change claimed).
- Activation command blocked by tool security checks before execution. Subsequent direct VM check confirmed old server PID 5992, PostgreSQL PID 10884, loopback listeners and /login HTTP 200; new shell markup absent. No bypass attempted, no database or running process altered. Candidate is staged, not deployed. No new source, assets or credentials committed.
- Next exact action: activate staged candidate through supported authorized GMTest deployment workflow, then confirm Edge UI on VM; avoid further presentation-only scope expansion without owner approval.

## Browser Gameplay Shell v1 — REAL WINDOWS / CHROME / POSTGRESQL TESTED / MERGED (2026-11-26)
- Owner approved bounded browser presentation slice after interactive VM Edge evidence. Existing BrowserLoginHost owns login/character/world screen transitions; login form hidden after authentication, expanded world viewport, diagnostics opt-in with collision fallback when terrain unavailable, sign-out returns to login. Existing server-authoritative move/NPC/attack commands reused; terrain click maps to one adjacent cardinal step using existing isometric projection. No pathfinding, camera, production HUD, MP values, new renderer owner, server rules, dependencies, assets or original-client selection.
- PR #77 merged f73584a29999e9f21a0b8b5dc08eb343eeb322ad; tested source c41642861c1b21ac040e592d71883c9e4cce87c1. Existing Chrome probe asserts login/character/world separation, diagnostics opt-in, no-art fallback, leave and sign-out. CI 45737013478/job 139632579529 PASS 74/74 (52+11+3+8), build 0 warnings/errors. Three-file diff reviewed; only browser adapter and existing tests modified, no secrets or third-party code/assets.
- Ambaroski isolated BrowserGameplayShell-v1 snapshot: 81/84 baseline runtime source/config blobs matched, replaced remaining three with exact tested GitHub blobs; Windows locked restore/Release build exit 0, 0 warnings/errors, inline JS syntax exit 0. Actual Chrome 158.0.8127.37 via mouse clicks, separate Windows server and isolated PostgreSQL 18.6 on loopback, verified physical 5517 Twin City terrain/body/walk previews: default diagnostics hidden, toggle on/off, movement (430,380)->(431,380)->(430,380)->(430,381), guide dialogue opens, monster HP 3->2->1->0, leave and sign-out PASS, exit 0; test process/database stopped, owner HTTP 200. Local probe SHA-256 AD28BA7673692624E2E3202B78F132797B8EF918D1DBC3FECCE92E847F689A8C; local screenshot 1099003 bytes SHA-256 E7855CCE1CF2551F6175BE2E677ACBAC18C74CB2179493A17B4F034CBEA74F5D. No screenshot or credentials uploaded.
- VM candidate archive VM-BrowserGameplayShell-v1.zip 952114 bytes SHA-256 15A1032526442690FEBAE0EF7F07E9327154F2DD286CD4A7F89266E56807DD7B prepared on Ambaroski. VM still runs prior build; no deployment yet. Next exact action: transfer candidate to VM, verify archive hash, stage side by side and restart only VM GMTest server with existing database and preview assets, then verify Edge screen transitions and direct terrain interactions. Shared Accuracy client-controls checkpoint remains pending. No Main/public deployment.

## GMTest Hyper-V Edge interactive terrain, movement and combat — OWNER SCREENSHOT CONFIRMED (2026-11-26)
- Owner supplied three screenshots of the same VM account/Archer VMTEST level 1 after the visual-preview restart: rendered Twin City terrain and fixed C3 test body, "Moved." and coordinates (432,378) versus earlier (430,380), and "Test Monster defeated." with HP 0/3 and disabled attack control. Confirms interactive Edge reconnect/world entry, visible terrain/body, accepted movement and bounded test monster defeat. Not independently instrumented or a production combat formula; still fixed-crop diagnostic UI. Walk preview caption visible but motion timing cannot be established from still images.
- Direct VM check after owner screenshots: /login HTTP 200, server PID 5992 and PostgreSQL PID 10884 unchanged; all three listeners remain loopback 127.0.0.1. No restart, source change, credentials or artwork uploaded. No collision-denial, NPC dialogue, jump, respawn or full client parity proof in this test.
- Next proposed bounded task: reuse existing browser adapter and authoritative World contract to separate login/character selection from a dedicated gameplay viewport, hide diagnostic controls by default, and exercise existing click movement and monster interaction in actual VM browser. No new renderer owner, production balance or original-client selection; requires owner approval. Existing Star of Accuracy client-controls checkpoint remains pending on shared development track.

## GMTest Hyper-V visual preview activation — REAL PROCESS / HTTP TESTED (2026-11-26)
- Owner authorized restoring existing optional previews and transferred local-only archive (1956616 bytes, SHA-256 8DA12FB8213D31EFA0EA733F4932285C74AD9104E70F670B9DDEB56A6B058CE9). VM archive and all three PNG hashes matched the existing Program.cs pins: terrain 1925939 bytes, character 5852 bytes, walk atlas 73384 bytes. No assets uploaded to repository; publisher rights remain UNKNOWN.
- Restarted only verified VM GMTest server process (12048 -> 5992) with existing terrain/character/walk opt-ins, same database and test entity/combat settings. PostgreSQL PID 10884 unchanged. /login and all three image routes HTTP 200 with expected lengths; all three listeners remain 127.0.0.1. Previous image 404s were server-side absence, not an Edge-versus-Chrome issue. Restart completed exit 0.
- LIMIT: actual Edge canvas rendering, interactive movement and reconnect after restart not yet observed. Existing diagnostic crop and fixed body, not final gameplay UI; no source or gameplay changes, no production deployment. Next exact action: owner reconnects with existing VM account, enters Twin City and verifies rendered terrain/body and accepted adjacent movement.

## GMTest Hyper-V owner interactive browser entry — USER SCREENSHOT CONFIRMED (2026-11-26)
- Owner supplied three screenshots of the VM browser at loopback /login showing selected Archer VMTEST level 1 / EXP 0, Twin City (430,380), populated collision view, Test Guide (432,380), Test Monster (430,382) HP 3/3, and movement/dialogue/attack controls. Owner interactive login, character selection and World Entry confirmed by screenshot; creation inferred from newly provisioned account and displayed character, not independently instrumented. No passwords or screenshots uploaded.
- Direct VM HTTP check: /login 200 (62084 bytes); /gmtest/terrain.png, /gmtest/character.png and /gmtest/walk.png all 404. This VM startup did not enable optional pinned art previews, unlike the earlier Ambaroski preview. Existing Program.cs supports opt-in terrain/character/walk flags; no new renderer or gameplay owner needed to restore the previously tested preview. No server restart or source change in this checkpoint.
- LIMIT: screenshots demonstrate diagnostic UI only, not actual movement, collision denial, NPC interaction, combat, jump or original client parity. Next proposed action: restore existing hash-pinned local-only terrain and character/walk preview on VM, preserving the private database and existing client; verify actual rendering and accepted movement. No third-party artwork committed, no public release or new gameplay values.

## GMTest Hyper-V owner interactive account provisioning — REAL DATABASE TESTED (2026-11-26)
- Reused existing local OwnerPreviewSeed utility, previously used on Ambaroski; reviewed source uses PostgresAccountStore and Pbkdf2PasswordHasher, random disposable login/password, FileMode.CreateNew. Owner transferred archive 705340 bytes, SHA-256 65AE1FA1BAEA05437AA4AA2D407CD2470DA9508A3C08416C4125FEF42A4D1A27 verified on VM before extraction. Existing local helper, not a new account module or full reproducibility audit.
- Executed on Conquer5517test with isolated gmtest_vm PostgreSQL, exit 0; utility confirmed account provisioned and local credential note created in restricted private folder. Browser /login HTTP 200 before provisioning. Notepad and browser launch requested; actual desktop visibility and manual sign-in not independently observed. Credential note includes legacy session expiry wording; automatic expiry is not configured for this VM session. No credentials, binaries or assets uploaded to GitHub.
- Next exact action: owner signs in using local note, creates/selects character and enters Twin City; then verify actual client interactions. Original client remains blocked; GMTest preview only, no new gameplay rules.

## GMTest Hyper-V VM authenticated World Entry — REAL WINDOWS / DATABASE / NETWORK TESTED (2026-11-26)
- Existing GMTestPhysicalProcessProbe Release binary from the previously tested FeatureWindowsAssetProbe snapshot transferred with owner assistance; local Program.cs Git blob d56842f94cef6d9b10af7f47124e90b77f7a1a81 matched remote source. Probe archive 714632 bytes, SHA-256 CBF0ACBE6986E12077EEDB812FECC163EDC7D7E521A06A355CFEFA1085B5F886 matched on VM before extraction. Not a full binary/source reproducibility audit.
- Probe executed on Conquer5517test against the existing isolated PostgreSQL gmtest_vm database and staged server, spawning a separate loopback server process; existing Accounts owner generated disposable account. Actual HTTP login, WebSocket handoff, character create/select, WorldEntered map 1002 Twin City (430,380), repeated entry and leave all PASS; exit 0, observed runtime 3.51 seconds. Persistent VM preview /login still HTTP 200; listeners 15432,18080,9959 loopback only after probe cleanup. No Main data, credentials, legacy binaries or assets committed.
- LIMIT: this is authenticated process/network evidence, not actual browser gameplay or native client UI evidence on VM. The older probe does not exercise movement, and its historical movement label does not describe current server capabilities. Disposable probe credentials are not exposed; owner interactive login still pending. Next exact action: provide an owner-controlled disposable test account using the existing Accounts provisioning owner, then exercise actual client UI on VM. No new gameplay or protocol decisions.

## GMTest isolated Hyper-V VM startup — REAL WINDOWS / DATABASE / PROCESS TESTED (2026-11-26)
- Owner authorized VM testing. Existing local RetainedAccuracy-v27 server Release and RetainedStigmaClients-v26 Windows diagnostic client, portable .NET 10.0.15 and PostgreSQL 18.6 staged on authorized host; archive 138999554 bytes SHA-256 96CF6A67DD77A0F90F5DA57F876A734E9FBB2657B11128D0BD567EF106D03247, owner transferred to VM and exact hash verified before extraction. Mixed checkpoint diagnostic package, not a full source snapshot audit or final release.
- Windows 11 Hyper-V VM initially lacked native runtime dependency (Postgres exit 0xC0000135). Official Microsoft x64 VC Redistributable downloaded, Authenticode Valid / Microsoft Corporation, install exit 0; postgres and initdb version 18.6 exit 0. Isolated VM cluster initialized with SCRAM and a locally generated credential in restricted private storage; separate gmtest_vm database SQL query returned gmtest_vm|18.6, exit 0. No existing database copied, no production or public deployment.
- Server --check-config exit 0; physical 5517 collision verifier exit 0, map 1002, 2 scenes, 15 parts, 945 scene tiles, 187 became passable, 149 blocked, 2151 covers. Verifier alone does not attest spawn or native login. Existing GMTest server process started against VM PostgreSQL and physical map; HTTP /login 200, expected Classic Evolution page text; TCP listeners 9959, 18080, 15432 all 127.0.0.1. Browser launch requested, interactive rendering not verified. Original 5517 executable signer revoked; never launched.
- LIMIT: no VM account/login, character entry, movement, combat, native diagnostic client UI or clean-machine final package acceptance yet. Attempt to create an isolated fixture helper was blocked before execution; no account created or source change claimed. No credentials, third-party binaries or art included in Git. Next exact action: use existing account provisioning/test owner to create a disposable VM account and verify authenticated login -> character selection -> Twin City; retain loopback and VM isolation. Previous Accuracy client-controls checkpoint remains pending on the shared development track.

## GMTest retained Star of Accuracy combat gate — REAL DATABASE / NETWORK TESTED / MERGED (2026-11-25)
- Existing Characters authorization and World combat owner reused. Explicit CLASSIC_EVOLUTION_GMTEST_RETAINED_ACCURACY_SECONDS=1..60 enables deterministic basic-attack miss fixture: valid unbuffed basic attacks return zero damage without reward or mutation; active self buff restores normal hit path. Range, elevation, living target and lease gates unchanged, synthetic active skill unaffected, default combat unchanged. Diagnostic only, not a production accuracy formula.
- Shared cooldown, monotonic expiry across reconnect, no stacking and death/revive cleanup. Added real PostgreSQL/authenticated WebSocket acceptance for authorization, forged fields, duplicate lease, range, misses/hits, expiry, shared cooldown and death. GitHub CI 45693813530/job 139485870347 PASS 74/74 (52+11+3+8), named RetainedStarOfAccuracyConvertsOnlyValidBasicMissesUntilExpiry PASS (1 s); solution build zero warnings/errors. PR #75 merged 61f3dec12a422b1a1825fdc34e09fb9ff3adb3eb. Controlled clock and synthetic floor; no Windows or Chrome Accuracy UI proof. No dependencies, schema, assets, UI or deployment.
- Next exact action: connect both client controls to the existing Star of Accuracy contract and verify actual client behavior. VM clean-machine test deferred.

## GMTest retained Stigma client controls — REAL WINDOWS / CHROME / NETWORK TESTED / MERGED (2026-11-25)
- Browser and Windows reuse existing authenticated Stigma contract, server capability and active status; controls hidden without authorization or outside World, disabled while active/dead. Shared pending control fence; server continues to enforce cooldown and authorization.
- Real Chrome scenario and Windows native probe authored for activation, boosted hit (monster HP 3->1), and world exit; Chrome also checks unlearned capability. Ambaroski RetainedStigmaClients-v26 Release builds 0 errors/warnings, four changed source/probe blobs matched, JS syntax PASS. Actual WinForms on verified Twin City, separate server process and isolated PostgreSQL classic_native_a4a32b0e0482: monster HP 3->1, damage 2, world exit, exit 0; owner HTTP 200. Initial local Chrome PASS, but Linux CI 45687394026/job 139463498524 failed Authoritative boosted damage assertion (50/51 in first suite). Probe could attempt attack before movement acknowledgement (requestAttack rejects while movePending); correction a9da98d334214006aa4fcb60197d042c02ba14d6 explicitly waits for authoritative coordinates and enabled movement, preserves original damage assertion, adds sanitized failure diagnostics. Corrected probe blob 265a216b4b538b1f31003cc3bdb829aa0f848f9b matched; local real Chrome/PostgreSQL/WebSocket rerun classic_native_17330304f55c PASS exit 0, no runtime changes. Corrected Linux CI 45688316680 and final head CI 45688409367/job 139467043874 PASS 73/73 (51+11+3+8), named Stigma test PASS (3 s). Diagnostic self-buff only, not approved Classic balance. No dependencies, assets or deployment.
- Next exact action: integrate bounded Star of Accuracy in existing Combat owner. PR #73 merged 5e5918832a75c59e99b7acb208c72038f19617f2. VM clean-machine test deferred.

## GMTest retained Stigma combat gate — REAL DATABASE / NETWORK TESTED / MERGED (2026-11-25)
- Existing Characters owner authorizes retained Stigma from durable first Water Taoist -> Ninja lineage. Existing World combat owner applies an expiring, nonstacking self-buff and existing shared cooldown. Client-supplied target, amount and duration have no authority. Buff survives reconnect only until original expiry and clears on death/revive.
- Explicit CLASSIC_EVOLUTION_GMTEST_RETAINED_STIGMA_SECONDS=1..60 requires existing verified map, monster attacks, combat and skill cooldown. Diagnostic +1 damage applies to existing synthetic monster hit path, including synthetic active skill, with existing lethal damage cap and reward settlement. This is an isolated test choice, NOT approved Classic 5165 damage or party-buff formula.
- Real PostgreSQL/WebSocket acceptance PASS for authorization, duplicate lease, no stacking, forged damage, range, damage 1->2, stale monster denial, expiry across reconnect, shared Cure cooldown and death. Ambaroski RetainedStigma-v25 Release build zero warnings/errors, five changed blobs matched; isolated PostgreSQL classic_native_60d5a88dffb3 and authenticated WebSocket PASS exit 0. CI 45686737096/job 139461199667 PASS 73/73 (51+11+3+8). Controlled clock and synthetic floor, no native UI proof. No schema, dependency, new assets, player UI or production deployment.
- Next exact action: connect both clients to the same Stigma contract. PR #72 merged 19eb2f6fcbc2d73d6f38152314389483e0eb56b1. VM clean-machine test deferred.

## GMTest retained Magic Shield client controls — REAL WINDOWS / CHROME / NETWORK TESTED / MERGED (2026-11-25)
- Existing Browser and Windows clients project server-owned learned Shield capability on entry and active state from authoritative vitals. Hidden without permission/outside world, disabled when active/dead; Cure and Shield share pending-control fence in browser and existing busy state on Windows. No new combat owner or balance formula.
- Real Chrome probe exercises unlearned visibility, activation, one controlled monster hit absorbed with HP unchanged and world exit. Windows native probe uses actual UI and reads server state. Ambaroski RetainedShieldClients-v24 Release builds zero warnings/errors, four source/probe blobs matched, JS syntax PASS. Initial test local-name collision CS0136 corrected in 6d73bd145aa54b1622f048b8e723f849f627235b. Actual WinForms on verified Twin City, separate server process, seeded retained MagicShield lineage, isolated PostgreSQL classic_native_a4818ddb6a5d, duration 20s, attacks 3s: shield consumed before expiry, HP 3->3, exit hides controls, exit 0; owner HTTP 200. Real Chrome synthetic map controlled-clock PostgreSQL classic_native_cc4f0c058d6f PASS. CI 45685258408/job 139456045110 PASS 72/72 (50+11+3+8), named Shield test PASS (3 s). Existing one-hit diagnostic design only, not historical defense formula; no production skill ranks, mana, assets or deployment.
- Next exact action: integrate bounded retained Stigma effect in existing Combat owner. PR #71 merged b12110642927581a5beed4d4c627d7a255bea7e1. VM clean-machine test deferred.

## GMTest retained Magic Shield combat gate — REAL DATABASE / NETWORK TESTED / MERGED (2026-11-25)
- Reuses Characters durable first Water Taoist -> Ninja learned-skill authorization for Cure and MagicShield; explicit server allowlist and parameterized query. Existing World combat owner handles shield state and shared skill cooldown. Authenticated current living self only; no client duration/target/amount authority.
- Explicit CLASSIC_EVOLUTION_GMTEST_RETAINED_SHIELD_SECONDS=1..60 requires verified map, existing monster attack and skill cooldown fixture. A single synthetic test monster hit is absorbed before expiry; no stacking/refresh while active, no reconnect reset, no resurrection. One-hit absorption is a diagnostic design choice, NOT historical Classic 5165 defense balance. No rank, mana, PvP, animation, production formula or new schema.
- Authenticated real PostgreSQL/WebSocket acceptance PASS for unlearned/foreign owner, duplicate lease, forged request, absorption, shared Cure cooldown, expiry across reconnect and death. Existing Cure controls unchanged; shield clients not connected. Ambaroski RetainedShield-v23 Release build 0 warnings/errors; five changed blobs matched. Real PostgreSQL classic_native_3df24d9fbd64 and WebSocket acceptance PASS, exit 0. CI 45684074826/job 139451922343 PASS 72/72 (50+11+3+8), named RetainedMagicShieldUsesDurableAuthorizationAndExpiresOrAbsorbsOneHit PASS (822 ms). Controlled clock/synthetic map, not UI proof. No deployment or imported assets.
- Next exact action: connect shield controls to both clients. PR #70 merged b78e9a8eccc5436f9c378bf1a0453db496417cea. VM clean-machine test deferred.

## GMTest retained Cure client controls — REAL WINDOWS / CHROME / NETWORK TESTED / MERGED (2026-11-25)
- Both existing clients display owner-scoped retained Cure capability from WorldEntered, show server HP, hide the button outside World or without learned retention, disable on full HP/death and serialize requests. No new combat owner, formula, item, rank, mana or asset. Server still validates every invocation against durable lineage/current lease and existing cooldown.
- Real Chrome probe covers unlearned denial visibility, full HP, controlled monster hit, successful click/readback, and world exit; Windows native probe covers injured self-heal and world exit. Existing real DB/network test additionally checks capability response. Ambaroski RetainedCureClients-v22 source 891a8ae5f0eeced4924e8565524e3c1e5554b369: four relevant blobs matched, both Release builds zero errors/warnings, JS syntax checks pass. Real Windows WinForms on verified Twin City, separate process and isolated PostgreSQL classic_native_9776247e4fe6, seeded retained Cure lineage, HP 2->3, world exit hides control, exit 0, owner HTTP 200. Real Chrome controlled-clock synthetic map and PostgreSQL classic_native_993568b27005 PASS. CI 45681654189/job 139443466632 PASS 71/71 (49+11+3+8), named Cure test PASS (3 s). No full snapshot audit.
- Next exact action: integrate a bounded retained Magic Shield effect in existing Combat owner. PR #69 merged 06d29e0b839af211269b9622711f3cccce2c33f0. No live deployment or VM clean-machine test.

## GMTest retained Cure combat gate — REAL DATABASE / NETWORK TESTED / MERGED (2026-11-25)
- Existing Characters owner authorizes Cure from durable learned/retained state, current Ninja class, first Water Taoist -> Ninja history and authenticated account. Existing World combat owner uses current lease, living injured self, existing vitals and shared skill cooldown; no client target, amount or grant authority. No new schema, damage, rewards or resurrection.
- Explicit CLASSIC_EVOLUTION_GMTEST_RETAINED_CURE_HP=1..3 requires verified map, combat monster attacks and existing explicit skill cooldown. Amount is fixture-only, not a classic formula; no mana/rank/cast-animation/production balance approval. The NPC retention fixture remains isolated from combat; prepared character can be used in a separate combat process. No client button yet.
- New real PostgreSQL/WebSocket acceptance covers learned versus unlearned, wrong owner, no lease, duplicate lease, full health, forged request, cooldown across reconnect and defeated denial. Existing tests preserved. No new dependencies or assets. Windows isolated RetainedCure-v21 Release build zero warnings/errors, five changed source/test blobs matched. Real PostgreSQL classic_native_39adb7b463ba and authenticated WebSocket acceptance passed. CI 45680533389/job 139439574842 PASS 71/71 (49+11+3+8), named RetainedCureRequiresDurableSkillAndCurrentLeaseAndRespectsVitalsAndCooldown PASS; controlled clock and synthetic map, not native UI proof.
- Next exact action: connect client Cure controls. PR #68 merged 0a370b000bd009c8b5da63aea5379bcf37a1d6ca. VM clean-machine test deferred.

## GMTest Reborn learned-skill snapshot — REAL DATABASE / NETWORK TESTED / MERGED (2026-11-25)
- Three bounded checkpoints: evidence-backed first Water Taoist -> Ninja retention policy; durable learned-state decisions in Characters migration 14 (same atomic Reborn transaction, equipment rollback included); authenticated read-only skill readback and NPC fixture validation.
- Historical reference: https://co.99.com/content/2009-03-17/20090326232041374,2.shtml (player article dated 2009-03-17) and https://co.99.com/guide/reborn/rebornspe.shtml agree on Cure, Star of Accuracy, Magic Shield, Stigma and Meditation for this lineage. Only previously learned fixture records are retained, Healing Rain is not retained in this path. No skill IDs, ranks, damage, cooldown, casting, epiphany or production learning/grant rules assumed.
- Explicit CLASSIC_EVOLUTION_GMTEST_REBORN_SKILL_RETENTION=1 requires NPC Reborn. Isolated fixture supports only first Water -> Ninja; all six choices remain in ordinary mode for characters without this fixture state. Existing learned snapshot blocks bypass by disabling flag and further unsupported transformations. No automatic skill grants. Readback via listTestRebornSkills is owner-scoped; no client write endpoint. No UI/cast integration yet. Seed data only in isolated tests, no live deployment.
- Added pure policy test, real PostgreSQL rollback/replay/reopen test, and two new authenticated NPC scenarios (skills only and skills+equipment). Existing browser regression preserved. Windows isolated RebornSkills-v20 Release build zero warnings/errors; seven changed source/test blobs verified, targeted 8/8 PASS against PostgreSQL classic_native_f432f9837505. Initial seed failed PostgreSQL 42601; split parametrized statements in 2641de1b326da821b18ea5443c2f729217a915e4 and reran. CI 45679458649/job 139435798736 PASS 70/70 (48+11+3+8); named skill policy, atomic snapshot and four NPC network scenarios explicitly passed; ordinary NPC Chrome regression passed. No new dependency or third-party asset.
- Next exact action: integrate one bounded skill authorization/cast gate using existing Combat owner, without unapproved effects or balance formulas. PR #67 merged 5ea6216d66a62c7e85adc15953f58b82fc74fd99. VM clean-machine test remains deferred.

## GMTest Reborn equipment effect — REAL WINDOWS / NETWORK / DATABASE TESTED / MERGED (2026-11-25)
- Existing Characters transaction accepts an optional enlisted equipment effect before commit. Existing Items owner reuses its equipment move kernel and receipt, under the same character row lock, to return the synthetic TestAccessory to inventory without changing its ID. Full inventory denies the entire transaction; no character/class/EXP/history/item mutation survives. No new item owner, migrations, dependencies, production equipment downgrade, skills or attribute values.
- Explicit GMTest-only safety policy, not historical 5165 item-level rules. Official reference https://co.99.com/guide/quests/1rebornsi.shtml and https://co.99.com/guide/quests/2rebornsi.shtml describe historical equipment level reduction and offhand relocation; full catalogue mapping is not implemented. Explicit CLASSIC_EVOLUTION_GMTEST_REBORN_EQUIPMENT_SLOTS=1..16 requires NPC Reborn, isolated character-only world, no normal item/combat settlement. Shared NPC execution enlists the same item owner. No production runtime gate change.
- Added real PostgreSQL acceptance for full capacity denial, injected failure after item move, successful reset with same item ID and incremented revision, stale replay and reopen readback. CI run 45678257355/job 139431551429 PASS 66/66 (44+11+3+8), zero build warnings/errors. Named RebornEquipmentEffectIsAtomicAndPreservesItemIdentity PASS; NPC network theory both effect off (including Chrome regression) and on PASS. Ambaroski isolated Windows Release server/accounts test build 0 warnings/errors; direct PostgreSQL 2/2 PASS and authenticated WebSocket/PostgreSQL 2/2 PASS. Separate Windows server process and actual native WinForms NPC probe on verified Twin City, isolated database classic_native_cf2357761436, explicit equipment slot flag 1: seeded TestAccessory, same character/item ID, Ninja level 15 EXP 0 count 1, inventory slot 0 revision 2 confirmed by direct database readback, reconnect PASS exit 0. Owner HTTP 200. Test seed only; no production gear catalog mapping or actual leveling. Relevant source blobs matched; not a full snapshot audit.
- PR #66 merged 2742bcb8545ed027984b1dfdcf7dcf2beb50bc01; source 6446c4bb167011587edf41f020dac6643276e623. Next exact action: integrate a verified class-skill retention slice using existing policy and persistence owners, without inventing production skill/stat values. VM clean-machine test deferred.

## GMTest NPC Reborn — REAL WINDOWS / CHROME / DATABASE / NETWORK TESTED / MERGED (2026-11-25)
- New explicit CLASSIC_EVOLUTION_GMTEST_NPC_REBORN=1 mode, in addition to existing test Reborn, verified Twin City, Test Guide entities, no combat/items/EXP settlement. Existing out-of-world test mode remains unchanged. The NPC mode requires current authenticated character lease, successful guide dialogue, current range/elevation, and expected Reborn count. Movement/jump/selection/leave invalidate the dialogue grant. The existing World gate reserves character identity across the same durable Characters-owned transaction; denial restores exact lease; success releases World and returns to selection. No new DB migration, gameplay policy or NPC spawn coordinates.
- Both GMTest clients reuse the existing confirmation flow: browser opens the panel after valid dialogue; Windows Talk to Test Guide opens the same authoritative eligibility. CI run 45676957584/job 139426924096 PASS 64/64 (42+11+3+8), zero build warnings/errors; named NpcRebornRequiresCurrentGuideDialogueAndReturnsToSelection PASS (3 s), including actual Chrome and direct PostgreSQL readback. Windows isolated RebornNpc-v18 server and client Release builds both zero warnings/errors, five changed runtime/probe blobs matched and both Node syntax checks PASS. Actual WinForms NPC-mode probe on verified Twin City with separate server process and isolated PostgreSQL classic_native_1287e2f7f8e3 PASS exit 0: confirmation, same identity, Water Taoist 110 -> Ninja 15, zero EXP, world exit/re-entry, reconnect. Direct database readback Ninja|15|0|1 and exactly one history row. Owner HTTP 200; initial harness omitted NPC flags and was corrected before the actual NPC proof. No full snapshot audit. No production item, quest, skill, attribute or bonus effects, no owner deployment. Existing level/EXP reset remains isolated.
- PR #65 merged 2389056c73dddce500cbd5355ebe82344e9c72db; source 881b96ee9a78a5920b40b3b2b23ec78448165f50. Next exact action: integrate one verified Reborn effect slice using existing owners, preserving the current isolated NPC gate until complete effects are ready. VM clean-machine release test deferred by owner.

## GMTest Reborn Windows + Browser player flow — REAL WINDOWS / CHROME / DATABASE TESTED / MERGED (2026-11-25)
- Windows-only adapter reuses existing authenticated character-only Reborn contract; server-owned choices/count, explicit confirmation, refreshed eligibility, authoritative same-character result, hidden in World, cleared on disconnect. Browser counterpart already merged #63. No new gameplay owner, schema, dependency, asset, or production effects.
- PR #64 merge 133f4fba3897a02c7bd218879493712ef237e081, tested source b72081a7d176e6262531f1660d0f3a7e9c44d9ea; Program.cs blob 21c0d78b91af597f7ee046b2a042eb4169707d09 matched Ambaroski RebornNative-v17 snapshot; Windows Release build exit 0, zero errors/warnings. Actual WinForms event-loop probe against separate RebornNetwork-v15 server OS process and real isolated PostgreSQL classic_native_3e0811455fd1 (character-only sandbox, not physical map 1002): exit 0, confirmation, six choices, Water Taoist 110 -> Ninja 15, zero EXP, count 1, same identity, world gate, leave refresh, disconnect clears state, authenticated reconnect PASS. Sanitized JSON local native-proof-classic_native_3e0811455fd1.json; test server stopped, owner HTTP 200. Initial harness seed socket lacked Origin, corrected locally. Harness reuses existing local credential setup; credentials never committed. No full snapshot audit or new original-client/physical map test. Prior browser server CI 45675827607 PASS 63/63; Windows-only change does not alter tested server contract; no fresh complete CI result claimed for #64.
- Limit: level 110 seeded only in isolated database; no actual leveling journey, full skills/stat/equipment/quest effects or NPC rebirth; both GMTest clients require explicit isolated configuration. VM Download-and-Run clean-machine test deferred by owner.
- Next exact action: define/implement one bounded NPC-driven Reborn interaction with server-owned gating and acceptance test, preserving isolated character-only reset until complete effects are approved and integrated.

## GMTest Reborn player flow — CHROME / REAL-DATABASE TESTED / MERGED (2026-11-25)
- Existing BrowserLoginHost player panel uses the shared authenticated Reborn commands; server-owned eligibility, six choices, explicit confirmation of test level/EXP reset, serialized pending state, authoritative character result and refresh, hidden in World and cleared on disconnect. Default-off existing testReborn flag; no new gameplay owner, production effects, dependencies, database migrations or imported assets.
- Existing Chrome probe extended with opt-in Reborn scenario: authenticate a disposable eligible Water Taoist, verify choices and confirmation gate, select Ninja and submit via actual UI, assert level 15/EXP 0, second threshold readback, hide on world entry, refresh on leave and durable fresh login. Existing real-database network test invokes this scenario when Chrome is configured and verifies database state. Deterministic reservation test no longer carries the RealDatabase trait (CI class filter unchanged). Windows isolated RebornPlayer-v16 server Release build PASS (0 warnings/errors); BrowserLoginHost and probe blobs matched GitHub; both JavaScript syntax checks PASS. CI run 45675366978/job 139421342382 built solution successfully, but the new Chrome probe failed before page navigation with 'Chrome did not start' at the 10-second startup limit. Commit 028cb1ea9b7ccaa898fa990212fa08745009b325 changes the bounded startup deadline to 30 seconds and captures startup diagnostics; UI assertions remain unchanged. Corrected CI run 45675827607/job 139422983837 PASS 63/63 (41+11+3+8), solution build zero warnings/errors. Named GmtestRebornNetworkGateRejectsDisabledAndActiveWorldAndPersists PASS (12 s), including Chrome scenario and direct database readback.
- Scope decision: browser is the first player-facing acceptance surface; Windows uses the same server contract but its Reborn UI is not connected in this slice. No NPC, production skills/stat/item/quest effects, owner deployment, or VM packaging test.
- PR #63 merged 66be8a8d425629c33b77ee8acb6d613266717dbb. Next exact action: complete the Windows UI adapter and its isolated native acceptance proof; no production Reborn effects or deployment.

## GMTest Reborn network gate — REAL-DATABASE / NETWORK TESTED / MERGED (2026-11-25)
- Owner authorized continuation. Existing Characters-owned Reborn transaction is exposed through authenticated, selected-character-only executeTestReborn (exact named class and expected count). Default-off CLASSIC_EVOLUTION_GMTEST_REBORN=1 requires isolated character-only GMTest browser/WebSocket host, not item/drop/Silver/kill-EXP runtime. Both client types may use the same network contract; neither player UI is connected yet. No production rebirth or quest/material/skill/stat/equipment effects.
- Existing WorldSessionRegistry now reserves an out-of-world transition under the same gate as world entry, releases the reservation in finally, and denies execution with any active character lease; entry re-reads character after obtaining a lease in this mode. Single-process fence only; no multi-host world coordination claim.
- Added network acceptance test for disabled flag, selection required, two authenticated same-account sessions, active-world denial, invalid class, successful mutation, stale replay, authoritative re-entry and reconnect. Added deterministic reservation/failure-release test. CI run 45673869320/job 139416080916 PASS 63/63 (41+11+3+8), solution build zero warnings/errors. GmtestRebornNetworkGateRejectsDisabledAndActiveWorldAndPersists PASS (750 ms), OutOfWorldTransitionReservationBlocksEntryAndReleasesAfterFailure PASS (5 ms; deterministic in-process test), existing RebirthIsOwnerScopedAtomicAndDurableWithReplayFence PASS (1 s). Windows isolated RebornNetwork-v15 server Release build exit 0, zero errors/warnings; four relevant source blobs matched GitHub, not a full snapshot audit. Initial ASP0016 corrected by extracting callback outside route delegate; missing config in local snapshot corrected using repository config. No imported dependencies/assets or secrets; only disposable test literals. Owner VM/packaging test remains deferred.
- PR #62 merged 0ca641b944a9e385b1f8ef2287d97e7af4ff4b8a. Next exact action: connect one shared client-facing GMTest Reborn flow, explicit confirmation and authoritative readback; production effects remain disabled. Main owner server untouched.

## GMTest Reborn character transition — REAL-DATABASE TESTED / MERGED (2026-11-25)
- Owner authorized continuation including Reborn reset rules. This bounded candidate adds an isolated GMTest-only Characters-owned transaction: authoritative row lock and existing RebornPolicy, expected-count replay fence, same character identity, selected class, level 15 and zero current EXP, count increment, atomic previous-class/level/EXP history (additive migration 13). No change to thresholds, items, Silver or other owners. Level 15 is supported by the official 2009 reference https://co.99.com/content/2009-03-17/20090326232041374,1.shtml and https://co.99.com/guide/reborn/rebornadv.shtml; zero current EXP is an explicit GMTest reset choice, not verified historical parity.
- New real-PostgreSQL test covers ineligible/foreign/invalid choice, concurrent first transition, replay, reopen, second transition, third refusal and exact two history rows. CI run 45672876376/job 139412567275 explicitly passed RebirthIsOwnerScopedAtomicAndDurableWithReplayFence (3 s), 61/61 total (39+11+3+8); solution build zero warnings/errors. No client command, deployment, production rebirth, quest/material consumption, skills, equipment or attribute awards. Existing read-only eligibility remains unchanged until a safe complete execution path is integrated. No imported code/assets or credentials; test passwords are disposable fixture literals.
- Windows Characters/Gameplay Release build on Ambaroski (isolated RebornCharacter-v14 snapshot, portable .NET 10) PASS exit 0, zero warnings/errors; full solution CI run 45670537568/job 139404306966 failed at build with xUnit2031 in the new test. Corrected Assert.Single predicate in commit 945a2ec0ba81364f094036de610f408cb18987df without relaxing the concurrency assertion. Initial corrected run 45672077729 passed 60/60 but omitted the new test due to existing filter; commit 5cb0f6d1c50e9fc1844df5cd0f08c792e5b98f2f included it and final run passed. Clean-machine VM packaging test deferred per owner; no release or deployment claim.
- PR #61 merged b878791a9fe86aaf35ffa0844c936801b0a51f61. Next exact action: integrate a bounded GMTest execution gate with authoritative session fencing and network acceptance evidence, keeping production effects disabled until ready. Main owner instance unchanged.

## Windows GMTest Trade and NPC Shop — REAL WINDOWS / CI TESTED / MERGED (2026-11-25)
- Combined client checkpoint: existing Trade offer/cancel/accept and shop buy/sell, authoritative peer/offer/item readback and clearing on leave. Existing Items and Silver owners unchanged. Fixed missing server startup wiring for explicit opt-in shop buy/sell prices; added authenticated read-only shopInfo projection. No new production economy values, DB schema, assets or dependencies.
- PR #58 merge 02b45603fce3f2d8e58bd6640086573b152a1ca2; CI 45665938157/job 139387974680 PASS 60/60 (38+11+3+8), including actual Chrome regression. Source e9cb566bb29aa9bd276b8cda500e75a02c1c3198; changed runtime blobs matched NativeTradeShop-v12 on Ambaroski (Program.cs server 46fd88c2f6f401f71138f02af832153b52f14af5, BrowserLoginHost 8da72974fb203c0edc1992aa9df360f16b366188, Windows Program.cs bcba5ba1e47ce18713e520700d81aa8b024683b8). Server and Windows Release builds 0 errors/warnings. Actual WinForms event-loop, two independently authenticated windows, isolated HTTP/WebSocket server/PostgreSQL, physical map 1002 PASS exit 0. Offer retains sender item, cancel clears both lists, new offer accepted, same ID transferred exclusively with revision +1, recipient reconnect persists. Distant purchase denied, near purchase 11->6 Silver, full inventory denied with no debit, sale 6->8 and same item retired, re-entry persists. Existing movement/jump/combat/items/equipment/warehouse regression passed. Local sanitized proof native-proof-classic_native_825bd22ff358.json; owner HTTP 200, no restart. Server snapshot not full hash audit. Explicit fixture prices 5/2 only.
- Limits: one test token transfer without consideration; not a production trade economy. Native trade range denial not independently exercised in this run (existing server/browser tests cover it); exact original client and historical balance not verified. Server CI passed before merge.
- Owner direction: stop repeating the same client-by-client work; after this combined checkpoint, prioritize missing shared server functionality and connect both clients where appropriate, with focused acceptance tests. Next bounded task: inspect existing Reborn policy/persistence and implement only approved authoritative transition requirements, no invented stat reset/balance.

## Windows GMTest warehouse deposit and withdrawal — REAL WINDOWS TESTED / MERGED (2026-11-25)
- Existing Windows Items panel now exposes Warehouse list, Deposit, Withdraw and authoritative Test Guide coordinates. Uses existing listWarehouse/depositWarehouse/withdrawWarehouse commands and server-returned item ID/revision; refreshes existing inventory/equipment/ground/warehouse reads, clears state on leave/disconnect. No server, database, gameplay, dependencies or asset changes.
- PR #57 merge 5f1bb316c88b1390c0817719431a1c97c41aaf05; tested source 7c796344660220f1b86704bec6bfc0b6f6a3b46d; Program.cs blob a19024613d1bedbac64000e66937dbde536b8414 matched Ambaroski NativeWarehouse-v11 snapshot. Windows Release build 0 errors/warnings; actual WinForms event-loop probe against isolated HTTP/WebSocket server and PostgreSQL on physical map 1002 PASS exit 0: distant deposit and withdraw denied, stale withdrawal revision denied, same item exclusively inventory -> warehouse -> inventory, revisions 2->3->4, stored and returned identity preserved across authenticated reconnects; UI cleared on leave. Explicit fixture one warehouse slot; EXP 7/Silver 11 unchanged. Earlier combat/pickup/equipment/walking/jump regressions passed. Local sanitized proof native-proof-classic_native_4b583a47ad77.json; owner HTTP 200, no restart; not full snapshot audit. Previous unchanged server CI 45661949483 PASS 60/60, not a new CI run.
- Limits: single test token and test guide; no production warehouse capacity or original UI. Next bounded task: expose existing trade offer/accept/cancel in Windows and verify same-item transfer between two authenticated sessions.

## Windows GMTest equipment and revision persistence — REAL WINDOWS TESTED / MERGED (2026-11-25)
- Existing Windows Inventory now exposes Equip, Equipment list and Unequip only when existing listEquipment capability succeeds. Uses server-returned item ID/revision, existing serialized equipItem/unequipItem commands, authoritative item readback and leave/disconnect clearing. No server, database, gameplay, dependency or asset changes.
- PR #56 merge 3737b440d564309db1f890aab32980e0fa11c354; tested source 8710ce9289bf33858faf5774619b79dba19ac6dd; Program.cs blob 4bde1fe25536cc5a5916faceba1de37b52b91ff6 matched Ambaroski NativeEquipment-v10 snapshot. Windows Release build 0 errors/warnings; actual WinForms event-loop probe against isolated HTTP/WebSocket server and PostgreSQL, physical map 1002 PASS exit 0: same ID inventory -> TestAccessory -> inventory, revisions 0->1->2, stale-revision unequip denied with unchanged item, exclusive location, equipped state persisted on authenticated reconnect, unequipped state persisted on another reconnect, UI cleared on leave. EXP 7/Silver 11 unchanged. Earlier combat/pickup/walking/jump regressions passed. Local sanitized proof native-proof-classic_native_6a979fbeb2e6.json; owner HTTP 200, no restart; not full snapshot audit. Previous unchanged server CI 45661949483 PASS 60/60; not a new CI run.
- Limits: synthetic TestAccessory slot only, no production equipment stats or character equipment visuals. Next bounded task: expose existing warehouse deposit/withdraw and authoritative same-item persistence in Windows.

## Windows GMTest item pickup and inventory — REAL WINDOWS TESTED / MERGED (2026-11-25)
- Existing Windows client now shows reserved ground items by name and coordinates, Pick Up, inventory slot list/capacity and Refresh Items. Uses existing serialized pickupItem/listGroundDrops/listInventory/readSilver commands and authoritative readback after movement, jump and pickup; clears item state on leave/disconnect. No server, database, gameplay, dependency or asset changes.
- PR #55 merge bfe7f1015360a3bc1d1518db1adf18ffaa601b64; tested source 7fb6554ed953a36e5255915307cdd59f7144befe; Program.cs blob 636e0b14bdc0b8e94b283d41c5e43db5f9f5ef87 matched Ambaroski NativePickup-v9 snapshot. Windows Release build 0 errors/warnings; real WinForms event-loop test, isolated HTTP/WebSocket server and PostgreSQL, physical map 1002 PASS exit 0: distant pickup denied, same reserved drop identity moved exclusively into slot 0 of capacity 1, repeated pickup returns existing receipt with unchanged identity/slot/revision, no duplicate, leave clears UI and new authenticated connection preserves identical inventory item. Explicit test rewards 7 EXP/11 Silver unchanged. Walking/jump/combat regressions passed. Initial probe incorrectly expected replay denial and timed out after actual idempotent success; corrected expectation without modifying owner. Local sanitized proof native-proof-classic_native_c42ea5288664.json. Owner HTTP 200; not full snapshot audit. No new server code; previous server CI 45661949483 PASS 60/60.
- Limits: one synthetic test token; no original inventory icons or equipment controls yet. Next bounded task: expose existing equip/unequip and equipment readback in Windows; verify same identity, revision and persistence.

## Windows GMTest combat and reward readback — REAL WINDOWS TESTED / MERGED (2026-11-25)
- Existing WinForms client displays authoritative monster HP/coordinates, attack and refresh controls, EXP/Silver and reserved ground-drop count. Uses existing attackMonster, worldView, readSilver and listGroundDrops request/response paths; no server, gameplay, DB, dependency or asset change. Combat controls clear on leave/disconnect. Single visible test monster only, no attack animation, item pickup, inventory or production balance.
- PR #54 merge 43a28fa30df44db7d6cebba7159d3534b64caffb; tested source e97e2cc10db9e4645e2233f5204ec29ecd09e4c8; Program.cs blob 2f7b2186acc9c7c681d7fa92707a24fcb40966c8 matched isolated Windows snapshot NativeCombat-v8, Release build 0 warnings/errors. Actual WinForms event-loop button probe against existing JumpMotion-v7 server and isolated PostgreSQL on physical map 1002 PASS: distant attack denied, HP 3->2->1->0, no early rewards, EXP +7, Silver +11, one reserved drop with same identity after refresh and world re-entry, defeated attack control disabled, leave clears state. Walking/jump/reconnect regressions passed. These are existing explicit GMTest fixture values only. Local sanitized JSON native-proof-classic_native_8484e5aea4e7.json; owner HTTP 200, no restart; not full snapshot audit. Existing server CI 45661949483 passed 60/60, no new server code in this checkpoint.
- Next bounded task: expose existing pickup and inventory commands in Windows and verify same drop ID moves exclusively to inventory and persists across reconnect. Historical 5165 combat/timing parity and original client remain unverified.

## Windows GMTest 5165-era C3 jump presentation — REAL WINDOWS / CI TESTED / MERGED (2026-11-25)
- Existing loopback host exposes optional /gmtest/jump.png only with verified character preview and enabled test jump; pins 83022 bytes and SHA256 0c3d93bd710f0e513148fc17a0e60c76c7c8c84f10ea184186e129c249707db6. Windows validates length, SHA and 800x768 dimensions; uses 20 padded 160x192 cells. Existing animation timer selects jump frames only on accepted WorldJumped, interpolates between server-confirmed endpoints, resets on leave/disconnect; fixed-pose fallback. 500 ms presentation only, not historical gameplay timing. No gameplay changes, dependencies or distributed artwork.
- PR #53 merge 2df3ab6687a7519ec27609bfc4f5e87c257df2c3; CI 45661949483/job 139373825368 PASS 60/60 (38+11+3+8), including actual Chrome regression. Source 82cb2b6395460a7a4da7360e2884adafe8576270; three changed C# blobs match Ambaroski NativeJumpMotion-v7 snapshot. Server and client Release build 0 errors/warnings; actual WinForms/HTTP/WebSocket/PostgreSQL physical map 1002 probe PASS client exit 0: five distinct sampled jump render hashes, exact final landing, range/cooldown/blocked denial without extra jump, return jump/leave clears animation, re-entry, three accepted walk steps and blocked step, six distinct walk render hashes, reconnect same character. Both child processes stopped; owner HTTP 200, no restart. No full snapshot audit.
- Local sanitized JSON native-proof-classic_native_7f6e9cee160f.json and four DrawToBitmap jump renders (3,7,10,14), distinct SHA256s. Not desktop screenshots or independent visual review. No full 20-frame runtime cadence claim. Exact 5165 duration/range/collision parity and original native executable remain unverified; no-atlas fallback not separately exercised. Rights UNKNOWN; no art committed.
- Next bounded task: native combat checkpoint; 5165 historical parity remains open.

## 5165-era Jump motion — STATIC / OFFLINE RENDER TESTED (2026-11-25)
- Local read-only extraction from previously attested 5156 InstallShield CAB with existing Unshield; no client/installer execution. Eight available patches 5157–5163/5165 listed using signed local archive reader; no replacement of selected unarmed 130.C3 paths, 3dmotion.ini, Action.dat or c3/data WDF; 5158 changes other scene effects. Missing 5164 listing/full chain proof remains open. 3dmotion.ini maps actions 130 and 132 to the four unarmed jump motions. All four files contain four MOTI ZKEY chunks, each with 20 ordered keys (0..19) and finite transforms; distinct from previously tested 5065 25-frame motion. Action.dat (1064 bytes) timing undecoded. Exact historical distance, cadence, collision and animation duration UNKNOWN.
- Existing offline renderer reused with same-era body/texture/motion from extracted CAB: model 36494e4815c2b849a4c05e58aa855178ada36c4bed3944cd21c79607089b043c, texture 73933b12c18ec82220b2085b5a3d9194d0e569f573aa1740f9c2bd13df2b44cc, motion 53db77327215ea88e478cb8e23e3061c47e7a69c90d159c8d7a6602da4d2413d. 20/20 distinct PNG hashes, all 20 padded frame transparent-boundary checks PASS. Initial 128x160 renders had potential cropping, corrected to 160x192 cells with same scale; local 800x768 atlas 83022 bytes SHA256 0c3d93bd710f0e513148fc17a0e60c76c7c8c84f10ea184186e129c249707db6. Single body/facing and approximate offline skinning/projection, not independently visually reviewed or original runtime. No art/legacy code uploaded; rights UNKNOWN.
- Evidence local Official5165/jump-static-5156/jump-evidence.json and padded/jump-atlas.png. New verified diagnostic jump backend merged separately below; atlas not yet wired to Windows. Next exact task: opt-in pinned 20-frame jump presentation triggered only by WorldJumped, confirm actual Windows render and final landing; preview timing explicitly non-production until measured.

## 5165-target Jump foundation — GMTEST WINDOWS / CI TESTED / MERGED (2026-11-25)
- Owner-confirmed target is 5165 Jump, not 5065. Read-only 5165 source-reference inventory and historical community discussions (https://www.elitepvpers.com/forum/co2-private-server/670067-question-jump.html and https://www.elitepvpers.com/forum/co2-private-server/1140215-fastblade-scentsword-air-o-o-impulses-source.html) support destination-coordinate jump requests, collision/range checks and peer visibility; not proof of exact original timing, range or collision semantics. No copied code or reference constants. Official 5156->5165 client executable remains trust-blocked.
- Existing World owner now accepts opt-in testJump command with server-owned lease/origin, explicit radius/cooldown, monotonic per-character replay/cadence, same-elevation collision corridor and landing, bounded fixture state. Conservative corridor/range metric are GMTest diagnostic choices, not approved original 5165 rules. Default disabled; no production values. Windows exposes English Test Jump coordinate controls only if enabled; server response sets landing position, no fake jump arc or native wire claim.
- Source e382cd1622f261e178676f25f32df0ec43ff311e; four changed runtime Git blobs match Windows snapshot NativeJump-v6. Server and Windows client Release builds 0 errors/warnings. Actual WinForms/HTTP/WebSocket/PostgreSQL isolated process test against attested physical map 1002, explicit radius 3 and cooldown 1500 ms test parameters: two-tile jump and return, out-of-range denial, immediate cooldown denial, blocked destination denial, unchanged position on denial, walking/terrain and reconnect regression PASS exit 0 (16.72 s harness). Local sanitized JSON native-proof-classic_native_cc4d44e6b442.json. Owner HTTP 200, no restart. Server base previously verified selected changed runtime files, no full snapshot audit. CI 45660284661/job 139367956673 PASS 60/60 (38+11+3+8), new synthetic unit and two-session actual PostgreSQL/WebSocket peer readback PASS; Chrome regression PASS. PR #52 merge bc026c98a75f5e04fc1dfa810ca62c7c0a322c47. Original 5165 visual jump and cadence/range measurements remain BLOCKED, no final parity.
- Superseded next task: see new 5165-era static motion/render evidence above.

## Windows GMTest C3 walking preview — REAL WINDOWS TESTED / MERGED (2026-11-25)
- Existing WinForms terrain preview now reuses optional existing loopback walk.png endpoint, pinned 73384 bytes/SHA256 2557D9AA14A7B771DF6ED332785EAA07E378239900C6FC277E0ABAB366083D2E and 640x640 atlas of 20 frames. Monotonic 500 ms presentation-only interpolation on accepted adjacent movement, idle fallback, denied movement does not start an animation, leave/disconnect clears animation. No server, DB, gameplay timing, dependencies or asset distribution changes.
- PR #51 merge 426f033ec5c770070401538f322ef5243ce97886; source 02458046dede1d0345e379f68482cc373644bdc6, Program.cs Git blob 58a9ab6ebb769b0c4a9f3ade93ca0a559ab384a1 matched Ambaroski; Windows Release build 0 warnings/errors. Actual WinForms event-loop probe exit 0 against separate PostgreSQL/server process and attested physical 5517 map 1002: 3 accepted steps, denied step unchanged, six distinct captured render hashes on first walk, idle endpoint equals authoritative projection (352,248)->(400,272), leave clears animation, same-character reconnect. Both child processes stopped; owner HTTP 200. Server snapshot ShopSale-d154914 previously verified changed runtime blobs, not full audit.
- Local evidence NativeWalk-v5: native-proof-classic_native_1b600439f805.json and four saved DrawToBitmap renders (frames 0,5,9,12), distinct SHA256s; no independent visual review or desktop capture. 20 frames available in atlas; only six distinct rendered frames sampled, not proof of every frame displaying at target cadence. Fixed body/facing, bounded crop, self only. Optional no-atlas fallback not separately exercised. Publisher rights UNKNOWN; no art committed. Original Conquer.exe signer gate BLOCKED.
- Owner correction 2026-11-25: Jump target is 5165, not 5065. Supersedes earlier jump design only; historical 5065 reference evidence remains archival. Next: inspect 5165 reference evidence and implement server-authoritative jump acceptance/denial only when supported; no invented timing/range.

## Windows GMTest original terrain and C3 fixed-pose preview — REAL WINDOWS TESTED / MERGED (2026-11-25)
- Reused existing loopback GMTest terrain/character PNG endpoints and existing bounded map-1002 projection. Client checks exact lengths and SHA-256 before decode; optional local artwork, fixed body, collision grid toggle/fallback; no new server, DB, assets or dependencies. Server-confirmed movement alone updates projected position; leave/disconnect clears presentation.
- PR #50 merge 2a999e77f73f5d824a5f2fe7507978f2b3572d2f; source 4e705b57083161cfd96cdf687493320061246f92; Program.cs Git blob 7db07ea74a4f5f2c4dd9bde491a45a2a92388ecb matched Ambaroski. Initial Control.Anchor name conflict corrected; final Windows Release build 0 warnings/errors. Actual WinForms event-loop test against isolated PostgreSQL and separate existing server process using attested physical 5517 map 1002: login/create/select/entry, terrain and character pixel composition, 3 accepted steps, blocked step, projection (352,248)->(400,272), changed render, clear on leave and same-character reconnect PASS, exit 0. Test processes stopped; owner HTTP 200, no restart. Both input image hashes match previous attestation; server snapshot ShopSale-d154914 previously verified changed runtime blobs, not full snapshot audit.
- Local-only evidence in NativeTerrain-v4: before PNG 921287 bytes SHA256 5766C2EB49DEEE8D40DFD121F8628F04ECF09936BE4578B25391BBE3FDDB4F60; after PNG 921270 bytes SHA256 E55173C6755980E8F3F644FC7ED647D4537973D9E3596183D8786DACDB3E33B5. DrawToBitmap control captures, not desktop screenshots; pixel checks passed, not independently visually reviewed. No raw or derived publisher artwork committed (rights UNKNOWN).
- Limits: fixed crop and test body, self presentation only; no walking animation, full map scrolling, equipment/facing, original client or Old Jump. Missing/mismatched-art fallback implemented but not separately exercised in this run. Original signer gate remains BLOCKED. Next bounded task: reuse verified 20-frame local C3 walk atlas for accepted movement in Windows, presentation timing only.

## Windows GMTest physical Twin City movement — REAL WINDOWS TESTED / MERGED (2026-11-25)
- Existing standalone WinForms client now renders the server's 21x21 collision viewport, own marker and peer rings, and sends cardinal move commands only. Coordinates and view change only on WorldEntered/WorldMoved; denied move leaves position intact, leave/disconnect clears view. No server or database changes, original protocol, imported assets or new dependencies.
- PR #49 merge ec7ecb8528c58afbab1fcbfd9a272b8583572bd6; source 0c7075339b3d5d4af7b69d52735cf793bcf4cc18, Program.cs Git blob 935bcee0e5c0278e0e6b11cfd00831d1d77f0b62 matched Ambaroski. Initial build WFO1000 fixed with read-only map identity; final Release build 0 warnings/errors. Real WinForms event-loop button test with isolated PostgreSQL/server OS process and attested physical 5517 map 1002: 3 accepted cardinal steps with authoritative coordinates, blocked step denied and unchanged coordinates, DrawToBitmap pixel checks on player and blocked tile PASS. Login/creation/select/leave/reconnect same character regression PASS. Both child processes stopped; owner HTTP 200. Local PNG 6254 bytes (control render, not screen capture), sanitized JSON evidence retained locally. Server snapshot ShopSale-d154914 previously verified changed runtime blobs, not a full snapshot audit.
- Limits: collision grid only, no original artwork/animation, graphical peer test, Old Jump or original Conquer.exe login. Original signer gate remains BLOCKED. Next bounded task: use existing local verified terrain/character presentation in Windows, no new World owner.

## GMTest NPC Shop sale — CHROME TESTED / MERGED (2026-11-25)
- PR #47 source d154914b6271aa5d469681f24d2c70895ae4d7aa; merge be429f1c926e48be51fdd89cd8a0a65f421df09a; CI 45652734437 retry job 139342896464 PASS 59/59 (37+11+3+8). First attempt failed at Chrome startup; retry passed without weakening tests. Real DB ShopSaleRetiresItemAndCreditsExactlyOnce passed; actual Chrome regression passed (23 s), including out-of-range denial, purchase 11 -> 6 and sale 6 -> 8 test Silver, inventory removal and re-entry. Concurrent replay, stale revision, foreign owner, pending trade and retirement fences tested. Windows isolated Release build 0 errors/warnings, all four changed runtime blobs match, JS/probe syntax PASS.
- Existing Items/CurrencyLedger; additive migration 12 preserves sold-item provenance and receipt. No production prices, new dependencies, assets or secrets. Owner realm not restarted. Native prototype separately passed physical Windows lifecycle and was merged in c7d655094458ce4ae2f613344e01f52fcc6925f7; no original-client proof.
- Next bounded task: native movement and collision viewport on verified physical GMTest map, reusing authoritative world commands.

## Windows GMTest character/world prototype — REAL WINDOWS TESTED / MERGED (2026-11-25)
- Existing WinForms diagnostic client extended to create/select a character, enter/leave World and reconnect with the same durable identity; English controls, existing HTTP login/WebSocket session and single server/DB owners. Source 7b4859595c1b009b70f266fbefee660a67e73847; Ambaroski isolated Release build 0 errors/warnings, Program.cs blob 1b496d94fb8af6b34aa0545b97e7b0f58a833455 matched remote. Actual event-loop button probe exit 0: invalid/valid login, handoff, Ninja creation, selection, world entry/leave, disconnect, same character on reconnect and repeat entry. Isolated PostgreSQL database and separate server OS process, server snapshot from Sale candidate d154914b6271aa5d469681f24d2c70895ae4d7aa (four changed runtime blobs verified, not a full snapshot audit); both test processes stopped, owner HTTP 200. Sanitized JSON proof retained locally; no credentials or third-party files committed.
- Limits: coordinate/scene text only, no native graphical world, movement or original Conquer.exe protocol proof; original signer/endpoint gate remains blocked. No final client selection or Main realm activation. Next native bounded task: authoritative world movement and collision view on existing verified physical GMTest map.

## GMTest NPC Shop purchase — CHROME TESTED / MERGED (2026-11-25)
- PR #46 source d661b87797e3b81179a0a4bb3db327bdd28908da, merge 94e2b59f37130ac8bdbeadb84369678d6e8445f1; CI 45652071486/job 139338934502 PASS 58/58 (36+11+3+8). Real PostgreSQL ShopPurchaseIsAtomicAndReplaySafe and actual Chrome regression passed; insufficient Silver/full inventory/distance denial, eight concurrent identical requests, conflicting owner/price and durable reopen; test balance 11 -> 6.
- Existing CurrencyLedger and Items, additive migrations 10/11, explicit fixture price only. Windows isolated Release build 0 errors/warnings, all four changed runtime blobs match, inline JS and probe syntax PASS. No production values, dependencies, assets or secrets. No owner restart or native client test.
- Next: GMTest NPC Sell, atomic retirement of one inventory item and immutable Silver credit; reject stale revision, pending offer and foreign ownership. No physical deletion or production price.

## GMTest browser Trade — CHROME TESTED / MERGED (2026-11-25)
- PR #44 source 11ebec373f4c039edb569fb5507a6617a9cde6be; PR #45 merge 71f5f4aa590cde14e61ed1f76709f1b11ce7ed79; CI 45650983112/job 139335079208 PASS (35+11+3+8 tests). Actual two independently authenticated Chrome tabs scenario (22 s) against live HTTP/WebSocket/PostgreSQL confirms distant offer denial, original item retained before consent, sender cancel, recipient readback, new offer, accept, exclusive same-ID transfer, revision increment and recipient re-entry. Trade screenshot artifact 15041075851 (98062-byte ZIP) uploaded, not visually reviewed.
- Existing Items owner and trade commands reused; single free GMTest token transfer only, no barter, production rules, currency transfer, escrow, expiry, new schema, dependencies or assets. Windows isolated Release build 0 errors/warnings; changed BrowserLoginHost.cs blob 97a46bfd535d970f5c657ea9c236126bafc6b987 matched remote; inline JS and probe syntax PASS, owner HTTP 200, no restart. No new physical Windows Chrome or native client test.
- Next exact bounded task after merge: inspect existing NPC shop and economy contracts; implement only a bounded GMTest buy/sell transaction path if existing code and approved rules permit. No production prices or CP rules invented.

## GMTest browser Warehouse — CHROME TESTED / MERGED (2026-11-25)
- PR #43 source 2f103d1ef388e6e30fc6e7ced1550906a2034c8f; merge 02f23a051340bb85efd28d0a57c6e2665c97ce87; CI 45650030876/job 139332967076 PASS 57/57. Chrome 19 s, PostgreSQL/WebSocket: same-ID deposit/withdraw, distance denial, revision and re-entry. Screenshot 15040086145 uploaded, not visually reviewed. First CI attempt Chrome startup failure; successful retry without weakened tests.
- Windows isolated Release build 0 errors/warnings; changed Git blob matches, JS syntax PASS, owner HTTP 200, no restart. No new schema, secrets, dependencies, imported assets or production values. No physical Windows Chrome/native client proof.
- Next: validate Trade candidate PR #44 with two authenticated Chrome clients, then merge. Merge API delay resolved for Warehouse.

## GMTest browser synthetic skill — CHROME TESTED / MERGED (2026-11-25)
- PR #42 merge `8ac1c6941154c859b3ae7b2fb72724f844cde892`; CI 45648293308/job 139325183758 PASS 57/57. Actual Chrome/HTTP/WebSocket/PostgreSQL: distant denial HP 3, valid skill HP 2, cooldown denial HP 2, retry HP 1, normal attack defeat HP 0; reward/items/Silver regressions PASS.
- Windows Release build 0 errors/warnings, two changed C# blobs match remote, JS syntax PASS. Owner HTTP 200, not restarted. No added secrets, dependencies, assets or production formulas. Five-second test cooldown process-local; native client and physical Windows Chrome not tested. No full snapshot audit.
- Next exact bounded task: Warehouse UI deposit/withdraw/list with identity/revision, range denial and re-entry Chrome test; Trade follows.

## GMTest browser Silver readback — CHROME TESTED / MERGED (2026-11-25)
- PR #41 source `1f5de5d26d3456dbee2c4641a1c9a75d3270edd8`, merge `b9addb58f51f317108b1fee03e22b82f82bfae47`; CI 45647066427/job 139320782191 PASS (35+11+3+8 tests). Actual Chrome UI probe in TwoAuthenticatedBrowserSessionsSeeActivePeersAndSharedTestEntities (5 s) against live HTTP/WebSocket and PostgreSQL asserts authenticated Silver 0 on entry, 11 after combined kill (7 test EXP), hidden/empty on leave, 11 on re-entry. Existing NPC/combat and same-ID pickup/equip/unequip assertions retained. CI screenshot artifacts NPC 15038995626, combat 15038281471, items 15039275332; not independently visually reviewed.
- Capability-gated readSilver only, serialized refresh on entry and confirmed defeat, clear on leave/disconnect; unsafe JS integer values fail closed. No optimistic credit, new Economy owner, schema, dependencies, production rates or imported assets. Reviewed full PR diff: no added credentials or third-party code.
- Ambaroski isolated Windows Release build PASS exit 0, 0 errors/warnings; changed BrowserLoginHost.cs blob 356de203d145401899e1f94701623069c4cb859c matched remote. No new physical Windows Chrome run, full source snapshot audit, OS process restart, native client test or owner instance upgrade.
- Next exact bounded task: expose the already-tested synthetic skill in existing browser monster controls and verify accepted/denied use in real Chrome; Warehouse/Trade UI follows. Original native client remains separately blocked.

## GMTest browser item lifecycle UI — CHROME TESTED / MERGED (2026-11-25)
- PR #40 source `0bfa64208395fcf3b2e5ea4546d018b7d54d94fb`, merge `662bc8029cfb8c4e040ee25dc5d5a77dd5451235`; CI 45645732019/job 139316124518 PASS (35+11+3+8 tests). Existing TwoAuthenticatedBrowserSessionsSeeActivePeersAndSharedTestEntities test (13 s) executes actual Chrome UI probe against live HTTP/WebSocket host and PostgreSQL; existing NPC and combat checks retained. New item screenshot artifact gmtest-item-equipment-proof ID 15036284590, ZIP 87826 bytes, successfully uploaded. Screenshot captured by test, not independently visually reviewed. 
- Existing BrowserLoginHost adds capability-gated ground list, pickup, inventory, equip/unequip and refresh controls; server-confirmed ID/revision, serialized reads and clear on leave/disconnect. Real Chrome clicks kill, pickup same ID (ground removed), equip same ID (inventory removed), leave/re-enter with equipment still present, unequip same ID, refresh inventory and leave. Server uses unchanged Items owner and durable PostgreSQL readback, synthetic token and map; no new gameplay owner, schema, production balance or imported assets.
- Ambaroski Windows Release build exit 0, 0 errors/warnings; changed BrowserLoginHost.cs Git blob d21183f4e2bf1683240a99429d050e36910408c7 matched remote source. Owner HTTP 200; not restarted. No new physical Windows browser run, full OS process restart, original native client or production equipment validation. Browser screenshot is a CI artifact with retention limits. No full snapshot hash audit.
- Next bounded task: expose and test existing Silver, synthetic skill, Warehouse and Trade actions in the browser with the same server owners and authoritative readback (no production economy or Reborn mutation).

## GMTest Silver, Skills, Warehouse/Trade and Reborn eligibility — TESTED / MERGED (2026-11-25)
- PR #39 source `dc1d2ddc47fbdf75da8042e33ca141a313b35250`, merge `4a507187112872320ff3f43b29ad798e3b963b44`; final CI 45644726295/job 139312517209 PASS (35+11+3+8 tests). Earlier CI 45644544136 PASS (34+11+3+8). New real PostgreSQL tests SilverCreditSharesKillTransactionAndIsIdempotent, WarehouseAndTradePreserveOriginRejectFullCapacityAndSerializeAcceptance, SilverSkillWarehouseTradeAndRebornUseAuthenticatedNetworkAndDurableState. Windows Release build on Ambaroski exit 0, 0 errors/warnings; all eight changed C# blobs matched Git, owner HTTP 200. No added dependency, copied legacy code/assets or credential in diff.
- Silver: reference Albetros Objects/Monster.cs 198–219 (SHA256 0f1692e3e7e4a30a928c6b195f2018205ace8fe75aa9246d0793d825b76f1c05). Logical Economy/CurrencyLedger owner implemented as PostgresSilverLedger inside existing persistence assembly, migration 7; immutable credits keyed by kill grant, derived balance, optional explicit GMTest kill Silver with EXP/loot in one transaction. Invalid credit rolls all rewards back, concurrent replay returns same result, conflicting amount denied; no production rate, spending, ground Silver pickup or CP.
- Skills: reviewed Albetros Handlers/Old Attack/Magic.cs range/target behavior (SHA256 d0cad86f1130d8ced39d331fb162a54cce0a5b06cf12510947f8dfaaeb0f6180). One opt-in synthetic skill uses existing World/Combat hit path and monotonic process-local per-character cooldown; rejected distant/early casts; no mana, learned spells, class formulas or production skill catalogue.
- Warehouse/Trade: Albetros Structures/Warehouse.cs (SHA256 fe40b46eae013f8e8cfbef778dd1a44a70f8c409ce5d0c6b04f62cd21509566) and Handlers/Items/Trade.cs (SHA256 e08bc58f8ef3b8d4143c90491526bbf8772de83e5df21e386a6ecb73d040757c) used as behavior references. Existing Items owner migration 8 retains original grant recipient separately from current owner; same row/UUID, exclusive ground/inventory/equipment/warehouse location, capacity, revision and move receipt. Test Guide proximity for deposit/withdraw; nearby current living participants for one free test-token offer/accept, sender cancel, pending offer replay, accepted receipt replay, full-slot rejection and sorted character locks. Eight concurrent accepts settle one transfer, original grant replay preserves identity. No production bind/trade price, barter, Silver transfer, expiry/escrow, account-wide warehouse, swap or full item kernel; pending offer can become stale and needs sender cancellation.
- Reborn: Characters migration 9 persists bounded count (0–2), authenticated server readback uses existing RebornPolicy, all six class choices including Ninja, rejects forged level/count and invalid class; Water 110 threshold, other 120, second 130 via existing policy, count-two refusal. Eligible Water fixture verified all six read-only plans without mutation. Test-only seeded levels/counts are not gameplay progression. PROJECT_SPEC explicitly prohibits reset mutation until approved; no rebirth effects or reset rules imported.
- Network test: real loopback HTTP/WebSocket + real PostgreSQL, five separately created in-process BrowserLoginHost instances, two authenticated clients each, synthetic DMap map 1002. Test kill yields 7 EXP/11 Silver/token; warehouse storage persists across host recreation, withdrawal then recipient consent transfers unchanged UUID, inventory/Silver survive restart of host; eligibility reads persistent fixture. Physical Windows build only, no new physical Windows network or full OS process restart proof, no original native client or graphical UI validation. Owner server not restarted; no full snapshot hash audit.
- Next bounded task: expose the already-tested item pickup/inventory/equip lifecycle in the existing browser GMTest UI and exercise it in real Chrome with durable readback (not a new gameplay owner); original native client remains a separate blocked gate.

## Reuse-first GMTest equipment v1 — TESTED / MERGED (2026-11-25)
- PR #38 runtime `a09a832c814b9472779aaf44278f30dfcad67e56`, integration test `cb0903ad2424a3b02c9c902db4250bcd6ac5c56e`, merge `1a848f4f56db48ef856021add19a58713b3fbf6b`. CI 45643138452/job 139306864232 PASS (32+11+3+8 tests), including EquipmentWebSocketPreservesV5ItemAcrossHostRestarts (4 s) and EquipmentMovesAreExclusiveRevisionFencedAndDurable (285 ms). Previous Windows Release build 0 warnings/errors and five changed C# Git blob matches retained; no runtime edits since that build. No added dependencies, legacy code/assets or secrets in the diff.
- Reviewed Albetros Packet/PacketHandler.cs 659–703 (SHA256 930d8032d8e7e91c321aa1eb0fd92b8873030da6ab05a391c63b1ac31ccd1aa9), Structures/Equipment.cs 341–385 (SHA256 b91dd060f8743f5af9167e6eee25b0dd31569ade82dafcf4a666083c92606d37). Independently adapted alive/ownership/slot/space behavior. Items migration 6 retains previous checksums, same item row/UUID, exclusive location, one synthetic TestAccessory slot, per-item revision and durable move receipt; explicit GMTest flag and capacity, no stats or swaps.
- Authorized CI integration created a fresh isolated schema with exact historical v4/v5 SQL/checksums and a previously picked item, then opened the current Items store and verified migration 6. Two authenticated HTTP/WebSocket sessions per phase; three separately started/disposed BrowserLoginHost instances with fresh World, handoff and stores against the same schema. Original item ID preserved; equip, unequip, second monster drop/pickup, full inventory and occupied slot denial, foreign/ground-item/stale revision/stale lease denial, replay, two durable move receipts, both equipment and inventory location survive host recreation. Test-only capacity changed from 1 to 2 between phases to allow unequip. All tests passed. CI schema is disposable; no downgrade or deletion of other data.
- Limits: prior physical Windows equipment network probe was blocked before execution; this successful CI test uses actual sockets and PostgreSQL but an in-process host lifecycle and synthetic map fixture, NOT a full OS process restart or original native client test. Host restart integration gate satisfied; merged on that basis. No production item catalogue, class compatibility, stat effect, swaps or full kernel. Owner server was not restarted; previous verified HTTP 200. No full snapshot hash audit.
- Next bounded reuse-first task: inspect legacy Silver/currency award behavior and implement a durable server-authoritative GMTest currency ledger using explicit fixture values, one owner, and transactional reward/replay tests; no production rates.

## Combined GMTest kill reward — TESTED / MERGED (2026-11-25)
- PR #37 source `67cfa8f8995c176ca18c3929b4eb7e585d2329c5`, merge `94222cfe983e5c7f7f2b583b601c6cfc6d3b5dae`; CI 45641223789/job 139300074917 PASS (30+11+3+8 tests), including real PostgreSQL combined receipt concurrency, rollback and replay. Reused already verified Characters and Items behavior, no new legacy source/assets, schema or production values. Both owners retain their mutation SQL; Items coordinates one shared PostgreSQL transaction with matching grant identity. Partial/conflicting receipt fails closed. World reserves recipient and coordinates, returns both rewards only on settlement. Existing explicit fixture flags enable combined mode.
- Physical Ambaroski Windows Release build 0 warnings/errors; six changed C# files matched Git blobs. Isolated PostgreSQL/C# server, two independent HTTP/WebSocket sessions, map 1002. A test-only PostgreSQL trigger rejected item insertion after EXP update: both receipts and level/EXP changes rolled back, monster HP remained 1, other recipient denied; removing the trigger permitted retry by reserved killer. Two kills with 160 test EXP each and 120/180 thresholds produced L2/40 then L3/20, two paired receipts; same-ID pickup, second item preserved on ground at full one-slot inventory. Restart preserved progression and locations; observer L1/0. Probe exit 0, test processes stopped, owner HTTP 200. Exact probe and evidence archived.
- Limits: single GMTest monster, explicit fixture values, synchronous DB work under World lock; monster incarnation and pending recipient are process-local (not crash-atomic with durable rewards), failed recipient departure can stall settlement. No production curve/catalogue/drop rate, equipment or full item kernel, separate visual inventory test or original native client proof. No full source snapshot hash audit. Active owner server was not restarted.
- Next bounded reuse-first task: verify existing legacy equipment behavior and current catalogue/transaction policy; implement one atomic inventory-to-equipment and back fixture with preserved identity, slot/ownership restrictions and real database/network tests. No production stats or unapproved item definitions.

## Reuse-first GMTest pickup and inventory v1 — TESTED / MERGED (2026-11-25)
- PR #36 source `dfaf4e83b0bd993d76e52d20ddd3442f36b11932`, tightened nullable location constraint `d9cf8f45f5d2c74378a0ed85c459b9454221d0df`, merge `6cc7b11d36cf000c977474a7d8d986eff44727be`; CI 45640458118/job 139297305071 PASS (29+11+3+8 tests), including real PostgreSQL concurrent distinct-item allocation, same-item replay, owner isolation and reopen.
- Reviewed Albetros 1.1 Packet/PacketHandler.cs lines 1377–1423 (SHA256 930D8032D8E7E91C321AA1EB0FD92B8873030DA6AB05A391C63B1AC31CCD1AA9): reservation, proximity, capacity, ground removal and inventory insertion. Behavior adapted, no legacy code/assets, 40-slot rule, expiry or currency copied. Existing Items owner checksum migration 5 preserves migration 4 and item UUID/row. Exclusive logical location uses nullable slot and pickup timestamp; character lock serializes allocation, unique slot constraint, one-way item-ID replay returns same durable slot. Explicit `CLASSIC_EVOLUTION_GMTEST_INVENTORY_SLOTS` 1–16 test slots requires drop mode; World validates current living lease, proximity and elevation for new pickup. Readback is authenticated, no client-controlled owner, slot or position.
- Ambaroski Windows Release build 0 warnings/errors; five changed C# files matched Git blobs. Isolated PostgreSQL, two HTTP/WebSocket clients, three processes: migration 4→5 retained original ground item, distant/foreign pickup denied, same ID moved to slot 0, peer ground readback removed it, replay idempotent, full one-slot inventory preserved second ground item, stale lease denied, restart preserved both locations and replay. Two items total, one inventory and one ground; owner HTTP 200, test processes stopped, owner instance unchanged.
- Limits: fixture-only one-way pickup, no move/equip/consume/trade/expiration or full item kernel, no capacity reduction policy; picked row retains original ground coordinates as provenance. No graphical inventory or native-client test. Combined EXP/loot remains disabled; synchronous DB settlement under World lock, no crash-atomic monster state. No full source snapshot hash audit.
- Next bounded task: combined EXP/level and item-drop settlement in one transaction through existing Characters and Items owners, with replay/rollback tests, explicit GMTest values only.

## Reuse-first GMTest ground drop v1 — TESTED / MERGED (2026-11-25)
- PR #35 runtime source `86588634fbce65ed89a7dd4d403caaee02010943`, test commit `e830f4c18dda9017b5bf972fb621b97fcba2c589`, merge `bcb7ae1aee46fba807684c1ae0c04b7517bd56e0`; CI 45639486520/job 139293824311 PASS (28+11+3+8 tests), including concurrent real PostgreSQL drop grant replay/reopen and lethal-only World retry/recipient fencing.
- Reviewed Albetros 1.1 Objects/Monster.cs lines 137–155 and 273–288 (SHA256 0f1692e3e7e4a30a928c6b195f2018205ace8fe75aa9246d0793d825b76f1c05): death-triggered ground creation, valid map location and killer reservation. No legacy code, assets or rates copied. Single new item materialization adapter ClassicEvolution.Items.Postgres, with contracts in Gameplay.Items; checksum migration 4, globally unique item UUIDv7, realm/grant uniqueness, character FK, map/coordinates and creation timestamp, transactionally deduplicated grant. World determines recipient/coordinates; clients cannot choose them. Explicit `CLASSIC_EVOLUTION_GMTEST_DROP_TOKEN=1` enables one synthetic GMTest Loot Token on lethal hit; authenticated bounded ground-list readback exposes reservation boolean, no account identifier.
- Ambaroski Windows locked restore/Release build 0 warnings/errors; five changed C# files match Git blobs. Isolated PostgreSQL and two HTTP/WebSocket clients, two server processes; two kills produce 2 items/2 unique IDs/2 unique grants, no nonlethal/duplicate/stale/forged reward, coordinates (430,382), other player sees drop but not reserved for them; both reservations survive restart. Owner HTTP 200, test processes stopped, owner instance unchanged.
- Limits: explicitly separate loot-only fixture, EXP/level settlement cannot be enabled simultaneously until combined atomic reward design; no pickup or inventory mutation, production catalogue/rates, expiration, full item kernel or original-client protocol. Ground listing is bounded to 16 most recent visible items; no separate graphical drop test. Synchronous DB settlement under World lock can stall reserved lethal hit when unavailable; no durable monster death state. No full snapshot hash audit. Next bounded task: atomic ground-to-inventory pickup preserving item ID/ownership through the same Items owner; no production capacity rule.
 
## Reuse-first GMTest level progression — TESTED / MERGED (2026-11-25)
- PR #34 source `a606bf0f9d78fe9ce7da6e51eab1f44894cca620`, merge `8a64b6b82e83e7cf1ef081836fc889db9c74ad2e`; CI 45638576294/job 139290598762 PASS (26+11+3+8 tests), including real PostgreSQL threshold crossing, concurrent receipt retry, multi-level award, missing threshold retention and reopen persistence.
- Reviewed Albetros Player.GainExp and actual `sql/FullBackup.sql` levexp table (SHA256 a33b6cf29ee566f5f8bd3742c14a56b73cc6f0016fe66d9a9924c940e9e3b542; lines 40709–40726, User sort 0, level 1=120, level 2=180). Reference only, no copied source or complete legacy curve. Explicit opt-in `CLASSIC_EVOLUTION_GMTEST_LEVEL_THRESHOLDS` (1–8 positive test thresholds, requires kill EXP); existing Characters owner serializes row update and consumes thresholds in the same receipt transaction, preserves remainder and deduplicates grants. No schema change; absence of another threshold retains EXP and does not define production cap.
- Ambaroski Windows Release build 0 warnings/errors; four changed source blobs match Git. Isolated PostgreSQL, two HTTP/WebSocket clients, three server processes. Test thresholds 120/180 and kill reward 110: states L1/110, L2/100, L3/30; forged amount/level/recipient ignored, stale/duplicate hits denied, three receipts total 330; restart L3/30 and observer L1/0. All test processes stopped, owner HTTP 200, owner instance unchanged.
- Limits: test thresholds only, no approved production curve, stat points, class advancement or level-up combat scaling. Inherits synchronous DB settlement under World lock and process-local monster state. Browser label not independently UI-tested; original client wire not verified. No full snapshot hash audit.
- Next bounded reuse-first task: monster item drops through existing item ownership/transaction policy; inspect legacy drop sources, existing item model and approved boundaries first. No unapproved loot table or direct ad hoc item creation.

## Reuse-first durable GMTest monster EXP v1 — TESTED / MERGED (2026-11-25)
- PR #33 source `886f42c60b6ddeef66cd958f88d90ab094e9a3f2`, merge `247b9a4a7339ab1201fc67c4f18bf1a0ccb62cd9`; CI 45637909192/job 139288229262 PASS (25+11+3+8 tests), including actual concurrent PostgreSQL receipt/idempotency/reopen and World retry-recipient/respawn-grant tests.
- Reviewed Albetros 1.1 Calculations/Experience.cs lines 62–108 (SHA256 b48e0cc88c20d11bd02256abc6ad2567cfeac78e38f57db37f832fc5b5c9b14b) and Objects/Player.cs lines 1616–1637 (SHA256 cea096daa59ec4438bc6336b01eca979f09700eddeb01f4b9df5ea8a443d367e). Independently adapted separate kill reward and character accumulation; no legacy source/assets or rates imported. Opt-in `CLASSIC_EVOLUTION_GMTEST_KILL_EXP` 1–100000 test EXP; World selects lethal recipient and unique incarnation grant; Characters owner migration 3 retains migration 2 checksum and atomically commits receipt plus EXP. Duplicate same grant returns durable balance, conflicting recipient/amount denied. Browser readback and EXP label; no level-up curve.
- Ambaroski Windows Release build 0 warnings/errors; all four changed source files match Git blobs. Isolated PostgreSQL database, two HTTP/WebSocket clients, three server processes: old v2 creates characters, new v3 preserves IDs/defaults, two monster kills yield 7+7 EXP, nonlethal/duplicate/stale target produce no award, client-supplied amount/recipient ignored, second character 0 EXP, two receipts sum 14, restart preserves 14/0 and level 1. Test processes stopped, owner HTTP 200 and owner instance unchanged.
- Limits: explicit synthetic test reward; no approved leveling curve, damage-based EXP, team/bonus distribution or production economy. Synchronous database settlement under World lock is bounded GMTest-only, not a scalable design. Failed/ambiguous settlement reserves the recipient and denies lethal hit until that recipient retries; may stall if recipient leaves. Monster/death state remains process-local; restart creates a new fixture incarnation, not crash-atomic world recovery. Browser label not separately UI-tested; original native client remains unverified.
- Next bounded task: inspect legacy level-experience tables and existing progression policy, verify data provenance/compatibility, then implement test-only threshold crossing with durable level and remaining EXP in the existing Characters transaction (no unapproved production curve).

## Reuse-first GMTest monster chase v1 — TESTED / MERGED (2026-11-25)
- PR #32 runtime source `8e32d8885e57bb08355058143c0cb117e8a751d0`, corrected test fixture `31eda02d299828fcec83a3d4b88d03134d56b80f`, merge `7b1636a5ff185c733295ad21ebc5dc4313f685ec`. First CI 45636785041 failed because blocked test tile was inside validated portal neighborhood and existing Chrome NPC probe failed to start. Corrected test obstacle outside portal neighborhood, no runtime change or disabled tests. CI 45637185726/job 139285697225 PASS (23+11+3+8 tests).
- Adapted observed Albetros 1.1 Threads/Monster.cs lines 150–255 targeting and collision-checked chase behavior (SHA256 dfb1ee31c4754829e267f97985227dc7a00d99481101b119390d61b6aa24af69); no direct legacy code/assets or rates imported. Opt-in `CLASSIC_EVOLUTION_GMTEST_MONSTER_CHASE_RADIUS` 2–8 test tiles; existing server clock/World lock, one cardinal move or attack per interval, retained eligible target, bounded path search, home leash, sanctuary, return home and original spawn respawn. Unit fixture verified obstacle detour, home return on target leave, and respawn home.
- Physical Windows Release build 0 errors/warnings, both changed source blobs matched Git before and after test-only fix. Ambaroski isolated PostgreSQL/C# process and two HTTP/WebSocket clients on physical map 1002. Home (430,382), target (428,380); chase (429,382)→(429,381)→(428,381), attack defeated target, return (429,381)→(429,382)→(430,382), safe revive and observer unharmed. Test radius 5, interval 2 seconds; these are not approved production rates. Test process stopped, owner HTTP 200; owner instance unchanged.
- Limits: one GMTest monster; no general monster catalog runtime, population, balancing, advanced movement or visual animation test. No native client proof, durable player HP or full source snapshot hash audit. Unreachable targets may be reconsidered on subsequent ticks. Next bounded task: reuse-first monster EXP reward and durable character progression, using existing Characters owner and legacy reference behavior; explicit test values only, no final economy or leveling curve.

## Reuse-first GMTest player revive v1 — TESTED / MERGED (2026-11-25)
- Owner approved reuse-first work. PR #31 source `54ef16b268f754bb840a820d6f88a7236050438b`, merge `cdf9eaa5e2b3d431c21387d2d957431895d9e955`; CI 45634528572 attempt 2/job 139277544364 PASS (22+11+3+8 tests). Attempt 1 new revive test passed but existing Chrome NPC probe failed to start; rerun passed with no skipped or weakened tests.
- Reviewed Albetros 1.1 `Albetros.Game/Packet/PacketHandler.cs` lines 2424–2487 (SHA256 930d8032d8e7e91c321aa1eb0fd92b8873030da6ab05a391c63b1ac31ccd1aa9) and `Objects/Player.cs` 2019–2043 (SHA256 cea096daa59ec4438bc6336b01eca979f09700eddeb01f4b9df5ea8a443d367e). Independently adapted dead-only elapsed-time/full-health/map-return behavior; no general license grant found, no copied code/assets. Explicit `CLASSIC_EVOLUTION_GMTEST_REVIVE_SECONDS` (1–600 test seconds), monotonic deadline, unique death ID, rotated lease, existing World owner and verified safe entry outside stationary monster range. Optional browser button; no inherited production timing, drops or event rules.
- Windows Release build 0 errors/warnings; all three changed server files matched Git blob hashes. Ambaroski real isolated PostgreSQL/C# process, two HTTP/WebSocket clients, physical map 1002: early/living/foreign/wrong/duplicate revive denied, reconnect preserved death, HP restored to 3, safe return (430,380), peer saw return, movement/combat resumed. Test process stopped, owner HTTP 200, owner instance unchanged. Exact test script archived. HP/death remains process-local; browser Revive button not separately UI-tested; original client protocol remains unverified.
- Next bounded reuse-first task: monster chase/aggro; read Albetros 1.1 `Albetros.Game/Threads/Monster.cs` lines 150–255 (SHA256 dfb1ee31c4754829e267f97985227dc7a00d99481101b119390d61b6aa24af69), adapt target acquisition/invalid target removal and collision-checked movement with test-only parameters and retain a safe revive return. Do not import its unapproved values or source without a reuse grant.

## Server-owned GMTest monster attacks and player HP v1 — TESTED / MERGED (2026-11-25)
- PR #30 source `0037fd80c39abc48eec441d03d182478390e205c`, merge `f08afaa5521d7f4fe926d591dca36656519cd421`; CI 45630279135/job 139261279907 PASS (21+11+3+8 tests including new deterministic cadence/concurrency/death/reentry test). Windows Release build 0 errors/warnings. No third-party code/assets or credentials.
- Explicit `CLASSIC_EVOLUTION_GMTEST_MONSTER_ATTACK_SECONDS` (1–600 test seconds) enables server-owned PeriodicTimer and existing World lock/Gameplay damage application. Stationary monster selects nearest living same-map/same-elevation target within one cardinal tile, at most one hit per configured interval, no catch-up burst. Synthetic HP 3/damage 1 only. Zero HP blocks movement/combat/NPC; process-local HP survives leave/reconnect; 256-character fixture cap. Default behavior unchanged. Optional viewport vitals and English HP label, no native wire changes.
- Ambaroski physical C# process with separate PostgreSQL and two independent HTTP/WebSocket clients on map 1002: 6600 ms with no client commands yielded three server-log attacks HP 2,1,0 before next poll; distant player unchanged, dead player movement/attack denied, reconnected player HP 0, dead monster caused no more attacks and killer HP 3. Test process stopped, owner HTTP 200. Actual probe and log facts archived. No monster pathfinding, production balance, persistent HP, revive, loot, EXP or original Conquer client login claim. Browser HP label not separately UI-tested.
- Next bounded server task: explicit GMTest revive lifecycle with server-selected safe return point and stale/dead command fencing, no final revival rules or production rate assumptions.

## Server-first GMTest monster lifecycle v1 — TESTED / MERGED (2026-11-25)
- Owner clarified actual server development is the priority; both Windows and browser clients may be used as test surfaces. PR #29 source `75f0b3f7d72d5f2d20dc1e5bcb2f92e9d376bff0`, merge `3ddb43f9f0fe8e13ec322ae6d6623b3adf57649d`, CI 45629604314/job 139258915226 PASS (20+11+3+8 targeted tests; new deterministic respawn clock/concurrent snapshot/stale ID fixture PASS). Windows Release build 0 errors/warnings. No new gameplay owner, browser rendering changes, third-party code/assets or credentials.
- Opt-in `CLASSIC_EVOLUTION_GMTEST_RESPAWN_SECONDS` (explicit 1–600 test seconds; no default or approved production rate) restores the existing test monster at first valid world access at/after a monotonic deadline under the existing World lock. Fresh ID per incarnation, full fixture HP, clear response, no stale target reuse. Real Ambaroski isolated C# process, PostgreSQL and two independent Node HTTP/WebSocket sessions on physical map 1002: shared HP 3→2→1→0, no early respawn, ID 2→3 at full HP, stale attack denied, new target accepted, stale lease denied; elapsed measurement 3213 ms with explicit 3s fixture. Probe exit 0; test server stopped, owner HTTP 200. No autonomous tick, production rates, player damage, EXP, loot or native Conquer login claim. Exact script and evidence archived.
- Next bounded server task: server-owned monster attack/target eligibility and player-health lifecycle fixture, with explicitly test-only values and no production balance assumptions.

## Original 5165-era Windows artifact recovery — STATIC TESTED / native launch BLOCKED (2026-11-25)
- Windows-first continuation: recovered historical 5156 installer (515333361 bytes, SHA-1 matches Internet Archive metadata) and eight official-attributed patch archives 5157–5163 and 5165 from TQ Digital Games Archive/Internet Archive, without running any installer/client. Local path `D:\CQ GPT\TwinCityEvidence\Official5165`. Drive 5165 package still not independently accessed or identified. RAR5 prefix 268435456 bytes; expected UnRAR truncated-archive warning, then all eight header and extracted payload CRC32 checks PASS. Full patch collection hash not verified. 5164 not listed between 5163 and 5165; complete update-chain proof remains open.
- Read-only extracted InstallShield CABs and selected files using checksum-verified Scoop Unshield 1.6.2 package (MIT per manifest); no system installation. Extracted 5156 version.dat, Conquer.exe (2841656 bytes, SHA256 `e3a4570314a0e9c06cee62e41662cd745da811cfdc8c28a85fb626920155db5c`), Server.dat and play.exe; patch 5163 contains Server.dat, patch 5165 version.dat reads 5165. All eight patch file listings contain no Conquer.exe replacement. The base Conquer.exe Authenticode returns UnknownError / "A certificate was explicitly revoked by its issuer"; play.exe Valid does not establish Conquer.exe trust. No complete reconstructed 5165 client or native login asserted. No trust bypass, binary modification, installer execution, new server code or browser work. Owner server HTTP 200. Source and exact evidence archived, game files local only.
- Next exact priority: evaluate a different legitimately configurable Windows client artifact with verifiable provenance and trust, including already-approved reserve 5987 if accessible; do not launch either revoked original or unverified third-party binaries. Native protocol selection remains UNDER REVIEW.

## Windows-first native login fallback — TESTED (2026-11-25)
- Owner requested Windows-client priority and approved continued work. Preserve all browser/server progress; pause browser-only visuals and prioritize original-client login. Exact 5517 remains BLOCKED (revoked signer, signed external endpoint, missing physical handshake); read-only recursive check on Ambaroski found just the already-attested Conquer.exe. Drive folder CQ GPT contains two 5165 archives (318091319 bytes each) and the modified 5987 reserve (984240391 bytes). Authenticated streaming 5165 fetch rejected at 268435456-byte connector cap; ordinary unauthenticated PC download returned 404. No bypass, modification or unknown executable launch. Original-client final selection remains UNDER REVIEW.
- To avoid idle work, a narrowly scoped fresh WinForms Windows login fallback in tools/ClassicEvolution.WindowsLogin reuses the existing loopback HTTP login, WebSocket Handoff and character-list contract; no webview, server duplication, new database or native 5517 protocol claim. It is an independent diagnostic tool, not final client selection, not added to the server solution. No external package dependencies or third-party assets. All UI English. Restricts destination to 127.0.0.1, no proxy or redirect, masked password cleared on submit.
- **REAL WINDOWS / DATABASE / NETWORK TEST:** portable .NET 10.0.404 Release build 0 errors/warnings; actual WinForms event loop and button PerformClick test on Ambaroski, separate database and server built from previous verified source 9410303adb97323ca280d01380cf1f7be0da498f. Invalid password rejected; valid login, handoff accepted, character list returned, password cleared, disconnect PASS. Client exit 0, isolated server stopped, owner HTTP 200, no browser client used. Evidence and exact test harness archived; credentials and binaries local only.
- **LIMITS:** native Windows executable login prototype only; no original Conquer.exe login, character create/select UI, world rendering, native 5517/5165 wire, production or final client decision. No screenshot/interactive owner verification. Next exact priority: obtain accessible original 5165 client files via authorized Drive/PC path and perform read-only version, signer and endpoint gate; fallback remains a tested tool, not replacement for original.
 
## GMTest Pheasant bounded response v1 — TESTED / MERGED (2026-11-25)
- PR #28 corrected source `9410303adb97323ca280d01380cf1f7be0da498f`, merge `5811ff50617c688e29cfd1fb35a9687070ce803c`. CI 45626454441/job 139247831201 PASS, 19+11+3+8 tests including new response unit fixture, Release build 0 warnings/errors. First CI failed baseline entity field-count regression; fixed by omitting absent response field, not weakening tests.
- **REAL WINDOWS TEST:** Ambaroski isolated server and separate PostgreSQL database, two Chrome 158.0.8127.37 profiles, physical map 1002. Shared HP 3→2→1→0, both clients saw server-owned response sequences 1/2 and authoritative target coordinates, invalid/ lethal attacks emitted no response. Actual Canvas frame counts A 18/20, B 20/20, varying pixel hashes. Exit 0; test server stopped, owner PID 23812 still HTTP 200; test databases retained. First physical probe failed due to separate test-account password handling; corrected harness and retested. PowerShell script policy blocked execution; no policy change; normal Node harness ran instead. Exact local script bytes archived with evidence; screenshot remains local. No credentials or game assets committed.
- **LIMITS:** procedural lunge/bob of fixed verified model only, not original C3 attack animation or player damage. No autonomous monster AI, loot, respawn, production cadence/balance, native client or public deployment. Latest cue can coalesce between polls. Owner server remains on earlier build. Next proposed exact action: verify original Pheasant C3 attack motion and local atlas, replacing procedural cue only; no production gameplay tuning.

## GMTest Pheasant bounded response v1 — IMPLEMENTED / validation pending (2026-11-25)
- Explicit `CLASSIC_EVOLUTION_GMTEST_PHEASANT_RESPONSE=1` requires existing verified Pheasant preview and combat. Existing world lock emits a bounded shared response sequence and authoritative target coordinates only for nonlethal valid hits; lethal/invalid hits cannot emit one. Browser projects a temporary procedural lunge/bob on the already verified model; initial snapshots do not replay historical cues. No original C3 attack motion, player damage, AI, loot, respawn, production cadence or balance claim. Targeted unit coverage added. Windows Release build for a9f186dd passed (0 warnings/errors). CI run 45625994474 failed one existing entity-shape assertion (7 expected properties, 8 actual); preserve the original wire shape when a response is absent. Corrected validation and physical test pending.

## GMTest Pheasant model preview v1 — TESTED / MERGED (2026-11-25)
- PR #27 source `a23ac19c3f02b0595ce2afc27b41348b3a64f9b5`, merge `324ff7c2ce73516b0a11ff0dc8731c67fd57c9e3`; CI run 45623724273/job 139238303415 PASS. Windows physical snapshot 75/75 selected source hashes; Release server build 0 errors/warnings.
- Original local 5517 model 104 mapped by 3dobj/3dtexture/3dmotion INI entries. Mesh 420 vertices/544 triangles, DDS 128x128 DXT3, XKEY idle motion 57 bones/31 frames. Initial ZKEY-only parser rejected XKEY; implemented first compact matrix key using pinned Preservation-CO-Client format reference (Apache-2.0, 090541d10d8a7d001fe804dd1c23325c344f861d, crates/sandbox-data/src/c3/motion.rs); no legacy code or art copied. Original local raster of idle frame, visually inspected actual Pheasant. 128x160 PNG SHA256 `cea4c99eb6aa87a369073ef1c436bf061f99e3d12ab5725972c9cfcefdc32c9e`.
- **REAL PHYSICAL TEST:** separate C# process and database, two Chrome 158.0.8127.37 profiles, physical map 1002, spawn (430,380), collision-selected Pheasant (Test) at (430,382). Both actual canvases matched 607/652 fully opaque expected model pixels (remaining overlap/labels). Distant NPC/attack rejection, NPC dialogue, 20 walk frames, shared HP 3→2→1→0, defeated target disabled both clients, peer leave, exit 0. Actual screenshot visually inspected; real local WebM 496646 bytes SHA256 `23413b970e12052f2dbfd6e93548c6529d72e3226e42013be18e369ee3a0e8f0`. Owner server untouched and HTTP 200 after test. Exact scripts and evidence archived; artwork and video local only.
- **LIMITS:** Reference Pheasant appearance only, same existing test monster identity/HP/damage and near-entry collision-valid position; not the Reduxon reference rectangle (outside current terrain crop) or approved production spawn. Fixed 2D pose, no monster walking/attack animation, AI/loot/respawn, native client or public deployment. Test database retained; no wipes. Owner running process remains previous verified build; new preview not live there until deliberate restart. Next proposed task: opt-in server-owned Pheasant attack animation and bounded monster response fixture, requiring approval; no invented production damage formula.

## GMTest Pheasant model preview v1 — IMPLEMENTED / validation pending (2026-11-25)
- Local 5517 model 104 mesh, DDS and first XKEY idle frame decoded; 420 vertices, 544 triangles, 57 bones, 31 stored frames. Opt-in hash-pinned PNG uses existing collision-selected test monster and combat owner; name Pheasant (Test), unchanged synthetic HP/damage. Reference model only, not canonical spawn rectangle or production monster stats; fixed pose, no animation/AI/loot/respawn. No derived art committed. Real physical-map Chrome test pending.

## Physical Twin City NPC and Monster Combat — REAL WINDOWS / CHROME TEST PASS (2026-11-25)
- Owner authorized direct automated testing on Ambaroski. Current source `e0e0275e07ec6e9c55f7a1d23dc2b455e51882ac` (remote documentation HEAD `bc73cb87085d29536a28cfd24fa222ea3c0bce5f` at test start). Existing verified Release binaries and physical 5517 map/terrain/character/animation assets. Separate GMTest server and separate test database in the running private PostgreSQL cluster; two disposable accounts generated by existing process probe. Owner server and account untouched; test child stopped, owner PID 23812 still listening only on loopback and /login HTTP 200. Exit 0.
- Two real Chrome 158.0.8127.37 profiles logged in, created and selected characters, entered map 1002 at (430,380); collision-selected Test Guide (432,380) and Test Monster (430,382). Actual mouse clicks verified distant NPC and attack rejection, approach, English dialogue and close, alternating hits with both clients observing HP 3→2→1→0, defeated target disabled both clients, 20/20 self walk frame indices, peer leave. Actual UI screenshot of defeated target visually inspected. Local-only actual Chrome canvas WebM (520461 bytes) and four UI screenshots retained on Ambaroski. Exact test script and evidence archived; no game art, credentials or third-party files committed.
- LIMITS: synthetic NPC/monster markers and HP/damage fixture, not canonical models or balance. No AI, rewards, respawn, native client, real owner manual gameplay or public deployment. Test database retained, no wipes; owner server remains running. Next proposed bounded task: verified reference Pheasant spawn with original local C3 model and physical map collision evidence, requires owner approval.

## LIVE Owner GMTest — RUNNING / local launch verified (2026-11-25)
- Owner explicitly approved interactive GMTest on Ambaroski. Current remote source `e0e0275e07ec6e9c55f7a1d23dc2b455e51882ac` copied into isolated Windows snapshot, 75/75 selected SHA256 source/config hashes match; Release server build 0 errors/warnings. Local Git CLI unavailable; remote API source verified. Existing owner seed tool provisioned a random disposable account in a separate database within private PostgreSQL cluster; credentials kept only in local note, not logged or committed.
- Actual local process startup PASS: login HTTP 200, terrain/idle/walk asset routes HTTP 200 (1925939/5852/73384 bytes), all three listeners verified loopback only (18080 browser, 15180 transport, 15432 PostgreSQL). Chrome and Notepad window titles confirmed in interactive Windows session 1. Test NPC/entities and combat opt-ins enabled; original catalogue remains reference-only. Manual owner gameplay not yet confirmed; physical-map NPC/combat actions not yet validated in this session.
- Windows PowerShell execution policy Restricted prevented prior .ps1 launcher; no policy change or bypass. Started executables directly instead. Session deliberately left running for owner; manual shutdown required, no automatic expiry. Main/public deployment remains inactive. No assets or credentials committed. Evidence `docs/verification/gmtest-owner-live-2026-11-25.json`.

## Legacy Monster Catalogue Reference Import v1 — TESTED / MERGED (2026-11-25)
- PR #26 source `8a72280670def3b2c8cd2481755c690419767ec3`, merge `224138926d5b8b106e4f14a753622245c5cd0c1b`, CI run 45614515275/job 139206330971 PASS. Five importer unit tests and 40 existing targeted regression tests including real PostgreSQL/Chrome passed; build 0 errors/warnings. Actual source parser result 405 types, 1250 spawns, 85 map-1002 spawns, 1 inactive reference row. No original SQL, third-party files or credentials in diff. Source rights remain unverified; importer is reference-only, not a runtime spawn loader.
- Actual Drive 5017 `map/map/newplain.DMap` bytes 6577748 SHA256 `68a19eefb77933cc82cec52ca83ebc4fff08c9acf5a8852c8744c594e7ffe121`; header 1004, 972x972, independent static check of 972 row checksums PASS. Reduxon Pheasant type ID 1/model 104, source spawn ID 1 on map 1002 rectangle x377..392 y451..466: 252/256 base-accessible tiles, elevation 0. Cross-version reference only; scene overlays and 5517 geometry not verified for this rectangle. No live spawn, production monster stats or rewards activated. Next proposed task: one opt-in reference Pheasant in existing World/Combat on a verified physical map, with a collision-valid spawn and two-client proof; require separate approval. Ambaroski offline; 5165 archive exceeds Drive connector cap.

## Legacy Monster Catalogue Reference Import v1 — IMPLEMENTED / real-source static PASS / CI pending (2026-11-25)
- Drive 5017.7z retrieved (262225748 bytes SHA256 a2815cc521cfd789f7a59943da3a4ae780b2b77cfe2d5af15451ae74e5ec6fef); version.dat=5017, 5794 archive entries scanned, selected files extracted without executing client. 503 NPC type sections and 73 monster model path records; Monster.dat is not plaintext. 5165 Drive archive exceeds connector limit. No client assets uploaded or decrypted.
- Actual public Reduxon 5065-family SQL at pinned `84d54ee754ca1449b72c5ac330b193000ee03bda` parsed by the same new read-only importer: 405 monster types, 1250 spawn rows, 85 map-1002 rows, 1 inactive reference row(s). Strict schema/identity/join/bounds validation; output reference-only, never executes SQL or imports accounts. Fork declares MIT but upstream Redux grant not established; no raw source/data copied to repository. This is reference data, not verified 5165 or approved production stats. Actual World spawn activation and physical map collision validation remain pending. User-approved task bounded to catalogue import; no duplicate World/Combat owner.

## GMTest Monster Combat v1 — TESTED / MERGED (2026-11-25)
- PR #25 source `5ce6288a10b0b1879e5a31d663fcce84cb7a956d`, merge `ce2392ce142a66fd46445037b56dcb92433f4edc`, CI run 45609267853/job 139188230955 success. Real PostgreSQL, two authenticated WebSockets and actual headless Chrome confirmed shared HP, rejection of invalid/distant attacks, three accepted test hits, defeated state and rejection of further hits. Concurrent-hit fixture confirms exactly one defeat. Screenshot artifact 15017998778 (ZIP digest sha256:a8a11a8a6525773cf1a7e730c09f445950f6088f66780782b3fb29d86b0853ed). First build failed on xUnit2031 test assertion analyzer; corrected, no production combat change. Prior diff review found no suspicious added credential lines or copied assets.
- **LIMITS:** opt-in synthetic monster HP 3 / precomputed damage 1, no production balance, rewards, respawn or AI. Synthetic map, no physical Windows validation. Existing source inventories available in GitHub, raw legacy source integration blocked pending accessible source and verified reuse rights. Ambaroski offline at checkpoint. Next proposed task: bounded legacy monster catalogue/spawn integration, using existing World owner and independently tested data mapping after verifying accessible source and rights. Requires owner approval; no duplicate engine.

## GMTest Monster Combat v1 — IMPLEMENTED / CI pending (2026-11-25)
- Opt-in `CLASSIC_EVOLUTION_GMTEST_TEST_COMBAT=1` plus existing test entities; uses current World entity lock and existing Gameplay DamageApplication. Synthetic HP 3 and precomputed hit 1 solely exercise targeting/HP/death, not approved balance. No client damage or position accepted, no negative HP, duplicate death, player damage, AI, rewards, respawn or production combat. Browser attack control, shared HP and defeated state. Two real PostgreSQL/WebSocket sessions, concurrent-hit unit fixture and actual Chrome UI proof pending CI. Original legacy code and assets not copied.

## GMTest NPC Interaction v1 — TESTED / MERGED (2026-11-25)
- PR #24 source `3c391527cee6459bc6ab3b3a3751d9ba5725df92`, merge `15c758ec821a45835ad34a78c3faf5d8041b0ebe`, CI run 45608528624/job 139185651979 success. Release build 0 warnings/errors, 17/17 BrowserLoginHttpTests and 22/22 targeted regressions. Real PostgreSQL and two WebSocket sessions confirmed authoritative target/distance and lease validation; actual headless Chrome clicked the NPC, rejected remote interaction, moved adjacent, opened English dialogue, closed it, used Talk button, moved away and left World. Screenshot artifact 15018088059 (ZIP digest sha256:56f847f7aa1786a5a43be43d9890e5aea50ba84f0b237315da65f7db2184cb4e). Initial browser harness syntax failure fixed; no production security weakening.
- **LIMITS:** synthetic collision floor, test NPC dialogue only, adjacency is test-specific. No original content imported, no Windows/physical asset test, owner LIVE GMTest still blocked. Next bounded priority: test-only monster attack using existing DamageApplication policy, server-confirmed targeting/HP/death, no unapproved class formula or rewards.

## GMTest NPC Interaction v1 — IMPLEMENTED / CI pending (2026-11-25)
- Existing World owner resolves read-only test NPC dialogue under its existing lease lock using authoritative current map, target kind and position. Same tile or one cardinal step and equal elevation are test-only eligibility constraints, not approved production NPC range. No scripts, quests, Guide AI, inventory, economy or gameplay mutations. ImpulseBase5165 NPC request/reply and dialogue inventory is reference evidence only; raw legacy code and canonical dialogue not integrated.
- CI also runs the served UI in actual headless Chrome on a synthetic collision map, with a real PostgreSQL account, real mouse clicks and a screenshot artifact. No proprietary assets required. Windows/physical-map validation remains separate.
- Existing Browser host supports `interactNpc` with numeric entity ID, explicit denial and English dialogue. Canvas clicks and accessible Talk button; closes on movement/leave/disconnect. Tests extend existing real PostgreSQL two-session flow (before entry, out-of-range/spoofed position or character, valid response, wrong type/unknown ID/malformed ID, after leave) plus unit fencing and opt-in. Actual browser rendering pending PC availability.

## GMTest NPC & Monster World Presence v1 — TESTED / MERGED (2026-11-25)
- PR #23 implementation `c663db1a70d4f40740e3addb00e550a6974c25de`, merge `7a6e95c16c2ed972a09e344a1e62926a97f0011f`, CI run 45607490030/job 139182029905 success. Locked restore and Release build PASS (0 warnings/errors), BrowserLoginHttpTests 16/16 PASS, remaining targeted regression groups 11/11, 3/3, 8/8 PASS. Real PostgreSQL and two authenticated WebSockets received identical NPC/monster identities and positions; entity-specific unit tests verified opt-in, blocked-tile avoidance, stale lease and out-of-viewport exclusion. Initial CI failure 45607399379 was a test fixture conflicting with existing portal validation; corrected test without weakening production checks. Diff reviewed for credentials and third-party material, no suspicious added lines or copied files.
- **LIMITS:** Original source inventory informed the structure, but no raw legacy implementation or canonical NPC data was integrated; rights unverified. Two synthetic static GMTest fixtures only, disabled by default. Browser UI implemented, actual browser rendering and physical map verification NOT TESTED while owner PC offline. No NPC dialogue, monster AI, combat, spawn timers, rewards or gameplay formula changes. LIVE owner GMTest remains blocked. Next proposed bounded task: NPC interaction (server-validated target and English test dialogue), requires owner approval.
- Evidence `docs/verification/gmtest-npc-monster-presence-2026-11-25.json`.

## GMTest NPC & Monster World Presence v1 — IMPLEMENTED / CI pending (2026-11-25)
- Existing World owner now supports opt-in static NPC and monster test records with distinct identities, map, collision-validated positions and bounded visibility. Source reference: ImpulseBase5165 inventory Npcs.txt, INpc.cs, NpcSpawn.cs and NPC request/reply; existing Korolos/Impulse system inventory and Source Family A spawn-loading design. Raw legacy source unavailable on offline PC, no license grant established; no copied code, content, or protocol. Fixture names/positions are original test-only, not canonical spawn data. `CLASSIC_EVOLUTION_GMTEST_TEST_ENTITIES=1` opts in on the verified Twin City GMTest; disabled by default. Browser displays labeled entities in terrain and collision views, no interactions, AI, combat, occupancy or rates.
- Added real PostgreSQL/two-WebSocket shared-entity assertions, opt-in and blocked tile/lease tests, viewport exclusion fixture. Actual browser and physical map test pending PC availability. LIVE owner GMTest remains separately blocked.

## GMTest Character Walking Animation v1 — TESTED / MERGED (2026-11-25)
- PR #22 source `9656dd36d46554035aa65cb565fbacceaf07d06d`, CI run 45545575392/job 138974247898 success; merge `35807d21b308e71437dee226ebf834b5d97ce695`. Windows snapshot 75/75 selected source hashes, server/probe Release build 0 errors and warnings.
- **REAL BROWSER TEST:** Original 5517 C3 walk action 110, 20 distinct 128x160 rendered frames; 640x640 local atlas. Two independent Chrome 158.0.8127.37 profiles, real private PostgreSQL and GMTest World server, both observed all 20 walking frame indices; actual Canvas pixel hashes varied (292 A/124 B), peer-only animation, idle and leave cleanup PASS. Final process exit 0 and private DB stopped, port closed. First local test harness failed because a helper named require shadowed Node's require; renamed helper and successful retest, no server change. Actual Canvas MediaRecorder WebM saved locally (663402 bytes, SHA256 `033c6ba47377aa574501d73ce5ea6be7c31b7682614470eba834f36c744857a9`). Requested playback on authorized PC with Chrome; user-visible playback not independently confirmed. Evidence `docs/verification/twin-city-c3-walking-2026-11-25.json`.
- **LIMITS:** Fixed body/facing, bounded terrain crop, 500 ms presentation-only animation/interpolation after confirmed adjacent position; no final gameplay speed, Old Jump, full 3D, combat, or native client. No source assets, derived art or video uploaded (rights UNKNOWN). Next proposed task: launch an interactive local GMTest browser session for owner to try using current verified terrain and animation; no public deployment. Separate approval required.

## GMTest Character Walking Animation v1 — IMPLEMENTED / validation pending (2026-11-25)
- Local original C3 walk action 110 decoded all 20 stored poses into 20 distinct 128x160 RGBA frames, packed into 640x640 pinned atlas. Browser-only presentation interpolation and 20-frame animation on confirmed adjacent changes, including peers; no prediction or new gameplay speed rule. 500 ms preview duration is explicitly provisional. Fixed body/facing, local asset opt-in; no copyrighted artwork committed. Real two-browser video and pixel validation pending.

## GMTest Character Model Rendering v1 — TESTED / MERGED (2026-11-25)
- PR #21 source `5907d839b3d65445410448e44e43c371b72db1df`, CI run 45545138572/job 138972821620 success, merge `bec87f0373d8340a64dde6c2bd8fccc125660737`. Authorized Windows snapshot 75/75 selected source hashes matched, server and probe Release builds 0 errors/warnings.
- **REAL LOCAL TEST:** Read-only C3 body mesh, DDS texture and first idle frame decoded from 5517 assets, 567 vertices/762 triangles, 81 bones, 20 idle frames. Rendered one static upright 128x160 RGBA sprite (3974 nontransparent pixels), local PNG hash pinned. Two independent Chrome profiles and private PostgreSQL/World server: 899/899 opaque sprite pixels matched actual canvas rendering at spawn, both players moved and saw updated peer coordinates, leave cleared preview, process exit 0 and private DB stopped. Visually inspected actual screenshot of both bodies on Twin City terrain. No derived game art or third-party code uploaded. Original asset rights UNKNOWN.
- **LIMITS:** This is a fixed-pose 2D raster of actual model geometry, not live 3D, hair/equipment/facing or skeletal animation. Both players share one test body. Initial upright orientation was corrected after visual inspection; two non-unit quaternion records observed, formula used as stored, no claim of exact pose parity. Local-only, fixed terrain crop and provisional visual scale; no native login or Old Jump implementation. Next proposed task: walking animation preview from original C3 walk frames, triggered only by accepted movement. Separate owner approval required.
- Evidence `docs/verification/twin-city-c3-character-preview-2026-11-25.json`.

## GMTest Character Model Rendering v1 — IMPLEMENTED / validation pending (2026-11-25)
- Local read-only 5517 C3 body mesh and first idle pose decoded with original DDS texture, CPU-rasterized into transparent 128x160 sprite. Optional hash-pinned PNG on existing loopback GMTest terrain. Both self and peer receive same fixed test body; depth ordered by x+y. Not a live 3D renderer, equipment selection, skeletal animation or final character appearance. No game assets committed. CI and actual Chrome test pending.

## GMTest Twin City Terrain Rendering v1 — TESTED / MERGED (2026-11-25)
- PR #20 source `e80d39de1d16516420c8ad5ceef330a7d0ac7d32`, CI run 45544129424/job 138969501748 success; merge `692b42a23c5f703e35d57fbb5824703ed83bf756`. Physical Windows 75/75 selected source hashes matched; server and harness Release build 0 warnings/errors.
- **REAL TERRAIN TEST:** local pinned 5517 PUZZLE2/ANI/WDF data decoded 24 distinct DDS tiles (DXT1/DXT3) into 1536x1024 crop; PNG SHA256 `47a6a88fb0c0d390f3f264de8820b69cd8a9499526dfc8e91d3836973655c72e`. Two independent Chrome profiles, real private PostgreSQL and existing World owner rendered 56,164 distinct RGB values, 390,933 opaque pixels, and server-confirmed self/peer marker relocation after steps. Leave cleared the terrain and peer list; private database stopped, port closed. Visually inspected actual screenshot showing the Twin City plaza. Exact screenshot hashes, local extractor path/hash, and Chrome test harness saved in evidence. No raw or derived game artwork uploaded; publisher asset rights UNKNOWN. Local-only opt-in, fixed crop and projection; original character models, cover occlusion, full map scrolling and animation NOT TESTED.
- Next proposed task: original C3 character model preview on the verified terrain, without changing gameplay; separate owner approval required. Evidence `docs/verification/twin-city-terrain-rendering-2026-11-25.json`.

## GMTest Twin City terrain v1 — IMPLEMENTED / validation pending (2026-11-25)
- Local 5517 PUZZLE2/ANI and WDF inspection yielded 24 DDS terrain textures (DXT1/DXT3), decoded to a 1536x1024 bounded spawn crop. No raw or derived client artwork committed. Opt-in pinned PNG only on private loopback GMTest, using existing server-confirmed positions in isometric presentation; collision debug view retained. Marker models only, no C3 character rendering or scene/cover occlusion. Real Chrome test and CI required before merge.

## GMTest Multiplayer Visibility v1 — TESTED / MERGED (2026-11-25)
- **TESTED CI:** PR #19 source `99180cee461f19ec4177cd97d3527626d2a91f8e`, run 45537449254/job 138947433048 success, including real PostgreSQL/two-WebSocket visibility integration with synthetic floor. Merge `f13044c36e7af93965c30335d397f37113da0aa2`.
- **TESTED PHYSICAL WINDOWS:** 75/75 selected source hashes matched; server and local probe Release builds 0 warnings/errors. Two independent Chrome 158.0.8127.37 profiles, distinct test accounts, same separate GMTest server + real private PostgreSQL 18.6 + attested physical 5517 Twin City map 1002. Mutual entry at (430,380), B east (431,380) visible on A, A south (430,381) visible on B, actual blue ring Canvas pixels checked; leave, re-entry and disconnect cleanup passed. Exit 0; private database stopped and port 15432 closed. Original screenshots (hash-verified copies from the authorized PC), screenshot hashes and exact local test helpers archived in `docs/verification/`. No credentials or third-party assets committed.
- **LIMITS:** 500 ms browser polling (not a server-push or final gameplay tick), max 16 peers in 21×21 UI viewport; same-process only, no load test, final visibility radius, graphical models, native client, combat, persistence or Old Jump changes. Next proposed bounded task: NPC/monster world presence v1 using the existing World owner and approved test-only fixtures; requires separate owner approval.

## GMTest Multiplayer Visibility v1 — IMPLEMENTED / validation pending (2026-11-25)
- Owner-approved slice: existing fenced World registry exposes active peers within the current 21×21 collision viewport (up to 16, explicit truncation; no gameplay radius or population rule). Browser draws other characters as blue rings and lists their names/coordinates, with a single outstanding read-only view request at 500 ms presentation refresh. No new world owner, account/session data exposure, push broadcasts or movement/combat changes. Peer visibility is private GMTest only.
- Added real PostgreSQL/two-WebSocket integration coverage: pre-entry denial, two-account mutual visibility, both directions of movement, leave, re-entry and disconnect cleanup. CI and two real browser validation required before merge.

## GMTest Browser World Rendering v1 — TESTED / MERGED (2026-11-25)
- PR #18 merged `3feecf3e31d88fbb8504c7c70960bfde48004d22`; CI run 45536487541/job 138944236893 completed success. Windows snapshot 75/75 source hashes matched, Release build 0 warnings/errors. Chrome 158.0.8127.37 + real private PostgreSQL + attested physical 5517 map: Canvas drew open and blocked tiles (227094 and 5819 pixels respectively); keyboard, adjacent click and buttons relocated marker through (430,380) → (431,380) → (431,381) → (430,381) → (430,380), old marker cleared, leave cleared Canvas; exit 0, private DB stopped. Local screenshot `D:\\CQ GPT\\TwinCityEvidence\\Rendering-72b67644\\world-rendering-proof.png`, SHA256 `b03cd3e27808b40aad2433f915f9b22a233eccc984d2abada12d172d858ec06f`. Collision-map preview only, not original artwork or playable native client.

## GMTest Browser World Rendering v1 — IMPLEMENTED / validation pending (2026-11-25)
- Owner-approved priority change: park 5065 Old Jump reference work and deliver visual World progress. Existing World owner exposes a fenced bounded 21×21 read-only collision viewport aligned to UI chunks. Browser displays real collision tiles and server-confirmed character marker on a Canvas; arrow keys (focused map), adjacent tile click and existing buttons send only cardinal directions. No client prediction, copied artwork, alternate World owner or gameplay policy change.
- Extended real PostgreSQL/WebSocket test checks snapshot geometry on entry/move/re-entry; unit tests reject absent/stale/sandbox view. Validation pending on this commit; actual Windows Chrome test must verify canvas pixels and input before merge. This is a development collision view, NOT original textured Twin City, character model animation or multiplayer visibility.

## 5065 Old Jump motion and timing reference — STATIC TEST PASS (2026-11-25)
- **PHYSICAL STATIC TESTED:** Read-only local WDF probe resolved all 16 unarmed idle/walk/run/jump C3 records across four body models using the pinned community format reference; known path hash vector passed, all 10274 directory records had bounded offsets and unique IDs, and selected C3 headers/chunk bounds passed. Four jump assets contain four MOTI chunks each, all reporting 25 frames (ZKEY). Walk 20/20/21/20 frames, run 8 each. WDF SHA-256 `ab68f57cc24ae10052031583ce7aa4676247fe8dde5a7bdd98e572adcf7b7243`. This is header evidence, not a full visual/skeletal playback test.
- **ACTION.DAT STATIC TESTED:** 53 records, all three checksums per record matched; wildcard jump action 999999130 stores 33 ms. 25 × 33 = 825 ms is only a nominal arithmetic product. Community format documentation explicitly warns Action.dat is unused in Conquer 2.0; actual 5065 execution of the interval remains UNKNOWN. No final movement constant approved.
- **NEXT EXACT ACTION:** Collect provenance-backed pre-Ninja gameplay recording or independently render the selected C3 poses offline and validate historical timing/distance separately. Native runtime cadence, collision, distance and visual parity remain BLOCKED; no unsigned client launch, copied third-party source, assets or gameplay changes. Existing Movement v1 remains verified; no repeat server CI for evidence-only update. Evidence `docs/verification/5065-jump-motion-timing-2026-11-25.json`.

## 5065 reference candidate acquired — STATIC INTAKE PASS (2026-11-25)
- **CONFIRMED PHYSICAL ARCHIVE:** Community mirror linked by pinned Preservation-CO-Client README at `090541d10d8a7d001fe804dd1c23325c344f861d`. Downloaded once to authorized Windows PC, 276741160 bytes, SHA-256 `7bdf983f65893653840d55755342b1b0794563f93462d0d9fd6940d5e75d87cc`. Windows tar inventory 8247 entries exit 0; complete libarchive decompression/read to discarded output exit 0. `version.dat` contains 5065. Publisher provenance and asset redistribution rights remain UNKNOWN.
- **STATIC TESTED:** Selected files extracted without executing them. Original candidate EXE is NotSigned; do not launch or bypass trust. `ini/3dmotion.ini` contains 664 numeric keys ending in action 130, 93 distinct motion paths, including four unarmed body paths. External pinned reference associates 130 with jump; this is asset evidence, not historical runtime verification. Binary Action.dat timing not yet decoded; c3.wdf present. No native client launch, production gameplay change, copied code or committed client assets.
- **NEXT EXACT ACTION:** Inspect selected C3 records from c3.wdf and independently verify frame counts and Action.dat timing; runtime duration, jump radius, collision and cadence remain unmeasured. Evidence `docs/verification/5065-client-static-intake-2026-11-25.json`. Existing Movement v1 remains tested. No redundant server CI needed for evidence-only update.

## 5065 Old Jump reference validation — STATIC CONFIRMED / RUNTIME BLOCKED (2026-11-25)
- **CONFIRMED HISTORICAL TARGET:** Official 2008-09-16 patch 5065 release and 2009-01-07 publisher Jump Style Poll establish original versus faster Ninja-era jump distinction. Preserve six classes while targeting original behavior. Neither source supplies quantitative distance, animation or cadence.
- **STATIC REFERENCE ONLY:** Inspected public `deklol/Preservation-CO-Client` at `090541d10d8a7d001fe804dd1c23325c344f861d` (repository license metadata Apache-2.0), movement documentation and source. Modern reconstruction has action 130, 16-cell Euclidean limit, elevation/path checks and animation-derived timing. These are NOT historical measurements or approved gameplay values. Existing source-family audit also documents differing wire actions and distance checks; no new code or assets copied.
- **BLOCKED:** Connected Drive exact/keyword searches returned no 5065 archive on either account despite previous recorded listing; bounded local PC search did not locate it. No original 5065 artifact or calibrated historical recording acquired, so distance, cadence, animation, collision and two-client behavior remain unmeasured. No binary execution, network changes, trust bypass or runtime tests. Movement v1 remains verified; no gameplay edits or repeat CI needed for documentation-only evidence.
- **NEXT EXACT ACTION:** Acquire a provenance-backed 5065 artifact or pre-Ninja recording and collect frame/tile measurements for a bounded reference fixture before implementing Old Jump. Evidence: `docs/verification/5065-old-jump-reference-2026-11-25.json`.

## GMTest Twin City cardinal movement v1 — TESTED / MERGED (2026-11-25)
- **TESTED REAL CI:** PR #17 source `0cf74986cdf388c0b6694924a22d6733847d4af2`; GitHub Actions run 45530511225/job 138924338931 completed success (locked restore, Release build, existing PostgreSQL/WebSocket suite including movement and synthetic collision/fenced lease tests, external probe build and signer regressions). No claim of measured speed or Old Jump.
- **TESTED REAL WINDOWS / CHROME / DATABASE / NETWORK:** On authorized Windows PC, 78/78 selected snapshot source files matched the source manifest before modifying only the local external test harness. Fresh C# server Release build 0 warnings/errors. Separate private PostgreSQL 18.6 cluster and C# server with exact attested physical 5517 map assets; Chrome 158.0.8127.37 headless actual DOM buttons exercised login, Character Create/Select, World Entry at map 1002 (430,380), east (431,380), south (431,381), west (430,381), north (430,380), World Leave. Exit 0; private PostgreSQL stopped, PID file absent, port 15432 not listening. No native client launch, map rendering, physical blocked-tile browser test, persistence, speed tuning or gameplay beyond cardinal steps. Collision rejection was covered in synthetic CI. Evidence and exact local-only harness sources archived under `docs/verification/`.
- **DELIVERY:** PR #17 merged to main `6e044a1886f3fc9d34d2f613f8b0448a52f25dc1`. No third-party assets, secrets or binaries added. Next proposed task (requires separate approval): bounded Old Jump reference/evidence validation before implementing its rules.

## GMTest Twin City cardinal movement v1 — IMPLEMENTED / validation pending (2026-11-25)
- Owner-approved bounded slice: existing WorldSessionRegistry retains the attested collision grid and authoritative fenced position. Browser sends only cardinal direction; server rejects invalid direction, blocked/out-of-bounds tile, elevation change, inactive/stale lease or sandbox movement. Entry remains idempotent; leave/disconnect releases the same lease. No new owner, persistence, map rendering, speed tuning, diagonal movement, Old Jump or combat.
- English browser buttons display server-confirmed coordinates; no native client changes or trust bypass. Real PostgreSQL/WebSocket integration and synthetic collision/fence tests extended; not yet executed for this change. Actual browser-engine and physical Windows movement remain NOT TESTED. Next exact action: verify PR CI, then physical browser movement with pinned assets before any further gameplay phase.

## Native 5517 signer + endpoint readiness — fail-closed Windows test 2026-11-25
- **CONFIRMED READ-ONLY PHYSICAL SIGNER:** On authorized Windows host `Ambaroski`, the exact pinned `Conquer.exe` (5,880,840 bytes / verified SHA-256), `Server.dat` (2,816 bytes) and `version.dat` (5517) match the repository's audited hashes. `Get-AuthenticodeSignature` on this exact EXE reports `Status=UnknownError`, status message **"A certificate was explicitly revoked by its issuer"**, issuer `Thawte Code Signing CA`, certificate validity from 2010-07-07 to 2012-08-06, and no timestamp certificate. This OS trust result does not independently establish malware, but it does **not** authorize launch or bypass.
- **CONFIRMED CONFIGURED ENDPOINT:** Previous exact-hash read-only RSA/GZip/XML verification shows original encrypted `Server.dat` has a literal external `208.96.34.46` endpoint; it is **not** the verified Internal-Switch GMTest listener `169.254.68.168`. Because private key for legitimate replacement is unavailable, no `Server.dat` rewrite or native binary patch is permitted. The isolated VM's known no-default-route state is independent of the Windows **host** network's active default gateway.
- **IMPLEMENTED / WINDOWS TESTED:** The existing `ClassicEvolution.GMTest --preflight-5517-client` now reports a distinct `authenticodeDiagnostic=certificate_revoked` alongside exact Windows signature status, and displays the pinned original `Server.dat` external IP **only** when the original files pass exact SHA-256/length validation. The preflight continues to return `BLOCKED` / exit `3`; `originalClientEndpointIsPrivateGmtest=false`, `endpointIsolation=not_verified`, `readyForNativeClientLaunch=false`. Real Windows .NET 10.0.404 Release build PASS (0 warnings / 0 errors), 8/8 targeted signer-classification tests PASS, physical preflight returns expected revoked+external+blocked JSON. No native client launch, route/firewall edit, VM configuration change, certificate trust override, or binary copy occurred. Evidence is recorded in `docs/verification/5517-native-client-readonly-preflight-2026-11-25.json`.
- **TESTED IN CI:** GitHub Actions run `45529415963`, job `138920713719`: locked restore PASS, Release solution build PASS (0 errors/warnings), 12/12 real PostgreSQL/browser regression PASS, external process-probe build PASS (0 errors/warnings), 11/11 internal-bind tests PASS, 3/3 artifact preflight tests PASS and 8/8 new signer diagnostics PASS.
- **DELIVERY:** PR #16 `feature/5517-native-signer-endpoint-gate-v1`, CI green; merge and remote-main SHA need final verification. The Windows native client still has **NOT TESTED** handshake/login/rendering; prior PowerShell VM→GMTest seed exchange and browser GMTest World Entry remain confirmed but are not evidence of native login.

## 5517 VM → real C# GMTest observer seed — CONFIRMED / TESTED
- **REAL NETWORK/PROCESS EVIDENCE:** The owner ran a bounded PowerShell TCP client within running isolated VM `Conquer5517_test`, from `169.254.11.86` to the existing compiled `ClassicEvolution.GMTest` listener at `169.254.68.168:15117`. The VM reported `Connected=True; SeedBytes=8`. Host audit confirmed `transport_session Started` at `2026-11-25T01:50:07Z`, `login_observation SeedSent` (source `169.254.11.86`), `NoClientResponse` with zero reply bytes and receive timeout, and `transport_session Completed` at `01:50:12Z`. There is no claimed native Conquer client login: the peer was a PowerShell test TCP client. The guest console had an unrelated `finally` syntax error *after* the successful 8-byte read.
- **CLEANUP:** Stopped only the verified GMTest observer process; port 15117 is not listening. No binary patch, network/VM configuration, firewall, credentials, database, or gameplay changes were made. Existing CI from PR #14 remains valid; **no new build/test is needed for this evidence-only update**. Detailed log metadata and proof: `docs/verification/5517-internal-vm-tcp-2026-11-25.json`.
- **DELIVERY:** Evidence-only private GitHub update. Next code/protocol gate is separately authorized, safely isolated original-client handshake investigation; executable signer revocation and external `Server.dat` endpoint remain unresolved.

## Private Hyper-V VM ↔ Host TCP and GMTest seed observer — VERIFIED 2026-11-25
- **CONFIRMED REAL VM TCP:** User-authorized `Conquer5517_test` Hyper-V VM is running and connected to the pre-existing Internal switch `New Virtual Switch`. VM IPv4 `169.254.11.86`, no visible IPv4/IPv6 gateway or default IPv4 route; host `vEthernet (New Virtual Switch)` is `169.254.68.168/16`, no IPv4 gateway, IP forwarding disabled, no NAT reported for that interface. ARP resolution in both directions was observed; ICMP ping timed out. A temporary host TCP listener bound **only** to `169.254.68.168:15117` accepted a **real VM-origin connection** from `169.254.11.86:49680`, and then exited successfully. VM `Test-NetConnection` returned `TcpTestSucceeded: True`; this proves TCP transport, **not** native 5517 login.
- **IMPLEMENTED / REAL WINDOWS TEST:** Existing `ClassicEvolution.GMTest` seed-observation host now supports opt-in `--private-bind-ip <169.254.x.y>`, retaining its default `127.0.0.1` bind. It refuses public/wildcard/loopback/non-link-local binding as an explicit opt-in, non-Windows hosts, absent/non-Hyper-V/non-Up interfaces, `Default Switch`, an interface with IPv4 gateway, or a non-/16 local address. No firewall, NAT, forwarding or client files are modified. Compiled on authorized Windows PC: Release build PASS (0 errors / 0 warnings). Public bind `8.8.8.8` refused with process exit `2`. Private bind on `169.254.68.168:15117` PASS; an independent **host-origin** test connection received exactly **8 bytes of the known 5517 seed** and the audit recorded `SeedSent` / `NoClientResponse` / completed transport. Observer was shut down and port verified closed afterward.
- **PROOF LIMIT / UPDATED:** An earlier VM-to-host TCP acceptance and host-origin seed test were separate; on **2026-11-25 01:50 UTC** an additional direct VM PowerShell TCP client connected to the actual compiled private GMTest observer, received **8/8 seed bytes**, and was logged by the server as `RemoteAddress=169.254.11.86`, `SeedSent`, then `NoClientResponse` (0 reply bytes, receive timeout) and transport `Completed`. The host observer was stopped after the check; port 15117 was closed. This **confirms real VM → GMTest 5517 seed exchange**, not original `Conquer.exe`, encrypted handshake, login, credentials, Character Select, rendering or gameplay; revoked Authenticode signer and unchanged external `Server.dat` endpoint remain unresolved. Evidence: `docs/verification/5517-internal-vm-tcp-2026-11-25.json`. Existing Browser GMTest/Character/Twin City entry proof remains unchanged.
- **TESTED / CI EVIDENCE:** On authorized Windows .NET 10.0.404: GMTest Release build PASS (0 warnings/errors), real private-bind observer sent 8-byte seed, external public bind rejected; 11/11 focused bind tests PASS with locked restore. GitHub Actions run `45527923686`, job `138915764884`: locked solution restore PASS, Release solution build PASS (0 warnings/errors), real PostgreSQL/browser regression 12/12 PASS, external process-probe Release build PASS (0 warnings/errors), private-bind policy 11/11 PASS, existing 5517 preflight 3/3 PASS. The VM-to-host TCP proof and host-origin observer-seed proof are distinct, not native-client observations.
- **DELIVERY:** PR #14 `feature/5517-internal-gmtest-bind-v1`; CI green. Merge and remote-main SHA to be verified separately.

## Native 5517 Hyper-V authorization prerequisite — BLOCKED (2026-11-25)
- **CONFIRMED READ-ONLY WINDOWS EVIDENCE:** On authorized PC `Ambaroski`, existing `Conquer5517_test` Hyper-V config, virtual disks and snapshots are physically present. `vmms` and `vmcompute` services are running. This does NOT prove the VM is currently running, accessible or isolated.
- **CONFIRMED BLOCKER:** The connected Desktop Commander process runs with a medium-integrity token; `BUILTIN\\Administrators` is present only as `deny-only`, not an enabled administrative privilege. No members were listed in the local `Hyper-V Administrators` group (SID `S-1-5-32-578`). Read-only `Get-VM` returns `You do not have the required permission to complete this task`; a separate process-user query requires elevation. The remote executor's `netsh` command restriction remains in force; no blocked command was re-attempted or circumvented.
- **RESULT / NEXT GATE:** No VM configuration, privileges, guest, client EXE, `Server.dat`, network, database or GitHub gameplay code was changed. VM power state and guest isolation remain UNKNOWN. A person authorized to manage Windows must grant/approve a legitimate elevated Hyper-V management session or specific VM-management permission to the connected account; re-authentication may be needed for the token to take effect. Do not assume previous disconnected-VM snapshots guarantee the current guest state. Do not launch the native client or bypass certificate/network controls. Evidence: `docs/verification/5517-native-client-readonly-preflight-2026-11-25.json`.
- **DELIVERY:** Read-only diagnosis and private GitHub evidence only; no new unit or client test was run, no playable-game progress claimed.

## Native 5517 Windows client preflight v1 — FAIL-CLOSED / PHYSICAL TESTED 2026-11-25
- **SOURCE CONTINUITY:** Started from verified remote `main` `9114562d1d73c30aaf6e7a9229fa42e6b5a7c2ac`; no new gameplay owner, client copy or 5517 network adapter was introduced. The existing Browser GMTest World Entry proof remains independent.
- **CONFIRMED EXACT PHYSICAL CLIENT ARTIFACTS:** Authorized PC `Ambaroski` contains the audited original `Conquer.exe`, encrypted `Server.dat` and `version.dat`; all three SHA-256 hashes match `docs/PHASE_6_WINDOWS_GMTEST.md`. The executable is 5,880,840 bytes and client version is 5517. The encrypted `Server.dat` remains unmodified and points to a literal external IPv4 endpoint, not our 127.0.0.1 GMTest listener.
- **REAL WINDOWS SECURITY BLOCKERS:** Read-only Windows `Get-AuthenticodeSignature` reports `UnknownError` and specifically "A certificate was explicitly revoked by its issuer" for the exact `Conquer.exe`. Host has an active IPv4 default gateway; isolated redirect is NOT VERIFIED. Existing `Conquer5517_test` VM data/checkpoints exist, but current Desktop Commander account is denied Hyper-V `Get-VM` management permission. The native `netsh` command is explicitly blocked by the authorized remote command runner. No bypass, route/portproxy edit, host-side client launch or public traffic was attempted.
- **IMPLEMENTED AND PHYSICALLY TESTED:** Reused existing `Protocol5517` and `GMTest` owners. `ClientArtifactAttestation5517` verifies fixed lengths and SHA-256 for the exact audited 5517 trio; `ClassicEvolution.GMTest --preflight-5517-client <client-folder>` checks OS Authenticode status and external-default-gateway evidence without launching any client process or modifying the network. Windows .NET 10.0.404 Release build PASS with zero warnings/errors. Physical preflight output: `status=BLOCKED`, `artifactStatus=exact_audited_5517_artifacts`, `authenticodeStatus=UnknownError`, `hasActiveIpv4DefaultGateway=true`, `readyForNativeClientLaunch=false`, process exit `3`. Detailed proof: `docs/verification/5517-native-client-readonly-preflight-2026-11-25.json`.
- **TEST BOUNDARY:** Negative tests reject missing client files, short executable and matching-size but incorrect SHA-256. No unreviewed EXE/DLL, old Flash, binary patch, network redirect, credentials, real client login, captured native handshake, Character Select or playable world was run/proven. The separate Windows Browser GMTest login/Character/WorldEntered process proof from PR #11 remains CONFIRMED.
- **TESTED IN CI:** GitHub Actions run `45519092434`, job `138886077880`: locked restore PASS; full Release solution build PASS (0 errors, 0 warnings); 12/12 real PostgreSQL/browser regression tests PASS; existing external process probe build PASS (0 errors, 0 warnings); 3/3 focused `ClientArtifactAttestation5517Tests` PASS for missing, incorrect-length and incorrect-hash client assets. The separate authorized Windows physical preflight passed its read-only check and correctly returned BLOCKED / exit 3; no native login was performed.
- **DELIVERY:** PR #12 `feature/5517-native-client-readonly-launch-gate-v1`, CI green; merge and remote-main SHA verified separately. A real native-client test requires an authorized isolated VM with approved endpoint method and resolution of the revoked-signer safety concern; do not change security controls to force a green result.

## Physical Windows GMTest Twin City process entry — CONFIRMED / TESTED 2026-11-25
- **CONFIRMED AUTHORIZED WINDOWS SOURCE:** On PC `Ambaroski`, the private GitHub baseline `65cf3a9bb07074f5006a52ab9c5cfb767ee3ea47` was materialized as an isolated test snapshot (73/73 selected file SHA-256 matches with `SOURCE_MANIFEST.sha256`). Official Microsoft .NET SDK `10.0.404` ZIP was hash-verified against Microsoft's release metadata, unpacked without changing PowerShell execution policy; Windows Release build PASS (0 errors / 0 warnings).
- **REAL PHYSICAL 5517 COMPATIBILITY BUG AND NARROW FIX:** Original client `ini/GameMap.dat` (8,131 bytes, pinned SHA-256) contains 262 physical records, **261 distinct map IDs**, and conflicting duplicate map ID **1067** (`map/map/qiling-z.7z`, puzzle 256; `map/map/09Christmas02.7z`, puzzle 128). Previously `GameMapIndex.Read` failed startup with `Duplicate map ID.` on this authentic file. New `Read5517Client` is used only *after exact whole-file pinned SHA-256*, quarantines ID 1067 entirely, rejects all other duplicates/unknown combinations and preserves the original strict generic `Read`. Twin City map ID 1002 remains unambiguous.
- **TESTED PHYSICAL WINDOWS C# DMap COLLISION:** Recompiled source with fix on Windows (0 warnings / 0 errors), then ran `ClassicEvolution.Server.dll --verify-5517-scene-collision <local-5517-root>` against unchanged original Windows client assets: **EXIT 0, map 1002, 2 scenes, 15 parts, 945 scene cells, 187 became passable / 149 blocked, 2151 covers, 2 sounds, 1 auxiliary record**. This is physical C# validation, not the earlier independent Python parser or mock.
- **CONFIRMED REAL PROCESS / DATABASE / NETWORK:** An isolated official EnterpriseDB PostgreSQL 18.6-5 binary ZIP (official published SHA-256 verified) was unpacked into a temporary private directory; no Windows service or Main database used. Dedicated `gmtest` database on `127.0.0.1:15432`, with randomized credential stored only in a restricted local file, ran alongside the compiled server as a separate Windows process. The original C# `PostgresAccountStore` and `Pbkdf2PasswordHasher` created a fixture account; external loopback HTTP login and WebSocket handoff → character create/select → **`WorldEntered` map 1002 / Twin City / (430,380) / `static-twin-city-gmtest`** → repeated entry → `WorldLeft` all PASS. Reproduced twice, including the repository's `tools/ClassicEvolution.GMTestPhysicalProcessProbe`; exit 0. Test server was stopped by the probe, the isolated PostgreSQL instance was stopped with `pg_ctl` (exit 0) and port 15432 was verified closed. The test database was not wiped. Evidence: `docs/verification/twin-city-windows-process-2026-11-25.json`.
- **TESTED CI:** GitHub Actions `45517609068`, job `138880991673`: locked restore PASS; Release solution build PASS (0 warnings / 0 errors); **12/12** targeted BrowserLoginHttpTests PASS including new exact 5517 duplicate-ID failure cases; locked restore + Release build of external GMTest process-probe PASS (0 warnings / 0 errors). CI runs with its own real PostgreSQL and synthetic map fixtures; the *separate* Windows process proof used original physical assets.
- **NOT PLAYABLE / STILL UNKNOWN:** The proof is **static Browser GMTest World Entry only**. No original Windows 5517 client login, 3D rendering, authoritative walk/run, Old Jump, two-client visibility, gameplay, persistent location or install/launcher release has been tested or delivered. No original client binary, third-party SDK/database ZIP, credentials or legacy source dump was committed.
- **DELIVERY:** PR #11 `feature/windows-physical-gmtest-asset-probe-v1`; merge and remote-main SHA verified separately.

## Twin City GMTest static World Entry v1 — real-DB integration CI tested
- **CONFIRMED PHYSICAL SOURCE:** Read-only `D:\\CQ GPT\\Albetros1.1 source\\sql\\FullBackup.sql` (SHA-256 `a33b6cf29ee566f5f8bd3742c14a56b73cc6f0016fe66d9a9924c940e9e3b542`), `cq_map` schema fields `portal0_x/portal0_y` and map `1002 TwinCity` row at line 175 identify `(430,380)` as a **map portal/return location**, not proof of character-creation coordinates. The original 5517 `newplain.DMap` shows that coordinate passable, elevation 0, surface 0, and 49/49 neighbors in the surrounding 7x7 base floor passable/elevation 0. Neither bridge scene overlay intersects that area. Evidence is in `docs/verification/twin-city-5517-physical-map.json`.
- **IMPLEMENTED / TESTED (GMTest opt-in + synthetic map CI):** `TwinCityWorldEntryLoader` pins the physical 5517 client map index, original DMap and both bridge scene file SHA-256s, composes scene collision through the existing `World` owner, requires the 7x7 portal neighborhood accessible, and returns only a static `WorldEntryLocation`. Existing `WorldSessionRegistry` preserves its fenced exclusive character lease while using that validated map entry when supplied. Existing browser login/Character selection flow returns `mapId:1002`, scene `Twin City`, `x:430`, `y:380`, mode `static-twin-city-gmtest`; no movement is enabled. Default, unconfigured behavior remains `GMTest Sandbox`.
- **EXPLICIT GMTEST OPT-IN / FAIL-CLOSED:** With existing `--run --browser-login-port <port>`, an operator may supply `--gmtest-5517-client-root <local-5517-client-directory>` only on `gmtest`. Server validates original assets before accepting sessions; if any asset is missing/changed, map metadata or portal collision fails, the process rejects startup rather than silently pretending to enter Twin City. No client binaries or legacy SQL are committed; no secrets or database migrations added. This is not Main deployment.
- **TESTED / EVIDENCE:** Synthetic fixture verifies map portal collision/7x7 bounds and fenced leases; separate **real PostgreSQL/WebSocket** test verifies login → character create/select → configured Twin City static entry, idempotent entry and leave. GitHub Actions run `45514683619`, job `138870948924`: locked restore PASS; Release build PASS (0 errors, 0 warnings); 11/11 targeted BrowserLoginHttpTests PASS. This proves the server path with synthetic geometry; Windows-native game client, native C# physical asset bootstrap, rendering, movement, Old Jump, and persistent player position remain NOT TESTED/NOT IMPLEMENTED.
- **DELIVERY:** PR #10 `feature/twin-city-gmtest-world-entry-v1`, CI green; final merge and remote SHA must be verified.

## Twin City scene collision overlays v1 — physical evidence and C# CI tested
- **CONFIRMED PHYSICAL LAYER INVENTORY:** Read-only decode of source-pinned 5517 `newplain.DMap` after its verified 972x972 floor and five passages: 2155 layer records (2151 cover/type 4, two scene/type 1, two sound/type 15, zero effect/type 10), followed by a 288-byte auxiliary catalogue containing one `map/puzzle/skybg-move.pul` reference. All 904880 bytes after the floor have accounted-for record boundaries; auxiliary semantics remain **UNKNOWN** and are **not used for collision**.
- **CONFIRMED BRIDGE SCENE ASSETS:** `map/Scene/bridgeB-L.scene` 8900 bytes, SHA-256 `d8702e7f904d1ee303ea9f59ee778479f32fb563143d1bc470c78bb28d34d186`, 8 parts/504 scene tiles; `map/Scene/bridgeA.scene` 7788 bytes, SHA-256 `fd1f02d21b142107e576eb62cf144671c0c8f6855cbb34dd298b1d95849fb544`, 7 parts/441 scene tiles. Both were physically consumed to exact EOF on authorized Windows PC.
- **CONFIRMED SOURCE COMPOSITION EVIDENCE:** Independent read-only Python comparison of 945 unique physical scene coordinates with the original floor reports 187 tiles overridden from base blocked to scene passable and 149 tiles from base passable to scene blocked, using scene-origin + part-origin + tile-coordinate - part-size mapping. This proves scene collision data exists and must not be ignored; native client coordinate/height behavior is still **UNKNOWN**. Full measurements: `docs/verification/twin-city-5517-physical-map.json`.
- **IMPLEMENTED / CI-TESTED (synthetic C# fixtures):** Original bounded `DMapOverlayReader` parses known layer records, exact post-layer auxiliary catalogue, and scene part collision flags; validates all coordinates before a two-phase mutation of the existing `DMapFloor`. The pinned 5517 attestation now validates both scene files against physical size/SHA-256 and provides an offline `--verify-5517-scene-collision <client-root>` command. Source binaries remain outside GitHub. New synthetic regression covers passability overrides, unknown layer types, truncation, and rejection without partial floor mutation. GitHub Actions run `45513640192`, job `138867394798`: Release build PASS (0 warnings, 0 errors), 9/9 targeted BrowserLoginHttpTests PASS including existing real PostgreSQL/WebSocket regression. Physical 5517 source assets were independently verified read-only on Windows with Python; the C# offline CLI itself has NOT been run against physical asset bytes on Windows.
- **NOT PLAYABLE:** No World Entry integration, no native Windows session or client rendering, no approved spawn coordinates, no runtime movement, no portal destinations, and no player-visible scene proof. Live GMTest Sandbox remains unchanged; `ReadyForWorldEntry=false`. Terrain height/surface semantics and auxiliary puzzle animation remain outside this bounded collision slice.
- **DELIVERY:** PR #9 `feature/twin-city-scene-collision-v1`, CI green; merge and final remote-main SHA need separate verification.

## Twin City 5517 physical client map — verified on authorized Windows PC (2026-11-25)
- **CONFIRMED / PHYSICAL READ-ONLY EVIDENCE:** Authorized Desktop Commander device `Ambaroski` came online. `D:\\CQ GPT\\5517 client\\map\\map\\newplain.DMap` has physical size `6577748` and SHA-256 `68a19eefb77933cc82cec52ca83ebc4fff08c9acf5a8852c8744c594e7ffe121`, exactly matching existing ImpulseBase5165 inventory. Its DMap header version is `1004`, floor `972x972`, puzzle `map\\puzzle\\newplain.pul`. Physical read-only Python verification checked **972/972 base-grid row checksums**, with **336522 passable** and **608262 blocked** base tiles; five portals are declared at the floor boundary, with 904880 remaining bytes (overlays not decoded). Evidence: `docs/verification/twin-city-5517-physical-map.json`.
- **CONFIRMED PHYSICAL 5517 INDEX:** `D:\\CQ GPT\\5517 client\\ini\\GameMap.dat` has physical size `8131`, SHA-256 `0676b7d6969dd8277438704a289b1f57e8debb89fe5d3f912819c3a7880686a0`; all `262` index entries were parsed, with map `1002` -> `map/map/newplain.7z`. This 5517 client index is distinct from the Impulse 5165 `GameMap.dat` and the raw physical `newplain.DMap`, which has the same SHA-256 as the Impulse map.
- **IMPLEMENTED / CI-TESTED:** Existing `DMapFloor` accepts observed header version `1004`; existing `GameMapIndex` validates the 5517 `.7z` index separately; `TwinCityAssetAttestation.Verify5517Client` pins exact physical 5517 index and exact DMap SHA-256/length; offline `--verify-5517-twin-city` command exposes the combined check. Existing 5165 format behavior remains unchanged. No third-party binary is copied.
- **NOT CONFIRMED:** Native C# verifier against physical files on Windows (.NET SDK is absent from authorized desktop), scene overlay collision, portals/spawn, 5517 login/world protocol, actual World Entry, movement, rendering and playable Twin City. World Entry remains synthetic GMTest Sandbox until validated overlay/spawn. A base tile being walkable is not sufficient to claim full player collision.
- **TESTED / CI EVIDENCE:** GitHub Actions run `45511731416`, job `138860867916`: locked restore PASS, Release build PASS (0 warnings, 0 errors), 8/8 targeted BrowserLoginHttpTests PASS including v1004 floor and 5517 index behavior. CI uses synthetic binary fixtures; actual physical DMap was independently verified read-only on Windows via Python. The new .NET CLI has not yet been run against physical bytes on Windows.
- **DELIVERY:** PR #8 `feature/twin-city-5517-physical-map-v1`; CI green. Remote merge SHA to be verified.

## Twin City source-pinned asset intake — CI-tested, physical source still blocked
- **IMPLEMENTED / TESTED (source-pinning logic):** The existing `World` owner now has `TwinCityAssetAttestation` and offline `--verify-impulse-twin-city <GameMap.dat> <newplain.DMap>`. It checks both files against recorded full sizes and SHA-256 values from `docs/audit/ImpulseBase5165-inventory.csv`, then uses existing `GameMapIndex` (map 1002 -> `map/map/newplain.DMap`) and `DMapFloor` to check base-tile row checksums. No new World service, map assets, account migration or gameplay rules were introduced.
- **PINNED SOURCE FACTS (HIGH confidence for INVENTORY ONLY):** Impulse `GameMap.dat` size 5476, SHA-256 `a8d9c12b7ddedecbd9443b7e938eddf4ddae85894c4c401d9ec8b7636b19cc5d`; `newplain.DMap` size 6577748, SHA-256 `68a19eefb77933cc82cec52ca83ebc4fff08c9acf5a8852c8744c594e7ffe121`. These are recorded inventory claims, not newly checked raw bytes.
- **TESTED (synthetic data, NOT original physical asset):** Synthetic aligned asset-pair success, invalid hash, incorrect map ID, changed DMap row checksum and rejection of synthetic assets masquerading as the pinned Impulse source. GitHub Actions run `45493992236`, job `138799488236`: locked restore PASS; Release build PASS (0 warnings, 0 errors); 8/8 targeted BrowserLoginHttpTests PASS. The prior build error caused by duplicate CLI pattern variables was fixed before the green run.
- **BLOCKED PHYSICAL VALIDATION:** The real binary files are not present in the current container/Project or private GitHub search, both connected Drive account searches are empty for their names, and the authorized desktop `Ambaroski` remains offline. Actual source-hash verification, real Twin City collision, overlays, spawn, map rendering and Windows 5517 client remain unverified. CLI never enables real World Entry; GMTest Sandbox stays unchanged.
- **DELIVERY:** PR #7 `feature/twin-city-source-attestation-v1`; CI verified. Final merge and remote-main SHA are checked separately.

## Twin City DMap floor decoding — tested offline reader, physical asset blocked
- **IMPLEMENTED / TESTED (synthetic DMap floor):** An original strict DMap base-floor reader decodes version/puzzle header, bounded dimensions, six-byte movement/surface/elevation tiles, per-row checksum and passageway count. Exposes `--inspect-dmap <path>` offline inspection; invalid floor checksums, impossible dimensions and truncated inputs are rejected. This is *not* a copied third-party parser.
- **TESTED (synthetic tiles only):** Synthetic 2x2 floor with blocked/accessibility and checksum-corruption negatives, within existing PostgreSQL/WebSocket test workflow. GitHub Actions run `45492260858`, job `138793376994`: locked restore PASS; full Release build PASS (0 errors, 0 warnings); 7/7 targeted browser and DMap floor tests PASS. Physical Twin City file remains NOT TESTED.
- **BLOCKED FOR ACTUAL TWIN CITY:** Source inventory identifies `newplain.DMap`, but exact bytes are not retrievable from private GitHub, either currently connected Drive account, current Project files or the authorized offline desktop. Physical DMap checksum, overlay collision, spawn and 5517 client asset compatibility remain UNKNOWN. Existing GMTest Sandbox continues unchanged; no actual map activation or playable claim.
- **REFERENCE:** Public Conquer Online DMap file-structure research describes the 8+260-byte header, 6-byte floor cells and row checksum; implementation must still be validated against an authorized exact physical asset before World integration.
- **DELIVERY:** PR #6 `feature/twin-city-dmap-collision-v1`, CI confirmed; merge and remote main SHA must be independently checked.

## Twin City map source integration v1 — tested index adapter, geometry blocked
- **CONFIRMED SOURCE REFERENCE:** Existing `docs/audit/gamemap-structure.json` records map ID `1002` -> `map/map/newplain.DMap` with puzzle size `256`. Existing ImpulseBase5165 inventory lists a `newplain.DMap` binary. A public patch-5517 format reference reports `newplain.7z` instead, which is intentionally not treated as interchangeable.
- **IMPLEMENTED / TESTED (index-level):** Safe bounded `GameMap.dat` binary index reader and `--inspect-map-index <path>` CLI, with strict Twin City mapping and rejection of traversing/truncated/duplicate/trailing input. Original code only; no legacy binaries copied.
- **BLOCKED (ACTUAL MAP):** Raw matching `newplain.DMap` bytes are not in this GitHub repository, current accessible Drive search or mounted session files. Collision tiles, spawn validity and real Twin City rendering therefore cannot be verified or activated. Existing `GMTest Sandbox` remains unchanged; no fake walkable geometry or unapproved third-party asset was added.
- **TESTED (synthetic GameMap.dat; not physical DMap):** Synthetic binary index round-trip and negative tests are in the existing BrowserLoginHttpTests CI suite. GitHub Actions run `45488486835`, job `138780151326`: locked restore PASS, Release build PASS (0 errors, 0 warnings), 6/6 targeted BrowserLoginHttpTests PASS. This is a static/index test, **not** a genuine map or client test.
- **DELIVERY:** PR #5 `feature/twin-city-map-index-v1`; integration CI verified. Merge and remote SHA must be checked separately.

## GMTest World Entry v1 — verified bounded static sandbox
- **IMPLEMENTED / TESTED (GMTest Linux CI):** Existing authenticated browser websocket retains account identity from consumed Handoff. After owner-verified Character Select, an explicit `enterWorld` command claims an exclusive server-side fenced World/Session lease for the selected character. `leaveWorld` and socket-finally cleanup release only the exact active lease. Reentry on the same connection is idempotent; concurrent second connection is denied. No client-provided character ID is used as entry authority.
- **TESTED (real PostgreSQL + WebSocket):** The existing PostgreSQL/HTTP/WebSocket integration test now performs enter/leave; a new real-database two-connection test covers selection-required, duplicate presence and reconnect after disconnect; a deterministic registry test covers stale-release fencing. GitHub Actions run `45480053955` / job `138750436432` PASS: locked restore, Release build (0 warnings, 0 errors), all 5 targeted BrowserLoginHttpTests (5 passed, 0 failed).
- **SCENE SCOPE:** `GMTest Sandbox` at synthetic (0,0) is a private static session label, **not** a map asset, Twin City, movement, map geometry, visibility, gameplay, or native Windows-client proof. World leases are deliberately in-memory/single-process, not durable/distributed.
- **DELIVERY:** PR #4 `feature/gmtest-world-entry-v1`; CI passed. Merge/main SHA require separate remote verification.

## GMTest Character Create / Select v1 — verified bounded implementation
- **IMPLEMENTED / TESTED (GMTest Linux CI):** Added `ClassicEvolution.Characters` as the sole character identity/persistence owner with a checksummed PostgreSQL migration, realm-scoped account FK, one character per account for this bounded first slice, unique case-insensitive names and server-selected initial level 1. Existing account login and one-use handoff are reused; authenticated browser WebSocket supports list/create/select, with owner-restricted selection. English UI exposes the controls.
- **TESTED (PostgreSQL 18 + real HTTP/WebSocket):** Real PostgreSQL + HTTP + WebSocket integration exercises creation, selection, duplicate slot rejection, cross-account denial and store restart persistence. CI run `45477018749`, job `138739809536`: locked restore PASS, full Release build PASS (0 warnings, 0 errors), 3 targeted browser tests PASS. Tests cover real PostgreSQL credential flow, one-use handoff, create/select, duplicate account-slot rejection, cross-account selection denial and data persistence after reopening the store. No Windows graphical client test.
- **NOT IMPLEMENTED:** World lease, map entry, movement, real Windows client protocol/login, combat. A selected character is not a playable session.
- **DELIVERY:** Private GitHub PR #3, CI confirmed at `740ae0ecb50a3617853cbee90ad5d2e94f1d694c`. Merge and remote-main verification remain explicit next checks.

# Classic Evolution — technical status

Updated 2026-11-24 after approved Real Game Server Foundation Iteration 2,
continued from clean checkpoint `58e22ad`. This checkpoint adds only persistent
Accounts, safe password verification and their composition into the existing
Server. No Character, World, gameplay or client file changed.
D-044–D-054 remain `PROPOSED`.
This document separates static source observations, recorded tests, proposals and
future requirements.

## GMTest browser authenticated transport session — bounded iteration

- **IMPLEMENTED:** The existing browser login now opens a real same-origin
  WebSocket after password verification, sending the existing one-use handoff
  token in the first bounded WebSocket frame (not in its URL).
  `BrowserLoginHost` consumes the token through the shared existing
  `HandoffTicketStore` and keeps the connection alive as an authenticated
  browser transport session. Invalid/replayed tokens, cross-origin handshakes,
  unsupported gameplay frames and oversized initial frames are denied.
- **TESTED (Linux CI, real PostgreSQL and WebSocket):** Locked .NET 10
  restore, full Release build and the existing `BrowserLoginHttpTests`
  suite passed. It covers real HTTP credential verification, authenticated
  WebSocket connection, one-use handoff, replay rejection and malformed
  initial frame rejection. GitHub Actions run `45470023049` is the
  independent process/network/database evidence, not graphical browser
  automation or native Conquer client testing.
- **NOT IMPLEMENTED:** Character ownership/session fencing, character
  creation/selection, world/map, movement, combat, and native Windows
  Conquer client login. The connected WebSocket is not yet an in-world
  game session, and the UI explicitly says so.
- **SECURITY LIMIT:** Only private loopback GMTest HTTP/WebSocket is enabled.
  No public listener, production-ready TLS or client compatibility is claimed.
- **GITHUB:** Merged to private `main` through Pull Request #2,
  merge commit `3ab7faa1e8cab634044f16fb70200b9e241ec01d`
  (remote SHA independently verified). Source and test remain in GitHub.

## GMTest browser account login v1 — bounded development slice

- **IMPLEMENTED:** Optional `--browser-login-port <port>` runs a loopback-only
  browser login page and HTTP JSON credential endpoint beside the existing
  `ClassicEvolution.Server` listener. Port is explicitly opted in and must
  differ from the transport port. Existing Accounts/PostgreSQL,
  `AuthenticationService` and `HandoffTicketStore` are reused unchanged.
- **TESTED (Linux CI, real PostgreSQL + real HTTP):** Locked .NET 10 solution
  build and `BrowserLoginHttpTests` passed with a PostgreSQL 18 service.
  The test covers GET login page, wrong password rejection, cross-site Origin
  rejection, valid account authentication and one-use handoff consumption.
  See GitHub Actions `Browser login integration (GMTest)`.
- **NOT TESTED:** Actual graphical browser automation, Windows login,
  production security, account provisioning through UI and real Conquer
  game-client login.
- **NOT IMPLEMENTED:** A consumer that turns the handoff into an active
  game session, Character selection, World entry, movement, combat and
  browser gameplay. The page explicitly tells users that only account
  verification is available. No production deployment is authorized.
- **SECURITY SCOPE:** Loopback-only HTTP development endpoint. No Internet
  exposure, TLS termination, persistent rate/attempt policy or public
  browser service is claimed. A production authentication endpoint
  requires separate security and deployment review.
- **GITHUB:** Browser login v1 is merged into private `main` at
  `603a4e8bbeec6318d68dac3cc95b7de971b7e579` (verified remotely).

## Continuity dashboard

### Current Task

`GMTest BROWSER AUTHENTICATED TRANSPORT SESSION` —
`IMPLEMENTED / HTTP + REAL-DATABASE + WEBSOCKET NETWORK TESTED`.
Uses the existing Account/Authentication/Handoff owners and optional loopback
Server host; no native Conquer client or playable World is claimed.

### Previous Completed Task

`REAL GAME SERVER FOUNDATION — ITERATION 2: PERSISTENT ACCOUNTS AND PASSWORD
VERIFICATION` — `IMPLEMENTED / REAL-DATABASE TESTED / PROCESS-LEVEL TESTED`.
`ClassicEvolution.Server` resolves the existing GMTest database secret, applies
the checksummed Accounts migration, composes the existing Authentication/Handoff
services with PBKDF2-SHA256 credentials, and only then binds its loopback listener.
Its handler still reads/writes no packet bytes. Character, World and gameplay
remain unimplemented.

### Last Verified Git Checkpoint

- Starting/verified checkpoint: `58e22ad` (`feat: add authoritative server
  bootstrap`), with a clean working tree before Iteration 2.
- Item-kernel decision checkpoint: `efe5c54` (`prepare item transaction kernel v1
  decisions`).
- Architecture checkpoint: `4300974` (`define architecture ownership and system
  contracts`).
- Previous successful code checkpoint: `58e22ad` (authoritative Server startup).
  The current Accounts checkpoint is the commit containing this status.
- Current startup-analysis checkpoint: the Git commit containing this status
  file; its hash is reported at handoff rather than embedded in its own content.
- Existing checkpoints/history were preserved; no reset/rewrite was performed.

### Completed Work

- Added the sole `ClassicEvolution.Accounts` persistence adapter and its test
  project without copying legacy database code or adding a second server/database
  owner. Legacy plaintext, hardcoded-credential and concatenated-SQL paths were
  rejected rather than reused.
- Added one checksummed PostgreSQL migration and a realm-scoped, parameterized
  Npgsql account store. Account IDs use UUIDv7; normalized login is unique per
  realm; connection material comes only from the existing environment secret
  reference and is never logged.
- Added versioned PBKDF2-HMAC-SHA256 hashes with random 128-bit salt, 600,000
  iterations, 256-bit output and fixed-time verification. Plaintext passwords
  are not persisted.
- Composed Accounts, password verification, existing `AuthenticationService` and
  existing `HandoffTicketStore` into `ClassicEvolution.Server` before TCP bind.
  No client packet decoder or authentication response was invented.
- Converted the existing `ClassicEvolution.Server` into the sole authoritative
  process composition root for this bounded transport iteration; no project or
  parallel listener/configuration owner was added.
- Reused `SettingsLoader`, `RealmConfigurationLoader` and `TcpSessionServer`.
  Both existing config files are packaged and resolved from the installation
  root; explicit safe path/port overrides remain available.
- Added only a protocol-neutral loopback bootstrap handler which immediately
  completes without reading or writing bytes. Registered the console shutdown
  handler before `StartAsync`, closing the observed early-SIGINT race while
  retaining `StopAsync` as the single listener cleanup path.
- Packaged the existing strict `config/realms/gmtest.json` into Server build and
  publish output without changing its contents or adding credentials.
- Replaced the working-directory-dependent default realm path with an
  `AppContext.BaseDirectory` installation-root path. Explicit `--realm-config`
  remains supported.
- Reused the existing Console cancel handler and `TcpSessionServer.StopAsync`;
  no second host, server project, transport, test engine or shutdown path was
  introduced. Extended the existing CLI smoke harness with process-level GMTest
  startup, socket, audit, rejection and shutdown checks.
- Reused the existing static inventories for 20 unique uploaded archives and the
  local extracted source families; no prior archive analysis was repeated without
  cause and no unknown executable, DLL, script, SQL or legacy build was run.
- Rechecked serious candidates system-by-system. No legacy source has runtime
  `TESTED` evidence. Albetros 1.1/5518, Korolos/Rikardo, Impulse Base, Redux,
  CSV3 and CoServer v2/V3 are classified `I/P/B/U` in `SOURCE_AUDIT.md`.
- Verified current Drive metadata: SOURCE GPT contains the current source ZIP;
  CLIENT GPT is empty; the general client folder exposes labelled 5017/5065/5095/
  5127/5165/5187/5290/5355/5517/5615/6090 and NewGeneration archives. Unmaterialized
  labels remain `AVAILABLE / UNKNOWN`, not inspected clients.
- Compared strategy A (legacy modernization), B (fresh core plus controlled
  transfer) and C (evidence-backed hybrid). Proposed C as a bake-off only:
  Albetros 1.1 primary legacy candidate, its 5518 fork as delta evidence, physical
  5517 primary client, and the preserved fresh foundation as safety/contract layer.
- Recorded confirmed English player-facing content, approved-FAQ-only Guide,
  central evidence-backed incident detection, six isolated class test profiles,
  two configurable daily runs, one shared Test Orchestrator, audited GM manual
  execution and strict Test/Main isolation.
- Mapped those future systems into existing Operations, Security, Observability/
  Audit, Community Workflow, Content and Tests/Simulation owners without adding a
  project, scheduler, dashboard source-of-truth or gameplay engine.
- Re-reviewed the existing loopback-only 5517 seed-observation procedure and its
  hash/safety boundaries. It is a valid observation method after endpoint setup,
  but it is not an endpoint editor, client launcher, authentication test or login.
- Compared the Albetros 1.1/5518 login, auth-crypto, DH, 1052, 1001 and 1006 paths.
  The relevant files are byte-identical, so 5518 adds no independent proof.
- Confirmed static 1059 and 1052 shape agreement and partial 1055 offset agreement.
  Documented the unresolved 1055 tail/length, unobserved game crypto transition,
  incomplete character/world sequence and unsafe legacy credential/parsing paths.
- Recorded the confirmed future Download-and-Run release acceptance requirement
  without starting installer, launcher or Server Manager work.
- Independently extracted the embedded official RSA public modulus from the exact
  hash-pinned 5517 `Conquer.exe` and strictly decrypted the original `Server.dat`:
  11 valid RSA/PKCS#1 type-1 blocks, valid GZip and a 38,819-byte XML document.
- Validated 109 XML rows (root + 14 groups + 94 servers). Every selectable row
  uses literal `208.96.34.46`; therefore `hosts` redirection is not applicable.
- Corroborated the format against official patch-5163 and local 6090 DATs, and
  pinned an MIT source reference whose 5517 fixture Git blob IDs exactly match
  the local 5517 EXE/DAT. No third-party binary/project was downloaded or run.
- Proved that safe custom-DAT generation for the untouched client is `BLOCKED`:
  the original private RSA key is unavailable, while generating a new key requires
  the prohibited EXE-modulus patch. Documented one client-byte-preserving Windows
  loopback-alias/portproxy candidate with explicit rollback as `NOT TESTED`.
- Recorded the confirmed Automatic Client Patch System release gate without
  implementing a Launcher or Patch System.
- Recorded the owner's isolated Windows 11 Hyper-V result: the hash-verified 5517
  copy opens `Play.exe`; Program Compatibility Assistant warns for Conquer Online
  (also reproduced in Windows Sandbox); Low Definition Start plus AutoPatch
  Bypass did not produce a gameplay window; afterward no Conquer, Play or
  AutoPatch process remained. Windows Error Reporting and the reported recent
  Program Telemetry check supplied no causal event. The VM stayed offline.
- Statically confirmed the 5517 launch chain without executing it: `Play.exe`
  constructs and ShellExecutes `AutoPatch.exe` with `blacknull`; `AutoPatch.exe`
  contains `Conquer.exe`, `blacknull` and a `CreateProcessA` launch path. This
  proves intended control flow, not which runtime branch occurred in the VM.
- Verified all direct custom Conquer imports and the inspected transitive
  `DataThread.dll`, `TqPackage.dll`, `C3_CORE_DLL.dll`, MFC42 and MSVCP60 files
  are present in the original archive. `Play.exe` itself opened, so its MFC42/
  MSVCP60 dependency set was loadable in that run. No complete Windows loader
  trace exists, so an unobserved dependency failure remains `NOT TESTED`.
- Confirmed the rendering chain imports `d3d8.dll`; the client text contains
  explicit Direct3D/display-acceleration initialization errors. Hyper-V display
  capability for the failed run was not captured, so graphics failure is
  `SUSPECTED`, not confirmed.
- Confirmed that startup code builds `%s\\NdSafeDll.dll`, calls `LoadLibraryA`,
  resolves `ScanFile` and `CheckFile`, and invokes them when available.
  `NdSafeDll.dll` imports service/device-control APIs and embeds two x86 NT-native
  drivers, `TQSTSYSB.SYS` (2008) and `TQATSYSB.SYS` (2009), with SHA-1
  Authenticode containers and legacy kernel interfaces including
  `KeServiceDescriptorTable`. Whether Windows 11 blocked or reached them in the
  reported run is `NOT TESTED`; the anti-cheat/driver path is only `SUSPECTED`.
- Compared the reserve clients without running them. Modified 5987 and 6090 use
  the same AutoPatch hash, identical embedded TQ driver payload hashes and a
  Direct3D 8 core; 5987 also lacks a materialized `Play.exe` in its distribution.
  Their newer game PE headers do not remove the observed startup risks, while
  their protocol/gameplay drift is higher. No alternative is proven better than
  5517 for Classic Evolution.
- Added `scripts/phase6/Invoke-5517StartupDiagnostic.ps1` for exactly one
  operator-confirmed, standard-user, offline `Play.exe` attempt. It fails closed
  on checkpoint/NIC acknowledgement, elevation or local-admin membership,
  connected guest networking, missing files or hash mismatch. It records UTC
  bounds, process start/stop/PID/lifetime/exit evidence, bounded Windows event
  channels, `dxdiag` display data, read-only TQ service/driver state and before/
  after hashes. It does not independently start AutoPatch, enter credentials,
  modify a client file, install a driver or alter Windows security.
- Inspected the preserved `5517DiagnosticEvidence_20261122.zip` without executing
  its contents. It has three run directories and exactly five files per run; all
  corresponding contents are byte-identical. Each run confirms disconnected
  guest networking, zero default gateways, eight matching pre-run client hashes,
  no matching pre-run TQ service/driver/candidate file, five queried event logs
  with zero events, one unavailable PCA log and the same Hyper-V dxdiag display
  summary. No process, post-run hash/driver, dxdiag-status or summary file exists.
- Confirmed that pipeline serialization silently omitted both empty process JSON
  arrays. Corrected only `Write-JsonFile` to use `ConvertTo-Json -InputObject`
  with explicit empty-collection acceptance, so an empty array is stored as
  `[]`. Made only the generated dxdiag temporary-file removal non-fatal with
  `-ErrorAction SilentlyContinue`. Client launch and process-monitoring logic are
  unchanged.
- Inspected preserved corrected-CANCEL archive
  `5517DiagnosticEvidenceFixed_20261122.zip`: seven valid files, disconnected
  network, eight matching pre-run hashes, empty process arrays as valid `[]`, no
  TQ service/driver and zero matching events. `dxdiag-display.txt` exists while
  dxdiag status, post-run state and summary remain absent. This disproves a
  `dxdiag -Wait` stall for that run and narrows the boundary to status-object/
  cleanup/function-return/status-serialization code. No script hash in the
  evidence independently proves which Windows script copy ran.
- Added standalone `scripts/phase6/Invoke-DxDiagStageProbe.ps1`. It never accepts
  a client path and has no client `Start-Process`; it refuses to run when Play,
  AutoPatch or Conquer is active, rechecks afterward, records UTC JSONL markers
  before/after every relevant stage, bounds DxDiag and raw-report waits at 30
  seconds by default, and performs temporary-file cleanup in a separate current-
  PowerShell process bounded to 5 seconds. It records cleanup completed/failed/
  timed-out separately and serializes a final probe summary.
- Verified the authentic Windows probe archive by its owner-supplied SHA-256
  `d3397aaef3ba09bd797d7220f81f8196008e3fb67886662748103a7d4d0034d2`.
  All 21 UTC markers are ordered through `PROBE_COMPLETED`; DxDiag exited 0,
  1,273 raw lines yielded 14 display lines, cleanup completed in a separate
  bounded process with exit 0/no remaining file, status serialization completed,
  and zero Play/AutoPatch/Conquer processes existed before/after. This proves the
  isolated Windows path, not 5517 startup compatibility.
- Replaced only the main diagnostic's direct in-process DxDiag temp deletion with
  a private 5-second bounded child-PowerShell cleanup matching the verified
  approach. Added `dxdiag-stage-markers.jsonl` around the DxDiag call, cleanup,
  return and `dxdiag-status.json` serialization. Cleanup state is included in the
  DxDiag status object. Existing client launch, WMI process tracking, hashes,
  Windows events and security gates are unchanged.
- Inspected the preserved bounded-CANCEL evidence. Cleanup completed with exit 0
  and `DXDIAG_RETURNED` recorded `Captured`; the final durable marker is
  `DXDIAG_STATUS_SERIALIZATION_STARTED`, while `dxdiag-status.json` and the final
  summary are absent. This confines the interruption to the existing
  `Write-JsonFile` conversion/write interval but does not identify which operation
  stopped or why.
- Added standalone `scripts/phase6/Invoke-DxDiagStatusJsonProbe.ps1`. It consumes
  only a preserved display-text file, reconstructs the exact minimal status-object
  shape used by the main diagnostic, records UTC markers immediately before and
  after `ConvertTo-Json`, `Set-Content` and read-back, bounds the child operation,
  preserves error evidence and refuses to run while Play/AutoPatch/Conquer is
  active. It contains no DxDiag or client launch path.
- Verified the authentic Windows JSON-only evidence archive by SHA-256
  `2906ca5b865a59469f80904c1f4b269dcefc5d031ca666998ea80edc19000ca5`.
  It contains exactly three files. The child recorded
  `CONVERT_TO_JSON_STARTED`, then the controller recorded `JSON_PROBE_TIMEOUT`
  124.8577686 seconds later; no completion marker or output JSON exists. The
  summary is `Failed`, has `ChildResult=null`, confirms the exact 14-line input
  and zero tracked client processes. Because the timeout marker follows both
  `Wait-Job` and synchronous `Stop-Job`, the evidence does not identify which
  operation consumed the interval and does not prove ConvertTo-Json as root cause.
- Added `scripts/phase6/Invoke-ConvertToJsonWithoutJobProbe.ps1`. It verifies the
  exact preserved input SHA/14-line count, reconstructs the same status object,
  and invokes its single conversion in a separate inherited-standard-user
  PowerShell process through .NET Process API. It contains no PowerShell Job or
  `Start-Process` command. It records child PID, UTC timestamps, elapsed times,
  exit code/errors, before/after conversion markers and bounded timeout/kill
  evidence without using JSON conversion for the controller summary.
- Verified the authentic Windows no-job evidence archive by SHA-256
  `33f4b4c9352c849bb304203f5ba79ba114bbeeab52df56fcc044081bfee85cd1`.
  Its four files pin the expected script/input hashes, Windows PowerShell path and
  14 input lines. The child exited 0, conversion completed in 147 ms, total time
  was 410 ms, JSON has the expected `Captured`/cleanup structure, no termination
  was attempted and no client/DxDiag process ran. Its stderr is only the benign
  PowerShell first-use progress CLIXML. This excludes general conversion/object
  failure, not a Job-runspace or long-lived-main-host interaction.
- Updated only the existing main diagnostic JSON writer with an optional marker
  path used by `dxdiag-status.json`. It now records literal durable UTC stages
  `DXDIAG_STATUS_CONVERT_STARTED/COMPLETED` and
  `DXDIAG_STATUS_WRITE_STARTED/COMPLETED` around the existing two operations.
  Existing outer serialization markers and JSON structure remain unchanged; no
  Job, probe, fixed machine path or parallel serializer was added.
- Verified the marker-enabled Windows CANCEL archive by SHA-256
  `fa5813bcc1c2f193346db86fe45d5e29d5694b8ef39031564cac9a3eb07986eb`.
  DxDiag cleanup completed with exit 0; the last marker is
  `DXDIAG_STATUS_CONVERT_STARTED`; eight before-hashes match, network is
  disconnected, process arrays are empty and summary/after evidence is absent.
- Verified the post-restart CANCEL archive by SHA-256
  `46743ca72737c1bed1238431e733741d6c235082bfb35f456df7df78f4c8ed81`.
  It reproduces the exact last marker. Seven comparable files are byte-identical
  to the prior attempt; only timestamps/temp GUIDs and the process snapshot differ.
  Restart reduced the PowerShell snapshot from seven processes to three but did
  not alter the stop, so stale process accumulation is not a sufficient cause.
- Updated only `Get-DxDiagDisplayEvidence`: the three result constructions that
  lacked Cleanup now predeclare `Cleanup=$null`; the later `Add-Member` was
  replaced with `$result.Cleanup=$cleanup`. The early missing-executable branch
  already had Cleanup and was not duplicated. JSON property order, fields and
  values remain `Status, ExitCode, Error, DisplayLines, Cleanup`.

The architecture invariants D-034–D-043 remain `CONFIRMED`. D-044–D-054 remain
`PROPOSED / awaiting approval`; none is `IMPLEMENTED` or `TESTED`. Confirmed
future/validation boundaries are D-055–D-066.

### Incomplete Work

- D-063 authorizes the bounded Albetros 1.1 + 5517 validation only. O-017 still
  has not selected a main legacy source, final client or A/B/C strategy.
- Physical 5517 startup has now been attempted by the owner, but no gameplay
  window persisted and no exact exit code, faulting module, Code Integrity,
  Service Control Manager or DirectX capability evidence was captured. The
  precise startup cause remains `UNKNOWN`.
- The three incomplete controlled evidence runs cannot establish whether
  `Play.exe` started: both process arrays were empty, their JSON files were
  omitted by the confirmed serializer defect, and `summary.json`/`RunError` is
  absent. Execution reached `dxdiag-display.txt` but stopped before
  `dxdiag-status.json`; failure of temporary-file cleanup matches that boundary
  but remains `SUSPECTED`, not proven. No after-hash/driver evidence exists.
- The Job-based JSON probe timed out, while the no-job conversion passed on
  Windows. The marker-enabled main diagnostic reproduced the conversion boundary
  twice, including after restart. The Cleanup-predeclared main script has not run
  in Windows; no new diagnostic, DxDiag or client attempt is authorized without
  owner approval.
- TCP, protocol handshake, authentication, character selection, world entry and
  movement remain `NOT TESTED`; the VM was intentionally offline. The Windows
  loopback-alias/portproxy dry run also remains `NOT TESTED` and must wait until
  startup is understood.
- No permitted writable `Server.dat` method exists for the untouched EXE. The
  file is readable/validatable, but re-signing requires the unavailable official
  private key; client modulus patching remains outside the authorized boundary.
- Albetros overall reuse rights, all third-party dependencies, clean compile-
  readiness, database/data migration and runtime behavior remain unproven.
- The two exact Drive 5165 objects are metadata-confirmed at 318,091,319 bytes
  each, but raw download is blocked by the connector's 256 MiB limit. No checksum
  or archive bytes were returned; equality and contents remain unknown. Other
  Drive-only labels are also not locally hashed or inspected. CoEmu remains
  blocked by encrypted headers.
- Automatic detection, incident store/dashboard, Test Orchestrator/scheduler,
  six agents, Guide FAQ/log and new RBAC permissions are design only.
- O-016 and Item Kernel D-044–D-054 remain outstanding; the approved Accounts
  slice does not approve or implement Item persistence.

### Verified Tests

- Real PostgreSQL 18.7 integration: Npgsql 10.0.4 applied one checksummed
  migration, stored and read hashed accounts, and verified correct/wrong passwords.
  Five PBKDF2 unit cases, one store-reopen integration, one pre-restart write and
  one post-restart read/authentication check passed.
- The pre/post restart checks ran in separate test processes with a real database
  container restart between them. The post-restart AuthenticationService issued
  a one-use Handoff ticket. SQL evidence reported two account rows, one migration,
  all hashes in the versioned PBKDF2 format and no persisted plaintext test password.
- Existing Authentication suite: **10/10 PASS**. Targeted Accounts/Server Release
  builds: `PASS`, 0 warnings/errors. Npgsql 10.0.4 targets net10.0 and declares
  the PostgreSQL license expression.
- Locked restore and full Release build of all **22 projects**: `PASS`, 0 warnings
  and 0 errors.
- Targeted authoritative Server Release build and real framework-dependent
  publish: `PASS`, 0 warnings/errors. Published `server.json` and `gmtest.json`
  are loaded from the app installation root while the process runs from an
  unrelated working directory; their source/publish SHA-256 pairs match exactly
  (`eeaeca4e...` and `dd2c03d6...`).
- Existing smoke harness: **27/27 PASS**. The published Server apphost resolved
  the real database, applied/validated its migration, emitted one
  `server_bootstrap_started`, bound `127.0.0.1` on a disposable port, accepted a
  real TCP connection, returned protocol-neutral EOF, then handled real SIGINT
  through `StopAsync`, emitted `server_bootstrap_stopped`, exited 0 and left the
  port closed.
- A missing database secret was rejected before TCP bind/startup; the selected
  port remained immediately re-bindable.
- Process-negative checks rejected an unsafe project compatibility claim, a
  public realm, an unsupported `0.0.0.0` bind option and an occupied port before
  any successful startup event. The config-failure ports were immediately
  re-bindable by the harness.
- Relevant automated suites rerun: Core **36/36 PASS**, Operations **22/22 PASS**
  and Transport **25/25 PASS**; total **83 PASS**, 0 failed, 0 skipped. These are
  unit/in-process integration evidence; the published smoke above is the real
  process/socket evidence.
- Targeted GMTest Release build: `PASS`, 0 warnings and 0 errors with the locked
  .NET 10 SDK and `--no-restore`. Real `dotnet publish`: `PASS` into an isolated
  directory; packaged realm SHA-256 exactly matched the source
  (`dd2c03d61234193fab69f5e42c00a846f0a326716739a6650dbb02d0c0a884a3`).
- GMTest cases remain included in the same **27/27** harness run. The
  framework-dependent published
  GMTest apphost started from an unrelated working directory using the workspace
  .NET runtime through `DOTNET_ROOT` and only its packaged default config, bound
  a disposable loopback port, accepted one real TCP socket and sent an 8-byte
  packet whose little-endian length/type were `8/1059`.
- Sanitized process audit was present for startup, transport, seed observation,
  clean client EOF/completion and `gmtest_5517_probe_stopped`. A real SIGINT
  activated the existing cancel handler/`StopAsync`, returned exit 0 within the
  seven-second harness bound and the listener rejected a subsequent connection.
- Separate process checks rejected `isPublic=true` and malformed realm JSON with
  exit 2 before a startup event/bind; each selected port could be rebound by the
  harness. An occupied loopback port also failed safely with exit 2 and no
  startup event. These are Linux process/runtime results; Windows Ctrl+C remains
  a later platform packaging check, not silently claimed here.
- Previous recorded evidence remains 214/214 automated tests PASS, 0 failed and
  0 skipped, plus 17 older Server CLI checks. These validate only the existing
  foundations documented in `verification/RESULTS.md`.
- The unrelated Gameplay, AntiCheat, Handoff and protocol suites were not repeated;
  their previous evidence was not re-dated. No Character, Item, backup/restore or
  physical-client test ran.
- Official Microsoft PowerShell 7.5 container, isolated with `--network none` and
  no mounted client: whole-file parser `PASS` with 0 errors; empty-array JSON
  `PASS` as exact `[]`; single-object JSON round trip `PASS`; mocked dxdiag helper
  `PASS` with `Status=Captured` while a simulated non-terminating cleanup error
  did not abort. The first harness attempt was inconclusive because Linux lacked
  `$env:TEMP`; after setting only the harness TEMP, the same isolated test passed.
  Windows PowerShell/Windows filesystem behavior remains `NOT TESTED`.
- New DxDiag-only probe in the same networkless official PowerShell 7.5 container
  with no client mount: whole-file parser `PASS` with 0 errors; static AST found
  two `Start-Process` calls and zero client-executable launch calls; tracked
  client process count 0; empty JSON `PASS`; bounded normal cleanup `Completed`;
  simulated bounded cleanup branch `TimedOut`; required cleanup markers `PASS`.
  The first timeout harness attempt was invalid because its mock returned Boolean
  from the real method's void overload; correcting only that temporary mock made
  the same probe test pass. No Windows DxDiag or client was executed.
- Owner-run Windows DxDiag-only probe: `TESTED / PASS` for this narrow path only.
  Result `Completed`, error null, DxDiag exit 0, cleanup `Completed`, raw file
  absent, status JSON complete, and no tracked client process before/after.
- Corrected main script in networkless official PowerShell 7.5 container with no
  client mount: parser 0 errors; AST found three `Start-Process` calls, exactly
  one unchanged `$playPath` call and no explicit AutoPatch/Conquer launch;
  empty-array JSON `PASS`; mocked DxDiag capture exit 0; bounded cleanup
  `Completed` with no remaining file; status JSON round trip `Captured` with
  cleanup evidence; simulated timeout `TimedOut`; required durable markers
  present. Top-level script and client launch were not executed.
- New JSON-only probe in the same networkless official PowerShell 7.5 container,
  using the preserved 14-line `dxdiag-display.txt`: parser 0 errors; no
  `Start-Process` call and no DxDiag executable reference; success path completed
  conversion, write and read-back with `Status=Captured` and cleanup
  `Status=Completed`; missing-input error was preserved; simulated timeout was
  preserved with its timeout marker; zero tracked client processes before/after.
  This is an isolated Linux-container PowerShell test, not a real Windows result.
- Owner-run Windows JSON-only probe: `TESTED / FAILED` for the Job-based isolation
  path. Exact input hash/14 lines and zero client processes are confirmed. The
  child completion marker/output JSON are absent; controller timeout/error and
  summary survive. The combined conversion/Wait-Job/Stop-Job boundary is known,
  but the responsible operation remains `UNKNOWN`.
- New no-job probe in a networkless, read-only official PowerShell 7.5 container
  with no client mount: whole-file parser 0 errors; zero Job/`Start-Process`
  commands; exactly one `ConvertTo-Json`; exact input SHA and 14 lines; separate
  child process exit 0 in 263 ms; required start/completion markers present;
  reconstructed `Captured` object and cleanup fields valid. An independent
  30-second sleep process did not exit before its 250 ms mock limit and was
  terminated/confirmed by .NET Process in 255 ms total. This is isolated/mock
  evidence, not a Windows VM result.
- Owner-run Windows no-job probe: `TESTED / PASS` for the exact conversion-only
  boundary. Expected script/input hashes, 14 lines, Windows PowerShell, child PID,
  exit 0, 147 ms conversion, 410 ms total, both markers, valid JSON and zero
  client processes are confirmed. This is not a main-diagnostic or client test.
- Corrected main diagnostic in a networkless, read-only PowerShell 7.5 container
  with no client mount: whole-file parser 0 errors; the exact 14-line status object
  retained its JSON/cleanup shape; empty arrays remain exact `[]`; the four
  markers appeared once and in order. Simulated conversion failure stopped after
  `CONVERT_STARTED`; simulated Set-Content failure stopped after `WRITE_STARTED`.
  No new Start/Wait/Stop-Job command exists, both historical WMI subscription
  `Remove-Job` calls remain, and no DxDiag/client/top-level script was executed.
- Owner-run marker-enabled main CANCEL: `TESTED / INCOMPLETE` twice. Both runs
  reached captured DxDiag plus completed cleanup/exit 0 and then stopped after
  `DXDIAG_STATUS_CONVERT_STARTED`; the second followed a VM restart. Neither is a
  client test, neither produced summary/after evidence, and neither proves a
  ConvertTo-Json exception, hang or process termination mechanism.
- Cleanup-predeclared function in a networkless, read-only PowerShell 7.5
  container: whole-file parser 0 errors; exactly three new null predeclarations,
  no Add-Member in the function and one direct assignment. Mocked
  missing-executable, missing-report, captured and Start-Process-failure branches
  all retained exactly one Cleanup property and identical root/cleanup JSON
  fields/order; captured retained all 14 display lines. No DxDiag/client ran.
- Owner-run Windows 11 startup observation: `TESTED` only for hash verification,
  launcher display, PCA warning and disappearance of the three named processes.
  It is not a gameplay, TCP, handshake, login or compatibility PASS.
- `Prepare-GMTest.ps1`, the loopback observation host, endpoint redirect and all
  physical network/protocol stages remain `NOT RUN / NOT TESTED` in the supplied
  Windows evidence.
- Runtime ladder: physical TCP `BLOCKED / NOT RUN`; protocol handshake,
  authentication, character selection, world entry and movement `NOT TESTED`.
  The 1059/1052 findings are static matches, not passed runtime stages.
- New offline endpoint-format validation: exact 5517 EXE/DAT RSA extraction,
  strict padding, GZip and XML hierarchy checks `PASS`; official patch-5163 and
  local 6090 read-only corroboration `PASS`. These are static/file-format tests,
  not Windows, network or client-runtime tests.
- New static startup checks: PE headers/imports, launch-string cross-references,
  dependency presence, D3D8 chain, Authenticode containers and embedded-driver
  carving/identity checks `PASS`. No supplied EXE, DLL or carved driver was run.
  The 214 automated tests/build were not repeated because no code changed.

### Known Problems

- Legacy sources repeatedly lose fragmented frames or ignore partial sends, use
  weak/plaintext credential paths, global mutable state, SQL/file persistence and
  old native/x86 dependencies.
- Korolos includes combat Potency effects and third/fourth Reborn NPC paths;
  Redux lacks Ninja and map payloads; CSV3 requires a client password hook and a
  missing CO2_CORE_DLL while coupling Chi into combat; Albetros includes unwanted
  Monk behavior and an incomplete persistence transition.
- No legacy source has a passing build, runtime, database, load or physical-client
  result in this project. Static `IMPLEMENTED` is not `TESTED`.
- `ClassicEvolution.Server` now composes persistent Accounts, Authentication,
  Handoff, Core, Operations and Transport. It deliberately has no selected
  protocol adapter, login packet/response, Character, World or gameplay runtime.
- The Server and GMTest publishes are framework-dependent. Their apphosts require
  a compatible .NET runtime and passed with the approved workspace runtime.
  Self-contained/Windows packaging remains a later release decision and was not
  added to this bounded milestone.
- Existing blockers remain: no Character/Item persistence, database backup/restore
  proof, world/gameplay runtime or durable central audit; the client endpoint/login
  codec and final source/client selection are unresolved.
- The exact 5517 address is a literal public IPv4 value. Client-file-preserving
  redirection therefore needs isolated OS routing/proxy state and administrator
  privileges; it has not been proven on Windows 11.
- Program Compatibility Assistant's warning is a confirmed compatibility signal,
  not proof that Windows blocked execution. The absence of WER evidence also does
  not prove a clean exit. The observed disappearance can represent controlled
  termination, loader failure, graphics initialization failure, security/driver
  rejection or a crash that produced no collected event; current root cause is
  `UNKNOWN`.
- The three new evidence directories stop after `dxdiag-display.txt`. The
  empty-array serializer defect is `CONFIRMED`; dxdiag temporary-file cleanup is
  only the evidence-compatible `SUSPECTED` abort point because no exception or
  summary survived. A `dxdiag -Wait` stall is not supported: the display file is
  written only after that wait returned.
- The corrected `CANCEL` evidence reproduces the same boundary. A simple
  non-terminating cleanup error was already suppressed, so remaining candidates
  are a blocking/terminating cleanup condition, exit-code/status-object access,
  status serialization, external interruption or a non-identical Windows script
  copy. None is yet `CONFIRMED`.
- The isolated Windows probe eliminates inherent DxDiag wait, exit-code read,
  display write, child-process cleanup and status serialization failures for its
  controlled path. The old main-script failure remains `SUSPECTED` as an
  in-process cleanup/interruption interaction until the corrected main `CANCEL`
  run completes; it is not a confirmed 5517 startup cause.
- The bounded-CANCEL evidence further narrows the stop to the interval after
  `DXDIAG_STATUS_SERIALIZATION_STARTED` and before the file is visible. Whether
  `ConvertTo-Json`, `Set-Content` or an external interruption is responsible is
  still `UNKNOWN`; the attempted Job-based JSON-only probe could not distinguish
  them because its own lifecycle timed out.
- The Windows JSON-only run does not complete that distinction: its timeout marker
  is written only after synchronous `Stop-Job`. The 124.8577686-second interval
  therefore covers conversion plus `Wait-Job` and `Stop-Job`; `Remove-Job` cannot
  explain it because the final controller/summary work completed milliseconds
  afterward. A roughly 120-second Stop-Job lifecycle delay is `SUSPECTED`, while
  the cause of the Job child's missing completion remains `UNKNOWN` despite the
  successful no-job Windows conversion.
- The no-job Windows PASS now excludes the exact object and ConvertTo-Json as a
  general host failure. It does not determine why the Job child failed to reach
  its completion marker or whether `Wait-Job` versus synchronous `Stop-Job`
  consumed the roughly 125-second interval. The main markers now place both
  controlled main stops inside conversion, but do not identify the mechanism.
- The marker-enabled main process stopped at conversion in two controlled runs,
  including after restart, but there is still no correlated main PID/exit/thread
  evidence. Source analysis shows only scalar/string-array PSCustomObject data.
  The one concrete construction difference from the successful no-job object was
  late Cleanup insertion through Add-Member; it is `SUSPECTED`, not confirmed.

### Files Changed

This task adds `ClassicEvolution.Accounts` and its test project, updates the
existing Server composition root and smoke harness, records one locked Npgsql
package and one compiled checksummed migration, and updates the relevant status,
ownership, roadmap, decision, verification and manifest files. No Character,
World, gameplay or client file changed.

### Next Exact Action

Stop after the authenticated browser transport session slice. The next
concrete task requires separate owner approval: prove a real Windows Conquer
client can start and reach the existing GMTest login listener in a safe isolated
environment, using the previously preserved 5517 or another evidence-backed
client candidate. Do not install obsolete Flash/drivers, patch binaries, bypass
security or claim a working native game login before a real client test.
Browser character/world/gameplay implementation remains a separate scope.

### Blocked Items

- Final server/client choice and any legacy adoption: `BLOCKED` by O-017 plus
  rights/dependency/runtime/client evidence.
- Authoritative startup and persistent Accounts/Authentication composition are
  complete. Login/game protocol handling remains `BLOCKED` on selected/captured
  packet, crypto and real-client evidence.
- 5165 static qualification: `BLOCKED` before V0 because the approved authenticated
  raw downloads exceed the connector limit. SHA-256 equality, 7-Zip integrity,
  internal version/EXE, Flash gate, Ninja/maps, protocol evidence and reuse rights
  remain unknown.
- Real client path: `BLOCKED` first by the unknown immediate startup exit, then by
  Windows validation of the proposed loopback alias/portproxy. Network/login work
  must not be mixed into the startup diagnostic.
- Controlled diagnostic classification is `BLOCKED` on the Cleanup-predeclared
  main Windows `CANCEL` result. Prior runs remain preserved and do not prove
  startup or root cause.
- Guide, incident detection, Test Orchestrator, six agents and dashboards:
  `BLOCKED` by implementation approval, durable Test realm/data/audit and O-018
  operational details.
- Item Transaction Kernel v1: still `BLOCKED` by O-016 and its exact provider/
  package/test-provisioning selection.
- All later gameplay/economy/content systems remain outside this evaluation.

### Required User Approvals

1. Review this completed Server Iteration 2 checkpoint. A client login adapter or
   any Character/World work requires separate explicit approval.
2. After startup cause/result classification, separately decide whether 5517
   remains the runtime candidate. Endpoint redirection and the physical seed
   observation remain later approvals, not part of the diagnostic.
3. O-017 later selects or rejects Albetros 1.1 as the main source and selects the
   final client/strategy only after runtime, dependency, rights and safety gates.
4. Later O-018 choices: exact two daily UTC times, execution capacity/timeouts,
   durable incident/test storage, agent protocol level, dashboard technology,
   privacy/retention and root-cause/Guide publication authority.
5. O-016 and D-044–D-054 remain a separate unapproved package exactly as at
   checkpoint `efe5c54`.

## Development pause — CONFIRMED

- Current project phase: **GAMEPLAY DESIGN AND ARCHITECTURAL EVALUATION**.
- New development phases and implementation are paused by owner instruction.
- The current Server Iteration 2 commit is the last successful **code** checkpoint.
  The implementation pause resumes after this explicitly approved slice.
- Do not start the `Server.dat` writer, real-client adapter, persistence, world,
  movement, Old Jump or any later system until the owner gives a separate order.
- Existing confirmed Classic 5165 gameplay and 5065-style Old Jump goals remain
  unchanged.
- Evolution Stages, economy values/progression, Boss systems, Guild Wars and
  PvP/PvE events remain design work requiring definition, comparison and owner
  approval before implementation. Existing proposals/backlogs are preserved but
  are not promoted to `CONFIRMED`, `IMPLEMENTED` or `TESTED`.
- Gameplay rules, progression, economy, event catalogue and long-term vision will
  first be discussed and approved in ChatGPT. Only explicitly approved results
  will later be transferred to Codex for documentation and separately authorized
  implementation.

## Audit and roadmap correction — COMPLETED DOCUMENTATION WORK

- `PROJECT_AUDIT_MATRIX.md` now classifies the real state into implemented/tested,
  implemented but not runtime-tested, infrastructure only, design only, missing
  and final-client-dependent work.
- `ROADMAP.md` now has separate Technical Development (TD-0–TD-11) and Game
  Design (GD-0–GD-11) workstreams. Every area has prerequisites, acceptance
  criteria, status and dependencies. No new phase was started.
- New class/combat/hunting directions are recorded in `GAMEPLAY_BALANCE.md`; exact
  roles, combat formulas and numerical targets remain open.
- Event legitimacy, bug-report and suggestion workflows are recorded in
  `COMMUNITY_GOVERNANCE.md`; none is implemented.
- Evolution documentation no longer requires a fixed time floor. Community
  progress plus readiness, balance review and public community/individual progress
  overview are confirmed governance directions. Stage cap rows remain proposed.
- VIP/manual/Auto Hunt and class-farming evidence requirements were added without
  inventing rates. `90%` remains only a proposed Auto Hunt simulation input.
- No C# source, project file, test, configuration or previously recorded
  verification artifact was changed. No unknown binary was run.
- The 214 tests were **not rerun** because this checkpoint changes documentation
  only. Their previous result remains 214 passed, 0 failed/skipped; it is not
  re-dated or presented as new evidence.

## Corrected phase interpretation

| Historical area/checkpoint | Accurate current status |
| --- | --- |
| Static source/client audit | Completed for available static evidence; final client, rights and runtime compatibility remain open |
| Phase 5 GMTest/TCP | Tested infrastructure foundations only; no durable/provisioned GMTest realm and no full Conquer login stack |
| Phase 6 First Real Client Connection | Seed-observation probe completed; the named real-client milestone was **not reached** |
| Gameplay foundation | Narrow pure policies tested; combat, skills, monsters, items, progression and Reborn runtime missing |
| Admin/configuration | In-memory tested foundation; no durable operational admin system |
| Evolution/Event/Boss/Guild/PvP/PvE | Design/backlog only; no runtime phase started |

Checkpoint labels and commits remain preserved. The correction narrows their
meaning; it does not rewrite Git history or remove their valid component evidence.

## Newly aligned gameplay decisions

### CONFIRMED direction

- all six classes require strengths, weaknesses and counterplay; Archer Fly cannot
  dominate PvP unfairly while Archer keeps hunting and pole/structure utility;
- play-to-win, with no purchase of direct combat power;
- Evolution uses community progress/readiness without a mandatory fixed interval,
  needs per-stage balance review and public community/individual progress overview,
  and never uses routine character wipes;
- VIP1–3 and VIP-only Auto Hunt remain; manual hunting keeps normal drops, active
  Auto Hunt has a small penalty, and total farming yield must be simulated;
- class leveling/farming evidence includes EXP/hour, monsters/minute, damage,
  drops, Silver and Reborn progress;
- current event design requires at least two legitimate players with different
  public IPs plus account/session checks; IP alone is not identity proof and no
  automatic reward is issued when the gate fails;
- bug reports follow logs→verification→reproduction→testing→admin review, with
  optional manual reward only after confirmation;
- suggestions are recorded, with optional manual reward only after actual
  implementation and testing.

### Still PROPOSED / UNDER REVIEW

- exact Stage 1–5 limits and readiness/community targets;
- EXP/drop rates, upgrade recipes/materials and success/failure behavior;
- combat formulas, class roles/values and Reborn-combination tuning;
- VIP Auto Hunt time, entitlement details and final drop penalty (`90%` is a test
  scenario only);
- Boss, PvP, Guild War, PvE, bug and suggestion reward values/types;
- final client and full protocol adapter;
- Stage 6+ and +10/+11/+12 or Minus beyond -5. The current confirmed cap remains
  +9/-5 until a new explicit decision.

The existing confirmed class list, Taoist level-40 choice, maximum two Reborn,
Water-110/other-120 First Reborn, level-130 Second Reborn, free class choice,
display-only Potency and 5065-style Old Jump target are unchanged.

## 5517 startup root-cause classification

| Area | Status | Evidence-bounded conclusion |
| --- | --- | --- |
| Windows startup observation | `TESTED` | Hash-verified copy; `Play.exe` displayed; PCA warning shown; Low Definition Start + AutoPatch Bypass yielded no persistent gameplay window/process; VM offline |
| PCA warning | `CONFIRMED` warning / block `UNKNOWN` | A warning is not proof that PCA or Windows blocked `Conquer.exe` |
| Crash versus normal/controlled exit | `UNKNOWN` | No exit code, Application Error, faulting module or causal WER event was captured; process disappearance proves neither case |
| Launcher chain | `TESTED` static | `Play.exe` ShellExecutes `AutoPatch.exe blacknull`; AutoPatch contains a `CreateProcessA` path for `Conquer.exe ... blacknull`; actual runtime branch was not traced |
| Offline patcher dependency | `SUSPECTED` contributor | AutoPatch has fixed network/update paths and the VM was offline, but bypass was selected and no patcher exit/error trace identifies it as the game-start failure |
| Missing runtime/DLL | Direct files `CONFIRMED PRESENT`; loader result `NOT TESTED` | Inspected direct and transitive client DLLs are present; launcher success weakens its own MFC-runtime hypothesis, but no game image-load trace exists |
| Direct3D/display | D3D8 dependency `CONFIRMED`; failure `SUSPECTED` | `C3_CORE_DLL.dll` imports `d3d8.dll`; client resources define D3D/display-acceleration failures; failed VM's `dxdiag` capability was not captured |
| Legacy anti-cheat/driver | Load path/payloads `CONFIRMED`; Windows block `SUSPECTED / NOT TESTED` | Conquer loads `NdSafeDll`, resolves/calls scan functions; DLL contains service/device-control code plus 2008/2009 x86 driver payloads with SHA-1 Authenticode containers and legacy kernel interfaces; no Code Integrity/SCM event proves rejection |
| 5987/6090 as startup replacement | Static comparison `TESTED`; runtime `NOT TESTED` | Both retain the same AutoPatch, identical embedded driver payloads and D3D8 rendering core; later protocol/content drift is greater, so neither is proven safer or better aligned |
| Exact root cause | `UNKNOWN` | Evidence does not yet select Windows compatibility, launcher, graphics, anti-cheat/driver, dependency failure, crash or controlled exit |

## Current conclusion

The earlier fresh-core selection is superseded by the current `UNDER REVIEW`
foundation decision. The fresh 22-project solution is the only tested foundation;
Albetros 1.1 remains the proposed primary legacy candidate,
its 5518 fork is delta evidence, physical 5517 remains the primary client test
candidate and modified 5987 remains reserve. No source/client pair is final.
Classic 5165 gameplay and 5065-style Old Jump remain unchanged.

We are closer to a real connection because the exact RSA/GZip/XML `Server.dat`
format and every configured endpoint are read-only verified, and a narrow client-
byte-preserving Windows network redirect is specified. The first real startup
attempt now stops earlier: the launcher opens, but no gameplay window/process
persists and the cause is `UNKNOWN`. We are **not at a real login**: the redirect
has not run and no TCP, credential request or authentication was observed.

## Continuation and project evidence

- Phase 6 started from clean Phase 5 checkpoint `ee8fcbc`; all 17 prior projects,
  201 tests, documentation and decisions were preserved.
- The solution now contains **22 projects**. Iteration 2 added only the sole
  Accounts adapter and its real-database tests; the preceding 20 projects remain
  preserved.
- Codex executed no legacy project, client, launcher, EXE, DLL, SQL or script;
  its evidence remains data-only extraction/disassembly. Separately, the owner
  has now run the hash-verified 5517 `Play.exe`/startup path in an isolated,
  offline Windows 11 Hyper-V VM as recorded above.
- Guild Wars, bosses, VIP runtime, Reborn runtime, Evolution Stages and events
  remain intentionally untouched.

## Phase 6 implemented

### Physical 5517 static evidence

- `Conquer.exe` SHA-256 remains
  `b6ba5ab8573ec073ea271f57b16fa14de1c67bfb44efd5aa7cfbfc0d3b488a62`.
- Its type `1059` handler reads a 32-bit seed at offset 4, calls `srand`, then
  `rand` 16 times. Independent sources agree on the exact eight-byte message.
- Its type `1055` handler reads 32-bit fields at offsets 4/8, port at 12, another
  value at 16 and address at 20, then uses address/port for the game connection.
- Its decrypted type `1052` builder declares 28 bytes, with 32-bit fields at 4/8
  and 16 opaque bytes at 12.
- Exact login request construction remains unproven. Legacy `1055` response
  implementations conflict at 32/52/54/82 bytes. Physical crypto strings confirm
  families, not DH layout, key/IV order or state transitions.
- Full-archive text inspection showed `StartGame.ini` selects `zftqat/TQAT.exe`
  and does not configure the account endpoint; `GameServer.ini` is empty.
- Endpoint-format follow-up strictly decrypted the exact original `Server.dat`
  without modifying it: 11 valid RSA-2048/PKCS#1 type-1 blocks, valid GZip,
  38,819-byte XML, 109 rows. All 94 selectable endpoints use literal
  `208.96.34.46`; ports are 9959/9960/9963/9964.

### Evidence-bounded adapter and host

- `ClassicEvolution.Protocol5517` encodes only the confirmed eight-byte type
  `1059` seed and strictly parses only an already-decrypted 28-byte type `1052`
  body. Unknown field semantics remain opaque.
- `LoginObservationSessionHandler` sends the seed with partial-send handling,
  counts arbitrary fragmented reply bytes, zeroes receive buffers and stops on
  EOF, timeout or 4096-byte cap. It never stores/logs payload, credential, seed,
  token, hash or key.
- Unknown/malformed reply bytes are recorded only as opaque observation. They are
  never reported as authentication or compatibility.
- `ClassicEvolution.GMTest` reuses the Phase 5 realm loader, TCP listener/session
  supervisor and limits. It hard-codes `127.0.0.1`, has no public bind option,
  writes sanitized JSONL and shuts down on `Ctrl+C`.
- The host deliberately has no account store, credential decoder, auth call,
  `1055` encoder, game redirect/listener, client launcher or `Server.dat` writer.
  This is the exact safety boundary imposed by currently verified evidence.

### Windows 11 procedure

- `scripts/phase6/Prepare-GMTest.ps1` checks Windows 11, SDK 10.0.404, version
  5517 and exact hashes for `Conquer.exe`, `Server.dat` and `version.dat`; it then
  validates only reviewed fresh code. It never executes the client.
- `scripts/phase6/Start-LoginObservation.ps1` starts the loopback-only host and
  writes only sanitized ignored logs under `artifacts/gmtest/phase6`.
- `docs/PHASE_6_WINDOWS_GMTEST.md` gives exact commands, stop conditions, expected
  outputs and evidence meanings. It prohibits public exposure, real credentials,
  unknown editors/launchers and automatic client execution.

## Actually tested

- Phase 6 locked restore at that checkpoint: **PASS**, all then-existing 20
  projects. Iteration 2 separately restored and locked Accounts/Server changes.
- Full Release build: **PASS**, 0 warnings / 0 errors.
- All **214 automated tests**: **PASS**, 0 failed / 0 skipped.
  - existing: Core 36, Protocol5165 24, Gameplay 48, AntiCheat 26,
    Transport 25, Handoff 10, Authentication 10, Operations 22;
  - new Protocol5517: 13.
- New tests cover exact seed bytes, strict decrypted connect shape, rejected
  lengths/types, partial seed sends, fragmented opaque replies, EOF disconnect,
  idle timeout, observation cap, unknown input and absence of credential-like
  content from serialized audit.
- One new test uses a real IPv4 loopback `TcpSessionServer` connection. It proves
  seed delivery and sanitized fragmented-byte observation, **not** a client login.
- The new GMTest host `--help` path ran successfully. Existing 17 offline server
  CLI checks were not repeated because `ClassicEvolution.Server` did not change.
- Platform: Debian 13 linux-x64, .NET SDK 10.0.404/runtime 10.0.15.
- Windows 11 preparation/observation scripts: authored/static-reviewed,
  **NOT REPORTED RUN** in the new evidence.
- Physical 5517 launcher/startup: **TESTED only to immediate process exit**;
  gameplay screen absent, exact root cause `UNKNOWN`.
- Physical TCP/login/redirect/game/world: **NOT RUN / NOT TESTED**.

Current evidence is `docs/verification/phase6_protocol5517_targeted.trx` plus
nine `phase6final_*.trx` files. Older Phase 1–5 evidence remains historical.

## Exact login stop point

There are two sequential blockers:

1. **Before physical TCP:** startup currently exits without a persistent gameplay
   process for an unknown reason. Direct file editing is also cryptographically
   blocked and binary patching is prohibited. The client-byte-preserving Windows
   loopback alias/portproxy method remains `NOT TESTED` and is deliberately
   deferred until startup evidence is resolved.
2. **After the first seed:** if the client reaches the probe, the server can send
   exact type `1059` and safely prove whether reply bytes arrive. It cannot yet
   determine the request length/fields, decrypt a password, call the existing
   authentication service or encode a safe `1055` response. Consequently no
   handoff, game DH exchange, character selection or world entry is possible.

Therefore the answer to “does 5517 connect?” remains **NOT TESTED**, not yes/no.
The real startup attempt never reached a reported TCP stage; the earlier
synthetic loopback PASS is not a physical-client result.

## What remains

All items below are technical gaps, not active instructions; they remain parked:

- First run one separately approved offline direct-start diagnostic that captures
  process exit code, bounded Windows events and Direct3D capability without
  changing client, compatibility or security state.
- Only after startup is classified, execute the documented no-client Windows
  network-redirection dry run and prove rollback.
- After separate approval, run `Prepare-GMTest.ps1`, re-apply the narrow redirect,
  then start the physical client in a private/host-only environment and return
  only sanitized evidence.
- Once reply bytes are observed, derive and independently confirm request length,
  login cipher and total `1055` response shape from deliberately non-secret test
  input; add captured/redacted vector and negative-state tests.
- Then connect the adapter to existing authentication contracts, add synthetic
  persistent account/password/attempt-limit migrations and issue one-use handoff.
- Confirm game redirect/DH before character creation/selection, Twin City,
  movement/jump and finally measured 5065 Old Jump.

## Parked gameplay-design recommendation

The corrected order recommends a **documentation-only Class Balance & Combat
Design v1 decision matrix** before any new code: roles, strengths, weaknesses,
counterplay, Archer Fly/structure behavior, shields/healing/Stigma, range/
cooldowns, Reborn-combination risks and measurement fixtures for all six classes.
Exact formulas are a later decision. This task has not started.

## Controlled endpoint validation — offline slice complete

The owner authorized bounded validation, not implementation. Read-only format and
endpoint extraction are complete; the original client files are unchanged.
Writable-DAT configuration is cryptographically blocked under the no-binary-patch
rule. A later owner-run startup attempt did launch the verified path but stopped
without a persistent gameplay process; it did not test networking. Isolated
Windows redirection remains documented but `NOT TESTED`. No adapter, source merge
or gameplay work begins from this status update.

## Isolated GMTest logical PostgreSQL recovery drill — REAL DATABASE TESTED (2026-11-25)
- Reusable Node built-in-only tool `tools/verify-isolated-gmtest-restore.cjs` runs only on isolated native fixture DB names and local test PostgreSQL; requires new output directory and process PGPASSWORD, no credential literals, no destructive SQL, no restore over existing source. Uses pg_dump custom archive, creates unique restore DB, pg_restore exit-on-error/single-transaction, compares sorted full-row hashes/counts per public table before/after and source unchanged; hashes of sensitive rows stay in local process memory.
- Actual local drill on Ambaroski after combined Trade/Shop test: source classic_native_825bd22ff358, fresh destination classic_restore_dd55e602b0e0, 11/11 tables and 30/30 rows identical. Includes two Accounts, two Characters, 12 migration records, two equipment moves, one EXP grant, two items, one purchase, one sale, three Silver entries, two trade offers, two warehouse moves. Archive 29671 bytes SHA256 9cb09b92030c057647ff0a9b3fb15c9f3a7ceb0b95b237ca971736ef4c94f200. Local-only RestoreProof/restore-proof.json and isolated-fixture.dump; test backup and private wrapper not committed. Initial local wrapper lacked fs/path setup; corrected and test exit 0 (5.89 s).
- Scope: quiescent synthetic data logical backup/restore only. No production DB, offsite, PITR, live concurrent capture, schema fingerprint/sequence equality, application login against restored DB or automatic scheduler proof. Preserve restored DB for evidence; no wipe. Next recovery acceptance gate: actual application login/readback against restored isolated DB.
