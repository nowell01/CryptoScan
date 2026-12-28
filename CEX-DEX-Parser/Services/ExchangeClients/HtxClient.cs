using System.Text.Json;

namespace CEX_DEX_Parser.Services.ExchangeClients
{
    public sealed class HtxClient(IHttpClientFactory factory, ILogger<HtxClient> logger)
        : BulkTickerClient(factory, logger)
    {
        public override string Name => "HTX";
        protected override string Path => "/market/tickers";
        protected override string[] MarketNames(string baseAsset) => [$"{baseAsset}USDT".ToLowerInvariant()];

        public override Dictionary<string, Ticker> Parse(JsonElement root)
        {
            // HTX answers HTTP 200 even for errors
            if (root.GetProperty("status").GetString() != "ok")
                throw new InvalidOperationException($"HTX error: {root.GetRawText()}");

            var result = new Dictionary<string, Ticker>();
            foreach (var t in root.GetProperty("data").EnumerateArray())
                result[t.GetProperty("symbol").GetString()!] = new Ticker(
                    Num(t.GetProperty("bid")),
                    Num(t.GetProperty("ask")),
                    Num(t.GetProperty("vol")));      // vol = USDT; "amount" is in coins
            return result;
        }
    }
}