using System.Globalization;
using CpHub.Modules.Calendar.Web.ViewModels;

namespace CpHub.Modules.Calendar.Application;

/// <summary>Builds calendar links so every filter survives navigation (no JavaScript needed).</summary>
internal static class CalendarUrls
{
    public static string Page(int year, int month, CalendarTab tab, DateOnly selected, IReadOnlyCollection<int> sources)
    {
        var url = $"/calendar?year={year}&month={month}&tab={tab.ToString().ToLowerInvariant()}&date={selected.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        foreach (var s in sources.Order())
            url += $"&src={s}";
        return url;
    }

    public static string Event(int id) => $"/calendar/event/{id}";
}

internal static class TunisFormat
{
    public static DateTime Local(DateTime utc) => global::CpHub.Infrastructure.Shared.Time.SystemClock.ToTunis(utc);
    public static string Time(DateTime utc) => Local(utc).ToString("HH:mm", CultureInfo.InvariantCulture);
    public static string When(DateTime utc) => Local(utc).ToString("ddd d MMM yyyy, HH:mm", CultureInfo.InvariantCulture) + " (Tunis)";

    public static string Duration(TimeSpan d) => d.TotalHours >= 24
        ? $"{(int)d.TotalDays} d {(d.Hours > 0 ? $"{d.Hours} h" : "")}".Trim()
        : d.Minutes == 0 ? $"{(int)d.TotalHours} h" : $"{(int)d.TotalHours} h {d.Minutes} min";

    public static string Countdown(DateTime startUtc, DateTime nowUtc)
    {
        var d = startUtc - nowUtc;
        if (d <= TimeSpan.Zero) return "started";
        if (d.TotalHours < 1) return $"in {(int)d.TotalMinutes} min";
        if (d.TotalDays < 1) return $"in {(int)d.TotalHours} h";
        return $"in {(int)d.TotalDays} days";
    }
}
