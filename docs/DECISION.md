# CP03 decisions
- Albetros authoritative; original Native5987 unchanged; Play parked, 5517/G parked.
- Exact Server.dat contains 184.175.115.24; ServerPort values 0,9959,9960. Zero is not a TCP listener.
- Proposed local alias plus TCP portproxy for 9959/9960 to isolated Albetros Login is a network-only option, not proof of client trust or native authentication.
- Evaluate in an isolated guest without public routing; admin/UAC required for alias and proxy creation. Cleanup removes only created proxy entries and alias.
- Host alias not installed: public-address collision, listener exposure and executable HashMismatch remain unresolved.
- DPAPI CurrentUser stores isolated DB password outside repo; no root password; same Windows user required. Cleanup removes credential file only.
- Existing isolated schema/user guard and v4 game-account DPAPI unchanged; active realm and audit settings untouched.
- Gameplay authority: when Albetros gameplay rules/formulas differ from original zf5517, port the verified zf5517 behavior server-side; do not alter the Native5987 client or wire protocol.
- Client-protocol-only differences retain the Albetros/native compatibility implementation; classify each such exception explicitly in the relevant diff file, without importing zf5517 packet contracts.
