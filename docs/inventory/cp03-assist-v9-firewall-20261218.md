# Native5987 V9 Assist pin / firewall Check - 2026-12-18
- VirusTotal UNKNOWN (no user report; NOT verified clean). Conditional owner approval applies to unknown/clean only, not flagged.
- Assist SHA256 11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568 identical in staged and 6090; 6090 Conquer WinVerifyTrust 0x800B0101, authentic distribution and benignness not proven.
- V9 isolated stage only: Assist.dll permitted solely on 0x800B0100 plus exact SHA256. Other NotSigned, modified Assist, CSV1Hook/CSV3Hook, -NewGeneration-.exe rejected; no broad trust exceptions.
- V9 x86 build PASS and 10/10 compiled gate assertions PASS. Staged manifest SHA256 0A78EC63D968DE55D2F870B6C9E38C666FAFE40DF41DE9CDD0F33C3A4F67D263; original client files untouched.
- Real V9 --check FAIL C3_CORE_DLL.dll 0x800B0100 as required. V9 NOT PROMOTED, Play not tested or permitted. Existing launcher and rollback preserved.
- App-only firewall script parser and Check PASS, rules=0, no journal, 127.0.0.1:9959/9960/5816 UNAVAILABLE, 184.175.115.24 loopback alias NOT CONFIGURED.
- Firewall Apply/Cleanup NOT executed; elevated approval required. Proposed IPv4 restriction excludes only 127/8 and the verified alias; IPv6 Internet6 block is not tested. Actual post-Apply network behaviour UNVERIFIED.
- Windows Sandbox with network disabled still recommended before real client run; firewall only binds staged Conquer.exe path, not child processes.
- Next owner milestone: resolve other NotSigned dependencies under independently approved trust rules, local server listeners, sandbox evidence; rerun --check before promotion.
