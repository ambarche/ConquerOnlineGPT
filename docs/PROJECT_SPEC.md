# Conquer Online — Classic Evolution: authoritative working specification

Updated 2026-11-15 from the user's direct master handoff. This file contains
confirmed requirements. Proposed progression stages, event priorities and economy
values live in their dedicated documents and are not silently promoted here.

## Product vision — CONFIRMED

Build a stable, modular and maintainable C# Conquer Online private server intended
for eventual public use. The identity is Classic 5165 gameplay and atmosphere with
5065-style Old Jump, controlled long-term progression, a valuable player economy,
active PvP/PvE/Boss/Guild content and persistent characters without routine wipes.
It is not a copied legacy server and must not depend on blind source merging.

## Client and source policy — CONFIRMED / UNDER REVIEW

Classic 5165 is the gameplay target. The client/wire version is **UNDER REVIEW**:
5165 and 5518 are candidates, and a newer client is acceptable only if verified
technically and kept behind an adapter without changing the confirmed gameplay.
No client is selected or compatibility-tested. The candidate `Protocol5165`
decoder is offline evidence tooling, not a live adapter.

The fresh modular implementation is the current working core. Final adoption of
any legacy core remains an evidence-based decision; no legacy archive is copied
wholesale. Version labels, shared packet IDs and source author claims are not
runtime proof.

## Gameplay rules — CONFIRMED

| Area | Required rule |
| --- | --- |
| Playable classes | Trojan, Warrior, Archer, Water Taoist, Fire Taoist, Ninja |
| Taoist advancement | Initial Taoist training chooses Water or Fire at level 40; it is not a seventh final class |
| Reborn count | Maximum 2 |
| First Reborn | Current Water Taoist at level 110; every other final class at level 120 |
| Second Reborn | Every class at level 130 |
| Reborn class choice | Free choice among all six final classes at every eligible Reborn, including Ninja |
| Final item cap | Plus +9 and Minus -5 (damage-reduction magnitude 0..5) |
| Potency | Display only; no damage, attack, defense, hit/avoid, PvP/PvE, skill or eligibility effect |
| VIP | None, VIP1, VIP2, VIP3; only VIP1..3 may use Auto Hunt |
| Old Jump | 5065-style behavior and appearance; exact timing/animation/collision require measured reference evidence |

The +9/-5 values are final system maxima, not a promise that they are available
from launch. Evolution-stage availability is `PROPOSED`. Do not invent a player
level cap, Reborn reset level, jump constants, drop rates or reward formulas.
Until reset behavior is separately approved, Reborn policy reports eligibility
and selected class without mutating a character. A Reborn may select Water/Fire
directly; level-40 specialization is for initial Taoist advancement.

## VIP and monetization — CONFIRMED / UNDER REVIEW

VIP is purchased with real money. It may provide Auto Hunt with tier-specific
time limits, but prices, duration, entitlement model and limits are `UNDER REVIEW`.
VIP must not grant direct PvP power. Legitimate server-authorized Auto Hunt must
not be treated as cheating, and every tier remains subject to the same security
policy as all other accounts.

## Anti-cheat policy — CONFIRMED

- The same rules apply to players, VIP accounts and staff; no privileged bypass.
- A first trusted confirmed incident creates one active warning and blocks the
  relevant gameplay actions.
- The player must disable the cheat and fully restart the client. Reconnect or
  restart does not reset the original five-minute remediation deadline.
- A fresh trusted recheck is required after restart. A clean recheck may release
  the block while retaining warning/audit history.
- A distinct second confirmed incident bans immediately without a new warning.
- A trusted confirmation that the original cheat remains at/after five minutes
  bans automatically. Missing evidence or a missed recheck is not confirmation.
- Duplicate delivery of the same incident is idempotent, not a new offense.
- Audit logs and an authorized false-positive correction/appeal mechanism are
  required. Correction must be separately audited and must not erase raw history.
- Lag, high ping, packet reordering and legitimate VIP Auto Hunt are not cheating
  evidence by themselves.

The implemented module currently decides policy from trusted evidence. Detection,
atomic persistence, action gates, scheduler, correction workflow and ban effects
are not yet implemented or live-tested.

## Economy and progression guardrails — CONFIRMED

Characters and earned progress persist; routine wipes are not a progression tool.
The economy should preserve meaningful Silver, Meteors, DragonBalls, Plus
items/stones, Gems, Tortoise Gems and event currencies through controlled sources,
trade and sinks. Reaching +9/-5 must leave goals in Guild War, PvP rank, bosses,
achievements, garments, titles and seasonal competition.

Do not add +10/+11/+12, Chi, Jiang/JiangHu or another permanent power system
without explicit approval. Catch-up must reward play without automatically granting
endgame gear. Exact rates, costs, stage dates and rewards remain `UNDER REVIEW`.

## Idea and content evidence — CONFIRMED LIMIT

The master handoff summarizes prior competitor research and says an original
134-concept Idea Atlas existed. That original document is not present in the
workspace, so no claim is made that all 134 concepts were read or verified.
Advertised competitor features are inspiration, not quality/functionality proof.

## Delivery and evidence rules — CONFIRMED

Keep source hashes and provenance, evaluate licenses before copying, and never
execute supplied unknown EXE/DLL, legacy builds, scripts or SQL. Separate
`IMPLEMENTED` from `TESTED`; Windows 11, real-client login, map entry, movement,
Old Jump and live enforcement require actual saved integration evidence.

The assistant owns coding, builds, tests and troubleshooting; the user does not
need C# knowledge. Open client/core/stage/economy decisions require options,
benefits, risks and a recommendation before final approval.
