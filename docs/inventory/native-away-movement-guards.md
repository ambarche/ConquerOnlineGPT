# T36 — Native5987 movement and away reset source guard
- Verified current staged Game source CP03/Combat5517-Portal5517/PacketHandler.cs SHA256 64FA33702A5DEF444823F54EC1DBF297CF7228DFB804566FE61BE3EB59CCC4AF.
- HandleNativeJump lines 225–248 validates identity, map, movement timestamps and DMap tile, returns with corrective packet on rejection; only AFTER successful user.TryTranslateNative does it call SetNativeAway(false) and mark nativeJumpSeen. A rejected jump cannot reset away.
- Native walk case10005 lines 2931–2946 validates DMap, accepts only successful TryTranslateNative, then updates LastWalk and calls SetNativeAway(false); rejected translations emit correction instead. Non-native client movement branch is not changed.
- SetNativeAway lines 161–184 honors registered/session owner/map, alive guard; nonexplicit movement-off when user was not away leaves manually sitting posture unchanged as T22 fix. Explicit action off uses zf5517 STAND rule via NativeAwayPosture.
- Offline script on authorized Windows checked seven exact source guard/order literals and produced T36_AWAY_MOVEMENT_SOURCE_GUARDS_PASS 7. Historical T22 source-extracted posture fixture also passed 8/8. This is source-only control-flow evidence, not a rendered client/packet trace. T50 will check rejection state machine in more detail.
- T36 DONE, no changes to client, schema or accepted runtime.
