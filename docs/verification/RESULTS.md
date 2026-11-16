# Verification results — 2026-11-16 Phase 6

Environment: Debian 13 linux-x64, Microsoft .NET SDK 10.0.404/runtime 10.0.15.
Fresh code only; no archived EXE/DLL, legacy build, script, SQL or client executed.

| Check | Result |
| --- | --- |
| Locked restore after adding Phase 6 projects | PASS; 20 projects |
| Full Release build, warnings as errors | PASS: 0 warnings / 0 errors |
| Core/config tests | PASS: 36 |
| Candidate Protocol5165 tests | PASS: 24 |
| Gameplay policy tests | PASS: 48 |
| Anti-cheat policy/snapshot tests | PASS: 26 |
| Transport/pump/socket/listener tests | PASS: 25 |
| Auth/game handoff-ticket tests | PASS: 10 |
| Authentication service tests | PASS: 10 |
| Operations/GMTest/RBAC/config tests | PASS: 22 |
| Protocol5517 seed/connect/observation tests | PASS: 13 |
| Total automated tests | **PASS: 214; 0 failed; 0 skipped** |
| New GMTest host help | PASS; explicit loopback/observation warning shown |
| Existing fresh-server CLI smoke checks | Prior PASS: 17; not rerun because server CLI unchanged |
| Windows 11 scripts | AUTHORED / NOT RUN |
| Physical 5517 client launch or connection | **NOT RUN** |
| Selected-client authentication/login | **NOT IMPLEMENTED / NOT TESTED** |
| Character/map/movement and 5065 Old Jump | NOT IMPLEMENTED / NOT VALIDATED |

The 13 new tests verify the exact eight-byte type `1059` encoder, the strict
physical-static-confirmed decrypted 28-byte type `1052` shape, malformed lengths
and types, partial sends, fragmented opaque input, EOF, timeout, byte cap and
sanitized observation records. One test uses a real IPv4 loopback TCP listener.
It is explicitly not a physical-client login or handshake.

`phase6_protocol5517_targeted.trx` is the targeted development run. The nine
`phase6final_*.trx` files are the final whole-solution run. Phase 1–5 artifacts
remain historical. The full locked restore, Release build and all 214 tests were
run after the final source changes; documentation-only updates followed.

The physical PE was disassembled as data to establish static message facts, but
no binary was loaded/executed. Windows 11, endpoint/bootstrap, real client reply,
request/password crypto, response, redirect, DH, world entry and movement all
remain outside the executed evidence boundary.
