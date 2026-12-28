using System.Globalization;
using System.Text.Json;
using CEX_DEX_Parser.Models;

namespace CEX_DEX_Parser.Services.ExchangeClients
{
    public readonly record struct Ticker(decimal Bid, decimal Ask, decimal VolumeUsd);

    /// <summary>
    /// Base for exchanges that return every ticker in one request.
    /// Registered as a singleton, so the cache can live in instance fields.
    /// </summary>
    public abstract class BulkTickerClient(IHttpClientFactory factory, ILogger logger)
    {
        // Below this 24h volume a quote is not a real market (HTX STRK: $681/day, 12% off everyone else)
        public const decimal MinVolumeUsd = 5_000m;

        private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(20);   // shorter than the 30 s scan
        private readonly SemaphoreSlim _lock = new(1, 1);
        private Dictionary<string, Ticker>? _cache;
        private DateTime _checkedAt = DateTime.MinValue;

        /// <summary>Display name, and also the named HttpClient and the ExchangeApis key.</summary>
        public abstract string Name { get; }
        protected abstract string Path { get; }

        /// <summary>Market names to try, best first. "BTC/USDT" arrives as baseAsset "BTC".</summary>
        protected abstract string[] MarketNames(string baseAsset);

        /// <summary>Turns the exchange's JSON into market name -> ticker. Public for tests.</summary>
        public abstract Dictionary<string, Ticker> Parse(JsonElement root);

        public async Task<ExchangePrice?> GetPriceAsync(string symbol)
        {
            var tickers = await GetTickersAsync();
            if (tickers is null) return null;

            var baseAsset = symbol.Split('/')[0].ToUpperInvariant();
            foreach (var market in MarketNames(baseAsset))
            {
                if (!tickers.TryGetValue(market, out var t)) continue;
                if (t.Bid <= 0 || t.Ask < t.Bid || t.VolumeUsd < MinVolumeUsd) continue;

                return new ExchangePrice
                {
                    Exchange = Name,
                    Symbol = symbol,
                    Price = (t.Bid + t.Ask) / 2,     // mid: the last trade can be old on quiet markets
                    Volume24h = t.VolumeUsd,
                    Timestamp = DateTime.UtcNow
                };
            }

            logger.LogDebug("{Exchange}: no usable market for {Symbol}", Name, symbol);
            return null;
        }

        private async Task<Dictionary<string, Ticker>?> GetTickersAsync()
        {
            await _lock.WaitAsync();
            try
            {
                if (DateTime.UtcNow - _checkedAt < CacheTtl) return _cache;

                // Set before the call: after a failure the other symbols of this scan must not retry it
                _checkedAt = DateTime.UtcNow;
                _cache = null;

                // New client per fetch: a singleton must not hold one HttpClient forever (stale DNS)
                using var http = factory.CreateClient(Name);
                using var res = await http.GetAsync(Path);
                res.EnsureSuccessStatusCode();

                await using var stream = await res.Content.ReadAsStreamAsync();
                using var doc = await JsonDocument.ParseAsync(stream);
                return _cache = Parse(doc.RootElement);
            }
            catch (Exception ex)
            {
                logger.LogWarning("{Exchange} fetch failed: {Message}", Name, ex.Message);
                return null;
            }
            finally
            {
                _lock.Release();
            }
        }

        // Accepts "1.23" (Gate, MEXC, Kraken) and 1.23 / 3.15e-06 (HTX). Anything else -> 0, which is rejected later
        protected static decimal Num(JsonElement e)
        {
            var text = e.ValueKind switch
            {
                JsonValueKind.String => e.GetString(),
                JsonValueKind.Number => e.GetRawText(),
                _ => null
            };
            return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0;
        }
    }
}