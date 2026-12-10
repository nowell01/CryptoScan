using System.Numerics;
using System.Text.Json;
using CEX_DEX_Parser.Models;

namespace CEX_DEX_Parser.Services.ExchangeClients
{
    public class PancakeSwapClient
    {
        private readonly HttpClient _quote;        // swap.pancakeswap.com — prices
        private readonly HttpClient _dexScreener;  // DexScreener — volume only
        private readonly ILogger<PancakeSwapClient> _logger;

        private const string Usdt = "0x55d398326f99059fF775485246999027B3197955"; // BSC-USD
        private const int UsdtDecimals = 18;
        private const string Placeholder = "0x1111111111111111111111111111111111111111";

        private const decimal TradeSizeUsd = 500m;
        private const int MaxImpactBps = 100;          // >1% impact on either leg = too thin
        private const decimal MinRoundTrip = 0.97m;    // must get back >= 97% of the $500

        // BEP-20 token contract addresses on BNB Smart Chain
        private static readonly Dictionary<string, string> Tokens = new(StringComparer.OrdinalIgnoreCase)
        {
            { "BTC",  "0x7130d2A12B9BCbFAe4f2634d864A1Ee1Ce3Ead9c" }, // BTCB
            { "ETH",  "0x2170Ed0880ac9A755fd29B2688956BD959F933F8" },
            { "BNB",  "0xbb4CdB9CBd36B01bD1cBaEBF2De08d9173bc095c" }, // WBNB
            { "SOL",  "0x570A5D26f7765Ecb712C0924E4De545B89fD43dF" },
            { "ADA",  "0x3EE2200Efb3400fAbB9AacF31297cBdD1d435D47" },
            { "DOT",  "0x7083609fCE4d1d8Dc0C979AAb8c869Ea2C873402" },
            { "XRP",  "0x1D2F0da169ceB9fC7B3144628dB156f3F6c60dBE" },
            { "DOGE", "0xbA2aE424d960c26247Dd6c32edC70B295c744C43" },
            { "LTC",  "0x4338665CBB7B2485A8855A139b75D5e34AB0DB94" },
            { "AVAX", "0x1CE0c2827e2eF14D5C4f29a091d735A204794041" },
            { "AAVE", "0xfb6115445Bff7b52FeB98650C87f44907E58f802" },
            { "ARB",  "0xa050FFb3eEb8200eEB7F61ce34FF644420FD3522" },
            { "LINK", "0xF8A0BF9cF54Bb92F17374d9e9A321E6a111A51bD" },
            { "TRX",  "0xCE7de646e7208a4Ef112cb6ed5038FA6cC6b12E3" },
            // { "XLM",  "0x43c934A84a843fE4020B5f30347791d49d067b49" }, No possible routes
            { "SHIB", "0x2859e4544C4bB03966803b044A93563Bd2D0DD4D" },
            { "PEPE", "0x25d887Ce7a35172C62FeBFD67a1856F20FaEbb00" },

            // NOT ADDED — no official BEP-20 with real PancakeSwap liquidity:
            // SUI, APEX, STRK, TRUMP
        };

        public PancakeSwapClient(IHttpClientFactory factory, ILogger<PancakeSwapClient> logger)
        {
            _quote = factory.CreateClient("PancakeQuote");
            _dexScreener = factory.CreateClient("PancakeSwap");
            _logger = logger;
        }

        public async Task<ExchangePrice?> GetPriceAsync(string symbol)
        {
            var asset = symbol.Split('/')[0].ToUpperInvariant();
            if (!Tokens.TryGetValue(asset, out var token))
            {
                _logger.LogWarning("PancakeSwap: no BSC token mapped for {Asset}", asset);
                return null;
            }

            // Volume runs in parallel with the quotes; it never affects the price
            var volumeTask = GetVolumeUsdAsync(token);

            // Leg 1 - buy: $500 USDT -> token
            var usdtIn = new BigInteger(TradeSizeUsd) * BigInteger.Pow(10, UsdtDecimals);
            var buy = await QuoteAsync(Usdt, token, usdtIn);
            if (buy is null) return null;
            var (tokensOutRaw, buyImpact, tokenDecimals) = buy.Value;

            // Leg 2 - sell back: token -> USDT
            var sell = await QuoteAsync(token, Usdt, tokensOutRaw);
            if (sell is null) return null;
            var (usdtBackRaw, sellImpact, _) = sell.Value;

            var tokens = ToDecimal(tokensOutRaw, tokenDecimals);
            var usdtBack = ToDecimal(usdtBackRaw, UsdtDecimals);
            if (tokens <= 0 || usdtBack <= 0) return Reject(symbol, "zero output");

            // Trust checks
            if (buyImpact > MaxImpactBps || sellImpact > MaxImpactBps)
                return Reject(symbol, $"price impact buy {buyImpact} / sell {sellImpact} bps");

            var roundTrip = usdtBack / TradeSizeUsd;
            if (roundTrip < MinRoundTrip)
                return Reject(symbol, $"round trip returned {roundTrip:P2} of ${TradeSizeUsd}");

            var buyPrice = TradeSizeUsd / tokens;   // what you pay per token
            var sellPrice = usdtBack / tokens;      // what you get per token
            var mid = (buyPrice + sellPrice) / 2;

            _logger.LogDebug("PancakeSwap {Symbol}: buy {Buy} sell {Sell} mid {Mid}",
                symbol, buyPrice, sellPrice, mid);

            return new ExchangePrice
            {
                Exchange = "PancakeSwap",
                Symbol = symbol,
                Price = mid,
                Volume24h = await volumeTask,
                Timestamp = DateTime.UtcNow
            };
        }

        // Returns (outputAmountRaw, priceImpactBps, outputTokenDecimals)
        private async Task<(BigInteger Out, int ImpactBps, int OutDecimals)?> QuoteAsync(
            string tokenIn, string tokenOut, BigInteger amountRaw)
        {
            try
            {
                var url = $"/v1/quote?chainId=56&tokenIn={tokenIn}&tokenOut={tokenOut}" +
                          $"&amount={amountRaw}&recipient={Placeholder}&slippageTolerance=0.005";

                using var res = await _quote.GetAsync(url);
                if (!res.IsSuccessStatusCode)
                {
                    if ((int)res.StatusCode == 404)
                        _logger.LogDebug("Pancake quote {In}->{Out}: no route", tokenIn, tokenOut);
                    else
                        _logger.LogWarning("Pancake quote {In}->{Out}: HTTP {Status}", tokenIn, tokenOut, (int)res.StatusCode);
                    return null;
                }

                using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
                if (!doc.RootElement.TryGetProperty("best", out var best)) return null;

                var outRaw = BigInteger.Parse(best.GetProperty("outputAmount").GetString()!);
                // Use market impact without the pool fee; fall back to the fee-inclusive value
                var impact = best.TryGetProperty("priceImpactBpsWithoutFee", out var noFee)
                    ? noFee.GetInt32()
                    : best.GetProperty("priceImpactBps").GetInt32();

                // Decimals of the output token = last token in the route path
                var path = best.GetProperty("agg").GetProperty("routes")[0].GetProperty("path");
                var outDecimals = path[path.GetArrayLength() - 1].GetProperty("decimals").GetInt32();

                return (outRaw, impact, outDecimals);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Pancake quote failed {In}->{Out}: {Message}", tokenIn, tokenOut, ex.Message);
                return null;
            }
        }

        // Total 24h USD volume across all PancakeSwap BSC pairs containing the token.
        // Volume only — never used for price. Failure returns 0 and never blocks the price.
        private async Task<decimal> GetVolumeUsdAsync(string address)
        {
            try
            {
                using var res = await _dexScreener.GetAsync($"/latest/dex/tokens/{address}");
                if (!res.IsSuccessStatusCode) return 0;

                using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
                if (!doc.RootElement.TryGetProperty("pairs", out var pairs) ||
                    pairs.ValueKind != JsonValueKind.Array)
                    return 0;

                decimal total = 0;
                foreach (var p in pairs.EnumerateArray())
                {
                    if (!p.TryGetProperty("chainId", out var c) || c.GetString() != "bsc") continue;
                    if (!p.TryGetProperty("dexId", out var d) ||
                        !(d.GetString() ?? "").StartsWith("pancakeswap", StringComparison.OrdinalIgnoreCase)) continue;

                    if (p.TryGetProperty("volume", out var v) &&
                        v.TryGetProperty("h24", out var h) &&
                        h.ValueKind == JsonValueKind.Number)
                        total += h.GetDecimal();
                }
                return total;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("DexScreener volume failed for {Address}: {Message}", address, ex.Message);
                return 0;
            }
        }

        private ExchangePrice? Reject(string symbol, string reason)
        {
            _logger.LogWarning("PancakeSwap {Symbol}: price UNTRUSTED - {Reason}", symbol, reason);
            return null;
        }

        private static decimal ToDecimal(BigInteger raw, int decimals) =>
            (decimal)raw / (decimal)BigInteger.Pow(10, decimals);
    }
}