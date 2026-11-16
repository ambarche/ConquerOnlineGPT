# Classic Evolution — technical status

Updated 2026-11-16 after Phase 5. This is the continuation checkpoint. It
separates static evidence, implemented code, executed tests and planned work.
The authoritative gameplay rules remain in `PROJECT_SPEC.md`.

## Current conclusion

The owner has confirmed the fresh modular C# implementation as the main server
core. The confirmed client evaluation order is physical 5517 first in private
GMTest, with modified 5987 as reserve. Final client selection remains open until
a real Windows 11 handshake/login/world test passes. Classic 5165 gameplay and
5065-style Old Jump remain independent confirmed targets.

Redux remains the organized world/repository reference; Albetros 1.1/5518 the
broad architecture and closest 5517 protocol candidate; Korolos/Impulse the
5165-family comparison; CSV3 GPLv3-aware research. No legacy source is adopted
wholesale and no supplied binary/build was executed.

## Continuation and Git evidence

- Phase 5 continued from clean checkpoint `f655cdc` (`complete client audit and
  networking phase 4`); no prior source inventory, 167-test run or CLI suite was
  repeated before relevant code changed.
- The solution now contains **17 projects**. The previous 15 projects, tests,
  documentation and decisions were preserved.
- Eight `docs/verification/phase5final_*.trx` files are the current automated
  evidence. The Phase 5 checkpoint commit is created after this status update.
- The original 134-item Idea Atlas remains unavailable; the structured backlog is
  based on the handoff summary, not a claim that the original was recovered.

## Phase 5 implemented

### Isolated GMTest operations

- New `ClassicEvolution.Operations` project.
- Strict realm loader accepts only non-public `gmtest` + `Development`, requires
  an access allowlist, rejects Main/shared resource names and unknown JSON fields,
  and permits only a dedicated `env:CLASSIC_EVOLUTION_GMTEST_*` database secret
  reference. `config/realms/gmtest.json` stores no credential.
- Environment secret provider resolves the reference at runtime. No value is
  written to config or audit events.
- Realm-scoped RBAC is deny-by-default, rejects unregistered permissions, supports
  explicit roles, expiry and suspension, and gives Owner explicit registered
  permissions rather than an authorization bypass.
- One admin command boundary validates request metadata, authorizes, prevents a
  duplicate realm/correlation execution and audits denied, duplicate, accepted,
  succeeded and failed outcomes. Initial audit failure prevents mutation.
- Versioned integer-configuration foundation provides bounds, immutable snapshots,
  preview, optimistic version checks, safe/restart-required modes, audit-before-
  publish activation and rollback as a new version.

These are tested in-memory boundaries, not a deployed realm. Database provisioning,
real allowlist/firewall, persistent staff/grants, durable audit/config stores, MFA,
Admin Panel, reset and backup/restore remain unimplemented.

### TCP network foundation

- `TcpSessionServer` binds/listens on a real TCP socket, owns accepted sockets and
  supervises session lifetime without assuming a Conquer packet format.
- Global and per-IP concurrent connection caps, backlog, overload rejection,
  receive/send deadlines, maximum I/O operation bytes, cumulative inbound and
  outbound session budgets and typed lifecycle audit are enforced.
- Outbound budget is reserved before bytes are sent; excess data is rejected
  without leaking the over-budget write.
- Shutdown stops accept, cancels sessions, waits for a bounded graceful drain and
  force-closes only after the configured timeout.
- Existing byte pump preserves arbitrary TCP fragmentation, partial writes and
  EOF. Packet-level count/type/state limits remain adapter work because no 5517
  packet format has been confirmed.

The listener is not composed into `ClassicEvolution.Server`, binds nowhere during
normal execution and is not a public service.

## 5517 compatibility research — static only

The physical 5517 archive is present and integrity/hash evidence remains recorded,
but the current runtime is Linux and no client executable was launched. Static
analysis found:

- Albetros 1.1 and 5518 are identical for the inspected login seed/response,
  login cipher, game DH exchange, connect, walk, general-data and action files;
  their `Player.cs` differs.
- Candidate Albetros flow: seed type 1059; auth request 1060/1086 with username at
  offset 4 and encrypted password block at offset 132; response type 1055; DH/IV
  game exchange; connect type 1052; player info type 1006; walk type 10005;
  general data type 10010 with enter-map 74 and jump 137.
- Impulse Base 5165 conflicts at login: fixed 276-byte request and a different
  redirect structure, with no inspected Albetros-style seed step.
- Albetros contains plaintext password logging, native/unsafe crypto parsing,
  incomplete/unknown character fields, commented world-entry sends and aggressive
  timestamp kicks. None of those are copied.

Therefore 5517 compatibility is **NOT TESTED**. Missing evidence is a Windows 11
launch/dependency result and redacted real-client vectors for valid/invalid auth,
redirect, DH reply/key/IV transition, one-use game connect, role selection, world
entry, walk and jump. Full findings: `audit/CLIENT_5517_PROTOCOL_RESEARCH.md`.

## Executed verification

- Locked restore: PASS, all 17 projects.
- Full Release build: PASS, 0 warnings / 0 errors.
- All **201 automated tests**: PASS, 0 failed / 0 skipped.
  - Core 36; candidate protocol 24; gameplay 48; anti-cheat 26;
  - Transport 25; Handoff 10; Authentication 10; Operations 22.
- New network integration/load evidence: real loopback split bytes/EOF, idle
  timeout, global and per-IP overload, inbound/outbound budgets, 32 concurrent
  short connections and graceful shutdown.
- Existing 17 CLI checks were not rerun because CLI/server code did not change;
  their prior PASS remains current.
- Platform: Debian 13 linux-x64, .NET SDK 10.0.404/runtime 10.0.15.
- Windows 11 and every real-client compatibility gate: NOT RUN.

## What still does not work

- No 5517 login packet, password protection, redirect, DH/Blowfish state or game
  codec is implemented; no handshake has passed.
- No persistent account/password store, lockout, database, migrations, character
  create/select, world/map, movement adapter or Old Jump runtime exists.
- No deployed GMTest endpoint, real credential, durable audit/config/RBAC store,
  Admin Panel or public Main exists.
- Guild Wars, bosses, Event Engine content, VIP/Auto Hunt runtime, Reborn runtime
  and Evolution Stages intentionally remain backlog items until the first playable
  login→character→world→movement path is stable.

## Remaining owner decisions

No decision is needed for the main core or client test order; those are confirmed.
Later decisions remain Evolution Stage caps/activation, economy pace/rates, VIP
scope/prices/Auto Hunt limits and first Event Engine reward budgets. None blocks
the next login foundation.

## First next unfinished task

On an isolated Windows 11 GMTest machine, execute the physical 5517 client with
dummy accounts and collect redacted auth/game handshake vectors plus negative and
reconnect cases. Implement only the confirmed versioned adapter fields, packet
state/count/rate limits and crypto transition. Add synthetic persistent account/
password/migration support behind the existing GMTest secret boundary, then
compose:

`TCP listener → 5517 adapter → authentication → one-use handoff → game connect`.

Character selection, first map entry and authoritative movement follow that gate.
