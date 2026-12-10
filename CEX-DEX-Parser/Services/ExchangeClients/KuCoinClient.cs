using CEX_DEX_Parser.Models;
using System.Globalization;
using System.Text.Json;

namespace CEX_DEX_Parser.Services.ExchangeClients
{
    public class KuCoinClient
    {
        private readonly HttpClient _http;
        private readonly ILogger<KuCoinClient> _logger;

        public KuCoinClient(IHttpClientFactory factory, ILogger<KuCoinClient> logger)
        {
            _http = factory.CreateClient("KuCoin");
            _logger = logger;
        }

        public async Task<ExchangePrice?> GetPriceAsync(string symbol)
        {
            // KuCoin uses dash separator: BTC/USDT -> BTC-USDT
            var kuCoinSymbol = symbol.Replace("/", "-");
            try
            {
                var response = await _http.GetAsync($"/api/v1/market/stats?symbol={Uri.EscapeDataString(kuCoinSymbol)}");
                response.EnsureSuccessStatusCode();

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var data = doc.RootElement.GetProperty("data");
                var last = data.GetProperty("last").GetString();

                if (string.IsNullOrEmpty(last)) return null;      // unknown symbol -> null fields

                var volValue = data.GetProperty("volValue").GetString();

                return new ExchangePrice
                {
                    Exchange = "KuCoin",
                    Symbol = symbol,
                    Price = decimal.Parse(last, CultureInfo.InvariantCulture),
                    Volume24h = string.IsNullOrEmpty(volValue) ? 0 : decimal.Parse(volValue, CultureInfo.InvariantCulture),
                    Timestamp = DateTime.UtcNow
                };
            }
            catch (Exception ex)
            {
                _logger.LogWarning("KuCoin fetch failed for {Symbol}: {Message}", symbol, ex.Message);
                return null;
            }
        }
    }
}
