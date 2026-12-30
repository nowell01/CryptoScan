using CEX_DEX_Parser.Data.Entities.Watchlist;

namespace CEX_DEX_Parser.Watchdog.Kpi;

public sealed record DaySummary(DateOnly DateUtc, decimal CoveragePct, decimal? UptimePct, long ValidSeconds);
public sealed record WindowSummary(DateTime StartUtc, KpiTotals Totals);

public sealed record PeriodSummary(
    DateTime FromUtc, DateTime ToUtc,
    decimal CoveragePct,
    KpiTotals Totals,
    decimal MinUptimePct,
    bool? MeetsUptimeTarget,
    IReadOnlyList<DaySummary> Days,
    IReadOnlyList<WindowSummary> WorstHours,
    int RankedHours,
    int HoursTiedAtWorst,
    DateTime? DataFromUtc,
    decimal? CoverageSinceDataPct);

public static class KpiCalculator
{
    /// <summary>An hour needs at least 30 min of valid data to be ranked; otherwise we'd rank our own gaps.</summary>
    private const long MinValidSecondsPerHour = 30 * 60;

    public static PeriodSummary Summarize(
        IReadOnlyList<WatchdogMinute> minutes, DateTime fromUtc, DateTime toUtc, decimal minUptimePct)
    {
        if (toUtc <= fromUtc) throw new ArgumentException("toUtc must be after fromUtc.");

        var totals = KpiTotals.From(minutes);
        bool? meets = totals.UptimePct is { } u ? u >= minUptimePct : null;

        var days = minutes
            .GroupBy(m => m.MinuteUtc.Date)
            .Select(g =>
            {
                var dayStart = g.Key < fromUtc ? fromUtc : g.Key;
                var dayEnd = g.Key.AddDays(1) > toUtc ? toUtc : g.Key.AddDays(1);
                var t = KpiTotals.From(g);
                return new DaySummary(DateOnly.FromDateTime(g.Key), Coverage(t.Valid, dayStart, dayEnd), t.UptimePct, t.Valid);
            })
            .OrderBy(d => d.DateUtc)
            .ToList();

        var ranked = minutes
            .GroupBy(m => new DateTime(m.MinuteUtc.Year, m.MinuteUtc.Month, m.MinuteUtc.Day,
                                       m.MinuteUtc.Hour, 0, 0, DateTimeKind.Utc))
            .Select(g => new WindowSummary(g.Key, KpiTotals.From(g)))
            .Where(w => w.Totals.Valid >= MinValidSecondsPerHour)
            .OrderBy(w => w.Totals.UptimePct)
            .ThenBy(w => w.StartUtc)
            .ToList();

        var tied = ranked.TakeWhile(w => w.Totals.UptimePct == ranked[0].Totals.UptimePct).Count();

        // First minute with usable data. Later than fromUtc when monitoring started mid-period.
        DateTime? dataFrom = minutes.Where(m => m.SamplesValid > 0).Select(m => (DateTime?)m.MinuteUtc).Min();

        return new PeriodSummary(fromUtc, toUtc, Coverage(totals.Valid, fromUtc, toUtc),
            totals, minUptimePct, meets, days, ranked.Take(3).ToList(), ranked.Count, tied,
            dataFrom, dataFrom is { } d ? Coverage(totals.Valid, d, toUtc) : null);
    }

    private static decimal Coverage(long validSeconds, DateTime from, DateTime to) =>
        Math.Round(100m * validSeconds / (decimal)(to - from).TotalSeconds, 2);
}