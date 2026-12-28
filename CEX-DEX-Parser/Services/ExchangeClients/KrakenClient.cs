using System.Text.Json;

namespace CEX_DEX_Parser.Services.ExchangeClients
{
    public sealed class KrakenClient(IHttpClientFactory factory, ILogger<KrakenClient> logger)
        : BulkTickerClient(factory, logger)
    {
        public override string Name => "Kraken";

        // assetVersion=1 gives readable names (BTC/USD) instead of the legacy ones (XXBTZUSD)
        protected override string Path => "/0/public/Ticker?assetVersion=1";

        // USD first: that is where Kraken's volume is, and about half of our coins have no USDT market
        protected override string[] MarketNames(string baseAsset) => [$"{baseAsset}/USD", $"{baseAsset}/USDT"];

        public override Dictionary<string, Ticker> Parse(JsonElement root)
        {
            // Kraken answers HTTP 200 even for errors
            if (root.GetProperty("error").GetArrayLength() > 0)
                throw new InvalidOperationException($"Kraken error: {root.GetProperty("error")}");

            var result = new Dictionary<string, Ticker>();
            foreach (var market in root.GetProperty("result").EnumerateObject())
            {
                var t = market.Value;
                result[market.Name] = new Ticker(
                    Num(t.GetProperty("b")[0]),
                    Num(t.GetProperty("a")[0]),
                    Num(t.GetProperty("v")[1]) * Num(t.GetProperty("p")[1]));   // coins × 24h average price = USD
            }
            return result;
        }
    }
}