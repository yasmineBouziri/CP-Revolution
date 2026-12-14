# CP Hub

A centralised platform for the Tunisian competitive-programming community:
placement test, personal notebook, lessons, a built-in C++ judge, community,
calendar, progress tracking, and a kids adventure.

Full specification: [docs/CP-Hub-Specification-v2.pdf](docs/CP-Hub-Specification-v2.pdf)

## Stack

.NET 10 MVC (Razor), Bootstrap 5 mapped to design tokens, EF Core 10 + LINQ,
MySQL (Microting provider), MongoDB where it helps.

## Quick start

See [docs/SETUP.md](docs/SETUP.md). In short:

1. Clone and `git checkout develop`
2. `dotnet tool restore`
3. Set your MySQL password with user-secrets and create the `cphub` database
4. Start MongoDB
5. `dotnet run --project src\CpHub.Web`

## Repository layout

    src/CpHub.Web                  MVC host (Program.cs, theme, module list)
    src/CpHub.Web/Themes/Default   views, css, tokens, assets (the replaceable look)
    src/CpHub.SharedKernel         Result, Entity, IClock (no dependencies)
    src/CpHub.Contracts            interfaces, DTOs, events shared by modules
    src/CpHub.Infrastructure.Shared  event bus, files, e-mail, IModule loader
    src/CpHub.UiKit                shared view components and ViewModels
    src/Modules/CpHub.Modules.*    13 modules (Domain, Application, Infrastructure, Web)
    tests/                         one test project per module + architecture tests
    docs/                          spec, setup guide, decision records

## The three tracks

| Member | Modules |
|---|---|
| A: Learning journey | Identity, Placement, Curriculum, Notebook, Resources |
| B: Code and play | Judge, Kids adventure, Search, Admin, Default theme |
| C: Community and events | Community, Calendar, Progress, Notifications |

## Golden rules

- A module never references another module. Use contracts, events or widget slots.
- Modules contain no `.cshtml`, CSS or images. Views live in `Themes/Default`.
- Colours exist only in `tokens.css`.
- Changes to `CpHub.Contracts`, `tokens.css` or shared components need all three approvals and must be additive.

## Git workflow

- `main` always builds. `develop` is the integration branch.
- Work in `feature/<module>-<what>` branches created from `develop`.
- Commit messages: English.
- A reviews B, B reviews C, C reviews A.
- One EF migration per PR per module. Pull `develop` first.

## Adding your module's services

Each module has a `<Name>Module.cs` with an empty `Register` method. Add your
services there: handlers, DbContext, contract implementations, widget providers.
You never edit `Program.cs`.