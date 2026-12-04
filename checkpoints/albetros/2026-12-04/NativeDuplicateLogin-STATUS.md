# Native5987 Duplicate Login candidate — 2026-12-04

Status: CANDIDATE ONLY; LOCAL EXECUTION DEFERRED.

Desktop Commander reported Ambaroski and Conquer5517test offline. Current Windows source, runtime logs and build outputs cannot be verified. The GitHub repository contains archived Albetros patches but the current Albetros.Game/Packet/PacketHandler.cs is not available at that path. No live changes, MSBuild, binary deployment or launcher hash updates were performed.

## Candidate
- NativeDuplicateLoginGate.cs: bounded, owner-reference-bound confirmation; monotonic 30-second expiry; no credentials/tokens stored; one-use consumption.
- NativeDuplicateLoginGateFixture.cs: 26 assertions authored, not executed. The fixture covers first attempt rejection, expiration, owner changes, cleanup, capacity and concurrency.
- Source commit 85033855a77ab75d9c86bc7c09d302207b360f92; fixture commit 7f8008371ed9e6da2f2b3aae8707065037836714.

## Integration gates
1. Read current local AGENTS.md, README.md, STATUS.md and actual GameServer, Kernel, Player, PacketHandler, Database.pullKey implementation and Login handoff. Back up exact current sources. Verify fresh, single-use authenticated handoff and ban checks; candidate cannot authenticate.
2. Verify an actual Native5987 duplicate warning response from reference/client evidence. Do not send guessed packet or treat a TCP close as a displayed warning.
3. First authenticated duplicate attempt: send qualified warning and record confirmation bound to UID and exact existing session; reject incoming session. Second fresh authenticated attempt within window: consume confirmation. No takeover before warning; no unauthenticated disconnect.
4. Execute takeover within a verified exclusive mutation path (including queued callbacks and persistence). Existing worldGate read-lock callbacks must not upgrade directly to a write lock. Revalidate owner and permissions. Save synchronously, wait for relevant outstanding writes and verify success, disconnect exact old owner, verify cleanup/registry removal and offline ordering, then load/register new owner. On any failure reject new login, never force acceptance or erase another session. Clear stale confirmations during ordinary owner cleanup. Do not allow retry confirmation to authorize a different UID or replacement session.
5. Build and run actual production-linked tests: invalid/banned/replayed handoff; first attempt leaves old client; second replaces; expired confirmation; concurrency; save failure; disconnect cleanup failure; shutdown race and old session callbacks; legacy regression. Verify client warning in local QA later. Only after successful build and regression checks update launcher SHA-256, stage deployment and update local STATUS.md.
6. Chat: previously observed candidate count offset 28 is not enough to establish full wire contract. Qualify exact inbound and outbound layouts from current local sources/reference and synthetic fixtures. Preserve permission checks and rate limiting. Away label, monster movement/visibility, NPC interaction and Main HUD remain open. No guessed opcodes, no modifications to working authentication, machine config or credentials.

Keep LocalStop and verified movement/revive behavior. No repeated manual tests for previously confirmed features unless regression is observed.
