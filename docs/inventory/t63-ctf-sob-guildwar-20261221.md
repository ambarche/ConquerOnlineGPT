# T63 - CTF flag SOB NoPk/PkDisable guard and GuildWar ownership parity
Verified 2026-12-21 against cumulative T62 Albetros.Game source used by Game.rsp.
- Problem: flag SOB on CTF map 2060 previously ignored NoPkMap/PkDisable, unlike CTF player targets. Null attacker CtfTeam dereference was caught as an exception.
- Fix (isolated): explicit null-team deny, NoPkMap deny, registered PkDisable deny for CTF flags; keep own-flag rejection and enemy-flag acceptance when maps permit combat.
- Existing GuildWar winner-guild/1038 restriction remains identical. Bounded original-vs-patched method assertions: 10/10 PASS, covering own/enemy flag, NoPk, PkDisable, null team, unregistered CTF map, GuildWar winner/opponent/no winner/other map.
- Exact cumulative Albetros.Game.exe x86 build PASS using staged Handler.cs and existing Game.rsp. Four warnings unchanged from T62/T61 baseline.
- No active runtime, SQL, client edits or executable promotion; live gameplay and GuildWar state transitions remain [UNVERIFIED].
- Before source SHA256: 6404F25FA2085538B2EB960AF803C9A5B6194696F98D0957D929725C95811767
- After source SHA256: 3B212C977C7B0C15A2919DDFA6E32269DF8D0C75025F12BBA0ADC049E5CAB0E8
- Game staged SHA256: C1AB1B2A994292500B68E8E7C5A2B415A1647FBB93561AD830A195828C578F9C
- Next: T64 GuildWar ownership/affiliation source verification and guard.
