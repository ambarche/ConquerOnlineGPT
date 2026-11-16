# Classic Evolution — realm environments

## Current rule — CONFIRMED

Only `GMTest` / Development may be created or used in the current phase. `Main`
is a documented future target and must not be started, exposed or populated until
the Owner explicitly approves production deployment. The current server host is
offline diagnostics, so no realm is running today.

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

No cross-realm database connection, shared write credentials, shared handoff token,
session, queue, cache namespace or mutable configuration table is allowed. Export
from GMTest to Main is a reviewed migration/config artifact, never copied player
state or a direct database promotion.

## GMTest bootstrap backlog

1. Define environment descriptor and validate `realmId=gmtest`, non-public mode,
   allowlist requirement and distinct resource references.
2. Provision synthetic database and migration identity; use no historical account
   credentials or user data.
3. Add Owner test identity through a secret/bootstrap process outside source.
4. Bind listener to a private interface/firewall policy; record access attempts.
5. Route structured logs/metrics and audit into GMTest-only stores.
6. Add an audited reset tool restricted to synthetic/test-owned tables.
7. Rehearse backup/restore and configuration rollback.

These steps are `PROPOSED`, not evidence that infrastructure is provisioned.
