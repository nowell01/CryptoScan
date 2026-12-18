using System.Collections.Concurrent;
using CEX_DEX_Parser.Services.Watchlist;
using CEX_DEX_Parser.Watchdog.Books;

namespace CEX_DEX_Parser.Watchdog.Collectors;

public sealed record BookView(
    int PairId, string Venue, string Symbol, bool IsSynced,
    decimal? BestBid, decimal? BestAsk, decimal? Mid, decimal? SpreadBps,
    decimal? BidDepthUsd, decimal? AskDepthUsd, decimal DepthBandPct,
    long LastUpdateId, DateTime UpdatedUtc);

public sealed class BookRegistry
{
    private readonly ConcurrentDictionary<int, BookView> _views = new();

    public void Publish(WatchedPair p, OrderBook b) =>
        _views[p.PairId] = new BookView(
            p.PairId, p.VenueCode, p.VenueSymbol, true,
            b.BestBid, b.BestAsk, b.Mid, b.SpreadBps,
            b.DepthUsd(Side.Bid, p.DepthBandPct), b.DepthUsd(Side.Ask, p.DepthBandPct),
            p.DepthBandPct, b.LastUpdateId, DateTime.UtcNow);

    public void MarkStale(int pairId)
    {
        if (_views.TryGetValue(pairId, out var v)) _views[pairId] = v with { IsSynced = false };
    }

    public BookView? Get(int pairId) => _views.GetValueOrDefault(pairId);
    public IReadOnlyList<BookView> All() => _views.Values.OrderBy(v => v.PairId).ToList();
}