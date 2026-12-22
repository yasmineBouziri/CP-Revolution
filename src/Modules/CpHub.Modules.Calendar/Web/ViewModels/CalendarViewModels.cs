using CpHub.Contracts;

namespace CpHub.Modules.Calendar.Web.ViewModels;

public enum CalendarTab { All, Online, Onsite, Mine }
public enum RegistrationState { None, Going, Closed }

/// <summary>Screen contract of /calendar (spec 4.7, plus navigation fields).</summary>
public sealed record CalendarPageVm(
    int Year, int Month, CalendarTab Tab, IReadOnlyList<DayCellVm> Days, SourceFilterVm Filters,
    DateOnly Selected, IReadOnlyList<EventRowVm> DayEvents,
    string MonthTitle, string PrevMonthUrl, string NextMonthUrl, string TodayUrl,
    IReadOnlyList<CalendarTabLinkVm> Tabs, bool CanCreateEvents);

public sealed record CalendarTabLinkVm(CalendarTab Tab, string Label, string Url, bool Active);

public sealed record DayCellVm(DateOnly Date, bool InMonth, bool IsToday, bool HasOnline, bool HasOnsite, bool Going, bool IsSelected, string Url);

public sealed record EventRowVm(int Id, string Time, string Title, string Source, string? Place, EventMode Mode,
    RegistrationState Registration, string? ReminderText, string Url);

/// <summary>Source filter, split into Websites and Clubs and associations; each source can also be followed.</summary>
public sealed record SourceFilterVm(IReadOnlyList<SourceOptionVm> Websites, IReadOnlyList<SourceOptionVm> Clubs, string FormAction,
    int Year, int Month, CalendarTab Tab, DateOnly Selected, string ReturnUrl);

public sealed record SourceOptionVm(int Id, string Name, bool Selected, bool Followed);

/// <summary>Screen contract of /calendar/event/{id}.</summary>
public sealed record EventDetailsVm(
    int Id, string Title, string Description, string Source, EventMode Mode, string Format, string When, string Duration,
    string? Place, string? RegistrationUrl, RegistrationState Registration, IReadOnlyList<ReminderOptionVm> ReminderOptions,
    IReadOnlyList<string> ActiveReminders, string Status, bool CanModerate, string BackUrl);

public sealed record ReminderOptionVm(string Key, string Label, bool Selected);

/// <summary>Screen contract of /calendar/events/new (admins publish, organizers submit a draft).</summary>
public sealed record EventFormVm(
    string Title, string Description, int SourceId, EventMode Mode, string Format, string StartLocal, int DurationMinutes,
    string? Location, string? City, string? RegistrationUrl,
    IReadOnlyList<SourceChoiceVm> Sources, IReadOnlyList<string> Errors, bool PublishesDirectly);

public sealed record SourceChoiceVm(int Id, string Name);

/// <summary>Widget NextContestCard (slots learn.side and community.side).</summary>
public sealed record NextContestVm(int Id, string Title, string When, string Countdown, string Source, EventMode Mode, bool Going, string Url);
