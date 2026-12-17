# T51 — Marriage persistence atomic transaction plan (not applied)
- Existing Albetros Database.ModifyCharacter uses independent MySqlCommand UPDATE Execute, no shared transaction; T37 failure fixture reproduces half-married state.
- Existing Database.cs has IDbConnection/MySqlConnection BeginTransaction(IsolationLevel.Serializable) patterns for item/trade atomic operations; reuse that reviewed connection path.
- Planned transaction: reject invalid/self/zero IDs and mismatched sessions; lock both Characters rows ordered by UID with SELECT ... FOR UPDATE in one DB transaction; assert both currently unmarried and rows unique.
- Parameterized UPDATE both reciprocal Spouse fields with prior spouse predicate; require exactly one row changed for each; on failure rollback; commit before touching in-memory spouse and broadcasting success.
- Failure cases: injected second UPDATE, optimistic changed spouse, missing row, duplicate identity, deadlock/retry and commit indeterminate. Do not announce success until committed/readback.
- Fake transactional snapshot fixture compiled x86 and PASS 10/10 including injected failure rollback; this is a design contract, not a full production DB method.
- No real SQL, schema mutation, gameplay promotion or runtime execution. T51 plan DONE; actual staged DB implementation and integration UNVERIFIED.
