# OWNER GATE 2: one client-trust batch - 2026-12-22
NO-GO: Audit is read-only. Original Conquer.exe Authenticode HashMismatch, SHA256 2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916. Do not execute or bypass.
Chat.dll, GameData.dll, NdSafeDll.dll and RoleView.dll have Fujian NetDragon signatures with Authenticode UnknownError and SignTool verification exit 1. Chat/GameData/NdSafeDll report CERT_E_EXPIRED 0x800B0101; intact digest independently NOT PROVEN (RoleView error subcode not captured). SHA pins NOT applied.
msvcp60.dll folder version is NotSigned; Microsoft-valid SysWOW64 version 7.0.26100.1 (WinBuild.160101.0800) exists. Resolution must be proven in isolated client before folder copy is removed.
mfcm90.dll folder copy NotSigned; Microsoft.VC90.MFC.manifest explicitly requires it and no Microsoft-signed WinSxS replacement was confirmed. Do not delete.
DataThread.dll SHA256 AF2A283415B3279B677C71581DD75E297D240B5384AEF0805F15EDCA0A33DCC2; imports TerminateProcess, LoadLibraryA, GetProcAddress; none of the specifically disqualifying APIs directly imported. Candidate for owner pin if full trust provenance validated; dynamic dependencies UNVERIFIED.
Net.dll SHA256 89FC6BD533530684ACA82DEE5748CCEA06BC0918986E057E6E158505A49FB3B0; exact Windows hooks: SetWindowsHookExA, UnhookWindowsHookEx, CallNextHookEx. Conquer.exe has no DIRECT Net.dll import; indirect/dynamic requirement UNVERIFIED, owner decision pending.
ndist.dll and NDSound.dll revoked. No Conquer.exe direct imports; indirect/dynamic dependencies UNVERIFIED. Nothing removed from original client.
Six previously owner-qualified engine SHA pins remain unchanged: C3_CORE_DLL.dll, graphic.dll, GraphicData.dll, Role3D.dll, TqPackage.dll, TqPackageWdf.dll.
Assist.dll stays in V9-only conditional state pending owner VirusTotal report. No V10 pin.
Negative safety checks 8/8 PASS; this is NOT Verify-files PASS. Historic V10 real Verify failures=11. Full fresh Verify-files and native owner play session remain blocked.
Source evidence: docs/inventory/cp03-client-trust-batch-20261222.json, cp03-signtool-batch-20261222.json, cp03-gate2-negative-20261222.json.
Rule 0: no new T69+ hardening work until both Gates pass. Do not issue first-play command for untrusted executable.
