# Classic Evolution — controlled development roadmap

Updated 2026-11-16. Phases follow the owner’s required order. Design may proceed
in parallel, but no phase is complete until its executable evidence gate passes.
Only GMTest/Development may run; Main is inactive until explicit approval.

| Phase | Scope | Current status | Exit gate |
| --- | --- | --- | --- |
| A — Current state/client audit | Source inventory, real client inventory, compatibility matrix, core/client recommendation | Static audit TESTED; final selection UNDER REVIEW | 4267/5517/5987/6090 recorded; owner approves bake-off order/core policy |
| B — GMTest infrastructure | Realm descriptor, separate test DB/config/secrets/logs/grants, allowlist, reset/backup scripts | PROPOSED / NEXT alongside C | Isolation, access, migration, reset, backup/restore and secret tests |
| C — Networking foundation | TCP transport/framing/lifecycle, auth contracts, loopback/error tests | Socket/auth slice IMPLEMENTED / TESTED; listener NEXT | Bounded listener/session supervisor plus cancellation/quota/leak tests |
| D — First playable client | Account login, character create/select/persist, world/map, walk/run/jump/Old Jump | BLOCKED on approved adapter/evidence | GMTest Windows 11 client completes login→world→movement; reconnect/negative cases pass |
| E — Gameplay foundation | Combat/classes/skills, monsters, items/inventory/drops/trade/upgrades/Reborn | Domain rules partial; runtime PROPOSED | Six-class transactional vertical slice and restart/recovery tests |
| F — Admin and game configuration | RBAC, command backend, config/monster/drop/event editors, log viewer/audit | Architecture documented; implementation PROPOSED | Default-deny/realm/config rollback/audit tests; secure GMTest interface |
| G — Event engine/progression | Scheduler/manual controls, first PvP/PvE/Guild/Boss, Stage manager, economy tools | PROPOSED / stages UNDER REVIEW | Reusable lifecycle and four bounded fixtures pass abuse/restart/reward tests |
| H — Advanced/public systems | VIP/Auto Hunt, detectors, website/rankings, monitoring, disaster recovery, Main | PROPOSED / Main BLOCKED | Owner decisions plus security/load/restore/Windows/public launch gates |

## Phase A result and recommendation

Drive `CQ GPT` was reachable. Available clients are 4267, 5517, modified 5987
and 6090; exact 5165, 5187 and 5518 clients are absent. The current recommendation
is 5517 first in GMTest, 5987 as reserve research, 4267/6090 as comparison only.
The fresh modular core remains recommended. No client is final and no login passed.

## Immediate work: B/C boundary

Completed in the current C slice:

1. Connected stream-socket adapter around the bounded pump.
2. Real loopback byte-order, EOF, cancellation, concurrent-send and disposal tests.
3. Protocol-neutral account/password/audit contracts with uniform public failures.
4. Successful authentication composed with one-use handoff; audit failure/cancel
   revokes the new ticket.

Next client-independent work:

1. Define and validate the non-public GMTest environment descriptor and resource
   isolation contracts; do not add a Main deployment file.
2. Implement the structured audit envelope/redaction sink contract needed by auth,
   connections and future admin commands.
3. Add a bounded TCP listener/session supervisor with accept quotas, idle/handshake
   deadlines, maximum connections, cancellation and deterministic cleanup.
4. Test fragmented/coalesced data through the supervisor, overload rejection,
   half-close/reset, slow/no-input peers and shutdown with zero leaked sessions.
5. Add synthetic account/password persistence only after the secret/database
   boundaries exist. Do not invent the 5517 password packet or crypto.

## Client decision workstream

After owner approval, run 5517 through the same gates:

- exact artifact/provenance and Windows 11 dependency behavior;
- auth bytes/password protection and bad-login/lockout behavior;
- redirect, DH/key/IV/cipher transition and post-handshake framing;
- character create/select and first map entry;
- movement/jump fields, correction and reconnect;
- distribution/asset/source rights.

Albetros 5518 is a close source reference, not proof that 5517 is compatible.
Korolos/Impulse provide independent comparisons. Final selection waits for V0–V6.

## First playable/gameplay slice

After B/C and an adapter gate: one synthetic account, one character, one map,
authoritative walk/run, then measured Old Jump; one monster/combat fixture, one
drop/inventory/equip transaction, one NPC quest/reward, reconnect/restart/audit.
No mass events, bosses or Guild Wars precede this slice.

## Owner decision checkpoints

1. Confirm the fresh modular core as final policy (recommended).
2. Approve 5517-first with 5987 reserve, or choose another client evidence order.
3. Approve/revise Evolution Stage caps and hybrid activation model.
4. Choose economy pace bands and later numeric upgrade/drop model.
5. Choose VIP scope, duration/prices and Auto Hunt time wallet.
6. Later approve first Event Engine fixtures and their reward budgets.
