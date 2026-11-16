# Classic Evolution — security architecture

Status: defense-in-depth target `CONFIRMED`; foundation controls partial. The
fresh code has bounded framing/transport, a real but uncomposed TCP listener,
connection quotas/deadlines/byte budgets, one-use handoff, uniform auth failures,
strict GMTest config/secret references, RBAC/admin audit and anti-cheat policy.
There is no public endpoint, persistent identity/audit/database, selected protocol
adapter, detector, Admin Panel or production environment.

## Trust boundaries and controls

| Boundary | Required controls |
| --- | --- |
| Client → edge | connection/IP/account rate limits, deadlines, packet size/count/state validation, malformed-input budget, no client-authoritative state |
| Auth → game | opaque short-lived single-use handoff, audience/account binding when persistent design is added, replay audit |
| Adapter → domain | typed validated commands; packet IDs/fields never mutate repositories directly |
| Domain → database | parameterized repositories, transactions, concurrency/version checks, idempotency, least-privilege identity |
| Staff → admin | MFA where possible, secure sessions, realm-scoped RBAC, CSRF/replay controls, reason and immutable audit |
| Service → secrets | managed secret provider, rotation, no source/config/log exposure, separate realm namespaces |
| GMTest → Main | no shared credentials/data/write paths; explicit reviewed artifact promotion only |

Passwords require a modern memory-hard/password hashing policy with per-password
salt and upgrade path; algorithm/parameters await platform selection. TLS/admin
edge, firewall/private access, host hardening, dependency/SBOM scanning, backups,
restore drills and incident response precede any public launch.

## Gameplay and economy integrity

Server owns movement, jump, attack cadence/range, target validity, damage, skill
cooldowns, item ownership, currencies, drops and rewards. Transactions use unique
IDs, optimistic/serialized writes, idempotency keys and invariant checks to resist
duplication/races/replay. Suspicious behavior creates evidence; it is not itself a
confirmed cheat.

Anti-cheat detector candidates include speed/movement/jump, attack timing/range,
damage/cooldown, unauthorized automation, packet manipulation and economy/item
generation anomalies. They must be calibrated in GMTest against lag, packet
reordering and legitimate VIP Auto Hunt. Only trusted confirmed evidence enters
the existing warning/block/restart/recheck/five-minute/repeat-ban policy. No staff
or VIP bypass exists. False-positive correction preserves raw audit history.

Automatic Bug Detection is a separate incident workflow over the same redacted
observability pipeline. It correlates verifiable invalid states, exceptions and
owner-module invariant facts; records suspected versus confirmed root cause and
affected modules; and may request isolated Test reproduction. It cannot replace
the AntiCheat case policy, duplicate player bug reports/audit storage, mutate Main
code/data or claim comprehensive bug discovery.

## Availability and abuse

Use accept/connection/packet/command queues with hard bounds, cancellation,
timeouts, per-source quotas and overload shedding. Expensive auth and parsing work
is budgeted. Public DDoS mitigation requires upstream hosting/network support and
is a future Main launch gate, not a claim of current protection.

The implemented listener provides bounded backlog, global and per-IP concurrent
session quotas, receive/send deadlines, operation/session byte budgets, overload
rejection, cancellation and graceful drain. Packet count/type/state/rate limits
cannot be honestly implemented before the selected adapter defines a packet;
connection-rate windows, distributed limits and upstream DDoS controls also
remain pending.

## Security verification backlog

Fuzz framing/codecs, negative protocol state tests, auth enumeration/timing review,
password policy tests, RBAC property tests, item/currency race tests, replay and
idempotency tests, secret/log scanning, dependency/license audit, backup restore,
admin penetration review, load/soak and incident exercises. Aggressive automatic
bans remain disabled until detector evidence is validated in GMTest.
