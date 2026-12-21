# T64 - GuildWar SOB winner identity and stale guild-cache enforcement
Verified 2026-12-21 against existing cumulative T63 Albetros.Game Game.rsp code.
- Provenance: Guild.Id is uint from Structures/Guild.cs; Player.GuildId is the current GuildAttribute.GuildId; GuildWar.CurrentWinner is Structures.Guild selected by the winner-score routine.
- Bug: GuildWar.CurrentWinner == main.Guild depends on object reference identity and could allow attacks on winning-guild SOB when guild cache/instance differs or is null.
- Fix in isolated Handler.cs only: main.GuildId != 0 && GuildWar.CurrentWinner.Id == main.GuildId; prevents false blocks for zero membership, ignores potentially stale Guild object, preserves map 1038 scope. No unverified allied-guild semantics added.
- Exact legacy versus patched ValidTarget assertions 10/10 PASS: winner object reference, same ID different object, missing cache, stale cache, opponent, misleading cached winner, zero membership, no winner, other map, CTF own flag.
- Cumulative x86 Game.rsp Game build PASS; same four prior warnings. No live runtime, SQL, original source, client, firewall or launcher changes; actual GuildWar behavior UNVERIFIED.
- Source before SHA256: 3B212C977C7B0C15A2919DDFA6E32269DF8D0C75025F12BBA0ADC049E5CAB0E8
- Source after SHA256: BEE3F2808A2A5659403E43DC02A93CDAB8BE0BD3C7EF9B717B58A8B6CE8241EC
- Game binary staged SHA256: 9B5B72AD6732F797DE54B1CF74F8872FB155A87DAA206444B9769D419845A254
- Next T65 source-bound GuildWar affiliation and stale membership.
