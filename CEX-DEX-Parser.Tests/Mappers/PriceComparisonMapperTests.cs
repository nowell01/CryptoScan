using CEX_DEX_Parser.Mappers;
using CEX_DEX_Parser.Models;

namespace CEX_DEX_Parser.Tests.Mappers;

public class PriceComparisonMapperTests
{
    [Fact]
    public void ToDto_CopiesAllFields()
    {
        var ts = new DateTime(2026, 12, 2, 6, 0, 0, DateTimeKind.Utc);
        var model = new PriceComparison
        {
            Symbol = "BTC/USDT",
            Spread = 41.91m,
            SpreadPercent = 0.07m,
            HighestExchange = "Coinbase",
            LowestExchange = "Hyperliquid",
            Prices =
            {
                new ExchangePrice { Exchange = "Coinbase", Symbol = "BTC/USDT", Price = 59943.41m, Volume24h = 1_623_701m, Timestamp = ts },
                new ExchangePrice { Exchange = "Hyperliquid", Symbol = "BTC/USDT", Price = 59901.5m, Volume24h = 4_173_590_101m, Timestamp = ts }
            }
        };

        var dto = PriceComparisonMapper.ToDto(model);

        Assert.Equal("BTC/USDT", dto.Symbol);
        Assert.Equal(41.91m, dto.Spread);
        Assert.Equal(0.07m, dto.SpreadPercent);
        Assert.Equal("Coinbase", dto.HighestExchange);
        Assert.Equal("Hyperliquid", dto.LowestExchange);
        Assert.Equal(2, dto.Prices.Count);
        Assert.Equal(59943.41m, dto.Prices[0].Price);
        Assert.Equal(1_623_701m, dto.Prices[0].Volume24h);
        Assert.Equal(ts, dto.Prices[1].Timestamp);
    }

    [Fact]
    public void ToDto_PreservesTinyPrices()   // SHIB/PEPE must not be rounded to 0
    {
        var model = new PriceComparison
        {
            Symbol = "SHIB/USDT",
            Prices = { new ExchangePrice { Exchange = "Binance", Symbol = "SHIB/USDT", Price = 0.00000364m } }
        };

        var dto = PriceComparisonMapper.ToDto(model);

        Assert.Equal(0.00000364m, dto.Prices[0].Price);
    }

    [Fact]
    public void ToDto_EmptyPrices_ReturnsEmptyList()
    {
        var dto = PriceComparisonMapper.ToDto(new PriceComparison { Symbol = "X/USDT" });
        Assert.Empty(dto.Prices);
    }
}