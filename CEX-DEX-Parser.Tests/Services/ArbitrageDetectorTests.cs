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
                Price = p.Price,
                Volume24h = 1_000_000m
            }).ToList()
        };

    [Fact]
    public void SpreadAboveThreshold_TriggersAlert()
    {
        var c = Comparison("TRX/USDT", 3.5m, ("Binance", 0.29m), ("MEXC", 0.30015m));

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
        var c = Comparison("SHIB/USDT", 3.6404m,
            ("OKX", 0.000003626m), ("HTX", 0.000003758m), ("Binance", 0.00000364m));

        var before = DateTime.UtcNow;
        var alert = _detector.Check(new[] { c }).Single();

        Assert.Equal("SHIB/USDT", alert.Symbol);
        Assert.Equal("HTX", alert.HighExchange);
        Assert.Equal("OKX", alert.LowExchange);
        Assert.Equal(0.000003758m, alert.HighPrice);   // tiny prices must survive untouched
        Assert.Equal(0.000003626m, alert.LowPrice);
        Assert.Equal(3.6404m, alert.SpreadPercent);
        Assert.InRange(alert.TriggeredAt, before, DateTime.UtcNow);
        Assert.False(string.IsNullOrEmpty(alert.Id));
    }

    [Fact]
    public void MultipleComparisons_OnlyAboveThresholdTrigger()
    {
        var comparisons = new[]
        {
            Comparison("BTC/USDT", 0.07m, ("Binance", 100m), ("OKX", 100.07m)),
            Comparison("TRX/USDT", 3.7m,  ("Binance", 0.29m), ("MEXC", 0.3007m)),
            Comparison("ETH/USDT", 0.1m,  ("Binance", 100m), ("OKX", 100.1m)),
            Comparison("PEPE/USDT", 5.1m, ("Binance", 0.0000034m), ("MEXC", 0.0000036m)),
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

    private static ExchangePrice P(string exchange, decimal price, decimal volume) =>
    new() { Exchange = exchange, Symbol = "STRK/USDT", Price = price, Volume24h = volume };

    [Fact]
    public void LowVolumeExchange_DoesNotTrigger()   // real HTX STRK case, Dec 30: 45% spread on $6.9K a day
    {
        var c = PriceComparisonCalculator.Build("STRK/USDT",
            [P("Hyperliquid", 0.08149m, 42_950_000m), P("Binance", 0.08132m, 58_860_000m), P("HTX", 0.0559m, 6_900m)])!;

        Assert.Equal("HTX", c.LowestExchange);   // the dashboard still shows it
        Assert.Empty(_detector.Check([c]));
    }

    [Fact]
    public void LowVolumeExchange_DoesNotHideARealSpread()
    {
        var c = PriceComparisonCalculator.Build("STRK/USDT",
            [P("Bybit", 0.084m, 17_000_000m), P("Binance", 0.080m, 58_000_000m), P("HTX", 0.0559m, 6_900m)])!;

        var alert = Assert.Single(_detector.Check([c]));

        Assert.Equal("Binance", alert.LowExchange);
        Assert.Equal(5m, alert.SpreadPercent);
    }
}