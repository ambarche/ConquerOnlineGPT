# T68 - GuildAttr persistence and guild-destroy membership cleanup
Verified 2026-12-21 using cumulative T67 Game.rsp and actual GuildAttr.cs from ManagedLegacyIntegration-Checkpoint02.
- Bug: DestroyGuild used LeaveGuild(false,false), which cleared in-memory _data but did not invoke GuildAttributes.Remove(_data), leaving persistent orphan membership for guilds being destroyed.
- Fix: DestroyGuild without a transfer invokes LeaveGuild(true,false) and checks returned status; transfer checks SetIdRank result. Explicit brace pairs prevent dangling-else control-flow misbinding.
- GuildAttr.SetIdRank now rejects null/departed _data, zero guild and a target missing from GuildManager before mutating _data or SaveInfo.
- Source-exact GuildManager GetGuild/TryCollectDestroyOrder/DestroyGuild and GuildAttr SaveInfo/LeaveGuild/SetIdRank compiled with fake DB. 10/10 assertions PASS: invalid/self targets, delete DB row, nested delete, child-first order, transfer persist, missing/zero guild, departed member and legacy non-delete flag.
- Cumulative x86 Game build PASS with same four pre-existing warnings. Original server, client, launcher, live database and active services unchanged.
- LIMITATION: fake DB assertions only; live MySQL transactional atomicity, rollback and concurrent mutation remain UNVERIFIED and owner-gated.
- Original GuildManager SHA256: EF934D9A7B4694B0D234698BA8B7E9A47069D9178B99201F1823216C4304320F
- Patched GuildManager SHA256: A0044170B8602AEAEE410A952A78B273BA010BAF8EC5CF62397F2BF2ED60725F
- Original GuildAttr SHA256: FDDBA522E1315C8DE6FCF549B092698B7D6FC05234AB77EBC4E080542E301292
- Patched GuildAttr SHA256: BE20583C022C7CC32DDEB39EE02AE0FADD60D6663980EA2DA7FC7E132C74C0B5
- Staged Game SHA256: 796E83D5A6392F4E7092C00B4D1454401B6F30F15AA2C25678F6BD36695E9266
- Next T69: failure semantics and isolated rollback plan, no live DB.
