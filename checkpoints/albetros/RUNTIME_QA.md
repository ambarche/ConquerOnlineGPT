# Classic Evolution / Albetros Native5987 — cumulative runtime QA register

Owner direction (2026-12-04): prioritize implementation; accumulate runtime tests for each new functional change; defer routine manual QA until the integrated build is ready for final acceptance. Preserve evidence, not just totals. This register does not change any authorization, trust, containment, protocol or deployment gate.

## Delivery rules

- Read current local governance and this register on resume. Use stable test IDs; append new tests to this same register in each functional checkpoint, not a new disconnected checklist.
- Record implementation state independently: PLANNED, CANDIDATE, INTEGRATED, BUILD_VERIFIED, DEPLOYED. Record manual runtime result independently: NOT_READY, UNVERIFIED, PASS, FAIL, or RETEST_REQUIRED. Only a deployed authorized build can be runtime-tested. A candidate or synthetic fixture is not runtime evidence.
- Each implementation records source checkpoint, affected subsystem, build/hash (when available), prerequisites, expected outcome, automatic tests actually run and manual test IDs. Save in GitHub and update local STATUS.md when accessible.
- Present an interactive cumulative QA view after each functional implementation. Include all outstanding tests, numbered stable IDs, PASS/FAIL/UNVERIFIED selection and an individual note field for each ready test, plus general notes and a submit button. Mark non-deployed tests NOT_READY (not selectable for PASS/FAIL); keep previously accepted tests in history, not the routine interactive list. Do not reset recorded results when new tests are appended.
- The chat controls alone are not durable storage: submission sends a report; the next turn must merge submitted results and notes by stable ID into this register, record tested build/evidence and commit to GitHub. Preserve unknown build identity as UNVERIFIED. Preserve previous attempts/history when a result changes. Do not mark a result PASS based on an unrun test.
- Continue implementation without requiring manual QA at each checkpoint. Run targeted automated tests and relevant regression checks on each changed subsystem; do not rerun unrelated manual tests. A necessary new runtime probe for an unknown contract or a serious regression may be isolated and recorded, not used to waive gates.
- Invalidate only affected tests when code, protocol, configuration or dependencies change; retain previous evidence and record reason. Do not treat an earlier build's PASS as proof of the final build.
- Final acceptance: after all required features are implemented, integrated and build-verified, and a permitted deployment is ready, generate one full interactive end-to-end suite for the exact final build. Include all historical PASS tests, outstanding cases, cross-feature and security/persistence cases. Fix failures incrementally; retest impacted cases and run final regression before release. Full integration progress is not inferred from QA pass percentage.

## Accepted historical manual evidence (no routine repeat)

Owner report and prior checkpoint records; exact current host state not independently verified in this update.

| Stable ID | Test | Runtime status | Evidence |
|---|---|---|---|
| STOP-01 | LocalStop deployment | PASS | Owner LocalStop 5/5 report |
| STOP-02 | Stop in separate console | PASS | Same report |
| STOP-03 | Online client disconnected | PASS | Same report |
| STOP-04 | Graceful shutdown confirmation | PASS | Same report |
| STOP-05 | Last position saved across restart | PASS | Same report |
| BASE-01 | Single-client login/world entry | PASS | Owner GracefulStop report |
| BASE-02 | Walking, running, jumping | PASS | Same report |
| BASE-03 | Collision and ordinary position persistence | PASS | Same report |
| BASE-04 | NPC and monster visibility | PASS | Same report; not all entities or AI verified |
| BASE-05 | Ghost walk, ghost jump denied | PASS | Same report |
| BASE-06 | Revive cooldown, city revive, blessing restriction | PASS | Same report |
| BASE-07 | DeathRelog returns alive | PASS | Same report; 1 HP earlier owner report |
| BASE-08 | Normal Talk via Send | PASS | GracefulStop report |
| BASE-09 | Pedlar shop and Beautician window open | PASS | GracefulStop report; transactions not verified |

LocalStop source: 4b65aff6678ae9f02c5fee587fc3595db0724752. Historical acceptance is not release sign-off or evidence of full inventory/equipment durability.

## Outstanding incremental tests

### Restart with open client — script fix
Source: 3c4e17cb8bbe740f4192e8771930dee0b5ef3300; fixture: 056450dafbeeb30dc28fd14d3d42dace916eaa83. Previous checkpoint reports 7/7 automated checks. Script change only. No live restart with the open client confirmed. Test at the next permitted deployment/restart; do not require one now.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| RST-01 | After normal LocalStop, a disconnected client may remain open while the server restarts; no duplicate server processes | UNVERIFIED | Not required immediately |

### Authenticated two-step duplicate login — CANDIDATE, NOT DEPLOYED
Source: 85033855a77ab75d9c86bc7c09d302207b360f92; fixture: 7f8008371ed9e6da2f2b3aae8707065037836714. 25/25 isolated assertions PASS (Roslyn build and fixture execution on Ambaroski, evidence checkpoint ff034caa85534d003a3f7d04a1d1343b44791001). Local source reinspection completed; production integration and wire contract remain unverified. See 2026-12-04/NativeDuplicateLogin-STATUS.md. Warning response and full save/cleanup integration not verified. Candidate default confirmation window 30s, subject to integration validation.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| DUP-01 | First fresh authenticated duplicate attempt shows warning, leaves original session active | NOT_READY | |
| DUP-02 | Second fresh authenticated attempt in configured window saves and disconnects original session, new client enters | NOT_READY | |
| DUP-03 | Last accepted position survives takeover | NOT_READY | |
| DUP-04 | Expired confirmation requires a new first warning | NOT_READY | |
| DUP-05 | Incorrect password cannot replace existing session | NOT_READY | |
| DUP-06 | No simultaneous active character sessions; ordinary login remains usable after logout | NOT_READY | |

### Monster broadcast observer handling — source integrated, production build pending

Source patch f570e5351351e83f70029191960e52b74f40bc77; isolated fixture bdd22f8818d6e9530333f7811ea88434481f81b2. Local Monster.cs source SHA256 ECCEBB5B32F99AD75FA4642E3CCFABB88A078BDEBB0C64D9C8D1530125E59. Exact modified method compiled against doubles, 10/10 checks PASS; production MSBuild not run, no binary/deployment change. Former disconnected observer branch aborted delivery to subsequent recipients and directly removed the observer from the map. It now skips disconnected/null sockets and leaves cleanup to the session owner. No change to attack or movement rules. Full monster visibility/wire contract still unverified.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| MOB-02 | A remaining connected player receives monster updates when another nearby player disconnects | NOT_READY | Two clients; deploy reviewed build first |
| MOB-03 | No duplicate/stale monster entities or missed movement due to observer disconnect; no unintended session removal | NOT_READY | Compare server state and both clients |
| MOB-04 | Disconnect of an observer does not interrupt nearby combat for other connected players | NOT_READY | No attack range or damage changes |

### Native character snapshot transaction — source integrated, production build pending

Source patch c30049c3ffef42339598f1b4ed0a4352310c94cf; isolated provider-double fixture b9ac1a02df341254aa805672bd019e0a17d7b46b. Exact changed method compiled and ran 32/32 assertions. Source SHA256 36696F3369D94609AF787D72A6A32A82D640E3D034D371993F351695287FA37B. InnoDB preflight, parameterized update, verification of all 20 updated character fields and UID before commit, rollback attempt and exception propagation on failure. Historical schema InnoDB; actual database engine, SQL execution, provider behavior, transaction isolation and performance NOT RUN. This modifies the shared native snapshot save path; full equipment, inventory, skill and guild durability and exclusive takeover/cleanup are not established. Existing duplicate guard unchanged. No production build or deployment.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| SAVE-01 | Native save persists all existing snapshot fields across relog, including position, HP/MP/EXP and money | NOT_READY | Authorized isolated database and reviewed build |
| SAVE-02 | Missing row, field mismatch or DB failure cannot report successful snapshot commit; no partial update | NOT_READY | Controlled fault injection in disposable database only |
| SAVE-03 | Periodic save and graceful shutdown retain prior functionality and acceptable latency | NOT_READY | Affected regression after deployment |
| DUP-07 | Failed durable save or incomplete cleanup refuses takeover and prevents stale session writes | NOT_READY | Requires exclusive session lifecycle and full persistence qualification |

### Session cleanup receipt and ingress guard — source integrated, build pending

Patch 77e0c5adc48e25871c91da6a1fa34f812fd904b1; fixture e3d643160c4fa4ac3d75bcf99d379cdb0884a8d5. Exact changed Player cleanup/ownership methods compiled against doubles, 30/30 checks PASS. Player.cs SHA256 37CC55C62CB5743DAA5CE66102AD79707005831A1CBB0A254CF1F78BDB29CB85; PacketHandler.cs SHA256 5EF4DB3E86F65CF892E2D0B9AE946B846E5864BBA902E93A64C832B7B05129FB. Existing Disconnect(bool) wrapper remains best effort; internal TryDisconnectWithCleanupReceipt reports observed step failures and checks map, registry, friend registry and socket. Receive and Handle reject closing sessions and finished sessions without exact registry ownership. This does not drain already-running handlers or fence all DB writes; no takeover caller wired, no offline row readback or full item/guild durability proof, and ordinary cleanup still releases registry on errors. No change to authentication or existing duplicate reject branch. Fixture does not exercise actual network/DB or production PacketHandler. Production build and deployment not run.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| SES-01 | Normal owned disconnect reports completed cleanup; failed step reports failure; close still attempted | NOT_READY | Reviewed build, controlled failure in isolated environment |
| SES-02 | Closing or replaced finished session cannot dispatch newly received game frames | NOT_READY | Include queued frames; in-flight work remains separate gate |
| SES-03 | Stale or repeated disconnect cannot remove replacement registry entry or save over it | NOT_READY | Controlled concurrent session test; exclusive mutation integration required |
| SES-04 | Character creation, normal logout and shutdown remain functional with ingress guard | NOT_READY | Affected regression only, preserve earlier historical evidence |

### Per-UID admission reservation and cleanup quarantine — source integrated, build pending

Patch 3e1cde6099ae0b0694ff0b713b6890164e507d2c; fixture 2271a0175ae5dd3b7da26b0eaaa118bbb81bcade. Exact new SessionLifecycleFence<T> compiled independently with Roslyn, 32/32 assertions PASS, including 16 concurrent admission attempts. Kernel.cs, Player.cs and PacketHandler.cs modified; case 1052 retains authenticated handoff/ban/duplicate guard, reserves UID before character load and publishes only for matching reservation; Player.Login uses same registry gate. Ordinary owned cleanup reserves UID before removing registry and releases only if observed cleanup steps succeed and registry is absent. Failed receipt retains process-local quarantine marker. Capacity 4096 for each admission/cleanup dictionary; cleanup exhaustion latches global admission denial rather than evicting unresolved markers. No DB/network operation under metadata lock. No durable restart quarantine, exclusive gameplay drain, or full write fencing; queued/in-flight mutations, actual DB durability, creation follow-up and post-publication initialization races remain to qualify. Both native and legacy registration paths affected. Existing duplicate gate candidate not wired for takeover, warning/chat contracts remain UNVERIFIED. No production MSBuild or deployment.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| SES-05 | Concurrent authenticated admissions for one UID cannot both reserve or publish a session | NOT_READY | Authorized integrated build; verify independent UIDs remain usable |
| SES-06 | New login refused while previous owned cleanup remains pending, even after registry removal | NOT_READY | Controlled concurrency in isolated environment |
| SES-07 | Failed cleanup retains UID quarantine and rejects reconnect; unrelated UID remains usable | NOT_READY | Controlled fault injection only; process-local limitation |
| SES-08 | Successful cleanup releases reservation; normal relog and both native/legacy registration work | NOT_READY | Reviewed build and permitted deployment |

### Native5987 gameplay Chat codec — source integrated, build pending

Patch d4cd69ac99ef426cd697c28a32534e7547d3f736; isolated codec fixture 76caed09d961c2f614205524ea4bd14b566d0eba; pinned byte evidence 91c207ca782edb01ffa6920e2e19085c3b592822. Candidate and installed client hashes match 2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916. Static construction at 0x79C620/0x79C721 establishes buffer+28 string count, seven length-prefixed strings, declared length 31+packer length, uint tick +4, color +8, ushort channel +12, auxiliary +14, local HHMM +16, ancillary uints +20/+24. Receiver 0x79D768 uses indices 0,1,2,3,6 and reads +12/+8/+16. Pinned byte checks PASS. Existing legacy layout +24 was incompatible. New bounded managed decoder for authenticated finished Native Talk/Whisper; authoritative sender name retained. Output conversion for finished Native Talk/Whisper/System/Ghost, existing footer/transport retained; ancillary portrait fields deliberately zero, extra strings empty. Legacy and pre-login/registration serializer unchanged. Native slash dispatch limited to /map and exact GM permission; no account changes, other Native incoming channels and commands deliberately deferred pending review (scope restriction, not full chat completion). All 62 isolated codec assertions PASS; no production compile or runtime validation, no claim of encoding support beyond existing server byte encoding, no proof of native login warning. Existing Duplicate Login guard remains. Away chat activity calls existing server-state clear; visual label not repaired.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| CHAT-02 | Normal Talk is delivered and displayed to another nearby player with correct sender and text | NOT_READY | Authorized two-client test after reviewed build |
| CHAT-03 | Online Whisper arrives with correct sender/recipient/text | NOT_READY | Second authorized account required |
| CHAT-04 | Away recipient gets Whisper and sender receives existing English SYSTEM away reply | NOT_READY | Visual Away issue separately tracked |
| CHAT-05 | Offline existing character yields SYSTEM offline reply without client crash | NOT_READY | Known test character |
| CHAT-06 | Missing character yields SYSTEM missing-character reply without client crash | NOT_READY | Disposable nonexisting test name |
| CHAT-07 | Scoped Native malformed/unsupported chat rejected without dispatch or spoofed SYSTEM/identity | NOT_READY | Authorized isolated test harness, not public traffic |
| CHAT-08 | Login/registration and legacy chat remain unchanged by native gameplay adapter | NOT_READY | Affected regression on integrated build |
| GM-02 | GM /map dispatches through existing destination validation and SYSTEM response | NOT_READY | Explicitly authorized GM test account |
| GM-03 | Non-GM /map rejected; no position change; other unreviewed native slash commands do not dispatch | NOT_READY | Normal test account |
| AWAY-03 | Accepted Talk/Whisper clears server-side Away state; client visual status separately verified | NOT_READY | Do not promote AWAY-01 based on this |

### Native5987 Away posture and monster visibility — source integrated, build pending

Patch 03a2241430e8f1362556e7201fa58f9347c3ae91; fixture a7087d164c81076ccea2b912ad50986ab9472cee; pinned static evidence 9c94084a82e1aea1c9242033ec2f3efebec78421. Both local client hashes match 2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916. Native action dispatch at 0x750F47 and 0x750FBB confirms 161, UID +8, positive state +12, both clear/set calls; existing wire layout retained. Walk constructor 0x7B5984 and receiver 0x7B5B35 confirm 10005 body 24, direction +4, UID +8, mode +12 and exact 8 direction tables matching Common.DeltaX/Y. Static checks PASS. Repaired SetNativeAway server posture, alive and session guard. Existing visual acknowledgment and timeout unchanged; visual clear remains unverified. Native monster spawn path now registers targets only after successful send or already tracked spawn; guard and ordinary monster worker reject stale/untracked/out-of-screen native targets before attack/chase. Monster broadcast sends current spawn instead of relative step to untracked native observer. Legacy movement packet and damage formula unchanged. Exact helper/spawn/broadcast methods compiled against isolated doubles, 20/20 checks PASS; worker integration and actual client rendering not tested. Existing direct Map.Insert/Revive spawn paths, screen exit reconciliation, simultaneous spawn/move races, and actual delivery/client rendering remain open; tracked successful send is not client acknowledgment. No production MSBuild or deployment.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| AWAY-04 | Away activation sets server sit; valid clear restores standing when sitting; preserves unrelated actions | NOT_READY | Verify client visual separately under AWAY-01 |
| AWAY-05 | Dead and closing sessions cannot activate Away through handler | NOT_READY | Authorized reviewed build; controlled stale-session case |
| MOB-05 | Failed spawn does not register Native player as target; ordinary monster and guard do not attack untracked target | NOT_READY | Controlled isolated failure case; no public traffic |
| MOB-06 | Existing observers receive relative movement; new observer gets current-position spawn without double step | NOT_READY | Two authorized clients, stationary and moving players |
| MOB-07 | Monster re-entry, map transition, respawn and simultaneous movement do not leave stale or duplicate monsters | NOT_READY | Remaining lifecycle qualification; not a completed repair |

### Native5987 NPC interaction and dialog adapter — source integrated, build pending

Patch ec51df34c7e8fee43c9c26c9a61d05332fbaf263; fixture 733d8c6c8c01cfb7945b42f5143e204fa11e5567; static evidence 250a87e808f4e607aad6e7a238e5923ddbe04724. Pinned client and installed hashes 2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916. Native normal click constructor 0x79E7C1/caller 0x792BE2: 2031 body 20, tick +4, NPC UID +8; other arguments zero for normal click. Dialog constructor 0x79684A, packer initialization 0x796765, receiver 0x7968E5: 2032 tick +4, task ID +8, data +12, option +14, action +15, strings +16, body 19 + packer length. Normal answer action 101 at callers 0x5834D4/0x58415D. Pinned checks PASS. Existing handlers now decode bounded native requests, require same registered/alive session and nearby same-map NPC, and accept only options emitted in a successfully sent finished dialog for that NPC. Existing NPC UID-to-script dispatch preserved. Dialog output translated in Player.Send. Scoped native input supports ordinary click and answer only; special popup/task/guild UI replies remain unqualified and rejected, not ported. Invocation-local IronPython scope replaces shared static scope; per-call runtime shutdown removed for both client paths. Existing scripts and gameplay rules unchanged. Exact new codec and handler methods compiled with doubles, 32/32 checks PASS; actual script engine behavior, multi-player interaction, full production compilation, warehouse/shop OpenDialog and item transactions not tested. No deployment.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| NPC-02 | Warehouseman click opens existing warehouse flow without disconnect | NOT_READY | Reviewed build; actual 1102 transactions separate |
| NPC-03 | Storekeeper click opens expected existing shop/dialog | NOT_READY | Reviewed build; actual buy/sell separate |
| NPC-04 | Text, links, face, edit and finish render correctly; valid option advances the existing script | NOT_READY | Use existing authorized NPCs |
| NPC-05 | Repeated interactions and two players' scripts remain isolated; no per-call runtime shutdown | NOT_READY | Two authorized accounts; actual IronPython runtime not exercised |
| NPC-06 | Wrong NPC, stale session, invalid or unoffered option, cancel and map change cannot dispatch unauthorized script branch | NOT_READY | Controlled isolated test; no public traffic |
| NPC-07 | Legacy NPC interaction remains functional; Native special task/popup responses separately qualify | NOT_READY | Affected regression; special native input remains deferred |

### HUD and ItemInfo static qualification — no source change

Evidence 29ffc1f0e75c41375a4a920f684e4809b75cd16a. Pinned 5987 receiver confirms existing 10017 UID +8, count +12, entry +16/stride 28. Existing 1006 Native encoder and initial HP/MaxHP, MP/MaxMP, EXP, Stamina batch retained; no repeat fixture. Existing ItemInfoPacket body is 68 bytes; 5987 receive paths consume ushort at +68 (multiple modes) and +70 (mode 1 branch), requiring readable body >=72. Generic receive parser validates declared length and copies that body; missing trailing fields are not populated by the legacy record. 5517 and CandyConquer reference layouts are older 68-byte shapes, not proof of 5987 field semantics. Full field semantics, exact outgoing canonical length and 1009/1102 transaction contracts remain UNVERIFIED; no 1008 source modification or client runtime claim.

### Native5987 Inventory and read-only Warehouse — source integrated, build pending

Source patch bb6dc0e7d215782f53871b524023c0c3e13e34a9; fixture 7b0aa94a1f1c41fbcd3964f24766032e6e8a8591; pinned static evidence 2bc83a8400191b6bbc825582c4aceef1c2144b8b. Pinned 5987 hash 2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916; reference 5517 hash B6BA5AB8573EC073EA271F57B16FA14DE1C67BFB44EFD5AA7CFBFC0D3B488A62. 1008 receiver 0x7D549F consumes unchanged prefix, paired values at +60/+64, ushort quantity +68 via 0x73D05A (equivalent 5517 +64 via 0x67D80C), optional notification selector +70 via 0x684D0E (only 1/2 handled). Candidate minimal readable body 72, total 80; canonical sender length unverified. Existing +60 value retained; unsupported +64 and notification +70 zero. Modes 1..3 only, no high warehouse positions encoded as equipment. LoadGears no longer emits Native 1008 for positions above 255; existing persistence/load path preserved. 1009 fixed body 92, tick +4, UID +8, data +12, action ushort +16 confirmed by constructor 0x75A011 and receiver 0x75A2AB. Legacy output translation limited to actions 3/5/6/9/17; unqualified legacy outputs including DisplayGears (46) dropped, not reinterpreted; existing native ping unchanged. Inbound supports existing ping and new authorized read-only warehouse money query; Use/Equip/Unequip, Buy/Sell and other mutations remain disabled. 1102 constructor 0x7BD265 fixed request body 80, UID +4, action +8, type +9, identifier +16; view receiver 0x7BD8E9 count ushort +20, records +24 stride 56, field mapping correlated with 1008 setters. Candidate list body 24+56*max(1,count); type 10 and capacity 60 retained from existing ordinary warehouse source, actual Native type/optional fields and canonical response length remain runtime-unverified. Read-only list and money query require previously opened current nearby warehouse NPC with known WhToPos and session ownership. List prevalidates all chunks, empty response supported, no quantity/green text truncation. Native 1102 deposit/withdraw rejected, legacy behavior unchanged. Existing storage and shop mutations require owner-scoped DB transaction, capacity and arithmetic review. Static checks PASS and exact new codec/show/handler methods with doubles 49/49 PASS. No full integrated build, DB write, deployment or manual test. NPC and other previous source patches retained; HUD 1006/10017 unchanged.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| INV-02 | Inventory item identity, quantity, durability, gems and existing attributes display correctly on login and update | NOT_READY | Reviewed integrated build, 1008 modes 1..3 |
| INV-03 | Existing authorized item removal/equipment/durability output is correctly interpreted without client crash | NOT_READY | Outbound only; do not claim user equip input enabled |
| INV-04 | Stored items do not appear in arbitrary inventory/equipment positions during login | NOT_READY | Verify with known stored items |
| WH-01 | Authorized Warehouseman view shows empty or populated warehouse and correct item quantity/durability | NOT_READY | Verify actual type 10 and list framing in integrated client |
| WH-02 | Warehouse money query displays authoritative balance | NOT_READY | Read-only; no deposit/withdraw |
| WH-03 | Wrong NPC, stale session, wrong type and unsupported deposit/withdraw requests do not dispatch or change items | NOT_READY | Controlled test, no real economic mutations |
| WH-04 | Multiple list chunks display every stored item, no duplicates or truncated attributes | NOT_READY | Known stored items; test after reviewed build |

### Owner-scoped item position transaction and capacity guards — source integrated, dispatch pending

Source patch c3e9747be3a8647c0bd3f65116f3ce993a12e57f; transaction fixture 555a8bd2aa66c4e5c020d07ec117e834c4162309; session fixture 588c8eb5c395010247f8e8255c755502c583506f; capacity fixture 1d094d65ab072697f0489e6c53c70fb03c4f9fcc. Existing Database, Player, Kernel, Equipment, Warehouse, Shops owners retained. Historical FullBackup.sql Items UID primary key, Owner, Position, InnoDB; live engine/schema/indexes not verified. New IDbConnection transaction verifies actual InnoDB Items/Characters, Serializable, owner character row lock and owner item position rows, valid bounded single move or reciprocal equipment swap, 40 inventory / 60 per warehouse / one per equipment slot, parameterized UPDATE constrained by Owner/UID/from, exact affected row and readback; ownership rechecked before commit. Confirmed rollback returns Rejected; uncertain commit/rollback returns Indeterminate. Player wrapper requires existing exclusive world write boundary (not a read-lock upgrade), native finished live owner, no trade/vending; publish callback only after acknowledged commit; uncertain outcome disables ingress and makes future cleanup receipt fail, retaining lifecycle quarantine on cleanup. No acquisition/dispatch/caller wired yet; no new native item mutations. Legacy Warehouse Add/Remove and Equipment Unequip capacity/position/session checks applied; their old SQL/memory/ack ordering remains non-atomic. Shop cost and sale proceeds use bounded ulong arithmetic and balance cap; Shop settlement still non-atomic. Existing LoadGears position classification gap (29..32) and legacy queued/cross-owner writes, actual provider identity, global mutation coverage and DB index performance require qualification. No schema changes. Three exact-method provider/session/domain-double fixtures 34+14+12=60/60 PASS; real provider, concurrency, full server build and runtime untested.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| ITEM-TX-01 | Owner-scoped single move and two-item swap commit all positions together; relog shows same state | NOT_READY | Exclusive dispatch, actual InnoDB test DB, integrated build |
| ITEM-TX-02 | Failed second write, stale position, foreign UID or failed readback rolls back all changes | NOT_READY | Isolated test DB and fault injection, no live economy |
| ITEM-TX-03 | Full inventory/warehouse or occupied equipment slot rejects move; reciprocal swap preserves count | NOT_READY | Actual storage integration |
| ITEM-TX-04 | Stale/dead/closing/trading/vending session cannot initiate transaction; uncertain result rejects retry and quarantines session | NOT_READY | Exclusive dispatch + explicit disconnect/reconciliation policy |
| ITEM-TX-05 | Buy/Sell rejects overflow, zero quantity, invalid durability and excessive balance; accepted prices unchanged | NOT_READY | Arithmetic guards only; atomic settlement still required |
| ITEM-TX-06 | Equipment and warehouse existing paths reject invalid positions, foreign object references and over-capacity moves | NOT_READY | Affected legacy regression; legacy paths still non-atomic |

### Native ordered receive, exclusive item dispatch candidate and gear load — source integrated

Patch d218bc807c90b2351cd1a0f2e2dc797d84e4598b; fixture 668b649c445b818c8e8e7cdc086109af0da80d9d; static evidence 6ba6b4f8bbb68ec7d583858538e9a052a48da8d0. Pinned Albetros.Core.dll SHA256 039CE0925E2B49C3B93003420F7D78B460356E24379025A3C2618662CA2B5394: IL AsyncServer callback calls OnPacketReceive, signals event; HandleAsyncReceive checks UseThreading at IL_00C1, waits at IL_00CE before next receive when false. Native DH completion now leaves UseThreading false, legacy unchanged. GameServer Native receive uses existing worldGate upgradeable read; helper permits bounded 1000ms exclusive write acquisition only from upgradeable owner without nested ordinary read/write, releases on exception. One upgradeable holder serializes Native receive callbacks globally, performance and actual lock ordering under load remain UNVERIFIED. Native LoadGears stages all rows, checks known types, bounded unique UIDs/positions, inventory 40, equipment unique slots incl 29..32 and known warehouse 60; only then publishes to existing owners and emits packets. Unknown/corrupt data rejects login without saving rather than silently losing items; legacy classification unchanged. Native 1102 request constructors/call sites 0x6F5FDF/0x6F6087 -> 0x7BD265 verify actions 1/2, UID +4, action +8, type +9, zero +10, item UID +16; pinned client evidence PASS. Candidate DispatchNativeWarehouseMutation uses existing nearby NPC and exclusive boundary, MoveNative calls CommitNativeItemPositionPlan, no queued SQL or network sends inside memory publication; indeterminate result disconnects without save. Candidate deliberately not invoked from live case 1102; existing read-only warehouse behavior retained. Actual MySqlHandler.dll SHA256 5F4A5FAF8DEC0B676DA0A6162F928B0EDAEE5480C3AE6570AA2A321B51DA3903 IL Execute -> MySqlCommandHandler.Add, four list queues and two workers confirmed; existing queued item insertion/deletion/position/owner/attribute writes and NHibernate item path remain unmigrated. No safe queue drain proven. Mutation acknowledgements, 1009 inbound equipment/use, Shop atomic settlement and DisplayGears unqualified. Exact extracted helpers plus provider/domain doubles, real ReaderWriterLockSlim contention, 33/33 PASS. Not a full integrated build, actual MySQL test, or runtime proof.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| ITEM-DISP-01 | Native receive callbacks ordered; ordinary gameplay/shutdown still works under concurrent input | NOT_READY | Reviewed integrated build; measure global upgradeable-lock contention |
| ITEM-DISP-02 | Exclusive mutation timeout or exception releases lock without entering an unauthorized transaction | NOT_READY | Isolated concurrent integration test |
| ITEM-LOAD-01 | Alternate equipment positions 29–32, normal gear, inventory and known warehouses reload into correct owners | NOT_READY | Known test inventory on reviewed build |
| ITEM-LOAD-02 | Corrupt/duplicate/over-capacity item rows reject native login without losing or rewriting items | NOT_READY | Isolated test DB only |
| WH-05 | Confirmed deposit/withdraw commits position before memory publication; rejected move does not change inventory/storage | NOT_READY | Pending queue migration, acknowledgment, dispatch admission and reviewed build |
| WH-06 | Indeterminate warehouse transaction denies retry and disconnects without stale save; quarantine retained | NOT_READY | Isolated failure injection; dispatch pending |

### Native inventory persistence migration — source integrated, build pending

Source patch 26efeaeeb2cc2bf2e11ed14fc5a957df76c6ac0e; fixture 7409f5b5e1b507793a6b70c3e3e40abba961ed79. Existing Database/Player/Commands owners retained. New acknowledged InventoryWrite transaction validates complete owner inventory UID/amount snapshot, bounded capacity 40, unique planned UIDs, InnoDB Items/Characters, Serializable owner and inventory rows FOR UPDATE. Parameterized INSERT uses existing item fields; UPDATE amount/DELETE constrain Owner, UID, ID, Position=0 and expected Amount, exact affected row and readback. Batch is committed once before memory publication and packet sends. Native AddItem and RemoveItem overloads use this path; two native GM creation call sites use separate insertion. Existing legacy same-type stack grouping retained (attribute compatibility remains reviewable); native partial removal corrected, legacy partial subtraction bug also corrected. Native exact-item removal throws on failure rather than silently continuing. Native wrapper holds persistenceGate, rechecks active owner and inventory snapshot/reference before publication; indeterminate result sets existing item uncertainty guard and blocks subsequent snapshot save/shutdown save. Other legacy direct item mutation paths are not all serialized by this guard; no guarantee of whole gameplay action atomicity, queue drain or complete cross-owner consistency. Non-native queued Insert/Delete/ModifyItem, Position/Owner writes, NHibernate path and callers that perform effects before removal remain open. Warehouse 1102 mutation admission/acknowledgments, Native1009 Use/Equip/Unequip, atomic Shop settlement and DisplayGears unchanged. 30/30 exact extracted-method checks using fake provider/domain doubles PASS; no real MySQL test, integrated build, deployment or manual QA.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| ITEM-PERSIST-01 | Native add, stack merge, and GM insertion persist once before inventory publication; relog agrees | NOT_READY | Reviewed build and isolated DB, no live economy writes |
| ITEM-PERSIST-02 | Partial removal subtracts requested amount; multi-stack removal commits all or none | NOT_READY | Test quantities, insufficient quantity and rollback |
| ITEM-PERSIST-03 | Owner/UID/expected snapshot mismatch, capacity overflow and duplicate insert reject without mutation | NOT_READY | Isolated DB, include actual provider and competing writers |
| ITEM-PERSIST-04 | Failure of second SQL write or readback does not publish any changes | NOT_READY | Isolated fault injection |
| ITEM-PERSIST-05 | Indeterminate commit/rollback quarantines input, prevents retry and blocks stale snapshot save | NOT_READY | Verify explicit reconciliation and cleanup lifecycle |
| ITEM-PERSIST-06 | Migrated native inventory paths no longer enqueue SQL; legacy gameplay and caller effects retain consistency | NOT_READY | Audit remaining queue and NHibernate writers; integrated regression |

### Native warehouse mutation acknowledgments and owned durability persistence — source integrated

Patch 215ce00bdee650c586629c213e5df5469189e96d; fixture bfb6c9368ccc564ae697ef5580c8b31ffc221a2d; pinned static evidence d4f179a048f4b4fab5867e519f3dcdd67cd40c75. Native client hash 2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916. Receiver 0x7BD3C5 dispatches action 1 to 0x7BD6CA (nonzero count +20; first item record +24, quantity +72 and durability +74/+76); action 2 to 0x7BD68C (UID +16, calls 0x75338A). Candidate acknowledgment 80-byte body/88 total, action 1 one existing record, action 2 zero records and UID +16. Canonical response length and runtime rendering remain unverified. MoveNative pre-encodes acknowledgment and inventory add/remove response, sends only after acknowledged commit and memory publication, no repeated full list. DispatchNativeWarehouseMutation remains not admitted from case 1102 because remaining legacy queued position/owner/attribute writers are not migrated. Native logout and SaveForShutdown now use synchronous owner/UID/position-scoped Dura transaction for existing left-hand weapon persistence; verifies InnoDB, owner row, item row, exact write/readback and ownership through commit; unchanged value checked from actual owner row. Indeterminate result marks item uncertainty; unsuccessful save fails cleanup receipt or shutdown save. Legacy logout uses historical Dura column instead of Durability but remains queued. Other equipment/attribute writers, trade and shop atomicity remain open. Static 1009 constructor 0x75A011 and call sites 0x7445BD/0x7466CC (action 4), 0x744E19 (action 6) inspected; fixed shape/arguments consistent with known header; no inbound admission, full equipment semantics and DisplayGears unqualified. Exact-method fixtures with provider/domain doubles 29/29 PASS. No live database execution, full integrated build or deployment. Prior source changes retained.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| WH-07 | Deposit acknowledgment adds exactly one stored record and removes inventory item only after commit | NOT_READY | Pending writer migration, 1102 admission, integrated build |
| WH-08 | Withdraw acknowledgment removes exact stored UID and adds inventory item after commit | NOT_READY | Pending writer migration and actual native framing/ordering test |
| WH-09 | Rejected or uncertain transaction emits no successful mutation acknowledgment | NOT_READY | Isolated DB fault injection and admitted dispatcher |
| ITEM-DURA-01 | Native logout/shutdown persists the authoritative equipped left-hand durability before success | NOT_READY | Reviewed build, actual MySQL provider, relog test |
| ITEM-DURA-02 | Stale owner, wrong position, failed write or uncertain commit cannot report successful cleanup/save | NOT_READY | Isolated DB fault injection; quarantine/reconciliation test |

### Native Equipment transaction integration — source integrated, admission pending

Patch 1a700e0d2a9d76f4592cc71c3d31db1e156403c2; fixtures bfa1b1b46244656ef5c8e6de7f73dd66a682bf42 and ec545990ff74d88a78dc978c4eb7c6ca432ad845. Existing Equipment.EquipItem, Equipment.UnequipItem and ItemInfo.Unequip now branch Native5987 into a single TryMoveNativeEquipment method reusing CommitNativeItemPositionPlan and ExecuteItemPositionTransaction. ItemPositionMove optional durability extends existing position SQL update/readback to include Dura in the same transaction. Native plan validates exact owned instance, supported slot, existing CanEquip, slot category, existing offhand class/promotion and map restrictions, disguise and capacity; replacement is reciprocal two-row swap including full inventory. Publication and acknowledgments after confirmed commit; indeterminate result disconnects without save. Legacy code path preserved; legacy queued writes are NOT globally migrated. Arrow Use returns transaction result rather than falling through into generic removal; combat and PvP drop callers stop removal on rejected native unequip. Native disguise change rejects failed unequip. Native alternate-set SwapGear disabled until a multi-slot transaction is qualified (individual alternate slots supported). Native trade entry/target guards and legacy booth seller guard deny cross-client queued ownership transfer; this is not atomic Trade or Shop implementation. Existing world exclusive boundary still required; server-originated actions under ordinary world read lock and dead-session equipment drops fail closed rather than promote a read lock or continue a drop. These gameplay cases need repair and integration QA before release. Existing CanEquip and item-category tables are not claimed to be complete rules validation. Native1009/1102 mutation admission and DisplayGears not enabled; prior warehouse acknowledgment unchanged. 18 equipment/DB-double and 8 caller-guard checks PASS (26 total); isolated reviewed compilation only, no actual MySQL provider test or full Game build/runtime.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| EQ-TX-01 | Native equip and unequip persist Position and Dura before publication and survive relog | NOT_READY | Admitted 1009, reviewed Game build and isolated test DB |
| EQ-TX-02 | Replacement with full inventory atomically exchanges both items and durability; second-write failure rolls back both | NOT_READY | Fault injection with actual provider |
| EQ-TX-03 | Wrong slot, stale object/owner, prohibited map or offhand restriction denies mutation | NOT_READY | Validate authoritative gameplay rules |
| EQ-TX-04 | Failed or indeterminate equipment move emits no successful acknowledgment; uncertain state quarantines/disconnects | NOT_READY | Isolated DB fault injection |
| EQ-TX-05 | Arrow use/reload, PvP item drops and disguise do not remove/drop items after failed unequip; valid gameplay still works | NOT_READY | Server-originated lock/dead-session path unresolved |
| EQ-TX-06 | Individual alternate gear slots persist and reload; full gear set switching is safely restored | NOT_READY | Full-set SwapGear intentionally unavailable in native candidate |
| TRADE-GUARD-01 | Native participant cannot enter legacy queued cross-owner trade or booth settlement; unrelated legacy trade preserved | NOT_READY | Guard only; atomic cross-owner settlement remains open |

### Native atomic Trade Settlement — source candidate integrated, admission pending

Patch 28f43ce4c152b9679263cd8ec69454557f1ce775; fixtures e56fd5a746d1ff14bbe26a187633ad09a141d505 and 9c6e079ee43f19bd2c6945d85ef9c392bd2821a0. Reused Database, Player and TradeSequence owners. ExecuteTradeSettlement validates both owner inventory UID/amount snapshots, offered UIDs, restricted flags, net capacity 40 and sufficient Silver/CP; wide arithmetic bounded by existing 1,000,000,000 money cap and historical signed INT CP storage. Verifies InnoDB, Serializable, deterministic owner UID row lock order, both character balances and both inventory snapshots. Parameterized Owner transfer requires original owner/UID/position/amount/tradable flags; balance UPDATE requires original Money/CP. All writes and readbacks precede one commit; confirmed rollback rejects; uncertain commit/rollback returns Indeterminate. CommitNativeTrade requires exclusive world boundary, locks both persistence gates in UID order, same exact trade owner/session, connected/live players, same map, bounded 18-tile coordinate distance (candidate conservative rule, gameplay validation pending), no vending, exact offered instances. Memory publication follows acknowledged commit; direct backing balance fields avoid re-enqueueing CP writes. Both sessions quarantined on uncertain result; candidate SettleNativeTrade disconnects without save. No qualified native trade wire admission or success acknowledgment yet; current guard retained. Existing legacy Accept now requires distinct participants, offer changes reset confirmation and duplicate item offers reject; concurrent legacy settlement is not migrated or proven safe. CP property still queues general balance writes; Money may be newer than database snapshot, so candidate rejects mismatched persisted balances, and queued writes can still race; must migrate and qualify before admission. Remaining attribute writers, server-originated Equipment paths, Atomic Shop, DisplayGears and 1009/1102 admission unchanged. Isolated exact-method provider/domain-double fixtures 25+12=37/37 PASS; no real provider/DB test, integrated build or deployment.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| TRADE-TX-01 | Both item owners, Silver and CP settle atomically; relog matches | NOT_READY | Currency writers, qualified Trade adapter, isolated MySQL, reviewed build |
| TRADE-TX-02 | Either participant lacks funds/capacity/ownership or offers restricted items; no mutation | NOT_READY | Integrated authoritative snapshot and actual provider |
| TRADE-TX-03 | Failure at any settlement write/readback rolls back both inventories and currencies | NOT_READY | Isolated DB failure injection |
| TRADE-TX-04 | Indeterminate commit/rollback quarantines both sessions and denies retry/stale save | NOT_READY | Reconciliation and lifecycle test |
| TRADE-TX-05 | Repeated same-participant accept cannot settle; offer change invalidates both confirmations; duplicate offer denied | NOT_READY | Actual concurrent Trade dispatcher and UI confirmation semantics |
| TRADE-TX-06 | Stale trade reference, disconnected participant or different map rejects; both valid sessions publish only after commit | NOT_READY | Native admission and gameplay distance validation |

### Native authoritative currency persistence — source integrated, build pending

Patch ec21e80e12b95a93fba7614cb7db038d322a54fb; fixture e8cefba84b41555479ce12f0b9f2d2a31b1cab97. Reused existing Database/Player owners and persistenceGate. Native login hydrates both backing fields before session publication, exactly once, no queued UPDATE or pre-login HUD send (existing PlayerInfo carries balances). Native Money and CP setters execute synchronous InnoDB/Serializable owner row transaction: check prior Money and CP, conditional two-field update, readback and recheck ownership before commit; publish fields/HUD only after commit. Native values exceeding existing Silver cap or historical signed INT CP range reject rather than clamp wrapped arithmetic. Explicit locked credit delta used by Monster CP reward, notification only after successful credit. Unknown commit/rollback marks existing item uncertainty flag, prevents further input/save. Native SaveNativeSnapshot UPDATE now conditions on same persisted Money/CP values and existing full readback rejects a mismatch, preserving committed currency across periodic/shutdown saves rather than overwriting a differing row. Legacy setters retained. Direct legacy Money/WhMoney queued writes in old 1009 warehouse money cases remain behind existing Native admission guard. All compound gameplay actions are NOT yet atomic: remaining property read-modify-write callers, ground loot, item consumption, guild/nobility rewards, direct/legacy queued writes and mixed settlement require migration and concurrency review. New Native property failure throws to prevent silent success but cannot undo side effects already applied by callers. Existing queue drain/cross-owner coverage not proven. Native Trade/1009/1102 admission, server-originated Equipment mutation, atomic Shop and DisplayGears unchanged. 28/28 isolated extracted-method checks using provider doubles PASS; actual snapshot/cleanup integration, live MySQL and full Game build not tested.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| CUR-01 | Login loads persisted Silver/CP without enqueuing a balance write; initial HUD agrees | NOT_READY | Reviewed integrated build and isolated DB |
| CUR-02 | Native Silver/CP mutations commit both authoritative balances before memory/HUD update | NOT_READY | Actual MySQL provider and session ownership |
| CUR-03 | Stale balance, invalid owner, overflow and failed update/readback reject without publication | NOT_READY | Isolated DB failure injection |
| CUR-04 | Unknown commit/rollback quarantines the session, prevents retry and stale save | NOT_READY | Lifecycle reconciliation |
| CUR-05 | Periodic save/logout/shutdown preserves committed balances and rejects divergent DB state | NOT_READY | Affected integrated snapshot paths |
| CUR-06 | Monster CP rewards use a serialized delta and acknowledge only a committed credit | NOT_READY | Concurrent gameplay test; no live economy writes |

## Native5987 Atomic Shop Buy/Sell — INTEGRATED source (2026-12-04)

Patch 72392a079fb6b93dcf2dfe9d847039364391238d; fixture c959761c7d8ae1a7fae53bb32d3ebc6945a247bc. Existing Shops, Player and Database owners reuse InventoryWrite, persistenceGate and shared currency snapshot helpers. Single InnoDB/Serializable transaction includes inventory rows and both balances, conditional updates and readback; publish only after commit; unknown outcomes quarantine. Preserve existing conservative purchase capacity rule (quantity <= free slots before merging), merge matching stack attributes only, preserve nonstackable Amount=0, sell one stack unit; reject bound/locked/suspicious items. Native requires actual nearby configured NPC; legacy remote shop exception not adopted pending protocol/gameplay evidence. 20/20 extracted-method provider-double tests PASS (F87B5E5BA9777BE3D43411B39C24F3A309B007135F616947AA725A10AE7BF188 executable SHA256). No real provider/schema test, full build, deployment, live DB change, or packet admission. The doubles do not verify actual SQL attribute predicate enforcement or client notifications. Existing binary unchanged. Prior 535 checks retained, not rerun. Currency/inventory runtime IDs remain NOT_READY; shared transaction helper changed, affected cases require integrated acceptance.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| SHOP-TX-01 | Silver and CP purchases commit exact quantity and debit together, HUD and inventory agree | NOT_READY | Integrated authorized build, native packet admission, isolated MySQL |
| SHOP-TX-02 | Compatible stacks merge; distinct attributes and bound stacks never merge; nonstackable quantity and capacity stay correct | NOT_READY | Verify itemtype schema and existing gameplay semantics |
| SHOP-TX-03 | Sale credits exact server-derived durability-adjusted price and removes one unit, last unit deletes row | NOT_READY | Actual item packet and DB readback |
| SHOP-TX-04 | Reject invalid NPC/range, insufficient funds, overflow, full inventory, stale and restricted items | NOT_READY | Native protocol and configured shop evidence; remote shop behavior unresolved |
| SHOP-TX-05 | Failure in either write/readback rolls back both item and currency; unknown commit/rollback quarantines | NOT_READY | Isolated MySQL failure injection |
| SHOP-TX-06 | Reconnect/save after purchase or sale preserves both sides, no queued writer or concurrent duplication | NOT_READY | Lifecycle and concurrency admission gates |

## Native5987 Composition transaction — INTEGRATED candidate source (2026-12-04)

Patch 1fd8291c81f6750aa1ba3bb4138b80c7df8be6c2; fixture f9a5bc9afe211ee54f12344f97c516b5fc2785a7. Existing InventoryWrite now accepts a composition attribute snapshot; target Plus/Progress/SocketProgress and one material unit are committed in the same existing inventory transaction with conditional row predicates and readback, no queued updates. Player publishes after commit, unknown outcomes quarantine. Existing composition table and type classifier reused; conservative +9 ceiling, same-type material or matching plus stone, restricted items rejected, steed RGB candidate retains original formula. Exact native 2036 contract is UNVERIFIED: explicit fail-closed guard blocks Native use of legacy offsets; candidate domain writer is not wired to native packet admission. Historical gameplay formulas, modes, eligibility and stage configuration remain subject to confirmation; no new public feature activation. 16/16 extracted-method provider-double checks PASS; executable SHA256 80375C0B0D815300BBCAF44D2AB3ECEF91FD594C996DA84309079D004BE024B9. Actual MySQL schema/provider, attribute predicate enforcement beyond double coverage, wire protocol, full Game build and deployment not tested. Existing binaries unchanged. Shared inventory transaction changed; affected Shop/Inventory/Currency cases need integrated acceptance, no earlier tests rerun.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| COMP-TX-01 | Target plus/progress and material consumption commit atomically; reconnect preserves both | NOT_READY | Authorized build, exact 2036 admission, isolated MySQL |
| COMP-TX-02 | Matching same-type material or matching plus stone only, no duplicate UID/locked/invalid target | NOT_READY | Confirm original eligibility and type/handedness |
| COMP-TX-03 | Stack consumption removes one unit and preserves remaining amount | NOT_READY | Actual itemtype and packet evidence |
| COMP-TX-04 | +9 ceiling and existing progress table enforce valid progression; no overflow | NOT_READY | Confirm active stage policy and historical formulas |
| COMP-TX-05 | Failure in attribute/material write/readback rolls back both, unknown commit quarantines | NOT_READY | Isolated DB fault injection |
| COMP-TX-06 | If approved, steed lineage preserves original RGB calculation and atomic consumption | NOT_READY | Mode and gameplay qualification required |

## Native5987 Socket / Upgrade / Repair attributes — INTEGRATED candidate source (2026-12-04)

Patch 34593350248ccd12b31a04645d926bb783cb9931; fixture d72cb18ed4f1086e0793a083e5cd26b5e46c768f. Existing InventoryWrite/CompositionChange generalized to ItemAttributeChange for Plus, Progress, SocketProgress, item ID, Soc1/Soc2 and durability/max durability, using the same transaction, compare-and-set/readback and post-commit publication. Native candidate gem insert/remove and weapon socket creation consume validated materials atomically; legacy first-socket removal and second-socket upgrade column/field mismatches corrected. Candidate quality/level upgrades validate target type and material before consuming, retain existing chance functions, and commit success or durability loss with material consumption. Candidate repair debits Silver atomically using overflow-safe price arithmetic or consumes five meteors across stacks for broken equipment. Resolve ItemtypeData and changed Plus/type AdditionData before writes using the existing repository; missing addition rejects without consuming material, publish resolved data after commit. Native1027 legacy-offset dispatch explicitly rejected; native 1009/2036 and other mutation admission gates remain closed. Legacy repair debit and other legacy/NPC writers not migrated; NPC authorization, eligibility, prices, chances and full original gameplay parity require qualification. Conservative restricted-item and +9 limits retained. 24/24 extracted-method provider/domain-double checks PASS, including deterministic roll outcomes, material/attribute rollback, stale durability, missing addition, and currency rollback. Fixture executable SHA256 DE3C046D23F3C34408D3DC3ED4E39A2A2913038F3FCCABD823FEB876C632C9C8. No real MySQL/NHibernate test, full Game build, deployment, or client QA. Game and launcher binaries unchanged. Prior 571 recorded checks retained; earlier shared transaction checks not rerun and affected integrated acceptance remains required.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| SOCK-TX-01 | Insert valid gem in chosen empty socket, consume one unit, persist correct Soc1/Soc2 | NOT_READY | Native1027 qualified contract, actual DB and authorized build |
| SOCK-TX-02 | Remove selected filled gem, preserve other socket, reject invalid index/material | NOT_READY | Client behavior and gem eligibility |
| SOCK-TX-03 | Weapon socket opening consumes one/five DragonBalls atomically; insufficient material rejects | NOT_READY | Verified NPC/service authorization and Native1009 admission |
| UP-TX-01 | Quality/level success persists item ID, sockets, durability and refreshed addition/type data | NOT_READY | Qualified native route, historical rules and addition repository |
| UP-TX-02 | Failed upgrade consumes only approved material and applies durability loss atomically; invalid recipe consumes nothing | NOT_READY | Deterministic test inputs or recorded outcomes; real provider |
| REP-TX-01 | Partial repair commits exact Silver cost and durability in one transaction | NOT_READY | NPC/packet qualification and isolated MySQL |
| REP-TX-02 | Broken repair consumes five meteors across stacks with durability restore | NOT_READY | Verify original material and eligibility rules |
| ATTR-TX-01 | Composition and upgrade resolve correct AdditionData and preserve derived stats after equip/reconnect | NOT_READY | Actual NHibernate repository and equipment/stat integration |
| ATTR-TX-02 | Stale row, missing addition, write/readback failure rollback; uncertain commit quarantines | NOT_READY | Fault injection and lifecycle acceptance |

## Native5987 Server-originated Equipment mutations — INTEGRATED candidate source (2026-12-04)

Patch 008ed502c7e2d9d521d4d626c7ce4e8c6e36d79c; fixtures 8a97bfd105dce83b3794babfcc18b6a4bd61e8eb and a1771d9c6b6a02c26be9930f026bc81def04a3a4. Reuse existing worldGate/persistenceGate and Database position/durability transaction owners. Combat auto-attack and monster/guard loops take upgradeable read at entry, acquire write only for item mutation; plain read callers fail closed. Native arrows use expected durability compare, commit before memory/packet, no shot on reload-only path; skill mana/stamina debit after arrow commit; save verifies persisted durability rather than overwriting stale state. Explicit existing IsArrow classifier for left-hand slot; empty unrestricted arrows delete and replacement equips in one position transaction; partial or restricted old arrows preserved when swapping. SwapGear candidate supports populated alternate slots, including empty main slots, in one transaction (up to 24 rows), validates corresponding slots and conservative cross-hand rule. No native wire contract activated. Death-only removal validates dead state and owner; restricted items rejected; whole selected item row removed before ground publication, no intermediate inventory or capacity dependency. Native death inventory iteration snapshots items. Map/cell guard rejects mismatched map; ground publication failure quarantines rather than recreating the deleted row. This is NOT a durable ground transaction: crash or map insertion failure after DB commit can lose an item, and pickup settlement remains open. Native disguise is a visual overlay retaining durable garment; appearance/wire behavior remains unqualified and is not fixture-tested. Existing map/gameplay drop chances unchanged; native death from a plain read-lock caller still rejects, and cross-client/event/NPC writers remain unqualified. Global upgradeable combat loops may serialize work; per-arrow synchronous DB latency and concurrency throughput require measurement. No packet admission, full Game build, live DB writes, deployment or manual QA. Existing binaries unchanged.

19/19 new extracted-method provider-double checks (reload/swap/deletion/durability CAS) and 16/16 new publication/world-lock checks PASS; actual ReaderWriterLockSlim used in the latter with DB/map doubles. Executable SHA256 7D324D431A80990718C04BB2A9045C6840D80AD719703F9812D08940136DDB45 and D6FD1F7F0DB6E6FF1E713D174190104BD16E1AC9C6BDE87FB639D23C3F16CDB0. Prior 595 recorded checks retained, not rerun. Position/durability behavior changed; affected warehouse/equipment/trade/lifecycle acceptance remains required. Not proof of real provider SQL, integrated game behavior or final rules.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| SRV-EQ-01 | Normal and skill arrows debit exact persisted durability before attack; stale/failed write prevents attack | NOT_READY | Actual MySQL, authorized integrated combat, performance |
| SRV-EQ-02 | Empty arrow replacement deletes exhausted row and equips replacement atomically; partial/restricted arrows preserved | NOT_READY | Existing arrow item types and compatible equipment packet |
| SRV-EQ-03 | Auto-attack and monster/guard loops use upgradeable world boundary, no deadlock with receive/save/shutdown | NOT_READY | Concurrency and load tests, legacy/cross-client path review |
| SRV-EQ-04 | Death drop removes only authoritative eligible inventory/equipped row then publishes ground object | NOT_READY | Approved death rules, exact map/ownership, real DB |
| SRV-EQ-05 | Rejected/uncertain removal does not publish a ground object; postcommit map failure quarantines and is reconciled | NOT_READY | Durable ground/pickup recovery gap must be resolved before release |
| SRV-EQ-06 | Native disguise overlay and clear preserve durable garment, stats and correct appearance | NOT_READY | Original client display contract; not tested in fixture |
| SRV-EQ-07 | Alternate gear swap is all-or-none, handles empty main and rejects stale or invalid pairs | NOT_READY | Confirm cross-slot/gameplay eligibility and native wire admission |
| SRV-EQ-08 | Reconnect/save preserves committed position and durability; no stale overwrite or retry | NOT_READY | Real provider and integrated lifecycle |

## Native5987 Ground escrow — INTEGRATED candidate source (2026-12-04)

Patch c5e421f8855c2db9ed25a77d5866ae82e1cfb59f; fixture 287aaeb620f6730dec847a40b3ce862bb20d58b8; candidate SQL migration 1a3a20264432d4dac5f6a07c7acfb704341268f1. Existing ItemPositionMove transaction retains original Items row and attributes with Owner=0, Position=0 and inserts exact GroundItemEscrow metadata in same commit. Missing InnoDB table or failed receipt write rejects and retains owner. Existing InventoryWrite transaction claims the exact item UID by transferring ownership and consuming receipt atomically, checks inventory capacity, expected item fields and loot timing. Player candidate pickup uses exclusive world boundary, exact map/object identity, distance, expiry, loot authorization, existing currency/inventory owners and a settlement-pending fence; native1101 explicitly rejected pending wire qualification. Legacy pickup cannot consume escrow or pending ground. No duplicate item table. Existing 50-second lifetime and 20-second loot protection preserved; expired metadata/items retained for recovery, not automatically destroyed. Automatic startup rehydrate, expiration settlement, actual schema/FK and UID allocation checks, refinery/artifact stale snapshot coverage, cross-client pickup, NPC/event writers and wire admission remain open. Ground rows survive DB commit/map publication failure by design; this is NOT complete crash recovery or release-ready gameplay. Migration NOT executed. 18/18 new extracted-method provider-double checks PASS; executable SHA256 9826661DE218F1964C01E39F5F3A9E2519BDFD180722C46BE05B7FF7F6BF0E7D. Actual Player pickup/map integration not tested in this fixture. No full build, real MySQL, live DB change or deployment. Existing binaries unchanged; prior 630 recorded checks retained, not rerun. Affected shared position/inventory/death checks require integrated acceptance.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| GROUND-TX-01 | Drop preserves original UID and attributes in escrow; missing schema or failed receipt write retains original owner | NOT_READY | Authorized migration and real provider |
| GROUND-TX-02 | Authorized pickup transfers same UID and consumes receipt once; replay/stale/full inventory rejected | NOT_READY | Native1101 contract, actual map, cross-client compatibility |
| GROUND-TX-03 | Failed write/readback rolls back ownership and receipt; unknown result quarantines | NOT_READY | Actual MySQL fault injection |
| GROUND-TX-04 | Restart and map-publication failure recover escrow without duplication; expiry settles according to approved rules | NOT_READY | Rehydrate/expiry implementation outstanding |
| GROUND-TX-05 | Monster item/currency pickup commits before removal and cannot replay after publication error | NOT_READY | Player/map tests, native1101 codec and concurrency |
| GROUND-TX-06 | Legacy clients never claim escrow via queued legacy path; ordinary legacy ground behavior unchanged | NOT_READY | Shared-world acceptance and writer migration |

## Native5987 NPC equipped upgrades and Celestial Stone — INTEGRATED candidate source (2026-12-04)

Patch 8e4f68b031cd97437f9e3d0d34b35328444ef633; fixture 624e40d6bdc680ea3b760d545908fbdb975e9d2e. Existing InventoryWrite now supports equipped attribute-only target with exact slot/amount/UID and existing attribute compare-and-set/readback in the same inventory transaction. NPC 7050 and 10062 accepted upgrade options use existing type/cost/level rules and material stack consumption; native owner validates NPC, map, distance, exclusive world boundary and equipment identity. AdditionData resolved before commit; stats and item/appearance refresh after publication. NPC 300500 Celestial Stone consumes the eight existing gem types and inserts the existing reward atomically. Material predicates reject restricted/stale items. Existing FlameLit 4452..4462 scripts are present and override hardcoded handlers; direct Client.RemoveItem/AddItem and repeatable reward/eligibility paths are not qualified. Native entry temporarily denies these event NPCs; external UpgradeQuality/UpgradeLevel callbacks fail closed for Native to avoid separate queued equipped writes. Other script/NPC/Event writers not fully audited or migrated; original gameplay eligibility, actual script dispatch, exact client UI/appearance and cross-client parity UNVERIFIED. No event rewards activated. 18/18 new extracted-method provider/domain-double checks PASS; executable SHA256 5C8CDC5C82013EDF917D8BC9590097FDF278BF4896DFECC25141F5598D20B696. No full build, real MySQL/NHibernate, live DB writes or deployment. Previous 648 recorded checks retained, not rerun; affected shared transaction acceptance required.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| NPC-TX-01 | NPC7050/10062 equipped upgrades retain original slot/UID and atomically consume exact server-derived material | NOT_READY | Authorized build, actual provider, NPC menu and level rules |
| NPC-TX-02 | Equipped attribute/AdditionData and derived stats refresh after commit; missing addition or stale slot rejects | NOT_READY | Actual repository and client appearance |
| NPC-TX-03 | NPC300500 Celestial Stone exchanges all eight gems for one reward in one commit; partial failure retains all materials | NOT_READY | Original eligibility, actual itemtypes and DB |
| NPC-TX-04 | Invalid distance/slot/material, restricted items, failed write and uncertainty cannot duplicate reward or publish partial changes | NOT_READY | Integrated provider and lifecycle fault injection |
| NPC-TX-05 | FlameLit and external equipped upgrade scripts cannot invoke unqualified native settlement | NOT_READY | Migrate event legitimacy and remaining script owners before admission |

## Open defects / planned implementation (not new test-ready claims)

| Stable ID | Expected future runtime check | Prior evidence / readiness |
|---|---|---|
| AWAY-01 | Away clears on walk, jump, chat; repeats after idle | Prior FAIL; NOT_READY |
| AWAY-02 | Dead character never auto-sits or becomes Away; production 15-minute timeout after confirmation | UNVERIFIED; NOT_READY |
| CHAT-01 | Whisper online/away/offline/missing-character delivery and correct SYSTEM reply without crash | Prior FAIL / partial unknown; NOT_READY; second authorized test account needed |
| GM-01 | Authorized GM teleport works; normal player denied | Prior FAIL; NOT_READY |
| MOB-01 | Monster movement, visibility, attack distance synchronize | Owner reports invisible damage; NOT_READY |
| NPC-01 | Warehouseman, Storekeeper and other existing NPC interactions work | Prior FAIL; NOT_READY |
| HUD-01 | Main player HP, MP, EXP, Stamina and controls | Prior FAIL; NOT_READY |
| INV-01 | Inventory/equipment, shop transactions and persistence | Not fully integrated; NOT_READY |
| KEY-01 | Enter sends chat, ESC works, shop icon does not crash | Prior FAIL; NOT_READY |

Split these into individual stable subtests when their implementation lands. Preserve the prior failure in history, do not overwrite as PASS.

## Submission history

- Initial register: owner LocalStop 5 PASS / 0 FAIL / 0 UNVERIFIED retained; restart-with-open-client pending. No new manual tests executed here.
- Codex report supplied by owner: Desktop Commander offline, candidate files retrieved, all 25 assertions NOT RUN; local backup/integration/MSBuild/launcher hash/staging/STATUS not performed. No new runtime evidence.

- Follow-up: Ambaroski online; isolated Duplicate Login fixture 25/25 PASS. No production integration or new runtime acceptance. DUP-01 through DUP-06 stay NOT_READY; existing RST-01 remains UNVERIFIED, prior manual evidence retained. Production save/cleanup and response contract must be qualified before deployment.

- Monster broadcast source fix applied locally; 10/10 isolated method checks PASS. MOB-02..04 appended as NOT_READY. RST-01 and existing DUP-01..06 unchanged. No new manual evidence. 5517 reference has AlreadyLoggedIn via MsgTalk LOGIN; 5987 warning and exact Chat wire contract remain UNVERIFIED. Existing duplicate guard unchanged.

- Snapshot transaction source applied locally; 32/32 provider-double fixture assertions PASS. SAVE-01..03 and DUP-07 appended NOT_READY; historical results retained. Prior Monster Broadcast source hash unchanged. No native warning/chat contract promotion, no new runtime acceptance. Production legacy build restriction remains.

- Session cleanup receipt and ingress guard applied; 30/30 isolated assertions PASS, SES-01..04 appended NOT_READY. Prior snapshot and monster source hashes preserved. DUP-07 remains NOT_READY; no successful takeover claim. No new manual QA. Chat, Away, Monster movement, NPC and HUD not changed in this slice.

- Lifecycle fence source integrated; 32/32 isolated checks PASS. SES-05..08 appended NOT_READY. Prior results retained, no manual tests repeated. No takeover, protocol promotion, production build or deployment.

- Native5987 gameplay Chat source adapter applied: pinned static contract evidence PASS, 62/62 isolated codec checks PASS. CHAT-02..08, GM-02..03, AWAY-03 appended NOT_READY. Existing CHAT-01, GM-01 and AWAY-01 remain open. No production MSBuild, deployment or manual QA. Prior source changes retained; duplicate warning and lifecycle takeover remain unverified.

- Away posture/monster visibility source patch applied. Static evidence PASS; isolated 20/20 checks PASS; AWAY-04..05 and MOB-05..07 appended NOT_READY. AWAY-01 and MOB-01 retain earlier failures/owner evidence. Prior Chat, persistence, lifecycle and observer disconnect changes preserved. No production build/deployment/manual QA.

- Native NPC dialog source integrated. Static evidence PASS, 32/32 isolated checks PASS. NPC-02..07 added NOT_READY. Prior NPC-01 failure retained. No full server build, actual scripts executed, deployment or manual QA. Prior chat, lifecycle, snapshot, cleanup, away and monster fixes retained.

- Read-only HUD/ItemInfo evidence saved; HUD-01 and INV-01 remain NOT_READY. No duplicate fixtures or unverified item field changes.

- Inventory/warehouse source integrated: pinned static evidence PASS; 49/49 isolated assertions PASS; INV-02..04 and WH-01..04 appended NOT_READY. Prior failures and manual history retained. No new item mutation admission, full server build, DB writes, deployment or manual QA.

- Item position transaction and capacity/price guards integrated in source; 60/60 isolated assertions PASS; ITEM-TX-01..06 appended NOT_READY. No native mutation dispatch, actual provider or DB test, MSBuild, deployment or manual QA. Prior results retained.

- Native ordered receive, gear load classification and exclusive warehouse mutation candidate applied; 33/33 isolated checks PASS. ITEM-DISP-01..02, ITEM-LOAD-01..02 and WH-05..06 appended NOT_READY. No new inbound mutations enabled, legacy SQL queues unmigrated, no integrated MSBuild/deployment/manual QA. Earlier results retained.

- Native inventory add/remove and GM insert migrated to acknowledged owner-scoped transactions; 30/30 isolated checks PASS. ITEM-PERSIST-01..06 appended NOT_READY. Position/Owner queued writer migration and Native warehouse/gear admission remain incomplete. No production build, live DB changes, deployment or manual QA.

- Warehouse mutation acknowledgment and Native equipped durability persistence source integrated; 29/29 isolated checks PASS, static acknowledgment evidence PASS; WH-07..09 and ITEM-DURA-01..02 appended NOT_READY. No new inbound mutation admission, full server build, live DB changes, deployment or manual QA. Remaining queued writers and trade/shop/equipment integration still incomplete.

- Native equipment transaction integration and caller guards applied; 26/26 isolated checks PASS. EQ-TX-01..06 and TRADE-GUARD-01 added NOT_READY. Native wire mutation admission, full-set swap, server-originated/dead-session mutation boundary, attribute/owner writer migration, Trade/Shop settlement remain incomplete. No full build, live DB writes, deployment or manual QA.

- Atomic Trade settlement candidate and distinct-accept guards source integrated; 37/37 isolated checks PASS; TRADE-TX-01..06 appended NOT_READY. CP queued writer and remaining attribute writers, server-originated equipment mutation, protocol admission and full build remain incomplete. No live DB changes, deployment or manual QA.

- Native currency persistence, read-only login hydration and snapshot compare guard source integrated; 28/28 isolated checks PASS. CUR-01..06 appended NOT_READY. Remaining compound economy/attribute writers and packet admission unchanged. No full build, live DB changes, deployment or manual QA.

- Atomic Shop source integrated; 20/20 targeted provider-double checks PASS, SHOP-TX-01..06 NOT_READY. No build/deployment or native mutation admission; stack compatibility and actual MySQL pending.

- Composition candidate transaction integrated; 16/16 isolated provider-double checks PASS; COMP-TX-01..06 NOT_READY. Native2036 legacy-offset dispatch explicitly rejected. No deployment, full build or native mutation admission.

- Socket/Upgrade/Repair attribute transaction candidate integrated; 24/24 new isolated checks PASS; SOCK-TX-01..03, UP-TX-01..02, REP-TX-01..02, ATTR-TX-01..02 NOT_READY. Native1027 legacy route rejected. Shared transaction changed; runtime gates retained.

- Server Equipment candidate source integrated; 35/35 new isolated checks PASS; SRV-EQ-01..08 NOT_READY. Ground publication is not crash-durable, remaining owner/packet/build gates unchanged.

- Ground escrow candidate integrated; 18/18 new isolated checks PASS; GROUND-TX-01..06 NOT_READY. Schema not applied, automatic recovery and expiration settlement pending. Native1101 remains closed.

- NPC equipped upgrade/Celestial Stone candidate integrated; 18/18 new isolated checks PASS; NPC-TX-01..05 NOT_READY. Known FlameLit and external equipped-write routes fail closed; remaining event/script qualification pending.

## Native5987 DisplayGears — 2026-12-04

- DG-01 NOT_READY: integrated login gear display, all confirmed slots 1–9 and 15–18.
- DG-02 NOT_READY: equip/unequip and atomic alternate swap publication; main-set selector 0 is server policy, verify client behavior.
- DG-03 NOT_READY: disguise overlay, empty slot clearing, accessory handedness, SteedArmor and Crop.
- DG-04 NOT_READY: legacy regression and native transport/framing in actual client; no inbound mutation admission.
- Main HUD: existing initial UpdatePacket snapshot has six fields; full UpdateType receiver mapping and visual verification remain UNVERIFIED.

Source patch 9635041e67e8c0d1f80a23dc1f1bd59e318dd997; fixture f1f7dbe1af5e807db160edc643ab335a8eb1c40d; static receiver evidence daf61ff8163697233c511b9e561164f661071834. 21/21 new isolated fixture checks PASS and static evidence PASS; prior checks not rerun. Full build, live DB and deployment not performed. Native1009/1102/Trade admission retained closed for mutations.

## Native5987 Main HUD — 2026-12-04

Source patch 0b869f4eca88a4fd31989cecc965547cacb5ca0f; fixture 337af2ae4fdeaba4dfff30d8ef31267f2abbe33c; pinned receiver evidence 17d27baef9e1f5265c916b963c117db0ea87010d. Existing 10017 adapter already matches 28-byte stride, UID +8, count +12, entries +16, first value +4 within entry. Newly checked 15 receiver jump-table targets and value-read instructions; 32-bit reads for scalar fields, two DWORDs for EXP. Existing enum and current producers provide semantic names; no claim of independently verified visual semantics for all cases. Existing login snapshot after Recalculate now includes Money, CP, Level, Job, Strength, Agility, Vitality, Spirit, Stats along with previous six fields. No packet-system replacement, no new inbound admission. 19/19 new isolated producer/real encoder assertions PASS; fixture SHA256 A43BC80F833137C672DC50D7222BB71B7C58610644A453170325424117C72FF8; git apply --check and active-source SHA256 verification PASS. Earlier 687 recorded assertions not rerun. No full build/deployment/client execution.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| HUD-01 | Login snapshot refreshes HP, MP, EXP, stamina, Silver, CP, level/job and attributes after equipment calculation | NOT_READY | Actual client visual behavior and login sequencing |
| HUD-02 | Full 64-bit EXP and zero currency/stat point values render correctly | NOT_READY | Client receiver/UI verification |
| HUD-03 | Snapshot does not trigger unintended level/job/currency effects or alter persisted state | NOT_READY | Actual client and integrated acceptance |


## Native5987 Ground recovery and expiration — 2026-12-04

Patch a7e6c00b23ce684364b30d7e888776da9bf03085; fixture 0dcb2ae48c6fd599d42496e74c7a48b9fdec5ab8. GroundItemEscrow remains the sole receipt; original Items UID and attributes are retained. Startup uses paginated receipt reads before listener/world threads; only active plain items, valid static map/cell and known item type/addition are republished. Original Map.Insert erroneously returned true for ground objects without nearby players; fixed the existing branch. Escrow constructor assigns metadata before publication, checks exact cell/map, prevents duplicate receipt UID, skips occupied map object UIDs and checks actual insertion. Dynamic-map and refinery/artifact drops are conservatively rejected; drop and claim also require InnoDB itemrefine and zero refinery fields/no matching itemrefine rows. Actual FullBackup.sql contains legacy Items refinery columns but no CREATE TABLE itemrefine; NH mapping names itemrefine; live schema UNVERIFIED. Startup missing schema disables escrow admission. Floor owner uses existing upgradeable/exclusive boundary after releasing its read lock, UTC expiry and one keyset receipt per pass; removes expired visuals and separately deletes exact expired receipt then plain unowned Items parent in one serializable transaction, with readback/rollback. Rejected/uncertain writes remain for reconciliation or retry; no deletion of owned/restricted/effect-bearing items. Expiration follows original 50-second lifetime, not a new reward/return policy. Invalid or unsupported active receipts are retained; eligible plain receipts can expire even if map unavailable. No runtime DB migration, actual MySQL, live server, or full build. 22/22 NEW isolated provider/domain-double checks PASS with actual staged Map.cs and GroundItem.cs (compile fixture against patched local files, do not distribute duplicate original sources); SHA256 AAB9BCB2E9C048091300BC03BDE8B8B1E73EA8A0C43AE1EFE8B8475DBA31B7B8. Actual startup/floor thread scheduling, affected drop/claim SQL, schema/FK/provider, load, legacy parity, time behavior and cross-client pickup remain NOT_READY. Earlier 706 historical checks not rerun. Existing binaries unchanged.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| GROUND-REC-01 | Restart restores unexpired plain escrow UID and attributes to exact valid static map/cell even without players; no duplicate or map UID collision | NOT_READY | Actual schema, restart and map integration |
| GROUND-REC-02 | Original 50-second expiry atomically removes child receipt and unowned plain parent, including unpublished drops | NOT_READY | Real MySQL, FK, floor and empty-world acceptance |
| GROUND-REC-03 | Missing schema, stale receipt, owned/restricted/effect-bearing item or failed/uncertain transaction cannot erase protected rows | NOT_READY | Provider failure injection, dependent tables, reconciliation |
| GROUND-REC-04 | Expiry, pickup and shutdown serialize correctly; no client ghosts and no excessive world-lock/DB latency | NOT_READY | Integrated concurrency/load; previous GROUND-TX acceptance affected |



## Native5987 original NPC exchange recipes — 2026-12-04

Patch 80d55ffa525beca899ab250db6f6b28d20087413; fixture f5114e30c87bd5ddfcfa7d93ba297fe6971179a8. Existing NPC 2065 (10 same-family gems to next grade; first eligible family), 2071 (DragonBall/scroll to 215/2150 CP), 5004 (meteor/DragonBall/plus-stone packing and all eligible gem families) mutation options now use the existing Player inventory/currency transaction owner. Exact audited script hashes guard the native route; missing/changed/localized variants are rejected rather than falling back to unqualified mutation code. Legacy scripts unchanged. Existing menu execution only for audited read-only options. MaxInventoryWrites 50 supports the original multi-family recipe with at most 40 existing slots and 10 outputs, preserving final capacity 40. All costs and rewards derived server-side; no new economy policy. 27/27 NEW isolated transaction/provider-double and script guard checks PASS, fixture SHA256 24A42F8490E743362F9B9AEF2113C13F7C573168ADBA741E6841A3F9341DD5EA. Patch applied after git apply --check against normalized backup and source hash verification. Game and launcher binaries unchanged. Full handler execution, real itemtype/effects, MySQL, and actual native UI remain unqualified. Static scan of 343 numeric NPC scripts found 50 candidate files containing writer/property references (heuristic, not 50 proven unsafe writers); remaining routes require review. Event legitimacy and reward paths remain unqualified; Native1009/1102 and Trade mutation admission unchanged. Earlier 728 checks not rerun.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| NPC-RECIPE-01 | NPC2065 upgrades exact original same-family quantities and selects first eligible family | NOT_READY | Actual script menu, itemtypes and provider |
| NPC-RECIPE-02 | NPC2071 atomically consumes DragonBall/scroll and grants exact CP; rollback prevents partial credit/debit | NOT_READY | Actual DB, UI, retry and concurrent session acceptance |
| NPC-RECIPE-03 | NPC5004 packs exact original materials and all eligible families atomically within 40 final slots | NOT_READY | Real stack compatibility, itemtypes, DB and UI |
| NPC-RECIPE-04 | Missing/modified scripts, bad option/range, stale currency and failed commits cannot fall through to unsafe native writers | NOT_READY | Integrated handler, live provider and legacy parity |

## Native5987 paid NPC services — 2026-12-04

Patch b938d1160622e861e5d8148196c34840aa7cb9c0; fixture ef8c7137672d206a5c790ee532c746f9452a57c1. Existing CurrencyWrite owner now atomically persists Silver plus exact destination (Map/X/Y/PreviousMap) or level-zero Skills insert for NPC1010/5322/5600, under existing exclusive world and persistence boundaries. Existing ChangeMap owner is reused after durable commit without a second PreviousMap DB write, with map removal/insertion checks; uncertain publication quarantines/disconnects. Exact script SHA256 guards and original strict Money > cost preserved. NPC1010 option 3 is not advertised in the original menu and remains denied; the duplicate option-2 menu links are unchanged. Skills table requires InnoDB and duplicate readback; original backup has only UID PK, not Owner/ID uniqueness, so concurrent legacy/nonparticipating writers remain a real-provider acceptance gate. 30/30 NEW isolated checks PASS with actual extracted currency/service owners, script guard and provider/world-publication doubles; actual ChangeMap/SendSpell/client handler not executed. Fixture SHA256 D91B8BD0ED41BE56A45A9FE3324E98D5550775C2A6D7A2FB85EBA37024FE7331. Source hash verification and git apply --check PASS; prior 755 recorded checks not rerun. No full build, DB writes, deployment or original client execution.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| NPC-SVC-01 | NPC1010 advertised destinations and NPC5322 route commit exact fee and coordinates together; invalid cell or insufficient funds cannot debit | NOT_READY | Real map flags, DB and native UI |
| NPC-SVC-02 | NPC5600 Riding/Spook/War Cry skill and exact Silver debit commit together; no duplicate skill or partial payment | NOT_READY | Skills uniqueness, actual spell table, real provider, SendSpell/UI |
| NPC-SVC-03 | Lost commit/publication, reconnect, concurrent save and shutdown retain durable location/skill/currency consistency | NOT_READY | Integrated world, provider and client relog |
| NPC-SVC-04 | Modified script and unadvertised option rejected; legacy NPC menus and other currency writers unchanged | NOT_READY | Integrated dispatch and legacy parity |

## Native5987 remaining paid travel routes — 2026-12-04

Patch 9077f3ad1a36115345613c16845f0ce23fffb35a; fixture fa0a3ec271155170ab2b2895983af17ed2e37bd4. Expanded the same PaidNpcService/Currency transaction owner to 27 more exact-hash original NPC scripts (37 original travel options), no raw client-supplied fee or destination. One server-owned immutable route factory; actual map/cell checked before debit. Preserved original strict Money > price except NPC43 inclusive threshold and NPC42 free release below PK100, paid above PK100, denied at exactly PK100 as original code (dialog text disagrees; policy not changed). NPC10053 literal 021 is octal 17 in the installed IronPython 2.6.10920.0 assembly (metadata inspection only). Option 255 and unexpected options cannot debit; verified read-only submenu branches retained. Coordinates outside the current map are rejected rather than silently relocated. 140/140 NEW isolated assertions PASS: 37 exact route checks, 37 DB commit/publication-double checks, 54 script hash/mutation checks, 12 edge/failure checks. Prior 785 historical checks not rerun; 925 cumulative. Source hashes and normalized patch applicability verified; fixture SHA256 B6635C08C55F08A1C1ED14E1288DE18426E171FA440F060E6C20C53AAB1131D7. No full build/live DB changes or actual client execution.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| NPC-TRAVEL-01 | All 37 original additional options commit the exact original route and fee before publication | NOT_READY | Actual DMap/record flags, map availability, provider and UI |
| NPC-TRAVEL-02 | Jail visit and release preserve exact balance/PK boundaries, no unauthorized debit or release | NOT_READY | PK100 discrepancy retained pending owner policy; actual NPC placement |
| NPC-TRAVEL-03 | Cancel, invalid/modified script, unknown option, unavailable map or failed DB settlement cannot debit | NOT_READY | Actual native dialog and world integration |


## Native5987 automatic event settlement gates — 2026-12-04

Patch c4dde4275c94ca24f203876e191f79e07183b089; fixture a183529b7312b800db649409f48366b350fbf34c. Existing event owners have no independently qualified legitimate participant/account/session/public-IP contract or durable atomic reward/outcome transaction. A single non-configurable Kernel qualification gate is closed for the current source candidate, including legacy participants in those event owners. CTF, Freeze War winner/participation, Infection and TDM automatic EXP settlement withheld; ArenaQualifier points/wins/losses/rank writes and ranked result announcement withheld; Guild War incumbent ownership/status preserved and round reset scheduled without assigning new winner. Existing cleanup, revival, match close, exit, healing and round reset paths retained. Empty GuildScores and absent CurrentWinner handled. Regular EXP owner unchanged. Existing native FlameLit denial unchanged. This is a deliberate fail-closed source change, NOT completed event reward functionality; no new reward formulas, participant legitimacy policy or parallel system. 11/11 NEW isolated checks PASS with extracted actual changed methods and domain doubles (not live events); prior 925 historical checks not rerun, 936 cumulative. Fixture SHA256 F451C8973A7DA46E8C705C8C2D06A75333CD6D7DFB027A8D36D6BE1EF34EEDEF. Source hash verification and git apply --check PASS; game/launcher binaries unchanged. Real participant legitimacy, atomic reward/outcome persistence, legacy/mixed-client acceptance, replay and cleanup integration remain NOT_READY.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| EVENT-GATE-01 | CTF, Freeze War, Infection and TDM with unqualified participants withhold automatic EXP and still complete cleanup | NOT_READY | Actual scheduler, world, legitimate/test account separation |
| EVENT-GATE-02 | Arena unqualified match does not modify points/wins/losses or announce a ranked result; players exit and heal | NOT_READY | Actual match, DB and client |
| EVENT-GATE-03 | Guild War unqualified/empty round preserves incumbent, no new title/winner, reset succeeds with or without incumbent | NOT_READY | Actual scheduler/world/persistence |
| EVENT-GATE-04 | Legitimate participants and replay-safe atomic settlement qualified before enabling event rewards | NOT_READY | No approved complete legitimacy or settlement owner yet; gate stays closed |


## Native5987 read-only schema qualification — 2026-12-04

Historical recovery snapshot RecoverySnapshot-20261203-160739.sql SHA256 784B9B9FA986195AC8F71446FECCD8B7C5114A30F9B06E356870FAD56E477B5D was inspected read-only on Ambaroski; only structural facts exported, no account/character rows. Items InnoDB; itemrefine MyISAM with unsigned item_id and composite PK(id,item_id); GroundItemEscrow absent; skills InnoDB with no unique (Owner,ID); no relevant FK references in saved SQL. Candidate GroundItemEscrow migration exists but is not applied. This is historical snapshot evidence, not today's live schema. Actual isolated local MySQL service is running; launcher uses local recovery realm and owner-entered credentials. No authorized DB credential is available to the current Desktop Commander process; no login guesses, credential extraction, DDL or runtime data changes attempted. Metadata-only query a1d2db6f1919f84127f881c8b2299c59eebed128; evidence bf792362becce155bcd1b5f03b333147d8a30db1. Live schema verification DEFERRED TO LOCAL EXECUTION with existing authorized account and private password entry. Escrow admission, Skills mixed-owner uniqueness, Native1009/1102 and Trade mutation gates remain closed pending real qualification.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| SCHEMA-01 | Designated isolated schema metadata confirms transactional engines, receipt FK and compatible key/index types | NOT_READY | Historical snapshot fails itemrefine InnoDB/escrow gate; current schema requires read-only verification |
| SCHEMA-02 | Skills Owner/ID uniqueness and all participating writer contracts are qualified | NOT_READY | Historical snapshot lacks unique constraint; no migration approved/performed |

Remaining NPC writers: original 10010 novice pack + travel; 1339/1340/1341 token-consuming travel (unadvertised free option3 must stay denied); 10000/10001/10022/400/4972/8314 class promotion and skill grants/bundles; 5 tutorial sword return; 4610 test reset; other property/dialog/guild/proficiency/quest routes need specific evidence. No claim these are all fully migrated. Native FlameLit already denied; legacy FlameLit and remaining event outcome owners require independent qualification. First next functional slice: token consumption + durable destination using existing InventoryWrite and location settlement; preserve original options/quest constraints and prevent partial debit. No new native mutation admission until gates are met.

## Native5987 atomic NPC token travel — 2026-12-04

Patch a8812601ac68221ef2f17db841f9e253699a3116; self-contained extracted-method fixture c72e49a9aad7680699a675a051264c6bd1f9a618. Exact original scripts 1339/1340/1341 hash-pinned, native option 1 consumes one matching SkyToken 721537 / EarthToken 721538 / SoulToken 721539 and persists exact original destination (1352,27,230 / 1353,27,269 / 1354,6,290) and PreviousMap in the same existing Serializable InventoryWrite transaction. Option 2 uses existing zero-cost location transaction for return to map 1002 (430,378); unadvertised free option 3 and other non-menu options denied. No client-supplied material or destination. Existing session/NPC/range/exclusive world, static map and collision checks reused; database restricts destination transaction to one unrestricted matching token decrement/delete and rejects the token service on currency-only path. Location readback occurs before commit, inventory/world publication after commit via existing ChangeMapCore; indeterminate commit or postcommit publication failure quarantines/disconnects. Legacy path unchanged. 59/59 NEW isolated extracted-method checks using provider/world doubles PASS (BUILD_EXIT=0, TEST_EXIT=0, 9 unused double-field compiler warnings); prior 936 checks not rerun, 995 cumulative. Fixture SHA256 4C3C715FE250ADAFA679B27721D8A6C04664ADA4F9077CC75EB44BB7C6915074; patch SHA256 F24222DCCB9FCEAE520BDF81FD0D6FDB50AADF8B0641E6EBCF5882B35B13F755. Source patch 85 insertions/9 deletions, normalized git apply --check PASS, all three active source hashes verified. Prior local recipe fixture differed from its archived GitHub blob, so exact tested standalone fixture saved instead of an ambiguous delta; both uploaded blobs match local Git hashes. No production MSBuild, real provider/DB changes, deployment, client launch or new mutation admission. Actual native dialog/teleport, item flags/stack and dependent tables, map availability, concurrent legacy writers and integrated runtime remain NOT_READY.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| NPC-TOKEN-01 | Each of the three original NPC routes consumes exactly one matching token and durably records exact destination/PreviousMap before publication | NOT_READY | Exact integrated build, actual itemtypes, maps, native UI, MySQL |
| NPC-TOKEN-02 | Missing/wrong/restricted token, invalid owner/NPC/range/cell, dead/trading or unavailable map rejects without debit | NOT_READY | Actual handler/session and provider |
| NPC-TOKEN-03 | Failed token or location write/readback rolls back both; uncertain commit or publication failure quarantines session and prevents stale save | NOT_READY | Real provider failure injection, reconnect/cleanup |
| NPC-TOKEN-04 | Original free return option 2 works without consuming token/Silver; unadvertised option 3 and altered script rejected | NOT_READY | Native offered-option lifecycle and exact script hashes |
| NPC-TOKEN-05 | Relog/restart, concurrent input/shutdown and RecordDisable PreviousMap preserve committed destination and item state; legacy behavior unchanged | NOT_READY | Integrated concurrency, schema and world publication |

Next exact functional slice: NPC10010 novice pack + destination, using existing InventoryWrite and location owner, preserve original eligibility and guard against partial grant. The historical schema and mutation admission gates remain unchanged. NPC1339/1340/1341 supersede the prior pending token-travel entry in the schema section. Other class promotion/skill grants, tutorial sword, NPC test reset and legitimate event settlement remain pending.

## Native5987 atomic NPC10010 novice pack and travel — 2026-12-04

Patch 72d91d6b326642b0345f742d89baae394d0bc1d4; exact extracted-method fixture e151f05c9ef261a51291632b17f218af3863d969; review-only schema candidate 11f048699ac2d14d954bd6a06306b8370a0ba23f. Original NPC10010 script SHA256 8023F592FAAC65E0F2636C21E34134F3754ECEA8F21B5226BA474B5B040AF9F2: option 1 grants item 727026 with bound=true, then teleports to map 1002 (402,391); no explicit level or durable one-time eligibility condition. Saved historical recovery schema/rows confirm NPC on map 1010, L1NovicePack nonstackable (stack_limit=0, constructor Amount=0), Characters UID primary key and InnoDB. Existing PaidNpcService/InventoryWrite/ChangeMapCore owners reused. Native grant plan requires exactly one bound plain pack and one server-derived destination, same static starter map and existing NPC/session/range/exclusive guards. Existing Serializable inventory transaction locks character owner, checks NovicePackClaimed=0 and no persisted pack in any position, inserts bound pack, verifies bound readback, conditionally changes claim marker to 1 and persists destination/PreviousMap with readback before one commit. Currency-only and token-only routes reject the novice service. Unknown commit/publication quarantines session. Replay prevention is per character, not an account-wide farming rule. The source explicitly denies legacy NPC10010 nonzero options to avoid old nontransactional grant bypass; legacy menu option 0 remains. This is a deliberate temporary compatibility restriction pending qualified legacy settlement. Missing marker, NULL historical eligibility, unexpected state or already claimed rejects. Review-only migration adds nullable column with existing rows NULL then changes default to 0 for newly inserted characters after controlled cutover; imports must preserve known marker or explicitly set NULL. No historical backfill inferred from level, map or current items; no migration applied or live schema verified. Existing character deletion/recreation, imports, other item grant owners and mixed-client paths need integrated qualification. Pack opening/rewards and drop lifecycle not changed; native mutation admission remains closed. 43/43 NEW isolated extracted-method provider/world-double assertions PASS; BUILD_EXIT=0, TEST_EXIT=0; eight unused double-field warnings, no errors; prior 995 checks not rerun, 1038 cumulative. Patch 100 insertions/10 deletions, normalized git apply --check PASS, all three active source hashes verified. Exact uploaded patch/fixture/SQL Git blob identities match local. Fixture SHA256 162FD4BC711E42DD0E19AC17E67A304DA0DB31F428FC6AC05633A5648EFCA14D; patch SHA256 C7B9B430F1230098B8E7371500036C691F54930D197FCDFF76EB7969724B349C; SQL SHA256 C4C71C5947CA4C5BEA2F60DC9924D81973572025A62AF5CB2FD05D40EE9365BD. No production build, DDL/DML, deployment, client execution or runtime activation.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| NPC-PACK-01 | Qualified fresh character receives exactly one bound L1NovicePack and exact original destination/PreviousMap in one durable commit | NOT_READY | Actual itemtype, source NPC, provider, map and integrated client |
| NPC-PACK-02 | Repeat/reconnect after opening or losing pack, unknown or already claimed marker, existing pack, changed script and invalid request cannot grant again | NOT_READY | Real DB and session, character lifecycle and native/legacy handler |
| NPC-PACK-03 | Full inventory, missing itemtype, wrong map/cell, stale owner and transaction failure cannot partially grant or teleport | NOT_READY | Actual map/DB failure injection and native UI |
| NPC-PACK-04 | Unknown commit/rollback or failed publication quarantines; relog reconciles durable item/claim/location without granting again | NOT_READY | Actual provider, restart, concurrent input and shutdown |
| NPC-PACK-05 | Reviewed isolated migration preserves all historical rows as unknown, permits only qualified fresh inserts, preserves claim state across backup/restore, rejects legacy bypass | NOT_READY | Schema migration not applied; review creation/delete/import and mixed-client policy before release |

Next exact functional slice: inspect original class promotion and free skill bundle writers (NPC10000/10001/10022/400/4972/8314), select one verified recipe, reuse existing skill/character transaction owners. Schema/legacy gates remain unchanged; the prior NPC10010 pending entry is superseded for source/fixture only.

## Native5987 atomic class promotion and free skill grants — 2026-12-04

Patch 71d45fd592f5d4be3c02131bca269e87b785dfae; fixture c891cb4ac4656e9df9b6e6a7b7b6ce37b526eba3. Reused existing Currency transaction and character row lock for original NPC10000/10001/10022/400/4972/8314; no new engine or currency charge. Exact scripts hash-pinned. Original promotion thresholds and independent-if multi-rank advancement retained, including Tao 100->101 and subsequent 101/level40 Water/Fire choice. Class/menu eligibility enforced; unadvertised Chain Bolt option27 denied. Original Superior Skills link to option13 retained. Original scripts have no promotion material/item/attribute reward writes, so no new rewards or stats invented. Warrior four-skill and Trojan two-skill bundles remain all-or-nothing (original any-known rejection); existing skill definitions required. Archer Fly rank1 replaces an exact existing rank0 DB row instead of memory-only replacement, or inserts if absent as original script permits; replay never resets existing advanced Fly. Existing character Profession1/Level and exact skill snapshot/readback checked inside Serializable transaction before publication; uncertainty quarantines/disconnects. Read-only menus reuse pinned scripts; Tao choice explicitly generated in existing handler to prevent a mutating script fallback. Native scope only; legacy writers unchanged and mixed-client qualification remains open. Skills table InnoDB required; live schema and unique Owner/ID not qualified. 122/122 NEW isolated extracted-method provider/publication-double assertions PASS, 7 unused double-field compiler warnings. Initial fixture generator alias collision and omitted unused inventory dependencies corrected; byte spell-rank key mismatch corrected in source and fixture before successful compile. Earlier 1038 checks not rerun, 1160 cumulative. Patch applicability and active source hashes verified. Fixture SHA256 BF9D281B07C3E755EC864BFB4DDBEF97AE36537B2D2EB6CC2604739C72DF18D1. No full legacy build, live DB writes, deployment or client execution. Actual Job/SendSpell UI and real provider not tested.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| NPC-CLASS-01 | Original five class promotion chains and Tao branches persist exact Profession1 after level/class checks | NOT_READY | Actual NPC dialog, class semantics, original client and provider |
| NPC-CLASS-02 | Original free skills and warrior/trojan bundles commit all required rows or none, no unexpected item/currency/attribute change | NOT_READY | Real definitions, actual SQL and client skill display |
| NPC-CLASS-03 | Archer Fly rank1 updates exact prior rank0 row or inserts when absent; duplicate/replay cannot reset progress | NOT_READY | Real skill persistence, rank/EXP and legacy writers |
| NPC-CLASS-04 | Invalid class/level/menu, hidden option, changed script, stale DB snapshot and failure reject without partial grant | NOT_READY | Native dispatch, concurrent session and real provider |
| NPC-CLASS-05 | Uncertain commit/publication quarantines; relog reconciles class/skills without partial grants | NOT_READY | Integrated save/relog, shutdown, mixed clients and schema |

## Native5987 NPC5 tutorial sword and NPC4610 test reset gate — 2026-12-04

Patch cd2ad09ad08f72d6f1204b0928639b72104cb67b; fixture 0b9eec69abef8a49be4aebf695e69400c319fbdf. Native NPC5 uses existing InventoryWrite/RunNativeNpcItemMutation to return exactly one 710837 with exact original menu eligibility Level >150. Existing normal EXP cap is 140; normal characters continue to use original shop menu, and the tutorial branch is not advertised at normal levels. No new level threshold or reward invented: original script removes sword but contains no reward write despite its gift dialogue. Success dialogue now accurately acknowledges removal only. Protected/bound/locked/suspicious and equipped items excluded; actual 710837 itemtype/stack and intended tutorial reward remain UNVERIFIED. Native path only; legacy NPC5 unchanged. Original NPC4610 invokes destructive Experience/Level reset without qualified test-account/session/realm identity; early handler denies all options for both Native and legacy, no reset executed or new privilege system introduced. NPC4610 functionality remains gated, not implemented as atomic reset. Prior inventory owner bodies verified unchanged against novice-pack checkpoint. 29/29 NEW isolated provider/domain-double assertions PASS, 8 unused fixture-field warnings; prior 1160 not rerun, 1189 cumulative. Patch check PASS, active source hashes verified; fixture SHA256 386FD2F0CB779C8363511571424F6F2D3E26D2928E9C6037D07B8DC7D323A343. No full server build, real DB writes, runtime activation or deployment. Game/launcher binaries unchanged.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| NPC-SWORD-01 | Normal-level NPC5 retains shop route and does not advertise or admit sword-return option | NOT_READY | Original client/shop and level cap integration |
| NPC-SWORD-02 | Qualified original tutorial interaction consumes exactly one eligible sword atomically without invented reward; rollback preserves item | NOT_READY | Original level/reward discrepancy, itemtype, DB, mixed-client acceptance |
| NPC-SWORD-03 | Invalid option, range, ownership, restricted row and uncertain transaction reject or quarantine | NOT_READY | Actual provider/session and client |
| NPC-RESET-01 | NPC4610 cannot reset ordinary or unqualified characters, including legacy | NOT_READY | Actual dispatcher; test account identity and atomic Level/EXP/attribute reset remain unqualified |

Next exact action: inspect remaining original quest/property/guild/proficiency writers against existing transaction and character owners; preserve prior patches. Prioritize concrete reachable compound writers and close source integration gaps before further runtime admission. NPC4610 reset, event settlement, live schema and integrated game acceptance remain gated.


## Native5987 atomic barber — 2026-12-04

Patch eb33cb812946a9f3710987c52fe6a381d5adcd0d; fixture 35b7be58fbeb3fc0e5a956913f83a8ad77453cc9. NPC10002 exact original script SHA256 BDB1645270215EAE03F7F615BF5B2D67F39652BC6C67CF994F5075DD3AD5F6D7; 51 advertised styles, including repair of advertised option64/style74 (original writer mistakenly used unadvertised 65). Preserve hair color, original free execution (script's tutorial price text conflicts with zero debit), original menu and existing native session/range/exclusive owner. Character Hair CAS and readback in existing Serializable Currency/ClassNpcChange owner; no new currency change, no second queued Hair setter write, publish existing Hair update after commit. Same-style no-op readback; stale/overflow/invalid state rejects; uncertainty quarantines. Native NPC only; other hair/color writers and legacy unchanged. 85/85 new isolated checks PASS, 8 unused fixture-field warnings, no errors; prior 1189 not rerun, 1274 cumulative. Backup Native5987-Barber-20261204, git apply --check and active source hashes verified. Fixture SHA256 23A22A8605AA7E40364F596F3F77F6D0F5198025AA5A262ADCD10DFA98FB2B5B. No full build, live DB changes, deployment or actual client acceptance.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| NPC-BARBER-01 | Original 51 advertised styles preserve hair color and balances; option64 selects 74; 65 rejected | NOT_READY | Actual native menu/packet, asset availability and provider |
| NPC-BARBER-02 | DB compare/readback, rollback and same-style no-op preserve consistent state; uncertain outcome quarantines | NOT_READY | Actual DB, concurrent save and relog |
| NPC-BARBER-03 | Invalid script, option, owner or range cannot mutate Hair | NOT_READY | Integrated native dispatcher |

Historical recovery snapshot confirms proficiency InnoDB without unique Owner/ID, guild/guildattr MyISAM. Guild creation currently creates guild/membership before debit; donation modifies treasury before debit; disband uses independent writes. Real current schema, mixed writers and guild publication owner remain unqualified. No live migration performed.


## Native5987 atomic progress and guild qualification — 2026-12-04

Patch a78e1bd0f4624f862fc3382d6fa29d39f8dc2986; fixture 2b0402b0cf14a9baccc999e8d83850bf6b51c950. Native ProfExp/SkillExp and direct AddProf/AddSkill insert paths use existing persistenceGate and Serializable Currency/ClassNpcChange character lock without changing currency. Compare exact previous level/EXP and owner/id row count; insert or CAS update and readback; publication only after commit. No new progression formulas: original per-step boosts/rates/gems, strict proficiency threshold, inclusive skill threshold, proficiency cap 20, level gate, first-hit level-zero grant, special skill EXP values and map 1039 divisor preserved. Native rejects overflow, signed historical EXP storage limit, invalid/missing skill rank, mismatched keys and memory-only removals; direct duplicate grants rejected instead of overwriting memory while DB ignores them. Indeterminate outcome stops AttackPacket and quarantines the session; no disconnect inside combat world boundary. Integrated quarantine/cleanup and throughput remain unqualified (synchronous DB transaction per changed progress row). Legacy combat progression unchanged. Legacy /prof dictionary typo fixed (Profs, not Skills); direct native /prof and /skill overrides denied pending qualified admin/test settlement. Historical recovery schema proficiency/skills InnoDB without unique Owner/ID; live schema and mixed writers remain unqualified.
Guild creation, disband, Silver/CP donation and combat-funded boost donation denied for Native at existing GuildAttr owners; NPC10003 exact script pinned, mutation options 4/6 denied, read-only original menu retained. Existing native 1107 dispatch denies before legacy parser; no opcode contract inferred. Historical guild/guildattr MyISAM; no atomic guild creation/donation/disband implementation or live migration yet. Legacy guild writers unchanged; mixed-client guild invariants remain unqualified. 47/47 NEW checks PASS (35 progress/provider/domain-double checks plus 12 static gate/script checks), 12 unused fixture-field warnings, no errors. Prior 1274 not rerun, 1321 cumulative. Backup Native5987-ProgressGuild-20261204, normalized git apply --check and source SHA256 verified. Fixture SHA256 B1BD3DDE939E32B08936B44D1799091F9CAFB5F4F79246E171890221159B08F1. No production build, real DB changes or deployment; existing game/launcher unchanged.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| PROGRESS-01 | Weapon proficiency first grant and subsequent EXP/level follow original thresholds, caps and boosts; relog preserves exact state | NOT_READY | Original combat, real provider and UI |
| PROGRESS-02 | Skill progression preserves special EXP/map rules, requires valid spell rank; no cross-table contamination | NOT_READY | Actual definitions, combat, real client |
| PROGRESS-03 | Stale/duplicate/missing row, rollback or indeterminate outcome cannot publish uncommitted progress; quarantine stops attack | NOT_READY | Live provider, session cleanup and mixed writers |
| PROGRESS-04 | Native direct grants insert only; removal and direct override stay closed; legacy /prof updates correct dictionary | NOT_READY | Actual command/item/script paths, test identity |
| PROGRESS-05 | Sustained combat progression preserves latency, world lock ordering and DB capacity | NOT_READY | No live throughput or contention test |
| GUILD-GATE-01 | Native guild creation/disband/donation/boost and 1107 cannot partially mutate guild or currency before qualification | NOT_READY | Actual native dispatcher, owner invocation and legacy interaction |
| GUILD-GATE-02 | Reviewed live guild/guildattr transactional schema, membership/treasury and publication settlement qualify before mutation admission | NOT_READY | Historical MyISAM, no DDL/DML performed |

Next: remaining reachable script helper/quest writers (including novice-pack opening and legacy FlameLit eligibility), then read-only live schema prerequisites and integrated runtime acceptance. No new mutation admission.


## FlameLit legacy eligibility gate — 2026-12-04

Patch 58c18f374da6752584ff5ec43d93f54a98cc161e; fixture 93dd42e0b9d6a73f5c27a7f9418906c5d276c47b. Audited original scripts 4452..4462: initial rune grant, ten sequential rune exchanges and final 1088000 reward require a qualified participant contract and atomic exchange owner. Existing native denial extended to legacy before script dispatch, with no change to unrelated NPCs. All event reward writers in this chain are withheld for both client families until specific eligibility and settlement qualify; no new event rewards or rates. 14/14 NEW isolated predicate/source checks PASS; prior 1321 not rerun, 1335 cumulative. Backup Native5987-FlameLitLegacyGate-20261204; git apply --check and active Npc SHA256 C2F586A257AEFFFBF6295860CFF7FD89247FF56204A72B19888AFDCABE966B8F verified; fixture SHA256 0C584E7D61375258A18719EA7CA80F33641532B0E6508D8C1A58FDB86DD87D9E. Existing binaries unchanged, no legacy scripts executed, no production build/runtime or DB change.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| FLAMELIT-LEGACY-01 | Legacy and native clients cannot grant, exchange or redeem FlameLit runes before qualified settlement | NOT_READY | Actual dispatcher and both clients; no eligibility contract yet |

Remaining script helper audit identified original free teleports (including NPC10 Duelist clear plus travel), PreviousMap return, guild war gate toggles and CTF admission; no claim that these are migrated. Prioritize NPC10 and other verified free travel through existing location owner, with side effects published only after durable commit. Novice-pack opening is a separate item-use compound writer in UseItem.cs (727026 onwards), not completed by the prior pack grant. Original Level25/35 and later packs include Plus Stones (e.g. 727031/727033/727041/727048), conflicting with D-071 event-only supply; do not invent replacement rewards or open Native1009 admission. Original free travel and source qualification may continue; live guild/proficiency/schema and integrated runtime remain gates.


## Native5987 atomic free travel and Guild War gate repair — 2026-12-04

Patch 50f696f3a85d93d092490028406592165e9ffd85; fixture 3822f729a51c9668f3bdcd82e96485b17a62d8f6. Reused PaidNpcService/CommitNativeCurrency and existing NPC session/exclusive world boundary without debit. Exact original fixed routes (NPC10,10054,1338,1342,380,4293,5050,5672,6135 options1/2,6298/6299 exits,7000) plus NPC45/600075 PreviousMap spawn return. Source map placements checked against recovery snapshot; NPC10 static map1000 and original DuelistSession map700 with DynamicID=owner explicitly recognized. Destination must have existing CQMAP and walkable DMap tile; missing/invalid data rejects before DB write. Original RecordDisable semantics retained, dynamic source cannot become recorded previous map; previous-map return rejects missing/unset/nonrecordable spawn. Zero currency permitted, map/X/Y/PreviousMap written/read back through existing transaction, then world publication; NPC10 clears Duelist only after successful commit and publication, with exact owned AI/map reference check. Actual AI lifecycle/disconnect and map assets remain unqualified. 21 original scripts hash-pinned; exact read-only menus only, generic native Teleport/PreviousMap fallback denied. NPC1152 advertised 2000 Virtue Points but no original debit; NPC950 placement not verified in snapshot; poker/VIP entry, guild winner/gate NPC6701/6702 and CTF NPC8588/8589 mutations denied for Native pending qualified eligibility, no invented rules. CTF global EventInProgress insufficient; native generic CanEnterCtf and SetPreviousLocation denied. Legacy travel and CTF admission unchanged. GuildWar.ToggleRightGate corrected to restore RightGateHp rather than LeftGateHp; legacy NPC toggle helpers require nonnull winner, existing rank threshold unchanged. No claim of atomic Guild War settlement or CTF lifecycle. 124/124 new isolated domain/provider, exact-script and source checks PASS, nine unused fixture-field warnings, zero errors. Previous 1335 not rerun, 1459 cumulative. Initial staging duplicate anchor and fixture PowerShell alias collision corrected before compile; backup Native5987-FreeTravel-20261204; git apply --check and active source hashes verified. Fixture SHA256 B8911AA90D3CA7161B3061D82357948B1B13F5EF10945CCC7493B52BAD307DE1. No full build, actual provider, deployment or live DB writes; game/launcher unchanged.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| FREE-TRAVEL-01 | 13 fixed original routes use zero debit and durable position before world publication | NOT_READY | Real destination map data and client teleport; Grotto/other missing CQMAP entries may reject |
| FREE-TRAVEL-02 | NPC10 static and owned dynamic Duelist exit, clear only after successful publication; foreign instance rejected | NOT_READY | Actual AI/map cleanup, rollback/relog |
| FREE-TRAVEL-03 | NPC45/600075 return to recordable PreviousMap original spawn; invalid return denied | NOT_READY | Actual CQMAP, DMap and persistence |
| FREE-TRAVEL-04 | Invalid menu, script, ownership, range, trade/vending, stale DB state or failure cannot publish unauthorized destination | NOT_READY | Integrated dispatcher, real DB and lock ordering |
| FREE-TRAVEL-05 | Unqualified Labyrinth fee, NPC950, poker/VIP entries and generic script fallback remain denied for Native | NOT_READY | Actual UI; fee, placement and entry eligibility unresolved |
| GW-GATE-01 | Right and left gates restore their own HP; winner/rank and native admission remain guarded | NOT_READY | Actual SOB lifecycle, map, event locking and client visuals |
| CTF-ADMISSION-01 | Unqualified native CTF NPC/popup/helper cannot change previous location or admit player | NOT_READY | Actual CTF-specific waiting owner, membership/legitimacy and popup wire contract needed |

Next: audit original novice-pack opening (727026 onward) and inventory/currency compound owner for exact safe non-Plus-Stone stages; preserve bound-item semantics and do not open Native1009. D-071 conflict, guild/event eligibility, live schema and integrated runtime remain gates.


## Native5987 atomic early Novice Pack Opening — 2026-12-04

Patch 48f7fecaa2419cb4c8dd37cbc33efc9d21d5aa63; fixture e8d8a86274673ae132bde0240d1f161e7ff34622. Original UseItem stages 727026..727030 (level 1/5/10/15/20), exact class-specific rewards, original 5000/500/0 Silver, bound flags, stack limits and next-pack IDs. Historical itemtype snapshot confirms nonstackable pack/weapon/arrow/scroll rows and five-unit medicine/buff stacks; no live itemtype qualification. Existing Inventory/Currency owner consumes exact bound UID and grants only validated complete reward plan, checks claimed marker, profession/level, one owned pack across DB positions, currency and item snapshots, readback, commit before publication; same-bound stacks only. Missing marker/schema or stale state denies, uncertain settlement quarantines. No new packet admission: Native1009 remains gated. Stages 727031/727033/727041/727048 contain original Plus Stones; D-071 denies them for both client families before legacy reward execution, no replacement invented. Other higher Native stages denied pending original contract qualification. 130/130 new isolated assertions PASS; eight unused fixture-field warnings, zero errors; prior 1459 not rerun, 1589 cumulative. Fixture simulates provider and domain, not live MySQL or complete game. Backup Native5987-NoviceOpening-20261204; git apply --check PASS. Active SHA256 Database ADD933A07E77E34D6843D1381BB2D01AE26908FDE1F79379DB73CA938E3425D1; Player 8FE4AFF3F4F47034D1D079EEF55E5B4D1BECF1FBB7A3FB461059C19C7B2CFCC1; UseItem 37612587E9E6A1C5B8CC873F56F37D47B6BC813D56F03A16C0505B86500492B9; fixture 92C3880A9851196EDE3AA179CB374FCD0CA3E475A307222D37386D23017729E8. No full build, deployment or live DB writes.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| NOVICE-OPEN-01 | Level 1 class rewards, exact Silver and next pack, single consumption | NOT_READY | Real provider, itemtype and client use admission |
| NOVICE-OPEN-02 | Level 5/10/15/20 exact medicine, buffs and next pack | NOT_READY | Real item metadata and client |
| NOVICE-OPEN-03 | Bound stacks never merge with unbound; capacity and original level eligibility enforced | NOT_READY | Actual inventory serialization |
| NOVICE-OPEN-04 | Missing marker, stale profession/level, duplicate chain, replay, write/readback failure reject; indeterminate settlement quarantines | NOT_READY | Real schema, transaction isolation, FK/lock lifecycle |
| NOVICE-OPEN-05 | D-071 conflict packs denied for both families; remaining higher native packs withheld | NOT_READY | Approved reward contract and native item-use wire admission absent |

Cumulative runtime registry: 221 cases, 14 historical PASS, 1 UNVERIFIED, 206 NOT_READY. Next: audit original higher non-conflicting pack contracts and remaining reachable quest compound helpers, then read-only live schema qualification and integrated acceptance per AGENTS.md. Native1009/1102/Trade, NPC4610, guild/event/CTF admission remain gated.


## Native5987 higher Novice Pack Opening — 2026-12-04

Patch c1c045e461865c32f030b4daa33443c1aec0c79d; fixture 5f28cb9148fd09ed6dd5667ff17d4d92930f2096. Existing NovicePackOpening/Inventory/Currency owner extended to all 16 remaining non-conflicting stages 727032,727034..727040,727042..727047,727049..727050. Original level, inventory count, Silver, class-specific and bound rewards retained. Steed RGB(251,124,0) original SocketProgress 0xFB7C00; level120 bound +2 class armor with required ItemAdditionData. Exact attributes verified in plan and SQL readback; no arbitrary plus/socket grant, no replacement stones, no skipping progression chain. Unknown class-specific reward fails closed. Original explicit balance caps retained for levels55/80. Historical itemtype rows verified; actual live item additions and metadata remain unqualified. 247/247 new isolated assertions PASS, 11 unused fixture-field warnings, zero errors; previous 1589 not rerun, 1836 cumulative. Backup Native5987-NoviceHigher-20261204; git apply --check PASS; active Database SHA256 6973EC5B1571A4CA1975584638949924E30FD198442FC2D8FCEADDA080E72611; Player F3EE89114DA24B19A1F9752B66118D234DD5AC77D28AA4871786D13B3B0A8500; fixture 0C4045AEA2ECB039228BE1D5AFA0D058AAC860A6C864212209FF758348120487. No full build/deployment/live DB changes.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| NOVICE-OPEN-06 | All 16 original higher safe stages grant exact bundles; next-pack chain preserved, terminal L120 has no successor | NOT_READY | Original client and provider |
| NOVICE-OPEN-07 | Original class, level, inventory and balance caps enforced | NOT_READY | Real metadata and mixed-client concurrency |
| NOVICE-OPEN-08 | Steed exact original color and bound +2 armor persisted/read back; unavailable addition rejects | NOT_READY | Actual itemtype/addition data |
| NOVICE-OPEN-09 | Higher reward failures rollback or quarantine without duplicate publication; four D-071 stages still denied | NOT_READY | Actual provider and runtime |

Runtime registry 225 cases (14 historical PASS, 1 UNVERIFIED, 210 NOT_READY). Native1009 admission unchanged. Next: remaining reachable quest compound helpers and read-only live schema qualification within AGENTS.md.


## Native5987 quest/helper qualification — 2026-12-04

Patch 4ca059178576aeb6367f85cc339940f35b9eff74; fixture ab556781f1523d03607d252cd0b69190b95cb0e7. Inspected 343 numeric original NPC scripts for direct/helper mutations, existing pinned dispatch owners and quest packet handling. NPC31 Duelist entry uses uncommitted dynamic map, health/stamina/AI/PK state: native entry withheld at dispatcher and original method, NPC10 exit retained. NPC390 native options0/1 exact read-only original hash-pinned menu; option2 MarriageIcon action withheld without native wire contract. NPC2005 original menu only advertises kill quests/reward/daily cap; no durable start, progress or settlement owner. Native menu withheld and legacy 1134 diagnostic parser excluded from Native before cast; no quest engine invented. NPC123 original Voted() grants EXP before external vote and separate async vote2 writes; no confirmed external receipt, atomic settlement or identity contract. Fixed source gate denies both client families at dispatch, helper and original writer; CanVote returns false, suppresses misleading popup. Generic native item grants/removals and Add/RemoveProf/Skill script helpers withheld; already qualified transaction owners remain, legacy helper behavior unchanged except vote. 31/31 new predicate/hash/source-order assertions PASS, zero warnings/errors; prior 1836 not rerun; 1867 cumulative. Backup Native5987-QuestHelpers-20261204; git apply --check PASS. Active SHA256 Database ECF75011D4D835FC4E3BB51313CDC45847D3C409D19726FD98FAF6C37941D0DB; Player 910C9E0BC0EC7B1825FB2B4AF7A21B1369EE06612A755C917618DF6410F6EA3D; Npc D36ED5C57C2B5C1A6A1EC34FCFF4950175F53D676033624BA33E19FF6968A3D6; PacketHandler 8031E28966D81D0D69B52D1DFA89D8D56A50C5AD4E613D76FB5086009DE198C7; fixture C330F09A1289FA68C794005DB2977D29D81372BC4BFB518192C3F5E832CE532D. No full build, deployment, actual script execution, or live DB mutation. This is a bounded audit of known original scripts, not a general IronPython sandbox qualification.

Read-only schema preflight: MySQL84 service Running, installed official mysql.exe present, recovery config matches dedicated loopback account/schema but password placeholder, no current process credential environment or configured MySQL login path found. AGENTS.md private credential entry requirement retained. No authentication attempted, no password rotation. Prepared metadata-only TLS audit SQL 03f85b455e80fc49290a5b3b48ffcc5b06c04d87 (local SHA256 2C5909CB183B072AD38F27EA6A4CF23C5A2FC95142CF82CA4BB08FF93D8A9617). Historical recovery snapshot: Characters/Items/Skills/Proficiency InnoDB; itemrefine/Guild/GuildAttr MyISAM; NovicePackClaimed and GroundItemEscrow absent; skills/proficiency PK UID only. Existing ItemAdditionRepository normalizes armor type/10*10; six historical +2 addition rows each present exactly once. These are historical, not live claims. Live audit DEFERRED TO LOCAL EXECUTION (private password prompt), no schema migration approved. No enabling of Native1009/1102/Trade, guild settlement, CTF, NPC4610 or automatic event rewards.

| Stable ID | Expected outcome | Runtime result | Notes |
|---|---|---|---|
| QUEST-HELPER-01 | Native NPC31 menu read-only; dynamic entry cannot mutate state; NPC10 exit remains available | NOT_READY | Atomic dynamic entry and lifecycle owner needed |
| QUEST-HELPER-02 | NPC2005 and native 1134 cannot advertise/dispatch unqualified quest progression | NOT_READY | Original quest state/packet/reward contract absent |
| QUEST-HELPER-03 | NPC390 native menu 0/1 only; unsupported marriage action withheld | NOT_READY | Native wire contract needed |
| QUEST-HELPER-04 | Both families cannot grant vote EXP without verified receipt; popup suppressed | NOT_READY | External receipt and atomic settlement needed |
| QUEST-HELPER-05 | Generic native script mutation helpers cannot bypass qualified owners | NOT_READY | Integrated dispatcher and original menu regression |
| SCHEMA-LIVE-01 | Dedicated TLS recovery account returns actual engine, column/index/FK and static catalog metadata; no writes | PASS | Owner CLI exit 0; live audit verified by Desktop Commander 2026-12-04; prerequisites below remain unmet |

Runtime registry 231 cases (14 historical PASS, 1 UNVERIFIED, 216 NOT_READY). Next: run the prepared read-only audit in the existing isolated recovery realm using the owner-entered private password, verify sanitized output, then qualify only evidenced schema/runtime blockers under AGENTS.md.


### SCHEMA-LIVE-01 authentication prerequisite — 2026-12-04

Owner's local TLS-required CLI attempts returned MySQL ERROR 1045 (28000), access denied for the dedicated recovery identity from localhost. Desktop Commander confirmed LiveSchemaAudit.tsv is 0 bytes; no schema audit results. Historical snapshot receipt (2026-12-03) records backup exit 0, 42 tables, 19 routines, completion marker true; quiescence and restore not independently verified. Authentication prerequisite FAILED; schema test remains NOT_READY, actual schema UNVERIFIED. No further login attempts by assistant, credential retrieval, password change, grant changes, DDL/DML, or runtime activation. Next: authorized local administrator read-only inspection of the dedicated account's Host, plugin, lock/expiry and TLS policy; credential repair only with explicit scope, then retry existing read-only audit. All existing mutation gates and QA counts unchanged (231 total: 14 historical PASS, 1 UNVERIFIED, 216 NOT_READY); 1867 isolated assertions not rerun.

### SCHEMA-LIVE-01 actual live metadata — 2026-12-04

Owner root screenshot confirmed existing recovery account at 127.0.0.1, caching_sha2_password, unlocked, unexpired, TLS required (ANY); subsequent dedicated account audit exited 0. Desktop Commander verified LiveSchemaAudit.tsv (12032 bytes, SHA256 2CBA27A574E38757CAB0A1539BB7C1E84AA6F0B7A2520A6F30BBC5BE86E3EFF0). MySQL 8.4.13; expected_schema=1, expected_identity=1, no_active_roles=1; TLS_AES_128_GCM_SHA256. All 66 queried itemtype IDs present once (25 novice packs + 41 catalog IDs); all six normalized +2 armor additions present once. Characters/Items/Skills/Proficiency/Events/EventSpawns/NPCs/Vote2 InnoDB; itemrefine/Guild/GuildAttr and static catalog tables MyISAM. NovicePackClaimed absent (0); GroundItemEscrow absent; escrow InnoDB count 1/3; guild InnoDB count 1/3. Skills and Proficiency have UID-only primary keys, no unique Owner/ID pair; no FK relationships in audited listed constraints. Items.UID signed INT, itemrefine.item_id unsigned INT. No migration or gameplay activation. PASS applies to metadata acquisition only, not schema readiness, network isolation, provider behavior or any gameplay case. Prior authentication failure preserved as history. Current QA counts: 231 total (14 historical PASS + 1 newly verified metadata PASS, 1 UNVERIFIED, 215 NOT_READY). 1867 isolated checks not rerun. Existing review-only NovicePackClaim.review.sql SHA256 C4C71C5947CA4C5BEA2F60DC9924D81973572025A62AF5CB2FD05D40EE9365BD and GroundItemEscrow.sql SHA256 CBB5B25E88F46D06A658ADF08BBE29901C7DF6D6E70F407136B0551BEBA141C7 inspected, not executed. Next: qualify character create/delete/recreate/import lifecycle and prepare controlled isolated NovicePackClaimed cutover with fresh backup and explicit migration approval. D-071, guild, NPC4610, CTF, event, Native1009/1102 and Trade gates unchanged.
