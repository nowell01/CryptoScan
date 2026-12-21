using CEX_DEX_Parser.Data.Entities.Watchlist;

namespace CEX_DEX_Parser.Watchdog.Kpi;

/// <summary>Summed second counts over any set of minute rows. All % are of valid seconds.</summary>
public sealed record KpiTotals(long Valid, long Within, long SpreadOk, long BidOk, long AskOk)
{
    public static readonly KpiTotals Zero = new(0, 0, 0, 0, 0);

    public static KpiTotals From(IEnumerable<WatchdogMinute> minutes) =>
        minutes.Aggregate(Zero, (t, m) => new KpiTotals(
            t.Valid + m.SamplesValid,
            t.Within + m.SamplesWithinTarget,
            t.SpreadOk + m.SamplesSpreadOk,
            t.BidOk + m.SamplesBidDepthOk,
            t.AskOk + m.SamplesAskDepthOk));

    public decimal? UptimePct => Pct(Within);
    public decimal? SpreadOkPct => Pct(SpreadOk);
    public decimal? BidOkPct => Pct(BidOk);
    public decimal? AskOkPct => Pct(AskOk);

    private decimal? Pct(long n) => Valid == 0 ? null : Math.Round(100m * n / Valid, 2);
}