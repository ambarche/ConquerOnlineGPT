# T62 - CTF/PkDisable bypass and PvP team authorization
Verified 2026-12-21 against cumulative T61 isolated Albetros.Game source (Handlers/Attack/Handler.cs).
- Problem: CTF map 2060 return on opposing Player with registered map skipped ReviveProtection, NoPkMap and TeamDeathmatch EventTeam checks. This permitted an otherwise denied hit.
- Fix: defer CTF hostile-player allow to AFTER common safety checks and tournament teammate check. Preserve CTF teammate reject, map PkDisable deny and opposing-team PK/Peace event override.
- Source-exact legacy and patched method fixture: 10/10 assertions PASS. Negative boundaries: ReviveProtection, NoPkMap, PkDisable, CTF teammate, TeamDeathmatch teammate. Positive parity: opponent, event opponent, ordinary PK.
- Cumulative Game.rsp x86 build PASS; 4 warnings identical to prior T61/T45 baseline. No game executable published and no original Albetros source, client, database or firewall modified.
- Full live gameplay and protocol synchronization: [UNVERIFIED]. No runtime promotion.
- Before source SHA256: 7FE4337D89A65AD036B5460F738D3DE453D1C59D56EC1976C55F8502F2DEC9BC
- Patched source SHA256: 6404F25FA2085538B2EB960AF803C9A5B6194696F98D0957D929725C95811767
- Staged Game SHA256: 4662E123891F00C9A44D4153AF2BEBB9D786AB6962111D55DB87BE412C5AD465
- Next: T63 CTF/SOB and GuildWar boundary.
