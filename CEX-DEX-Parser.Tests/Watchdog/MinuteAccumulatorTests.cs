using CEX_DEX_Parser.Services.Watchlist;
using CEX_DEX_Parser.Watchdog.Collectors;
using CEX_DEX_Parser.Watchdog.Metrics;

namespace CEX_DEX_Parser.Tests.Watchdog;

public class MinuteAccumulatorTests
{
    private static readonly DateTime Minute = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    private static SecondSample Valid(decimal spread, bool within) =>
    new(true, within, within, within, within, 1m, spread, spread, 100m, 100m, 200m, 200m, 500m, 500m);

    [Fact]
    public void Counts_And_NearestRankPercentiles()
    {
        var acc = new MinuteAccumulator();
        for (var i = 1; i <= 20; i++) acc.Add(Valid(i, within: i <= 15));
        acc.Add(SecondSample.Missing);

        var m = acc.Build(pairId: 1, kpiTargetId: 7, Minute, resyncs: 2);

        Assert.Equal(21, m.SamplesTotal);
        Assert.Equal(20, m.SamplesValid);
        Assert.Equal(15, m.SamplesWithinTarget);
        Assert.Equal(2, m.Resyncs);
        Assert.Equal(10m, m.SpreadBpsMedian);   // ceil(0.50 × 20) = 10th value
        Assert.Equal(19m, m.SpreadBpsP95);      // ceil(0.95 × 20) = 19th value
    }

    [Fact]
    public void AllMissing_GivesZeroValid_AndNullStats()
    {
        var acc = new MinuteAccumulator();
        for (var i = 0; i < 60; i++) acc.Add(SecondSample.Missing);

        var m = acc.Build(1, 7, Minute, 0);

        Assert.Equal(60, m.SamplesTotal);
        Assert.Equal(0, m.SamplesValid);
        Assert.Null(m.SpreadBpsMedian);
        Assert.Null(m.BidDepth2PctMedian);
    }
}

public class SecondSampleTests
{
    // max 150 bps at $1,000; min $5,000 per side at ±2%
    private static readonly WatchedPair Pair =
        new(1, "gate", "ABC_USDT", "ABC", "USDT", 7, 150m, 1_000m, 2m, 5_000m, 90m);

    private static readonly BookView Good = new(
        1, "gate", "ABC_USDT", true, 0.99m, 1.01m, 1.00m, 200m, 120m,
        6_000m, 6_000m, 3_000m, 3_000m, 6_000m, 6_000m, 9_000m, 9_000m, 42, DateTime.UtcNow);

    [Fact]
    public void MeetsAllTargets_IsWithin() =>
        Assert.True(SecondSample.From(Good, Pair).WithinTarget);

    [Fact]
    public void SpreadAboveLimit_IsNotWithin() =>
        Assert.False(SecondSample.From(Good with { EffSpreadBps = 151m }, Pair).WithinTarget);

    [Fact]
    public void OneSideTooThin_IsNotWithin() =>
        Assert.False(SecondSample.From(Good with { AskDepthUsd = 4_999m }, Pair).WithinTarget);

    [Fact]
    public void BookTooThinForOrder_IsValidButNotWithin()
    {
        var s = SecondSample.From(Good with { EffSpreadBps = null }, Pair);
        Assert.True(s.Valid);
        Assert.False(s.WithinTarget);
    }

    [Fact]
    public void NotSynced_IsMissing() =>
        Assert.False(SecondSample.From(Good with { IsSynced = false }, Pair).Valid);

    [Fact]
    public void NoView_IsMissing() =>
        Assert.False(SecondSample.From(null, Pair).Valid);
    
    [Fact]
    public void AskTooThin_OnlyAskFlagFails()
    {
        var s = SecondSample.From(Good with { AskDepthUsd = 4_999m }, Pair);

        Assert.True(s.SpreadOk);
        Assert.True(s.BidDepthOk);
        Assert.False(s.AskDepthOk);
        Assert.False(s.WithinTarget);
    }
}