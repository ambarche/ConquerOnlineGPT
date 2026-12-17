# T52 — staged first-hit proficiency correction
- Source: cumulative Native5987-CumulativeSourceReview-20261207/after/Objects/Player.cs, staged copy at CP03/Combat5517-ProfFirstHit/Player.cs; baseline originals unchanged.
- New proficiency item enters with level0/Exp0; the same first hit now uses TryAdvanceNativeProgress with scaled amount and strict threshold, then one CommitNativeProgress(true,null,next).
- Preserves persistenceGate, OwnsSession, FinishedLogin, nativeCurrencyLoaded, ShutdownRequested, canUpProf(0), overflow protections and existing native commit semantics.
- Staged cumulative Game x86 Roslyn build PASS, zero errors, 4 unchanged warnings; SHA256 F7C16CBCBBC26209F44F16D6985FEC39350FB6002595D891341E87E0D1356190.
- Exact extracted TryAdvanceNativeProgress fixture PASS 7/7: first EXP, equality threshold, greater-than level, zero, overflow and existing skill EXP.
- No active Game binary promotion, no SQL writes, no client/launcher edits; real DB readback and Native5987 wire remain UNVERIFIED.
- Git stores minimal staged source patch only; apply after verifying the pinned base source hash and rebasing if changed.
