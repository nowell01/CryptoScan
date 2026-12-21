using CEX_DEX_Parser.Services.Watchlist;
using CEX_DEX_Parser.Watchdog.Collectors;

namespace CEX_DEX_Parser.Watchdog.Metrics;

public readonly record struct SecondSample(
    bool Valid, bool WithinTarget,
    bool SpreadOk, bool BidDepthOk, bool AskDepthOk,
    decimal? Mid,
    decimal? SpreadBps, decimal? EffSpreadBps,
    decimal? Bid1, decimal? Ask1, decimal? Bid2, decimal? Ask2, decimal? Bid5, decimal? Ask5)
{
    public static readonly SecondSample Missing =
        new(false, false, false, false, false, null, null, null, null, null, null, null, null, null);

    public static SecondSample From(BookView? v, WatchedPair p)
    {
        if (v is not { IsSynced: true, Mid: not null }) return Missing;   // our problem, not theirs

        var spreadOk = v.EffSpreadBps is { } eff && eff <= p.MaxSpreadBps;
        var bidOk = v.BidDepthUsd >= p.MinDepthUsdPerSide;
        var askOk = v.AskDepthUsd >= p.MinDepthUsdPerSide;

        return new(true, spreadOk && bidOk && askOk, spreadOk, bidOk, askOk,
            v.Mid, v.SpreadBps, v.EffSpreadBps,
            v.BidDepth1, v.AskDepth1, v.BidDepth2, v.AskDepth2, v.BidDepth5, v.AskDepth5);
    }
}