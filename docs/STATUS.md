NEXT ACTION: Qualify an authorized Native5987 private endpoint artifact; provision isolated normal-player cp03test using tools/Invoke-Cp03TestAccount.ps1 -Interactive (private credential entry only), then owner Play/Login/Twin City once the endpoint gate passes.
# Current state
- Prior HEAD 141cf6f. CP03 v3 Start/Stop and character schema migration remain PASS; no server rebuild or restart, no active realm changes.
- CORRECTION: exact 5987 Server.dat SHA256 8F25D1D72874EEFC5F8B82BDE4C9CAE3A694C53AE57253F33C1152ED649E5FCF archived RSA/GZip/XML evidence (archive line 1762) reports sole literal IPv4 184.175.115.24, not 208.96.34.46 (5517 evidence).
- 5987 archive reference, 5986 selected patch and 5987 read-only qualification Server.dat all have that same hash. No qualified private artifact or authorized replacement signing key; Play gate remains closed. No public endpoint contacted.
- Cp03TestAccount tool build PASS, offline password-policy fixture 6/6 PASS, tool SHA256 2CB317CDFA16E70085AC10660092CE1AB6A2CED4F81A59BE8E2A0D48B5358448. Live provisioning NOT_RUN; private credential required.
- Test account tool uses exact isolated user/schema, TLS, parameterized serializable transaction, normal player permission=1, unique account UID, no overwrite/root. Legacy auth requires plaintext disposable game password in isolated DB; no real/shared passwords, repo or application log secrets.
- Ground escrow deferred; SMap 1712-1720 warnings remain. Native Login/Play/character/world/persistence UNVERIFIED; packages 1-15 and 17 UNVERIFIED; 16 N/A; 18 parked.
