using CEX_DEX_Parser.Models;
using System.Globalization;
using System.Text.Json;

namespace CEX_DEX_Parser.Services.ExchangeClients
{
    public class CoinbaseClient
    {
        private readonly HttpClient _http;
        private readonly ILogger<CoinbaseClient> _logger;

        public CoinbaseClient(IHttpClientFactory factory, ILogger<CoinbaseClient> logger)
        {
            _http = factory.CreateClient("Coinbase");
            _logger = logger;
        }

        public async Task<ExchangePrice?> GetPriceAsync(string symbol)
        {
            var baseAsset = Uri.EscapeDataString(symbol.Split('/')[0].ToUpperInvariant());
            // Try the USDT market first, fall back to USD (many Coinbase pairs are USD-only)
            foreach (var product in new[] { $"{baseAsset}-USDT", $"{baseAsset}-USD" })
            {
                try
                {
                    using var res = await _http.GetAsync($"/products/{product}/ticker");
                    if (!res.IsSuccessStatusCode)
                    {
                        var body = await res.Content.ReadAsStringAsync();
                        _logger.LogWarning("Coinbase {Url} -> HTTP {Status}: {Body}",
                            new Uri(_http.BaseAddress!, $"/products/{product}/ticker"), (int)res.StatusCode, body);
                        continue;
                    }

                    using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
                    var root = doc.RootElement;
                    var price = decimal.Parse(root.GetProperty("price").GetString()!, CultureInfo.InvariantCulture);
                    var baseVol = decimal.Parse(root.GetProperty("volume").GetString()!, CultureInfo.InvariantCulture);

                    return new ExchangePrice
                    {
                        Exchange = "Coinbase",
                        Symbol = symbol,
                        Price = price,
                        Volume24h = baseVol * price,                 // tokens -> USD
                        Timestamp = DateTime.UtcNow
                    };
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("Coinbase fetch failed for {Product}: {Message}", product, ex.Message);
                }
            }
            return null;
        }
    }
}
