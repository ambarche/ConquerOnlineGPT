# T65 - GuildWar fealty group and stale member registry defense
Verified 2026-12-21 against the cumulative isolated T64 Albetros Game.rsp source.
- Provenance: Player.GuildId derives from GuildAttribute.GuildId; GuildManager.GetGuild(uint) resolves the canonical guild; Guild.MasterGuildId returns FealtyGuild or Id; GuildWar.CurrentWinner is winner Guild.
- Original condition guarded only exact Guild Id. A fealty member guild with a different Id or an absent GuildManager entry could damage a GuildWar SOB on map 1038.
- Patch: for nonzero GuildId, deny winner members, deny stale/missing registry membership, deny any resolved memberGuild whose MasterGuildId matches CurrentWinner.MasterGuildId. Other map and guildless behavior preserved.
- No invented ally/enemy semantics or recursive fealty traversal. Nested multi-level structures beyond the verified direct MasterGuildId property remain UNVERIFIED.
- 10/10 source-exact original/new assertions PASS: winner, cached-object identity drift, direct fealty child, sibling fealty, missing registry, independent guild, guildless, no winner, other map and CTF own flag.
- Cumulative x86 Game build PASS with identical four previous warnings. No live game, SQL, original client, firewall or promotion changes; live GuildWar outcomes UNVERIFIED.
- Previous Handler.cs SHA256: BEE3F2808A2A5659403E43DC02A93CDAB8BE0BD3C7EF9B717B58A8B6CE8241EC
- Patched Handler.cs SHA256: BE57481DCE06FF4AC65DAC656AAC45E532BC616138B2354DFEE130430EA95F56
- Staged Game SHA256: FBE4E32AE8BC1A0D096197196C96B8FF63375596F20542F0DFFF22F54F5335AF
- Next T66: GuildManager atomic lookup and registry consistency.
