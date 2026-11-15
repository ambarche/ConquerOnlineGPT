# Classic Evolution — technical status

Updated 2026-11-15. This file separates implemented code, executed verification
and planned work. `PROJECT_SPEC.md` is the authoritative gameplay specification.

## Source analysis and core decision

**Completed static analysis:** 22 materialized attachments / 20 unique archive
hashes, plus the separately downloaded Drive client. The user's latest ten
attachments repeat already-local source names and were not downloaded again, per
instruction. All known local sources remain preserved with SHA-256 inventories.

The Drive `-NewGeneration-.rar` is a client distribution labelled 5987, not a
server source or verified client for this project. The new source batch added
CSV3, Exodus/Exodus5290, CoServer V3, ConquerServer v2, Redux, Basic, CoFuture4267,
Impulse Base and encrypted CoEmu. CoEmu remains unread because its RAR headers are
encrypted. `ExodusBinaries.zip` is actually RAR4; one `.suo` has a CRC error, but
58 C# files, its project and solution were independently recovered with valid CRCs.

**Working engineering direction / recommendation:** the fresh modular
implementation remains the current core; final owner confirmation is pending.
Redux is the strongest organized design reference in the latest batch; Albetros is a useful
broader architectural/system reference; Impulse/Korolos are protocol candidates;
CSV3 supplies component ideas under GPLv3. None is selected wholesale. Detailed
evidence is in `docs/audit/SOURCE_FAMILY_A.md`, `SOURCE_FAMILY_B.md`,
`ARCHIVE_RECOVERY.md` and `SOURCE_SELECTION.md`.

License result: only use code when an applicable grant and third-party terms are
established. CSV3 carries GPLv3. ConquerServerBasic contains an attribution-based
permission notice. The Albetros 5518 readme contains limited credit/community
terms. Most other reviewed cores have no clear overall reuse grant; those sources
are research references and are not copied into the fresh solution.

**Current workspace availability:** validated extracted reference trees and
per-archive inventories are present for the readable source families. The original
uploaded raw archives are not exposed as standalone workspace files, but their
hashes/listings/reference text remain available and no re-upload is needed. The
separate raw NewGeneration client archive is present. CoEmu remains header-encrypted.

## Implemented

- Fresh .NET 10 solution with deterministic builds, nullable analysis, warnings
  as errors and locked dependency resolution.
- Strict configuration for Classic 5165 gameplay, optional candidate client
  metadata, pending 5065-style Old Jump and unverified compatibility.
- Six final classes: Trojan, Warrior, Archer, Water Taoist, Fire Taoist and Ninja.
- Initial Taoist specialization to Water/Fire at level 40.
- Maximum two Reborns; first Water at 110, other classes at 120; second at 130;
  free choice among all six final classes at each eligible Reborn.
- Plus 0..9, damage-reduction magnitude 0..5, VIP None/1/2/3 and Auto Hunt
  eligibility only for VIP1..3.
- Potency as validated display metadata outside the hit-application API.
- Pure anti-cheat policy for trusted evidence: one warning, action block, persisted
  five-minute deadline, reconnect/restart recheck, confirmed repeat/persistence
  bans, duplicate protection and no privilege bypass.
- Protocol-neutral bounded connection pump: arbitrary inbound chunks, partial
  outbound writes, whole-send serialization, owned queued bytes, explicit limits,
  one receive lifecycle and fault-closed behavior after I/O/handler failure.
- Thread-safe single-process auth→game handoff store: cryptographic 256-bit
  URL-safe tokens, 30-second default expiry, exact one-use consumption, bounded
  outstanding tickets, collision handling and exact-account revocation.
- Bounded incremental candidate 5165 game-envelope decoder and offline inspection
  CLI. This decoder is research tooling, not a selected live adapter.
- Project governance/documentation aligned to the master handoff: authoritative
  spec, decision register, actual source inventory, target architecture, proposed
  Evolution Stages, prioritized Event/Boss backlog, economy guardrails and gated
  roadmap. Proposed values/content remain separate from confirmed rules.

## Tested in this environment

- Locked restore: passed with lock files for all 13 projects, including the new
  Transport/Handoff libraries and tests.
- Release build: passed with 0 warnings and 0 errors across 13 projects.
- **152 tests passed, 0 failed, 0 skipped:**
  - Core/configuration: 36
  - Candidate protocol framing/stream lifecycle: 24
  - Gameplay rules: 48
  - Anti-cheat state machine/snapshot lifecycle: 26
  - Bounded transport pump: 8
  - Auth/game handoff tickets: 10
- **17 CLI smoke checks passed**, including candidate 5518 metadata without live
  adapter selection, six-class rule output, malformed config/frame rejection,
  split/coalesced stream replay and explicit unverified compatibility. The CLI
  code did not change in this slice, so these already-passing checks were not rerun.

These checks ran on Debian linux-x64 with .NET SDK 10.0.404. They prove the fresh
code's local contracts only. No supplied legacy solution, EXE/DLL, script, SQL,
launcher or client was executed.

## Planned / not yet implemented

- A selected client/wire adapter. 5165 and 5518 are candidates; neither is final.
- A real TCP `Socket` adapter/listener, loopback integration, cancellation/deadline
  policy, reconnect orchestration and per-connection runtime composition. The
  current Transport module is a tested pump over an abstract connection only.
- Authentication/password verification, independently verified redirect vectors,
  DH/crypto, and persistent/distributed handoff storage. The current Handoff
  module is an in-memory ticket boundary, not a login service.
- Account storage, character creation/selection, map loading, world entry and
  persistence.
- Complete combat, skills, inventory/equipment, item upgrade operations, drops,
  economy, guilds, teams, trade, NPC scripting and quests.
- An Auto Hunt execution loop; only VIP eligibility exists.
- Real potency rendering/packet integration; only the combat-independent domain
  boundary exists.
- 5065-style Old Jump. Timing, animation, collision and two-client behavior need
  measured 5065 reference evidence and a selected client.
- A real trusted cheat detector, persistent repository, action-gating middleware
  and ban-effect adapter. The current anti-cheat module decides policy only.
- Windows 11 build/runtime and real-client login/map/movement validation.

Therefore this is a tested modular foundation with a completed technical audit
and working-core recommendation, not yet a playable Conquer server. The next
controlled development slice is a
real loopback socket adapter around the bounded pump, followed by an authentication
boundary around the handoff store. Client-specific codecs remain blocked on
independently verified evidence rather than filename/version assumptions.

## Master handoff reconciliation

Completed on 2026-11-15 without discarding prior work:

- `AGENTS.md` now preserves the public-quality/persistent-server vision, status
  taxonomy, open-decision rules, economy/power exclusions and required documents.
- `PROJECT_SPEC.md` incorporates VIP monetization boundaries, full client restart,
  audit/false-positive correction, lag/Auto Hunt exclusions, persistent progress
  and the no-new-permanent-power rule.
- Added `DECISIONS.md`, `SOURCE_INVENTORY.md`, `EVOLUTION_STAGES.md`,
  `EVENT_IDEA_BACKLOG.md`, `ECONOMY_DESIGN.md` and `ROADMAP.md`.
- Expanded `ARCHITECTURE.md` across all requested bounded contexts and updated
  historical audit notes so Classic 5165 gameplay is not confused with a mandatory
  5165 client.
- The handoff's competitor research is treated as a summary only. The missing
  original 134-concept Idea Atlas is explicitly `BLOCKED`, not claimed as reviewed.

No C#, project, configuration or verification script changed during this
documentation reconciliation. Therefore the already-passing locked restore,
Release build, 152 tests and 17 CLI checks were not repeated. Their scope and
limitations remain unchanged.

### Not completed

- Final core policy and client/wire selection are not owner-approved.
- Evolution stage caps/activation, economy pace/rates and VIP offer/time limits
  are not finalized or implemented.
- Event/Boss ideas are a prioritized backlog; no Event Engine/content is coded.
- Live TCP/auth, database, character/world, movement/Old Jump, combat/items,
  real anti-cheat enforcement, Windows 11 and real-client validation remain open.

### Decisions awaiting the owner

1. Confirm the fresh modular core as the final core policy (recommended).
2. Approve the client evaluation order: 5165-first with 5518 comparison
   (recommended), 5518-first, or a full parallel bake-off.
3. Approve/revise the proposed five Evolution Stage caps and hybrid readiness gate.
4. Choose economy playtime/upgrade pace bands and later the numeric model.
5. Choose VIP account scope, duration/prices and Auto Hunt time-wallet model.

These decisions do not block the next protocol-neutral infrastructure task.

### Next concrete task

Implement and test a real loopback `SocketTransportConnection` plus authentication
service contracts composed with the existing one-use handoff store. Do not invent
client password/crypto packets until independently verified vectors exist.

## Continuation checkpoint

After the usage-limit interruption, work resumed by reading this status, the
specification, persistent instructions, audit reports, file timestamps and final
verification artifacts. The existing `phase2final` results were not repeated
before development because no relevant code had changed. The interrupted patch
was inspected first and found complete; it was not reapplied blindly.

This continuation added Transport/Handoff plus their tests to the solution. Only
the two new restore/build/test trees were exercised first. After they passed, the
changed solution graph justified one strict locked restore, one full Release build
and one full 152-test integration run. The unchanged CLI checks and completed
archive/source audit were deliberately not rerun. Machine-readable evidence is in
`docs/verification/phase3final_*.trx`; the latest source manifest/package must be
generated only after this status text is final. The external deliverable record
holds the resulting package hash so the package does not describe itself.

Resume next from the real loopback socket adapter and authentication boundary. Do
not redo the completed source selection, 152-test run or 17 CLI checks unless
relevant code/evidence changes.
