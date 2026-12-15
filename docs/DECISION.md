# Original 5517 client decision
Result: native startup PASS; connect/login/world entry FAIL / UNVERIFIED.
- Owner-approved run on 2026-12-15: Windows Sandbox network disabled, no non-loopback IPv4/default route at startup, original Conquer.exe/Server.dat/version.dat match all three independent manifest pins. No binary or trust-store changes. Revoked signer observed but did not prevent process startup.
- The original version-5517 login UI rendered. All four signed Server.dat ports were mapped to the guest-only Login listener. A connection-error dialog was observed; synthetic login entry was not independently verified (foreground guard rejected one action; subsequent clicks did not establish world entry).
- At the end of the native test: 0 established native sockets; owner runtime log seed_sent/redirect_sent/handoff_accepted counts all 0. These are limited log observations, not a verified packet trace or proof of exact transport cause.
- Native process closed; guest-only endpoint rules removed by harness. Original files, G candidate and host network untouched. Sanitized static-content seed, synthetic fixture accounts only.
- Keep package 16 OPEN, conditional: do not replace the native client based solely on this test. Next native qualification: confirm actual selected endpoint and TCP accept/seed in the isolated guest with a bounded transport diagnostic before changing authentication logic. Then qualify synthetic credential entry, 1055/1052 and world entry.
- Existing OpenConquer diagnostic candidate remains separate. Its post-fix smoke passed SANDBOX_EXIT=0; this does not establish native parity.
- Local evidence: Parity5517/Evidence/NativeDecision.log, Parity5517/SmokeEvidence/SandboxRun.log. No screenshots or proprietary assets committed.
- Combined guest finished SANDBOX_EXIT=0 for the diagnostic scenarios after the failed native gate; guest discarded. Native verdict unchanged.
