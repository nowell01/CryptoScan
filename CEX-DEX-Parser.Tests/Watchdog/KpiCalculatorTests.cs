using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Watchdog.Kpi;

namespace CEX_DEX_Parser.Tests.Watchdog;

public class KpiCalculatorTests
{
    private static readonly DateTime T0 = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

    internal static WatchdogMinute M(DateTime minute, int valid, int within,
        int? spreadOk = null, int? bidOk = null, int? askOk = null) => new()
        {
            MinuteUtc = minute,
            SamplesTotal = 60,
            SamplesValid = valid,
            SamplesWithinTarget = within,
            SamplesSpreadOk = spreadOk ?? within,
            SamplesBidDepthOk = bidOk ?? within,
            SamplesAskDepthOk = askOk ?? within
        };

    private static List<WatchdogMinute> Hour(DateTime start, int valid, int within) =>
        Enumerable.Range(0, 60).Select(i => M(start.AddMinutes(i), valid, within)).ToList();

    [Fact]
    public void FullHour_GivesCoverageAndUptime()
    {
        var s = KpiCalculator.Summarize(Hour(T0, 60, 54), T0, T0.AddHours(1), minUptimePct: 90m);

        Assert.Equal(100m, s.CoveragePct);
        Assert.Equal(90m, s.Totals.UptimePct);
        Assert.True(s.MeetsUptimeTarget);
    }

    [Fact]
    public void HalfMissing_HalvesCoverage_ButNotUptime()
    {
        var rows = Hour(T0, 60, 60).Take(30).ToList();

        var s = KpiCalculator.Summarize(rows, T0, T0.AddHours(1), 90m);

        Assert.Equal(50m, s.CoveragePct);
        Assert.Equal(100m, s.Totals.UptimePct);   // our gap is not their failure
    }

    [Fact]
    public void WorstHours_RankedByUptime_SkipsPoorlyCoveredHours()
    {
        var rows = Hour(T0, 60, 30)                                       // 12:00 → 50%
            .Concat(Hour(T0.AddHours(1), 60, 60))                         // 13:00 → 100%
            .Concat(Hour(T0.AddHours(2), 60, 0).Take(10))                 // 14:00 → 0%, only 10 min of data
            .ToList();

        var s = KpiCalculator.Summarize(rows, T0, T0.AddHours(3), 90m);

        Assert.Equal(2, s.WorstHours.Count);                              // 14:00 excluded
        Assert.Equal(T0, s.WorstHours[0].StartUtc);
    }

    [Fact]
    public void NoData_UptimeUnknown_NotFailed()
    {
        var s = KpiCalculator.Summarize([], T0, T0.AddHours(1), 90m);

        Assert.Equal(0m, s.CoveragePct);
        Assert.Null(s.Totals.UptimePct);
        Assert.Null(s.MeetsUptimeTarget);
    }
}