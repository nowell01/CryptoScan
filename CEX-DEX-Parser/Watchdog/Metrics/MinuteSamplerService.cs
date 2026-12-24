using CEX_DEX_Parser.Data;
using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Watchdog.Collectors;
using Microsoft.EntityFrameworkCore;

namespace CEX_DEX_Parser.Watchdog.Metrics;

/// <summary>Samples every watched book once a second; saves one row per pair per minute.</summary>
public sealed class MinuteSamplerService(
    IServiceScopeFactory scopes,
    BookRegistry registry,
    ILogger<MinuteSamplerService> logger) : BackgroundService
{
    private readonly Dictionary<int, MinuteAccumulator> _acc = new();
    private readonly Dictionary<int, long> _resyncBaseline = new();
    private readonly List<WatchdogMinute> _pending = new();
    private DateTime _currentMinute;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        _currentMinute = MinuteOf(DateTime.UtcNow);

        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                try
                {
                    var minute = MinuteOf(DateTime.UtcNow);
                    if (minute != _currentMinute)
                    {
                        CloseMinute(_currentMinute);
                        _currentMinute = minute;
                        await FlushAsync(ct);
                    }
                    SampleAll();
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    // Unhandled exceptions in a BackgroundService stop the whole app.
                    logger.LogError(ex, "Sampler tick failed");
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Shutting down. The unfinished minute is dropped on purpose: writing it
            // would collide with the same minute after a quick restart.
        }
    }

    private void SampleAll()
    {
        foreach (var pair in registry.Pairs())
        {
            if (!_acc.TryGetValue(pair.PairId, out var acc))
                _acc[pair.PairId] = acc = new MinuteAccumulator();
            _resyncBaseline.TryAdd(pair.PairId, registry.GetResyncs(pair.PairId));

            acc.Add(SecondSample.From(registry.Get(pair.PairId), pair));
        }
    }

    private void CloseMinute(DateTime minute)
    {
        foreach (var pair in registry.Pairs())
        {
            if (!_acc.Remove(pair.PairId, out var acc)) continue;

            var resyncsNow = registry.GetResyncs(pair.PairId);
            var resyncs = (int)(resyncsNow - _resyncBaseline[pair.PairId]);
            _resyncBaseline[pair.PairId] = resyncsNow;

            _pending.Add(acc.Build(pair.PairId, pair.KpiTargetId, minute, resyncs));
        }
    }

    private async Task FlushAsync(CancellationToken ct)
    {
        if (_pending.Count == 0) return;
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // During a deploy the old and new replicas overlap, so a minute may already be saved.
            var from = _pending.Min(m => m.MinuteUtc);
            var to = _pending.Max(m => m.MinuteUtc);
            var saved = await db.WatchdogMinutes
                .Where(m => m.MinuteUtc >= from && m.MinuteUtc <= to)
                .ToDictionaryAsync(m => (m.PairId, m.MinuteUtc), ct);

            foreach (var m in _pending)
            {
                if (!saved.TryGetValue((m.PairId, m.MinuteUtc), out var row))
                {
                    m.Id = 0;
                    db.WatchdogMinutes.Add(m);
                }
                else if (m.SamplesTotal > row.SamplesTotal)   // keep the fuller minute
                {
                    m.Id = row.Id;
                    db.Entry(row).CurrentValues.SetValues(m);
                }
            }
            await db.SaveChangesAsync(ct);
            _pending.Clear();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            var cap = 60 * Math.Max(1, registry.Pairs().Count);  // keep at most ~1 hour of rows in memory
            if (_pending.Count > cap) _pending.RemoveRange(0, _pending.Count - cap);
            logger.LogWarning(ex, "Could not save {Count} minute rows, retrying next minute", _pending.Count);
        }
    }

    private static DateTime MinuteOf(DateTime utc) =>
        new(utc.Ticks - utc.Ticks % TimeSpan.TicksPerMinute, DateTimeKind.Utc);
}