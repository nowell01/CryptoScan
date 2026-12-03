using CEX_DEX_Parser.Models;
using CEX_DEX_Parser.Services;

namespace CEX_DEX_Parser.Tests.Services;

public class ArbitrageDetectorTests
{
    private readonly ArbitrageDetector _detector = new();

    private static PriceComparison Comparison(string symbol, decimal spreadPercent,
        params (string Exchange, decimal Price)[] prices) => new()
        {
            Symbol = symbol,
            SpreadPercent = spreadPercent,
            HighestExchange = prices.Length > 0 ? prices.MaxBy(p => p.Price).Exchange : "",
            LowestExchange = prices.Length > 0 ? prices.MinBy(p => p.Price).Exchange : "",
            Prices = prices.Select(p => new ExchangePrice
            {
                Exchange = p.Exchange,
                Symbol = symbol,
                Price = p.Price
            }).ToList()
        };

    [Fact]
    public void SpreadAboveThreshold_TriggersAlert()
    {
        var c = Comparison("TRX/USDT", 3.5m, ("Binance", 0.29m), ("PancakeSwap", 0.30015m));

        var alerts = _detector.Check(new[] { c });

        Assert.Single(alerts);
    }

    [Fact]
    public void SpreadExactlyAtThreshold_TriggersAlert()   // boundary is inclusive (>=)
    {
        var c = Comparison("BTC/USDT", 3.0m, ("Binance", 100m), ("OKX", 103m));

        Assert.Single(_detector.Check(new[] { c }));
    }

    [Fact]
    public void SpreadJustBelowThreshold_DoesNotTrigger()
    {
        var c = Comparison("BTC/USDT", 2.9999m, ("Binance", 100m), ("OKX", 102.999m));

        Assert.Empty(_detector.Check(new[] { c }));
    }

    [Fact]
    public void Alert_HasCorrectFields()
    {
        var c = Comparison("SHIB/USDT", 3.64m,
            ("OKX", 0.000003626m), ("PancakeSwap", 0.000003758m), ("Binance", 0.00000364m));

        var before = DateTime.UtcNow;
        var alert = _detector.Check(new[] { c }).Single();

        Assert.Equal("SHIB/USDT", alert.Symbol);
        Assert.Equal("PancakeSwap", alert.HighExchange);
        Assert.Equal("OKX", alert.LowExchange);
        Assert.Equal(0.000003758m, alert.HighPrice);   // tiny prices must survive untouched
        Assert.Equal(0.000003626m, alert.LowPrice);
        Assert.Equal(3.64m, alert.SpreadPercent);
        Assert.InRange(alert.TriggeredAt, before, DateTime.UtcNow);
        Assert.False(string.IsNullOrEmpty(alert.Id));
    }

    [Fact]
    public void MultipleComparisons_OnlyAboveThresholdTrigger()
    {
        var comparisons = new[]
        {
            Comparison("BTC/USDT", 0.07m, ("Binance", 100m), ("OKX", 100.07m)),
            Comparison("TRX/USDT", 3.7m,  ("Binance", 0.29m), ("PancakeSwap", 0.3007m)),
            Comparison("ETH/USDT", 0.1m,  ("Binance", 100m), ("OKX", 100.1m)),
            Comparison("PEPE/USDT", 5.1m, ("Binance", 0.0000034m), ("PancakeSwap", 0.0000036m)),
        };

        var symbols = _detector.Check(comparisons).Select(a => a.Symbol).ToList();

        Assert.Equal(new[] { "TRX/USDT", "PEPE/USDT" }, symbols);
    }

    [Fact]
    public void EachAlert_GetsUniqueId()
    {
        var comparisons = new[]
        {
            Comparison("TRX/USDT", 4m, ("A", 1m), ("B", 1.04m)),
            Comparison("PEPE/USDT", 4m, ("A", 1m), ("B", 1.04m)),
        };

        var ids = _detector.Check(comparisons).Select(a => a.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void EmptyInput_ReturnsEmpty()
    {
        Assert.Empty(_detector.Check(Array.Empty<PriceComparison>()));
    }

    [Fact]
    public void NoPrices_DoesNotThrow()   // regression: Prices.Max() on empty list used to throw
    {
        var c = Comparison("X/USDT", 10m);   // high spread but no prices

        var ex = Record.Exception(() => _detector.Check(new[] { c }));

        Assert.Null(ex);
    }

    [Fact]
    public void SinglePrice_NoAlert()   // one exchange can't form an arbitrage
    {
        var c = Comparison("APEX/USDT", 10m, ("Bybit", 0.12m));

        Assert.Empty(_detector.Check(new[] { c }));
    }
}