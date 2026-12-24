using CEX_DEX_Parser.Models;
using System.Globalization;
using System.Text.Json;

namespace CEX_DEX_Parser.Services.ExchangeClients
{
    public class BybitClient
    {
        private readonly HttpClient _http;
        private readonly ILogger<BybitClient> _logger;

        public BybitClient(IHttpClientFactory factory, ILogger<BybitClient> logger)
        {
            _http = factory.CreateClient("Bybit");
            _logger = logger;
        }

        public async Task<ExchangePrice?> GetPriceAsync(string symbol)
        {
            // Bybit V5 uses concatenated symbols: BTC/USDT -> BTCUSDT
            var bybitSymbol = symbol.Replace("/", "");
            try
            {
                var response = await _http.GetAsync(
                    $"/v5/market/tickers?category=spot&symbol={Uri.EscapeDataString(bybitSymbol)}");
                response.EnsureSuccessStatusCode();

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var root = doc.RootElement;

                // Bybit answers HTTP 200 even for errors; the real status is in retCode
                var retCode = root.GetProperty("retCode").GetInt32();
                if (retCode != 0)
                {
                    var retMsg = root.GetProperty("retMsg").GetString();
                    if (retMsg == "Not supported symbols")
                        _logger.LogDebug("Bybit does not list {Symbol} on spot", symbol);
                    else
                        _logger.LogWarning("Bybit error for {Symbol}: {Code} {Message}", symbol, retCode, retMsg);
                    return null;
                }

                if (!root.GetProperty("result").TryGetProperty("list", out var list) || list.GetArrayLength() == 0)
                {
                    _logger.LogDebug("Bybit: no spot ticker for {Symbol}", symbol);
                    return null;
                }

                var ticker = list[0];

                return new ExchangePrice
                {
                    Exchange = "Bybit",
                    Symbol = symbol,
                    Price = decimal.Parse(ticker.GetProperty("lastPrice").GetString()!, CultureInfo.InvariantCulture),
                    Volume24h = decimal.Parse(ticker.GetProperty("turnover24h").GetString()!, CultureInfo.InvariantCulture),
                    Timestamp = DateTime.UtcNow
                };
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Bybit fetch failed for {Symbol}: {Message}", symbol, ex.Message);
                return null;
            }
        }
    }
}
