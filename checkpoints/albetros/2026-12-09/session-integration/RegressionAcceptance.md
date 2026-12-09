# Session lifecycle regression acceptance - 2026-12-09
Base: f52bf5828b23b42d096e3c914f1253734cd633e0. All cases PREPARED_NOT_RUN.
Use reviewed Game then Login candidate; no execution until exact revised gate is qualified.

| Case | Existing owner / fixture | Expected |
|---|---|---|
| G01 | SessionLifecycleFenceFixture.runner.cs + exact generic class from overlay | unpublished/foreign/aliased secondary denied; owner registers once; repeated registration returns added=false |
| G02 | same fixture | cleanup blocks registration and admission; both registries removed; finish success permits reconnect |
| G03 | same fixture | stale owner cannot clean or register against replacement; failed cleanup quarantine and capacity fail closed; existing concurrent admission has one winner |
| L01 | LoginStreamTests.extended.cs, existing stream fixture | split/coalesced/bytewise/invalid length and rejection cases retained |
| L02 | same fixture | partial frame then explicit Disconnect or CloseLoginState; pending bytes zero, buffer zero, account reset, session null; late bytes cleared without dispatch |
| L03 | same fixture | callback closes on first coalesced frame; no second dispatch; frame/chunk cleared; callback exception clears receive state |
| L04 | same fixture | new Player with new socket receives once; closed instance never reopens |
| H01 | existing HandoffPolicyFixture.cs against qualified Core | existing 15 policy assertions: expiry boundary, wrong UID/token, zero, range, missing, permission, cleared, random storage range |
| H02 | existing repository TryIssueHandoff/TryConsumeHandoff integration path, disposable DB only | issue valid token; two concurrent consumers with distinct DB sessions: exactly one succeeds, stored Hash/Timestamp zero; replay fails |
| H03 | same path | new issue after reconnect; prior token rejected; fresh token succeeds once; rollback/failure never reports success |
| I01 | existing PacketHandler admission callers and actual Game/Login integration | rejected LoginUser disconnects before GuildAttribute.Create; both branches; duplicate login does not replace owner or emit repeated notifications; graceful cleanup preserves persisted state |
| I02 | existing transport OnError/EndClient and Login receive path | EOF and socket error invoke terminal cleanup; reentrant close stops dispatch; verify non-null NativeSession released using existing native fixture where qualified |

Fixture runner uses the real generic fence extracted from the reviewed Kernel, not the historical embedded implementation; simulated registry removal is not proof of Player cleanup. Login fixture uses unconnected sockets; direct CloseLoginState is not a transport EOF test; NativeSession is not populated in these added unit cases. H02/H03/I01/I02 are acceptance specifications, not implemented executable tests; H01 is existing policy fixture, not transactional proof. No live endpoint probes, production DB writes, client launch, or changed security settings. No assertion of atomic admission before ANSWER_OK. Record exact candidate hashes, fixture hashes, exit codes and failures; do not promote historical PASS results.