# Classic Evolution — event integrity, bug reports and suggestions

Updated 2026-11-16. Status: **CONFIRMED process direction; implementation and
reward values UNDER REVIEW**. No service, database, website/admin screen or reward
transaction described here is implemented.

## Event participant integrity — CONFIRMED current design

An event may start only when at least two distinct legitimate players satisfy all
of the following current gates:

1. they use distinct eligible accounts and active sessions;
2. they have different observed public IP addresses; and
3. server-side legitimacy/participation checks do not identify them as the same
   participant or an ineligible abuse relationship.

Different public IP addresses are required by the current design but are not proof
of different humans. VPNs/proxies can create false separation, while shared homes,
carriers and NAT can create false association. Therefore IP is one signal only;
account/session history, participation and approved relationship/collusion checks
must also apply. Exact privacy-preserving evidence, proxy handling, shared-household
policy and review thresholds remain `UNDER REVIEW`.

If the minimum legitimate participation is missing at start, the event does not
start. If it becomes invalid before settlement, the event must cancel, withhold or
route rewards to explicit admin review according to the later approved lifecycle.
It must never issue an automatic winner/reward merely because one account remains.

## Bug-report lifecycle — CONFIRMED process

```text
recorded → evidence/log correlation → verification → reproduction
         → fix/test evidence where applicable → admin review → closed
```

- Every report requires logs/evidence, verification, reproduction, testing and
  final admin review. Submission alone never validates a report.
- A reward is optional and manually approved only after a valid report is
  confirmed. No automatic reward follows submission volume or severity claims.

### Proposed bug-report controls — DESIGN ONLY

- Give each report an immutable ID, reporter/account attribution where lawful,
  timestamps, affected version/realm and links to redacted logs/evidence.
- Distinguish confirmed defect, duplicate, expected behavior, insufficient
  evidence and restricted security handling.
- Reward amount/type and duplicate/co-reporter policy remain `UNDER REVIEW`.
- Security reports need restricted access and must never publish exploit details,
  credentials, personal data or actionable abuse instructions.

## Suggestion lifecycle — CONFIRMED process

```text
recorded → triage → decision → design/implementation (if accepted)
         → test evidence → admin review → optional manual reward
```

- Every suggestion is recorded.
- A reward may be manually approved only after the suggestion is actually
  implemented and tested. Ideas, votes, acceptance or partial work alone do not
  qualify automatically.

### Proposed suggestion controls — DESIGN ONLY

- Record rejected, deferred and duplicate outcomes; acceptance is not itself a
  promise of implementation or reward.
- Reward value/type, attribution, duplicates and collaborative suggestions remain
  `UNDER REVIEW`.

## Shared control requirements — DESIGN ONLY

- deny-by-default RBAC for review and reward approval;
- attributable audit events for every status/reward change;
- idempotent reward transaction and duplicate-award prevention;
- separation between reporter/suggester, verifier/tester and final approver where
  practical;
- appeal/correction without deleting original history;
- retention, privacy and redaction rules;
- reward type must follow a separately approved play-to-win economy budget and
  may not bypass progression rules or confirmed equipment caps.

These workflows depend on persistent accounts, durable audit, admin commands and
an approved economy/reward ledger. They must not be confused with the existing
in-memory Operations foundation.

## Automatic incidents and Guide questions — separate linked workflows

Automatic Bug Detection does not replace the player bug-report lifecycle. It may
open an evidence-backed incident and a report may link to that incident; the
reporter/reward review stays here while suspected/confirmed root cause and
reproduction state stay with Incident Detection. Neither workflow automatically
rewards, fixes or edits production data.

The future AI NPC Guide keeps one approved-English FAQ and one central unknown-
question log. Unknown questions receive no generated player answer. Admin review
may classify, merge duplicates, draft and approve a versioned answer; AI assistance
cannot publish it. This is a support/content workflow and never a second bug-report
or suggestion system.

