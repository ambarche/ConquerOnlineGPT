# Classic Evolution / CP03 owner smoke gate — 2026-12-21

**Current verdict: NO-GO.** Read-only CP03-SmokePreflight.ps1 passed **5/10** readiness checks and exited 2. No Game/Login/Conquer process was started or terminated, no MySQL query/write, client edit, firewall or trust bypass was performed. Both PowerShell scripts parsed successfully.

## Evidence from this machine (AMBAROSKI)
- Private isolated adapter **PASS**: vEthernet (New Virtual Switch) has 169.254.68.168/16; Game config contains the same Game IP.
- Game/Login ports **FREE**: 5816, 9959, 9960; no Game/Login/Conquer process detected.
- T68 staged x86 Game build **PASS**, SHA256 796E83D5A6392F4E7092C00B4D1454401B6F30F15AA2C25678F6BD36695E9266; 10/10 fake-DB fixture PASS, four pre-existing compiler warnings. This Game.exe has **not** been promoted to runtime.
- Installed Game.exe SHA256 4E4619A01B2FD85DF5EEECD849344A4A5E407A7852CF12950C08E3BCC39986E2 differs from T68 and the reviewed native-starter **source** pin for Game SHA256 (6510F9CF...).
- Installed Login.exe SHA256 73EB4168127876A078A6EB5B8895CFE563BF4B1B08767D603D1432EF73FF0C15 differs from reviewed native-starter **source** pin (3C1AB5D6...).
- Game/Core DLL SHA256 F3E0F75A7BAD40DBB935D43A46EF7BDE55872AFBAFEA15249B7631441B485D37 matches its reviewed source pin. Nevertheless, the **compiled** StartAlbetros.Native5987.LocalStop.exe --private-check 169.254.68.168 returned exit 1 and reported "Missing or unexpected file ...Albetros.Core.dll". The compiled starter's exact embedded pin set is **[UNVERIFIED]**; the executable's own verification check is authoritative.
- Original NewGeneration Conquer.exe SHA256 2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916 has Authenticode **HashMismatch**. **Do not execute**.
- V10 launcher SHA256 AA7E2606CAA2EFE8C1CAB3C02AF74BBF956CE83802C1AB754420B31D79C2B591 matches its T60 receipt. Last completed real V10 Verify on 2026-12-18 reported **11 trust failures**. A V10 --check process (PID 5932 when observed) was already running; its **latest result is not established** in this receipt. Do not start another verifier concurrently, alter trust policy, or promote V10.

Full checks and failure evidence: CP03-SmokePreflight.Result.json. Historic 11 failures: checkpoints/albetros/2026-12-18/v10-owner-pins-t60/verify-all-failures.txt.

## Exact owner PowerShell commands

Execute these in a Windows PowerShell terminal. Server and Client currently **refuse to start** until qualified.

    $smoke = 'D:\CQ GPT\ConquerOnlineGPT-CP03\checkpoints\albetros\2026-12-21\cp03-owner-smoke-gate\CP03-OwnerSmoke.ps1'
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File $smoke -Mode Check
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File $smoke -Mode Server

Only after an approved, fully qualified isolated server start, in another PowerShell window:

    $smoke = 'D:\CQ GPT\ConquerOnlineGPT-CP03\checkpoints\albetros\2026-12-21\cp03-owner-smoke-gate\CP03-OwnerSmoke.ps1'
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File $smoke -Mode Client

To gracefully stop the owner-started local server pair:

    $smoke = 'D:\CQ GPT\ConquerOnlineGPT-CP03\checkpoints\albetros\2026-12-21\cp03-owner-smoke-gate\CP03-OwnerSmoke.ps1'
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File $smoke -Mode Stop

Check is read-only. Server needs all 10 checks PASS, compiled starter --private-check PASS, and an owner-supplied EXISTING isolated MySQL password, never ROTATE. Client separately needs a Valid original Conquer.exe signature, all three server ports, expected V10 SHA, no existing --check process and a fresh --check exit 0 before the launcher UI. No auto-start, file-signature override, Defender exclusion, or trust exception.

## Highest-priority next unit

**S02:** prepare and verify a matching isolated Game/Login/Core runtime and owner-reviewed pinned startup binary without touching the installed server; separately qualify an intact trusted native Conquer.exe and remediate V10 Verify failures. Until both gates pass, **do not execute client or claim T68 live integration**. T69 GuildAttr persistence rollback remains queued; owner-only MySQL execution stays deferred.

## S01 owner-command correction (verified 2026-12-21)
The initial check commands ran correctly; red PowerShell errors meant fail-closed NO-GO, not bad syntax. The first owner script unnecessarily made server readiness depend on Native5987 client/V10 trust. Fixed: Server mode now assesses independent **server checks 1–8** (currently 5/8) and still insists on compiled --private-check PASS before any startup. Client mode separately verifies original client Authenticode and fresh launcher integrity. Plain-text NO-GO replaces noisy Write-Error; no server/client process started, no trust bypass.
Owner rerun exactly:

    $smoke = 'D:\CQ GPT\ConquerOnlineGPT-CP03\checkpoints\albetros\2026-12-21\cp03-owner-smoke-gate\CP03-OwnerSmoke.ps1'
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File $smoke -Mode Server
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File $smoke -Mode Client

Both scripts PowerShell ParseFile PASS; Server test result **5/8 NO-GO exit 2**, Client signature **NO-GO exit 2**. Full Check mode remains 5/10. Remaining server faults are installed Game != T68, reviewed Game pin mismatch, reviewed Login pin mismatch / compiled starter's own private-check failure. Do not copy T68 onto the runtime blindly. The original client remains Authenticode HashMismatch.
