# Original Family layout and CHAT-5517-01 scoped acceptance


## 2026-12-10 - CHAT-5517-01 scoped integration COMPLETE (isolated acceptance)
- Original 5517 Family GUI.ini / GUI800X600.ini geometry (sections 371, 368, 370, 373), 24 local DDS assets, real Organise -> Family Info / Members, selection and Expel, Close, server-authoritative fields. Unsupported Transfer action 21 explicitly disabled: existing zf5517 MsgFamily TRANSFER_LEADER handler is empty; no guessed implementation. Donation, diplomacy, placard and Guild recruitment are outside this accepted membership scope; some auxiliary controls use text rendering, not pixel-perfect parity.
- Corrected unnecessary roster refresh on tab changes. Final Run-20261210-213817-071: 26 initial + 17 restart graphical checks PASS, canonical reciprocal Friend rows, Family Expel persisted, leader unchanged, two graceful stops, SANDBOX_EXIT=0. Client/probe clean build; server and launcher reused clean pinned AddFriend build. Active realm untouched; automated engineering acceptance, not manual owner QA.
- Candidate-ChatFamilyOriginalLayoutFinal client SHA256 47C2FA242BBAE6C197DA0791E9D1E4D273CA66DF08740F42C95133FB0D30C3B3. Evidence FamilyOriginalLayout.patch SHA256 4F55C989FC5EEEB51773F4C5776CFF6F1BB5B6D1876305E8284EF73794DAB0EE (reverse-check PASS). Next scope: GM-5517-01, original allowlist, server RBAC and audit.

Run Start-ChatFinalIntegratedSandbox.ps1 with the isolated runtime receipt; copyrighted original DDS bytes remain local. The patch is against the local reviewed source after AddFriend. Existing sources are not wholesale uploaded.
