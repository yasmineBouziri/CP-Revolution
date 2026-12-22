# Notifications module (`CpHub.Modules.Notifications`)

Track C. One service every module uses to tell a user something, and the bell's data (spec 6.3, 3.6).

## Contracts

### Exposed
- `INotificationService.SendAsync(NotificationRequest)` — respects the user's per-type settings
  (in the bell, by e-mail). Kids never get e-mail except type `parent`.

### Used
- `IEmailSender` (Infrastructure.Shared) — SMTP, or log-only when `Smtp:Host` is empty
- `IUserDirectory` (Identity, optional) — to know if the recipient is a kid before sending e-mail
- `IClock`

### Internal ports
- `INotificationStore`, `INotificationSettingsStore` — in memory now (90-day retention applied on write);
  MongoDB `notifications` (TTL index on `createdAt`, index `userId, isRead, createdAt`) and
  `notification_settings` later behind the same interfaces
- `IRecipientAddressResolver` — no contract exposes e-mail addresses yet, so only
  `Modules:Notifications:DevEmailOverride` is known (see "Open points")

## Events handled (Factory pattern: `Application/NotificationFactory.cs`)
| Event | Who is notified |
|---|---|
| `UserRegistered` | the new user (welcome; kids get the kids wording) |
| `AnswerPosted` | the post author (not when answering their own post) |
| `AnswerAccepted` | the answer author |
| `ResourceApproved`, `ResourceRejected` | the uploader (with the mentor note) |
| `QuestCompleted` | the kid (in the bell only) |

Calendar reminders are sent by the Calendar reminder worker through `INotificationService` (type `reminder`).

## Routes
- `GET /notifications` — inbox (`Index`)
- `GET /notifications/unread-count` — `{ unread }` JSON for the bell's periodic refresh
- `POST /notifications/{id}/read` — mark one read, then go to its link (`returnUrl`, local only)
- `POST /notifications/read-all`
- `GET|POST /settings/notifications` — per-type channels

## Screen contracts (public ViewModels)
- `NotificationsPageVm` (`NotificationItemVm`) — `/notifications`
- `NotificationSettingsVm` (`NotificationTypeSettingVm`) — `/settings/notifications`

Views: `CpHub.Web/Themes/Default/Views/Notifications/{Index,Settings}.cshtml`.

## Configuration
```json
"Modules": { "Notifications": { "RetentionDays": 90, "InboxSize": 50, "DevEmailOverride": "", "SeedDemoUserId": null } }
```

## Open points (need the team)
- The navbar `NotificationBell` shows `0`: `NavBarViewComponent` (UiKit) cannot read the unread count
  without a contract. Proposal (additive, needs 3 approvals): `INotificationInbox.UnreadCountAsync(userId)`
  in Contracts, implemented here, resolved optionally by the NavBar like `IUserDirectory`.
- E-mail needs the recipient address: proposal `IUserDirectory` gains `GetEmailAsync` (or a separate
  `IUserContact` contract) provided by Identity.

## Tests
```
dotnet test tests/CpHub.Modules.Notifications.Tests
```
