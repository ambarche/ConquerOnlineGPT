# Verification results — 2026-11-15

Environment: Debian 13 linux-x64, Microsoft .NET SDK 10.0.404/runtime 10.0.15.
Fresh code only; no archived EXE/DLL, legacy build, script, SQL or client executed.

| Check | Result |
| --- | --- |
| Locked restore after adding Transport/Handoff project lock files | PASS |
| Release build, 13 projects, warnings as errors | PASS: 0 warnings / 0 errors |
| Core/config tests | PASS: 36 |
| Candidate protocol tests | PASS: 24 |
| Gameplay policy tests | PASS: 48 |
| Anti-cheat policy/snapshot tests | PASS: 26 |
| Bounded transport tests | PASS: 8 |
| Auth/game handoff-ticket tests | PASS: 10 |
| Total automated tests | **PASS: 152; 0 failed; 0 skipped** |
| Fresh-host CLI smoke checks | **PASS: 17** |
| Windows 11 execution | NOT RUN |
| Selected-client login/map/movement | NOT RUN |
| 5065-style Old Jump | NOT IMPLEMENTED / NOT VALIDATED |
| Live detector/action gating/ban persistence | NOT IMPLEMENTED |
| Live TCP/authentication/persistent handoff | NOT IMPLEMENTED |

The tests establish local code contracts only. Gameplay tests do not prove packet
mapping. Anti-cheat tests prove decisions under trusted input, not actual detection
or enforcement. Transport tests use a scripted connection rather than a live
socket. Handoff tests prove the single-process ticket store, not authentication or
redirect packet compatibility. Synthetic frames do not prove client compatibility.

Review found and fixed earlier synthetic-trailer and decoder reentrancy issues.
The latest anti-cheat review also reserves checkpoint capacity for a terminal ban,
so repeated pre-deadline rechecks cannot exhaust sanction recording. The full
locked restore, Release build, 134-test suite and 17 CLI checks were rerun after
that change and passed. The later Transport/Handoff slice added 18 tests. A new
locked restore, full 13-project Release build and all 152 tests passed; CLI code
was unchanged, so the already-passing 17 CLI checks were not repeated. The six
`phase3final` TRX files are the current automated-test evidence; targeted
`transport_phase3.trx` and `handoff_phase3.trx` record the initial module runs.
