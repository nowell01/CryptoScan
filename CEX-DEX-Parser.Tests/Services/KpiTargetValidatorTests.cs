using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Services.Watchlist;

public class KpiTargetValidatorTests
{
    private static KpiTarget Valid() => new()
    {
        PairId = 1,
        MaxSpreadBps = 150,
        SpreadOrderSizeUsd = 1000,
        DepthBandPct = 2,
        MinDepthUsdPerSide = 5000,
        MinUptimePct = 90,
        EffectiveFrom = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)
    };

    [Fact]
    public void ValidTarget_HasNoErrors() => Assert.Empty(KpiTargetValidator.Validate(Valid()));

    [Fact]
    public void PercentEnteredAsBps_IsRejected()
    {
        var t = Valid(); t.MaxSpreadBps = 0.5m;
        Assert.Contains(KpiTargetValidator.Validate(t), e => e.Contains("bps"));
    }

    [Fact]
    public void FractionEnteredAsPercent_IsAccepted_ButUptimeOver100_IsRejected()
    {
        var t = Valid(); t.MinUptimePct = 101;
        Assert.NotEmpty(KpiTargetValidator.Validate(t));
    }

    [Fact]
    public void NonUtcDate_IsRejected()
    {
        var t = Valid(); t.EffectiveFrom = DateTime.SpecifyKind(t.EffectiveFrom, DateTimeKind.Local);
        Assert.Contains(KpiTargetValidator.Validate(t), e => e.Contains("UTC"));
    }
}