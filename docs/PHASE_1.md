# Controlled foundation phase

This phase completed source selection and implemented the first protocol-neutral
rules. It follows the current user-authored `PROJECT_SPEC.md`; it does not claim
conformance to the unavailable documents from the original oversized ZIP.

## Delivered

- Static inventories and comparison of all 20 unique uploaded archives, the
  NewGeneration client and reachable nested sources; no unknown binary executed.
- Main-core decision: retain the reviewed fresh implementation and use legacy
  sources only as evidence/design references under their actual license limits.
- Thirteen-project .NET 10 solution: Core, Gameplay, AntiCheat, Transport,
  Handoff, candidate Protocol5165, offline Server and six test projects.
- Implemented six-class, Taoist specialization, Reborn, item-limit, VIP eligibility,
  display-potency and anti-cheat policy contracts.
- Candidate-client metadata separated from the Classic 5165 gameplay profile.
- Protocol-neutral bounded receive/send pump and a bounded, expiring one-use
  auth-to-game ticket store; neither is wired to a live socket/login service yet.
- Updated architecture, validation gates and implemented/tested/planned status.

## Verification

Locked restore, Release build, 152 tests and 17 CLI checks passed on Linux.
See `verification/RESULTS.md`. This validates pure policies and offline diagnostics,
not Windows 11, a selected client, live networking or a playable server.

## Next controlled slice

Add a real loopback socket adapter around the bounded transport and an explicit
authentication boundary around the implemented handoff store. Use independently
specified vectors for one client candidate; keep gameplay rules unchanged and
require the gates in `VALIDATION_5165.md` before a client selection.
