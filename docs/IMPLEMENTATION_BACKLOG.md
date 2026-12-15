# REFERENCE-ONLY - superseded by docs/INTEGRATION_BACKLOG.md
Parked custom work; consult only for packages 14 or 18.

# Classic Evolution — prioritized implementation backlog

Updated 2026-11-16 after the existing-source/client reuse evaluation.
Priority is dependency/risk
order, not a promise of dates. **Every unfinished implementation item is PARKED**
during the current gameplay-design/architecture-evaluation pause. `P0` identifies a future
blocker; it does not authorize work or mean a phase has started. Design gates are
tracked in `ROADMAP.md` GD-0–GD-11.

| ID | Priority | Work item | Dependencies | Status / exit evidence |
| --- | --- | --- | --- | --- |
| A-01 | P0 | Static client inventory and source/client matrix | Drive access | TESTED static; 4267/5517/6090 integrity PASS; 5987 bounded inventory |
| A-02 | P0 | Approve client bake-off order and core policy | A-01, owner | UNDER REVIEW: Albetros 1.1 + 5517 proposed; fresh foundation preserved; 5987 reserve |
| A-03 | P0 | Albetros 1.1 + 5517 bounded reuse bake-off | A-02, rights/dependencies, safe endpoint | PARKED / BLOCKED on O-017 and physical V0–V2 evidence; no legacy merge/build authorized |
| B-01 | P0 | GMTest environment descriptor, allowlist and separate resource contracts | security/config contracts | IMPLEMENTED / TESTED descriptor; provisioning/firewall/real allowlist pending |
| B-02 | P0 | Structured log/audit envelope, redaction and sinks | B-01 | PARTIAL IMPLEMENTED / TESTED typed in-memory events; durable redaction/backpressure/recovery pending |
| B-03 | P0 | Secret provider and synthetic GMTest DB/migrations | B-01 | PARTIAL IMPLEMENTED / TESTED env reference/provider; database/migrations/restore pending |
| C-01 | P0 | Bounded transport pump | — | IMPLEMENTED / TESTED |
| C-02 | P0 | Connected socket adapter and loopback lifecycle | C-01 | IMPLEMENTED / TESTED component; listener/deadlines were subsequently delivered in C-04 |
| C-03 | P0 | Auth service contracts and one-use handoff composition | handoff store | IMPLEMENTED / TESTED; persistent account/hash adapter remains |
| C-04 | P0 | Bounded listener/session supervisor, deadlines and quotas | B-01/B-02, C-02 | IMPLEMENTED / TESTED foundation; real listener, split bytes, timeout, overload, byte abuse, 32-client load, drain; packet-state/reconnect soak pending |
| C-05 | P0 | 5517 auth/game vector capture and versioned adapter fixture | A-02, isolated Windows 11 client | PARKED / BLOCKED on safe endpoint and Windows 11 runtime capture; static research complete |
| D-01 | P0 | Persistent accounts/password hashing/lockout | B-03, C-03 | PARKED / PROPOSED |
| D-02 | P0 | Character create/select and persistent handoff | C-05, D-01, E-01 character repository | PARKED / PROPOSED |
| D-03 | P0 | Map load, world entry, walk/run and authoritative correction | D-02, map evidence | PARKED / PROPOSED |
| D-04 | P0 | Measured 5065-style Old Jump | D-03, reference measurement | PARKED / BLOCKED on reference/client evidence |
| E-01 | P1 | Transactional character/item/inventory repositories | B-03, approved schemas/rules | PARKED / PROPOSED; D-044–D-053/ITK-AC-01–19 prepare an Inventory-only Kernel v1, but code is BLOCKED on O-016; character repository must precede D-02 |
| E-02 | P1 | Monster/combat/skill vertical slice | D-03, E-01, approved GD-1/GD-2 | PARKED / PROPOSED |
| E-03 | P1 | Drop/trade/upgrade/Reborn transactions | E-01/E-02, config/audit, approved GD-3/GD-4 | PARKED / PROPOSED |
| E-04 | P1 | Quest/content engine and transactional reward boundary | D-03, E-01/E-03, approved content spec | PARKED / MISSING |
| E-05 | P1 | Team/Guild membership, roles and persistent roster snapshots | D-02/D-03, E-01 | PARKED / MISSING |
| F-01 | P1 | RBAC identity/role/grant evaluator | D-01, B-02 | IMPLEMENTED / TESTED in-memory evaluator; further work PARKED; persistent identity/grant editing pending |
| F-02 | P1 | Versioned Game Configuration snapshots/validation/rollback | B-02/B-03, F-01 | IMPLEMENTED / TESTED in-memory integer prototype; further work PARKED; persistence/approval/editor pending |
| F-03 | P1 | Unified admin command backend and GMTest console | F-01/F-02 | PARTIAL IMPLEMENTED / TESTED backend; further work PARKED; console and durable idempotency/audit pending |
| F-04 | P2 | Secure Admin Panel/log viewer/editors | F-03, persistent read models, MFA | PARKED / PROPOSED |
| G-00 | P2 | Atomic economy/reward ledger and progression telemetry | E-01/E-03, approved GD-2–GD-4 | PARKED / MISSING |
| G-01 | P2 | Event Engine lifecycle, participant legitimacy, scheduler/manual control and announcements | D/E foundation, F-03, E-05, G-00, approved GD-7/GD-8 | PARKED / PROPOSED |
| G-02 | P2 | Boss contribution/reward engine | G-01, G-00 | PARKED / PROPOSED |
| G-03 | P2 | First bounded PvP, PvE, Guild and Boss fixtures | G-01/G-02, E-04/E-05 | PARKED / PROPOSED; each fixture/reward needs approval |
| G-04 | P2 | Evolution Stage manager, readiness overview and progression simulation | F-02, G-00, approved GD-6 | PARKED / UNDER REVIEW |
| G-05 | P2 | Bug-report and suggestion workflows with manual audited rewards | F-03, G-00, durable audit, approved GD-9 | PARKED / MISSING |
| H-01 | P3 | VIP/Auto Hunt runtime, time wallet and penalty accounting | E/G-00, approved GD-5 | PARKED / UNDER REVIEW |
| H-02 | P3 | Validated detector adapters and sanction effects | world/combat/economy evidence, B-02 | PARKED / PROPOSED; GMTest calibration first |
| H-03 | P3 | Main/public operations, website, monitoring and disaster recovery | all gates, explicit owner approval | PARKED / BLOCKED by policy |
| H-04 | P2 | One isolated Test Orchestrator, six class/Reborn profiles, two daily runs and audited GM execution | B-01/B-03, F-03, runtime systems, O-018 | PARKED / DESIGN ONLY; no second gameplay engine |
| H-05 | P2 | Automatic incident detection and Admin Bug Dashboard read model | B-02, F-03, runtime telemetry, H-04 | PARKED / DESIGN ONLY; reuse one audit pipeline and link Community Workflow |
| H-06 | P3 | Approved-English-FAQ Guide NPC and central Guide Questions Log | E-04, F-03, durable audit, English content review | PARKED / DESIGN ONLY; no generated public answers |

There is no active implementation task. The first decision is O-017/A-03; if the
owner approves, only the safe endpoint plus private physical 5517 observation and
Albetros comparison starts. The Item Transaction Kernel v1 package remains intact
and still awaits separate O-016 approval. H-04–H-06 record confirmed future
requirements but do not start implementation. No gameplay, event, boss or public
Main work may jump the dependency gates.
