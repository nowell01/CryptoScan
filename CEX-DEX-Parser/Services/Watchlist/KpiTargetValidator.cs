using CEX_DEX_Parser.Data.Entities.Watchlist;

namespace CEX_DEX_Parser.Services.Watchlist;

public static class KpiTargetValidator
{
    public static IReadOnlyList<string> Validate(KpiTarget t)
    {
        var errors = new List<string>();

        if (t.MaxSpreadBps <= 0) errors.Add("MaxSpreadBps must be greater than 0.");
        if (t.MaxSpreadBps < 1)
            errors.Add("MaxSpreadBps below 1 bp is unrealistic: was a percent entered instead of bps? (1.5 % = 150 bps)");
        if (t.SpreadOrderSizeUsd <= 0) errors.Add("SpreadOrderSizeUsd must be greater than 0.");
        if (t.DepthBandPct <= 0 || t.DepthBandPct > 50) errors.Add("DepthBandPct must be in (0, 50]. Use 2 for ±2 %, not 0.02.");
        if (t.MinDepthUsdPerSide < 0) errors.Add("MinDepthUsdPerSide cannot be negative.");
        if (t.MinUptimePct is < 0 or > 100) errors.Add("MinUptimePct must be between 0 and 100.");
        if (t.EffectiveFrom.Kind != DateTimeKind.Utc) errors.Add("EffectiveFrom must be UTC.");
        if (t.EffectiveTo is { } to && to <= t.EffectiveFrom) errors.Add("EffectiveTo must be after EffectiveFrom.");

        return errors;
    }
}