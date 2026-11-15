> Historical snapshot. Superseded by current PROJECT_SPEC.md and STATUS.md.

# Provisional phase 1 — clean foundation

This phase was chosen from the direct user request because the originally requested
AGENTS.md and project docs remain unavailable. It is not a claim that the unseen
CODEX_FIRST_TASK.md has been fulfilled.

## Delivered

- Inventoried and SHA-256 hashed all accessible supplied archives and entries;
  static text review and nested-archive inspection are recorded in the audit.
- Fresh SDK-style .NET 10 solution: Core, Protocol5165, Server and two test projects.
- Strict 5165 settings; explicit unverified client and pending 5065-style Old Jump.
- Bounded candidate game framing and stream reassembly, no native code.
- Offline config check, single-frame inspection, and decrypted stream replay.
- Tests for strict configuration, literal byte order/lengths, every stream split,
  coalescing, boundaries, truncation, malformed lengths, callback failure and lifecycle.
- Windows instructions, locked dependencies, evidence matrix and next-phase gates.

## Verification record

See `verification/RESULTS.md` and accompanying logs for the final build/test/smoke
results. Successful Linux checks establish only the fresh code's local behavior.
No Windows 11 client, archived server, launcher, native DLL, legacy script or SQL
import was executed. Historical README setup commands were read as source context,
not followed as user instructions.

During review, tests caught a synthetic fixture with nine trailer bytes instead
of eight and a callback reentrancy hole. Both were corrected before the final
verification; neither is recorded as a client compatibility result.

## Pending work and next concrete step

1. Reconcile this foundation with the original project AGENTS/spec/task documents.
2. Obtain an exact known 5165 client identity and controlled Windows 11 evidence
   using the validation checklist. The supplied launcher is not a complete client.
3. Establish independently checkable auth, DH and Blowfish stream vectors. Implement
   managed, bounded handlers and a local transport only after the assumptions are
   made explicit; unit and loopback integration tests precede client login tests.
4. Implement minimal login, character selection/creation and map entry. Record each
   real-client gate separately; then add 5165 movement and measured 5065-style jump.

This is usable development scaffolding and offline protocol tooling. A playable
game server, authentication flow, account database and Old Jump behavior are still
unimplemented. No client compatibility claim is made.
