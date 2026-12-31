using CEX_DEX_Parser.Models;
using System.Globalization;
using System.Text.Json;

namespace CEX_DEX_Parser.Services.ExchangeClients
{
    public class CoinbaseClient
    {
        private readonly HttpClient _http;
        private readonly ILogger<CoinbaseClient> _logger;

        // One request returns every product, so 21 symbols cost 1 call instead of about 32.
        // static: the client is scoped, so instance fields would be empty on every cycle
        private static readonly SemaphoreSlim CacheLock = new(1, 1);
        private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(10);   // must stay shorter than the 15 s scan
        private static Dictionary<string, (decimal Price, decimal BaseVolume)>? _cache;
        private static DateTime _checkedAt = DateTime.MinValue;

        public CoinbaseClient(IHttpClientFactory factory, ILogger<CoinbaseClient> logger)
        {
            _http = factory.CreateClient("Coinbase");
            _logger = logger;
        }

        public async Task<ExchangePrice?> GetPriceAsync(string symbol)
        {
            var products = await GetProductsAsync();
            if (products is null) return null;

            var baseAsset = symbol.Split('/')[0].ToUpperInvariant();

            // The USDT market first, then USD (many Coinbase pairs are USD-only)
            if (!products.TryGetValue($"{baseAsset}-USDT", out var p) &&
                !products.TryGetValue($"{baseAsset}-USD", out p))
            {
                _logger.LogDebug("Coinbase does not list {Asset}", baseAsset);
                return null;
            }

            return new ExchangePrice
            {
                Exchange = "Coinbase",
                Symbol = symbol,
                Price = p.Price,
                Volume24h = p.BaseVolume * p.Price,          // tokens -> USD
                Timestamp = DateTime.UtcNow
            };
        }

        private async Task<Dictionary<string, (decimal Price, decimal BaseVolume)>?> GetProductsAsync()
        {
            await CacheLock.WaitAsync();
            try
            {
                if (DateTime.UtcNow - _checkedAt < CacheTtl) return _cache;

                // Set before the call: after a failure the other symbols of this scan must not retry it
                _checkedAt = DateTime.UtcNow;
                _cache = null;

                using var res = await _http.GetAsync("/products/stats");
                if (!res.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Coinbase /products/stats -> HTTP {Status}", (int)res.StatusCode);
                    return null;
                }

                await using var stream = await res.Content.ReadAsStreamAsync();
                using var doc = await JsonDocument.ParseAsync(stream);
                return _cache = Parse(doc.RootElement);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Coinbase fetch failed: {Message}", ex.Message);
                return null;
            }
            finally
            {
                CacheLock.Release();
            }
        }

        /// <summary>Public for tests. Shape: { "BTC-USD": { "stats_24hour": { "last": "1", "volume": "2" } } }</summary>
        public static Dictionary<string, (decimal Price, decimal BaseVolume)> Parse(JsonElement root)
        {
            var result = new Dictionary<string, (decimal, decimal)>(StringComparer.OrdinalIgnoreCase);
            foreach (var product in root.EnumerateObject())
            {
                if (!product.Value.TryGetProperty("stats_24hour", out var s)) continue;
                if (Read(s, "last") is not { } last || last <= 0) continue;
                if (Read(s, "volume") is not { } volume || volume <= 0) continue;   // no trades today: the price is old
                result[product.Name] = (last, volume);
            }
            return result;
        }

        private static decimal? Read(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String &&
            decimal.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
    }
}