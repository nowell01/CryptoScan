using CEX_DEX_Parser.DTOs;
using CEX_DEX_Parser.Models;

namespace CEX_DEX_Parser.Mappers
{
    public static class PriceComparisonMapper
    {
        public static PriceComparisonDTO ToDto(PriceComparison c) => new()
        {
            Symbol = c.Symbol,
            Spread = c.Spread,
            SpreadPercent = c.SpreadPercent,
            HighestExchange = c.HighestExchange,
            LowestExchange = c.LowestExchange,
            Prices = c.Prices.Select(p => new ExchangePriceDTO
            {
                Exchange = p.Exchange,
                Symbol = p.Symbol,
                Price = p.Price,
                Volume24h = p.Volume24h,
                Timestamp = p.Timestamp
            }).ToList()
        };
    }
}