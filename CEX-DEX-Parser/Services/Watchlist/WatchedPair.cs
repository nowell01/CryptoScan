namespace CEX_DEX_Parser.Services.Watchlist;

public sealed record WatchedPair(
    int PairId,
    string VenueCode,
    string VenueSymbol,
    string TokenSymbol,
    string QuoteAsset,
    int KpiTargetId,
    decimal MaxSpreadBps,
    decimal SpreadOrderSizeUsd,
    decimal DepthBandPct,
    decimal MinDepthUsdPerSide,
    decimal MinUptimePct);