using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Codeforces;
using CpHub.Infrastructure.Shared.Time;
using CpHub.Modules.Calendar.Application;
using CpHub.Modules.Calendar.Domain;
using CpHub.SharedKernel;

namespace CpHub.Modules.Calendar.Infrastructure;

/// <summary>Seed (spec appendix C): sources Codeforces, AtCoder, INSAT CP Club, ACM ENSI, TCPC and 6 events.</summary>
internal static class SeedData
{
    public static void Sources(InMemoryCalendarStore store)
    {
        store.AddSource(new EventSource { Id = 1, Type = SourceType.Website, Name = "Codeforces", Slug = "codeforces", WebsiteUrl = "https://codeforces.com", ImporterKey = CodeforcesContestSource.Key });
        store.AddSource(new EventSource { Id = 2, Type = SourceType.Website, Name = "AtCoder", Slug = "atcoder", WebsiteUrl = "https://atcoder.jp", ImporterKey = "atcoder" });
        store.AddSource(new EventSource { Id = 3, Type = SourceType.Club, Name = "INSAT CP Club", Slug = "insat-cp-club" });
        store.AddSource(new EventSource { Id = 4, Type = SourceType.Club, Name = "ACM ENSI", Slug = "acm-ensi" });
        store.AddSource(new EventSource { Id = 5, Type = SourceType.Association, Name = "TCPC", Slug = "tcpc", WebsiteUrl = "https://tcpc.tn" });
    }

    public static async Task EventsAsync(ICalendarStore store, IClock clock)
    {
        var today = clock.TunisToday;
        DateTime At(int days, int hour) => SystemClock.FromTunis(today.AddDays(days).ToDateTime(new TimeOnly(hour, 0)));

        async Task Add(int sourceId, string title, EventMode mode, string format, DateTime start, double hours, string? location, string? city, string description)
        {
            var e = await store.AddEventAsync(id => new CalendarEvent
            {
                Id = id, SourceId = sourceId, Title = title, Mode = mode, Format = format, StartUtc = start, EndUtc = start.AddHours(hours),
                Location = location, City = city, Description = description
            });
            e.Publish();
        }

        await Add(4, "ACM ENSI Winter Contest", EventMode.Onsite, "ICPC", At(3, 9), 5, "ENSI, Manouba campus", "Manouba", "Teams of three, ICPC rules. Lunch provided.");
        await Add(3, "INSAT CP Club training: graphs", EventMode.Onsite, "Training", At(1, 14), 2, "INSAT, room B12", "Tunis", "BFS, DFS and shortest paths, with a mini contest.");
        await Add(5, "TCPC qualification round", EventMode.Online, "ICPC", At(10, 10), 4, null, null, "Online qualification for the Tunisian Collegiate Programming Contest.");
        await Add(5, "TCPC 2027 finals", EventMode.Onsite, "ICPC", At(24, 8), 30, "Cité des Sciences", "Tunis", "Two-day national final.");
        await Add(2, "AtCoder Beginner Contest", EventMode.Online, "Online round", At(4, 13), 1.67, null, null, "Weekly beginner round.");
        await Add(3, "INSAT Div. 3 mock round", EventMode.Online, "Training", At(-2, 18), 2, null, null, "Past training round.");
    }
}
