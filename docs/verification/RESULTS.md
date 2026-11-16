# Verification results — 2026-11-15

Environment: Debian 13 linux-x64, Microsoft .NET SDK 10.0.404/runtime 10.0.15.
Fresh code only; no archived EXE/DLL, legacy build, script, SQL or client executed.

| Check | Result |
| --- | --- |
| Locked restore after adding Authentication and socket adapter | PASS; 15 projects |
| Full Release build, warnings as errors | PASS: 0 warnings / 0 errors |
| Core/config tests | PASS: 36 |
| Candidate protocol tests | PASS: 24 |
| Gameplay policy tests | PASS: 48 |
| Anti-cheat policy/snapshot tests | PASS: 26 |
| Transport/pump/real-loopback socket tests | PASS: 13 |
| Auth/game handoff-ticket tests | PASS: 10 |
| Authentication service tests | PASS: 10 |
| Total automated tests | **PASS: 167; 0 failed; 0 skipped** |
| Existing fresh-host CLI smoke checks | **PASS: 17; not rerun because CLI unchanged** |
| Windows 11 execution | NOT RUN |
| Selected-client login/map/movement | NOT RUN |
| 5065-style Old Jump | NOT IMPLEMENTED / NOT VALIDATED |
| Live detector/action gating/ban persistence | NOT IMPLEMENTED |
| TCP listener/session supervisor | NOT IMPLEMENTED |
| Persistent account/password/client authentication | NOT IMPLEMENTED |

The new socket tests use actual IPv4 loopback sockets and prove byte order/EOF,
whole-frame send serialization, cancellation fault-close and disposal. They do not
prove an Internet listener, rate/deadline policy or Conquer protocol compatibility.

Authentication tests prove protocol-neutral account lookup/verifier/audit behavior,
uniform public invalid-credential results, locked/disabled handling, missing-account
dummy-hash work, no password/hash audit fields, one-use handoff composition and
ticket revocation when success audit fails/cancels. They do not select a password
algorithm, database, client password packet, crypto or redirect layout.

The full locked restore, Release build and all 167 tests were run once after the
solution graph changed. CLI/server code was unchanged, so the already-passing 17
CLI checks were deliberately not repeated. The seven `phase4final_*.trx` files are
the current integration evidence; older phase artifacts remain historical.
