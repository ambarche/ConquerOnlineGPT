# T61 - AI ValidTarget/tournament fastpath, isolated cumulative server build
Verified 2026-12-21 against source used in Game.rsp: SPELLTABLE-01/Source/Handlers/Attack/Handler.cs.

- Prior behavior: an AI passes Player-or-AI guard, but attacked as Player is null. TeamDeathmatch, Capture and Team paths dereferenced null; outer catch silently denied.
- Fix: AI null branch preserves the exact legacy decisions (PK allowed except TeamDeathmatch; Capture/Peace/Team rejected) without repeated per-attack NullReferenceException.
- This is a single bounded source patch; all original Albetros paths and client assets remain unchanged. Do not auto-promote.
- Original + patched source methods compiled into one independent fixture: 10/10 parity assertions PASS (6 AI cases, 4 Player teammate/friend cases).
- Cumulative Albetros.Game.exe x86 build PASS with existing Game.rsp and only staged Handler.cs path replacement. Four warnings match previous T45 warnings; no new compiler warnings.
- Real game/client network, PvP synchronisation, SQL persistence and tournament outcomes remain [UNVERIFIED].
- Game build SHA256: EDD1FB11D046ECA92E6A39B9B0FB0C8297489B5367A7C5CC25014F3AD6829F8E
- Baseline source SHA256: 7A2B63224F7DCDBA373E8B4030A6D7B3DE02851F0AA83793A1CA506DFF2A132E
- Isolated source SHA256: 7FE4337D89A65AD036B5460F738D3DE453D1C59D56EC1976C55F8502F2DEC9BC
- Next T62: CTF/PkDisable and PvP teammates authorization.
