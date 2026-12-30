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

For a fresh installation, run from a cloned repository:

```powershell
powershell.exe -NoProfile -File .\scripts\Initialize-Reversi.ps1
```

The interactive installer restores and builds both solutions, asks for SQL Server,
new database and application login names, a login password, the game server host,
and SMTP settings. It generates the verification secret and executes
[CreateDatabaseSchema.sql](database/CreateDatabaseSchema.sql). Your Windows identity
must have permission to create databases and logins on the selected SQL Server instance,
which must already support mixed authentication. SQL Server and build prerequisites
are not installed by this script. SMTP delivery must be checked with a real registration.

Existing database/login names and configuration files are rejected, never overwritten.
To test alongside an existing installation, use a separate checkout and choose distinct
database and login names on the same SQL Server instance. A new instance is unnecessary.
An installation failure after database creation can leave the new database in place;
inspect that installation before retrying. The installer does not delete databases.

Templates are provided in `.env.server.example` and `.env.client.example`.
Configuration is written to private, Git-ignored `.env.server` and `.env.client` files
in the checkout. Server credentials remain in `.env.server`; the client file contains
only `REVERSI_SERVER_HOST`. The legacy `.env` is no longer loaded. Existing installations
must move server settings to `.env.server` and put the host in `.env.client` manually.
Environment variables take precedence over these files. Never distribute the server
configuration with a client. File permissions allow the installing user, SYSTEM and
administrators; separate Windows identities require explicit access configuration.

Start `src/ReversiGameSystem.Server.Host/bin/Release/net472/ReversiGameSystem.Server.Host.exe`,
then `src/ReversiGameSystem.Client.Presentation/bin/Release/net472/ReversiGameSystem.Client.Presentation.exe`.
Both can also be started from Visual Studio. For remote clients, configure their server
host. Choose LAN access in the installer to configure the server firewall automatically;
this requires running PowerShell as administrator. The installer creates or updates only
its `ReversiGameSystem.Server.Lan` rule, restricted to the Release server executable,
TCP ports read from the WCF configuration (currently 8090–8099), local-subnet clients,
and Private/Domain profiles. Local-only setup does not change the firewall. Public network
profiles and unrelated rules are not modified; explicit block rules or organizational
policies can still prevent connections. Moving the executable requires updating the rule.

Profile pictures and custom backgrounds are stored on the server under
`%LocalAppData%\ReversiGameSystem.Server`. Server logs are in its `logs` subdirectory;
client logs are under `%LocalAppData%\ReversiGameSystem\logs`. File logs display local timestamps with the time-zone name; stored data and calculations use UTC.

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
