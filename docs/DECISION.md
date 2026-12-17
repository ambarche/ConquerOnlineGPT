# CP03 Native5987 pinned-executable decision
- Owner authorization: NetDragon reference cert expired 2016-06-20 without timestamp; no digest mismatch.
- SHA256 Conquer.exe 79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223; WinVerifyTrust 0x800B0101 only.
- Reject digest mismatch 0x80096010, revoked, NotSigned, missing, any other verdict (including 0) for pinned entry.
- Full tree manifest SHA256 7B540348E7895E1A4375CEF1CE59E56008AE004B6F8C12DEDC45FCE99778C914; 51,542 file hashes.
- Dependency executables retain strict WinVerifyTrust success; no dependency trust exception authorized.
- Derived Source-v6-FullPlay x86 build and pinned-entry regression 11/11 PASS; Build-v5-Recovery unchanged.
- Full isolated copy DONE, but Verify files FAIL on Assist.dll 0x800B0100; Play blocked; native endpoint UNVERIFIED.
- Launcher GUI and DPAPI startup PASS: Game 5816, Login 9959/9960; loopback Check PASS, Apply/Cleanup NOT executed.
- Separate Microsoft loopback adapter absent; T43 is next, not started; no active DB or original client modified.
