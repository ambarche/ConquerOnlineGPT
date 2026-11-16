# Conquer Online — Classic Evolution

Ова е чиста, модуларна C# основа за **Classic 5165 gameplay** и планиран
**5065-style Old Jump**. Клиентската верзија не е заклучена: 5165 и 5518 се
кандидати, но ниту една сè уште не е избрана или потврдена со реален клиент.

Главното јадро е нашата свежа имплементација. Старите source-ови се статички
анализирани и се користат како тесни архитектурни/protocol референци; нивните
EXE/DLL датотеки и legacy solutions не се стартувани.

## Што постои сега

- `ClassicEvolution.Core`: gameplay профил и строга конфигурација.
- `ClassicEvolution.Gameplay`: шест класи, Taoist избор, Reborn правила,
  Plus/Minus, VIP/Auto Hunt eligibility и potency граница.
- `ClassicEvolution.AntiCheat`: policy state-machine за warning/block/recheck/ban.
- `ClassicEvolution.Transport`: bounded async receive/send pump со partial-I/O,
  ownership и fault-closed правила, плус real loopback-tested connected Socket
  adapter, независен од конкретен Conquer protocol.
- `ClassicEvolution.Handoff`: in-memory, еднократни и истекувачки auth→game
  tickets со криптографски token generator.
- `ClassicEvolution.Authentication`: protocol-neutral account/password/audit
  contracts, uniform credential failure и безбедно издавање handoff ticket.
- `ClassicEvolution.Protocol5165`: офлајн кандидатски frame decoder.
- `ClassicEvolution.Server`: офлајн bootstrap и дијагностички CLI.

Последната целосна проверка има **167 поминати тестови**, 0 неуспешни, и
**17 поминати CLI проверки**. Тоа не значи дека веќе има playable server:
TCP listener, client login/crypto, database, map entry, Auto Hunt loop, Old Jump,
detector и реален клиент остануваат за следните контролирани фази.

Главни документи:

- [Договорени правила](docs/PROJECT_SPEC.md)
- [Одлуки и отворени избори](docs/DECISIONS.md)
- [Вистински source inventory](docs/SOURCE_INVENTORY.md)
- [Тековен технички статус](docs/STATUS.md)
- [Архитектура](docs/ARCHITECTURE.md)
- [Evolution Stages](docs/EVOLUTION_STAGES.md)
- [Event backlog](docs/EVENT_IDEA_BACKLOG.md)
- [Economy design](docs/ECONOMY_DESIGN.md)
- [Roadmap](docs/ROADMAP.md)
- [Source аудит](docs/SOURCE_AUDIT.md)
- [План за client/adapter валидација](docs/VALIDATION_5165.md)
- [Client compatibility matrix](docs/CLIENT_COMPATIBILITY_MATRIX.md)
- [Admin command architecture](docs/ADMIN_CONTROL_SYSTEM.md)
- [RBAC permissions](docs/RBAC_PERMISSIONS.md)
- [Game configuration](docs/GAME_CONFIGURATION.md)
- [GMTest/Main realm isolation](docs/REALM_ENVIRONMENTS.md)
- [Server logging](docs/SERVER_LOGGING.md)
- [Security architecture](docs/SECURITY_ARCHITECTURE.md)
- [Prioritized implementation backlog](docs/IMPLEMENTATION_BACKLOG.md)
- [Трајни инструкции](AGENTS.md)

## Репродукција на свежиот код

Проектот е заклучен на Microsoft .NET SDK 10.0.404. На Windows 11 или Linux:

```powershell
dotnet restore ClassicEvolution.sln --locked-mode
dotnet build ClassicEvolution.sln -c Release --no-restore
dotnet test ClassicEvolution.sln -c Release --no-build --no-restore
dotnet run --project src/ClassicEvolution.Server -c Release --no-build -- --check-config config/server.json
dotnet run --project src/ClassicEvolution.Server -c Release --no-build -- --show-rules
```

Овие команди се за репродукција; корисникот не мора да знае C# или сам да ги
извршува. Асистентот го води развојот и тестирањето. Ниту една Windows 11 или
client compatibility проверка не се смета за помината додека навистина не се
изврши и документира.
