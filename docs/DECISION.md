# CP03 Native5987 pinned-executable decision
- Owner condition met: NetDragon reference certificate expired 2016-06-20 with no timestamp; no digest mismatch.
- SHA256 pin: 79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223; WinVerifyTrust 0x800B0101 only.
- Reject success (0), 0x80096010 bad digest, revoked, NotSigned, missing, or any other result for Conquer.exe.
- Require manifest hash D60F2E14FF02445EE9A7F6B37628F6D5B0940C52769D2E65EE4C68A1B26A0241 and matching entry hash.
- Dependency executables retain strict WinVerifyTrust success; no general trust relaxation.
- Source-v5-Pinned5987 x86 compile PASS, real and synthetic policy regression PASS 11/11; not promoted.
- Only seven files staged as isolated copies; complete client tree and Server.dat endpoint contract UNVERIFIED; Play gated.
- Prepare-Native5987Loopback.ps1 Check PASS; Apply/Cleanup NOT executed; owner-only loopback 184.175.115.24/9959/9960.
- T44-T56 evidence already source-bound and recorded; no Login/Game stop/restart by this task.
