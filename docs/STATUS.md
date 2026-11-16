# Classic Evolution — technical status

Updated 2026-11-16. This is the continuation checkpoint. It separates static
evidence, implemented code, executed tests and planned work. The authoritative
gameplay rules remain in `PROJECT_SPEC.md`.

## Current conclusion

The fresh modular C# implementation remains the best main core: it is the only
base whose boundaries, confirmed rules, copied-code risk and automated evidence
we control. Redux remains the organized world/repository design reference;
Albetros 1.1/5518 is the broad architecture/system reference; Korolos/Impulse are
the 5165-family protocol/gameplay references; CSV3 is GPLv3-aware research. No
legacy source is adopted wholesale and no supplied binary/build was executed.

The recommended client experiment is **5517 first in private GMTest**, with the
modified 5987 NewGeneration distribution as a reserve research path. This is not
a final client decision or compatibility claim.

## Git and continuation evidence

- Existing code/docs/tests and the 152-test foundation were inspected before
  changes; completed CLI/source work was not repeated.
- A local repository was initialized and the pre-change checkpoint committed as
  `b66d43f` (`checkpoint: validated foundation before next phase`).
- Interrupted client-audit output was checked before continuation; existing 4267
  and 5517 results were reused rather than started from zero.
- The original 134-item Idea Atlas is still unavailable. The project contains a
  structured backlog from the handoff summary, not proof that all 134 items were
  recovered or reviewed.

## Client/Drive audit — TESTED static evidence

Drive access succeeded. The old `CQ GPT` client folder contained four client
archives; the new separated `CLIENT GPT` destination was empty at audit time.
Exact 5165, 5187 and 5518 clients were not found.

| Artifact | Static result | Role |
| --- | --- | --- |
| 4267 | Full 7-Zip test PASS; 5,632 files; SHA `00913935…`; `version.dat=4267`; no Ninja path evidence | Historical comparison only |
| 5517 | Full test PASS; 26,838 files; SHA `e44d7a30…`; Ninja/Monk paths, no Pirate/Jiang path samples | Recommended primary bake-off |
| modified 5987 | 51,543-file bounded inventory; SHA `9e21f42c…`; modified/private and 240 nested archives not recursively audited | Reserve research candidate |
| 6090 | Full test PASS; 54,214 files; SHA `9f87bea7…`; Ninja/Monk/Pirate/Jiang path samples | Later-era comparison only |

No EXE/DLL/client/launcher was run. Selected `Conquer.exe` files were only hashed
and identified from PE headers. Protocol, license/redistribution, Windows 11,
login, world entry, movement and Old Jump remain untested for every client. See
`CLIENT_COMPATIBILITY_MATRIX.md` for exact evidence and gates.

## Implemented code

- Existing: strict Core config, six-class/level-40 Taoist/Reborn/item/VIP/potency
  rules, trusted-evidence anti-cheat policy, bounded candidate framing, offline CLI,
  bounded connection pump and one-use expiring auth→game handoff store.
- `SocketTransportConnection`: owns an already-connected stream socket, exposes
  cancellable byte receive/send and deterministic shutdown/disposal. It remains
  protocol-neutral.
- `ClassicEvolution.Authentication`: bounded normalized requests, account lookup,
  password-verifier and audit ports, dummy-hash path for missing accounts, uniform
  public credential rejection, locked/disabled handling, one-use handoff issuance,
  no password/hash audit fields and ticket revocation if success auditing fails or
  is cancelled.
- Solution now contains 15 projects with locked restore metadata.

Not implemented by that code: TCP listener/session supervisor, real password
hash algorithm/store, login attempt limiter, client password packet, handshake/
crypto, redirect codec, persistent/distributed handoff, account/character/world
database or any playable client path.

## Executed verification

- Targeted Authentication Release build: PASS, 0 warnings/errors.
- Targeted Authentication tests: PASS 10/10.
- Targeted Transport Release build: PASS, 0 warnings/errors.
- Targeted Transport tests: PASS 13/13, including actual loopback byte order/EOF,
  concurrent whole-send serialization, cancellation fault-close and disposal.
- Final locked solution restore, full Release build and all **167 tests**: PASS,
  0 failed/skipped, 0 warnings/errors.
- Existing 17 CLI checks were not rerun because CLI/server code did not change;
  their prior PASS remains the current CLI evidence.
- Platform: Debian 13 linux-x64, .NET SDK 10.0.404/runtime 10.0.15. Windows 11 and
  all real-client gates were NOT RUN.

## Administration/operations architecture completed as documentation

The new confirmed requirements are integrated into dedicated documents:

- GMTest-only now; Main inactive and isolated by database/config/secrets/logs/
  credentials/grants/endpoints.
- Server-side realm-scoped RBAC, default deny, Owner/GM and individually granted PM
  permissions, no gameplay/security bypass.
- One typed admin command backend for future console/web/in-game adapters.
- Immutable versioned game configuration with validation, preview, bounds,
  approval, effective time, safe-only hot reload, history and rollback.
- Categorized/redacted logging and protected searchable views; audit-grade economy,
  staff, sanction and configuration evidence.
- Defense-in-depth trust boundaries, authoritative gameplay, transaction and replay
  protection, secret management and GMTest-first detector calibration.
- Prioritized dependency backlog; no Admin Panel, RBAC/config runtime, persistent
  log pipeline, realm deployment or public Main is claimed implemented.

## Planned / blocked

- `NEXT`: minimum GMTest environment/audit contracts and a bounded listener/session
  supervisor with quotas, deadlines, overload/half-close/reset/shutdown tests.
- `UNDER REVIEW`: final fresh-core confirmation; 5517-first/5987-reserve client
  order; Evolution Stage caps/activation; economy pace; VIP pricing/time model.
- `BLOCKED on evidence/approval`: selected adapter, Windows 11 real-client login,
  character/world entry, movement and measured 5065 Old Jump.
- `PROPOSED`: persistence, gameplay vertical slice, RBAC/config/admin/log runtime,
  Event/Boss engines, economy/stages, VIP/Auto Hunt and detector adapters.
- `BLOCKED by policy`: active/public Main server before explicit Owner approval.

## Decisions awaiting the owner

1. Confirm the fresh modular core as the final core policy (recommended).
2. Approve 5517-first with modified 5987 as reserve research (recommended), or
   choose a different client evaluation order.
3. Approve/revise the proposed five Evolution Stages and activation model.
4. Later choose economy play bands/rates and VIP scope/prices/Auto Hunt limits.

These decisions do not block the next GMTest/listener/audit contracts. Resume from
backlog B-01/B-02 and C-04. Do not repeat the source audit, 167-test integration
run or 17 CLI checks unless relevant code/evidence changes.
