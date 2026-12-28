using System.Text.Json;

namespace CEX_DEX_Parser.Services.ExchangeClients
{
    public sealed class GateClient(IHttpClientFactory factory, ILogger<GateClient> logger)
        : BulkTickerClient(factory, logger)
    {
        public override string Name => "Gate";
        protected override string Path => "/api/v4/spot/tickers";
        protected override string[] MarketNames(string baseAsset) => [$"{baseAsset}_USDT"];

        public override Dictionary<string, Ticker> Parse(JsonElement root)
        {
            var result = new Dictionary<string, Ticker>();
            foreach (var t in root.EnumerateArray())
                result[t.GetProperty("currency_pair").GetString()!] = new Ticker(
                    Num(t.GetProperty("highest_bid")),
                    Num(t.GetProperty("lowest_ask")),
                    Num(t.GetProperty("quote_volume")));
            return result;
        }
    }
}