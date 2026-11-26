# Classic Evolution — staged progression proposal

Updated 2026-11-16. Status: stage values and content are **PROPOSED**; community-
progress/readiness governance is a **CONFIRMED direction**. D-070 confirms the
initial envelope +9/-5 and later staged progression to +12/-7. Max two Reborn
unchanged. Exact intermediate rows, targets and content bundles require approval;
existing runtime caps have not been migrated.

## Proposed stage envelope

| Stage | Plus availability | Minus availability | Reborn availability | Status |
| --- | ---: | ---: | --- | --- |
| 1 — Classic Start | +5 | -1 | No Reborn | PROPOSED |
| 2 — Rebirth | +6 | -1 | First Reborn | PROPOSED |
| 3 — Mastery | +7 | -3 | First Reborn | PROPOSED |
| 4 — Evolution | +8 | -3 | Second Reborn | PROPOSED |
| 5 — Current Classic Cap | +9 | -5 | Second Reborn | PROPOSED |

### Later extension — CONFIRMED scope / exact rows UNDER REVIEW

After Stage 5, unlock +10, then +11, then +12 in separate readiness-gated steps.
Minus tiers are exactly -1, -3, -5 and -7 (D-072); there is no -6.
After the initial -5 envelope, only -7 is a further Minus unlock.
The exact association of -7 with a later Plus stage is not approved. Absolute future ceiling: +12/-7. No additional Reborn is implied.
The original five rows above remain the previous proposal, not an approved
numeric activation schedule.

D-071: Plus Stone event reward tiers may change through approved, versioned
stage-aware configuration. Initial +1 Stone is an example only. No stone
hunting drops. D-072: every Minus drop, gem or Reborn application respects
the active cap and the discrete legal levels; -3/-5 hunting is weapon-only
and -5 weapons are rarest; -7 never drops.

An unlock only raises the legal ceiling. It never grants equipment, Reborn or
materials. Existing characters/items remain; no routine wipe accompanies a stage.

## Activation governance — CONFIRMED direction

Use community progress plus published readiness evidence, not a mandatory fixed
calendar interval. A stage may unlock as soon as every later-approved gate is
satisfied. Every activation requires a balance review and a public overview of
community and individual progress. The exact gates and review mechanism remain
`UNDER REVIEW`.

### Proposed readiness checklist — UNDER REVIEW

1. Stability thresholds are met: crash/error budget, no unresolved duplication
   exploit and successful backup/restore rehearsal.
2. Economy telemetry is inside an approved band: resource creation, sinks,
   holdings concentration, market prices and upgrade completion.
3. Published community-progress criteria show broad readiness, not only a top
   guild rush; individual progress distribution is also visible in aggregated,
   privacy-safe form.
4. The next stage's quest, boss, hunting-zone and event bundle has passed tests.
5. The required balance review covers class, hunting, economy, event and abuse
   telemetry.
6. Operators publish the required community/individual progress overview plus
   the supporting evidence, approval and activation window before the change.

Exact thresholds, telemetry bands, publication details and review authority are
`UNDER REVIEW`. An observation window may be proposed as evidence, but cannot
silently become a mandatory calendar lock. This model avoids arbitrary operator
unlocks and top-guild rush control without forcing a fixed schedule.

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
- Stage 5 ends the initial +9/-5 envelope, not the full progression. D-070
  permits sequential later unlocks through +12/-7. Keep locked values inaccessible
  until their explicit readiness-gated activation; no all-at-once unlock.

## Decisions required

1. Approve or revise the five cap/Reborn rows.
2. Define the community, stability, balance, economy and content readiness gates,
   publication format and approval authority; no mandatory fixed interval.
3. Choose the three weekly-hour analysis bands and desired median weeks per tier.
4. Decide whether stage activation is permanent globally or seasonally replayed
   only through separate cosmetic/ranking tracks. Recommendation: permanent global
   progression with non-power seasonal competition.
5. Approve one small content bundle per stage before implementation.
6. Approve exact later-stage Minus association and activation gates for the confirmed +10/+11/+12 and -7 scope.
