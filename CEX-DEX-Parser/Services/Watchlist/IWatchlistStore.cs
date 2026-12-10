using CEX_DEX_Parser.Data.Entities.Watchlist;

namespace CEX_DEX_Parser.Services.Watchlist;

public interface IWatchlistStore
{
    Task<IReadOnlyList<WatchedPair>> GetActiveAsync(DateTime asOfUtc, CancellationToken ct = default);
    Task<KpiTarget> SetTargetAsync(KpiTarget target, CancellationToken ct = default);
}