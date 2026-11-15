# Classic Evolution — staged progression proposal

Status: **PROPOSED**, updated 2026-11-15. Nothing in this document changes the
confirmed final +9/-5 and maximum-two-Reborn rules. Stage caps, activation dates
and content bundles require owner approval before implementation.

## Proposed stage envelope

| Stage | Plus availability | Minus availability | Reborn availability | Status |
| --- | ---: | ---: | --- | --- |
| 1 — Classic Start | +5 | -1 | No Reborn | PROPOSED |
| 2 — Rebirth | +6 | -1 | First Reborn | PROPOSED |
| 3 — Mastery | +7 | -3 | First Reborn | PROPOSED |
| 4 — Evolution | +8 | -3 | Second Reborn | PROPOSED |
| 5 — Final Classic | +9 | -5 | Second Reborn | PROPOSED |

An unlock only raises the legal ceiling. It never grants equipment, Reborn or
materials. Existing characters/items remain; no routine wipe accompanies a stage.

## Proposed activation model

Use a hybrid readiness gate rather than a date alone:

1. A published minimum stage duration has elapsed.
2. Stability thresholds are met: crash/error budget, no unresolved duplication
   exploit and successful backup/restore rehearsal.
3. Economy telemetry is inside an approved band: resource creation, sinks,
   holdings concentration, market prices and upgrade completion.
4. Enough of the population—not only the top guild—has engaged with current
   progression/content.
5. The next stage's quest, boss, hunting-zone and event bundle has passed tests.
6. Operators publish the evidence and activation window before the change.

Exact thresholds and minimum durations are `UNDER REVIEW`. This model avoids both
arbitrary operator unlocks and top-guild rush control.

## Candidate content bundles

These are prioritization proposals, not approved content specifications.

| Stage | Progression purpose | Candidate quests/zones | Candidate Boss/PvE | Candidate PvP/Guild |
| --- | --- | --- | --- | --- |
| 1 | Establish classic leveling, trade and +5/-1 economy | Onboarding chains, classic hunting contracts, beginner catch-up path | Classic Mini Bosses, Blue Mouse, Meteor Tear, Sky Pass | Rookie Tournament, Class PK, 1v1 Arena, Classic Guild War |
| 2 | Introduce First Reborn and new material demand | Phoenix Ash preparation, Reborn quest chain, new hunting zone | Moon Box, Labyrinth entry, Guild Boss War | Team PK, 2v2/3v3, Elite Guild War |
| 3 | Deepen mastery without Second Reborn | Skill/mastery quests, harder contracts, garment/title tracks | Dungeon Bosses, Boss Chains, Survival Waves | Capture the Flag, King of the Hill, Intense War |
| 4 | Introduce Second Reborn and +8 ceiling | Second-Reborn progression, high-tier zones, guild PvE missions | Dis City, World Bosses, Boss Invasions, Five Seals candidate | City Wars, Guild League, Castle Siege |
| 5 | Sustain +9/-5 endgame without new permanent power | Achievement/collection/seasonal goals, cosmetic prestige | Final Dragon, puzzle/berserk bosses, Tier Finale Chronicle | Seasonal PvP, Territory Championship, equalized prestige modes |

Every stage proposal must later specify entry requirements, reward budget, abuse
controls, dependencies and rollback/migration behavior before approval.

## Time-to-progress model

No numeric drop rate or expected week count is approved. Balance work will use
three analysis cohorts—not entitlements—to expose unreasonable grind:

| Cohort | Analysis input | Purpose |
| --- | --- | --- |
| Casual | Owner-approved weekly-hour band | Ensure progress without 10-hour days |
| Regular | Owner-approved median weekly-hour band | Primary economy/progression target |
| High activity | Owner-approved upper sustainable band | Detect rush and market dominance risks |

For each upgrade step, calculate:

```text
net_materials_per_week = hunting + quests + events + trade - mandatory_sinks
expected_weeks = required_net_materials / median_net_materials_per_week
```

The simulation must include success/failure mechanics, bound/unbound materials,
market exchange, alternative content and variance—not only average drop chance.
Publish median, 25th/75th percentile and worst reasonable path for each cohort.

## Anti-rush and catch-up principles

- Stage caps are enforced server-side at every upgrade/reward/admin entry point.
- A catch-up system improves access to prior-stage materials or quests; it does
  not hand out current best-in-slot gear or bypass Reborn requirements.
- Daily/weekly systems use accumulation/rested allowances where suitable so missed
  days are not permanently lost and 10-hour daily play is not mandatory.
- First-kill and rank rewards favor prestige/cosmetics over permanent combat power.
- Guild objectives have per-account contribution and collusion/alt controls.
- No new permanent power layer is used to extend Stage 5.

## Decisions required

1. Approve or revise the five cap/Reborn rows.
2. Choose hybrid readiness gates or another activation model.
3. Choose the three weekly-hour analysis bands and desired median weeks per tier.
4. Decide whether stage activation is permanent globally or seasonally replayed
   only through separate cosmetic/ranking tracks. Recommendation: permanent global
   progression with non-power seasonal competition.
5. Approve one small content bundle per stage before implementation.
