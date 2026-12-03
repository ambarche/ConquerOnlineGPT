# Native5987 Game DH qualification

## Verified
- Active Game executable SHA256 `48B640AAD33EFE4D36C7946745935AAD060BB25936634BE669F6BB4389C71144`; active Login SHA256 `C70758B6BF2749F0EFBE90A7B7D4CD6AC7372CDBE817C0FE7E3A240F94B719C0`.
- Actual NewGeneration candidate SHA256 `2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916`; archive candidate `79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223`. Both contain CAST and Blowfish constant signatures; current bootstrap key is not present as a direct ASCII or UTF-16 string. That is not proof of a different key or cipher.
- Current server bootstrap key equals 5517 OpenConquerClient reference; alternative Conquer Online 2.0 binary has a different hash and contains the current bootstrap key. Do not mix client identities.
- Isolated x86 fixture using deployed Game and Encryption assemblies, plus existing ManagedCastCfb64 reference, passed all 10 checks: envelope length, declared length, two zero IVs, group fields, bounded public length, public hex, trailer/boundary, native/managed CAST equivalence, independent decrypt, all ciphertext split positions.
- MSBuild isolated Debug x86 .NET 4.8 rebuild: 0 errors, 4 existing warnings.

## Limitations / next step
The fixture verifies the legacy server/reference contract, not exact 5987 client acceptance. Exact client bootstrap cipher/key selection and envelope parsing remain UNVERIFIED. No compatibility fix is qualified for deployment. No live binary, launcher pin, database, machine configuration, or authentication changes. Next: identify the actual 5987 client game-connect bootstrap/parser path using a pinned image or controlled test-client observation and compare it against the fixture.

Fixture source: `GameDhEnvelopeFixture.cs` in this directory; local validation directory `Albetros-Validation/P0-Native5987-GameDH-20261203`, dependency `ManagedCastCfb64.cs` from the existing local managed CAST review. No third-party binaries or credentials committed.
