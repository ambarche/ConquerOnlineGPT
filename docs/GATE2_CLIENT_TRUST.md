# Gate 2 client trust: one batch, 2026-12-22
NO-GO. One cumulative Game/Login/Launcher build PASS; strict compiled pin assertions 10/10 PASS. Real integrated launcher --check executed, EXIT 1: Assist.dll WinVerifyTrust 0x800B0100 (V9-only until owner VirusTotal). No client was launched.
STAGED Conquer.exe: D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client\Conquer.exe SHA256 79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223 WVT 0x800B0101.
ArchiveReference Conquer.exe: D:\CQ GPT\ClientCandidates\5987-ArchiveReference\selected-reference\app\Conquer.exe SHA256 79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223 WVT 0x800B0101. Exactly identical to staged. Historical BootstrapHash was stale and was corrected; NO copy required.
The raw official -NewGeneration-.rar has a DIFFERENT Conquer.exe SHA256 2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916 (previous HashMismatch). Never substitute this original RAR executable for the verified selected reference.
The active launcher now pins the existing V10 manifest SHA256 0A78EC63D968DE55D2F870B6C9E38C666FAFE40DF41DE9CDD0F33C3A4F67D263; this manifest (51,527 files) was NOT regenerated from staged contents.
Chat.dll: WVT 0x800B0101 SHA256 ED9444535165D421FF8FBD036408ED58C4931FC7DDA5D0CBE969553F842BDD91 matches original 5987 RAR: PASS.
GameData.dll: WVT 0x800B0101 SHA256 CB105401D6D3DFEEE28733962E523E54D7846D5CC3518DB98A432FC6FC6402A8 matches original 5987 RAR: PASS.
NdSafeDll.dll: WVT 0x800B0101 SHA256 0D3E94337C1802B380CE598971397AE225BAA435F03E23F4BF158777F49378F8 matches original 5987 RAR and 6090: PASS.
RoleView.dll: WVT 0x800B0101 SHA256 CEE518B8A74FCF05868BC504A16A1A80F0D6A5700732BE13A88D19AA0B7BC84F matches original 5987 RAR: PASS.
DataThread.dll: WVT 0x800B0100; exact 6090 SHA AF2A283415B3279B677C71581DD75E297D240B5384AEF0805F15EDCA0A33DCC2 and no direct prohibited import: PASS. TerminateProcess alone is not disqualifying. Dynamic imports are UNVERIFIED.
Six already qualified 6090-identical engine DLLs remain pinned; negative tamper/Net checks PASS.
Net.dll: staged SHA256 89FC6BD533530684ACA82DEE5748CCEA06BC0918986E057E6E158505A49FB3B0 equals official D:\CQ GPT\conqer clients\6090\Net.dll. Exact hook API imports: CallNextHookEx, SetWindowsHookExA, UnhookWindowsHookEx. No SetWinEventHook import. Conquer.exe has no static Net.dll import, nor standalone net.dll string; dynamic loading UNVERIFIED. WH_KEYBOARD_LL and WH_MOUSE_LL ASCII/UTF16 names not present; use of numeric hook IDs 13 or 14 UNVERIFIED. Owner decides: Net.dll NOT pinned.
msvcp60.dll 0x800B0100: folder copy NotSigned, Microsoft-valid SysWOW64 alternative exists but loader resolution UNVERIFIED: FAIL.
Microsoft.VC90.MFC/mfcm90.dll 0x800B0100: SxS manifest explicitly requires it and compatible signed replacement not verified: FAIL.
ndist.dll and NDSound.dll 0x800B010C revoked: dependencies including dynamic imports unresolved. Neither original nor staged files removed: FAIL.
Assist.dll 0x800B0100: V9-only pending VirusTotal; first actual launcher Verify files failure: FAIL.
Individual statuses from existing set of 11: Chat.dll PASS, GameData.dll PASS, NdSafeDll.dll PASS, RoleView.dll PASS, DataThread.dll PASS, msvcp60.dll FAIL, Microsoft.VC90.MFC\mfcm90.dll FAIL, ndist.dll FAIL, NDSound.dll FAIL, Net.dll FAIL, Assist.dll FAIL. Five PASS, six FAIL. Real Verify files is NOT PASS.
One repeatable batch: powershell.exe -NoProfile -ExecutionPolicy Bypass -File "D:\CQ GPT\ConquerOnlineGPT-CP03\scripts\Gate2-OneBatch-BuildAndVerify.ps1"
No privileged actions, trust bypass, live services, original client edits or new candidate folders. T69+ remains paused until BOTH owner gates pass.
Evidence in docs/inventory: gate2-verified-file-identity-20261222.json, gate2-official-rar-sha-evidence-20261222.json, gate2-eleven-file-status-20261222.json, gate2-net-hook-evidence-20261222.json, gate2-actual-launcher-verify-20261222.json.
