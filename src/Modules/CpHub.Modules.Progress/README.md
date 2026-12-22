# Progress module (`CpHub.Modules.Progress`)

Track C. Motivation: Codeforces handle, activity ledger, streak, XP, heatmap, badges, weekly ranking (spec 6.3, 7.7, 8.4).

## Contracts

### Exposed
- `IActivityRecorder.RecordAsync(userId, kind, key, points)` — idempotent on (kind, key)
- Widgets: `LinkedAccounts`, `BadgeChips` (slot `profile.side`), `ProgressTiles`, `Heatmap` (slot `profile.main`),
  `WeeklyRanking` (slot `community.side`). A profile page may pass `Args["userId"]` to show another user.

### Used
- `ISubmissionSource` keyed `"codeforces"` and `ICodeforcesClient` (Infrastructure.Shared) — sync and verification
- `INotificationService` (optional) — "new badge" message
- `IUserDirectory` (optional) — names in the weekly ranking
- `IClock` — Africa/Tunis day boundary

### Internal ports
- `IProgressStore` — in memory now (same uniqueness rules as `prg_*`); EF Core `ProgressDbContext` later
- `IBadgeRule` — one class per badge (strategy): `first-solve`, `7-day-streak`, `100-problems`, `first-contest`, `helper`

## Events handled
| Event | Activity | Points (config) |
|---|---|---|
| `ProblemSolved` | `problem-solved`, key `problem:{id}` | 10 |
| `LessonCompleted` | `lesson-completed`, key `lesson:{id}` | 5 |
| `QuestCompleted` | `quest-completed`, key `quest:{id}` | 5 + 2 per star |
| `AnswerAccepted` | `answer-accepted`, key `answer:{postId}` | 15 |
| `RegistrationCreated` | `event-registration` (badge only, no points, no streak) | 0 |

Codeforces sync (job every 30 min, and right after verification): one `cf-accepted` activity per solved problem,
key `cf:{handle}:{problemKey}`, dated with the real submission time, so re-syncing never counts twice.

## Rules
- Streak = consecutive active Tunis days ending today or yesterday; recomputed from the ledger (no drift).
- Unlinking keeps past activity. A handle can belong to one account only.
- Kids get none of these widgets.

## Routes
- `GET /progress/accounts` — link / verify / sync / unlink + my tiles, heatmap and badges
- `POST /progress/accounts/{link|verify|sync|unlink}`

## Screen contracts (public ViewModels)
- `LinkedAccountsPageVm` — `/progress/accounts`
- `LinkedAccountsVm` (`LinkedAccountRowVm`) — widget `LinkedAccounts`
- `ProgressTilesVm` — widget `ProgressTiles`
- `HeatmapVm` (`HeatmapCellVm`) — widget `Heatmap`
- `BadgesVm` (`BadgeVm`) — widget `BadgeChips`
- `WeeklyRankingVm` (`RankingRowVm`) — widget `WeeklyRanking`
- `ProgressWidgetArgs` — what a provider passes to the ViewComponent

## Open point (needs the team)
The navbar `StreakChip` and `XpChip` show `0`: UiKit's `NavBarViewComponent` needs an additive contract,
e.g. `IProgressSummary.GetAsync(userId) -> (streak, xp)`, implemented here.

## Tests
`dotnet test tests/CpHub.Modules.Progress.Tests`
