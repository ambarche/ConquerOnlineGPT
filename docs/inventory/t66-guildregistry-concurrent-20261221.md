# T66 GuildManager concurrent registry and safe lookup
Verified 2026-12-21, cumulative GuildManager source from ManagedLegacyIntegration-Checkpoint02, Game.rsp based on T65.
- Before: IDictionary<uint,Guild> backed by mutable Dictionary; GetGuild used ContainsKey + indexer (remove race); DestroyGuild recursively removed from a foreach enumeration; Select returned lazy enumeration over concurrently mutable Values.
- Isolated source change: ConcurrentDictionary<uint,Guild>, atomic TryGetValue, TryAdd preserving duplicate throw, TryRemove, null-safe destruction initial lookup, eager Select(...).ToArray() snapshot. Scope is process-local registry only.
- Exact source GetGuild/GetGuildByName/Select compiled with 10/10 fixture assertions PASS including missing/zero lookup, identity, name, filtered snapshot, duplicate, atomic remove and parallel read/write/add contention.
- Full cumulative x86 Albetros.Game.exe build PASS, 4 pre-existing warnings unchanged from T65. No changes to original server, SQL, live realm, native client or launcher.
- LIMITATION: ConcurrentDictionary does not make DB persistence/member transitions transactional or prevent all races across multi-step DestroyGuild. End-to-end runtime consistency is [UNVERIFIED].
- Before source SHA256: 2A90B22B340495D53B314B2CB53CBED6A229359DC3BF1B25B67A66A73388AB1F
- Patched source SHA256: FDAF72161947DDDCA7372820ACB314F04282269404126F19D2B9A7F646232382
- Isolated Game SHA256: B90FD7C8F90D9F119620E03597322A2178C077770FA0662A61AAD4A2D3A3C91F
- Next T67: GuildManager.DestroyGuild recursive side-effect sequencing and membership handling.
