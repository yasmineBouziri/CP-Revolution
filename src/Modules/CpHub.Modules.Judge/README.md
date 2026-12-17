# Judge Module (`CpHub.Modules.Judge`)

Built-in C++17 judge and problem bank (spec sections 6.2, 7.4, 8.3).

## Contracts

### Exposed
- `IJudgeService` (`SubmitAsync`, `RunAsync`, `GetResultAsync`)
- `IProblemCatalog` (`GetAsync`, `SearchAsync`)
- `ISearchSource` (`Kind = "problem"`)
- `JudgePanelViewComponent` (`JudgePanel`)

### Used
- `ICurrentUser` (Identity)
- `IEventBus` (Infrastructure.Shared)
- `IClock` (SharedKernel)

### Internal Ports (interfaces the module needs; implementations live in `Infrastructure/`)
- `IJudgeRunner` (`LocalProcessRunner` for local `g++ -std=c++17 -O2`, or `FakeJudgeRunner` when g++ is missing)
- `IJudgeRunnerStatus` (tells the UI if the runner is simulated)
- `IOutputChecker` (`TokenOutputChecker`)
- `IForbiddenApiScanner` (`ForbiddenApiScanner`)
- `IJudgeRepository`, `IJudgeDocumentStore` (in memory for now; MySQL and MongoDB later behind the same interfaces)
- `ISubmissionQueue` (`ChannelSubmissionQueue` + `JudgeWorker`)

## How to read this module (MVC, with one extra layer)
| MVC part | File |
|---|---|
| Model | `Domain/Problem.cs`, `Domain/Submission.cs` |
| Controller | `Web/PracticeController.cs` (ordinary constructor, calls `IJudgePages`) |
| Facade | `Web/IJudgePages.cs` + `Web/JudgePages.cs` (forwards to the right handler) |
| ViewModel | `Web/ViewModels/JudgeViewModels.cs` |
| View | `CpHub.Web/Themes/Default/Views/Practice/*.cshtml` (built from the theme's own components) |
| Extra layer: handler | `Application/UseCases/*.cs` (the logic that used to sit in the controller) |

Visibility (spec 3.3): only the controller, the ViewModels, the registration class and one small facade,
`IJudgePages`, are `public`. Domain, ports, handlers and infrastructure are `internal`. MVC needs a public
controller, so the controller talks to the internal handlers through `IJudgePages` (`Web/IJudgePages.cs`),
which only speaks in ViewModels and contract DTOs.

## Events
- Publishes `ProblemSolved(UserId, ProblemId)` on a user's first `Accepted` submission for a problem.

## Routes
- `GET /practice` — Problem bank list (`Index`)
- `GET /practice/{slug}` — Problem statement, hints, submissions, C++17 editor, and per-test verdicts (`Details`)
- `POST /practice/{slug}/run` — Run C++17 code against custom input (`Run`)
- `POST /practice/{slug}/submit` — Queue and evaluate submission across all tests (`Submit`)
- `GET /submissions` — Current user's submission history (`Submissions`)

## Screen Contracts (Public ViewModels)
- `PracticeListVm` (`PracticeProblemRowVm`) — `/practice`
- `ProblemPageVm` (`SubmissionHistoryRowVm`) — `/practice/{slug}`
- `SubmissionsPageVm` (`UserSubmissionItemVm`) — `/submissions`
- `JudgePanelVm` — `JudgePanel` ViewComponent

## Running Tests
```powershell
dotnet test tests/CpHub.Modules.Judge.Tests/CpHub.Modules.Judge.Tests.csproj
```
