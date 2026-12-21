using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Services.Watchlist;
using CEX_DEX_Parser.Watchdog.Feeds;

namespace CEX_DEX_Parser.Watchdog.Collectors;

public sealed class OrderBookCollectorService(
    IServiceScopeFactory scopes,
    IEnumerable<IDepthFeed> feeds,
    BookRegistry registry,
    ILogger<OrderBookCollectorService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var pairs = await LoadPairsAsync(ct);
        var byVenue = feeds.ToDictionary(f => f.VenueCode, StringComparer.OrdinalIgnoreCase);

        var tasks = new List<Task>();
        foreach (var pair in pairs)
        {
            if (!byVenue.TryGetValue(pair.VenueCode, out var feed))
            {
                logger.LogWarning("No feed for venue {Venue}, skipping {Symbol}", pair.VenueCode, pair.VenueSymbol);
                continue;
            }
            registry.Register(pair);
            tasks.Add(new BookCollector(feed, pair, registry, logger).RunAsync(ct));
        }

        logger.LogInformation("Order-book collector started for {Count} pairs", tasks.Count);
        await Task.WhenAll(tasks);
    }

    private async Task<IReadOnlyList<WatchedPair>> LoadPairsAsync(CancellationToken ct)
    {
        while (true)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var store = scope.ServiceProvider.GetRequiredService<IWatchlistStore>();
                return await store.GetActiveAsync(DateTime.UtcNow, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Since .NET 6, an unhandled exception in a BackgroundService stops the whole app.
                logger.LogError(ex, "Could not load watchlist, retrying in 30 s");
                await Task.Delay(TimeSpan.FromSeconds(30), ct);
            }
        }
    }
}