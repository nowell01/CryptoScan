using CEX_DEX_Parser.Models;
using CEX_DEX_Parser.Services;

namespace CEX_DEX_Parser.Tests.Services;

public class PriceComparisonCalculatorTests
{
    private static ExchangePrice P(string exchange, decimal price) =>
        new() { Exchange = exchange, Symbol = "BTC/USDT", Price = price };

    [Fact]
    public void ComputesSpreadAndPercent()
    {
        var c = PriceComparisonCalculator.Build("BTC/USDT", new[] { P("Binance", 100m), P("OKX", 103m) })!;

        Assert.Equal(3m, c.Spread);
        Assert.Equal(3.0000m, c.SpreadPercent);   // (103-100)/100*100
        Assert.Equal("OKX", c.HighestExchange);
        Assert.Equal("Binance", c.LowestExchange);
    }

    [Fact]
    public void PercentIsRelativeToLowestPrice()
    {
        // 50 -> 60 is 20% of the low (not 16.67% of the high)
        var c = PriceComparisonCalculator.Build("X/USDT", new[] { P("A", 60m), P("B", 50m) })!;

        Assert.Equal(20.0000m, c.SpreadPercent);
    }

    [Fact]
    public void RoundsPercentToFourDecimals()
    {
        var c = PriceComparisonCalculator.Build("X/USDT", new[] { P("A", 3m), P("B", 3.1m) })!;

        Assert.Equal(3.3333m, c.SpreadPercent);   // 0.1/3*100 = 3.33333...
    }

    [Fact]
    public void PicksExtremesAmongManyExchanges()
    {
        var c = PriceComparisonCalculator.Build("BTC/USDT", new[]
        {
            P("Binance", 59935.51m), P("Coinbase", 59943.41m), P("KuCoin", 59935.3m),
            P("Hyperliquid", 59901.5m), P("OKX", 59928.6m)
        })!;

        Assert.Equal("Coinbase", c.HighestExchange);
        Assert.Equal("Hyperliquid", c.LowestExchange);
        Assert.Equal(41.91m, c.Spread);
        Assert.Equal(5, c.Prices.Count);
    }

    [Fact]
    public void IgnoresNullPrices()
    {
        var c = PriceComparisonCalculator.Build("BTC/USDT",
            new ExchangePrice?[] { P("Binance", 100m), null, P("OKX", 101m), null })!;

        Assert.Equal(2, c.Prices.Count);
        Assert.Equal(1.0000m, c.SpreadPercent);
    }

    [Fact]
    public void IgnoresZeroAndNegativePrices()   // regression: a 0 price used to hide real spreads
    {
        var c = PriceComparisonCalculator.Build("TRX/USDT", new[]
        {
            P("Binance", 0.29m), P("Broken", 0m), P("Weird", -1m), P("PancakeSwap", 0.30m)
        })!;

        Assert.Equal(2, c.Prices.Count);
        Assert.Equal("Binance", c.LowestExchange);
        Assert.Equal(3.4483m, c.SpreadPercent);   // 0.01/0.29*100
    }

    [Fact]
    public void HandlesTinyPricesWithoutPrecisionLoss()
    {
        var c = PriceComparisonCalculator.Build("SHIB/USDT",
            new[] { P("OKX", 0.000003626m), P("PancakeSwap", 0.000003758m) })!;

        Assert.Equal(0.000000132m, c.Spread);
        Assert.Equal(3.6404m, c.SpreadPercent);
    }

    [Fact]
    public void FewerThanTwoValidPrices_ReturnsNull()
    {
        Assert.Null(PriceComparisonCalculator.Build("X/USDT", new[] { P("A", 100m) }));
        Assert.Null(PriceComparisonCalculator.Build("X/USDT", new[] { P("A", 100m), P("B", 0m) }));
        Assert.Null(PriceComparisonCalculator.Build("X/USDT", Array.Empty<ExchangePrice>()));
    }

    [Fact]
    public void EqualPrices_ZeroSpread()
    {
        var c = PriceComparisonCalculator.Build("X/USDT", new[] { P("A", 70.45m), P("B", 70.45m) })!;

        Assert.Equal(0m, c.Spread);
        Assert.Equal(0m, c.SpreadPercent);
    }
}