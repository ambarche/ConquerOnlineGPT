# T49 — Source-bound guild requirement regression
- Compared current cumulative `Combat5517-Guild5517/Guild.cs` method `CanJoin` against the compiled retained fixture method, normalized whitespace: EXACT MATCH.
- Fresh fixture: `T47_GUILD_MASK_RULE_PASS 8`, exit code 0.
- Assertions include zero profession mask, minimum level, minimum rebirth, allowed/disallowed Trojan bit, and leadership/same-guild kickout restrictions.
- RequiredProfession bits are forbidden professions; zero mask has no profession restrictions.
- No server runtime modification, no database write; native UI/packet acceptance UNVERIFIED.
