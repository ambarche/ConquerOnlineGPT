# Classic Evolution — RBAC permissions

Status: requirements `CONFIRMED`; implementation `PROPOSED`. Authorization is
server-side, deny-by-default and scoped to a realm. Staff status, VIP level and a
client menu never imply permission.

## Model

- A principal receives zero or more role assignments, optionally restricted to a
  realm and expiry. Roles contain explicit permissions; custom PM roles are normal.
- Effective permission is evaluated for `(principal, permission, realm, target)`.
  Missing, expired or mismatched grants deny. Explicit emergency suspension denies
  every staff action except account recovery.
- Role/grant edits use expected-version concurrency, reason, actor, timestamp and
  immutable audit. A user cannot grant permissions they do not control.
- Owner is the head administrator role but still passes authentication, realm,
  command validation and audit. It has no gameplay/anti-cheat bypass.
- MFA is required for Owner and proposed for every staff web session; exact identity
  provider is open. Service identities cannot log in as humans.

## Initial permission catalogue — PROPOSED names

| Domain | Permissions |
| --- | --- |
| Events | `events.view`, `events.start`, `events.stop`, `events.schedule`, `events.results.view` |
| Announcements | `announcements.event`, `announcements.global`, `announcements.maintenance` |
| Monsters/world | `monsters.view`, `monsters.spawn`, `monsters.remove`, `players.teleport`, `world.reload.safe` |
| Player support | `players.inspect.basic`, `players.reports.view`, `players.mute`, `players.sessions.terminate` |
| Accounts | `accounts.view`, `accounts.lock`, `accounts.entitlements.manage` |
| Economy/config | `configuration.view`, `configuration.preview`, `configuration.stage`, `configuration.approve`, `configuration.activate`, `configuration.rollback`, `economy.configure` |
| Logs | `logs.support.view`, `logs.gameplay.view`, `logs.economy.view`, `logs.security.view`, `logs.export` |
| Security | `security.alerts.view`, `security.cases.review`, `security.corrections.apply` |
| Staff | `staff.view`, `staff.roles.manage`, `staff.grants.manage`, `staff.sessions.revoke` |
| Operations | `services.health.view`, `services.reload.safe`, `services.restart`, `backups.view`, `backups.restore.request` |

`logs.security.view`, exports, economy activation, staff management, corrections and
restore requests are sensitive; PM roles receive none unless the Owner explicitly
grants a narrow scoped permission.

## Role templates — PROPOSED

| Role | Intended scope | Default permissions |
| --- | --- | --- |
| Owner | GMTest now; Main only after approval | All registered admin permissions, still audited and invariant-bound |
| GM Event Operator | Selected realm | Event view/start/stop, event announcement, results view |
| GM Support | Selected realm | Basic player inspect, reports, teleport, mute, support logs |
| PM custom | Per-person, selected realm | No template grant; Owner selects each permission explicitly |
| Security Reviewer | Read-only selected realm | Security alerts/cases/log view; no sanction mutation |
| Config Reviewer | Selected realm | View/preview/stage; activation only by separate explicit grant |

## Required tests

Default deny, realm isolation, expiry, suspended staff, custom PM differences,
privilege-escalation rejection, stale grant version, sensitive log filtering,
command/audit correlation, Owner invariant enforcement and revoked-session behavior
must pass before any remote Admin Panel is enabled.
