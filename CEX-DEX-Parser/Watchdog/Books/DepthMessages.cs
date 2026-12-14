namespace CEX_DEX_Parser.Watchdog.Books;

/// <summary>One incremental update. FirstId/LastId = Gate U/u, MEXC fromVersion/toVersion.</summary>
public sealed record DepthDelta(long FirstId, long LastId,
    IReadOnlyList<PriceLevel> Bids, IReadOnlyList<PriceLevel> Asks);

/// <summary>A REST snapshot. LastUpdateId = Gate "id", MEXC "lastUpdateId".</summary>
public sealed record BookSnapshot(long LastUpdateId,
    IReadOnlyList<PriceLevel> Bids, IReadOnlyList<PriceLevel> Asks);