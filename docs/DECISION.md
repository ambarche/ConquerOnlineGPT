# CP03 Native5987 pinned-executable decision
- Owner authorization: NetDragon reference cert expired 2016-06-20 without timestamp; no digest mismatch.
- SHA256 Conquer.exe 79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223; WinVerifyTrust 0x800B0101 only.
- Reject digest mismatch 0x80096010, revoked, NotSigned, missing, any other verdict (including 0) for pinned entry.
- Full tree manifest SHA256 7B540348E7895E1A4375CEF1CE59E56008AE004B6F8C12DEDC45FCE99778C914; 51,542 file hashes.
- Conditional owner exception: Assist.dll exact SHA256 11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568 (VirusTotal UNKNOWN); all other NotSigned and hooks rejected.
- Derived Source-v6-FullPlay x86 build and pinned-entry regression 11/11 PASS; Build-v5-Recovery unchanged.
- V9 x86 build and trust gate 10/10 PASS, Verify files FAIL C3_CORE_DLL.dll 0x800B0100; no promotion or Play.
- Launcher GUI and DPAPI startup PASS: Game 5816, Login 9959/9960; loopback Check PASS, Apply/Cleanup NOT executed.
- V10 strict audit: 11 NotSigned, zero eligible new pins; offline WinVerifyTrust 17 fail, multi-file launcher Verify pending fixture correction. No promotion; T59 isolated 8/8 PASS.
