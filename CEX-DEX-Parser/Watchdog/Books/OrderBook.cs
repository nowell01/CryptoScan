namespace CEX_DEX_Parser.Watchdog.Books;

/// <summary>
/// Local copy of one market's order book. Not thread-safe: one book per pair,
/// owned by a single collector loop.
/// </summary>
public sealed class OrderBook
{
    private static readonly IComparer<decimal> Descending =
        Comparer<decimal>.Create((a, b) => b.CompareTo(a));

    // price -> quantity
    private readonly SortedDictionary<decimal, decimal> _bids = new(Descending); // highest first
    private readonly SortedDictionary<decimal, decimal> _asks = new();           // lowest first

    public long LastUpdateId { get; private set; }

    public decimal? BestBid => _bids.Count > 0 ? _bids.Keys.First() : null;
    public decimal? BestAsk => _asks.Count > 0 ? _asks.Keys.First() : null;

    public bool IsValid => BestBid is { } bid && BestAsk is { } ask && bid < ask;

    public decimal? Mid => IsValid ? (BestBid!.Value + BestAsk!.Value) / 2m : null;

    public decimal? SpreadBps =>
        Mid is { } mid ? (BestAsk!.Value - BestBid!.Value) / mid * 10_000m : null;

    public void ApplySnapshot(IEnumerable<PriceLevel> bids, IEnumerable<PriceLevel> asks, long lastUpdateId)
    {
        _bids.Clear();
        _asks.Clear();

        foreach (var level in bids) ApplyLevel(Side.Bid, level.Price, level.Quantity);
        foreach (var level in asks) ApplyLevel(Side.Ask, level.Price, level.Quantity);

        LastUpdateId = lastUpdateId;
    }

    public void ApplyLevel(Side side, decimal price, decimal qty)
    {
        if (price <= 0) throw new ArgumentOutOfRangeException(nameof(price), price, "Price must be positive.");
        if (qty < 0) throw new ArgumentOutOfRangeException(nameof(qty), qty, "Quantity cannot be negative.");

        var levels = side == Side.Bid ? _bids : _asks;

        if (qty == 0) levels.Remove(price);
        else levels[price] = qty;
    }

    public decimal? DepthUsd(Side side, decimal bandPct)
    {
        if (bandPct <= 0) throw new ArgumentOutOfRangeException(nameof(bandPct), bandPct, "Band must be positive.");
        if (Mid is not { } mid) return null;

        var total = 0m;

        if (side == Side.Bid)
        {
            var floor = mid * (1m - bandPct / 100m);
            foreach (var (price, qty) in _bids)
            {
                if (price < floor) break;   // sorted best-first: everything after is further away
                total += price * qty;
            }
        }
        else
        {
            var ceiling = mid * (1m + bandPct / 100m);
            foreach (var (price, qty) in _asks)
            {
                if (price > ceiling) break;
                total += price * qty;
            }
        }

        return total;
    }
    public void ApplyDelta(DepthDelta delta)
    {
        foreach (var l in delta.Bids) ApplyLevel(Side.Bid, l.Price, l.Quantity);
        foreach (var l in delta.Asks) ApplyLevel(Side.Ask, l.Price, l.Quantity);
        LastUpdateId = delta.LastId;
    }

    /// <summary>
    /// Spread a trader pays to buy AND sell <paramref name="orderUsd"/> worth right now,
    /// walking down the book. Null if the book is invalid or too thin to fill the order.
    /// </summary>
    public decimal? EffectiveSpreadBps(decimal orderUsd)
    {
        if (orderUsd <= 0) throw new ArgumentOutOfRangeException(nameof(orderUsd), orderUsd, "Order size must be positive.");
        if (Mid is not { } mid) return null;

        var buy = AvgFillPrice(_asks, orderUsd);
        var sell = AvgFillPrice(_bids, orderUsd);
        if (buy is null || sell is null) return null;

        return (buy.Value - sell.Value) / mid * 10_000m;
    }

    private static decimal? AvgFillPrice(SortedDictionary<decimal, decimal> levels, decimal orderUsd)
    {
        decimal remainingUsd = orderUsd, qty = 0;
        foreach (var (price, size) in levels)          // best price first on either side
        {
            var levelUsd = price * size;
            if (levelUsd >= remainingUsd)
            {
                qty += remainingUsd / price;
                return orderUsd / qty;                 // average price = USD spent / tokens received
            }
            qty += size;
            remainingUsd -= levelUsd;
        }
        return null;                                   // not enough liquidity for this order
    }
}