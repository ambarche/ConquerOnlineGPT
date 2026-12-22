# Gate 2 OWNER PART A — staged-only 2026-12-22
Part A checkpoint per numbered step. This is a HOST NO-GO, not a gameplay test; Part C not started.
Staged root D:/CQ GPT/ClientCandidates/5987-PEQualifiedStage-20261218/Client
Removed from staged tree only: msvcp60.dll, Microsoft.VC90.MFC/mfcm90.dll, ndist.dll, NDSound.dll, Net.dll. Untouched originals remain.
System C:/Windows/SysWOW64/msvcp60.dll signature Valid Microsoft Windows, version 7.0.26100.1; the client loader resolution remains UNVERIFIED without a startup run.
mfcm90.dll: no Valid signed Microsoft WinSxS equivalent established; client SxS resolution UNVERIFIED.
ndist and NDSound: no direct import or literal LoadLibrary DLL-name reference among Conquer.exe and pinned DLLs; dynamic runtime loading UNVERIFIED.
Net.dll: excluded, never pinned. Official 6090 exact SHA; imports SetWindowsHookExA, UnhookWindowsHookEx, CallNextHookEx. Reconsider only on a client startup dependency log.
NdSafeDll.dll matches official 6090 exact SHA. Chat.dll, GameData.dll, RoleView.dll do not match 6090; no independent official 5987 chain proven, so their legacy pins were withdrawn. The -NewGeneration-.rar is not accepted provenance.
Assist.dll: owner reports VirusTotal 1/72 Cynet with armadillo/detect-debug-environment and Defender 0 threats. Exact SHA pinned only to Windows Sandbox WDAGUtilityAccount SID RID 504 and existing guest user directory. Host and tampered DLL rejection 10/10 compiled tests PASS; no guest was started.
One build output and one launcher. Approved V10 manifest pinned by SHA, deterministically reduced by exactly 5 owner-authorized removed file entries (51527 to 51522). New manifest SHA F9AD9A280B9634BBD9C1B29DF37428F888FFAA80222DCAE9263B60DE2705CE92.
Game/Login/Launcher build PASS; cumulative 10/10; Part A compiled host negatives 10/10. Real launcher --check executed on host: EXIT 1, first failure Assist.dll WVT 0x800B0100. Other unproven DLLs remain negative by policy; do not claim full Verify PASS.
Self-contained owner host recheck command: powershell.exe -NoProfile -ExecutionPolicy Bypass -File "D:\CQ GPT\ConquerOnlineGPT-CP03\scripts\Gate2-OneBatch-BuildAndVerify.ps1"
No Sandbox harness, flagged client launch, service start, active database change, or new candidate folder. Gate2 remains NO-GO.
