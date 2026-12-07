namespace CEX_DEX_Parser.Data.Entities.Watchlist;

public class KpiTarget
{
    public int Id { get; set; }

    public int PairId { get; set; }
    public Pair Pair { get; set; } = null!;

    public decimal MaxSpreadBps { get; set; }          // 150 = 1.50 %
    public decimal SpreadOrderSizeUsd { get; set; }    // spread is measured for an order this big
    public decimal DepthBandPct { get; set; } = 2m;    // 2 = ±2 % around mid (percent, NOT a fraction)
    public decimal MinDepthUsdPerSide { get; set; }    // each side must hold at least this much in the band
    public decimal MinUptimePct { get; set; }          // 90 = 90 %

    public DateTime EffectiveFrom { get; set; }        // UTC, inclusive
    public DateTime? EffectiveTo { get; set; }         // UTC, exclusive; null = current

    public string? ContractRef { get; set; }           // "MM agreement v2, §4.1": where the numbers came from
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}