# T30 — source-extracted magic damage edge-case fixture
- Production stage CP03/Combat5517-MagicPower/PlayerToMonster.cs SHA256 38AE3227D0DD065AD9A674818C5BA87A08EF2C54D0CCFD9B3CB8350030F74C1A is referenced by latest cumulative Game.rsp; extracted actual Zf5517SpellMagicAttack and MagicDamage method bodies without rewriting them.
- Standalone test stubs Player/Monster/SpellInformation with deterministic PercentSuccess(percent>0) so chance outcomes are not nondeterministic. Roslyn compile of source-extracted method plus 9 boundary assertions PASS.
- Cases: flat add, encoded half/full, boss x3, level deltas4 and6, chance miss, PhoenixPercentage, minimum damage. Actual method still contains Albetros magic level/boss logic, not claimed zf5517 parity. Critical/defense/reduction untested; Monster.MagicDefense has no validated field.
- This is an offline method fixture, not full cumulative Game rebuild, live hit rate or real packet trace. T30 DONE, P5 UNVERIFIED. No client or SQL action.
