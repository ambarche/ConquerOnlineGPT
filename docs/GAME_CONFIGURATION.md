# Classic Evolution — game configuration architecture

Status: in-memory foundation `IMPLEMENTED / TESTED`; durable balancing system and
editor `PROPOSED`. Existing `config/server.json` only validates the project
profile. The new generic integer-setting manager is not an approved economy table.

## Configuration model

Each setting has a stable key, typed value, schema version, unit, allowed scope
(global/realm/map/monster/item/event), safe min/max, hard invariant, reload class,
owner team and description. Values form immutable configuration snapshots rather
than mutable global variables.

Lifecycle: `Draft → Validated → Previewed → Approved → Scheduled/Activated →
Superseded`, with `Rejected` and `RolledBack` records retained. Activation writes
one version ID used by gameplay decisions and logs. Rollback creates a new version;
history is never erased.

| Reload class | Examples | Activation rule |
| --- | --- | --- |
| Safe live | announcement cooldown, non-economic UI text | Atomic snapshot swap after validation |
| Boundary live | future spawn/loot table version, event schedule | New encounters/transactions only; existing work retains prior version |
| Restart required | listener ports, crypto adapter, database provider | Staged in GMTest; explicit controlled restart |
| Never configurable beyond invariant | six-class set, Reborn max 2, absolute future +12/-7 (existing runtime +9/-5 until migrated), active stage limits, discrete Minus 0/1/3/5/7, potency no-combat; Plus Stones event-reward-only, Minus hunting source restrictions D-072 | Code/domain guard rejects invalid snapshots |

## Planned setting families

- Drops: global/map/monster/item multipliers, Meteor/DragonBall/compatible-equipment/gem/socket,
  boss/event/special tables, quantity, cooldown and source limits.
- Monsters: templates, spawns/count/respawn, HP/attack/defense, movement/attack
  speed, EXP, loot table, aggro and bounded AI parameters.
- Equipment: versioned catalogue/compatibility for equipment-input composition,
  later-approved chances/costs/requirements, sockets, gems, restrictions and
  Evolution Stage cap. No formula/cost is approved by this list.
- Characters: EXP/hunting/skill rates, progression and promotion/Reborn gates.
- Economy: NPC/market prices, rewards, fees, restrictions and sinks.

Names do not authorize unconstrained multipliers. Exact schemas/ranges/rates remain
`UNDER REVIEW` and must be simulated before approval.

## Storage and activation

Recommended design: relational metadata/version history and an append-only audit,
plus a deterministic exported JSON snapshot for review/deployment. Secrets never
belong in game configuration. GMTest and Main have independent stores and approval
chains; promotion copies a reviewed version through an explicit diff, never by
sharing a live table.

The runtime consumes a read-only `GameConfigurationSnapshot`. A validator combines
schema bounds, referential checks, economy budgets and compiled confirmed rules.
Preview reports affected maps/items/monsters/events, resource deltas, reload class
and warnings. Activation publishes a signed/versioned notification; consumers
either swap atomically or reject and keep the old version.

## Audit requirements

Every change records realm, actor, permission, reason, old/new typed values,
snapshot IDs, validation result, approval actors, effective time, rollback link,
code/schema version and correlation ID. Gameplay logs record the configuration
version relevant to rare drops, sockets, upgrades, rewards and event settlement.

## Acceptance gates

Schema/invariant property tests, stale-version conflict, invalid reference, preview
diff, atomic activation, consumer failure, restart-required rejection, rollback,
realm isolation, audit completeness and crash/restart recovery must pass before an
editor is enabled.

Current automated evidence covers complete registered values, numeric bounds,
unknown keys, immutable snapshots, preview, optimistic stale-version rejection,
safe activation, explicit restart-required activation, audit-before-publish,
audit failure rollback and rollback-as-a-new-version. Typed non-integer schemas,
referential/economy validation, approval chains, persistence, crash recovery,
realm-specific stores and an editor remain pending.
