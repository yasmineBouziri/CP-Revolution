# Setup guide (Windows)

## 1. Install the tools

| Tool | Why | Check |
|---|---|---|
| .NET 10 SDK | build and run | `dotnet --version` starts with 10. |
| Git | version control | `git --version` |
| MySQL 8 | relational data | `mysql --version` |
| MongoDB Community | community, notifications, judge tests, kids scenes | `mongod --version` |
| g++ (MinGW-w64 via MSYS2) | the local C++ judge runner | `g++ --version` |
| Mailpit (optional) | catch e-mails locally | open http://localhost:8025 |

Docker is deliberately not used (see the spec, section 1.3).

Run `powershell -ExecutionPolicy Bypass -File scripts\check-env.ps1` to see what is missing.

## 2. Get the code

    git clone <repo-url> CpHub
    cd CpHub
    git checkout develop
    dotnet tool restore
    dotnet build

`dotnet tool restore` installs the pinned `dotnet-ef` version from `dotnet-tools.json`.

## 3. Configure secrets

Non-secret defaults are in `appsettings.json` and `appsettings.Development.json`.
Passwords are never committed. Set yours with user-secrets:

    dotnet user-secrets set "ConnectionStrings:MySql" "Server=localhost;Port=3306;Database=cphub;User=root;Password=YOUR_PASSWORD;" --project src\CpHub.Web

Create the empty database once:

    mysql -u root -p -e "CREATE DATABASE cphub CHARACTER SET utf8mb4;"

## 4. Run

Start MongoDB (service or `mongod`), then:

    dotnet run --project src\CpHub.Web

The console prints one `[modules] <Name>: loaded` line per module.

## 5. Test

    dotnet test

The architecture tests must stay green: no module may reference another module.

## Troubleshooting

- "Root element is missing" on build: a `Directory.*.props` file is empty or unsaved.
- Page looks unstyled: open DevTools > Network and look for a 404 on `/theme/...`.
- Kids layout test: set `Dev:FakeUserIsKid` to `true` in appsettings, restart.