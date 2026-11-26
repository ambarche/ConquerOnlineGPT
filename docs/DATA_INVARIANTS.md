# Classic Evolution — authoritative data invariants

Updated 2026-11-16. These invariants define state that every adapter, NPC, admin
command, background worker and recovery path must preserve. They do not claim the
state or persistence layer is implemented.

## Identity and ownership

| ID | Invariant | Enforced by / failure behavior |
| --- | --- | --- |
| ID-01 | Account, Character, Item, Realm, TransportSession, GameSession, BankLease, Operation, Correlation and Grant IDs are typed and not interchangeable | Owner-contract validation; reject malformed/mixed identity before mutation |
| ID-02 | Server/persistence issues stable identifiers; a client-supplied ID never proves ownership | Adapter treats IDs as untrusted locators; owner re-resolves authorization |
| ID-03 | Server trusted time drives expiry, cooldown, sanctions, leases and audit order | Injected trusted clock; client time is presentation/evidence only |
| ID-04 | Each mutable aggregate has a persisted revision/fence used for optimistic or serialized concurrency | Stale expected revision fails with no mutation |
| ID-05 | Each operation ID binds to one canonical payload/result | Same key+payload returns original result; key+different payload is rejected |

## Accounts, characters and sessions

| ID | Invariant | Enforced by / failure behavior |
| --- | --- | --- |
| AC-01 | Accounts is the only writer of account identity, credentials, enabled/locked state and durable sanction projection | Authentication/VIP/Security use typed ports, never account SQL; VIP benefit policy is separate |
| AC-02 | Authentication failure does not disclose which credential check failed and never logs password/hash | Uniform external result and redacted typed audit |
| AC-03 | A handoff is opaque, bounded, audience/realm-bound in the durable design, expires and is consumed at most once | Handoff owner; invalid/expired/replayed grant denies entry |
| AC-04 | Only the active fenced game session may issue mutations for its character | World/Session validates fence on every command; stale session fails |
| AC-05 | Transport disconnect is not an implicit character save, rollback or state mutation | Already committed work remains; uncommitted unit-of-work rolls back |
| AC-06 | Character save is complete before/after state, never field-by-field partial state | One transaction/version update with restart recovery test |

## World, movement and combat

| ID | Invariant | Enforced by / failure behavior |
| --- | --- | --- |
| WM-01 | World owns authoritative map, position, visibility and movement result | Client intent is validated; invalid movement is rejected/corrected |
| WM-02 | Combat owns targeting, skill, damage, healing, status and cooldown decisions | Client never supplies final damage/state; adapter only maps intent |
| WM-03 | Display Potency has no path into combat or eligibility | Compiled domain type boundary and regression tests |
| WM-04 | One encounter/transaction uses one pinned configuration/Stage version | Mixed-version operation fails or completes under the captured version |
| WM-05 | Old Jump constants/visual behavior remain unselected until measured reference and two-client evidence | No configuration flag may claim validation |

## Item identity, location and conservation

| ID | Invariant | Enforced by / failure behavior |
| --- | --- | --- |
| IT-01 | Every live item instance has one globally unique server-issued `ItemId` | DB unique constraint plus creation/grant idempotency |
| IT-02 | Every live item has exactly one owner and one registered location | Central Items transaction plus DB constraints; no duplicate container copy |
| IT-03 | One exclusive slot/location cannot hold conflicting live items | Container/slot uniqueness constraint |
| IT-04 | Only `Items & Transactions` creates, moves, reserves, releases, consumes or transforms live items | All feature modules submit intent; direct item-row writes are forbidden |
| IT-05 | A consumed item is not live again; immutable lineage/tombstone preserves cause | Duplicate/replay cannot resurrect a donor, scroll or reward input |
| IT-06 | Item and container versions are rechecked inside the transaction after locking/CAS | Stale owner/location/capacity fails without effects |
| IT-07 | Item-owner and, where applicable, Currency-owner mutations, idempotent result and required outbox/audit fact commit atomically in one coordinated unit-of-work | Neither owner writes the other's records; dependency/audit failure rolls back |
| IT-08 | Crash before commit exposes no result; crash after commit/before reply is safe to retry | Durable operation result; same key returns committed outcome |
| IT-09 | Permissions, ownership, security gate and destination capacity are server-validated for every move | A packet/NPC/UI check alone never passes the invariant |
| IT-10 | Initial staged envelope +9/-5, future absolute maximum +12/-7 and active Stage capability are enforced on every gameplay/admin/import path (existing hard guards until migrated) | Central policy plus compiled hard maximum |

## Banking

| ID | Invariant | Enforced by / failure behavior |
| --- | --- | --- |
| BK-01 | Each `CityBankId` identifies a separate bank container; VIP and the local Banker NPC see the same selected container/version | One Banking read/write contract, no VIP shadow/global store |
| BK-02 | A game session has at most one active bank-access lease | Opening another bank atomically fences/closes the previous lease |
| BK-03 | Deposit and withdrawal are explicit manual commands through the central item transaction | No passive/automatic move or alternate NPC write path |
| BK-04 | Auto Hunt cannot open a bank or deposit/withdraw | Principal/action policy denies before transaction |
| BK-05 | VIP remote access bypasses locality only; it does not bypass entitlement, session, ownership, capacity or audit | Revalidate every command; expiry/revocation closes or denies lease |
| BK-06 | Disconnect closes access lease but cannot undo a committed deposit/withdrawal | Stale lease fails; transaction result remains durable |

## Composition and Scroll conversion

| ID | Invariant | Enforced by / failure behavior |
| --- | --- | --- |
| IT-11 | Minus magnitude is one of 0, 1, 3, 5, 7; every grant and mutation obeys active stage | Reject invalid levels, including 2/4/6; no silent clamp |
| IT-12 | Plus Stone issuance is approved event rewards only, with versioned stage-aware reward definitions | Reject manual/Auto Hunt and all unapproved grant sources |
| IT-13 | Hunting Minus -1 allowed for applicable equipment; -3/-5 weapons only; -7 never | Server catalogue category and active stage gate; -5 weapons rarest, probabilities pending |
| IT-14 | Minus gem application uses Super Tortoise Gem; eligible Reborn may apply -1 only under D-072 | Validate source, eligibility, legal tier and active stage; atomic item transaction |
| CP-01 | Plus Stones are valid approved composition materials; only known catalogue templates and same-type compatible equipment accepted | Server-side catalogue/command validation |
| CP-02 | Composition uses compatible equipment under one versioned catalogue classifier | Unknown or incompatible category fails closed |
| CP-03 | Class-specific gear requires same class restriction and same equipment type | Equipment/Composition policy, shared by every entry point |
| CP-04 | One-handed and two-handed families never cross; exact compatibility group is also required | Handedness + approved compatibility-group validation |
| CP-05 | Successful composition preserves target `ItemId`, persists progress, consumes each donor or stone once and commits target/lineage/audit atomically | Any failure consumes nothing; duplicate returns original result |
| SC-01 | Meteor conversion is exactly `10 Meteors ↔ 1 Meteor Scroll` | Quantity/lineage conservation inside one transaction |
| SC-02 | DragonBall conversion is exactly `10 DragonBalls ↔ 1 DragonBall Scroll` | Quantity/lineage conservation inside one transaction |
| SC-03 | VIP right-click and Market NPC are access adapters to the same conversion command | No adapter/NPC-specific conversion logic |
| SC-04 | The approved conversion routes are manual VIP right-click and Market NPC; every unapproved automatic/Auto-Hunt/bank-fallback route fails closed | No inferred route may consume inputs; insufficient quantity/capacity fails unchanged |

## Trade, Market, Loot and rewards

| ID | Invariant | Enforced by / failure behavior |
| --- | --- | --- |
| EC-01 | Item and currency legs of Trade/Market settlement are one unit-of-work | Partial settlement is impossible; buy/cancel and accept/cancel serialize |
| EC-02 | Escrow is a typed registered location and prevents other use | Reservation/version checks on every item command |
| EC-03 | Every loot/reward/admin grant has a unique cause/grant ID and materializes at most once | Duplicate settlement returns the prior result |
| EC-04 | Event/Boss/Quest/Loot chooses eligibility; central Items/Economy owns settlement | Source module never inserts items/currency directly |
| EC-05 | Full destination capacity never silently deletes a reward | Reject or approved claim path; exact fallback remains open |

## Progression, VIP and Evolution

| ID | Invariant | Enforced by / failure behavior |
| --- | --- | --- |
| PR-01 | Maximum two Reborn, approved thresholds and free choice among six classes remain compiled guards | Every NPC/protocol/admin path calls the same policy |
| PR-02 | Reborn character mutation and approved side effects commit once or not at all | Duplicate/concurrent request cannot apply twice |
| PR-03 | VIP/AutoHunt owns entitlement for a typed `EntitlementPrincipal`; whether it identifies an account or character remains open | Protocol/NPC/Authentication cannot create benefits or silently choose the scope |
| PR-04 | Manual hunting uses normal drops; active Auto Hunt penalty/time rules use one config version | Loot/Economy applies the same authorized context; no anti-cheat bypass |
| EV-01 | Evolution activates from approved community progress and balance readiness, never fixed elapsed time alone | Audited Stage-transition contract |
| EV-02 | Exactly one active ordered Stage state exists per realm and is identified by a version | Concurrent/duplicate activation produces one result |
| EV-03 | Stage 5 is not encoded as a permanent terminal enum; later stages still require explicit approval | Stable ordered IDs and unknown-stage fail-closed behavior |
| EV-04 | No routine wipe accompanies Stage activation | Migration/rollback policy preserves committed characters/items |
| EV-05 | Every Stage activation references a balance review plus versioned community and individual progress overviews | Missing/stale overview evidence rejects activation |

## Configuration, audit and recovery

| ID | Invariant | Enforced by / failure behavior |
| --- | --- | --- |
| CF-01 | One active immutable gameplay configuration bundle exists per realm and is identified by a version | Operations activation and consumer acknowledgement |
| CF-02 | Each setting has one owner/schema/key; no fallback value in packet, NPC, event or admin code | Duplicate-key/static scan and domain validator tests |
| CF-03 | Rollback creates a new version and does not rewrite history or reverse completed transactions | Append-only config/audit history |
| AU-01 | Typed producer facts converge into one durable redacted audit pipeline | No independent module audit stores; critical outbox coupling |
| AU-02 | Passwords, password hashes, tokens, keys, connection strings and secret material never enter logs or audit records | Redaction and secret-scanning gates |
| AU-03 | Backups exclude plaintext credentials, live tokens, connection strings and encryption keys; password hashes remain only inside encrypted, access-controlled database backups | Backup-set policy, encryption and restore access controls |
| RC-01 | An accepted backup is consistent, encrypted/checksummed and restorable into an isolated environment | Restore drill, not backup-file existence, passes the gate |
| RC-02 | Recovery preserves account/character/item/config/audit invariants and invalidates ephemeral sessions/tickets | Reconciliation plus sample load before promotion |
| RC-03 | GMTest and Main data, credentials, backup sets and restore targets remain isolated | Realm/provider policy and least-privilege identities |

## Open model decisions

These are not silently resolved by the invariants:

- account-versus-character city-bank ownership and capacities;
- stack/unit representation and ground/reward ownership semantics;
- exact equipment/weapon compatibility groups, bind behavior and eligible slots;
- Market/Trade currency, expiry, cancellation and partial-fill behavior;
- reward-full-inventory handling;
- Reborn reset/inheritance details and all composition formulas/costs;
- account-versus-character `EntitlementPrincipal` scope for VIP;
- final database/provider, isolation level, RPO/RTO, retention and restore cadence;
- Browser transport/auth/session policy and feature parity.
