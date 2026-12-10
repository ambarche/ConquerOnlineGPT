# WORLD-GAMEPLAY-5517

Parent: 564de6925bfb1ad900dc6dffd52efde64b9ec3e7

## Shift and action integration
Live prior run 20261210-012748-791: a ten-step Run route at 446,362 dispatched two steps then several CCE_TURN requests. The unconditional CancelDestination in Shift click was the cause. Shift-only click while route/outstanding movement/playback busy now preserves existing intent; idle turn still uses 10010/79; Ctrl jump takes precedence. This is the owner's clarified non-stopping policy, not a claim of exact native NewGeneration modifier parity.

## Reused source contracts
- Albetros1.1 source/Albetros/Enum/ConquerAction.cs, DataAction.cs, InteractAction.cs; REUSE-MOVEMENT-03/PacketHandler.cs ChangeAction 81, ChangeDirection 79, 1022 attack/magic, 2031/2032 NPC handlers.
- Albetros.Game/Packet/[1022] Interact.cs and Common.ExchangeShortBits/ExchangeLongBits; OpenConquerEmulator5517-Evaluation/zfserver v2.5517/ServerCore/Networking/Packets/1022 - Interaction Packet.cs, 1103 - Send Skill.cs, 1105 - Use Spell.cs agree on base fields. Magic request uses inverse of active legacy decoder; live cast execution not verified. Accept bounded 1105 result variants based on differing serializer lengths. Server owns costs, damage, target validity and timing.
- Albetros.Game/Map.cs and [10014] SpawnPlayer.cs define mob/boss IDs and spawn fields; lower-ID monsters now registered from successfully decoded spawns, updated on walk and removed/cull. Labels are a temporary selection surface, not full 3D monster rendering.
- Reuse OpenConquer world dispatcher, action clip catalog/renderer, existing NPC view, request/answer serializers and serialized writer. NPC open waits for movement ACK and playback readiness, modal dialog consumes input, learned skills are from 1103 only. Existing NPC packet IDs/ScriptId behavior preserved.

## Test candidate controls
Shift+click while walking/running preserves current route; while idle turns. S = sit, W = wave; left-click known visible monster/player tile or label = one basic attack request; Tab cycles server-learned skills, right-click selects cast target/tile; Escape closes NPC dialog/cancels pending action. Click NPC label for existing dialog. These are integration test bindings, not final retail key mapping. Character pose visuals depend on loaded action clips; attack/spell animations, 3D monsters, full skill HUD, target approach/chase, detailed combat feedback and live result verification remain open. No local damage prediction or client auto-repeat introduced.

## Build and launch
18 files +495/-19, forward/reverse patch checks passed. First client build failed IDE0008; explicit type correction gave Release 0 errors/0 warnings (3.37s). No old suites rerun. Catalog probe compiled separately and verified actual candidate SIGNED_REALM_READY. Launcher parser and all seven candidate hashes passed. Active realm/Login/Game listeners retained (443/9959/5816); no server restart. Full credential login and live actions on this new candidate remain UNVERIFIED. Close previous client normally if open, launch Start-Gameplay5517.ps1 from permitted local PowerShell.
