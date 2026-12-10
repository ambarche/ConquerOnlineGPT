# Classic Evolution — approved staged progression

Updated 2026-12-10. D-111/D-112 confirm the following eight cap/Reborn rows; D-114 confirms mandatory readiness categories. These are approved design limits, not runtime activation. Exact thresholds, content bundles, rewards and implementation qualification remain open. D-002 eligibility and D-072 legal Minus sources are unchanged.

## Approved stage envelope

| Stage | Plus availability | Minus availability | Reborn availability | Status |
| --- | ---: | ---: | --- | --- |
| 1 — Classic Start | +5 | -1 | No Reborn | CONFIRMED |
| 2 — Rebirth | +6 | -1 | First Reborn | CONFIRMED |
| 3 — Mastery | +7 | -3 | First Reborn | CONFIRMED |
| 4 — Evolution | +8 | -3 | Second Reborn | CONFIRMED |
| 5 — Current Classic Cap | +9 | -5 | Second Reborn | CONFIRMED |
| 6 | +10 | -5 | Second Reborn | CONFIRMED |
| 7 | +11 | -5 | Second Reborn | CONFIRMED |
| 8 | +12 | -7 | Second Reborn | CONFIRMED |

Stage 5 ends the initial envelope; Stage 8 is the approved absolute ceiling. No third Reborn, no -2/-4/-6, no -7 hunting. Reborn availability does not remove individual eligibility requirements. No runtime cap changes or Stage activation from this approval.

D-071: Plus Stone event reward tiers may change through approved, versioned
stage-aware configuration. Initial +1 Stone is an example only. No stone
hunting drops. D-072: every Minus drop, gem or Reborn application respects
the active cap and the discrete legal levels; -3/-5 hunting is weapon-only
and -5 weapons are rarest; -7 never drops.

An unlock only raises the legal ceiling. It never grants equipment, Reborn or
materials. Existing characters/items remain; no routine wipe accompanies a stage.

## Activation governance — CONFIRMED direction

Use community progress plus published readiness evidence, not a mandatory fixed
calendar interval. A stage may unlock only after every mandatory readiness gate is satisfied and the Owner explicitly approves activation (D-083/D-114). Every activation requires a balance review and a public overview of
community and individual progress. The six mandatory readiness categories are CONFIRMED; exact thresholds, evidence format and emergency containment remain `UNDER REVIEW`.

### Mandatory readiness categories — CONFIRMED; numerical thresholds UNDER REVIEW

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

Exact thresholds, telemetry bands and publication details are `UNDER REVIEW`. Owner activation authority is CONFIRMED. An observation window may be proposed as evidence, but cannot
silently become a mandatory calendar lock. This model avoids arbitrary operator
unlocks and top-guild rush control without forcing a fixed schedule.

## Candidate content bundles

D-116 approves stage-based allocation using verified dependencies and economy modeling. These example bundles are still proposals, not approved content specifications; original content first (D-095).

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
three analysis cohorts—not entitlements or mandatory playtime—to expose unreasonable grind (D-121; adjust using real tests):

| Cohort | Analysis input | Purpose |
| --- | --- | --- |
| Casual | 5–10 hours/week (simulation input) | Ensure progress without 10-hour days |
| Regular | 10–20 hours/week (simulation input) | Primary economy/progression target |
| High activity | 20–35 hours/week (simulation input) | Detect rush and market dominance risks |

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
- D-115 confirms a catch-up system that improves access to prior-stage materials or quests; it does
  not hand out current best-in-slot gear or bypass Reborn requirements.
- Daily/weekly systems may use approved accumulation/rested allowances where appropriate, but D-124 expressly prohibits Auto Hunt wallet rollover. No mandatory 10-hour daily play.
- First-kill and rank rewards favor prestige/cosmetics over permanent combat power.
- Guild objectives have per-account contribution and collusion/alt controls.
- Stage 5 ends the initial +9/-5 envelope, not the full progression. D-070
  permits sequential later unlocks through +12/-7. Keep locked values inaccessible
  until their explicit readiness-gated activation; no all-at-once unlock.

## Remaining decisions and activation gates

- Exact measurable readiness thresholds, evidence format and rollback/containment behavior; Owner activation remains required for each Stage.
- Economy rates, median weeks per tier and approved reward/upgrade budgets after simulation. Cohort bands are approved test inputs, not final targets.
- Specific content bundles for each Stage, exact entry requirements and rewards (D-116); verify original content first.
- Catch-up limits/bonus values, composition overflow limits, and refinery stage eligibility/effects/costs.
- Permanent global progression is CONFIRMED (D-113); only seasonal rankings and competition scores reset. Never reset Characters or Items.
- Implementation must pass stage enforcement, persistence, concurrency, security, client and recovery acceptance before any activation. Existing runtime remains unchanged.

Historical note: the 2026-11-16 proposal is preserved in Git history; exact rows and association of -7 were approved by Owner checklist II on 2026-12-10.
