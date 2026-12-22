# Calendar module (`CpHub.Modules.Calendar`)

Track C. One calendar for every contest and event (spec 6.3 board 5, 7.6, 8.5).

## Contracts

### Exposed
- `IModerationSource` "Calendar events" — draft events created by organizers (approve = publish, reject = cancel)
- Widget `NextContestCard` in slots `learn.side` and `community.side`

### Used
- `IContestSource` keyed by a source's `ImporterKey` (`"codeforces"` from Infrastructure.Shared)
- `INotificationService` (optional) — reminders, type `reminder`
- `IEventBus` — publishes `RegistrationCreated`
- `ICurrentUser`, `IClock`

### Internal ports
- `ICalendarStore` — in memory now, with the constraints of spec 7.9; EF Core `CalendarDbContext` (`cal_*`) later

## Events
- Publishes `RegistrationCreated(userId, eventId, start)` the first time a user says "Going".

## Rules
- UTC stored, Tunis shown. An event is listed on every Tunis day it touches.
- Mode tab (All / Online / Onsite / My calendar) and the source filter are independent and combine
  (`EventSpec`, specification pattern, one LINQ expression).
- My calendar = events from followed sources + events I am going to.
- Reminders are created at the chosen offsets (1 day, 3 h, 1 h, 15 min) when still in the future;
  the reminder job (every minute) sends them once. Unregistering removes pending reminders.
- Import job (every 6 h): one importer per source; idempotent on (SourceId, ExternalId); moved rounds are updated.
- Admins publish events directly; organizers create drafts for the moderation queue.

## Routes
- `GET /calendar?year&month&tab=all|online|onsite|mine&date=yyyy-MM-dd&src=1&src=2`
- `GET /calendar/day/{date}` — redirects to the month with that day selected
- `GET /calendar/event/{id}`, `POST /calendar/event/{id}/register` (`reminders[]`), `POST /calendar/event/{id}/unregister`
- `POST /calendar/sources/{id}/follow` — toggles following
- `GET|POST /calendar/events/new` — Admin or Organizer

## Screen contracts (public ViewModels)
- `CalendarPageVm` (`DayCellVm`, `EventRowVm`, `SourceFilterVm`, `SourceOptionVm`, `CalendarTabLinkVm`) — `/calendar`
- `EventDetailsVm` (`ReminderOptionVm`) — `/calendar/event/{id}`
- `EventFormVm` (`SourceChoiceVm`) — `/calendar/events/new`
- `NextContestVm` — widget `NextContestCard`

## Seed
Sources Codeforces (importer `codeforces`), AtCoder (importer `atcoder`, no adapter yet), INSAT CP Club, ACM ENSI, TCPC.
With `Modules:Calendar:SeedDemo=true`: 6 events including the ACM ENSI onsite contest.

## Tests
`dotnet test tests/CpHub.Modules.Calendar.Tests`
