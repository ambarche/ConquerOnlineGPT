# T59 server magic-target admission â€” 2026-12-18
- Extracted actual ProcessMagicAttack target-resolve and null-guard source from Albetros.Game/Handlers/Attack/Handler.cs.
- C# /warnaserror+ build PASS, 8/8 assertions PASS for self-target (TargetId=0), target search, missing-target early return, Player queued attack clearing, NPC missing-target return and live target resolution.
- Exact native packet layout, real map visibility and combat authority were NOT tested. No live game, DB or network mutation.
