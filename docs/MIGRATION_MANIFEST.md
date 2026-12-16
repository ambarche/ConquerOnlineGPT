# CP03 cumulative Albetros migration manifest (2026-12-15)
All paths relative to D:\CQ GPT\Albetros-Validation unless noted. Source inventory, not fresh acceptance.
## Selected cumulative build
- SessionIntegration-20261209/Game.rsp + Login.rsp: existing cumulative compile inputs; SessionBuildInputs.json records 196 input slots, 156 source slots, 195 historical verified pins and five merged sources.
- Response path occurrences: ManagedLegacyIntegration-Checkpoint02-20261206 (186), SessionIntegration-20261209 (8), Native5987-CumulativeSourceReview-20261207 (4); not unique files.
- Managed legacy source/candidate supplies Core, Encryption, DMapLoader, native CAST cipher, Native5987Frames/Session/Settings.
- Native5987-CumulativeSourceReview-20261207/after supplies Attack Handler, Map, Monster, Player.
- MergedSource supplies Game Kernel/UserManager/PacketHandler and Login Player/LoginServer; SessionRegistryRegression and LoginReceiveCleanup overlays.
- Existing compiler: F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe. Game receipt 0 errors/4 warnings; Login 0/0; both hashes match today.
## Subsystem provenance (candidate owners; integration UNVERIFIED)
- Login/transport: P0-Native5987Auth, P0-Native5987Frames, P0-Native5987-GameDH, LoginHardening, ManagedCrypto.
- Character/state: CharacterCreation-Stage; Native5987-CharacterLifecycle, AttributeTransaction, AccountPersistence, CurrencyPersistence, SnapshotTransaction, UidMigration, LifecycleFence.
- Inventory/equipment: Native5987-InventoryPersistence, InventoryWarehouse, ItemDispatch, ItemTransaction, EquipmentTransaction, ServerEquipment, DisplayGears, MainHud, WarehouseAck.
- Combat: Native5987-AwayMonster, MonsterBroadcast, Interact1022CombinedReview; cumulative ordered patches 01 CombatDiagnostic, 02 DiagnosticLifecycle, 03 Interact1022Combined.
- Respawn/visibility: cumulative 05 Mob07Respawn, 06 Mob07Visibility.
- Chat/input: Native5987-ChatCodec, Chat06ReplyReview, Chat01OnlineDeliveryReview, Key01InputReview/MfcMapping; cumulative 04 Chat06 and 09 Chat01; keyboard fix UNVERIFIED.
- NPC/quests/travel: Native5987-NpcDialog, NpcRecipes, NpcServices, NpcTransactions, NpcTravel, FreeTravel, TokenTravel, QuestHelpers, NoviceOpening/Pack/Higher, TutorialSword, Barber, ClassPromotion; cumulative 07 Npc01Visibility, 08 Npc01Dialog.
- Economy: Native5987-AtomicShop, CompositionTransaction, GroundEscrow, GroundRecovery, TradeSettlement.
- Social/progression/events: Native5987-ProgressGuild, EventGates, FlameLitLegacyGate; exact uncovered handlers require comparison.
- Maps/spells: SessionIntegration-20261209/WORLD-INTEGRATION-01, SPELLTABLE-01, SpellPowerContract.review.md, Audit-SpellPower.sql.
- Admin/security: GM-INTEGRATION-01, Native5987-GmPrerequisite, NativeDuplicateGate, SessionLifecycle-Stage, SocketCleanup-Stage, PlayerAccount/SimplePlayerAccount.
## Dependency/deployment closure
- References: Albetros.Core/Encryption, BenchmarkTool, BouncyCastle.Cryptography, DMapLoader, Iesi.Collections, IronPython, Microsoft.Scripting, MySql.Data, MySqlHandler, NHibernate, framework libraries; Login also references Game.
- DB: Albetros1.1 source/sql and Native5987-SchemaQualification. Backup before schema changes; isolated schema only.
- SessionRegressionAcceptance: historical exact-build synthetic PASS; TransactionalAcceptance: 20 dedicated-DB assertions PASS. Neither proves native client acceptance.
- LauncherCandidate/Build: current launcher hash matches receipt; EndpointMissing=true, Run=false, Deployment=false.
- 2026-12-15: 195/195 existing input hashes match; generated Game reference matches build receipt. Stage-Cp03AssemblyClosure.ps1 PASS: 60 assembly mappings, 57 newly copied, 18 direct non-framework references; three rollback hashes match.
- BenchmarkTool.dll was missing from prior review; staged from exact compiler pin. Runtime files stage PASS: 1094 data files, 8 configurations, 2 native map hashes; generated dedicated schema config with no credentials.
- Existing launcher still targets original runtime and recovery DB; adapt to Candidate paths and dedicated schema/user. PORT-02 SQL seed safety UNVERIFIED; no import. Rights/runtime/dynamic binding remain UNVERIFIED.
- Completeness of each package against exact cumulative source UNVERIFIED; listed directories are leads, not proof of integration.

- CP03 v3: Build-Cp03WorldOverlay.ps1 verifies 195 original input pins and restores SPELLTABLE-01 SpellDatabase/Attack Handler plus WORLD-INTEGRATION-01 monster-loader method only; builds Game/Login with generated handler pin. Guard fixture 11/11 and spell fixture 18/18 PASS; live v3 UNVERIFIED.
