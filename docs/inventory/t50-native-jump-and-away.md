# T50 — Native jump cooldown and Away gating
- Current method extracted directly from MergedSource/Albetros.Game/Packet/PacketHandler.cs NativeJumpAllowed; compiled x86 from the exact extracted body.
- Fixture PASS 8/8: initial jump, origin mismatch, zero distance, distance 17/18, server and client 400ms cooldown boundaries.
- Handler source ordering: failed TryTranslateNative branch returns before SetNativeAway(false), last-jump timestamps and accepted broadcast; verified by source guard.
- Existing cumulative Away posture fixture freshly rerun PASS 8/8, exit 0; no active runtime promotion.
- Scope gap: actual map collision, timeGetTime wraparound path, client jump wire and on-map accepted translation not exercised by isolated fixture; remain UNVERIFIED.
