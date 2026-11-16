# Classic Evolution — admin control system

Status: command/RBAC/audit foundation `IMPLEMENTED / TESTED`; Admin Panel and
live command endpoints `PROPOSED`. Only private GMTest may host early adapters.

## One command backend

Web UI, a restricted server console and optional in-game staff commands are only
adapters. They submit the same immutable `AdminCommandEnvelope` to one application
service containing: command type/version, actor ID, authenticated session, target
realm, permission, reason/ticket, correlation and idempotency IDs, requested time,
expected configuration version and typed payload.

Processing is always: authenticate → realm/access gate → RBAC → validate payload
and current state → preview/approval policy → execute atomically → append audit →
return a redacted result. No interface may mutate a database or game object
directly. Default is deny; a hidden menu or GM character flag grants nothing.

The current in-memory executor implements the shared deny-by-default boundary for
a bounded command name/permission/realm/correlation/reason envelope. It audits
denied, duplicate, accepted, succeeded and failed outcomes, rejects unknown
permissions and fails before mutation if its initial audit cannot be written.
There is no console/web/in-game adapter, authentication session, command payload
catalogue, persistent idempotency store or durable audit sink yet.

## Command groups

| Group | Candidate commands | Required controls |
| --- | --- | --- |
| Events | start, stop, schedule, registration close, result inspect | Event lifecycle state, duplicate protection, reward budget, announcements |
| World/monsters | spawn/remove, inspect spawn set, safe reload | Map bounds, count caps, template version, GMTest-first preview |
| Players/support | inspect, teleport, mute, session terminate | reason, target snapshot, realm scope, privacy filtering |
| Balance/config | preview, validate, stage, approve, activate, rollback | typed schema, hard gameplay guardrails, version compare, audit |
| Announcements | event/boss/Guild War/maintenance/news | templates, permission, cooldown, rate limit, start/registration/location fields |
| Operations | health, safe reload, selected-service restart request | service allowlist, maintenance gate, no arbitrary shell command |
| Security/staff | view alerts, manage roles/grants, suspend staff session | stronger authentication, immutable audit, least privilege |
| Test orchestration | run all six classes, run one class, replay incident, view active/last runs | Test realm only, shared Test Orchestrator, deduplication, expected/evidence plan, full trigger audit |
| Guide knowledge | review unknown questions, classify, approve/retire English FAQ answer | no free-form public generation, content version, reviewer identity and publication audit |

Arbitrary SQL, filesystem paths, process execution, code upload and secret display
are explicitly outside the command model.

## Event control and announcements

Manual activation calls the same Event Engine lifecycle as scheduled activation.
The command cannot skip registration, eligibility, settlement or abuse checks.
Announcements are structured templates for event name, registration period,
location/NPC, countdown, result and maintenance. Per-template and per-actor rate
limits prevent spam; every delivery campaign has a correlation ID and audit event.

Scheduled and GM-triggered tests follow the same rule: both submit one typed run
request to the Test Orchestrator. The admin adapter cannot execute a test directly,
select Main, mutate a result or mark a non-reproduced incident fixed.

## Safety and approval

- GMTest is the only active target until the owner authorizes Main.
- Preview is mandatory for balance/economy and bulk commands.
- Activation uses optimistic version checks; stale approvals fail.
- High-impact grants, economy creation, ban correction, production activation and
  destructive maintenance require an owner policy and may later require two-person
  approval. Exact approval thresholds are `UNDER REVIEW`.
- Commands are idempotent and transactionally couple state mutation to an outbox/
  audit record where loss would be security- or economy-relevant.
- Break-glass access is time-limited, separately authenticated and heavily audited;
  it never disables anti-cheat or gameplay invariants.

## Delivery increments

1. `COMPLETED`: command/RBAC/audit contracts and in-memory tests.
2. GMTest console adapter with read-only health and configuration preview.
3. Event and announcement commands against synthetic Event Engine fixtures.
4. Secure web panel after persistent identity, MFA/session policy and log read
   models exist. In-game commands remain optional and least privileged.
