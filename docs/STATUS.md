# QUEUE (take the first OPEN unit; one unit is one small change)
1. LAUNCH [WAITING OWNER: may the launcher allow Chat.dll, GameData.dll and RoleView.dll? They are byte-identical to original patch 5986 and signed by NetDragon. Recommended: yes] After yes: restore the three SHA pins in Launcher/OriginalBaseline.cs, rebuild, prepare the first real client run in Windows Sandbox. Assist.dll stays Sandbox-only. Evidence: docs/inventory/gate2-patch-chain-20261222.md.
2. F01 [OPEN] Items: use, equip, unequip, drop (packet 1009). PacketHandler.cs:800 answers only ping and the warehouse money query, so every other item action is off.
3. F02 [OPEN] Shop: buy, sell, repair (packet 1009). Shops.cs:49 and 114 already call TryNativeShopSell and TryNativeShopBuy, but 1009 never gets there.
4. F03 [OPEN] Warehouse: put items in and take them out (1102, PacketHandler.cs:1995; DispatchNativeWarehouseMutation is written but not called), save and withdraw money (1009).
5. F04 [OPEN] Picking up items and money from the ground (1101, PacketHandler.cs:1946). Written parts: Albetros-Validation\Native5987-GroundRecovery and GroundEscrow.
6. F05 [OPEN] General actions (10010, PacketHandler.cs:2964): only login, PK mode, jump, away, revive and completion pass. Off: portals, direction, emotes, viewing another player's equipment, friend info, creating a booth, ending fly.
7. F06 [OPEN] NPC scripts: AddItem, AddItems, AddItemID, AddItemsID, RemoveItems, UpgradeQuality, UpgradeLevel, AddSkill, RemoveSkill, AddProf, RemoveProf, SetPreviousLocation, MarriageIcon (Npc.cs:1287-1601).
8. F07 [OPEN] Upgrades: quality, level and sockets (1009), gems (1027, PacketHandler.cs:1652), composition +1 to +12 (2036, Composition.cs:57).
9. F08 [OPEN] Guild: the guild packet (1107, PacketHandler.cs:2023), create, disband, donate (GuildAttr.cs:187, 233, 371, 390, 417).
10. F09 [OPEN] Player booths: list, remove, browse, buy (1009; also PacketHandler.cs:887).
11. F10 [OPEN] Duelist instance (Player.cs:195), removing skills or proficiency (Player.cs:4022, 4048), capture the flag and Guild War gates (Npc.cs:1336-1350). Then go through all 164 uses of UsesNative5987Game and add a unit for anything else that is still denied.
12. F11 [OPEN] Monster damage, kill and respawn, chat reply, keyboard input, away, partial teleport, as whole subsystems (CP03 step 6).
# How to do F01-F10
- The original server does all of these. AI switched them off for the NewGeneration client because it had not confirmed that client's packet layout. The original source has no such gates. Much of the safe replacement code is already written in the tree and only needs the packet connected to it.
- Per unit: read the original handler in Build-Original, confirm the 5987 packet layout from the client and the other local sources, connect it to the original rules, remove the gate, build, run a fixture for the good and the cheating case. Never just delete the gate on guessed offsets: that can duplicate or destroy items.
- The quickest proof of a layout is one owner session with the real client while the server logs type, length and the bytes of unknown item packets, without login packets or credentials. That is why LAUNCH comes first; F units do not wait for it.
- The code part is finished when the fixture passes and another agent reviewed it. The owner then confirms it in the game; until then the unit stays UNVERIFIED.
# Current state (2026-12-22)
- Owner: Albetros1.1.rar and -NewGeneration-.rar are the same copies he connected himself before AI, with nothing changed in them.
- Recorded on 2026-11-29, while the login code was still the original: a client connection sent login packet 1542 (SRP6, 312 bytes). The original LoginServer handles only 1060 and 1086, so that login stopped there. Keep the present SRP6 login: it carried the first recorded world entry on 2026-12-03. How the owner's own connection passed login is not known yet.
- Game, Login and Launcher build PASS from one tree, 10/10 checks, 4 old Game warnings. Real server, SQL and client session UNVERIFIED since 2026-12-07, when the client last ran.
- T44-T68 fixes are in the tree with fixture evidence only.
- Full earlier status: docs/archive/status-20261222-before-queue-reset.md (grep only).
