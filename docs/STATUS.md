NEXT ACTION: Provision cp03test via tools/Invoke-Cp03TestAccount.ps1 -Interactive in the owner Windows session; then qualify v4 Login/Launcher and authorized Native5987 endpoint before Play.
# Current state
- Prior HEAD af99871. CP03 v3 Start/Stop and character schema migration remain PASS; Game v3 hash preserved. Active realm untouched.
- Owner v2 first attempt reached SQL_AUDIT_LOGGING_UNVERIFIED; two subsequent attempts rejected by MySQL 1045. No account insertion reached.
- V4 account tool uses a fixed noncredential marker in SQL and DPAPI CurrentUser protected local password bound to account UID. No root, logging changes, plaintext game secret in SQL or password printing. Legacy auth rejects marker; isolated v4 Native5987 path resolves the secret before and after existing SRP proof.
- V4 Login, Launcher and account tool build PASS; 14 offline fixture checks PASS; wrapper preparation PASS. Local receipt account-v4-build.json. V4 Game reused from accepted v3. Live account provisioning and v4 Start/Stop UNVERIFIED.
- Owner must use the same Windows account for provisioning and launcher. No credential files committed. Original v3 build preserved but not the correct Login for marker account.
- Native5987 endpoint still absent: exact Server.dat hash archived external 184.175.115.24. Play/Login/Twin City UNVERIFIED; no public redirect or original-client modification.
- Ground escrow deferred; packages 1-15 and 17 UNVERIFIED; 16 N/A; 18 parked.
