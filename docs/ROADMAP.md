# Classic Evolution — controlled development roadmap

Updated 2026-11-15. This roadmap is gate-based. A later phase may be designed in
parallel, but it is not called complete until its acceptance evidence exists.

| Phase | Scope | Status | Exit gate |
| --- | --- | --- | --- |
| A0 — Source audit | 20 unique uploads + NewGeneration, versions, coverage, defects, dependencies, licenses | TESTED static evidence / CoEmu BLOCKED | Inventory and candidate comparison documented; no unknown binary run |
| A1 — Fresh foundation | Config, gameplay rules, anti-cheat policy, candidate framing, transport pump, handoff store | IMPLEMENTED / TESTED | Locked restore, 13-project Release build, 152 tests |
| B0 — Governance/design | Master spec, decisions, inventory, architecture, stages, events, economy and roadmap | IMPLEMENTED documentation; open decisions UNDER REVIEW | All requested docs cross-linked; confirmed vs proposed separated |
| D1 — Runtime transport/auth boundary | Real socket adapter/listener, cancellation/deadlines, auth service boundary, handoff composition | NEXT / PROPOSED | Loopback fragmentation/coalescing/disconnect/timeout tests; no state leak |
| D2 — Client/adapter bake-off | 5165 and 5518 evidence profiles, auth/game handshake/crypto vectors | UNDER REVIEW | V0–V6 comparison; exact client hashes; bad-login/reconnect cases |
| D3 — Persistence and identity | Accounts, credentials, characters, migrations, atomic repositories, backup/restore | PROPOSED | Character create/select/reconnect with synthetic DB and recovery tests |
| D4 — Basic world and movement | Maps, sessions, visibility, walk/run/jump, collision, portals, Old Jump | PROPOSED / Old Jump evidence BLOCKED | Two-client observed movement; measured 5065 reference; authoritative correction |
| D5 — Gameplay vertical slice | Combat, skills, inventory/equipment, drops, Reborn, one NPC/quest loop | PROPOSED | End-to-end deterministic tests for all six classes and item/reward transactions |
| E1 — Event/Boss engines | Scheduler, registration, instances, scores, contributions, rewards, logs, admin controls | PROPOSED | One PvP, one Guild and one Boss/PvE event pass lifecycle/restart/abuse tests |
| E2 — Economy/Evolution | Stage policy, telemetry, simulation, sources/sinks, market/offline stalls | UNDER REVIEW | Owner-approved caps/pace; simulated and closed-test economy within bands |
| E3 — Content increments | Quests, zones, events, bosses, garments and seasonal prestige one bundle at a time | PROPOSED | Per-content specification, budget, abuse tests and rollback plan |
| P1 — Public readiness | Website/admin, observability, security review, load/soak, incident/backup operations | PROPOSED | Windows 11 client validation, soak/error budget, restore drill and launch checklist |

## Immediate development phase D1

Implement only protocol-neutral runtime infrastructure first:

1. `SocketTransportConnection` around the tested pump with bounded buffers.
2. Loopback listener tests for fragmented/coalesced input, partial writes, EOF,
   cancellation, deadlines, concurrent sends, disconnect and resource cleanup.
3. Authentication service contracts: account lookup, password verifier, attempt
   result and audit event, without inventing a client password packet.
4. Compose successful auth to the existing one-use handoff store; prove expired,
   replayed, wrong-account and restart-invalidated token behavior.
5. Keep client-specific packets/crypto out until independent vectors exist.

This work can proceed without choosing 5165 vs 5518 and does not change gameplay.

## Client decision workstream

Run the same evidence gates for each candidate:

- exact client artifact hash/provenance and Windows 11 behavior;
- auth request/response, password protection and redirect bytes;
- DH/key/IV/cipher transition and post-handshake framing;
- role creation/selection and first map entry;
- movement packet fields and correction behavior;
- license/redistribution constraints.

Recommendation: attempt the 5165 evidence path first while maintaining a 5518
comparison sheet. Do not implement two production adapters speculatively.

## First gameplay/content milestone

After D1–D5, build a thin vertical slice rather than many events:

- one account and one character;
- one map with authoritative movement;
- basic class stats/combat for a bounded fixture;
- one monster, one drop, inventory/equip transaction;
- one NPC quest with atomic reward;
- one simple scheduled competition using the Event Engine;
- restart/reconnect and audit evidence.

Only then promote the prioritized event/boss backlog one system at a time.

## Owner decision checkpoints

1. Confirm fresh modular core as final policy or choose another option.
2. Approve client evaluation order; final adapter waits for V0–V6 evidence.
3. Approve/revise Evolution Stage caps and activation model.
4. Select economy pace bands and upgrade philosophy.
5. Select VIP entitlement/time model.
6. Approve the first Event Engine vertical-slice event after the runtime foundation.
