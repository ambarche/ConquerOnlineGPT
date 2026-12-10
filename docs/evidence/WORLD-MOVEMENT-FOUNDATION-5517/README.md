# 5517 movement foundation

Parent: 17af0eb01d567683fc14ed552a253ca78cacb105

## Reference reuse
- Local 5517-CandidateReview/ClientIntegration/ClientSource/docs/world/WORLD-024-ground-walk-transport.md: secured single writer, direction order, authoritative position correction; local input generation/pacing explicitly outside reference scope.
- WORLD-029-remote-ground-step-presentation.md and its WorldRolePlayback.cs: verified native remote action selection 110/111/120/121, 25 ms per actual clip frame, interpolation and depth handling. Apply the existing native ground timing to local playback instead of the earlier 600/300 ms overrides; local input parity is not established.
- WORLD-030-remote-ground-jump-presentation.md: existing distance-based jump interval, clip stretch, half-sine terrain-aware arc. Reused unchanged.
- NewGeneration directory is a compiled client and assets, not recovered client C++/C# movement source. Existing Shift+ground turn adaptation uses server ChangeDirection=79; exact NewGeneration Shift semantics still UNVERIFIED.
- Albetros REUSE-MOVEMENT-03 PacketHandler.cs Legacy5517JumpAllowed: server validates origin/map/state/range/collision and 150 ms last-walk guard; native jump validation has 400 ms floor. Retain existing client 650 ms jump guard, 180 ms request guard, 150 ms ground ACK guard, bounded 500/1200 ms input policy. These are compatibility policies, not original native local scheduler values.

## Integration
WorldMovementController now owns click intent, route, turn, jump, ACK/correction, timeout and frame-driven dispatch. ClientWorld delegates UI/scene events; transport and animation stay separate. No pointer callback directly queues jump/turn. Ground cadence uses actual clip duration; next-step lead is based on last confirmed ground request-to-ACK measurement, capped at half the stride, not a fixed 40 ms. Full local stride interval eliminates rounded-frame early completion and allows next confirmed stride on the completion tick. Recheck next tile before dispatch. Queued unsent movement cancellation clears expected position without clearing an already dispatched request. Keep one outstanding movement, server validation and cursor-preserving jump handoff. No gameplay changes on server.

## Runtime/build
Build with the explicit stable realm authority at REUSE-MOVEMENT-09/StableRealm/Public/authority.json, not ephemeral authority. Release 0 errors/0 warnings after fixing unused using and property formatting. Targeted probe 15/15: actual body-family 2 Walk 20 frames = 500 ms, Run 8 frames = 200 ms; ACK lead, same-tick transition, jump cursor, landing, cooldown and cancellation. These are playback durations, not measured live network speeds. Actual candidate signed realm probe passed. Launcher reuses the same persistent publisher; no extra signing key, trust change, server restart or duplicate publisher. Full GUI/login/visual cadence and exact native local input/Shift parity still UNVERIFIED. Local candidate and prior 09 preserved.
