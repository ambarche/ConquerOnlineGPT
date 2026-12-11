# Cold-start catalog recovery


## 2026-12-11 - CHAT-5517-01 launcher cold-start recovery
- Owner invocation failed before Sandbox startup with localhost:443 connection refused. Confirmed no listener; old signed catalog was expired. Reused the existing pinned REUSE-MOVEMENT-09 StableRealm publisher, signing identity and CA. Launcher now checks hashes, starts only when port is free, verifies owned loopback listener and uses existing production TLS/signature capture. Stops only its own temporary publisher after capture; does not terminate existing listeners or bypass trust.
- Actual cold-start invocation: parse PASS; publisher PID 21172; production TLS and signature verified sequence 1796951970; capture PASS; temporary publisher stopped; Sandbox PID 9644; new Run-20261211-021933-613; launcher exit 0. Fresh catalog issued 2026-12-11T01:19:30Z, expires 09:19:30Z. New guest runtime completion not yet verified at checkpoint. Prior 43/43 acceptance unchanged. No Game/Client binary, database, GM permission or certificate changes.
- LauncherRecovery.patch reverse-check PASS; SHA256 C164EBE4513F02904B359EF2CE9665596F15670B6FBC5F5200D2CEF62E2F97FA. Exact same owner start command now self-starts missing publisher. If signing identity/certificate unavailable, fails closed.
