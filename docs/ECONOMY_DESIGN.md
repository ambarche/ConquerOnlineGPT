# Classic Evolution — economy design guardrails

Updated 2026-11-15. Guardrails marked `CONFIRMED` come from the master handoff.
Rates, prices, probabilities, rewards and time targets remain `UNDER REVIEW`.

## Confirmed objectives

- Silver, Meteors, DragonBalls, Plus items/stones, Gems, Tortoise Gems and event
  currencies remain useful and tradeable where their eventual item policy allows.
- Player trade, market and offline stalls are desired.
- Sources are controlled and paired with meaningful sinks.
- Boss rewards must not flood the economy; contribution matters, not only last hit.
- Catch-up rewards effort without automatically granting maximum equipment.
- PvP primarily rewards prestige, cosmetics, titles and bounded seasonal rewards.
- Persistent characters and no routine wipes.
- Final power cap +9/-5; no +10/+11/+12, Chi, Jiang/JiangHu or new permanent-power
  system without explicit approval.
- VIP/Auto Hunt is convenience, not direct PvP power.

## Currency and material ledger

| Resource | Candidate sources — PROPOSED | Candidate sinks — PROPOSED | Required telemetry |
| --- | --- | --- | --- |
| Silver | Monsters, quests, trade, bounded event awards | NPC services, repairs, market fees, guild services, crafting attempts | Created/destroyed, holdings distribution, price index |
| Meteors | Hunting, classic quests, contracts, boss contribution | Upgrade attempts, progression quests, controlled exchanges | Per-hour earn, sink ratio, upgrade demand |
| DragonBalls | Rare drops, long quests, boss/event milestone budget | High-tier upgrade/refinement operations, prestige services where appropriate | Source by system, concentration, weekly velocity |
| Plus items/stones | Item drops, crafting/conversion, stage content | Plus progression, failed/guaranteed paths after approval | Completion time per + level, market price, variance |
| Gems | Hunting, mining/content, bosses | Socket/gem operations and transformations | Tier/type supply and equipment attachment |
| Tortoise Gems | Rare controlled sources | Minus progression up to current stage cap | -level completion, PvP distribution, concentration |
| Event tokens | Specific participation/contribution | Event shop with bounded materials and cosmetics | Issuance per event/account, unspent balance, abuse flags |

No source or sink above is implemented or numerically approved.

## Upgrade model requirements

Before choosing rates, define each operation as data:

- allowed stage and equipment slot;
- required materials and Silver;
- success model, pity/guarantee behavior and maximum variance;
- bound/trade status of inputs and output;
- atomic transaction and idempotency key;
- audit event with pre/post item state;
- failure behavior that cannot duplicate or destroy unrelated items;
- expected time for casual/regular/high-activity cohorts.

The system must reject +/Minus values above the active stage and final cap through
one authoritative policy used by drops, NPCs, events, shops, admin tools and data
imports. A UI limit alone is insufficient.

## Drop and reward budgeting

Every content system receives a weekly resource budget rather than choosing drops
in isolation. Budget review includes expected participants, completions, alt abuse,
variance, tradeability and replacement of other activities.

Boss contribution may count validated damage, tanking, healing/support, objectives
and survival, with per-account eligibility and minimum active participation. Last
hit can award recognition but not the entire economic reward. Reward rolls must be
server-authoritative, logged and idempotent.

## Market and offline stalls

The desired market requires atomic listing/purchase/cancel, escrowed item ownership,
price/currency validation, bounded listing lifetime, audit history and recovery
after restart. Offline stall state must not keep a fake gameplay session alive.
Market taxes are a candidate Silver sink; their value is `UNDER REVIEW`.

## Catch-up without invalidating veterans

Candidate controls:

- prior-stage quest acceleration after a later stage opens;
- rested/accumulated daily allowances;
- lower-cost access to old hunting zones or starter consumables;
- account-age/gear-aware guidance rather than hidden combat multipliers;
- cosmetic/veteran recognition that does not block competitive entry forever.

Do not reduce current best equipment to an automatic login reward.

## VIP and Auto Hunt economic boundary

Auto Hunt must use the same legal drop tables, inventory limits, movement and
anti-abuse checks as manual play. Server-side entitlement/time accounting is
required. Proposed safeguards include daily/weekly time wallets, no unattended
event registration and no bypass of map, boss or PvP restrictions. Exact limits
and VIP price/duration are open decisions.

## Balance evidence before public launch

1. Deterministic economy simulation for at least the approved progression horizon.
2. Closed-test telemetry with synthetic accounts separated from production data.
3. Resource source/sink dashboard and anomaly alerts.
4. Upgrade-time percentile report for each cohort and stage.
5. Boss/event reward stress scenarios and alt/guild concentration review.
6. Backup, migration and rollback rehearsal without wipes.

## Decisions required

- Weekly-hour cohorts and expected median time per upgrade/stage.
- Bound/trade rules for each material and event reward.
- Upgrade success/pity model and Silver costs.
- Offline market currency support and fee policy.
- Boss contribution weights and reward budget.
- VIP account scope, duration and Auto Hunt time limits.
