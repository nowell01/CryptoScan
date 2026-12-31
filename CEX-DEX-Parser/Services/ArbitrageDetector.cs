using CEX_DEX_Parser.Models;

namespace CEX_DEX_Parser.Services
{
    public class ArbitrageDetector
    {
        // Fixed threshold: alert when spread exceeds 3%
        private const decimal SpreadThresholdPercent = 3.0m;

        // Below this 24h volume there is too little to trade. The price still shows on the dashboard.
        public const decimal MinAlertVolumeUsd = 50_000m;
        public List<AlertLog> Check(IEnumerable<PriceComparison> comparisons)
        {
            var triggered = new List<AlertLog>();

            foreach (var comparison in comparisons)
            {
                // Recompute high, low and spread from liquid exchanges only: one dead market
                // must neither trigger an alert nor hide a real one between the others.
                var liquid = PriceComparisonCalculator.Build(
                    comparison.Symbol,
                    comparison.Prices.Where(p => p.Volume24h >= MinAlertVolumeUsd));

                if (liquid is null || liquid.SpreadPercent < SpreadThresholdPercent) continue;

                triggered.Add(new AlertLog
                {
                    Id = Guid.NewGuid().ToString(),
                    Symbol = liquid.Symbol,
                    HighExchange = liquid.HighestExchange,
                    LowExchange = liquid.LowestExchange,
                    HighPrice = liquid.Prices.Max(p => p.Price),
                    LowPrice = liquid.Prices.Min(p => p.Price),
                    SpreadPercent = liquid.SpreadPercent,
                    TriggeredAt = DateTime.UtcNow
                });
            }

            return triggered;
        }
    }
}
