using CEX_DEX_Parser.Data;
using Microsoft.EntityFrameworkCore;

namespace CEX_DEX_Parser.Services
{
    /// <summary>
    /// Deletes price history older than Retention:PriceHistoryDays (default 90), once a day.
    /// </summary>
    public class RetentionService : BackgroundService
    {
        private readonly IDbContextFactory<AppDbContext> _dbFactory;
        private readonly ILogger<RetentionService> _logger;
        private readonly int _days;

        public RetentionService(IDbContextFactory<AppDbContext> dbFactory, IConfiguration config,
                                ILogger<RetentionService> logger)
        {
            _dbFactory = dbFactory;
            _logger = logger;
            _days = config.GetValue("Retention:PriceHistoryDays", 90);
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Give the app a minute to start before the first run
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);

            using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
            do
            {
                try
                {
                    await CleanupAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Retention cleanup failed");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        private async Task CleanupAsync(CancellationToken ct)
        {
            var cutoff = DateTime.UtcNow.AddDays(-_days);

            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var deleted = await db.PriceSnapshots
                .Where(s => s.CapturedAt < cutoff)
                .ExecuteDeleteAsync(ct);

            _logger.LogInformation("Retention: deleted {Count} price snapshots older than {Cutoff:yyyy-MM-dd}",
                deleted, cutoff);
        }
    }
}