# WORLD-INTEGRATION-06 — Live Twin City and movement diagnosis

Date: 2026-12-09
Base: 951d5be505686fd50d45b44cf6d77c35d7557f93
Runtime: Ambaroski, PUZZLE2-RENDER-01 Candidate, WorldEntryRuns/20261209-182020-882
Owner screenshot: visible Twin City terrain, local character and HUD.
Read-only observation: Game PID 17312, Login PID 18316, client PID 13404 responding; TCP 127.0.0.1:55833 <-> 127.0.0.1:5816 established.
Session 4 at 17:20:39Z: DH complete, handoff verified/accepted; client CCE_WORLD admitted map=1002 x=503 y=328. No Exit.json at initial observation. No client stop/cleanup error in inspected log.
Later client-log sample: 34 CCE_WALK request records, 32 CCE_WALK server_position records, zero CCE_JUMP records. First update 502,327, last update 513,345. Count difference is not a proven rejection or packet loss. NPC 43 spawn observed at 512,351. Server trace excerpt does not independently count each walk packet; client inbound walk handler derives the position from server messages.

Source findings (local OpenConquer source and Albetros merged source):
- ClientApplication.cs:207-215 passes pointer presses and Shift extend-selection state. ClientSession.cs:284-288 forwards only the point for world input.
- ClientWorld.cs:406-455 explicitly implements one-step evaluation; picks a tile, derives direction from signs, queues one walk; outstanding request suppresses further clicks for up to 1000 ms. No retained destination/path. HUD strip and NPC click handling precede walking.
- WorldFrameEgress.cs:60-69,114-120 queues and sends one walk direction through the existing writer; no jump queue or jump writer configured. ClientWorld.cs:68-69 wires walk/NPC writers only.
- GameServerHandshakeSession.cs:314-321 and GameWorldAction10010.cs:75-84 already implement 5517 ground jump 10010/action 137, target pair and origin/map/timestamp serialization. Server Albetros/Enum/DataAction.cs:105 confirms Jump=137; Packet/[10010] Data.cs reads Data1 at +8, timestamp +16, action +20.
- WorldInboundState.cs:181-194 handles jump messages, but local hero MoveTo snaps to target while remote roles enqueue jump animation. WorldRolePlayback already provides EnqueueJump.
- MergedSource/Albetros.Game/Packet/PacketHandler.cs:3402+ legacy jump checks timestamp monotonicity and >400 ms interval in ordinary state, then broadcasts receive BEFORE ValidTranslation. Map.cs:305+ ValidTranslation checks Chebyshev distance <18 and ValidLocation(to). Do not enable a new client jump path against this branch without correcting validation-before-broadcast, identity/map/origin/state checks, rejection/correction, and testing actual compiled candidate. The source observation is not proof of an exploit or runtime rejection.
- Exact reason for any visual movement lag remains unverified; one-step behavior is confirmed. No evidence that packet 1151 blocks walking.
Next implementation: bounded ack-driven click-to-walk (cancel on timeout/correction/obstacle/focus loss), then server-authoritative jump acceptance before wiring existing 5517 serializer to explicit jump input and serialized egress; use normal server echo and local hero jump playback. Target valid and invalid jumps, cooldown and origin consistency before live acceptance.
No code/binary/database mutations, no server restart, no Codex, no repeated regressions. 5987 fallback unchanged.
