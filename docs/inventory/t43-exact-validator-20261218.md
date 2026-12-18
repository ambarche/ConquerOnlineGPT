# T43A â€” exact-source typed inventory validator, 2026-12-18
- Source contract: Albetros primary, CP03 WorldOverlay and Combat5517-GuildMagicDef identical for equipment positions, ItemAttributeChange, InventoryWrite and ValidInventoryWrites.
- Exact validator block SHA256: 7244679F35AE54DA9A9273F0F3F7A5157F13832E8B365803CFE1BCFED3ECE8A0; MaxInventoryWrites=50 verified in primary.
- Standalone C# compile via .NET Framework csc /warnaserror+ PASS: zero errors and zero warnings.
- Typed fixture: 42/42 PASS, including duplicate UID, 40 slots, 50/51 writes, equipment attributes, nulls, owner-row mismatches and rejected-snapshot immutability.
- Static ExecuteInventoryTransaction guard audit: 12/12 PASS. Actual source method SHA256 C69BB67B64482BB9E94C7510368625DF35564B4CA6CCD887C5E78795912C28E6.
- Source shows InnoDB, Serializable, FOR UPDATE, ownership recheck, row-count/readback guards, Commit, Rollback and Indeterminate fallback. This is source evidence ONLY.
- No MySQL connection created, no active schema/data mutation, no server/launcher/client restart. Actual IDbTransaction rollback NOT TESTED.
- T43A DONE for typed pure validation; T43B pending: isolated fake IDbConnection/IDbTransaction execution and precommit rollback negative tests. Live SQL/parity remain UNVERIFIED.
- Reproduce locally: py -3.13 SourceProbe.py; csc /nologo /target:exe /warnaserror+ /r:System.Core.dll /r:System.Data.dll TypedInventoryFixture.Exact.cs; run compiled isolated fixture.
