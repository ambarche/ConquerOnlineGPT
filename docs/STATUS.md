# QUEUE (each unit time-boxed to 10 minutes)
0. T16 [P6] Port single ReadytoBeRevived deadline for guard worker into isolated Game overlay; DONE: compiler + source-extracted fixture PASS, originals untouched.
1. T07 [P10] Trace private chat reply routing; DONE: sender/recipient field evidence and handler comparison recorded.
2. T08 [P10] Run existing chat delivery fixture; DONE: receipt and first failing assertion recorded.
3. T09 [P2] Trace keyboard movement dispatch; DONE: verified packet-to-handler mapping recorded.
4. T10 [P2] Run position persistence fixture; DONE: receipt and first failing assertion recorded.
5. T11 [P8] Compare away state transitions; DONE: source paths and verified transition differences recorded.
6. T12 [P8] Trace teleport map/coordinate validation; DONE: first failing branch or verified fixture receipt recorded.
7. T13 [P3] Inspect inventory transaction entry points; DONE: one bounded regression target and existing fixture path recorded.
8. T14 [P4] Inspect spell damage fixture coverage; DONE: one missing assertion or verified coverage recorded.
9. T17 [P5] Map zf5517 monster magic spell power and defense into Albetros data types; DONE: source field crosswalk and bounded patch scope.
10. T18 [P5] Stage magic rule overlay from verified T17 fields; DONE: compile and isolated source-derived fixture PASS.
11. T19 [P7] Locate NPC dialog lifecycle and existing fixture; DONE: exact handler path and one failing branch captured.
12. T20 [P9] Locate inventory/trade atomic transaction tests; DONE: one tested SQL-safe target and fixture path documented.
13. T21 [P11] Locate guild membership lifecycle and fixtures; DONE: exact original handler and candidate regression captured.
14. T22 [P8] Check source-based away state regression fixture; DONE: one verified failure or PASS receipt documented.
15. T15 [OWNER ONLY] run once: powershell.exe -NoProfile -ExecutionPolicy Bypass -File "D:\CQ GPT\GIT-ConquerOnlineGPT\ConquerOnlineGPT\tools\Initialize-Cp03Local.ps1" ; DONE: DPAPI_CURRENT_USER_STORED receipt.
# Current state
- T16 DONE staged: cumulative Game build PASS (4 preexisting warnings), source-extracted guard/normal unified deadline fixture PASS:4. Compiled binary not promoted to accepted runtime; no client change. T07 next.
- T06 DONE (failure reproduced): source-extracted monster worker fixture PASS 4/4 confirms guard adds extra delay after ReadytoBeRevived; gameplay guard timer FAIL, T16 next.
- T05 DONE: kill -> ReadytoBeRevived -> Revive trace recorded; guard ticker adds extra delay to already scheduled deadline. zf5517 generator refill mapped, removal gate UNVERIFIED. T06 offline fixture next.
- T04 DONE: zf5517 magic vs Albetros monster magic/defense comparison recorded, no protocol-only differences observed; next patch scope spell-power and MagicDefense crosswalk. T05 death/respawn next.
- T03 DONE: cumulative staged Game compile PASS; source-extracted zf5517 physical level fixture 13/13 PASS. Four existing source warnings; no binary deployed. T04 magic/defense comparison next.
- T02 DONE (staged, not promoted): zf5517 physical melee level brackets 3-5/6-10/11-20/>20 and attacker level cap 120; parser and stage PASS. T03 compile and fixture next.
- T01 DONE: physical formula comparison in docs/inventory/diff-monster-damage.md; T02 next, Native5987 parity UNVERIFIED.
- Play/P1 native authentication/P17 Play parked; v4 Start/Stop, schema and test account PASS.
- Native Server.dat ports 0,9959,9960; original executable HashMismatch. Network alias proposal UNVERIFIED; no host network changes.
- DPAPI setup and runtime reader parse PASS; actual credential storage and authentication UNVERIFIED.
- Server queue independent of Play; no package promoted without passing evidence.
- Queue refill: use backlog P2-P15; prioritize remaining P5/P6/P10/P2/P8 fixes, then P3/P4/P7/P9/P11-P15. Unit DONE is not package DONE. Owner-only tasks do not block offline units.
