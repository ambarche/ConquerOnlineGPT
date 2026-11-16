# Verification results — 2026-11-16

Environment: Debian 13 linux-x64, Microsoft .NET SDK 10.0.404/runtime 10.0.15.
Fresh code only; no archived EXE/DLL, legacy build, script, SQL or client executed.

| Check | Result |
| --- | --- |
| Locked restore after adding Operations/listener foundation | PASS; 17 projects |
| Full Release build, warnings as errors | PASS: 0 warnings / 0 errors |
| Core/config tests | PASS: 36 |
| Candidate protocol tests | PASS: 24 |
| Gameplay policy tests | PASS: 48 |
| Anti-cheat policy/snapshot tests | PASS: 26 |
| Transport/pump/socket/listener tests | PASS: 25 |
| Auth/game handoff-ticket tests | PASS: 10 |
| Authentication service tests | PASS: 10 |
| Operations/GMTest/RBAC/config tests | PASS: 22 |
| Total automated tests | **PASS: 201; 0 failed; 0 skipped** |
| Existing fresh-host CLI smoke checks | **PASS: 17; not rerun because CLI unchanged** |
| Windows 11 execution | NOT RUN |
| Selected-client handshake/login/map/movement | NOT RUN |
| 5065-style Old Jump | NOT IMPLEMENTED / NOT VALIDATED |
| Live detector/action gating/ban persistence | NOT IMPLEMENTED |
| Persistent account/password/client authentication | NOT IMPLEMENTED |

Transport evidence now includes actual IPv4 loopback listener/session execution:
arbitrary split input and EOF, partial send behavior, cancellation, idle receive
deadline, global/per-IP overload rejection, inbound and pre-send outbound byte
budgets, 32 concurrent short connections and graceful shutdown with no active
sessions. Packet count/type/state and reconnect soak wait for the selected adapter.

Operations evidence covers strict private GMTest parsing and resource/secret
isolation, environment secret resolution, default-deny realm RBAC, expiry and
suspension, custom PM grants, audited allowed/denied/duplicate/failed commands,
audit failure behavior, configuration bounds, optimistic versions, restart gates,
audit-before-publish and rollback. The stores are in memory and no realm/database/
Admin Panel is deployed.

The full locked restore, Release build and all 201 tests were run once after the
solution/code changes. CLI/server code was unchanged, so the already-passing 17
CLI checks were deliberately not repeated. The eight `phase5final_*.trx` files
are the current integration evidence; older phase artifacts remain historical.
