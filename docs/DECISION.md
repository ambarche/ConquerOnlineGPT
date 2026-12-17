# CP03 Native5987 pinned-executable decision
- Owner-authorized condition met: reference signer NetDragon; certificate expired 2016-06-20; no timestamp.
- WinVerifyTrust reference 0x800B0101 (CERT_E_EXPIRED), SHA256 79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223.
- Only exact pinned Conquer.exe hash plus WinVerifyTrust success or CERT_E_EXPIRED permitted; no generic trust relaxation.
- Reject TRUST_E_BAD_DIGEST 0x80096010, revoked, NotSigned, missing and any other error.
- Dependency executables retain strict WinVerifyTrust success; full manifest and path validation remain required.
- Source-v5-Pinned5987 separate; x86 launcher compile PASS; policy fixture 8/8 PASS; NOT promoted to active launcher.
- Isolated 7-file staging copy only; missing rest of client tree; native Play/endpoint compatibility UNVERIFIED.
- Network alias 184.175.115.24 and 9959/9960 portproxy owner-only in isolated environment; script prepared, not executed.
- Return to T44-T56 after bounded client qualification; never alter running Login/Game.
