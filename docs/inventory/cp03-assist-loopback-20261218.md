# Native5987 Assist trust gate + isolated optional loopback â€” 2026-12-18
- Assist.dll SHA256 11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568; Conquer.exe imports it directly and needs its exports.
- Official 5987-ArchiveReference/selected-reference/app has Conquer.exe, play.exe, Server.dat, version.dat; NO Assist.dll. Full installer exists but has no verified publisher signature or extracted matching-file provenance.
- Assist.dll imports CreateToolhelp32Snapshot, Process32First, Process32Next, TerminateProcess; new rule (b) FAIL. Owner Windows Sandbox execution (c) NOT DONE.
- No Assist pin; strict gate preserved; V7 Verify files FAIL 0x800B0100; V7 promotion NOT authorized. Must obtain authenticated official 5987 package Assist.dll and evaluate disallowed imports under policy.
- V8 optional server bind CE_CP03_BIND_IP=127.0.0.1; blank env preserves prior 169.254.68.168 fallback. PrivateEndpoint allows exact loopback, rejects other loopbacks and public addresses.
- Dedicated v8 launcher compilation PASS; isolated bind fixture 7/7 PASS, NO live Login/Game restart, actual loopback server listener UNVERIFIED.
- Prepare-Native5987Loopback-v2.ps1 uses 127.0.0.1 target; Check PASS, Apply/Cleanup NOT RUN. No UAC, portproxy, firewall, DB, credentials or active-runtime changes.
- Build-v6-FullPlay-20261217 and Build-v5-Recovery retained for rollback; v8 candidate NOT promoted.
- Prerequisite to owner first test: compliant Assist provenance plus absence of banned imports, owner Sandbox test, Verify files PASS, then owner-approved portproxy Apply. No Play until these gates pass.
