# Classic Evolution — controlled development roadmap

Updated 2026-11-16. Phases follow the owner’s required order. Design may proceed
in parallel, but no phase is complete until its executable evidence gate passes.
Only GMTest/Development may run; Main is inactive until explicit approval.

| Phase | Scope | Current status | Exit gate |
| --- | --- | --- | --- |
| A — Current state/client audit | Source inventory, real client inventory, compatibility matrix, core/client recommendation | Static audit TESTED; fresh core and 5517-first/5987-reserve CONFIRMED; final client UNDER REVIEW | Runtime evidence still required for final client |
| B — GMTest infrastructure | Realm descriptor, separate test DB/config/secrets/logs/grants, allowlist, reset/backup scripts | Descriptor/secret/RBAC/config/audit foundation IMPLEMENTED / TESTED; durable infrastructure PARTIAL | Isolation, access, migration, reset, backup/restore and durable secret/audit tests |
| C — Networking foundation | TCP transport/framing/lifecycle, auth contracts, loopback/error tests | Listener/session/socket/auth foundation IMPLEMENTED / TESTED; adapter NEXT | Selected packet/crypto state, reconnect/soak and captured negative cases |
| D — First playable client | Account login, character create/select/persist, world/map, walk/run/jump/Old Jump | BLOCKED on approved adapter/evidence | GMTest Windows 11 client completes login→world→movement; reconnect/negative cases pass |
| E — Gameplay foundation | Combat/classes/skills, monsters, items/inventory/drops/trade/upgrades/Reborn | Domain rules partial; runtime PROPOSED | Six-class transactional vertical slice and restart/recovery tests |
| F — Admin and game configuration | RBAC, command backend, config/monster/drop/event editors, log viewer/audit | RBAC/command/config in-memory foundation IMPLEMENTED / TESTED; adapters/persistence PROPOSED | Persistent identity/audit/config, secure GMTest interface and viewer |
| G — Event engine/progression | Scheduler/manual controls, first PvP/PvE/Guild/Boss, Stage manager, economy tools | PROPOSED / stages UNDER REVIEW | Reusable lifecycle and four bounded fixtures pass abuse/restart/reward tests |
| H — Advanced/public systems | VIP/Auto Hunt, detectors, website/rankings, monitoring, disaster recovery, Main | PROPOSED / Main BLOCKED | Owner decisions plus security/load/restore/Windows/public launch gates |

## Phase A result and recommendation

Drive `CQ GPT` was reachable. Available clients are 4267, 5517, modified 5987
and 6090; exact 5165, 5187 and 5518 clients are absent. The current recommendation
is 5517 first in GMTest, 5987 as reserve research, 4267/6090 as comparison only.
The fresh modular core remains recommended. No client is final and no login passed.

## Phase 5 B/C result

Completed in the current slice:

1. Strict non-public GMTest descriptor and environment-only credential reference.
2. Realm-scoped deny-by-default RBAC, shared audited admin command boundary and
   immutable versioned configuration prototype.
3. Real TCP listener/session supervisor with global/per-IP connection limits,
   I/O deadlines/byte budgets, overload rejection and graceful shutdown.
4. Loopback split-byte, EOF, idle timeout, overload, abusive byte budget,
   32-client short load and shutdown tests.
5. Static 5517 login/game/world/movement research with contradictions and an
   explicit capture plan; no guessed adapter or compatibility claim.

Next P0 work:

1. On Windows 11 private GMTest, run the physical 5517 client with dummy accounts
   and capture redacted login seed/request/response and game handshake bytes.
2. Convert only independently confirmed vectors into a versioned 5517 adapter;
   add malformed/split/coalesced/state-transition tests and packet count/rate caps.
3. Add synthetic account/password persistence, attempt limiting and migrations
   behind the implemented GMTest secret boundary.
4. Compose listener → 5517 adapter → authentication → one-use game handoff.
5. Then implement character selection/persistence and the first map/movement slice.

## Client decision workstream

The owner approved 5517 first and 5987 as reserve. Run 5517 through the same gates:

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

## Remaining owner decision checkpoints

1. Approve/revise Evolution Stage caps and hybrid activation model.
2. Choose economy pace bands and later numeric upgrade/drop model.
3. Choose VIP scope, duration/prices and Auto Hunt time wallet.
4. Later approve first Event Engine fixtures and their reward budgets.
