# Phase 5 — GMTest operations and TCP foundation

Updated 2026-11-16. This phase advances infrastructure toward the first playable
milestone without claiming a working Conquer client.

## Implemented

- `ClassicEvolution.Operations`:
  - strict private `gmtest`/Development realm configuration;
  - environment-only secret references and provider boundary;
  - realm-scoped, deny-by-default RBAC with registered permissions;
  - one audited admin command boundary with correlation/idempotency;
  - immutable, bounded, versioned configuration preview/activation/rollback.
- `ClassicEvolution.Transport`:
  - real TCP bind/listen/accept lifecycle;
  - supervised sessions with global and per-IP concurrency limits;
  - receive/send deadlines and operation/session byte budgets;
  - overload rejection, typed session audit and graceful shutdown;
  - arbitrary TCP split preservation through the byte pump.
- Static 5517 research:
  - login seed/request/response candidate layouts;
  - login cipher/password path and game DH/IV candidate flow;
  - game connect, role/world entry, walk and jump candidate fields;
  - independent Impulse 5165 contradiction and legacy defects;
  - a runtime capture/acceptance plan.

No unknown executable, DLL, launcher, client or legacy server was run.

## Tested

Operations tests exercise strict realm isolation, secret references, default deny,
exact/realm/expiry/suspension grants, custom PM access, command outcomes/audit,
duplicate correlation, failures, configuration bounds/stale versions/restart gate,
audit-before-publish and rollback.

Transport tests exercise real loopback split bytes and EOF, receive timeout,
global and per-IP overload, inbound/outbound byte-budget enforcement, partial
writes, cancellation, 32 concurrent short connections and graceful shutdown.

The final solution-wide locked restore/build/test result is recorded in
`verification/RESULTS.md` and `STATUS.md`. Existing CLI checks are intentionally
not repeated because CLI/server code did not change.

## Deliberately not implemented

- No 5517 packet or encryption guess was wired to the listener.
- No claim of 5517 handshake, login, character, world or movement compatibility.
- No public listener, Main realm, database, real credential, durable audit sink,
  Admin Panel or persistent configuration store.
- No Guild Wars, bosses, VIP runtime, Reborn runtime or Evolution Stage work.
- No packet-count/type/state limit: a packet does not exist at the neutral TCP
  layer. Those limits belong in the selected, captured protocol adapter.

## First unfinished task

Historical Phase 5 handoff: run the physical 5517 client on Windows 11 in isolated
GMTest with dummy accounts, record redacted auth/game byte vectors and negative
cases, and turn only confirmed vectors into a versioned 5517 adapter. Phase 6
later implemented only the safe seed-observation probe; the physical-client gate
was not reached. This technical path is now `PARKED`, not the active next task;
see `STATUS.md` and the corrected `ROADMAP.md`.
