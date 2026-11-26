# Classic Evolution — economy design guardrails

Updated 2026-11-16. Guardrails marked `CONFIRMED` come from direct owner decisions.
Rates, prices, probabilities, rewards and time targets remain `UNDER REVIEW`.

## Confirmed objectives

- Silver, Meteors, DragonBalls, compatible equipment used for composition, Gems,
  Tortoise Gems and event currencies remain useful and tradeable where their
  eventual item policy allows. Plus Stones are retained as composition materials (D-069).
- Player trade, market and offline stalls are desired.
- Sources are controlled and paired with meaningful sinks.
- Boss rewards must not flood the economy; contribution matters, not only last hit.
- Catch-up rewards effort without automatically granting maximum equipment.
- PvP primarily rewards prestige, cosmetics, titles and bounded seasonal rewards.
- Persistent characters and no routine wipes.
- Initial staged envelope +9/-5; future progressive unlocks to +12/-7 confirmed
  by D-070. Actual activation requires approved stage gates. Chi, Jiang/JiangHu
  and unrelated permanent-power systems remain excluded.
- Lottery (D-068) requires auditable server-authoritative odds, entry costs and
  reward settlement; no real-money-funded direct combat power. Currency, odds,
  rewards, limits and budget remain UNDER REVIEW.
- Play-to-win: real money does not buy direct combat power. VIP/Auto Hunt is
  bounded convenience, not a combat or manual-drop advantage.

## Currency and material ledger

| Resource | Candidate sources — PROPOSED | Candidate sinks — PROPOSED | Required telemetry |
| --- | --- | --- | --- |
| Silver | Monsters, quests, trade, bounded event awards | NPC services, repairs, market fees, guild services, crafting attempts | Created/destroyed, holdings distribution, price index |
| Meteors | Hunting, classic quests, contracts, boss contribution | Upgrade attempts, progression quests, controlled exchanges | Per-hour earn, sink ratio, upgrade demand |
| DragonBalls | Rare drops, long quests, boss/event milestone budget | High-tier upgrade/refinement operations, prestige services where appropriate | Source by system, concentration, weekly velocity |
| Plus Stones | Approved event rewards only; stage-configurable tier/quantity, no hunting (D-071) | Persistent composition progress | Supply by event and stage, demand, progress per tier |
| Compatible equipment inputs | Item drops and approved content | Equipment composition after compatibility/formula approval | Completion time per + level, market price, variance |
| Gems | Hunting, mining/content, bosses | Socket/gem operations and transformations | Tier/type supply and equipment attachment |
| Tortoise Gems | Rare controlled sources | Super Tortoise Gem application to legal Minus tiers under active cap | Minus completion, PvP distribution, concentration |
| Minus equipment drops | -1 very rare applicable equipment; -3/-5 weapons only; -5 weapons rarest; no -7 drops (D-072) | Equipment progression and trade | Drops by type, Minus tier, stage and source |
| Event tokens | Specific participation/contribution | Event shop with bounded materials and cosmetics | Issuance per event/account, unspent balance, abuse flags |

No source or sink above is implemented or numerically approved.

## Upgrade model requirements

Before choosing rates, define each operation as data:

- allowed stage and equipment slot;
- required materials and Silver;
- persistent per-item progress, approved point contribution per stone/donor, required points per Plus tier, and overflow handling;
- bound/trade status of inputs and output;
- atomic transaction and idempotency key;
- audit event with pre/post item state;
- failure behavior that cannot duplicate or destroy unrelated items;
- expected time for casual/regular/high-activity cohorts.

The system must reject +/Minus values above the active stage and final cap through
one authoritative policy used by drops, NPCs, events, shops, admin tools and data
imports. A UI limit alone is insufficient. Legal reduction magnitudes are
0/1/3/5/7 only. Plus Stone source is approved event rewards only. Minus -1
may also come from eligible Reborn or Super Tortoise Gem; -3/-5 gem or rare
weapon-only hunting; -7 gem-only. No exact drop probabilities, gem quantities,
stone rewards or stage timing are approved by these restrictions.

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

Manual hunting uses the normal drop chance for every player, whether the account
has no VIP or VIP1–3. VIP must not increase manual drop eligibility or rate.

Auto Hunt must use the same legal item tables, inventory limits, movement and
anti-abuse checks as manual play, but active Auto Hunt has a small output penalty.
`90%` of the standard drop rate is a **PROPOSED initial simulation value**, not a
final balance setting and not an implemented value. Server-side entitlement/time
accounting is required. Proposed safeguards include daily/weekly time wallets, no
unattended event registration and no bypass of map, boss or PvP restrictions.
Exact penalty, limits and VIP price/duration are open decisions.

Balance compares total farming output rather than one percentage. Each scenario
must include kills/minute, damage, effective uptime, travel/inventory downtime,
death/consumable costs, time-wallet availability, drops, Silver and market value.
A lower per-drop multiplier can still overproduce if unattended uptime is much
higher, so the multiplier cannot be approved in isolation.

## Class hunting and leveling evidence

Every class must have viable EXP and farming routes. For each approved map,
monster, gear and progression band, measure EXP/hour, monsters/minute, damage,
drops, Silver and Reborn progress, including downtime and costs. Compare
distributions for all six classes and manual/Auto Hunt scenarios; exact target
bands, EXP rates and drop rates remain `UNDER REVIEW`. See
`GAMEPLAY_BALANCE.md`.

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
- VIP account scope, duration, Auto Hunt time limits and final drop penalty after
  total-yield simulation (`90%` is only a proposed test input).
- EXP/drop rates and per-class farming/leveling target bands.
- Exact later-stage cap rows and readiness gates; D-070 approves future scope up to +12/-7.
