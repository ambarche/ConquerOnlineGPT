# Anti-cheat domain policy — implementation and evidence

Updated 2026-11-15 against the current `AGENTS.md` and `docs/PROJECT_SPEC.md`.
This is fresh protocol-independent policy code. No archived implementation,
executable, native library, client scanner or account data was used.

## Implemented scope

`src/ClassicEvolution.AntiCheat` contains `AntiCheatCase` and its observation,
decision, status and snapshot contracts. One single-caller case represents one
stable authenticated account. There is no role, VIP tier, staff flag, privileged
name, bypass delegate or special-case exemption in this API.

The host supplies a trusted UTC time and a stable evidence ID plus episode ID.
The episode ID identifies one unresolved incident; rechecking that incident is
not automatically a separate offense. Evidence IDs identify individual verified
observations, so retries do not repeat warnings or sanctions.

`EvidenceAssessment.UntrustedReport` is ignored for sanctions and cannot clear
an existing action block. `ConfirmedViolation` and `ConfirmedClear` may only be
created by a trusted verification boundary. The enum itself does not verify
anything, authenticate its caller or make client-supplied data trustworthy.

## State transitions

| Event | Result |
| --- | --- |
| First trusted confirmed violation | Emit one warning, immediately block actions, require removal verification; original deadline is first finding UTC + exactly five minutes. |
| Fresh confirmed recheck of the same active episode before deadline | Stay blocked, require a recheck; no second warning and no ban. |
| Fresh confirmed still-present finding at or after original deadline | Emit one ban decision; action block remains. |
| Distinct confirmed episode after first warning | Emit a repeat-offense ban immediately, with no second warning. |
| Confirmed violation after a trusted clear, even with the old episode ID | Treat as a confirmed repeat; emit a ban. |
| Trusted clear for the warned episode | Release the action block/recheck requirement while retaining warning history and original deadline. |
| Unrelated episode's clear | Ignore; it cannot clear the active case. |
| Client/session restart or reconnect (`RequireRecheck`) | Previously warned nonbanned account is blocked pending a fresh trusted check; original deadline and warning remain. |
| Server restore (`Restore`) | Replay validated evidence history; previously warned nonbanned account needs a fresh trusted check. Banned state remains banned. |
| Deadline passes without fresh confirmed evidence (`Evaluate`) | Stay blocked and show deadline reached; missing evidence does not fabricate a ban. |
| Exact duplicate evidence ID and content | Ignore without repeating effects; an old clear cannot satisfy a post-restart fresh check. |
| Reused evidence ID with changed content/episode | Reject as invalid data; do not clear or reset the case. |
| New evidence after a ban | Remain banned; no repeated warning/ban effect is emitted. |

Narrow evidence interpretation: a verified clear arriving after the deadline
does not establish that the cheat was present at the deadline. In the absence
of a fresh confirmed persistence/repeat finding, it clears the block without a
retrospective inferred ban. The user rule still bans confirmed persistence at
or after five minutes. A missed scan, disconnected client or untrusted claim
cannot establish the persistence condition by itself.

## Restart and persistence contract

`CaptureSnapshot` returns a defensive read-only copy containing account ID,
creation UTC, last operation UTC, schema version and applied verified evidence
records with their original timestamps. Schema1 fixes the remediation period
at five minutes. The persisted first warning record therefore determines the
original deadline exactly; restore never starts a new five-minute interval.
Changing this period later requires an explicit schema/migration decision.

`Restore` reconstructs warning, deadline, clear history and ban through canonical
chronological replay. It rejects unsupported schemas, malformed identifiers,
untrusted/noncanonical records, duplicate IDs, backward/future checkpoint times
and oversized histories. It then requires a fresh check for a previously warned
account. An old evidence ID cannot be replayed to satisfy that check.

The checkpoint is bounded to4096 applied records. One slot is reserved for a
terminal ban, so pre-deadline observations cannot exhaust the ability to record
a confirmed sanction. Full nonterminal history is rejected rather than dropped;
warning history and the action block remain. Production persistence will need a
reviewed archival/compaction strategy that preserves idempotency and incident
history, rather than resetting a full case.

UTC offset must be zero and host operation time cannot go backward. These are
guards, not a secure clock source. The eventual host should use a monotonic
in-process scheduler and trusted UTC for persisted cross-restart deadlines.

The snapshot is not cryptographically authenticated. The storage adapter must
bind it to the authenticated account, protect integrity, serialize concurrent
operations and atomically persist decisions plus idempotent warning/ban effects.
Those integration duties are not implemented by this pure library.

## Actual verification

Release test command executed with the official workspace .NET10 SDK and
workspace-owned XDG/NuGet directories:

```text
dotnet test tests/ClassicEvolution.AntiCheat.Tests/ClassicEvolution.AntiCheat.Tests.csproj --configuration Release --nologo
```

Result: **26 passed, 0 failed, 0 skipped**; compilation respects common nullable,
deterministic and warnings-as-errors settings. Evidence:
`../verification/anti-cheat-tests.log` and the final solution TRX file.

Tests cover exact299999/300000/300001ms boundaries, same versus repeat incidents,
untrusted reports, missing evidence, late verified clear, duplicate/conflicting
IDs, unrelated clear, reconnect after clearing, old-clear replay, unresolved
restore after deadline, JSON snapshot round-trip, retained warning/ban state,
malformed snapshots, UTC/clock rollback, read-only snapshot ownership and the
bounded checkpoint including its reserved final ban slot.

An initial xUnit analyzer failure (`Assert.Single` filtering style) was corrected
before the successful run. The test runner also prints a nonfatal artifact-path
fallback diagnostic when `VSTEST_ARTIFACTS_DIRECTORY` is not supplied; final
solution verification may provide that path explicitly.

## Not implemented or tested

- Real cheat detection or a source of authenticated client-integrity evidence.
- OS/process scanning, drivers, invasive monitoring or client restart detection.
- A database adapter, cryptographic checkpoint authentication, transactional
  outbox, distributed synchronization or durable production ban list.
- Scheduling scans, disconnect/reconnect hooks in a live session server, or
  gating every gameplay action through this policy.
- Warning UI, actual account bans, Windows11 client tests or live enforcement.

Accordingly, **the policy and its tests are implemented; functioning anti-cheat
enforcement is not claimed**. The host must wire and verify those integration
boundaries uniformly for normal players, all VIP tiers and staff.
