# Native5987 V10 strict owner six-pin policy and full Verify - 2026-12-18
- Qualified using identical staged-to-6090 SHA256 and 6090 Conquer.exe WinVerifyTrust 0x800B0101, no hook/injection/process imports and exact owner whitelist.
- Six pinned: C3_CORE_DLL.dll, graphic.dll, GraphicData.dll, Role3D.dll, TqPackage.dll, TqPackageWdf.dll.
- Still BLOCKED: DataThread.dll, msvcp60.dll, Microsoft.VC90.MFC\mfcm90.dll because of TerminateProcess; Net.dll because of USER32 SetWindowsHookEx/CallNextHookEx; Assist.dll remains V9-only until owner VirusTotal result.
- Full staged manifest unchanged, SHA256 0A78EC63D968DE55D2F870B6C9E38C666FAFE40DF41DE9CDD0F33C3A4F67D263. Existing V9 and rollback kept.
- V10 launcher x86 build PASS; synthetic trust + aggregation fixture 10/10 PASS, including modified pinned file, blocked NotSigned, banned hook names and combined failure list.
- Real launcher --check V10_VERIFY_EXIT=1; V10_ALL_FAILURES=11. Full Verify file report in checkpoint verify-all-failures.txt.
- V10 NOT PROMOTED due real Verify failures, no Conquer.exe execution, no firewall Apply, no SQL change or server restart.
- T60 source-exact target preflight 8/8 PASS; only UID, FinishedLogin, Alive preconditions, not full PvP authorization.
