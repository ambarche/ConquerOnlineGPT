# T44 — zf5517 monster magic level source comparison
- Original `Battle System.cs:767-771`: `CalcMagicPower` calls `CalcDamageUser2Monster(nDamage,nDef,attacker.Level,target.Level)` before `AdjustMagicDamage` and minimum.
- Original `Battle System.cs:939-963`: attacker level is capped at 120; green threshold applies; delta 3-5 gives 1.5x attack, 6-10 gives 2x, 11-20 gives 2.5x, >20 gives 3x; defense is subtracted after scaling.
- Staged `Combat5517-MagicPower/PlayerToMonster.cs:73-97`: `MagicDamage` skips level scaling for bosses and computes `deltaLevel=attacker.Level-monster.Level`; >3: 4-5 gives 1.5x, >5 gives `1+(.6*delta/5)`; no level cap, no MagicDefense subtraction; boss is multiplied by 3.
- First divergence at delta=3 (original applies 1.5x; staged applies 1x). Divergences also at 6,11,21 and at attackerLevel>120.
- Scope: compare only player-versus-monster level branch; zf magic defense, reduction, adjustments, minimum, crit and boss are separate mappings, not assumed identical.
- Boundary fixture target: delta 2,3,4,5,6,10,11,20,21; level cap 130 vs 110; defense-order case (100 attack, 20 defense, delta=6).
- This is a verified mapping gap, not a safe automatic port: zf `CalcDamageUser2Monster` receives a pre-reduced `nDamage` as its first argument and separately receives `nDef`; interaction with prior defense subtraction must be modeled exactly.
- Outcome: T44 source diff DONE; exact full magic parity and build-level change remain UNVERIFIED; do not silently transplant physical helper or multiply new damage.
