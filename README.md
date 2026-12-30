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

### Create a fresh installation

1. Install the requirements above. Enable **SQL Server and Windows Authentication mode**
   (mixed authentication) on the SQL Server instance and restart its service if changed.
   The installer connects using your Windows identity; that identity must be authorized
   to create databases and SQL logins. LocalDB is for automated tests, not this interactive
   SQL-authentication installation.
2. Clone this repository and open PowerShell in its root directory. For a test alongside
   an existing installation, use a separate checkout. No new SQL Server instance is needed.
   The checkout must not contain `.env.server` or `.env.client` before installation.
3. If you will enable LAN play, open PowerShell **as administrator** using the same Windows
   account. Then execute:

   ```powershell
   powershell.exe -NoProfile -File .\scripts\Initialize-Reversi.ps1
   ```

4. Answer the prompts. The following example creates a disposable installation:

   | Prompt | Example / required value |
   | --- | --- |
   | Allow players from this local network? | `N` for this computer only; `Y` to configure LAN firewall access. |
   | SQL Server instance | `.` for the local default instance, or your actual instance such as `COMPUTER\SQLEXPRESS`. |
   | New database name | `ReversiGameSystem_Test`; use a name ending in `_Test` if loading the sample data below. |
   | New application SQL login | `reversi_app_test_login`, unused on the selected instance. |
   | Application password and confirmation | A new strong password satisfying the SQL Server password policy. |
   | Game server hostname or IP | `localhost` locally; the server LAN hostname/IP when clients connect remotely. |
   | SMTP host | Your provider's SMTP hostname. |
   | SMTP port / security | Provider settings, commonly `587` / `StartTls` or `465` / `Tls`. |
   | SMTP username / password | Authorized provider credentials, including an application password if required. |
   | Sender email / display name | A provider-authorized address and a name such as `Reversi`. |

   Database and login names may contain letters, digits and underscores and must begin
   with a letter. Existing databases and logins are rejected. Do not enter names belonging
   to an installation you want to preserve. Never put passwords in command arguments,
   screenshots or committed files.

5. Wait for `Installation complete`. The installer restores packages, builds both solutions,
   runs [CreateDatabaseSchema.sql](database/CreateDatabaseSchema.sql), verifies the application
   SQL connection and writes private configuration files. It generates the verification
   secret automatically. SMTP credentials are configured but delivery is not tested yet.

The initial database has 13 tables. Only `SupportedLocale` (2 rows), `ModerationRule`
(2 rows) and `ModerationPattern` (17 rows) contain data. The other 10 tables are empty.
Database migrations are for existing installations; do not apply them after the final
creation script. The installer does not install SQL Server, SDKs or targeting packs.

### Configuration and firewall

Templates are provided in [.env.server.example](.env.server.example) and
[.env.client.example](.env.client.example). The installer creates their populated,
Git-ignored counterparts in the checkout:

- `.env.server`: database connection, SMTP settings and verification secret.
- `.env.client`: only `REVERSI_SERVER_HOST`.

The legacy `.env` is no longer loaded. Existing installations must move server settings
into `.env.server` and the client host into `.env.client` manually. Environment variables
have priority over these files. To identify possible overrides without showing values:

```powershell
Get-ChildItem Env: | Where-Object Name -Like 'REVERSI_*' | Select-Object -ExpandProperty Name
```

Never distribute `.env.server` with a client. Configuration permissions allow the installing
Windows user, SYSTEM and administrators. Running applications as another Windows user
requires explicit permission configuration. Secrets remain in local files; they are not
committed or printed by the installer.

For LAN access, the installer creates or updates only `ReversiGameSystem.Server.Lan`,
restricted to the Release server executable, TCP ports read from WCF configuration
(currently 8090–8099), local-subnet clients, and Private/Domain profiles. It does not
change the network profile, enable Public-profile access, remove blocking rules or
change organizational policies. Local-only installation leaves the firewall unchanged.
Moving the executable requires updating the rule. Debug builds require their own rule.
No inbound SQL Server or SMTP port is opened by the installer.

### Optional valid sample data

Before starting the server or registering accounts, optionally load
[SeedValidTestData.sql](database/test-data/SeedValidTestData.sql):

1. In SSMS, connect as a database administrator and select the newly created database.
   Its name must end in `_Test`, and all application tables must still be empty.
2. Open the sample script. To test email flows, replace `player1@example.com` through
   `player6@example.com` with distinct email addresses you control. The fictitious
   defaults do not provide usable verification-code inboxes.
3. Execute the complete script in that selected database. SQLCMD mode is not required.

The script runs transactionally, preserves the installer catalogs, and rejects existing
application data or a database name without the `_Test` suffix. It never clears tables.
It creates:

- `TestAlice`, `TestBruno`, `TestCarla`, `TestDavid`, `TestElena` and `TestDisabled`;
  only the last account is disabled. All use the public, **test-only** password
  `ReversiTest!2026`, stored as independently salted hashes.
- Six friendship relationships covering accepted, pending, rejected and removed states.
- Seven concluded matches with 269 legal moves: a normal win, a draw, abandonment,
  inactivity, system opponent, guest opponent and an inconclusive connection loss.
  Only the four finished registered-versus-registered matches count toward statistics.
- Two chat messages, three moderation violations and one already expired mute.

No active matches, image references or verification codes are seeded. Create new matches
and verification codes through the application. Malformed-data scenarios are separate
from this valid sample set.

### Start and verify

Stop any other Reversi server on the same computer to release its listening ports.
Start the server, then the client, from this checkout:

```powershell
& .\src\ReversiGameSystem.Server.Host\bin\Release\net472\ReversiGameSystem.Server.Host.exe
```

In a second PowerShell window:

```powershell
& .\src\ReversiGameSystem.Client.Presentation\bin\Release\net472\ReversiGameSystem.Client.Presentation.exe
```

Both can also be started from Visual Studio. Verify registration and actual email delivery,
login, saved language/preferences, a system match, history and replay. With sample data,
verify friendship lists, ranking and the seven historical replays. A seeded account still
needs the email verification required by normal login. For multiplayer verification use
another client and registered account; system/guest matches do not count toward statistics.

Profile pictures and custom backgrounds are stored under the server Windows identity's
`%LocalAppData%\ReversiGameSystem.Server`. Server logs are in its `logs` subdirectory;
client logs are under `%LocalAppData%\ReversiGameSystem\logs`. Logs display local timestamps
with the time-zone name; stored dates and calculations use UTC. Recreating SQL does not
remove these filesystem directories or logs.

### Failed installation or rebuilding a disposable environment

Do not immediately delete objects or rerun the installer after an error. The sequence is:
create database → transactionally create schema/catalogs/login/permissions → verify login
→ write configuration → configure optional firewall rule. A failure may leave completed
steps in place. In particular, a firewall failure can occur after SQL and configuration
have already succeeded. Preserve the error, inspect the completed steps and repair the
failed step; do not remove a working database merely to recreate a firewall rule.

For an intentional full reset, first stop all clients and the server and identify the
**disposable** database and application login from that installation. Back up anything
needed, then remove only those confirmed test objects using an administrator in SSMS.
Keep installations you want to preserve untouched. Remove or securely relocate only that
checkout's generated `.env.server` and `.env.client`; never commit their backups.
Run the installer again and optionally load the sample data before using the application.
The existing installer-owned firewall rule is updated when LAN setup is selected again.
For existing databases that must retain data, use reviewed migrations instead of resetting.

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
