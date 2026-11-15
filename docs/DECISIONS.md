# Classic Evolution — decision register

Updated 2026-11-15. This register prevents a proposal, implementation detail or
legacy-source claim from becoming a gameplay decision by accident.

Status meanings:

- `CONFIRMED`: directly approved requirement or project constraint.
- `PROPOSED`: designed option awaiting approval.
- `UNDER REVIEW`: evidence/options exist, final choice not made.
- `IMPLEMENTED`: code exists; this does not imply it was executed.
- `TESTED`: stated automated/integration evidence passed.
- `BLOCKED`: cannot proceed without missing evidence, access or decision.

## Register

| ID | Decision | Status | Evidence / consequence |
| --- | --- | --- | --- |
| D-001 | Classic 5165 gameplay and atmosphere; 5065-style Old Jump | CONFIRMED | Client/wire remains independent; Old Jump constants still need measurement |
| D-002 | Six classes, Taoist level 40 branch, max 2 Reborn, free Reborn class choice, +9/-5, display-only potency | CONFIRMED / IMPLEMENTED / TESTED | Pure domain rules covered in the 48 Gameplay tests |
| D-003 | Fresh modular implementation is the current working core | IMPLEMENTED / TESTED; final core adoption UNDER REVIEW | 13-project .NET 10 solution, 152 tests; not yet playable |
| D-004 | No wholesale legacy merge | CONFIRMED | Copy only narrowly reviewed/licensed behavior after adaptation |
| D-005 | Client/wire version | UNDER REVIEW | 5165 and 5518 candidates; no real-client login for either |
| D-006 | Evolution Stage 1–5 table | PROPOSED | Caps and Reborn gates need owner approval and economy simulation |
| D-007 | Persistent characters; no routine wipes | CONFIRMED | Migrations/rollback/backup must replace wipe-based operations |
| D-008 | VIP1–3, real-money purchase, Auto Hunt only, no direct PvP power | CONFIRMED | Price, duration, account scope and time limits UNDER REVIEW |
| D-009 | Anti-cheat warning/block/restart/recheck/5-minute/repeat-ban policy | CONFIRMED; policy IMPLEMENTED / TESTED | Detector, audit repository, correction workflow and live effects remain planned |
| D-010 | Central Event Engine before broad event content | PROPOSED | Scheduler, registration, instances, scoring, rewards, logs and abuse gates form P0 engine |
| D-011 | Economy sources, sinks and target pace | UNDER REVIEW | Currencies/guardrails confirmed; numeric rates and upgrade time targets open |
| D-012 | +10/+11/+12, Chi, Jiang/JiangHu and new permanent-power systems | CONFIRMED EXCLUSION | Require a new explicit approval before design or implementation |
| D-013 | Original 134-concept Idea Atlas availability | BLOCKED | Only the master-handoff summary exists; do not claim the full atlas was read |
| D-014 | Unknown legacy executables/libraries/builds are never run | CONFIRMED | Static inspection only; fresh reviewed code is the only code built/tested |

## Open decisions requiring owner approval

### O-001 — final main-core policy

| Option | Benefit | Main risk |
| --- | --- | --- |
| A. Continue the fresh modular core | Enforces confirmed rules cleanly; current code is controlled and tested; lowest legacy/license coupling | More systems must be implemented deliberately before playability |
| B. Port onto Korolos/Impulse | Closer static evidence to the candidate 5165 family and broad existing features | Unsafe transport/global state, native dependencies, unclear reuse grants and unknown runtime correctness |
| C. Port onto Albetros 1.1/5518 | Broader systems and clearer Login/Game/Encryption separation | Wire version uncertain, newer unwanted systems, native/x86 coupling and unclear overall reuse rights |
| D. Port onto Redux | Strongest organized legacy world/repository/task reference | No Ninja class model, older packet family, missing map dependency and concrete defects |

**Recommendation:** A. Continue the fresh core and adapt verified behavior, not
legacy files. This is already the working engineering direction, but the owner may
explicitly confirm it as the final core policy.

### O-002 — client evaluation order

| Option | Benefit | Main risk |
| --- | --- | --- |
| 5165 first | Closest identity/atmosphere and strongest Korolos/Impulse comparison | Exact clean client and full login vectors remain unverified; older asset/UI limits |
| 5518 first | Broader Albetros-era systems/assets may ease cosmetics/content | More packet/layout drift and higher risk of importing nonclassic behavior |
| Parallel bake-off | Evidence-based comparison before commitment | More adapter/test work and slower first real-client milestone |

**Recommendation:** bounded parallel evidence collection, but attempt a verified
5165 login path first. Do not select either until validation gates V0–V6 pass.

### O-003 — Evolution activation model

| Option | Benefit | Main risk |
| --- | --- | --- |
| Calendar | Predictable seasons and marketing | Can unlock while population/economy is unready |
| Server achievements | Community controls progression | Top guilds can rush/control unlocks |
| Operator decision | Flexible | Opaque and hard to audit |
| Hybrid readiness gate | Uses time floor plus economy/content/participation evidence | More telemetry and governance work |

**Recommendation:** hybrid readiness gates with published criteria and no progress
reset. Exact stage caps remain `PROPOSED` until approved.

### O-004 — economy pace profile

Choose target weekly play bands and expected median time for each upgrade tier.
The recommended process is telemetry simulation plus closed-test adjustment, not
copying competitor rates. No numeric drop/upgrade targets are approved yet.

### O-005 — VIP entitlement

Decide account-vs-character scope, subscription duration, tier price and daily/
weekly Auto Hunt allowance. Recommendation: account-scoped convenience with hard
server-side time accounting, no combat multiplier and no tradable entitlement.

## Change rule

Every final decision records date, approver, affected documents, migration impact
and whether code/tests must change. Superseded decisions remain visible instead
of being silently deleted.
