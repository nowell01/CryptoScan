namespace CEX_DEX_Parser.Watchdog.Reports;

/// <summary>Report weeks run Monday 00:00 UTC to the next Monday 00:00 UTC.</summary>
public static class WeekWindow
{
    public static readonly TimeSpan SendTimeUtc = TimeSpan.FromHours(13);   // 08:00 in Toronto (winter)

    public static (DateTime FromUtc, DateTime ToUtc) LastFull(DateTime nowUtc)
    {
        var daysSinceMonday = ((int)nowUtc.DayOfWeek + 6) % 7;
        var to = nowUtc.Date.AddDays(-daysSinceMonday);
        return (to.AddDays(-7), to);
    }

    public static bool IsDue(DateTime nowUtc) => nowUtc >= LastFull(nowUtc).ToUtc + SendTimeUtc;
}