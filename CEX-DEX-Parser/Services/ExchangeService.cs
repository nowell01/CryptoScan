using CEX_DEX_Parser.Models;
using CEX_DEX_Parser.Services.ExchangeClients;

namespace CEX_DEX_Parser.Services
{
    public class ExchangeService
    {
        private readonly BinanceClient _binance;
        private readonly CoinbaseClient _coinbase;
        private readonly KuCoinClient _kuCoin;
        private readonly BybitClient _bybit;
        private readonly OkxClient _okx;
        private readonly HyperliquidClient _hyperliquid;
        private readonly IEnumerable<BulkTickerClient> _bulkClients;
        private readonly ILogger<ExchangeService> _logger;

        public ExchangeService(
            BinanceClient binance,
            CoinbaseClient coinbase,
            KuCoinClient kuCoin,
            BybitClient bybit,
            OkxClient okx,
            HyperliquidClient hyperliquid,
            IEnumerable<BulkTickerClient> bulkClients,
            ILogger<ExchangeService> logger)
        {
            _binance = binance;
            _coinbase = coinbase;
            _kuCoin = kuCoin;
            _bybit = bybit;
            _okx = okx;
            _hyperliquid = hyperliquid;
            _bulkClients = bulkClients;
            _logger = logger;
        }

        public async Task<PriceComparison?> GetComparisonAsync(string symbol)
        {
            var tasks = new List<Task<ExchangePrice?>>
            {
                SafeGet("Binance",     () => _binance.GetPriceAsync(symbol)),
                SafeGet("Coinbase",    () => _coinbase.GetPriceAsync(symbol)),
                SafeGet("KuCoin",      () => _kuCoin.GetPriceAsync(symbol)),
                SafeGet("Bybit",       () => _bybit.GetPriceAsync(symbol)),
                SafeGet("OKX",         () => _okx.GetPriceAsync(symbol)),
                SafeGet("Hyperliquid", () => _hyperliquid.GetPriceAsync(symbol))
            };
            tasks.AddRange(_bulkClients.Select(c => SafeGet(c.Name, () => c.GetPriceAsync(symbol))));

            var results = await Task.WhenAll(tasks);
            var comparison = PriceComparisonCalculator.Build(symbol, results);

            if (comparison is null)
                _logger.LogWarning("Not enough valid exchange data for {Symbol}", symbol);

            return comparison;
        }

        // One failing exchange must never take down the whole symbol
        private async Task<ExchangePrice?> SafeGet(string exchange, Func<Task<ExchangePrice?>> fetch)
        {
            try
            {
                return await fetch();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "{Exchange} threw unexpectedly", exchange);
                return null;
            }
        }

        public async Task<List<PriceComparison>> GetAllComparisonsAsync(IEnumerable<string> symbols)
        {
            var tasks = symbols.Select(GetComparisonAsync);
            var results = await Task.WhenAll(tasks);
            return results.Where(r => r != null).Cast<PriceComparison>().ToList();
        }
    }
}
