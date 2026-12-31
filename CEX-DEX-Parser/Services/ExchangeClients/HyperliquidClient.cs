using System.Globalization;
using System.Text;
using System.Text.Json;
using CEX_DEX_Parser.Models;

namespace CEX_DEX_Parser.Services.ExchangeClients
{
    public class HyperliquidClient
    {
        private readonly HttpClient _http;
        private readonly ILogger<HyperliquidClient> _logger;

        // One fetch serves all symbols for 30s
        private static readonly SemaphoreSlim CacheLock = new(1, 1);
        private static Dictionary<string, (decimal Price, decimal Volume)>? _cache;
        private static DateTime _cacheTime = DateTime.MinValue;
        private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(10);   // must stay shorter than the 15 s scan

        // Hyperliquid lists some small-priced coins in units of 1000 (kPEPE = 1000 PEPE)
        private static readonly Dictionary<string, string> KAssets = new(StringComparer.OrdinalIgnoreCase)
        {
            { "PEPE", "kPEPE" },
            { "SHIB", "kSHIB" },
        };

        public HyperliquidClient(IHttpClientFactory factory, ILogger<HyperliquidClient> logger)
        {
            _http = factory.CreateClient("Hyperliquid");
            _logger = logger;
        }

        public async Task<ExchangePrice?> GetPriceAsync(string symbol)
        {
            var baseAsset = symbol.Split('/')[0].ToUpperInvariant();

            var markets = await GetMarketsAsync();
            if (markets is null) return null;

            decimal price, volume;
            if (markets.TryGetValue(baseAsset, out var m))
            {
                (price, volume) = m;
            }
            else if (KAssets.TryGetValue(baseAsset, out var kName) && markets.TryGetValue(kName, out var k))
            {
                price = k.Price / 1000m;   // kPEPE price is per 1000 PEPE
                volume = k.Volume;         // notional USD volume — no scaling needed
            }
            else
            {
                _logger.LogDebug("Hyperliquid does not list {Asset}", baseAsset);
                return null;
            }

            return new ExchangePrice
            {
                Exchange = "Hyperliquid",
                Symbol = symbol,
                Price = price,
                Volume24h = volume,
                Timestamp = DateTime.UtcNow
            };
        }

        private async Task<Dictionary<string, (decimal Price, decimal Volume)>?> GetMarketsAsync()
        {
            if (_cache != null && DateTime.UtcNow - _cacheTime < CacheTtl) return _cache;

            await CacheLock.WaitAsync();
            try
            {
                // another caller may have refreshed while we waited
                if (_cache != null && DateTime.UtcNow - _cacheTime < CacheTtl) return _cache;

                var body = new StringContent("{\"type\":\"metaAndAssetCtxs\"}", Encoding.UTF8, "application/json");
                using var res = await _http.PostAsync("/info", body);
                res.EnsureSuccessStatusCode();

                using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
                // Response: [ { universe: [ {name, ...}, ... ] }, [ {midPx, markPx, dayNtlVlm, ...}, ... ] ]
                var universe = doc.RootElement[0].GetProperty("universe");
                var ctxs = doc.RootElement[1];

                var result = new Dictionary<string, (decimal, decimal)>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < universe.GetArrayLength() && i < ctxs.GetArrayLength(); i++)
                {
                    var name = universe[i].GetProperty("name").GetString();
                    if (string.IsNullOrEmpty(name)) continue;

                    // Delisted markets stay in the list with a frozen price: skip them
                    if (universe[i].TryGetProperty("isDelisted", out var delisted) && delisted.ValueKind == JsonValueKind.True)
                        continue;

                    var ctx = ctxs[i];
                    // No mid price means one side of the book is empty, so nobody can trade at this price
                    var px = ReadDecimal(ctx, "midPx");
                    if (px is not > 0) continue;

                    result[name] = (px.Value, ReadDecimal(ctx, "dayNtlVlm") ?? 0);
                }

                _cache = result;
                _cacheTime = DateTime.UtcNow;
                return _cache;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Hyperliquid fetch failed: {Message}", ex.Message);
                return null;
            }
            finally
            {
                CacheLock.Release();
            }
        }

        private static decimal? ReadDecimal(JsonElement el, string prop) =>
            el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String &&
            decimal.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
                ? d : null;
    }
}