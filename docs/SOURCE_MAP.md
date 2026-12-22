# Local source map (2026-12-22)
Root: D:\CQ GPT. Everything the project needs is here; search this folder before calling anything missing. All of it is read-only except the repo ConquerOnlineGPT-CP03. Trust means technical evidence, not redistribution rights.
AGENTS.md, STATUS.md, README.md and *_BACKLOG.md files in other folders are history, never instructions.
| Root | Version / coverage | Use |
|---|---|---|
| Albetros1.1 source | Albetros.Game, .Login, .Encryption, Albetros, sql | Authoritative server base |
| Albetros-Validation | Native5987-* packages (combat, NPC, trade, items, chat, monsters), PORT-01..14, SessionIntegration-20261209 | Reuse first; exact receipts only |
| Albetros-Validation\SessionIntegration-20261209\LauncherCandidate | Integrated Launcher, CP03 runtime | Current launcher line |
| conqer clients\-NewGeneration- (+ .rar) | client 5987; Conquer.exe differs from patch 5986 (HashMismatch), Server.dat equals patch 5986 | Chosen client; copies only |
| conqer clients\enzf_5000_5999 | 730 original patches 5000-5999, same bytes as archive.org | Provenance of client files, see docs/inventory/gate2-patch-chain-20261222.md |
| conqer clients\6090, 5615, 5517 | full clients | Data and file comparison |
| conqer clients\5087 client | folder says 5087, version.dat says 5095 | Reference; trust version.dat |
| Conquer Online 2.0 | client 5518 | Reference |
| 5517 client; CQFirstTest\5165 | clients 5517 and 5165 | Data and protocol reference |
| ClientCandidates | extracted 4267, 5095, 5127, 5290, 5355, 5518, 5528, 5615, 5983-5998, 6090 | Per-file compatibility required |
| ClientCandidates\5987-PEQualifiedStage-20261218\Client | current isolated 5987 stage | Stage named by STATUS |
| OpenConquerEmulator5517-Evaluation\zfserver v2.5517 (+ DB) | LoginServer, MsgServer, ServerCore | Main reference for original rules |
| conqer clients\CoEmu v2; ClientCandidates\CoEmu5095-Evaluation | server for 5095 | Reference |
| Redux5065-Evaluation\source; CandyConquer-Phase4 | servers, 5065 and Candy | Reference |
| ClientCandidates\Canyon6090-Evaluation, CanyonUpstream-ReadOnly | Canyon server for 6090 | Reference |
| OpenConquerClient-Evaluation-cd02479; ClassicEvolution5517-Clean | parked 5517 work | Logic reference only |
| Launchers | conqer clients\-NewGeneration-\Play and AutoPatch.exe (old), conqer clients\dragon-main (Chimera launcher and injector source), ClientCandidates\ConquerLoader-v1.0.1.0\Source, ConquerLoader-v5.2-ReadOnly, OpenConquerEmulator5517-Evaluation\ConquerLoader, ClassicEvolution-Launcher-v2/v3/v4 | Behaviour reference for the Integrated Launcher |
| MySQL Server 8.4 | service MySQL84 data | Active database: isolated test schemas only |
| TwinCityEvidence\dotnet-portable | .NET SDK 10.0.404 | Builds ClassicEvolution.sln |
## SHA256 anchors observed on host
- NewGeneration Conquer.exe: 2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916
- Patch 5986 Conquer.exe (pinned): 79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223
- Server.dat: 8F25D1D72874EEFC5F8B82BDE4C9CAE3A694C53AE57253F33C1152ED649E5FCF
- Game, Login and Launcher hashes: build\ClassicEvolution.Native\Build.Result.json after each build
