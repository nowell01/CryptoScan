using CEX_DEX_Parser.Data.Entities.Watchlist;

namespace CEX_DEX_Parser.Watchdog.Metrics;

/// <summary>Collects one pair's samples for one minute, then builds the row. Not thread-safe.</summary>
public sealed class MinuteAccumulator
{
    private int _total, _valid, _within, _spreadOk, _bidOk, _askOk;
    private decimal? _midLast;
    private readonly List<decimal> _spread = [], _eff = [],
        _bid1 = [], _ask1 = [], _bid2 = [], _ask2 = [], _bid5 = [], _ask5 = [];

    public void Add(SecondSample s)
    {
        _total++;
        if (!s.Valid) return;

        _valid++;
        if (s.WithinTarget) _within++;
        if (s.SpreadOk) _spreadOk++;
        if (s.BidDepthOk) _bidOk++;
        if (s.AskDepthOk) _askOk++;
        _midLast = s.Mid;

        Push(_spread, s.SpreadBps); Push(_eff, s.EffSpreadBps);
        Push(_bid1, s.Bid1); Push(_ask1, s.Ask1);
        Push(_bid2, s.Bid2); Push(_ask2, s.Ask2);
        Push(_bid5, s.Bid5); Push(_ask5, s.Ask5);
    }

    public WatchdogMinute Build(int pairId, int kpiTargetId, DateTime minuteUtc, int resyncs) => new()
    {
        PairId = pairId,
        KpiTargetId = kpiTargetId,
        MinuteUtc = minuteUtc,
        SamplesTotal = _total,
        SamplesValid = _valid,
        SamplesWithinTarget = _within,
        SamplesSpreadOk = _spreadOk,
        SamplesBidDepthOk = _bidOk,
        SamplesAskDepthOk = _askOk,
        Resyncs = resyncs,
        MidLast = _midLast,
        SpreadBpsMedian = Percentile(_spread, 0.50m),
        SpreadBpsP95 = Percentile(_spread, 0.95m),
        EffSpreadBpsMedian = Percentile(_eff, 0.50m),
        EffSpreadBpsP95 = Percentile(_eff, 0.95m),
        BidDepth1PctMedian = Percentile(_bid1, 0.50m),
        AskDepth1PctMedian = Percentile(_ask1, 0.50m),
        BidDepth2PctMedian = Percentile(_bid2, 0.50m),
        AskDepth2PctMedian = Percentile(_ask2, 0.50m),
        BidDepth5PctMedian = Percentile(_bid5, 0.50m),
        AskDepth5PctMedian = Percentile(_ask5, 0.50m),
    };

    private static void Push(List<decimal> list, decimal? value)
    {
        if (value is { } v) list.Add(v);
    }

    /// <summary>Nearest-rank percentile: always returns a value that was actually observed.</summary>
    internal static decimal? Percentile(List<decimal> values, decimal p)
    {
        if (values.Count == 0) return null;
        values.Sort();
        var rank = (int)Math.Ceiling(p * values.Count);
        return values[Math.Clamp(rank, 1, values.Count) - 1];
    }
}