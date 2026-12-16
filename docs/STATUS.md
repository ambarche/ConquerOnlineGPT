NEXT ACTION: Run tools/Invoke-Cp03StartStop.ps1 -Interactive with the existing ce_cp03_local password; inspect v3 result.json and qualify Start/Stop before native Play endpoint.
# Current state
- Prior HEAD d262fad; current checkpoint via git log -1. Owner v2 run: first credential rejected (1045), second credential accepted; existing 42 tables/19 procedures validated, import skipped, RUNTIME_DATABASE_PASS.
- v2 Game loaded native map 1002 then GAME_START_EXCEPTION; Login did not start. Earlier log deliberately redacted the exception detail. Confirmed cumulative input regression: old SpellDatabase reads UInt16 power while exact pinned SQL includes -32768 Restore sentinel.
- CP03 v3 reuses exact prior SPELLTABLE-01 SpellDatabase/Attack Handler and WORLD-INTEGRATION-01 monster-loader method; other cumulative DB methods preserved. 195 original input pins verified. Game startup phase/type diagnostics added; readiness now requires WORLD_READY and owned listener.
- Game/Login/Launcher v3 build PASS; DB guard fixture 11/11 and spell fixture 18/18 PASS. SHA256 generated automatically from actual outputs; original runtime/staging retained.
- First pending step: Credentials / ISOLATED_CREDENTIAL_REQUIRED. Live v3 schema/start/stop not tested; no root prompt, DDL or active-realm changes. Prior v2 logs preserved.
- Known schema gap: SQL seed lacks characters.Language/Donation and ground escrow table; reconcile against exact schema evidence before gameplay, with backup/authorization for DDL. Native endpoint pin still empty.
- Packages 1-15 and 17 UNVERIFIED; 16 N/A; 18 parked. No Play milestone claimed.
