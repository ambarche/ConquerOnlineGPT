# Native5987 live Game handshake verification

2026-12-03 UTC, diagnostic build SHA256 `48B640AAD33EFE4D36C7946745935AAD060BB25936634BE669F6BB4389C71144`.

Two actual client attempts (19:08:59 and 19:09:29) completed SRP6 and redirect. Both Game sessions recorded `tcp_accept`, `dh_generated a=333`, `dh_tx a=333 b=333`, then `socket_closed a=1 b=0` within 1–2 ms of send. No client DH response observed; handoff validation and world entry not reached. Socket send success does not prove client-side parsing.

Source inspection: GameCryptography uses CAST CFB64 despite Blowfish class naming. The local 5517 reference also contains CAST; exact 5987 bootstrap cipher and packet compatibility remain UNVERIFIED. Next: qualify handshake envelope and cipher with exact client in isolated synthetic tests, retaining authentication and token validation.

No runtime binary, credential, or configuration changes in this verification step.
