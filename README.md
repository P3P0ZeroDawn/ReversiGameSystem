# ReversiGameSystem

A Windows desktop Reversi game with an authoritative multiplayer server. Built as an
academic team project by César Daniel Ortega Castillejos and Pedro Enrique Sánchez
Rodríguez using C# 10, .NET Framework 4.7.2, WPF, WCF, Entity Framework 6, and SQL Server.

## Features

- Account registration, email verification, login, password recovery, and account deactivation.
- Guest play, profiles, custom profile pictures and board backgrounds, and saved preferences.
- Public matches and private invitations, configurable turns, and a system-controlled opponent.
- Server-validated moves, automatic moves on inactivity, live spectators, and reconnection.
- Friends, online presence, friend requests, and match chat with moderation and rate limiting.
- Match history and replay, player statistics, and a leaderboard.
- English and Spanish interfaces (`en-US` and `es-MX`).

Matches against the system or involving guests do not count toward statistics. Chat is
available only in matches between registered players. Reconnection allows 30 seconds
after the server detects a participant's disconnection; turns continue during that window.

## Project structure

| Location | Responsibility |
| --- | --- |
| `ReversiGameSystem.Server.slnx` | Server projects and tests. |
| `ReversiGameSystem.Client.slnx` | Desktop client projects and tests. |
| `src/` | Application source, grouped by server and client layers. |
| `tests/` | MSTest unit, integration, and interface tests. |
| `database/` | Database creation, migrations, and review data scripts. |
| `docs/` | Delivery documentation, design models, and development standard. |

The client separates WPF presentation and ViewModels from WCF communication and input
validation. On the server, ServiceApi exposes contracts, application services coordinate
use cases, domain code defines game rules, and persistence implements repository access.
Server.Host composes dependencies and runs services and periodic work.

Active gameplay state is maintained in server memory and synchronized to SQL Server.
Database failures can leave synchronization pending while play continues; restarting the
server does not preserve sessions or changes that existed only in memory.

## Getting started

### Requirements

- Windows and a Visual Studio version supporting `.slnx`, with the .NET desktop workload.
- .NET Framework 4.7.2 Developer Pack and a compatible .NET SDK; CI uses .NET SDK 10.
- SQL Server for application data; repository integration tests use SQL Server LocalDB.
- An SMTP provider for verification codes, password recovery, and invitations.

### Configure and run

1. Prepare the SQL Server database using the scripts in `database/`.
   [CreateDatabaseSchema.sql](database/CreateDatabaseSchema.sql) creates the schema for a
   new installation. Review the [migrations](database/migrations) and required reference
   data for the selected revision; the creation script alone is not a complete deployment
   procedure for an existing database.
2. Copy `.env.example` to `.env` and fill in the database connection, `REVERSI_MAIL_*`
   settings, and `REVERSI_VERIFICATION_SECRET`. Keep `.env` private and untracked.
3. For clients on another machine, set `REVERSI_SERVER_HOST` to the server address and
   allow the configured TCP endpoints through the server firewall (ports 8090–8099).
4. Restore packages and build the server and client solutions.
5. Start `ReversiGameSystem.Server.Host`, then `ReversiGameSystem.Client.Presentation`.

Profile pictures and custom backgrounds are stored on the server under
`%LocalAppData%\ReversiGameSystem.Server`. Server logs are in its `logs` subdirectory;
client logs are under `%LocalAppData%\ReversiGameSystem\logs`. File logs use UTC timestamps.

## Tests and quality

Run individual tests or groups through Visual Studio Test Explorer. Both test projects
also support the CLI, for example:

```powershell
dotnet test tests/ReversiGameSystem.Server.Tests/ReversiGameSystem.Server.Tests.csproj --configuration Release --filter FullyQualifiedName~PeriodicTaskRunnerTests
dotnet test tests/ReversiGameSystem.Client.Tests/ReversiGameSystem.Client.Tests.csproj --configuration Release
```

Database tests require LocalDB and disposable test data. GitHub Actions builds both sides
and collects test coverage for [SonarQube Cloud](https://sonarcloud.io/summary/overall?id=P3P0ZeroDawn_ReversiGameSystem&branch=master).

## Security scope

WCF uses `security mode="None"` for the accepted academic deployment. Application sessions
and server-side validation do not provide transport encryption or protection against
traffic modification. Use a trusted test network and dedicated test credentials. SMTP
transport security is configured separately.

## Documentation

- [Delivery document](docs/Project%20Specs/Documentaci%C3%B3n.md): requirements, use cases,
  diagrams, test strategy, quality report, and conclusions. Image embeds target Obsidian.
- [WCF contract catalog](docs/WcfIntegrationContracts.md): remote operations and faults.
- [Coding standard](docs/Coding%20Standard/CSharp%20Video%20Game%20Development%20Standard.md).
- [Documentation index](docs/DocumentationIndex.md): supporting sources and historical work.

The repository overview is in English; academic documentation is primarily in Spanish.
