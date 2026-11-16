# Classic Evolution — prioritized implementation backlog

Updated 2026-11-16. Priority is dependency/risk order, not a promise of dates.
`P0` blocks the first playable client; `P1` blocks a safe vertical slice; `P2/P3`
follows evidence and owner decisions.

| ID | Priority | Work item | Dependencies | Status / exit evidence |
| --- | --- | --- | --- | --- |
| A-01 | P0 | Static client inventory and source/client matrix | Drive access | TESTED static; 4267/5517/6090 integrity PASS; 5987 bounded inventory |
| A-02 | P0 | Approve client bake-off order and core policy | A-01, owner | CONFIRMED: fresh core; 5517 primary test, 5987 reserve; final client open |
| B-01 | P0 | GMTest environment descriptor, allowlist and separate resource contracts | security/config contracts | IMPLEMENTED / TESTED descriptor; provisioning/firewall/real allowlist pending |
| B-02 | P0 | Structured log/audit envelope, redaction and sinks | B-01 | PARTIAL IMPLEMENTED / TESTED typed in-memory events; durable redaction/backpressure/recovery pending |
| B-03 | P0 | Secret provider and synthetic GMTest DB/migrations | B-01 | PARTIAL IMPLEMENTED / TESTED env reference/provider; database/migrations/restore pending |
| C-01 | P0 | Bounded transport pump | — | IMPLEMENTED / TESTED |
| C-02 | P0 | Connected socket adapter and loopback lifecycle | C-01 | IMPLEMENTED / TESTED; listener/deadlines remain |
| C-03 | P0 | Auth service contracts and one-use handoff composition | handoff store | IMPLEMENTED / TESTED; persistent account/hash adapter remains |
| C-04 | P0 | Bounded listener/session supervisor, deadlines and quotas | B-01/B-02, C-02 | IMPLEMENTED / TESTED foundation; real listener, split bytes, timeout, overload, byte abuse, 32-client load, drain; packet-state/reconnect soak pending |
| C-05 | P0 | 5517 auth/game vector capture and versioned adapter fixture | A-02, isolated Windows 11 client | NEXT / BLOCKED on Windows 11 runtime capture; static research complete |
| D-01 | P0 | Persistent accounts/password hashing/lockout | B-03, C-03 | PROPOSED |
| D-02 | P0 | Character create/select and persistent handoff | C-05, D-01 | PROPOSED |
| D-03 | P0 | Map load, world entry, walk/run and authoritative correction | D-02, map evidence | PROPOSED |
| D-04 | P0 | Measured 5065-style Old Jump | D-03, reference measurement | BLOCKED on reference/client evidence |
| E-01 | P1 | Transactional character/item/inventory repositories | B-03, D-02 | PROPOSED |
| E-02 | P1 | Monster/combat/skill vertical slice | D-03, E-01 | PROPOSED |
| E-03 | P1 | Drop/trade/upgrade/Reborn transactions | E-01/E-02, config/audit | PROPOSED |
| F-01 | P1 | RBAC identity/role/grant evaluator | D-01, B-02 | IMPLEMENTED / TESTED in-memory evaluator; persistent identity/grant editing pending |
| F-02 | P1 | Versioned Game Configuration snapshots/validation/rollback | B-02/B-03, F-01 | IMPLEMENTED / TESTED in-memory integer prototype; persistence/approval/editor pending |
| F-03 | P1 | Unified admin command backend and GMTest console | F-01/F-02 | PARTIAL IMPLEMENTED / TESTED backend; console and durable idempotency/audit pending |
| F-04 | P2 | Secure Admin Panel/log viewer/editors | F-03, persistent read models, MFA | PROPOSED |
| G-01 | P2 | Event Engine lifecycle, scheduler/manual control and announcements | D/E foundation, F-03 | PROPOSED |
| G-02 | P2 | Boss contribution/reward engine | G-01, economy ledger | PROPOSED |
| G-03 | P2 | First 1v1, simple PvE, Guild and boss fixtures | G-01/G-02 | PROPOSED; reward approval needed |
| G-04 | P2 | Evolution Stage manager and progression simulation | F-02, owner stage/economy decisions | UNDER REVIEW |
| H-01 | P3 | VIP/Auto Hunt runtime and accounting | E/G, owner entitlement decision | UNDER REVIEW |
| H-02 | P3 | Validated detector adapters and sanction effects | world/combat/economy evidence, B-02 | PROPOSED; GMTest calibration first |
| H-03 | P3 | Main/public operations, website, monitoring and disaster recovery | all gates, explicit owner approval | BLOCKED by policy |

The next unfinished P0 path is C-05 plus D-01: obtain a real 5517 Windows 11
capture, build only the confirmed login/game adapter vectors, and add a synthetic
persistent GMTest account edge. No event, boss or public Main work should jump
this queue.
