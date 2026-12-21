using System.Globalization;
using CEX_DEX_Parser.Watchdog.Books;

namespace CEX_DEX_Parser.Tests.Watchdog;

public class OrderBookTests
{
    private static PriceLevel L(decimal price, decimal qty) => new(price, qty);

    private static OrderBook Book(PriceLevel[] bids, PriceLevel[] asks, long updateId = 1)
    {
        var book = new OrderBook();
        book.ApplySnapshot(bids, asks, updateId);
        return book;
    }

    // ── Required ────────────────────────────────────────────────

    [Fact]
    public void EmptyBook_IsNotValid()
    {
        var book = new OrderBook();

        Assert.False(book.IsValid);
        Assert.Null(book.Mid);
        Assert.Null(book.SpreadBps);
        Assert.Null(book.DepthUsd(Side.Bid, 2m));
    }

    [Theory]
    [InlineData("1.01", "0.99")] // crossed
    [InlineData("1.00", "1.00")] // locked
    public void CrossedOrLockedBook_IsNotValid(string bid, string ask)
    {
        var book = Book(
            [L(decimal.Parse(bid, CultureInfo.InvariantCulture), 100m)],
            [L(decimal.Parse(ask, CultureInfo.InvariantCulture), 100m)]);

        Assert.False(book.IsValid);
        Assert.Null(book.Mid);
    }

    [Fact]
    public void Bid099_Ask101_GivesMid100_And200Bps()
    {
        var book = Book([L(0.99m, 100m)], [L(1.01m, 100m)]);

        Assert.True(book.IsValid);
        Assert.Equal(1.00m, book.Mid);
        Assert.Equal(200m, book.SpreadBps);
    }

    [Fact]
    public void LevelUpdatedToZero_Disappears()
    {
        var book = Book([L(0.99m, 100m), L(0.98m, 50m)], [L(1.01m, 100m)]);

        book.ApplyLevel(Side.Bid, 0.99m, 0m);

        Assert.Equal(0.98m, book.BestBid);
    }

    [Fact]
    public void DepthAt2Pct_CountsBidAt098_IgnoresBidAt097()
    {
        var book = Book(
            [L(0.99m, 1000m), L(0.98m, 1000m), L(0.97m, 1000m)],
            [L(1.01m, 1000m)]);

        // mid = 1.00, floor = 0.98 → 0.99×1000 + 0.98×1000
        Assert.Equal(1970m, book.DepthUsd(Side.Bid, 2m));
    }

    // ── Extra safety nets ───────────────────────────────────────

    [Fact]
    public void DepthAt2Pct_AskSide_IsSymmetric()
    {
        var book = Book(
            [L(0.99m, 1000m)],
            [L(1.01m, 1000m), L(1.02m, 1000m), L(1.03m, 1000m)]);

        // ceiling = 1.02 → 1.01×1000 + 1.02×1000
        Assert.Equal(2030m, book.DepthUsd(Side.Ask, 2m));
    }

    [Fact]
    public void BestPrices_AreHighestBidAndLowestAsk_RegardlessOfInputOrder()
    {
        var book = Book(
            [L(0.97m, 1m), L(0.99m, 1m), L(0.98m, 1m)],
            [L(1.03m, 1m), L(1.01m, 1m), L(1.02m, 1m)]);

        Assert.Equal(0.99m, book.BestBid);
        Assert.Equal(1.01m, book.BestAsk);
    }

    [Fact]
    public void Snapshot_ReplacesPreviousLevels_AndSetsUpdateId()
    {
        var book = Book([L(0.50m, 1m)], [L(0.60m, 1m)], updateId: 1);

        book.ApplySnapshot([L(0.99m, 1m)], [L(1.01m, 1m)], 42);

        Assert.Equal(0.99m, book.BestBid);
        Assert.Equal(1.01m, book.BestAsk);
        Assert.Equal(42, book.LastUpdateId);
    }

    [Fact]
    public void NegativeQuantity_Throws()
    {
        var book = new OrderBook();
        Assert.Throws<ArgumentOutOfRangeException>(() => book.ApplyLevel(Side.Bid, 1m, -1m));
    }

    [Fact]
    public void EffectiveSpread_SingleLevel_EqualsTopSpread()
    {
        var book = Book([L(0.99m, 10_000m)], [L(1.01m, 10_000m)]);
        Assert.Equal(200m, book.EffectiveSpreadBps(500m));
    }

    [Fact]
    public void EffectiveSpread_WalksTheBook()
    {
        // Buy $204: 100 @ 1.01 ($101) + 100 @ 1.03 ($103) → avg 1.02. Sell $204 @ 0.99. Mid 1.00.
        var book = Book([L(0.99m, 10_000m)], [L(1.01m, 100m), L(1.03m, 1_000m)]);
        Assert.Equal(300m, book.EffectiveSpreadBps(204m));
    }

    [Fact]
    public void EffectiveSpread_TooThin_IsNull()
    {
        var book = Book([L(0.99m, 10m)], [L(1.01m, 10m)]);
        Assert.Null(book.EffectiveSpreadBps(1_000m));
    }
}