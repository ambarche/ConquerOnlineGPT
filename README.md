# Conquer Online — Classic Evolution

Ова е чиста, модуларна C# основа за **Classic 5165 gameplay** и планиран
**5065-style Old Jump**. Fresh modular core е потврденото главно јадро. Клиент
5517 е примарен практичен кандидат, а изменетиот 5987 е резерва; конечниот клиент
останува отворен и ниту еден не е потврден со реален handshake.

Главното јадро е нашата свежа имплементација. Старите source-ови се статички
анализирани и се користат како тесни архитектурни/protocol референци; нивните
EXE/DLL датотеки и legacy solutions не се стартувани.

## Што постои сега

- `ClassicEvolution.Core`: gameplay профил и строга конфигурација.
- `ClassicEvolution.Gameplay`: шест класи, Taoist избор, Reborn правила,
  Plus/Minus, VIP/Auto Hunt eligibility и potency граница.
- `ClassicEvolution.AntiCheat`: policy state-machine за warning/block/recheck/ban.
- `ClassicEvolution.Transport`: bounded async receive/send pump со partial-I/O,
  connected Socket и real TCP listener/session supervisor со deadlines, global/
  per-IP limits, byte budgets, overload rejection и graceful shutdown.
- `ClassicEvolution.Handoff`: in-memory, еднократни и истекувачки auth→game
  tickets со криптографски token generator.
- `ClassicEvolution.Authentication`: protocol-neutral account/password/audit
  contracts, uniform credential failure и безбедно издавање handoff ticket.
- `ClassicEvolution.Operations`: строг GMTest descriptor, secret references,
  realm-scoped RBAC, admin audit и versioned configuration foundation.
- `ClassicEvolution.Protocol5165`: офлајн кандидатски frame decoder.
- `ClassicEvolution.Protocol5517`: evidence-bounded 1059 seed, decrypted 1052
  shape и sanitized observation handler; не е login adapter.
- `ClassicEvolution.GMTest`: loopback-only seed-observation host; не е
  provisioned realm и не прави authentication.
- `ClassicEvolution.Server`: офлајн bootstrap и дијагностички CLI.

Последната целосна проверка има **214 поминати тестови**, 0 неуспешни/
прескокнати, во solution со **20 проекти**. Постарите 17 CLI проверки
остануваат забележани, но не беа повторени бидејќи Server CLI не се смени.
Тоа не значи дека веќе има playable server:
5517 client login/crypto adapter, database, character/world entry, Auto Hunt loop,
Old Jump, detector и реален client handshake не постојат. Сите нови
имплементации се PARKED до посебно одобрување.

Главни документи:

- [Договорени правила](docs/PROJECT_SPEC.md)
- [Одлуки и отворени избори](docs/DECISIONS.md)
- [Вистински source inventory](docs/SOURCE_INVENTORY.md)
- [Тековен технички статус](docs/STATUS.md)
- [Прецизна project-audit матрица](docs/PROJECT_AUDIT_MATRIX.md)
- [Архитектура](docs/ARCHITECTURE.md)
- [Class/combat/hunting balance](docs/GAMEPLAY_BALANCE.md)
- [Event integrity, bug reports и suggestions](docs/COMMUNITY_GOVERNANCE.md)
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
- [Phase 5 result](docs/PHASE_5.md)
- [5517 static protocol research](docs/audit/CLIENT_5517_PROTOCOL_RESEARCH.md)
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
