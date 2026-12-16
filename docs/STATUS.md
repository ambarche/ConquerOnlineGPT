NEXT ACTION: Run tools/Invoke-Cp03TestAccount.ps1 -Interactive for private account provisioning, then qualify Native5987 endpoint and runtime credential-log safety before Play/Login/Twin City.
# Current state
- Prior HEAD fa95390. CP03 v3 Start/Stop and character schema migration remain PASS; no server rebuild/restart or active realm changes.
- Owner account run reached SQL_TEXT_LOGGING_ENABLED after valid game password and DB/TLS identity. No account insertion occurred in that run.
- Account tool v2 generates a random 16-character disposable password inside MySQL, so SQL text contains no game secret. General/slow logging unchanged; active audit plugin still rejected. Existing account is read back idempotently, never overwritten.
- If binary logging is active, a one-time local root credential is required for only the isolated account insertion connection with session sql_log_bin=0. No global changes, grants or root runtime access. Password displayed only in unredirected local console.
- Tool build PASS, 7/7 offline policy checks PASS; SHA256 09C5956AB8ADC5AF8D00AD6C1D35D700DFBE6A600845A1B461702276ECD52DCC. Live provisioning NOT_RUN; runtime account-update SQL/binlog credential exposure still needs qualification before Play.
- Exact Native5987 Server.dat SHA256 8F25D1D72874EEFC5F8B82BDE4C9CAE3A694C53AE57253F33C1152ED649E5FCF archived literal external 184.175.115.24; compatible authorized private endpoint absent. No public redirect or client change.
- Ground escrow deferred; SMap 1712-1720 warnings remain. Packages 1-15 and 17 UNVERIFIED; 16 N/A; 18 parked.
