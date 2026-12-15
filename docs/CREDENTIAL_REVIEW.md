# Credential literal review (redacted)
Only variable names and classification; no secret values. MATCHES = exact match against available local current runtime config or project-specific environment; SYNTHETIC includes explicit fixture inputs and dynamic-reference false positives; UNKNOWN = unverified.
Comparison scope: 7 local runtime config files; 0 non-placeholder comparison values in memory. Real account credentials not available unless present in those configs; no live account rows queried.
| Path | Variable / classification |
|---|---|
| checkpoints/albetros/2026-12-03/NativePositionFixture.cs | Password: SYNTHETIC |
| checkpoints/albetros/2026-12-06/managed-legacy-integration-01/Source/LegacyDeltaFixture.cs | Password: SYNTHETIC |
| checkpoints/albetros/2026-12-09/launcher-lifecycle-source/Program.Native5987.cs | password reference: SYNTHETIC |
| checkpoints/albetros/2026-12-09/session-integration/TransactionalHandoffRegression.cs | Password: SYNTHETIC |
| docs/evidence/REUSE-MOVEMENT-02/Program.IsolatedLoopback5517.cs | password reference: SYNTHETIC |
| docs/evidence/REUSE-MOVEMENT-03/Deployment/Program.IsolatedLoopback5517.cs | password reference: SYNTHETIC |
| docs/verification/gmtest-live-vm-cross-client-trade-probe.cjs.txt | password reference: SYNTHETIC |
| docs/verification/gmtest-native-login-probe.cjs.txt | password reference: SYNTHETIC |
| docs/verification/gmtest-pheasant-run-response-probe.cjs.txt | password reference: SYNTHETIC |
| tests/ClassicEvolution.Accounts.Tests/BrowserLoginHttpTests.cs | password: SYNTHETIC |
| tests/ClassicEvolution.Accounts.Tests/PostgresAccountIntegrationTests.cs | TestPassword: SYNTHETIC |
