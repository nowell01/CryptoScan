using System.Text.Json;

namespace CEX_DEX_Parser.Services.ExchangeClients
{
    public sealed class MexcClient(IHttpClientFactory factory, ILogger<MexcClient> logger)
        : BulkTickerClient(factory, logger)
    {
        public override string Name => "MEXC";
        protected override string Path => "/api/v3/ticker/24hr";
        protected override string[] MarketNames(string baseAsset) => [$"{baseAsset}USDT"];

        public override Dictionary<string, Ticker> Parse(JsonElement root)
        {
            var result = new Dictionary<string, Ticker>();
            foreach (var t in root.EnumerateArray())
                result[t.GetProperty("symbol").GetString()!] = new Ticker(
                    Num(t.GetProperty("bidPrice")),
                    Num(t.GetProperty("askPrice")),
                    Num(t.GetProperty("quoteVolume")));
            return result;
        }
    }
}