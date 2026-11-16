# Classic Evolution — server audit and activity logging

Status: typed in-memory audit contracts `IMPLEMENTED / TESTED` for authentication,
admin commands, configuration activation and transport sessions. There is no
persistent central pipeline, durable integrity store or viewer yet.

## Common event envelope

Every event has event/schema version, UTC time, realm, category/name, severity,
actor/subject IDs, session and correlation/causation IDs, source service, code and
game-config versions, result/reason code and a typed redacted payload. Stable item,
character, monster, map, event and staff IDs enable indexed search. Server time is
authoritative.

Never record passwords, password hashes, handoff/session tokens, encryption keys,
connection strings, MFA material, secret headers or raw sensitive packets. IP and
personal data are minimized, access-controlled and retained only under an approved
privacy/operations policy.

## Separate categories

| Stream | Required events / important fields |
| --- | --- |
| Socket upgrades | first/second socket, item unique ID, character, source, config version, outcome |
| Drops/kills | rare/Meteor/DragonBall/socket/boss/event drop, player, monster, map/coordinates, source; ordinary kills sample/configure |
| Ground items | create/drop, owner, location, pickup actor/time, expiry/despawn/delete |
| Trade | both actors, item unique IDs, Silver, completed/cancelled, suspicious indicators |
| Shop/market | NPC/player/offline buy/sell, item/quantity/price, buyer/seller |
| Sessions/auth | login/logout/duration/reconnect/disconnect, version mismatch, invalid packet, lockout, repeated attempt; no secrets |
| Staff/RBAC | GM/PM command, permission/role change, actor, target, reason, before/after, result |
| Character/economy | create/delete, Reborn, upgrade, item/inventory/currency mutation, VIP/Auto Hunt |
| Guild/PvP/Boss/Event | membership, war result, kill/death, boss spawn/kill, event lifecycle/result/reward |
| Security | anti-cheat evidence, warning/block/ban/unban/correction, rate limit, anomaly |
| Operations | configuration, migration, exception, performance, backup/restore, service lifecycle |
| Incidents | incident ID/status, detected system, affected classes/modules, evidence links, suspected/confirmed-cause state and reproduction link |
| Test orchestration | run request/lease, trigger type, selected profiles, scenario/config version, expected/actual summary, evidence class and result |
| Guide knowledge | normalized unknown-question fingerprint, classification/review/publication status and reviewer; no unnecessary raw personal text |

Economy, sanction, staff and configuration records are audit-grade and cannot be
disabled. Verbose normal-kill/network diagnostics use sampling and bounded dynamic
levels so load cannot silently remove rare/security evidence.

## Storage and integrity

Use asynchronous bounded ingestion with explicit backpressure policy. Critical
audit mutations use a transactional outbox or equivalent durable coupling; they
must fail closed when required by the command policy. Store searchable read models
separately from append-only audit records. Restrict deletion/retention service
identities; archives are integrity-checked and restore-tested. Exact hot/archive
retention durations remain `UNDER REVIEW`.

## Viewer and alerts

The Admin Panel queries a read-only service with RBAC, realm boundary, pagination,
date/player/item/event/staff/category filters, safe export and access audit. PMs see
no sensitive stream without an explicit grant. Alerts cover authentication floods,
staff privilege changes, large currency/item creation, duplicate/replay attempts,
critical exceptions, audit ingestion failure and backup/restore failures.

Acceptance includes redaction tests, schema compatibility, ordering/idempotency,
backpressure, crash recovery, query authorization, tamper evidence, export audit,
sampling invariants, clock handling and load/retention tests.

Current admin events contain actor, realm, command, permission, correlation,
reason, outcome and UTC time; configuration events contain versions, actor,
reason and typed changes; transport events contain session/address/outcome without
packet contents; authentication events exclude passwords and hashes. Tests prove
command outcome correlation and audit-before-admin/config activation behavior.
Persistent redaction/backpressure/recovery and sensitive-view authorization remain
required before remote access or Main.

Automatic detection consumes this common envelope and links evidence; it does not
create a parallel logging store. Incident, player report, security case and test
run keep their own IDs/state machines and share correlation/causation IDs. Admin
Bug Dashboard and Test Dashboard are RBAC read models over these owners, not new
sources of truth.
