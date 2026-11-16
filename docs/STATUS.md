# Classic Evolution — technical status

Updated 2026-11-16 when development was explicitly paused after the successful
Phase 6 checkpoint `496b943`. That checkpoint preserves the complete Phase 6
Linux implementation/verification pass on top of Phase 5 commit `ee8fcbc`.
This document separates physical static evidence, implemented code, executed
tests and parked work that still requires explicit authorization and/or the
owner’s Windows 11 machine.

## Development pause — CONFIRMED

- Current project phase: **GAMEPLAY DESIGN AND ARCHITECTURAL EVALUATION**.
- New development phases and implementation are paused by owner instruction.
- Checkpoint `496b943` is the last successful **code** checkpoint. No code,
  configuration, test, protocol or gameplay file was deleted or changed when
  recording this pause.
- Do not start the `Server.dat` writer, real-client adapter, persistence, world,
  movement, Old Jump or any later system until the owner gives a separate order.
- Existing confirmed Classic 5165 gameplay and 5065-style Old Jump goals remain
  unchanged.
- Evolution Stages, economy values/progression, Boss systems, Guild Wars and
  PvP/PvE events remain design work requiring definition, comparison and owner
  approval before implementation. Existing proposals/backlogs are preserved but
  are not promoted to `CONFIRMED`, `IMPLEMENTED` or `TESTED`.
- Gameplay rules, progression, economy, event catalogue and long-term vision will
  first be discussed and approved in ChatGPT. Only explicitly approved results
  will later be transferred to Codex for documentation and separately authorized
  implementation.

## Current conclusion

The fresh modular C# core remains the previously approved and preferred technical
foundation; no new architectural implementation is authorized during this phase.
Physical 5517 remains the primary **test candidate** and modified 5987 remains
reserve; the final client is still open. Classic 5165 gameplay and 5065-style Old
Jump remain the confirmed product target and were not changed in this phase.

We are closer to a real connection because the audited physical `Conquer.exe`
now independently confirms the first seed message and important response/connect
offsets, and a private loopback evidence host can send that exact seed. We are
**not yet at a real login**: the client has not run, a safe way to direct its
encrypted `Server.dat` to loopback is unresolved, and no credential-bearing
request has been decoded or authenticated.

## Continuation and project evidence

- Phase 6 started from clean Phase 5 checkpoint `ee8fcbc`; all 17 prior projects,
  201 tests, documentation and decisions were preserved.
- The solution now contains **20 projects**: new `Protocol5517`, `GMTest` host and
  `Protocol5517.Tests` were added without changing the existing server/domain
  dependency direction.
- No legacy project, client, launcher, EXE, DLL, SQL or script was executed. The
  physical client was inspected only as bytes/PE disassembly. Text files were
  streamed from the original local 5517 archive without extracting/running code.
- Guild Wars, bosses, VIP runtime, Reborn runtime, Evolution Stages and events
  remain intentionally untouched.

## Phase 6 implemented

### Physical 5517 static evidence

- `Conquer.exe` SHA-256 remains
  `b6ba5ab8573ec073ea271f57b16fa14de1c67bfb44efd5aa7cfbfc0d3b488a62`.
- Its type `1059` handler reads a 32-bit seed at offset 4, calls `srand`, then
  `rand` 16 times. Independent sources agree on the exact eight-byte message.
- Its type `1055` handler reads 32-bit fields at offsets 4/8, port at 12, another
  value at 16 and address at 20, then uses address/port for the game connection.
- Its decrypted type `1052` builder declares 28 bytes, with 32-bit fields at 4/8
  and 16 opaque bytes at 12.
- Exact login request construction remains unproven. Legacy `1055` response
  implementations conflict at 32/52/54/82 bytes. Physical crypto strings confirm
  families, not DH layout, key/IV order or state transitions.
- Full-archive text inspection showed `StartGame.ini` selects `zftqat/TQAT.exe`
  and does not configure the account endpoint; `GameServer.ini` is empty.

### Evidence-bounded adapter and host

- `ClassicEvolution.Protocol5517` encodes only the confirmed eight-byte type
  `1059` seed and strictly parses only an already-decrypted 28-byte type `1052`
  body. Unknown field semantics remain opaque.
- `LoginObservationSessionHandler` sends the seed with partial-send handling,
  counts arbitrary fragmented reply bytes, zeroes receive buffers and stops on
  EOF, timeout or 4096-byte cap. It never stores/logs payload, credential, seed,
  token, hash or key.
- Unknown/malformed reply bytes are recorded only as opaque observation. They are
  never reported as authentication or compatibility.
- `ClassicEvolution.GMTest` reuses the Phase 5 realm loader, TCP listener/session
  supervisor and limits. It hard-codes `127.0.0.1`, has no public bind option,
  writes sanitized JSONL and shuts down on `Ctrl+C`.
- The host deliberately has no account store, credential decoder, auth call,
  `1055` encoder, game redirect/listener, client launcher or `Server.dat` writer.
  This is the exact safety boundary imposed by currently verified evidence.

### Windows 11 procedure

- `scripts/phase6/Prepare-GMTest.ps1` checks Windows 11, SDK 10.0.404, version
  5517 and exact hashes for `Conquer.exe`, `Server.dat` and `version.dat`; it then
  validates only reviewed fresh code. It never executes the client.
- `scripts/phase6/Start-LoginObservation.ps1` starts the loopback-only host and
  writes only sanitized ignored logs under `artifacts/gmtest/phase6`.
- `docs/PHASE_6_WINDOWS_GMTEST.md` gives exact commands, stop conditions, expected
  outputs and evidence meanings. It prohibits public exposure, real credentials,
  unknown editors/launchers and automatic client execution.

## Actually tested

- Locked restore: **PASS**, all 20 projects.
- Full Release build: **PASS**, 0 warnings / 0 errors.
- All **214 automated tests**: **PASS**, 0 failed / 0 skipped.
  - existing: Core 36, Protocol5165 24, Gameplay 48, AntiCheat 26,
    Transport 25, Handoff 10, Authentication 10, Operations 22;
  - new Protocol5517: 13.
- New tests cover exact seed bytes, strict decrypted connect shape, rejected
  lengths/types, partial seed sends, fragmented opaque replies, EOF disconnect,
  idle timeout, observation cap, unknown input and absence of credential-like
  content from serialized audit.
- One new test uses a real IPv4 loopback `TcpSessionServer` connection. It proves
  seed delivery and sanitized fragmented-byte observation, **not** a client login.
- The new GMTest host `--help` path ran successfully. Existing 17 offline server
  CLI checks were not repeated because `ClassicEvolution.Server` did not change.
- Platform: Debian 13 linux-x64, .NET SDK 10.0.404/runtime 10.0.15.
- Windows 11 preparation scripts: authored/static-reviewed, **NOT RUN**.
- Physical 5517 launch/TCP/login/redirect/game/world: **NOT RUN**.

Current evidence is `docs/verification/phase6_protocol5517_targeted.trx` plus
nine `phase6final_*.trx` files. Older Phase 1–5 evidence remains historical.

## Exact login stop point

There are two sequential blockers:

1. **Before physical TCP:** no reviewed way yet to rewrite the encrypted 5517
   `Server.dat` account endpoint to `127.0.0.1:9958`. The patch address in
   `AutoPatch.dat` is not proof of an account endpoint. Unknown editors/launchers
   will not be used.
2. **After the first seed:** if the client reaches the probe, the server can send
   exact type `1059` and safely prove whether reply bytes arrive. It cannot yet
   determine the request length/fields, decrypt a password, call the existing
   authentication service or encode a safe `1055` response. Consequently no
   handoff, game DH exchange, character selection or world entry is possible.

Therefore the answer to “does 5517 connect?” is **NOT TESTED**, not yes/no. A
synthetic/loopback connection passed but is not a physical-client result.

## What remains

- Verify a safe account endpoint/bootstrap method for the exact 5517 artifact.
- Run `Prepare-GMTest.ps1` on Windows 11, then the physical client manually in a
  private/host-only environment and return only sanitized evidence.
- Once reply bytes are observed, derive and independently confirm request length,
  login cipher and total `1055` response shape from deliberately non-secret test
  input; add captured/redacted vector and negative-state tests.
- Then connect the adapter to existing authentication contracts, add synthetic
  persistent account/password/attempt-limit migrations and issue one-use handoff.
- Confirm game redirect/DH before character creation/selection, Twin City,
  movement/jump and finally measured 5065 Old Jump.

## Parked next technical task — not authorized to start

When development is explicitly resumed, the first technical gate remains the
bounded static specification/test for the 5517 `Server.dat` endpoint format;
only a round-trip-verified writer may unblock the first physical TCP observation.
The Windows owner procedure then begins with Step 1 of
`docs/PHASE_6_WINDOWS_GMTEST.md`; the client must not be launched until the
account endpoint method is reviewed. No part of this parked work should begin
from this status update alone.
