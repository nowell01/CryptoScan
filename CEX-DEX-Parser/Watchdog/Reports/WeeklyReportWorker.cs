namespace CEX_DEX_Parser.Watchdog.Reports;

/// <summary>Checks every 10 minutes whether last week's reports still have to be created or sent.</summary>
public sealed class WeeklyReportWorker(IServiceScopeFactory scopes, ILogger<WeeklyReportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(10));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<WeeklyReportService>()
                        .ProcessDueAsync(DateTime.UtcNow, ct);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    logger.LogError(ex, "Weekly report check failed");
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }
}