# Community module (`CpHub.Modules.Community`)

Track C. The feed of questions, shared problems and tips, answers and comments, plus the kids corner and the
mentor queue (spec 3.10, 6.3 board 6, 7.8, 8.6).

## Contracts

### Exposed
- `IModerationSource` "Community reports": approve removes the reported post or answer, reject dismisses the report
- `ISearchSource` kind `post` (members) and kind `kid-post` (kids-visible posts, only for kids)
- Widgets: `Trending` (`community.side`), `AskQuestion` (`lesson.margin`, reads `Args["lessonId"]`)

### Used (all optional except the bus and clock)
- `IEventBus`: publishes `AnswerPosted` (not for answers to your own post) and `AnswerAccepted` (once per newly pinned answer)
- `IUserDirectory`: names, initials and levels; falls back to demo names when Identity is not loaded
- `INotebookService`: "Save to my notebook" also stores a `SavedItem` there
- `INotificationService`: tells a kid that a mentor replied (in-app, kids never get e-mail)
- `IActivityRecorder`: records a `post` activity (0 points)
- `ICurrentUser`, `IClock`

### Internal port
- `ICommunityStore`: in memory now, shaped like the Mongo collections `community_posts` (answers and comments nested),
  `community_reports`, `community_kid_questions`. The Mongo version needs a text index on title/bodyMd and a unique sparse
  index on `problem.urlKey`.

## Rules
- No voting on your own post or answer. One helpful vote per user per target (toggle).
- Only the asker or a mentor accepts an answer; it is pinned under the post. One accepted answer at a time.
- A shared problem is stored once: Codeforces links are normalised (`problemset/problem/1900/A` = `contest/1900/problem/A`).
  Sharing it again shows a link to the existing discussion.
- The author sets "visible to kids"; a mentor can change it either way.
- Kids never see the member feed: `/community` redirects them to the kids corner, which is read only. They ask mentors
  questions; mentor replies are the only user content they receive.
- Post text is encoded, then only paragraphs, line breaks, `code` and **bold** are rendered (no user HTML).
- Posts are soft deleted (author or mentor/admin).

## Routes
- `GET /community?category=help|learning|contests|clubs&view=saved&q=&tag=&page=`
- `GET /community/post/{id}`
- `GET|POST /community/compose?kind=Question|Problem|Tip&lessonId=&category=` (`kind=Resource` redirects to `/resources/upload`)
- `POST /community/post/{id}/answer | comment | helpful | accept/{answerId} | save | kids | report | delete`
- `GET /community/kids-corner`, `POST /community/kids-corner/ask`
- `GET /mentor/queue?answered=true`, `POST /mentor/queue/{id}/reply` (Mentor or Admin)

## Screen contracts (public ViewModels)
- `FeedPageVm` (`ComposerVm`, `FeedMenuVm`, `FeedMenuItemVm`, `PostCardVm`): `/community`
- `PostCardVm` (`AuthorVm`, `CodeVm`, `AnswerVm`, `CommentVm`, `LessonLinkVm`, `ProblemLinkVm`): the post card
- `PostPageVm`: `/community/post/{id}`
- `ComposeVm`: `/community/compose`
- `KidsCornerVm` (`KidQuestionVm`, `MentorReplyVm`): `/community/kids-corner`
- `MentorQueueVm` (`KidQuestionVm`, `ReportVm`): `/mentor/queue`
- `TrendingVm` (`TrendingTagVm`): widget `Trending`
- `AskQuestionVm`: widget `AskQuestion`

## Configuration
`Modules:Community`: `PageSize` 10, `TrendingDays` 14, `MaxTitle` 150, `MaxBody` 8000, `MaxCode` 8000, `SeedDemo`.

## Open points for the team
- `/kids/ask-mentor` already exists in KidsAdventure (Track B) with its own store. The kids corner here keeps kid questions in
  Community, as the spec asks; we should agree on one place (proposal: KidsAdventure calls a small `IKidQuestions` contract).
- `PostCreated` is not in Contracts; Progress could reward posting if it were added (3 approvals needed).

## Tests
`dotnet test tests/CpHub.Modules.Community.Tests`
