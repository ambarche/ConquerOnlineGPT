NEXT ACTION: Qualify changed v4 Login/Launcher via tools/Invoke-Cp03V4Runtime.ps1 -Interactive (existing isolated DB password only); then qualify authorized Native5987 endpoint before Play.
# Current state
- Prior HEAD 4280605. CP03 v3 Start/Stop and character schema migration remain PASS; v3 Game reused. No active realm changes.
- V4 cp03test live provisioning PASS; owner receipt and local encrypted file presence independently confirmed. No credential contents read. Acceptance: checkpoints/albetros/2026-12-16/CP03-V4AccountAcceptance.json.
- V4 Login/Launcher build PASS, 14/14 offline account fixtures PASS; local runtime wrapper preflight PASS with exact build pins and free target ports. No rebuild or SQL DDL.
- V4 credential is DPAPI CurrentUser bound; use the same Windows user. V4 Start/Stop and native authentication UNVERIFIED; do not use v3 Login for the marker account.
- Exact Native5987 Server.dat still has external endpoint 184.175.115.24 per archived evidence. Compatible private endpoint artifact absent; Play/Login/Twin City remain UNVERIFIED.
- Ground escrow deferred; packages 1-15 and 17 UNVERIFIED; 16 N/A; 18 parked.
