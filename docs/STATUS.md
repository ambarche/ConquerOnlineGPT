# QUEUE (each unit time-boxed to 10 minutes)
-1. T02 [P5] Select one verified physical damage discrepancy; DONE: bounded source patch plus provenance, or BLOCKED with missing evidence.
-1. T03 [P5] Compile T02 and run physical damage fixture; DONE: build and fixture receipt PASS, or exact failing step recorded.
-1. T04 [P5] Compare magic damage and defense branches; DONE: formula comparison and next patch scope recorded.
0. T05 [P6] Trace monster death to respawn scheduling; DONE: exact handlers and state transitions recorded.
1. T06 [P6] Run existing death/respawn fixture against current source; DONE: receipt and first failing assertion recorded.
2. T07 [P10] Trace private chat reply routing; DONE: sender/recipient field evidence and handler comparison recorded.
3. T08 [P10] Run existing chat delivery fixture; DONE: receipt and first failing assertion recorded.
4. T09 [P2] Trace keyboard movement dispatch; DONE: verified packet-to-handler mapping recorded.
5. T10 [P2] Run position persistence fixture; DONE: receipt and first failing assertion recorded.
6. T11 [P8] Compare away state transitions; DONE: source paths and verified transition differences recorded.
7. T12 [P8] Trace teleport map/coordinate validation; DONE: first failing branch or verified fixture receipt recorded.
8. T13 [P3] Inspect inventory transaction entry points; DONE: one bounded regression target and existing fixture path recorded.
9. T14 [P4] Inspect spell damage fixture coverage; DONE: one missing assertion or verified coverage recorded.
10. T15 [OWNER ONLY] run once: powershell.exe -NoProfile -ExecutionPolicy Bypass -File "D:\CQ GPT\GIT-ConquerOnlineGPT\ConquerOnlineGPT\tools\Initialize-Cp03Local.ps1" ; DONE: DPAPI_CURRENT_USER_STORED receipt.
# Current state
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
