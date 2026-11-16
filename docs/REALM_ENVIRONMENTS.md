# Classic Evolution — realm environments

## Current rule — CONFIRMED

Only `GMTest` / Development may be created or used in the current phase. `Main`
is a documented future target and must not be started, exposed or populated until
the Owner explicitly approves production deployment. The strict descriptor exists,
but the current server host is offline diagnostics, so no realm is running today.

## Isolation model

| Resource | GMTest | Main (future, inactive) |
| --- | --- | --- |
| Access | Owner-approved allowlist only | Public account edge after launch approval |
| Database | Separate test database and test identities | Separate production database and least-privilege identities |
| Configuration | Test snapshots; safe reset allowed | Independently approved production snapshots |
| Secrets | Separate development secret namespace | Separate production secret namespace; never copied down |
| Logs/metrics | Separate streams labelled `gmtest` | Separate protected production streams |
| Staff grants | Explicit GMTest realm scope | No grant exists until separately approved |
| Client endpoint | Private test endpoint | No active endpoint |
| Data reset | Audited, bounded test-data reset | No routine reset/wipe |
| Backup | Test recovery rehearsal | Production retention/restore policy before launch |
| Automated test identities | Six class profiles plus explicit Reborn profiles; excluded from event legitimacy | None |
| Test execution | Scheduled/GM/incident runs through one Test Orchestrator | No destructive or automated-player runs |

No cross-realm database connection, shared write credentials, shared handoff token,
session, queue, cache namespace or mutable configuration table is allowed. Export
from GMTest to Main is a reviewed migration/config artifact, never copied player
state or a direct database promotion.

## Implemented/tested descriptor boundary

`config/realms/gmtest.json` contains only non-secret references and is accepted
only when `realmId=gmtest`, environment is `Development`, public mode is false,
an allowlist is required, resource names are GMTest-specific and the database
credential points to `env:CLASSIC_EVOLUTION_GMTEST_*`. Unknown JSON fields, a Main
realm, public mode, missing allowlist, shared/Main resource names, raw credentials
and the wrong secret namespace are rejected by automated tests.

This validates configuration intent; it does not provision a database, firewall,
allowlist, credential, log store or endpoint.

## GMTest bootstrap backlog

1. Provision synthetic database and migration identity; use no historical account
   credentials or user data.
2. Add Owner test identity through a secret/bootstrap process outside source.
3. Compose the listener on loopback/private interface behind the allowlist and
   selected protocol adapter; record access attempts.
4. Route structured logs/metrics and audit into GMTest-only durable stores.
5. Add an audited reset tool restricted to synthetic/test-owned tables.
6. Rehearse backup/restore and durable configuration rollback.

These steps are `PROPOSED`, not evidence that infrastructure is provisioned.

Future automated test characters, items, currency and transactions use synthetic
Test-owned records only. Production telemetry may create an incident/request, but
the execution lease and every destructive reproduction must resolve to the Test
realm before work begins. A realm mismatch fails closed and is audited.
