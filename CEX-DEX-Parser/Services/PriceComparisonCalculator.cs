using CEX_DEX_Parser.Models;

namespace CEX_DEX_Parser.Services
{
    public static class PriceComparisonCalculator
    {
        /// <summary>
        /// Builds a comparison from raw exchange prices. Ignores null and non-positive prices.
        /// Returns null when fewer than two valid prices remain.
        /// </summary>
        public static PriceComparison? Build(string symbol, IEnumerable<ExchangePrice?> raw)
        {
            var prices = raw
                .Where(p => p is not null && p.Price > 0)
                .Cast<ExchangePrice>()
                .ToList();

            if (prices.Count < 2) return null;

            var highest = prices.MaxBy(p => p.Price)!;
            var lowest = prices.MinBy(p => p.Price)!;
            var spread = highest.Price - lowest.Price;
            var spreadPercent = spread / lowest.Price * 100;

            return new PriceComparison
            {
                Symbol = symbol,
                Prices = prices,
                Spread = spread,
                SpreadPercent = Math.Round(spreadPercent, 4),
                HighestExchange = highest.Exchange,
                LowestExchange = lowest.Exchange
            };
        }
    }
}