# QUEUE (take the first OPEN unit; one unit is one small change)
1. B1 [OPEN] scripts\Build-ClassicEvolutionBaseline.py (copy_owned) refuses every source file that differs from its old copy outside this folder, except three launcher files. Any F unit would stop there with "Unreviewed source drift". The source here is the only one that counts, so report the changed files instead of failing; Git and the review in Work.ps1 finish keep the record.
2. L3 [OPEN; running it needs the owner's administrator click] Put 184.175.115.24/32 on this PC's own loopback interface until the next restart (New-NetIPAddress, ActiveStore) with one script and one undo, and let the Login server also listen there on 9959 and 9960 (LoginServer(port, address), address passed by the launcher). Then no port forwarding is needed. Replaces tools\CP03-Native5987-Loopback-OwnerOnly.ps1.
3. L4 [WAITING OWNER: may the new launcher run Assist.dll on the PC itself, as the old launcher did, instead of only in Windows Sandbox? Recommended: yes for this exact file, SHA256 11971E63..., found in original patches 5728 and 5761 and in client 6090. It is unsigned and can close other programs.]
4. L5 [after L3 and L4] First real client run by the owner; log type, length and bytes of unknown item packets, never login packets.
5. F01 [OPEN] Items: use, equip, unequip, drop (packet 1009). PacketHandler.cs:800 answers only ping and the warehouse money query, so every other item action is off.
6. F02 [OPEN] Shop: buy, sell, repair (packet 1009). Shops.cs:49 and 114 already call TryNativeShopSell and TryNativeShopBuy, but 1009 never gets there.
7. F03 [OPEN] Warehouse: put items in and take them out (1102, PacketHandler.cs:1995; DispatchNativeWarehouseMutation is written but not called), save and withdraw money (1009).
8. F04 [OPEN] Picking up items and money from the ground (1101, PacketHandler.cs:1946). Written parts: Albetros-Validation\Native5987-GroundRecovery and GroundEscrow.
9. F05 [OPEN] General actions (10010, PacketHandler.cs:2964): only login, PK mode, jump, away, revive and completion pass. Off: portals, direction, emotes, viewing another player's equipment, friend info, creating a booth, ending fly.
10. F06 [OPEN] NPC scripts: AddItem, AddItems, AddItemID, AddItemsID, RemoveItems, UpgradeQuality, UpgradeLevel, AddSkill, RemoveSkill, AddProf, RemoveProf, SetPreviousLocation, MarriageIcon (Npc.cs:1287-1601).
11. F07 [OPEN] Upgrades: quality, level and sockets (1009), gems (1027, PacketHandler.cs:1652), composition +1 to +12 (2036, Composition.cs:57).
12. F08 [OPEN] Guild: the guild packet (1107, PacketHandler.cs:2023), create, disband, donate (GuildAttr.cs:187, 233, 371, 390, 417).
13. F09 [OPEN] Player booths: list, remove, browse, buy (1009; also PacketHandler.cs:887).
14. F10 [OPEN] Duelist instance (Player.cs:195), removing skills or proficiency (Player.cs:4022, 4048), capture the flag and Guild War gates (Npc.cs:1336-1350). Then go through all 164 uses of UsesNative5987Game and add a unit for anything else that is still denied.
15. F11 [OPEN] Monster damage, kill and respawn, chat reply, keyboard input, away, partial teleport, as whole subsystems (CP03 step 6).
# How to do F01-F10
- The original server does all of these. AI switched them off for the NewGeneration client because it had not confirmed that client's packet layout. The original source has no such gates. Much of the safe replacement code is already written in the tree and only needs the packet connected to it.
- Per unit: read the original handler in Build-Original, confirm the 5987 packet layout from the client and the other local sources, connect it to the original rules, remove the gate, build, run a fixture for the good and the cheating case. Never just delete the gate on guessed offsets: that can duplicate or destroy items.
- The quickest proof of a layout is one owner session with the real client while the server logs type, length and the bytes of unknown item packets, without login packets or credentials. That is why L3-L5 come first; F units do not wait for them.
- The code part is finished when the fixture passes and another agent reviewed it. The owner then confirms it in the game; until then the unit stays UNVERIFIED.
# Current state (2026-12-22)
- Owner: Albetros1.1.rar, -NewGeneration-.rar and -NewGeneration-.exe are exactly what he used before AI. He made characters in Navicat, entered the game and every function worked. That is the target behaviour.
- Not explained yet: the original Login, source and compiled file, handles only packets 1060 and 1086, while this client sends 1542, and on 2026-11-29 it stopped at "Logging into account server". This does not hold anything up: keep the present SRP6 login, it carried the first recorded world entry on 2026-12-03.
- L2 done: Play passes blacknull, accepts the pinned Server.dat (one address, ports 9959 and 9960 only) and refuses unless 184.175.115.24 is on this PC and answers. scripts\Gate2-PinAssertions.ps1 17/17; no client was started.
- Launcher trust check: 22 of 23 client program files allowed, only Assist.dll refused (L4).
- Game, Login and Launcher build PASS from one tree, 10/10 checks, 4 old Game warnings. Real server, SQL and client session UNVERIFIED since 2026-12-07, when the client last ran.
- T44-T68 fixes are in the tree with fixture evidence only.
- Full earlier status: docs/archive/status-20261222-before-queue-reset.md (grep only).
