# QUEUE (take the first OPEN unit; one unit is one small change)
1. L4 [WAITING OWNER: may the new launcher run Assist.dll on the PC itself, as the old launcher did, instead of only in Windows Sandbox? Recommended: yes for this exact file, SHA256 11971E63..., found in original patches 5728 and 5761 and in client 6090. It is unsigned and can close other programs.]
2. L5 [after L4] First real client run by the owner: open the launcher, Start Server (answer Yes twice), Play. Log type, length and bytes of unknown item packets, never login packets.
3. F11 [OPEN, first part done] Hits, arrows and magic (1022, 1105) now have the right layout. Left: follow one monster hit through damage, kill, experience, drop and respawn; chat reply; keyboard input; away; partial teleport (CP03 step 6).
4. F16 [OPEN, first part done] Left: what the client sends as 2064 (donate for nobility) and 1015 (whisper window), and the messages not compared yet: 1019 friends, 1023 and 1026 team, 1109, 1312 clan.
5. L10 [OPEN] The owner's Conquer.exe (2108607E) differs from the pinned patch 5986 file in 9 bytes only: the frame limiter waits 1 ms instead of 25 (0x607FBD, 0x607FC6) and the language name "English" is "TqSucks" (0x8EE470, 18 uses). Find what those 18 language checks change, then ask the owner whether the launcher may run his file.
6. L11 [OPEN] Windowed or full screen: the choice in the launcher is switched off. The client reads it from ini\GameSetup.ini, [ScreenMode] ScreenModeRecord and FullScrType. Connect the choice to that file.
7. F06 [OPEN] NPC scripts: AddItem, AddItems, AddItemID, AddItemsID, RemoveItems, UpgradeQuality, UpgradeLevel, AddSkill, RemoveSkill, AddProf, RemoveProf, SetPreviousLocation, MarriageIcon (Npc.cs:1287-1601).
8. F08 [OPEN] Guild: the guild packet (1107, PacketHandler.cs:2023), create, disband, donate (GuildAttr.cs:187, 233, 371, 390, 417).
9. F09 [OPEN] Player booths: list, remove, browse, buy (1009; also PacketHandler.cs:887).
10. F10 [OPEN] Duelist instance (Player.cs:195), removing skills or proficiency (Player.cs:4022, 4048), capture the flag and Guild War gates (Npc.cs:1336-1350). Then go through all 164 uses of UsesNative5987Game and add a unit for anything else that is still denied.
11. F12 [OPEN] Item rewards and their consumption (UseItem.cs) are two database writes, as in the original. Put them in one transaction, so that a database failure exactly in between cannot give a reward twice.
12. F17 [OPEN] Drop refined and artifact items and drop on dynamic maps (instances), as in the original; the F04 transaction still refuses both.
13. L12 [OPEN] Repair in the launcher: put a damaged client file back from the owner's rar, checked by the manifest. OriginalRepair.cs is written but switched off.
14. L13 [OPEN] Launcher beside the game with a shortcut (NewGenerationInstallation.cs is written but switched off), then a package built from src, not from the old v4 launcher (tools\ClassicEvolution.Launcher).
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
- F11 first part: the server read the fight message 4 bytes too early, so attacker, target and action were always wrong. Now read and sent in the 5987 layout; 99 scrambled magic attacks decode correctly. Codex reviewed.
- F16 first part: skills (1103), names and effects (1015), steed vigour (1033, it changed the clock of the client before), friend information (2033, it wrote behind its buffer) and the nobility list (2064) go out in the 5987 layout. Test-NativeItems 57/57. Codex reviewed.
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
- L3 and L7 done: Start Server asks for the client's login address itself, runs the pinned scripts\Client-Address.ps1 (Windows asks for administrator rights) and then starts Login, which also listens there. The address lasts until the next restart. Client-Address-ON.cmd and OFF.cmd still work. Reviewed by Gemini, UNVERIFIED until the owner presses it.
- L8 to L13 come from two documents the owner had analysed with Claude on 2026-12-22 (what the launcher still lacks; launcher code map). Five DLLs left out of the staged client are not needed: nothing names ndist, NDSound or mfcm90, Net.dll was only a match inside WININET.dll, and msvcp60.dll comes from Windows.
- L8 done: a second Play is no longer refused because of files the game writes itself (ini\GameSetup.ini, debug, Log, screenshot; list taken from the owner's folder against his rar). Program files there are still refused. Gate2-PinAssertions 23/23. Codex reviewed.
- Launcher trust check: 22 of 23 client program files allowed, only Assist.dll refused (L4).
- Game, Login and Launcher build PASS from one tree, 10/10 checks, 4 old Game warnings. Real server, SQL and client session UNVERIFIED since 2026-12-07, when the client last ran.
- T44-T68 fixes are in the tree with fixture evidence only.
- Full earlier status: docs/archive/status-20261222-before-queue-reset.md (grep only).
