using System.Collections.Concurrent;
using CEX_DEX_Parser.Services.Watchlist;
using CEX_DEX_Parser.Watchdog.Books;

namespace CEX_DEX_Parser.Watchdog.Collectors;

public sealed record BookView(
    int PairId, string Venue, string Symbol, bool IsSynced,
    decimal? BestBid, decimal? BestAsk, decimal? Mid,
    decimal? SpreadBps, decimal? EffSpreadBps,
    decimal? BidDepthUsd, decimal? AskDepthUsd,                 // at the contract's band
    decimal? BidDepth1, decimal? AskDepth1,
    decimal? BidDepth2, decimal? AskDepth2,
    decimal? BidDepth5, decimal? AskDepth5,
    long LastUpdateId, DateTime UpdatedUtc);

public sealed class PairHealth
{
    public long Resyncs;           // fields, not properties, so Interlocked can use them
    public long LastMessageTicks;
}

public sealed class BookRegistry
{
    private readonly ConcurrentDictionary<int, WatchedPair> _pairs = new();
    private readonly ConcurrentDictionary<int, BookView> _views = new();
    private readonly ConcurrentDictionary<int, PairHealth> _health = new();

    public void Register(WatchedPair p)
    {
        _pairs[p.PairId] = p;
        _health.TryAdd(p.PairId, new PairHealth());
    }

    public IReadOnlyList<WatchedPair> Pairs() => _pairs.Values.OrderBy(p => p.PairId).ToList();

    public void Publish(WatchedPair p, OrderBook b) =>
        _views[p.PairId] = new BookView(
            p.PairId, p.VenueCode, p.VenueSymbol, b.IsValid,
            b.BestBid, b.BestAsk, b.Mid,
            b.SpreadBps, b.EffectiveSpreadBps(p.SpreadOrderSizeUsd),
            b.DepthUsd(Side.Bid, p.DepthBandPct), b.DepthUsd(Side.Ask, p.DepthBandPct),
            b.DepthUsd(Side.Bid, 1m), b.DepthUsd(Side.Ask, 1m),
            b.DepthUsd(Side.Bid, 2m), b.DepthUsd(Side.Ask, 2m),
            b.DepthUsd(Side.Bid, 5m), b.DepthUsd(Side.Ask, 5m),
            b.LastUpdateId, DateTime.UtcNow);

    public void MarkStale(int pairId)
    {
        if (_views.TryGetValue(pairId, out var v)) _views[pairId] = v with { IsSynced = false };
    }

    public BookView? Get(int pairId) => _views.GetValueOrDefault(pairId);
    public IReadOnlyList<BookView> All() => _views.Values.OrderBy(v => v.PairId).ToList();

    public void RecordMessage(int pairId)
    {
        if (_health.TryGetValue(pairId, out var h))
            Interlocked.Exchange(ref h.LastMessageTicks, DateTime.UtcNow.Ticks);
    }

    public void RecordResync(int pairId)
    {
        if (_health.TryGetValue(pairId, out var h)) Interlocked.Increment(ref h.Resyncs);
    }

    public long GetResyncs(int pairId) =>
        _health.TryGetValue(pairId, out var h) ? Interlocked.Read(ref h.Resyncs) : 0;

    public DateTime? GetLastMessageUtc(int pairId)
    {
        if (!_health.TryGetValue(pairId, out var h)) return null;
        var ticks = Interlocked.Read(ref h.LastMessageTicks);
        return ticks == 0 ? null : new DateTime(ticks, DateTimeKind.Utc);
    }
}