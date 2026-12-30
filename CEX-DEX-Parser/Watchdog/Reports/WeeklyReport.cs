using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Watchdog.Kpi;

namespace CEX_DEX_Parser.Watchdog.Reports;

/// <summary>Everything the builder needs for one venue. Minutes must be ordered and inside the window.</summary>
public sealed record VenueInput(
    string Venue, string Symbol, KpiTarget Target,
    IReadOnlyList<WatchdogMinute> Minutes, IReadOnlyList<WatchdogBreach> Breaches);

public sealed record BreachStats(int Count, int TotalMinutes, int LongestMinutes, bool OpenAtEnd);

/// <summary>Average USD resting within ±2% (Near) and between 2% and 5% (Far) of the mid price.</summary>
public sealed record DepthZones(decimal BidNear, decimal AskNear, decimal BidFar, decimal AskFar);

public sealed record VenueReport(
    string Venue, string Symbol, KpiTarget Target, bool TargetChanged,
    PeriodSummary Summary, BreachStats Breaches,
    DepthZones? DepthNormal, DepthZones? DepthInBreach, bool InBreachThroughout);
public sealed record WeeklyReport(
    string Token, DateTime FromUtc, DateTime ToUtc,
    IReadOnlyList<VenueReport> Venues, int? SharedBreachEpisodes)
{
    /// <summary>Later than FromUtc if monitoring began mid-period. Gaps under 1 h are ignored.</summary>
    public DateTime DataFromUtc =>
        Venues.Min(v => v.Summary.DataFromUtc) is { } d && d - FromUtc >= TimeSpan.FromHours(1) ? d : FromUtc;
}
public static class WeeklyReportBuilder
{
    public const int MinNormalMinutes = 60;
    private const double ThroughoutShare = 0.95;
    public static WeeklyReport Build(string token, DateTime fromUtc, DateTime toUtc, IReadOnlyList<VenueInput> inputs)
    {
        var venues = inputs.Select(i => BuildVenue(i, fromUtc, toUtc)).ToList();
        var comparable = inputs.Where((_, n) => !venues[n].InBreachThroughout).ToList();
        var intervals = comparable
            .SelectMany(i => i.Breaches.Select(b => Clip(b, fromUtc, toUtc)).Select(c => (i.Venue, c.Start, c.End)))
            .ToList();
        return new WeeklyReport(token, fromUtc, toUtc, venues,
            comparable.Count > 1 ? CountShared(intervals) : null);
    }

    private static VenueReport BuildVenue(VenueInput i, DateTime from, DateTime to)
    {
        var clipped = i.Breaches.Select(b => Clip(b, from, to)).ToList();
        var lengths = clipped.Select(c => (int)Math.Round((c.End - c.Start).TotalMinutes)).ToList();
        var stats = new BreachStats(lengths.Count, lengths.Sum(), lengths.DefaultIfEmpty(0).Max(),
            i.Breaches.Any(b => b.EndedUtc is null || b.EndedUtc > to));

        var inBreach = i.Minutes.ToLookup(m => clipped.Any(c => m.MinuteUtc >= c.Start && m.MinuteUtc < c.End));

        var measuredIn = inBreach[true].Count(m => m.SamplesValid > 0);
        var measuredAll = i.Minutes.Count(m => m.SamplesValid > 0);

        return new VenueReport(i.Venue, i.Symbol, i.Target,
            i.Minutes.Any(m => m.KpiTargetId != i.Target.Id),
            KpiCalculator.Summarize(i.Minutes, from, to, i.Target.MinUptimePct),
            stats, Zones(inBreach[false], MinNormalMinutes), Zones(inBreach[true]),
            measuredIn > 0 && measuredIn >= ThroughoutShare * measuredAll);
    }

    private static (DateTime Start, DateTime End) Clip(WatchdogBreach b, DateTime from, DateTime to) =>
        (b.StartedUtc < from ? from : b.StartedUtc,
         b.EndedUtc is { } e && e < to ? e : to);

    private static DepthZones? Zones(IEnumerable<WatchdogMinute> minutes, int minRows = 1)
    {
        var rows = minutes.Where(m =>
            m.BidDepth2PctMedian is not null && m.AskDepth2PctMedian is not null &&
            m.BidDepth5PctMedian is not null && m.AskDepth5PctMedian is not null).ToList();
        if (rows.Count < minRows) return null;
        return new DepthZones(
            rows.Average(m => m.BidDepth2PctMedian!.Value),
            rows.Average(m => m.AskDepth2PctMedian!.Value),
            rows.Average(m => m.BidDepth5PctMedian!.Value - m.BidDepth2PctMedian!.Value),
            rows.Average(m => m.AskDepth5PctMedian!.Value - m.AskDepth2PctMedian!.Value));
    }

    /// <summary>Merges overlapping breaches into episodes and counts those that hit 2+ venues.</summary>
    private static int CountShared(List<(string Venue, DateTime Start, DateTime End)> intervals)
    {
        var shared = 0;
        var venues = new HashSet<string>();
        var end = DateTime.MinValue;

        foreach (var x in intervals.OrderBy(x => x.Start))
        {
            if (x.Start >= end)          // gap: the previous episode is over
            {
                if (venues.Count > 1) shared++;
                venues.Clear();
            }
            venues.Add(x.Venue);
            if (x.End > end) end = x.End;
        }
        return venues.Count > 1 ? shared + 1 : shared;
    }
}