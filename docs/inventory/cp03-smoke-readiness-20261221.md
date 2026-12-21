# CP03 S01 — Owner Windows client/server smoke readiness (NO-GO)
Observed 2026-12-21 on AMBAROSKI, reference: checkpoints/albetros/2026-12-21/cp03-owner-smoke-gate/README.md.
- Ten read-only gate checks executed: 5 PASS, 5 FAIL; receipt JSON and owner command scripts checked in. No live server/client launched, no SQL or binary/trust modifications.
- PASS: private vEthernet adapter 169.254.68.168; Game IP config same; 5816/9959/9960 free; no Game/Login/Conquer processes; staged T68 Game SHA matches T68 build receipt.
- FAIL: installed Game differs from staged T68; installed Game differs from reviewed native-starter source pin; installed Login differs from reviewed source pin; original native Conquer signature HashMismatch; V10 last completed Verify has 11 failures.
- Compiled native starter --private-check 169.254.68.168 returned EXIT 1 (reported Core.dll mismatch); reviewed source pin for Core actually matches current Core, so embedded compiled trust-pin contract remains [UNVERIFIED] until qualified. Never bypass starter check.
- A V10 --check process was observed already running; its result is not inferred or represented as new Verify PASS. The eleven failures refer explicitly to the prior 2026-12-18 completed report.
- Safe PowerShell Check/Server/Client/Stop commands in linked README, fail-closed; running Mode Check today exits 2. Source T68 is NOT promoted.
- Next S02: qualify an isolated matching Game/Login/Core startup binary and independently qualify trusted native Conquer.exe + full V10 Verify, owner-only. T69 persistence work remains queued.
- Owner-command correction: Server gate now uses checks 1–8, not client trust; tested 5/8 NO-GO exit 2. Client HashMismatch remains separate NO-GO. PowerShell parser PASS; no game/client process started.
