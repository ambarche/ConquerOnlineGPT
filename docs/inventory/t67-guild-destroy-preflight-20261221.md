# T67 - GuildManager.DestroyGuild preflight + deterministic child-first order
Verified 2026-12-21 against the cumulative T66 GuildManager source used in Game.rsp.
- Legacy issue: recursive child removal began before validating root, transfer target or cycles. A missing root, invalid target or cyclic fealty graph could cause partial live SaveInfo/membership/broadcast side effects.
- Isolated patch: TryCollectDestroyOrder prevalidates registry tree and cycles with HashSets, snapshots children in deterministic Id order; DestroyGuild refuses missing/self/descendant transfer targets before side effects, then applies the original SaveInfo/broadcast/member LeaveGuild(false,false) or SetIdRank and TryRemove child-before-parent.
- EXACT extracted GetGuild/TryCollectDestroyOrder/DestroyGuild source fixture: 10/10 assertions PASS for zero and missing sources, invalid/self/descendant targets, fealty cycle, child-first order, member transfer, retained independent guild, and no-target LeaveGuild.
- Cumulative x86 Game build PASS with unchanged four warnings from T66 baseline. No live Guild service, database, original client, launcher or original Albetros source modified.
- LIMITATION: DB writes, broadcast, login-state synchronization, guild mutation races and rollback across multi-guild operations are not transactional under this change. Owner-only isolated persistence execution remains DEFERRED TO LOCAL EXECUTION.
- Previous GuildManager SHA256: FDAF72161947DDDCA7372820ACB314F04282269404126F19D2B9A7F646232382
- Patched GuildManager SHA256: EF934D9A7B4694B0D234698BA8B7E9A47069D9178B99201F1823216C4304320F
- Staged Game SHA256: CB6C2E6553E2967F64C90768CC855455E33050D3F01062D18A4C861CAA67E635
- Next T68: source-bound guild member persistence/LeaveGuild transfer.
