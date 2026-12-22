# QUEUE (take the first OPEN unit; one unit is one small change)
1. L3 [WAITING OWNER: run Client-Address-ON.cmd once and answer Yes to Windows] Built and reviewed, UNVERIFIED until then. It gives 184.175.115.24 to this PC's loopback interface until the next restart; Client-Address-OFF.cmd removes it. The launcher then passes the address to Login, which also listens there on 9959 and 9960, so no port forwarding and no injection. If Windows refuses the loopback interface, use an internal Hyper-V adapter instead.
2. L4 [WAITING OWNER: may the new launcher run Assist.dll on the PC itself, as the old launcher did, instead of only in Windows Sandbox? Recommended: yes for this exact file, SHA256 11971E63..., found in original patches 5728 and 5761 and in client 6090. It is unsigned and can close other programs.]
3. L5 [after L3 and L4] First real client run by the owner; log type, length and bytes of unknown item packets, never login packets.
4. F06 [OPEN] NPC scripts: AddItem, AddItems, AddItemID, AddItemsID, RemoveItems, UpgradeQuality, UpgradeLevel, AddSkill, RemoveSkill, AddProf, RemoveProf, SetPreviousLocation, MarriageIcon (Npc.cs:1287-1601).
5. F08 [OPEN] Guild: the guild packet (1107, PacketHandler.cs:2023), create, disband, donate (GuildAttr.cs:187, 233, 371, 390, 417).
6. F09 [OPEN] Player booths: list, remove, browse, buy (1009; also PacketHandler.cs:887).
7. F10 [OPEN] Duelist instance (Player.cs:195), removing skills or proficiency (Player.cs:4022, 4048), capture the flag and Guild War gates (Npc.cs:1336-1350). Then go through all 164 uses of UsesNative5987Game and add a unit for anything else that is still denied.
8. F11 [OPEN] Monster damage, kill and respawn, chat reply, keyboard input, away, partial teleport, as whole subsystems (CP03 step 6).
9. F12 [OPEN] Item rewards and their consumption (UseItem.cs) are two database writes, as in the original. Put them in one transaction, so that a database failure exactly in between cannot give a reward twice.
10. F16 [OPEN] Go through every other packet type in Game\Packet that is still sent to the 5987 client in the old layout (for example 1019 friends, 1022 fight, 1023 and 1026 team, 1025, 1056 trade, 1103, 1105 spells, 1109, 1312 clan, 2064 nobility) and compare each with what the client reads.
11. F17 [OPEN] Drop refined and artifact items and drop on dynamic maps (instances), as in the original; the F04 transaction still refuses both.
# Code ready, waiting for the check in the game (L5)
- F01: use, equip and unequip work with the original rules through the 1009 layout in docs/inventory/client5987-packets.md. Drop moves to F04. scripts\Test-NativeItems.ps1 9/9; Codex reviewed.
- F02: buy, sell and repair (1009). The mall 2888 opens anywhere, as in the original; every other shop needs its NPC. An item with price 0 is not sold: SpeedArrow cost 0 CP in the mall and NPCs buy it for silver. Codex reviewed.
- F03: warehouse items (1102) and silver (1009 actions 10 and 11); silver moves between bag and warehouse in one transaction. The original schema has no warehouse password. Codex reviewed.
- F04: drop (1009 action 37), ground items appear and disappear, pick up (1101). Dynamic maps and refined or artifact items still cannot be dropped, see F17. Codex reviewed.
- F07: gems (1027), composition with one or more materials (2036, up to +9 as decided) and weapon sockets (1009 action 43). Codex reviewed.
- F14: other players go out in the layout the 5987 client reads (10014): look, guild, gear, colours, place, action, level, name. Two clients at once were never tried. Codex reviewed.
- F05: turning, emotes, portals, viewing equipment, end fly and end transformation (10010). The server finds the portal from its own position of the player. Friend information goes with F16, creating a booth with F09. Codex reviewed.
- F15: quality and level upgrade by the player (2036 modes 7 and 6), one original attempt per material until a success, original chances and socket rolls. Codex reviewed.
- F13: bound items can be sold, repaired, upgraded, socketed and composed as in the original; suspicious items stay refused, minor items of a composition must be free. Codex reviewed.
# How to do F01-F10
- The original server does all of these. AI switched them off for the NewGeneration client because it had not confirmed that client's packet layout. The original source has no such gates. Much of the safe replacement code is already written in the tree and only needs the packet connected to it.
- Per unit: read the original handler in Build-Original, confirm the 5987 packet layout from the client and the other local sources, connect it to the original rules, remove the gate, build, run a fixture for the good and the cheating case. Never just delete the gate on guessed offsets: that can duplicate or destroy items.
- The quickest proof of a layout is one owner session with the real client while the server logs type, length and the bytes of unknown item packets, without login packets or credentials. That is why L3-L5 come first; F units do not wait for them.
- The code part is finished when the fixture passes and another agent reviewed it. The owner then confirms it in the game; until then the unit stays UNVERIFIED.
# Current state (2026-12-22)
- Owner: Albetros1.1.rar, -NewGeneration-.rar and -NewGeneration-.exe are exactly what he used before AI. He made characters in Navicat, entered the game and every function worked. That is the target behaviour.
- Not explained yet: the original Login, source and compiled file, handles only packets 1060 and 1086, while this client sends 1542, and on 2026-11-29 it stopped at "Logging into account server". This does not hold anything up: keep the present SRP6 login, it carried the first recorded world entry on 2026-12-03.
- B1 done: the build no longer refuses edited source files in this folder; it lists them as CHANGED_SINCE_IMPORT. Checked with a trial edit of Game\GameServer.cs (build PASS, then restored).
- L2 done: Play passes blacknull, accepts the pinned Server.dat (one address, ports 9959 and 9960 only) and refuses unless 184.175.115.24 is on this PC and answers. scripts\Gate2-PinAssertions.ps1 18/18 with L3; no client was started.
- L6 built and reviewed: build\ClassicEvolution.Native now holds everything the servers need (maps, NPC scripts, libraries, the config of the test realm ce_cp03_native5987_test). Start Server is one click again with the password the owner stored (Champions_EU, 520); it waits until the world is loaded and shows the reason of a failed start. The start of this build is UNVERIFIED until the owner presses it.
- Launcher trust check: 22 of 23 client program files allowed, only Assist.dll refused (L4).
- Game, Login and Launcher build PASS from one tree, 10/10 checks, 4 old Game warnings. Real server, SQL and client session UNVERIFIED since 2026-12-07, when the client last ran.
- T44-T68 fixes are in the tree with fixture evidence only.
- Full earlier status: docs/archive/status-20261222-before-queue-reset.md (grep only).
