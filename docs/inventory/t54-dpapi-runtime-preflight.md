# T54 — credential use preflight
- Owner-only Initialize-Cp03Local.ps1 PowerShell AST parse PASS, no execution performed.
- Script intentionally uses Read-Host -AsSecureString to enroll the credential; runtime never executes that script implicitly.
- Active Source-v5-Recovery startup invokes ReadCp03Credential() without prompting; source 10/10 guards PASS, including owner ACL, reparse, length, HEX, DPAPI CurrentUser and zeroization.
- Runtime settings include a separate consent dialog in older non-startup path; do not conflate it with the actual credential reader.
- No password or DPAPI file contents were accessed. Noninteractive DPAPI reader is source-verified; live credential behavior not retested.
