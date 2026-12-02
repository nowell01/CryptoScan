using CEX_DEX_Parser.Services.Storage;
using static CEX_DEX_Parser.Services.Storage.StorageInterfaces;

namespace CEX_DEX_Parser.Services
{
    public class PriceMonitorService : BackgroundService
    {
        private readonly IServiceProvider _services;
        private readonly ILogger<PriceMonitorService> _logger;
        private readonly PriceCache _cache;
        private readonly TimeSpan _priceInterval = TimeSpan.FromSeconds(30);  // dashboard cache refresh
        private readonly TimeSpan _alertInterval = TimeSpan.FromMinutes(5);   // history + alerts
        private DateTime _lastAlertCheck = DateTime.MinValue;

        // Same default pairs as PricesController — TrackedPairs.cs is a single source of truth

        public PriceMonitorService(IServiceProvider services, ILogger<PriceMonitorService> logger, PriceCache cache)
        {
            _services = services;
            _logger = logger;
            _cache = cache;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Price monitor started.");

            using var timer = new PeriodicTimer(_priceInterval);

            do
            {
                try
                {
                    await RunCycleAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in price monitor cycle.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        

        private async Task RunCycleAsync()
        {
            // Resolve scoped services manually since BackgroundService is a singleton
            using var scope = _services.CreateScope();
            var exchangeService = scope.ServiceProvider.GetRequiredService<ExchangeService>();
            var alertService = scope.ServiceProvider.GetRequiredService<AlertService>();
            var priceHistory = scope.ServiceProvider.GetRequiredService<IPriceHistoryStore>();
            var detector = scope.ServiceProvider.GetRequiredService<ArbitrageDetector>();

            var comparisons = await exchangeService.GetAllComparisonsAsync(TrackedPairs.Default);

            // 1. Every 30 s: refresh the cache the dashboard reads from
            _cache.Set(comparisons);

            if (DateTime.UtcNow - _lastAlertCheck < _alertInterval) return;
            _lastAlertCheck = DateTime.UtcNow;

            // Save the whole scan in one database write (was one full-file rewrite per symbol)
            try
            {
                await priceHistory.AddManyAsync(comparisons);
            }
            catch (Exception ex)
            {
                // A database hiccup must not stop arbitrage detection/alerts for this cycle
                _logger.LogError(ex, "Failed to save price history for this cycle.");
            }

            // Check for arbitrage: alerts trigger when spread > 3%
            var triggered = detector.Check(comparisons);

            foreach (var alert in triggered)
            {
                _logger.LogInformation(
                    "ARBITRAGE ALERT: {Symbol} spread {Spread}% ({High} @ {HighPrice} vs {Low} @ {LowPrice})",
                    alert.Symbol, alert.SpreadPercent,
                    alert.HighExchange, alert.HighPrice,
                    alert.LowExchange, alert.LowPrice);

                await alertService.LogAndBroadcastAsync(alert);
            }
        }
    }
}